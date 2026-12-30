using System.Collections.Generic;
using ATLab.Pcb.Fixture;


namespace ATLab.FixtureDesigner.Fixture;

/// <summary>
/// The user's probe types, saved as probe-library.json next to ATLab's settings. A fixture starts without
/// types; the user adds them from here. Every fixture keeps its own copy, so it stays complete when the library changes.
/// </summary>
public static class ProbeLibrary
{
    private static readonly TypeLibrary<ProbeType> Library =
        new(TypeLibrary<ProbeType>.PathOf("probe-library.json"), t => t.Id, t => t.Copy(), Examples);

    public static List<ProbeType> Load() => Library.Load();

    /// <summary>Adds or replaces a type (same ID) in the saved library.</summary>
    public static void Store(ProbeType type) => Library.Store(type);

    /// <summary>Deletes a type from the saved library. Fixtures keep their copies.</summary>
    public static void Remove(string id) => Library.Remove(id);

    /// <summary>
    /// Starting points for the usual pitches. The dimensions differ between manufacturers, so they are marked as
    /// examples to check against the data sheet.
    /// </summary>
    public static List<ProbeType> Examples() =>
    [
        new() { Id = "probe100", Name = "100 mil", MinPadSize = 1.0, DrillDiameter = 1.67, OpeningDiameter = 2.0, MinSpacing = 2.54, ComponentClearance = 1.0 },
        new() { Id = "probe75", Name = "75 mil", MinPadSize = 0.8, DrillDiameter = 1.37, OpeningDiameter = 1.6, MinSpacing = 1.91, ComponentClearance = 0.8 },
        new() { Id = "probe50", Name = "50 mil", MinPadSize = 0.6, DrillDiameter = 0.91, OpeningDiameter = 1.0, MinSpacing = 1.27, ComponentClearance = 0.6 }
    ];
}