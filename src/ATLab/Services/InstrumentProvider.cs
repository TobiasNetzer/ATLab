using System;
using System.Collections.Generic;
using System.Linq;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Creates the driver for a device from its instrument profile and keeps it, with its state (reset done, setup in
/// the meter), until the profile changes or a new run starts.
/// </summary>
public sealed class InstrumentProvider : IInstrumentProvider
{
    private readonly ICommandExecutor _commandExecutor;
    private readonly ProjectModel _projectModel;
    private readonly Dictionary<string, (string Identity, object Driver)> _drivers = new();
    private readonly object _lock = new();

    public InstrumentProvider(ICommandExecutor commandExecutor, ProjectModel projectModel)
    {
        _commandExecutor = commandExecutor;
        _projectModel = projectModel;
    }

    public OperationResult<IOscilloscope> GetOscilloscope(string deviceId) =>
        Get<ScopeProfile, IOscilloscope>(deviceId, profile => new ScpiOscilloscope(_commandExecutor, deviceId, profile));

    public OperationResult<IMultimeter> GetMultimeter(string deviceId) =>
        Get<MultimeterProfile, IMultimeter>(deviceId, profile => new ScpiMultimeter(_commandExecutor, deviceId, profile));

    public void BeginRun()
    {
        lock (_lock)
            _drivers.Clear();
    }

    private OperationResult<TDriver> Get<TProfile, TDriver>(string deviceId, Func<TProfile, TDriver> create)
        where TProfile : InstrumentProfile
        where TDriver : class
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return OperationResult<TDriver>.Failure("Device is required.");

        var device = _projectModel.Devices.FirstOrDefault(d => d.Id == deviceId);
        if (device == null)
            return OperationResult<TDriver>.Failure($"Target Device ID {deviceId} not found.");

        var identity = InstrumentProfileService.IdentityOf(device);
        lock (_lock)
        {
            if (_drivers.TryGetValue(deviceId, out var cached) && cached.Identity == identity && cached.Driver is TDriver driver)
                return OperationResult<TDriver>.Success(driver);
        }

        var profile = InstrumentProfileService.Resolve<TProfile>(device);
        if (profile.IsFailure)
            return OperationResult<TDriver>.Failure(profile.ErrorMessage);

        var created = create(profile.Value!);
        lock (_lock)
            _drivers[deviceId] = (identity, created);
        return OperationResult<TDriver>.Success(created);
    }
}
