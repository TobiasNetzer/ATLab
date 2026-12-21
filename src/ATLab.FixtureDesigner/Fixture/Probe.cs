using System.Collections.Generic;
using System.Linq;
using ATLab.Pcb.Kicad;
using CommunityToolkit.Mvvm.ComponentModel;

using ATLab.Pcb.Controls;
using ATLab.Pcb.Fixture;

namespace ATLab.FixtureDesigner.Fixture;

/// <summary>A probe of the fixture while it is edited, with the pad of the loaded board it touches.</summary>
public partial class Probe : ObservableObject, IBoardMarker
{
    public Probe(string reference, string padNumber, BoardSide side)
    {
        Reference = reference;
        PadNumber = padNumber;
        Side = side;
    }

    public string Reference { get; }
    public string PadNumber { get; }
    public BoardSide Side { get; }

    public string Key => Pad.PadKeyOf(Reference, PadNumber);

    /// <summary>Probe number on the drawing and in the build sheet (P1, P2 …).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name))]
    private int _number;

    public string Name => $"P{Number}";

    /// <summary>What the probe is wired to: any number of pins, component terminals and other probes.</summary>
    [ObservableProperty] private IReadOnlyList<WireEndpoint> _connections = [];

    /// <summary>
    /// Everything wired to the probe directly, e.g. "c7 · MEAS 7, R1.1": its connections, those of other probes to it and
    /// the wires; set by the view model.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWired))]
    private string _connectionsText = string.Empty;

    /// <summary>The same with a line for each, for the tooltip; null for none.</summary>
    [ObservableProperty] private string? _connectionsToolTip;

    public bool IsWired => ConnectionsText.Length > 0;

    [ObservableProperty] private string _note = string.Empty;

    /// <summary>Note on the connections of the probe, for the wiring table of the build sheet.</summary>
    [ObservableProperty] private string _wiringNote = string.Empty;

    /// <summary>Kind of probe: its dimensions are used by the spacing checks and the plate files.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TypeName), nameof(Opening))]
    private ProbeType? _type;

    public string TypeName => Type?.Name ?? string.Empty;

    /// <summary>The board lies upside down in the fixture, so its top side faces the moving plate.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOpening), nameof(Opening))]
    private bool _isBoardFlipped;

    /// <summary>The probes from below come through an opening of the moving plate; those from above have none.</summary>
    public bool HasOpening => Side == FixturePlates.DownSide(IsBoardFlipped);

    /// <summary>Ø of the opening in the moving plate: the type's, else the type's drill Ø; 0 for none.</summary>
    public double Opening => !HasOpening ? 0 : TypeOpening(Type);

    public static double TypeOpening(ProbeType? type) =>
        type is null ? 0 : type.OpeningDiameter > 0 ? type.OpeningDiameter : type.DrillDiameter;

    /// <summary>The type's sizes changed: the opening may follow them.</summary>
    public void RefreshOpening() => OnPropertyChanged(nameof(Opening));

    /// <summary>Pad on the loaded board; null if the board no longer has it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Net), nameof(ShortNet), nameof(IsMissing))]
    private Pad? _pad;

    /// <summary>Net and position from the fixture file, to notice changes of the board.</summary>
    public string SavedNet { get; set; } = string.Empty;

    /// <summary>In KiCad's coordinates, whatever the rotation of the board in the fixture.</summary>
    public Point2? SavedPosition { get; set; }

    public string Net => Pad?.Net ?? SavedNet;

    /// <summary>Net without the sheet path, e.g. "SDA" for "/MCU/SDA".</summary>
    public string ShortNet => ShortNetName(Net);

    public bool IsMissing => Pad is null;

    /// <summary>Position in build sheet coordinates (mm from the origin, Y up), set when the board is known.</summary>
    [ObservableProperty] private double _x;

    [ObservableProperty] private double _y;

    /// <summary>Worst result of the checks for this probe, for the colors in the list and on the board.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(HasWarning))]
    private CheckSeverity? _severity;

    public bool HasError => Severity == CheckSeverity.Error;
    public bool HasWarning => Severity == CheckSeverity.Warning;

    public string PadDisplay => $"{Reference}.{PadNumber}";

    public static string ShortNetName(string net)
    {
        var slash = net.LastIndexOf('/');
        return slash >= 0 && slash < net.Length - 1 ? net[(slash + 1)..] : net;
    }

    // ----- Drawing on the board -----

    BoardMarkerKind IBoardMarker.MarkerKind => BoardMarkerKind.Probe;
    Point2? IBoardMarker.MarkerPosition => Pad?.Position;
    double IBoardMarker.MarkerSize => Pad?.MinSize ?? 1;
    BoardSide? IBoardMarker.MarkerSide => Side;
    string IBoardMarker.MarkerLabel => Name;

    BoardMarkerState IBoardMarker.MarkerState => Severity switch
    {
        CheckSeverity.Error => BoardMarkerState.Error,
        CheckSeverity.Warning => BoardMarkerState.Warning,
        _ => BoardMarkerState.Normal
    };

    Pad? IBoardMarker.MarkerPad => Pad;
}