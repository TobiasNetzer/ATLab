using System;
using System.Collections.Generic;
using System.Linq;
using ATLab.Pcb.Fixture;

namespace ATLab.FixtureDesigner.Fixture;

/// <summary>
/// How the probes of one type on one side of the board are compressed. Heights that are not known make the results that
/// need them null.
/// </summary>
public sealed record ProbeTravel(ProbeType Type, bool IsBelow, IReadOnlyList<Probe> Probes, double? DistanceClosed, double? DistanceOpen)
{
    /// <summary>How far the closed fixture compresses the probe, in mm; negative if it does not reach the board.</summary>
    public double? Travel => Type.Height > 0 ? Type.Height - DistanceClosed : null;

    /// <summary>Gap between the tip and the board in the open fixture, in mm; only for the probes from below.</summary>
    public double? ClearanceOpen => Type.Height > 0 ? DistanceOpen - Type.Height : null;
}

/// <summary>
/// The heights in the fixture: where the plates and the board are, open and closed, and what that means for the probes and
/// push rods. The board rests on the support pins or the shoulders of the tooling pins; the moving plate goes down with it.
/// In mm; null where something is not entered.
/// </summary>
public sealed class StackUp
{
    public required PlateDistances Distances { get; init; }

    /// <summary>Probes from above have a plate of their own between the moving plate and the pressure plate.</summary>
    public required bool HasTopProbePlate { get; init; }

    public required double BoardThickness { get; init; }
    public required IReadOnlyDictionary<FixturePlate, double> Thickness { get; init; }

    /// <summary>Height of the board above the moving plate; null without a support pin or shoulder that has a height.</summary>
    public double? BoardRest { get; private init; }

    public IReadOnlyList<ProbeTravel> Probes { get; private init; } = [];

    /// <summary>The push rods with a height, by type.</summary>
    public IReadOnlyList<(PartType Type, IReadOnlyList<FixturePart> Rods)> Rods { get; private init; } = [];

    /// <summary>From the bottom probe plate to the underside of the board.</summary>
    public double? BelowOpen => Distances.BottomOpen + Thickness[FixturePlate.MovingPlate] + BoardRest;
    public double? BelowClosed => Distances.BottomClosed + Thickness[FixturePlate.MovingPlate] + BoardRest;

    /// <summary>The lowest plate above the board: the top probe plate, else the pressure plate, which may hold top probes too.</summary>
    public FixturePlate UpperPlate => HasTopProbePlate ? FixturePlate.TopProbePlate : FixturePlate.PressurePlate;

    /// <summary>From the moving plate to the plate above the board, closed.</summary>
    public double? MovingToUpper => HasTopProbePlate ? Distances.MovingToTopProbe : Distances.MovingToPressure;

    /// <summary>From the plate above the board to the board, closed.</summary>
    public double? AboveClosed => MovingToUpper - BoardRest - BoardThickness;

    /// <summary>From the pressure plate to the board, closed.</summary>
    public double? PressureToBoard => HasTopProbePlate
        ? AboveClosed + Thickness[FixturePlate.TopProbePlate] + Distances.TopProbeToPressure
        : AboveClosed;

    public static StackUp Build(IReadOnlyList<Probe> probes, IReadOnlyList<FixturePart> parts, PlateDistances distances,
        IReadOnlyDictionary<FixturePlate, double> thickness, double boardThickness, bool hasTopProbePlate)
    {
        // The board lies on the highest of them; different heights are a check of their own
        var rests = parts.Select(p => p.Type).OfType<PartType>().Distinct()
            .Where(t => t.Height > 0 && (t.Kind == FixturePartKind.SupportPin || t is { IsToolingPin: true, HasBody: true }))
            .Select(t => t.IsToolingPin ? t.Height - t.ThinLength : t.Height)
            .Where(h => h > 0).ToList();

        var stack = new StackUp
        {
            Distances = distances,
            HasTopProbePlate = hasTopProbePlate,
            BoardThickness = boardThickness,
            Thickness = thickness,
            BoardRest = rests.Count > 0 ? rests.Max() : null
        };

        return new StackUp
        {
            Distances = distances,
            HasTopProbePlate = hasTopProbePlate,
            BoardThickness = boardThickness,
            Thickness = thickness,
            BoardRest = stack.BoardRest,
            // The probes from below are the ones that come through the moving plate
            Probes = probes.Where(p => p.Type is not null).GroupBy(p => (Type: p.Type!, IsBelow: p.HasOpening))
                .OrderByDescending(g => g.Key.IsBelow).ThenBy(g => g.Key.Type.Name, StringComparer.CurrentCulture)
                .Select(g => new ProbeTravel(g.Key.Type, g.Key.IsBelow, g.ToList(),
                    g.Key.IsBelow ? stack.BelowClosed : stack.AboveClosed, g.Key.IsBelow ? stack.BelowOpen : null))
                .ToList(),
            Rods = parts.Where(p => p is { Kind: FixturePartKind.PushRod, Type.Height: > 0 }).GroupBy(p => p.Type!)
                .Select(g => (g.Key, (IReadOnlyList<FixturePart>)g.ToList())).ToList()
        };
    }
}
