using ATLab.Models;

namespace ATLab.Interfaces;

/// <summary>
/// Gives the oscilloscope or multimeter behind a device of the Device Manager. Today every instrument is driven
/// through its profile; hardware with its own driver plugs in here.
/// </summary>
public interface IInstrumentProvider
{
    OperationResult<IOscilloscope> GetOscilloscope(string deviceId);

    OperationResult<IMultimeter> GetMultimeter(string deviceId);

    /// <summary>
    /// Called when a test run starts and when the devices are released (end of a run, Stop): instruments are reset
    /// and set up again at their next use.
    /// </summary>
    void BeginRun();
}
