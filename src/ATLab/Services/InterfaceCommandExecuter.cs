using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Executes Interface Command steps on the I²C and UART interfaces of the adapter and evaluates the response.
/// </summary>
public class InterfaceCommandExecuter : IInterfaceCommandExecuter
{
    private readonly ITestHardware _testHardware;

    public InterfaceCommandExecuter(IHardwareAccessor hardwareAccessor)
    {
        _testHardware = hardwareAccessor.Hardware;
    }

    public async Task<OperationResult<double>> ExecuteAsync(
        TestInterfaceConfig config,
        List<CustomVariable> runtimeVariables,
        ResponseMask? mask,
        ICollection<string> details,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();

        // The adapter takes the byte count in one byte
        if (config.BytesToRead is < 0 or > byte.MaxValue)
            return OperationResult<double>.Failure($"Bytes to read must be between 0 and {byte.MaxValue}, is {config.BytesToRead}.");

        // Such a step would pass with the default limits without having done anything
        if (string.IsNullOrEmpty(config.Command) && config.BytesToRead == 0)
            return OperationResult<double>.Failure("The step has no command and no bytes to read.");

        switch (config.InterfaceType)
        {
            case CommunicationInterfaceType.I2C:
                return await ExecuteI2CAsync(config, runtimeVariables, mask, details, token);
            case CommunicationInterfaceType.UART:
                return await ExecuteUartAsync(config, runtimeVariables, mask, details);
            default:
                return OperationResult<double>.Failure("Interface not available");
        }
    }

    private async Task<OperationResult<double>> ExecuteI2CAsync(
        TestInterfaceConfig config,
        List<CustomVariable> runtimeVariables,
        ResponseMask? mask,
        ICollection<string> details,
        CancellationToken token)
    {
        if (!_testHardware.HardwareInfo.InterfaceAvailableI2C)
            return OperationResult<double>.Failure("Interface not available");

        // 7-bit address
        if (config.I2CAddress is < 0 or > 0x7F)
            return OperationResult<double>.Failure($"I²C address must be between 0x00 and 0x7F, is 0x{config.I2CAddress:X}.");

        double result = 0;
        
        var configResp = await _testHardware.ConfigureI2CInterface(config.I2CSpeedMode);

        if (configResp.IsFailure)
            return OperationResult<double>.Failure(configResp.ErrorMessage);
        
        if (!string.IsNullOrEmpty(config.Command))
        {
            var compiled = CommandProcessor.CompileToBytes(config.Command, runtimeVariables);

            var status = await _testHardware.ExecuteI2CTransmit(
                Convert.ToByte(config.I2CAddress),
                compiled,
                config.TimeoutMs);

            if (status.IsTimeout)
                return OperationResult<double>.Timeout(status.ErrorMessage);

            if (status.IsFailure)
                return OperationResult<double>.Failure(status.ErrorMessage);
            
            if (status.Value is not { Success: true })
            {
                details.Add("I²C write failed: NACK received.");
                return OperationResult<double>.Nack();
            }

            result = 1;
        }
        
        if (config.BytesToRead > 0)
        {
            token.ThrowIfCancellationRequested();

            var status = await _testHardware.ExecuteI2CReceive(
                Convert.ToByte(config.I2CAddress),
                Convert.ToByte(config.BytesToRead),
                config.TimeoutMs);
            
            if (status.IsTimeout)
                return OperationResult<double>.Timeout(status.ErrorMessage);

            if (status.IsFailure)
                return OperationResult<double>.Failure(status.ErrorMessage);
        
            if (status.Value is not { Success: true })
            {
                details.Add("I²C read failed: NACK received.");
                return OperationResult<double>.Nack();
            }

            string processed;
            try
            {
                processed = ResponseProcessor.Process(status.Value?.Data ?? Array.Empty<byte>(), mask);
            }
            catch (ResponseProcessingException ex)
            {
                return OperationResult<double>.Failure(ex.Message);
            }

            return NumberHelper.TryParseDecimal(processed, out var converted)
                ? OperationResult<double>.Success(converted)
                : OperationResult<double>.Failure($"Failed to convert result '{NumberHelper.Shorten(processed)}' to a number.");

        }
        
        return OperationResult<double>.Success(result);
    }

    private async Task<OperationResult<double>> ExecuteUartAsync(
        TestInterfaceConfig config,
        List<CustomVariable> runtimeVariables,
        ResponseMask? mask,
        ICollection<string> details)
    {
        if (!_testHardware.HardwareInfo.InterfaceAvailableUART)
            return OperationResult<double>.Failure("Interface not available");
        
        var configResp = await _testHardware.ConfigureUartInterface(config.BaudRate, config.DataBits, config.SerialParity, config.StopBits);

        if (configResp.IsFailure)
            return OperationResult<double>.Failure(configResp.ErrorMessage);
        
        var compiled = string.IsNullOrEmpty(config.Command)
            ? []
            : CommandProcessor.CompileToBytes(config.Command, runtimeVariables);
        
        var terminated = ApplyTermination(compiled, config.SerialTerminationMode);

        var status = await _testHardware.ExecuteUartTransceive(
            terminated,
            Convert.ToByte(config.BytesToRead),
            config.TimeoutMs);
            
        if (status.Value != null && status.Value.Length != config.BytesToRead)
        {
            details.Add("Not all bytes received. Expected: " + config.BytesToRead + ", Received: " + status.Value.Length + "");
        }
            
        if (status.IsTimeout)
            return OperationResult<double>.Timeout(status.ErrorMessage);

        if (status.IsFailure)
            return OperationResult<double>.Failure(status.ErrorMessage);
        
        if (config.BytesToRead == 0)
            return OperationResult<double>.Success(0);

        string processed;
        try
        {
            processed = ResponseProcessor.Process(status.Value ?? Array.Empty<byte>(), mask);
        }
        catch (ResponseProcessingException ex)
        {
            return OperationResult<double>.Failure(ex.Message);
        }

        return NumberHelper.TryParseDecimal(processed, out var converted)
            ? OperationResult<double>.Success(converted)
            : OperationResult<double>.Failure($"Failed to convert result '{NumberHelper.Shorten(processed)}' to a number.");
    }
    
    private static byte[] ApplyTermination(byte[] data, SerialTerminationMode mode)
    {
        return mode switch
        {
            SerialTerminationMode.NONE => data,
            SerialTerminationMode.LF   => data.Concat(new byte[] { 0x0A }).ToArray(),
            SerialTerminationMode.CR   => data.Concat(new byte[] { 0x0D }).ToArray(),
            SerialTerminationMode.CRLF => data.Concat(new byte[] { 0x0D, 0x0A }).ToArray(),
            _ => data
        };
    }
}