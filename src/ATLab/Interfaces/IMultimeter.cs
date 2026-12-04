using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Models;

namespace ATLab.Interfaces;

/// <summary>
/// A multimeter as the multimeter steps see it, however it is reached: an instrument with a profile, or later
/// hardware of its own. The exchanged commands, if any, are added to the log shown when a step fails.
/// </summary>
public interface IMultimeter
{
    MultimeterCapabilities Capabilities { get; }

    /// <summary>
    /// Brings the meter into the step's function, range and options. Called before the relays switch, so the meter is
    /// never connected in the wrong function (e.g. still measuring current).
    /// </summary>
    Task<OperationResult<bool>> PrepareAsync(MultimeterStepConfig config, List<string> log, CancellationToken token);

    /// <summary>Takes one reading in the prepared setting.</summary>
    Task<OperationResult<double>> ReadAsync(MultimeterStepConfig config, List<string> log, CancellationToken token);
}
