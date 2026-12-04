using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Models;

namespace ATLab.Interfaces;

/// <summary>
/// Sends script commands to a device from the Device Manager and returns the answer of the command marked for
/// evaluation. Responses of commands with a response check are checked on the way; every executed command is
/// reported in <c>commandResults</c>. Keeps the device connection open between steps until it is released.
/// </summary>
public interface ICommandExecutor : IAsyncDisposable
{
    Task<OperationResult<byte[]>> ExecuteAsync(
        ScriptCommand command,
        string targetDeviceId,
        CancellationToken token,
        List<CustomVariable>? runtimeVariables = null);

    Task<OperationResult<byte[]>> ExecuteAsync(
        IEnumerable<ScriptCommand> commands,
        string targetDeviceId,
        CancellationToken token,
        List<CustomVariable>? runtimeVariables = null,
        List<ScriptCommandResult>? commandResults = null);

    Task<OperationResult<T>> ExecuteAsync<T>(
        ScriptCommand command,
        string targetDeviceId,
        CancellationToken token,
        List<CustomVariable>? runtimeVariables = null,
        ResponseMask? mask = null);

    /// <summary>
    /// Runs an action on the open connection to the device (connecting first if needed), one at a time with the
    /// other commands. Used by the oscilloscope source, which talks to the device with its own sequence.
    /// </summary>
    Task<OperationResult<T>> UseDeviceAsync<T>(
        string targetDeviceId,
        Func<Device, ICommunication, Task<OperationResult<T>>> action,
        CancellationToken token);

    /// <summary>
    /// How often script and command steps have talked to the device. Instrument drivers compare it to know whether
    /// their setup may have been changed in between.
    /// </summary>
    long GetCommandCount(string deviceId);

    Task ReleaseDeviceAsync();
}