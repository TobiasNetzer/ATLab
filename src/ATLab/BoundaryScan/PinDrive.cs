using System.Collections.Generic;
using ATLab.BoundaryScan.Bsdl;
using ATLab.Enums;

namespace ATLab.BoundaryScan;

/// <summary>A pin of a chip and the state its output is driven to.</summary>
public sealed record PinDrive(string Port, BsdlCell Cell, PinDriveState State)
{
    /// <summary>The boundary register cells of the pin with their values, null if the output cannot be switched to Z.</summary>
    public IReadOnlyList<(int Cell, bool Value)>? Cells => BsdlDevice.GetDriveCells(Cell, State);

    /// <summary>
    /// Finds two pins of one chip that need different values of the same cell, usually an output enable they share.
    /// Returns null if all pins can be set at the same time.
    /// </summary>
    public static string? FindConflict(IEnumerable<PinDrive> drives)
    {
        var used = new Dictionary<int, (bool Value, PinDrive Drive)>();

        foreach (var drive in drives)
        {
            foreach (var (cell, value) in drive.Cells ?? [])
            {
                if (!used.TryGetValue(cell, out var other))
                {
                    used[cell] = (value, drive);
                }
                else if (other.Value != value)
                {
                    var (driven, released) = drive.State == PinDriveState.HIGH_Z ? (other.Drive, drive) : (drive, other.Drive);

                    return driven.Cell == released.Cell
                        ? $"{drive.Port} has two different drive actions."
                        : $"{driven.Port} and {released.Port} share an output enable, so {driven.Port} cannot be driven while {released.Port} is Z.";
                }
            }
        }

        return null;
    }
}
