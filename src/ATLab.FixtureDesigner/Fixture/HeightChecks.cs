using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ATLab.FixtureDesigner.Localization;
using ATLab.FixtureDesigner.Plates;
using ATLab.Pcb.Controls;
using ATLab.Pcb.Fixture;
using ATLab.Pcb.Kicad;

namespace ATLab.FixtureDesigner.Fixture;

/// <summary>
/// Checks the heights of the fixture: that the closed fixture compresses the probes as it should, that the open one keeps
/// them clear of the board, that the push rods reach the board and stay clear of the pins, and that the components and pins
/// have room. What cannot be checked for lack of an entry is named in one note.
/// </summary>
public static class HeightChecks
{
    /// <summary>A travel further than this share from the recommended one is reported.</summary>
    private const double TravelTolerance = 0.2;

    /// <summary>Push rods may differ this much from the distance to the board, in mm.</summary>
    private const double RodTolerance = 0.1;

    private const double Epsilon = 1e-6;

    public static void Run(StackUp stack, IReadOnlyList<FixturePart> parts, double tallestAbove, double tallestBelow,
        List<CheckResult> results)
    {
        void Add(CheckSeverity severity, string message, IReadOnlyList<Probe>? probes = null) => results.Add(new(severity, message, probes ?? []));

        if (stack.Distances.BottomOpen is { } open && stack.Distances.BottomClosed is { } closed && open <= closed + Epsilon)
            Add(CheckSeverity.Error, Localizer.Format("Check_DistanceOpen", Mm(open), Mm(closed)));

        if (stack.BoardRest is { } rest && tallestBelow > 0 && tallestBelow >= rest - Epsilon)
            Add(CheckSeverity.Warning, Localizer.Format("Check_ComponentsBelow", Mm(tallestBelow), Mm(rest)));

        var upper = Localizer.Get("Plate_" + stack.UpperPlate);
        var hasRoom = stack.AboveClosed is not <= Epsilon;
        if (!hasRoom)
            Add(CheckSeverity.Error, Localizer.Format("Check_NoRoomForBoard", upper));
        else if (stack.AboveClosed is { } above && tallestAbove > 0 && tallestAbove >= above - Epsilon)
            Add(CheckSeverity.Warning, Localizer.Format("Check_ComponentsAbove", Mm(tallestAbove), Mm(above), upper));

        foreach (var type in stack.Probes.Select(p => p.Type).Distinct())
            if (type.FullTravel > 0 && type.RecommendedTravel > type.FullTravel + Epsilon)
                Add(CheckSeverity.Warning, Localizer.Format("Check_TravelOrder", type.Name, Mm(type.RecommendedTravel), Mm(type.FullTravel)));

        foreach (var group in stack.Probes)
        {
            var type = group.Type;
            var names = string.Join(", ", group.Probes.Select(p => p.Name));

            if (group.Travel is { } travel && (group.IsBelow || hasRoom))
            {
                if (travel <= Epsilon)
                    Add(CheckSeverity.Error, Localizer.Format("Check_ProbeNoContact", names, type.Name, Mm(Math.Abs(travel))), group.Probes);
                else if (type.FullTravel > 0 && travel > type.FullTravel + Epsilon)
                    Add(CheckSeverity.Error, Localizer.Format("Check_ProbeOverTravel", names, type.Name, Mm(travel), Mm(type.FullTravel)), group.Probes);
                else if (type.RecommendedTravel > 0 && Math.Abs(travel - type.RecommendedTravel) > TravelTolerance * type.RecommendedTravel + Epsilon)
                    Add(CheckSeverity.Warning, Localizer.Format("Check_ProbeTravel", names, type.Name, Mm(travel), Mm(type.RecommendedTravel)), group.Probes);
            }

            if (group.ClearanceOpen is { } clearance && clearance <= Epsilon)
                Add(CheckSeverity.Warning, Localizer.Format("Check_ProbeTouchesOpen", names, type.Name, Mm(Math.Abs(clearance))), group.Probes);
        }

        if (hasRoom && stack.PressureToBoard is { } distance)
        {
            foreach (var (type, rods) in stack.Rods)
            {
                var difference = type.Height - distance;
                if (Math.Abs(difference) <= RodTolerance + Epsilon)
                    continue;

                Report(results, CheckSeverity.Warning, Localizer.Format(difference < 0 ? "Check_RodTooShort" : "Check_RodTooLong",
                    string.Join(", ", rods.Select(r => r.Name)), type.Name, Mm(type.Height), Mm(distance)), rods);
            }
        }

        CheckRodsAgainstPins(stack, parts, results);
        if (hasRoom)
            CheckPinsAgainstPlate(stack, parts, upper, results);

        var missing = Missing(stack);
        if (missing.Count > 0)
            Add(CheckSeverity.Info, Localizer.Format("Check_HeightsMissing", string.Join(", ", missing)));
    }

    /// <summary>The pins that can stand up beside or through the board, where the push rods and the plate above come down.</summary>
    private static IEnumerable<FixturePart> UprightPins(IReadOnlyList<FixturePart> parts) =>
        parts.Where(p => p.Kind is FixturePartKind.PreCenteringPin or FixturePartKind.ToolingPin && p.Type is { Diameter: > 0 });

    /// <summary>
    /// A push rod must not come down on a pin that stands higher than the board: its thin end hits every such pin it
    /// overlaps seen from above, its body only one that is as high above the board as the thin end is long. Tips count
    /// with their full diameter.
    /// </summary>
    private static void CheckRodsAgainstPins(StackUp stack, IReadOnlyList<FixturePart> parts, List<CheckResult> results)
    {
        var pins = UprightPins(parts).ToList();
        foreach (var rod in parts.Where(p => p is { Kind: FixturePartKind.PushRod, Type.Diameter: > 0 }))
        {
            var rodType = rod.Type!;
            foreach (var pin in pins)
            {
                var pinType = pin.Type!;
                var distance = new Point2(rod.BoardX, rod.BoardY).DistanceTo(new Point2(pin.BoardX, pin.BoardY));
                bool Overlaps(double diameter) => distance < (diameter + pinType.Diameter) / 2 - Epsilon;

                var hitsThinEnd = Overlaps(rodType.Diameter);
                var hitsBody = rodType.HasBody && Overlaps(rodType.BodyDiameter);
                if (!hitsThinEnd && !hitsBody)
                    continue;

                // How far the pin stands out above the board
                var above = pinType.Height > 0 ? pinType.Height - stack.BoardRest - stack.BoardThickness : null;
                if (above is not { } reach)
                    Report(results, CheckSeverity.Warning, Localizer.Format("Check_RodPinHeightUnknown", rod.Name, pin.Name), [rod, pin]);
                else if (hitsThinEnd && reach > Epsilon)
                    Report(results, CheckSeverity.Error, Localizer.Format("Check_RodHitsPin", rod.Name, pin.Name, Mm(reach)), [rod, pin]);
                else if (hitsBody && PinProfile.RoomBesideThinEnd(rodType, distance - pinType.Diameter / 2) is var room && reach >= room - Epsilon)
                    Report(results, CheckSeverity.Error, Localizer.Format("Check_RodBodyHitsPin", rod.Name, Mm(rodType.BodyDiameter),
                        pin.Name, Mm(room), Mm(reach)), [rod, pin]);
            }
        }
    }

    /// <summary>The plate above the board must not come down on the pins; a warning, as it may have a cut-out there.</summary>
    private static void CheckPinsAgainstPlate(StackUp stack, IReadOnlyList<FixturePart> parts, string upper, List<CheckResult> results)
    {
        if (stack.MovingToUpper is not { } room)
            return;

        foreach (var group in UprightPins(parts).Where(p => p.Type!.Height >= room - Epsilon).GroupBy(p => p.Type!))
            Report(results, CheckSeverity.Warning, Localizer.Format("Check_PinHitsPlate", string.Join(", ", group.Select(p => p.Name)),
                group.Key.Name, Mm(group.Key.Height), upper, Mm(room)), group.ToList());
    }

    /// <summary>Adds a result about parts and colors them on the board, unless they have a worse state already.</summary>
    private static void Report(List<CheckResult> results, CheckSeverity severity, string message, IReadOnlyList<FixturePart> parts)
    {
        results.Add(new(severity, message, [], parts));
        foreach (var part in parts)
        {
            if (severity == CheckSeverity.Error)
                part.State = BoardMarkerState.Error;
            else if (part.State == BoardMarkerState.Normal)
                part.State = BoardMarkerState.Warning;
        }
    }

    /// <summary>What has to be entered before all heights can be checked, as far as the fixture has probes and rods to check.</summary>
    private static List<string> Missing(StackUp stack)
    {
        var missing = new List<string>();
        var hasBelow = stack.Probes.Any(p => p.IsBelow);
        var hasAbove = stack.Probes.Any(p => !p.IsBelow);
        var hasRods = stack.Rods.Count > 0;
        if (!hasBelow && !hasAbove && !hasRods)
            return missing;

        if (stack.BoardRest is null)
            missing.Add(Localizer.Get("Missing_BoardRest"));
        if (hasBelow && (stack.Distances.BottomOpen is null || stack.Distances.BottomClosed is null) ||
            (hasAbove || hasRods) && stack.MovingToUpper is null ||
            hasRods && stack.HasTopProbePlate && stack.Distances.TopProbeToPressure is null)
            missing.Add(Localizer.Get("Missing_PlateDistances"));

        var incomplete = stack.Probes.Select(p => p.Type).Distinct()
            .Where(t => t.Height <= 0 || t.FullTravel <= 0 || t.RecommendedTravel <= 0).Select(t => t.Name).ToList();
        if (incomplete.Count > 0)
            missing.Add(Localizer.Format("Missing_ProbeTypes", string.Join(", ", incomplete)));
        return missing;
    }

    /// <summary>The results in words, for the Manufacturing tab: where the board rests and the travel of every probe type.</summary>
    public static IReadOnlyList<string> Describe(StackUp stack)
    {
        var lines = new List<string>();
        if (stack.BoardRest is { } rest)
            lines.Add(Localizer.Format("Height_BoardRest", Mm(rest)));

        foreach (var group in stack.Probes)
        {
            if (group.Travel is not { } travel)
                continue;

            var text = Localizer.Format(group.IsBelow ? "Height_TravelBelow" : "Height_TravelAbove", group.Type.Name, Mm(travel));
            if (group.Type.RecommendedTravel > 0)
                text += " " + Localizer.Format("Height_Recommended", Mm(group.Type.RecommendedTravel));
            if (group.ClearanceOpen is { } clearance)
                text += ", " + Localizer.Format("Height_ClearOpen", Mm(clearance));
            lines.Add(text);
        }

        return lines;
    }

    private static string Mm(double value) => value.ToString("0.00", CultureInfo.CurrentCulture);
}
