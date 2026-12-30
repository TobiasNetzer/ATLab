using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Sends commands to devices from the Device Manager. Each device keeps its connection open between steps; it is only
/// recreated when the device's resource or settings change, and all are closed by <see cref="ReleaseDeviceAsync"/>.
/// </summary>
public class CommandExecutor : ICommandExecutor
{
    private readonly ICommunicationFactory _communicationFactory;
    private readonly ProjectModel _projectModel;

    private sealed class Connection(ICommunication transport, DeviceType type, string resource, DeviceConfiguration config)
    {
        public ICommunication Transport { get; } = transport;
        public DeviceType Type { get; } = type;
        public string Resource { get; } = resource;
        public DeviceConfiguration Config { get; } = config;
    }

    // Open connections by device ID; only used inside the gate
    private readonly Dictionary<string, Connection> _connections = new();

    // Test runs and the script runner of the Scripting tab share the connection, one command sequence at a time
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _commandCounts = new();

    private bool _disposed;

    public CommandExecutor(
        ICommunicationFactory communicationFactory,
        ProjectModel projectModel)
    {
        _communicationFactory = communicationFactory;
        _projectModel = projectModel;
    }

    public Task<OperationResult<byte[]>> ExecuteAsync(
        ScriptCommand command,
        string targetDeviceId,
        CancellationToken token,
        List<CustomVariable>? runtimeVariables = null)
    {
        return ExecuteAsync(new[] { command }, targetDeviceId, token, runtimeVariables);
    }

    public async Task<OperationResult<byte[]>> ExecuteAsync(
        IEnumerable<ScriptCommand> commands,
        string targetDeviceId,
        CancellationToken token,
        List<CustomVariable>? runtimeVariables = null,
        List<ScriptCommandResult>? commandResults = null)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(CommandExecutor));

        if (string.IsNullOrWhiteSpace(targetDeviceId))
            return OperationResult<byte[]>.Failure("Device is required.");

        byte[] queryResult = [];

        try
        {
            await _gate.WaitAsync(token);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<byte[]>.Failure("Operation canceled by user");
        }

        try
        {
            var device = _projectModel.Devices.FirstOrDefault(d => d.Id == targetDeviceId);
            if (device == null)
            {
                return OperationResult<byte[]>.Failure($"Target Device ID {targetDeviceId} not found.");
            }

            // All commands are compiled first: nothing is sent if one of them has an error, e.g. an unknown variable
            var compiledCommands = commands
                .Select(c => (Command: c, Bytes: string.IsNullOrWhiteSpace(c.Command)
                    ? []
                    : CommandProcessor.CompileToBytes(c.Command, runtimeVariables)))
                .ToList();

            var connectResult = await ConnectAsync(device);
            if (!connectResult.IsSuccess)
                return OperationResult<byte[]>.Failure(connectResult.ErrorMessage);

            _commandCounts.AddOrUpdate(targetDeviceId, 1, (_, count) => count + 1);

            var client = new TransportService(connectResult.Value!);
            var commandNumber = 0;

            foreach (var (command, compiledCommand) in compiledCommands)
            {
                commandNumber++;

                // A canceled sequence is never reported as a (partial) success
                token.ThrowIfCancellationRequested();

                var commandText = command.Command;
                if (string.IsNullOrWhiteSpace(commandText))
                    continue;
                
                var commandResult = new ScriptCommandResult
                {
                    Number = commandNumber,
                    Command = commandText,
                    IsExpectResponse = command.IsExpectResponse,
                    IsEvaluate = command.IsExpectResponse && command.IsEvaluate,
                    IsResponseChecked = command.IsResponseChecked
                };
                commandResults?.Add(commandResult);

                if (command.DelayMs > 0)
                    await Task.Delay(command.DelayMs, token);

                switch (command.IsExpectResponse)
                {
                    case true when command.IsEvaluate:
                        queryResult = await QueryAsync(client, device, compiledCommand, command.TimeoutMs, token);
                        commandResult.Response = queryResult;
                        break;
                    case true:
                        commandResult.Response = await QueryAsync(client, device, compiledCommand, command.TimeoutMs, token);

                        if (command.IsResponseChecked)
                            CheckResponse(command, commandResult);
                        break;
                    default:
                        await client.WriteAsync(compiledCommand);
                        break;
                }
            }

            return OperationResult<byte[]>.Success(queryResult);
        }
        catch (TimeoutException tex)
        {
            return OperationResult<byte[]>.Timeout(tex.Message);
        }
        catch (TaskCanceledException)
        {
            return token.IsCancellationRequested
                ? OperationResult<byte[]>.Failure("Operation canceled by user")
                : OperationResult<byte[]>.Timeout("Operation timed out");
        }
        catch (OperationCanceledException)
        {
            return token.IsCancellationRequested
                ? OperationResult<byte[]>.Failure("Operation canceled by user")
                : OperationResult<byte[]>.Timeout("Operation timed out");
        }
        catch (Exception ex)
        {
            return OperationResult<byte[]>.Failure(ex.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Waits for the answer or a cancellation. A canceled query closes the connection, so the late answer is not
    /// taken as the answer to the next one. A blocking VISA read cannot be interrupted and is waited for.
    /// </summary>
    private async Task<byte[]> QueryAsync(TransportService client, Device device, byte[] command, int timeoutMs, CancellationToken token)
    {
        var query = client.QueryAsync(command, timeoutMs);
        try
        {
            return await query.WaitAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested && !query.IsCompleted)
        {
            if (device.Type != DeviceType.VISA && _connections.TryGetValue(device.Id, out var connection))
                await CloseAsync(device.Id, connection);

            try
            {
                await query;
            }
            catch
            {
                // the run is canceled, the answer does not matter any more
            }

            throw;
        }
    }

    /// <summary>
    /// Returns the open connection of the device, or opens it if there is none or the device's type, resource or
    /// settings changed. Must be called inside the gate.
    /// </summary>
    private async Task<OperationResult<ICommunication>> ConnectAsync(Device device)
    {
        // Pasted addresses often have spaces or a line break around them
        var resource = device.ResourceString.Trim();

        if (_connections.TryGetValue(device.Id, out var existing))
        {
            if (existing.Transport.IsConnected &&
                existing.Type == device.Type &&
                existing.Resource == resource &&
                existing.Config.Equals(device.Configuration))
                return OperationResult<ICommunication>.Success(existing.Transport);

            await CloseAsync(device.Id, existing);
        }

        // A port or resource can only be open once: another device entry on it gives it up. Different TCP ports of
        // one address are different resources.
        foreach (var (id, other) in _connections.Where(c => c.Value.Type == device.Type &&
                                                           string.Equals(c.Value.Resource, resource, StringComparison.OrdinalIgnoreCase) &&
                                                           (device.Type != DeviceType.TCP_IP || c.Value.Config.TcpPort == device.Configuration.TcpPort)).ToList())
            await CloseAsync(id, other);

        var transport = device.Type switch
        {
            DeviceType.SERIAL => _communicationFactory.CreateSerial(resource, device.Configuration),
            DeviceType.VISA   => _communicationFactory.CreateVisa(resource, device.Configuration),
            DeviceType.TCP_IP => _communicationFactory.CreateTcp(resource, device.Configuration),
            _ => throw new NotSupportedException($"Device type {device.Type} is not supported.")
        };

        var connected = await transport.ConnectAsync();
        if (!connected.IsSuccess)
        {
            await transport.DisposeAsync();
            return OperationResult<ICommunication>.Failure(connected.ErrorMessage);
        }

        _connections[device.Id] = new Connection(transport, device.Type, resource, device.Configuration.Clone());
        return OperationResult<ICommunication>.Success(transport);
    }

    private async Task CloseAsync(string deviceId, Connection connection)
    {
        _connections.Remove(deviceId);
        try
        {
            await connection.Transport.DisconnectAsync();
            await connection.Transport.DisposeAsync();
        }
        catch
        {
            // closing a connection that is already broken
        }
    }

    public async Task<OperationResult<T>> UseDeviceAsync<T>(
        string targetDeviceId,
        Func<Device, ICommunication, Task<OperationResult<T>>> action,
        CancellationToken token)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(CommandExecutor));

        if (string.IsNullOrWhiteSpace(targetDeviceId))
            return OperationResult<T>.Failure("Device is required.");

        try
        {
            await _gate.WaitAsync(token);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<T>.Failure("Operation canceled by user");
        }

        try
        {
            var device = _projectModel.Devices.FirstOrDefault(d => d.Id == targetDeviceId);
            if (device == null)
                return OperationResult<T>.Failure($"Target Device ID {targetDeviceId} not found.");

            var connectResult = await ConnectAsync(device);
            if (!connectResult.IsSuccess)
                return OperationResult<T>.Failure(connectResult.ErrorMessage);

            try
            {
                return await action(device, connectResult.Value!);
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                // The answer may still arrive: on a new connection it is not taken as the answer to the next query
                if (_connections.TryGetValue(targetDeviceId, out var connection))
                    await CloseAsync(targetDeviceId, connection);
                throw;
            }
        }
        catch (TimeoutException tex)
        {
            return OperationResult<T>.Timeout(tex.Message);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return OperationResult<T>.Failure(ex.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<OperationResult<T>> ExecuteAsync<T>(
        ScriptCommand command,
        string targetDeviceId,
        CancellationToken token,
        List<CustomVariable>? runtimeVariables = null,
        ResponseMask? mask = null)
    {
        var result = await ExecuteAsync(command, targetDeviceId, token, runtimeVariables);

        if (result.IsTimeout)
            return OperationResult<T>.Timeout(result.ErrorMessage);

        if (result.IsFailure)
            return OperationResult<T>.Failure(result.ErrorMessage);

        // A response that is evaluated must have arrived, an empty one is never taken as 0
        if (command.IsExpectResponse && command.IsEvaluate && (result.Value == null || result.Value.Length == 0))
            return OperationResult<T>.Failure("The device sent an empty response.");

        if (mask is not { IsEnabled: true } && (result.Value == null || result.Value.Length == 0))
            return OperationResult<T>.Success(default!);

        string processedValue;
        try
        {
            processedValue = ResponseProcessor.Process(result.Value ?? Array.Empty<byte>(), mask);
        }
        catch (ResponseProcessingException ex)
        {
            return OperationResult<T>.Failure(ex.Message);
        }

        // numbers via NumberHelper so that ',' is a decimal separator (Convert treats it as a thousands separator: 4,5 -> 45)
        if (typeof(T) == typeof(double))
        {
            return NumberHelper.TryParseDecimal(processedValue, out var number)
                ? OperationResult<T>.Success((T)(object)number)
                : OperationResult<T>.Failure($"Failed to convert result '{NumberHelper.Shorten(processedValue)}' to a number.");
        }

        try
        {
            var converted = (T)Convert.ChangeType(processedValue, typeof(T), CultureInfo.InvariantCulture);
            return OperationResult<T>.Success(converted);
        }
        catch (Exception ex)
        {
            return OperationResult<T>.Failure(
                $"Failed to convert result '{NumberHelper.Shorten(processedValue)}': {ex.Message}");
        }
    }
    
    /// <summary>
    /// Processes the response with the command's check mask and compares it with the check limits like a step
    /// value. Stores the processed value and the outcome in the command result.
    /// </summary>
    private static void CheckResponse(ScriptCommand command, ScriptCommandResult result)
    {
        var mask = new ResponseMask
        {
            Mask = command.CheckMask ?? string.Empty,
            Skip = command.CheckSkip,
            Length = command.CheckLength
        };

        result.IsCheckPassed = false;

        string processedValue;
        try
        {
            processedValue = ResponseProcessor.Process(result.Response ?? [], mask);
        }
        catch (ResponseProcessingException ex)
        {
            result.CheckMessage = ex.Message;
            return;
        }

        result.CheckValue = processedValue;
        var received = Encoding.ASCII.GetString(result.Response ?? []).Trim();

        if (!NumberHelper.TryParseDecimal(processedValue, out var value))
        {
            result.CheckMessage = $"received '{received}', result '{NumberHelper.Shorten(processedValue)}' is not a number.";
            return;
        }

        var roundedValue = NumberHelper.RoundToSignificantDigits(value);
        if (roundedValue >= NumberHelper.RoundToSignificantDigits(command.CheckLowerLimit) &&
            roundedValue <= NumberHelper.RoundToSignificantDigits(command.CheckUpperLimit))
        {
            result.IsCheckPassed = true;
            return;
        }

        result.CheckMessage = string.Format(CultureInfo.CurrentCulture,
            "received '{0}', result {1} not within {2} … {3}.",
            received, value, command.CheckLowerLimit, command.CheckUpperLimit);
    }

    public long GetCommandCount(string deviceId) => _commandCounts.TryGetValue(deviceId, out var count) ? count : 0;

    public async Task ReleaseDeviceAsync()
    {
        await _gate.WaitAsync();
        try
        {
            foreach (var (id, connection) in _connections.ToList())
                await CloseAsync(id, connection);
        }
        finally
        {
            _gate.Release();
        }
    }
    
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        
        await ReleaseDeviceAsync();
        
        _disposed = true;
    }
}