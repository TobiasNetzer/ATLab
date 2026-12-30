using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ATLab.BoundaryScan.Buses;
using ATLab.Models;

namespace ATLab.Interfaces;

/// <param name="Faults">Number of opens, shorts and stuck nets.</param>
/// <param name="Messages">One line per fault, or a summary of what was tested.</param>
public record BoundaryScanInterconnectOutcome(int Faults, IReadOnlyList<string> Messages);

/// <summary>
/// Boundary scan state of a test run. The pins belong to the step like the relays: what a step does not list is at its
/// safe value, and chips that a step does not need run normally. The probe stays connected between the steps.
/// </summary>
public interface IBoundaryScanTestSession
{
    /// <summary>The probe is connected by the test.</summary>
    bool IsActive { get; }

    event Action? ActiveChanged;

    /// <summary>
    /// Called when a run starts: all chips run normally and the probe is free, whether single steps or the Boundary
    /// Scan tab used them before.
    /// </summary>
    Task BeginRunAsync();

    /// <summary>
    /// Runs before the relays of a step switch: checks its boundary scan set-up and releases the pins and chips it no
    /// longer needs. Pins driven to the same level by both steps are not interrupted. An External Program step
    /// without boundary scan also gets the probe. A connection opened in the Boundary Scan tab is closed.
    /// </summary>
    Task<OperationResult> PrepareStepAsync(TestStep step, CancellationToken token);

    /// <summary>
    /// Runs after the relays switched: sets the pins of the prepared step, waits for the settle time and checks them.
    /// Returns one line per pin with a wrong level, e.g. "U3 IO(5) (FAULT_N): expected 0, read 1".
    /// </summary>
    Task<OperationResult<IReadOnlyList<string>>> ApplyPinsAsync(CancellationToken token);

    /// <summary>Runs one transaction on the bus of the prepared step, all edges in a single probe transfer.</summary>
    Task<OperationResult<BusTransactionResult>> ExecuteBusTransactionAsync(BoundaryScanBusStepConfig step, byte[] write, CancellationToken token);

    /// <summary>
    /// Interconnect test of the nets set up in the Boundary Scan tab. The outcome counts the faults (opens, shorts,
    /// stuck nets).
    /// </summary>
    Task<OperationResult<BoundaryScanInterconnectOutcome>> ExecuteInterconnectAsync(CancellationToken token);

    /// <summary>Resets the chips to normal operation and releases the probe. Does nothing when no session is active.</summary>
    Task EndAsync();
}