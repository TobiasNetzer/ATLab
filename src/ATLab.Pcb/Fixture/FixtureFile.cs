using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ATLab.Pcb.Files;
using ATLab.Pcb.Kicad;

namespace ATLab.Pcb.Fixture;

/// <summary>
/// Contents of a fixture file (.atlabfix): the KiCad board, the probes and how they are wired to the adapter.
/// Plain JSON like ATLab's project files, so it can be kept under version control.
/// </summary>
public sealed class FixtureFile
{
    public const string Extension = ".atlabfix";
    public const string ExpectedFormatId = "atlab-fixture";

    /// <summary>
    /// The board, the probes with their types and connections, the parts (tooling, pre-centering and support pins,
    /// push rods) with their types, and the plates (probe plates, moving plate, pressure plate) with their outlines,
    /// thicknesses and openings, the components in the wiring and the wires besides the probes' own connections.
    /// Older files are refused, as they would open without their wiring: version 1 has one pin per probe, version 2 names
    /// the components of the wires by their designators.
    /// </summary>
    public const int CurrentFormatVersion = 3;

    public string FormatId { get; set; } = ExpectedFormatId;
    public int FormatVersion { get; set; } = CurrentFormatVersion;

    public string Name { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string DeviceRevision { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;

    /// <summary>Device ID of the test hardware, which selects its pinout.</summary>
    public string TestHardwareDeviceId { get; set; } = string.Empty;

    /// <summary>Path of the KiCad board, relative to the fixture file if possible.</summary>
    public string BoardFile { get; set; } = string.Empty;

    /// <summary>SHA-256 of the board file when the fixture was saved.</summary>
    public string BoardHash { get; set; } = string.Empty;

    public List<ProbeEntry> Probes { get; set; } = [];

    /// <summary>Components in the wiring between the board and the test hardware, e.g. series resistors or relays.</summary>
    public List<ComponentEntry> Components { get; set; } = [];

    /// <summary>Wires besides the probes' own connections, e.g. from a component to a pin.</summary>
    public List<WireEntry> Wires { get; set; } = [];

    /// <summary>Probe types of this fixture, copied from the library so the file is complete on its own.</summary>
    public List<ProbeType> ProbeTypes { get; set; } = [];

    /// <summary>ID of the type new probes get.</summary>
    public string? DefaultProbeType { get; set; }

    /// <summary>Types of the tooling, pre-centering and support pins and push rods, copied from the library like the probe types.</summary>
    public List<PartType> PartTypes { get; set; } = [];

    /// <summary>The placed tooling, pre-centering and support pins and push rods.</summary>
    public List<FixturePartEntry> Parts { get; set; } = [];

    /// <summary>The board lies upside down in the fixture: its top side faces the bottom plates.</summary>
    public bool IsBoardFlipped { get; set; }

    /// <summary>
    /// Degrees the board is turned in the fixture from how it is drawn in KiCad, counterclockwise as seen from the top.
    /// The positions of the probes and parts are stored in KiCad's coordinates, without the rotation.
    /// </summary>
    public double BoardRotation { get; set; }

    /// <summary>Texts that would be upside down on the turned board are turned over to stay readable; else they turn like everything else.</summary>
    public bool KeepBoardTextsUpright { get; set; }

    /// <summary>One plate above the board holds the top probes and the push rods; else a top probe plate of its own.</summary>
    public bool IsTopPlateCombined { get; set; }

    /// <summary>
    /// Height of the tallest component on the side the push rods press on, in mm; 0 if not entered. The board file has no
    /// component heights, so the check of the push rod bodies needs it.
    /// </summary>
    public double TallestComponent { get; set; }

    /// <summary>Height of the tallest component on the side facing the moving plate, in mm; 0 if not entered.</summary>
    public double TallestComponentBelow { get; set; }

    /// <summary>Distances between the plates in the open and closed fixture; null if none is entered.</summary>
    public PlateDistances? PlateDistances { get; set; }

    /// <summary>Thickness of each plate in the STEP files, in mm; a plate not listed has the default.</summary>
    public Dictionary<FixturePlate, double>? PlateThicknesses { get; set; }

    /// <summary>Part number and note of the plates that have one; null if none has.</summary>
    public Dictionary<FixturePlate, PlateDetails>? PlateDetails { get; set; }

    /// <summary>Board layers of the build sheet drawings per side, their order, colors and opacity; null for the defaults.</summary>
    public ATLab.Pcb.Rendering.ReportLayerSettings? BuildSheetLayers { get; set; }

    /// <summary>Outline every plate has unless it has one of its own; null for the board outline plus the margin.</summary>
    public PlateOutlineEntry? PlateOutline { get; set; }

    /// <summary>The plates with an outline of their own.</summary>
    public Dictionary<FixturePlate, PlateOutlineEntry>? OwnPlateOutlines { get; set; }

    public const double DefaultPlateMargin = 10;
    public const double DefaultPlateThickness = 8;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>A null where the file format has none is an error when reading; when saving, it is left out.</summary>
    private static readonly JsonSerializerOptions ReadOptions = new(JsonOptions) { RespectNullableAnnotations = true };

    public static FixtureFile Load(string path)
    {
        FixtureFile? file;
        try
        {
            file = JsonSerializer.Deserialize<FixtureFile>(File.ReadAllText(path), ReadOptions);
        }
        catch (JsonException)
        {
            throw new FixtureFileException(FixtureFileError.Invalid);
        }

        if (file is null || file.FormatId != ExpectedFormatId)
            throw new FixtureFileException(FixtureFileError.Invalid);
        if (file.FormatVersion > CurrentFormatVersion)
            throw new FixtureFileException(FixtureFileError.Newer);
        if (file.FormatVersion < CurrentFormatVersion)
            throw new FixtureFileException(FixtureFileError.Older);
        if (!file.IsComplete())
            throw new FixtureFileException(FixtureFileError.Invalid);

        return file;
    }

    /// <summary>
    /// No list has an empty entry, every point of an outline its coordinates, and every probe a number of its own, which
    /// the wires refer to. So nothing of an open fixture is replaced before the file is known to be usable.
    /// </summary>
    private bool IsComplete()
    {
        static bool Full<T>(IEnumerable<T>? items) => items is null || items.All(i => i is not null);
        static bool Points(IEnumerable<double[]>? points, int numbers) => points is null || points.All(p => p?.Length >= numbers);
        static bool Loops(IEnumerable<List<double[]>>? loops) => loops is null || loops.All(l => l is not null && Points(l, 2));
        static bool Outline(PlateOutlineEntry? o) =>
            o is null || (Points(o.Points, 2) && Points(o.Circles, 3) && Loops(o.Cutouts) && Loops(o.Loose) && Full(o.Pockets));

        return Full(Probes) && Probes.All(p => Full(p.Connections)) && Probes.DistinctBy(p => p.Number).Count() == Probes.Count &&
               Full(Components) && Components.All(c => Full(c.Terminals)) && Full(Wires) &&
               Full(ProbeTypes) && Full(PartTypes) && Full(Parts) &&
               Full(PlateDetails?.Values) && Outline(PlateOutline) &&
               Full(OwnPlateOutlines?.Values) && (OwnPlateOutlines?.Values.All(Outline) ?? true);
    }

    public void Save(string path)
    {
        FormatId = ExpectedFormatId;
        FormatVersion = CurrentFormatVersion;

        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
    }

    /// <summary>Board path stored relative to the fixture file when both are on the same drive.</summary>
    public static string ToStoredPath(string boardPath, string fixturePath)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(fixturePath));
        if (folder is null)
            return boardPath;

        var relative = Path.GetRelativePath(folder, boardPath);
        return Path.IsPathRooted(relative) ? boardPath : relative.Replace('\\', '/');
    }

    public static string ResolveStoredPath(string storedPath, string fixturePath)
    {
        if (Path.IsPathRooted(storedPath))
            return storedPath;

        var folder = Path.GetDirectoryName(Path.GetFullPath(fixturePath)) ?? string.Empty;
        return Path.GetFullPath(Path.Combine(folder, storedPath));
    }
}

/// <summary>
/// Distances between the facing sides of neighboring plates, in mm; null if not entered. Only the moving plate has an open
/// position: the plates above the board are lifted off it when the fixture is open.
/// </summary>
public sealed record PlateDistances
{
    /// <summary>Bottom probe plate to moving plate, open.</summary>
    public double? BottomOpen { get; init; }

    /// <summary>Bottom probe plate to moving plate, closed.</summary>
    public double? BottomClosed { get; init; }

    /// <summary>Moving plate to top probe plate, closed; in a fixture with a top probe plate.</summary>
    public double? MovingToTopProbe { get; init; }

    /// <summary>Top probe plate to pressure plate, closed; in a fixture with a top probe plate.</summary>
    public double? TopProbeToPressure { get; init; }

    /// <summary>Moving plate to pressure plate, closed; in a fixture without a top probe plate.</summary>
    public double? MovingToPressure { get; init; }
}

/// <summary>What the bill of materials shows about a plate besides its size.</summary>
public sealed record PlateDetails
{
    public string PartNumber { get; init; } = string.Empty;

    /// <summary>E.g. the material.</summary>
    public string Note { get; init; } = string.Empty;
}

/// <summary>A probe of the fixture: the pad it touches, from which side, and what it is wired to.</summary>
public sealed class ProbeEntry
{
    public int Number { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Pad { get; set; } = string.Empty;
    public BoardSide Side { get; set; }

    /// <summary>What the probe is wired to: pins of the adapter's DUT connector, component terminals, other probes.</summary>
    public List<WireEnd> Connections { get; set; } = [];

    public string Note { get; set; } = string.Empty;

    /// <summary>Note on its connections, for the wiring table of the build sheet.</summary>
    public string WiringNote { get; set; } = string.Empty;

    /// <summary>ID of the probe type; a probe without one, or with an unknown one, gets the default type.</summary>
    public string? ProbeType { get; set; }

    /// <summary>Net and position (mm, board coordinates) when saved, to notice changes of the board.</summary>
    public string Net { get; set; } = string.Empty;

    public double X { get; set; }
    public double Y { get; set; }
}

public enum FixtureFileError
{
    Invalid,
    Newer,
    Older
}

public sealed class FixtureFileException(FixtureFileError error) : Exception(error.ToString())
{
    public FixtureFileError Error { get; } = error;
}

/// <summary>Where the outline of a plate comes from.</summary>
public enum PlateOutlineMode
{
    /// <summary>The board outline plus the plate margin.</summary>
    Automatic,

    /// <summary>A rectangle of a given width and height, e.g. the size of the fixture frame.</summary>
    FixedSize,

    /// <summary>A closed outline from a DXF file.</summary>
    Dxf,

    /// <summary>A closed outline from an SVG file.</summary>
    Svg,

    /// <summary>A closed outline drawn on a layer of the board in KiCad, e.g. User.1.</summary>
    BoardLayer
}

/// <summary>
/// Outline of a plate, or the one the plates share. A fixed size or an imported outline is
/// centered on the board and moved by the offset; an outline on a board layer is used where it is drawn.
/// </summary>
public sealed class PlateOutlineEntry
{
    public PlateOutlineMode Mode { get; set; }

    /// <summary>Distance of the automatic outline from the board outline, in mm.</summary>
    public double Margin { get; set; } = FixtureFile.DefaultPlateMargin;

    /// <summary>Size of a fixed-size outline, in mm.</summary>
    public double Width { get; set; }
    public double Height { get; set; }

    /// <summary>Shift of a fixed-size or imported outline from the centered position, in mm (X right, Y up).</summary>
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }

    /// <summary>DXF or SVG file, relative to the fixture file if possible.</summary>
    public string? SourceFile { get; set; }

    /// <summary>Layer of the board with the outline.</summary>
    public string? Layer { get; set; }

    /// <summary>
    /// The outline read from the DXF or SVG file, in mm (Y up), so the fixture does not need the file afterwards:
    /// the points of the closed outline, the circles inside it, which become holes, and the other closed shapes inside
    /// it, which are cut out.
    /// </summary>
    public List<double[]>? Points { get; set; }
    public List<double[]>? Circles { get; set; }
    public List<List<double[]>>? Cutouts { get; set; }

    /// <summary>
    /// Lines of the drawing that are not part of a closed shape inside the outline, kept so the plate drawings have
    /// everything the file had; a closed one ends at its first point again.
    /// </summary>
    public List<List<double[]>>? Loose { get; set; }

    /// <summary>The circles and cut-outs milled only to a depth; every other one goes through the plate.</summary>
    public List<PlatePocketEntry>? Pockets { get; set; }
}

/// <summary>The side of a plate a pocket is milled from.</summary>
public enum PocketSide
{
    /// <summary>The side facing the board.</summary>
    BoardSide,

    /// <summary>The side facing away from the board.</summary>
    FarSide
}

/// <summary>A circle or cut-out of an imported outline that is milled only to a depth.</summary>
public sealed class PlatePocketEntry
{
    /// <summary>A circle (index into the circles) or a cut-out (index into the cut-outs).</summary>
    public bool IsCircle { get; set; }

    public int Index { get; set; }

    /// <summary>Depth in mm.</summary>
    public double Depth { get; set; }

    public PocketSide Side { get; set; }
}