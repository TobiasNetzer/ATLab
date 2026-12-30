using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// A multimeter of the Device Manager driven with the commands of its profile, through the connection of the command
/// executor (serial port, TCP/IP or VISA). The meter is reset once per run and after a failed exchange; a setup
/// that is already in the meter is not sent again, unless other steps have talked to the device since.
/// </summary>
public sealed class ScpiMultimeter : IMultimeter
{
    private readonly ICommandExecutor _commandExecutor;
    private readonly string _deviceId;
    private readonly MultimeterProfile _profile;

    private bool _isReset;
    private string? _appliedSetup;
    private long _appliedCommandCount;

    public ScpiMultimeter(ICommandExecutor commandExecutor, string deviceId, MultimeterProfile profile)
    {
        _commandExecutor = commandExecutor;
        _deviceId = deviceId;
        _profile = profile;
        Capabilities = CreateCapabilities(profile);
    }

    public MultimeterCapabilities Capabilities { get; }

    public async Task<OperationResult<bool>> PrepareAsync(MultimeterStepConfig config, List<string> log, CancellationToken token)
    {
        return ResetAfterFailure(await _commandExecutor.UseDeviceAsync<bool>(_deviceId, async (device, transport) =>
        {
            if (log.Count == 0)
                log.Add($"Multimeter '{device.Name}', profile '{_profile.Name}'");

            var function = FindFunction(config.Function);
            if (function == null)
                return OperationResult<bool>.Failure(
                    $"The multimeter profile '{_profile.Name}' has no function {config.Function}.");

            var io = new InstrumentIo(transport, log);

            if (!_isReset)
            {
                _appliedSetup = null;
                await io.ResetAsync(_profile, token);
                _isReset = true;
            }

            var setup = Describe(config, function);
            var commandCount = _commandExecutor.GetCommandCount(_deviceId);
            if (setup == _appliedSetup && commandCount == _appliedCommandCount)
            {
                log.Add("(setup unchanged, not sent again)");
                return OperationResult<bool>.Success(true);
            }

            _appliedSetup = null;
            var sent = new List<string>();
            void Send(string command)
            {
                io.Write(command);
                sent.Add(command);
            }

            foreach (var command in function.Configure)
                Send(Expand(command, config, function, null, null));

            if (config.Range is { } range && function.Range.Count > 0)
            {
                foreach (var command in function.Range)
                    Send(Expand(command, config, function, range, null));
            }
            else
            {
                foreach (var command in function.AutoRange)
                    Send(Expand(command, config, function, null, null));
            }

            foreach (var (id, option) in function.Options)
            {
                var value = OptionValue(config, id, option);
                foreach (var command in option.Commands)
                    Send(Expand(command, config, function, null, value));
            }

            var errors = await io.ReadErrorsAsync(_profile.ErrorQuery, _profile.QueryTimeoutMs, token);
            if (errors.Count > 0)
                return OperationResult<bool>.Failure(
                    $"The multimeter reported errors after the setup, {await io.DescribeErrorsAsync(sent, errors, _profile.ErrorQuery, _profile.QueryTimeoutMs, token)}");

            _appliedSetup = setup;
            _appliedCommandCount = commandCount;
            return OperationResult<bool>.Success(true);
        }, token));
    }

    public async Task<OperationResult<double>> ReadAsync(MultimeterStepConfig config, List<string> log, CancellationToken token)
    {
        return ResetAfterFailure(await _commandExecutor.UseDeviceAsync<double>(_deviceId, async (_, transport) =>
        {
            var function = FindFunction(config.Function);
            if (function == null)
                return OperationResult<double>.Failure(
                    $"The multimeter profile '{_profile.Name}' has no function {config.Function}.");

            var io = new InstrumentIo(transport, log);
            var query = string.IsNullOrWhiteSpace(function.Read) ? _profile.Read : function.Read;
            var answer = await io.QueryAsync(query, ReadTimeoutMs(config, function), token);

            // Some meters add a unit or send several values; the first number counts
            var first = answer.Split(',', ';')[0].Trim().Trim('"');
            var end = 0;
            while (end < first.Length && (char.IsDigit(first[end]) || first[end] is '+' or '-' or '.' or 'e' or 'E'))
                end++;
            return double.TryParse(first[..end], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? OperationResult<double>.Success(value)
                : OperationResult<double>.Failure($"The multimeter answered '{answer}', which is no number.");
        }, token));
    }

    /// <summary>After a failure the state of the meter is unknown, it may still be measuring: the next step resets it.</summary>
    private OperationResult<T> ResetAfterFailure<T>(OperationResult<T> result)
    {
        if (!result.IsSuccess)
            _isReset = false;
        return result;
    }

    private MultimeterProfileFunction? FindFunction(MultimeterFunction function) =>
        _profile.Functions.FirstOrDefault(f => string.Equals(f.Key, function.ToString(), StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>The step's value of an option if the profile offers it, otherwise the profile's default.</summary>
    private static string OptionValue(MultimeterStepConfig config, string id, MultimeterProfileOption option)
    {
        if (config.Options.TryGetValue(id, out var value))
        {
            var match = option.Values.FirstOrDefault(v => string.Equals(v, value, StringComparison.OrdinalIgnoreCase));
            if (match != null)
                return match;
        }

        return DefaultOf(option);
    }

    private static string DefaultOf(MultimeterProfileOption option) =>
        option.Values.FirstOrDefault(v => string.Equals(v, option.Default, StringComparison.OrdinalIgnoreCase))
        ?? option.Values[0];

    private static string Describe(MultimeterStepConfig config, MultimeterProfileFunction function)
    {
        var options = function.Options
            .OrderBy(o => o.Key, StringComparer.Ordinal)
            .Select(o => $"{o.Key}={OptionValue(config, o.Key, o.Value)}");
        var range = config.Range is { } r && function.Range.Count > 0 ? InstrumentCommands.Number(r) : "AUTO";
        return $"{config.Function};{range};{string.Join(";", options)}";
    }

    /// <summary>
    /// <c>{range}</c> in range commands, <c>{value}</c> in option commands, and the id of any option of the function
    /// (e.g. <c>{sensor}</c>) in all of its commands.
    /// </summary>
    private string Expand(string command, MultimeterStepConfig config, MultimeterProfileFunction function, double? range,
        string? value) =>
        InstrumentCommands.Expand(command, _profile.Maps, (name, isNegated) =>
        {
            if (isNegated)
                return null;
            if (string.Equals(name, "range", StringComparison.OrdinalIgnoreCase))
                return range is { } r ? InstrumentCommands.Number(r) : null;
            if (string.Equals(name, "value", StringComparison.OrdinalIgnoreCase))
                return value;
            var option = function.Options.FirstOrDefault(o => string.Equals(o.Key, name, StringComparison.OrdinalIgnoreCase));
            return option.Value != null ? OptionValue(config, option.Key, option.Value) : null;
        });

    /// <summary>The profile's read timeout plus the integration and gate times of the step, which can take seconds.</summary>
    private int ReadTimeoutMs(MultimeterStepConfig config, MultimeterProfileFunction function)
    {
        var extraMs = 0.0;
        foreach (var (id, option) in function.Options)
        {
            if (!double.TryParse(OptionValue(config, id, option), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                continue;
            if (string.Equals(id, "nplc", StringComparison.OrdinalIgnoreCase))
                extraMs += number * 20 * 3; // 50 Hz, with auto zero and auto range
            else if (option.Unit == "s")
                extraMs += number * 1000 * 2;
        }

        return (int)Math.Min(int.MaxValue, _profile.ReadTimeoutMs + extraMs);
    }

    private static MultimeterCapabilities CreateCapabilities(MultimeterProfile profile)
    {
        var functions = new List<MultimeterFunctionCapability>();
        foreach (var function in Enum.GetValues<MultimeterFunction>())
        {
            var entry = profile.Functions
                .FirstOrDefault(f => string.Equals(f.Key, function.ToString(), StringComparison.OrdinalIgnoreCase)).Value;
            if (entry == null)
                continue;

            var options = entry.Options
                .Select(o => new MultimeterOptionCapability(o.Key, o.Value.Label, o.Value.Unit, o.Value.Values,
                    o.Value.Labels, DefaultOf(o.Value)))
                .ToList();
            functions.Add(new MultimeterFunctionCapability(function, entry.AutoRange.Count > 0 || entry.Range.Count == 0,
                entry.Ranges.Where(r => r > 0).OrderBy(r => r).ToList(), options));
        }

        return new MultimeterCapabilities(functions);
    }
}
