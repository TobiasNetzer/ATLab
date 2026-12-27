using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ATLab.FixtureDesigner.Fixture;
using ATLab.Pcb.Fixture;
using ATLab.Pcb.Rendering;
using ATLab.Pcb.Kicad;
using ATLab.FixtureDesigner.Localization;
using ATLab.FixtureDesigner.Plates;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ATLab.FixtureDesigner.Reporting;

/// <summary>A plate of the fixture with its outer size and thickness in mm, for the bill of materials.</summary>
public sealed record BuildSheetPlate(FixturePlate Kind, double Width, double Height, double Thickness, string PartNumber, string Note);

/// <summary>Everything the build sheet shows, collected by the view model.</summary>
public sealed class BuildSheetData
{
    public string Name { get; init; } = string.Empty;
    public string DeviceName { get; init; } = string.Empty;
    public string DeviceRevision { get; init; } = string.Empty;
    public string Author { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public string? FixtureFile { get; init; }
    public required Board Board { get; init; }
    public required AdapterPinout Pinout { get; init; }
    public required IReadOnlyList<Probe> Probes { get; init; }
    public IReadOnlyList<FixturePart> Parts { get; init; } = [];

    /// <summary>Components in the wiring, for the bill of materials.</summary>
    public IReadOnlyList<FixtureComponent> Components { get; init; } = [];

    /// <summary>Wires besides the probes' own connections, with both ends.</summary>
    public IReadOnlyList<Wire> Wires { get; init; } = [];

    /// <summary>
    /// Number of the first wire of the probes' own connections: these have no number in the Wiring tab and are counted on after
    /// all wires there, also the incomplete ones, so every wire has a number of its own.
    /// </summary>
    public int FirstProbeWireNumber { get; init; } = 1;

    /// <summary>Board layers of the drawings as the user chose them; null for the defaults.</summary>
    public ReportLayerSettings? Layers { get; init; }

    /// <summary>The plates of the fixture with their outline, frame holes and cut-outs in board coordinates, drawn dashed.</summary>
    public IReadOnlyDictionary<FixturePlate, IReadOnlyList<IReadOnlyList<Point2>>> PlateOutlines { get; init; } =
        new Dictionary<FixturePlate, IReadOnlyList<IReadOnlyList<Point2>>>();

    /// <summary>The plates to make, for the bill of materials.</summary>
    public IReadOnlyList<BuildSheetPlate> Plates { get; init; } = [];

    /// <summary>The board lies upside down in the fixture: its top side faces the bottom plates.</summary>
    public bool IsBoardFlipped { get; init; }

    /// <summary>The pressure plate holds the top probes and the push rods; there is no top probe plate.</summary>
    public bool IsTopPlateCombined { get; init; }

    /// <summary>The plate that holds the probes of a side, where the wires go.</summary>
    public FixturePlate ProbePlate(BoardSide side) => FixturePlates.ProbePlate(side, IsBoardFlipped, IsTopPlateCombined);

    /// <summary>The probes in a plate.</summary>
    public List<Probe> ProbesIn(FixturePlate plate) => Probes.Where(p => ProbePlate(p.Side) == plate).ToList();

    /// <summary>The pins and push rods in a plate.</summary>
    public List<FixturePart> PartsIn(FixturePlate plate) => Parts.Where(p => p.Plate == plate).ToList();

    /// <summary>
    /// The openings in a plate: in the moving plate for the bottom probes, in the top probe plate for the push rods.
    /// </summary>
    public List<OpeningCircle> OpeningsIn(FixturePlate plate) => plate switch
    {
        FixturePlate.MovingPlate => ProbesIn(FixturePlate.BottomProbePlate)
            .Where(p => p.Pad is not null && p.HasOpening && p.Opening > 0)
            .Select(p => new OpeningCircle(p.Name, p.Pad!.Position.X, p.Pad.Position.Y, p.Opening)).ToList(),
        FixturePlate.TopProbePlate => Parts.Where(p => p.Opening > 0)
            .Select(p => new OpeningCircle(p.Name, p.BoardX, p.BoardY, p.Opening)).ToList(),
        _ => []
    };
}

/// <summary>
/// PDF for whoever builds the fixture: bill of materials, the probes and pins to fit with a drawing for every plate,
/// then the wiring table from probe to adapter pin with a drawing of every probe plate. A4 landscape, laid out like ATLab's test report.
/// </summary>
public sealed class BuildSheet(BuildSheetData data) : IDocument
{
    private static readonly byte[] Logo = LoadResource("ATLab.FixtureDesigner.Assets.AppIcon.png");

    private static string AppName =>
        Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? "ATLab Fixture Designer";

    private static string AppVersion =>
        Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";

    private readonly DateTime _created = DateTime.Now;

    /// <summary>Keys of the four drawings in the layer settings.</summary>
    public const string AssemblyTop = "assemblyTop";

    public const string AssemblyBottom = "assemblyBottom";
    public const string WiringTop = "wiringTop";
    public const string WiringBottom = "wiringBottom";

    public static string ViewKey(BoardSide plate, bool wiring) => (plate, wiring) switch
    {
        (BoardSide.Top, false) => AssemblyTop,
        (BoardSide.Bottom, false) => AssemblyBottom,
        (BoardSide.Top, true) => WiringTop,
        _ => WiringBottom
    };

    /// <summary>
    /// Layers of a drawing without a choice of the user: the pads, holes and silkscreen of the board side seen, to find
    /// one's way on the board; the assembly drawings also the courtyards of that side, the components the probes, pins
    /// and rods must keep clear of.
    /// </summary>
    public static IReadOnlyCollection<string> DefaultLayers(string view)
    {
        const string topPads = ATLab.Pcb.Controls.LayerColors.TopPads;
        const string bottomPads = ATLab.Pcb.Controls.LayerColors.BottomPads;
        const string holes = ATLab.Pcb.Controls.LayerColors.Holes;
        return view switch
        {
            AssemblyTop => [topPads, holes, "F.SilkS", "F.CrtYd"],
            AssemblyBottom => [bottomPads, holes, "B.SilkS", "B.CrtYd"],
            WiringTop => [topPads, holes, "F.SilkS"],
            _ => [bottomPads, holes, "B.SilkS"]
        };
    }

    public static void Generate(BuildSheetData data, string path)
    {
        var temp = path + ".tmp";
        new BuildSheet(data).GeneratePdf(temp);
        File.Move(temp, path, overwrite: true);
    }

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{L("Report_Title")} – {data.Name}",
        Author = data.Author,
        Creator = AppName,
        CreationDate = _created
    };

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(20);
            page.DefaultTextStyle(t => t.FontSize(9));

            page.Header().Element(ComposeHeader);
            page.Content().Element(ComposeContent);
            page.Footer().Element(ComposeFooter);
        });
    }

    private static string L(string key) => Localizer.Get(key);

    /// <summary>
    /// A length, in the number format of the sheet's language: that of the operating system would differ from the sizes in
    /// the type names, e.g. "92,5 mm" beside "Push rod 2.5 mm".
    /// </summary>
    private static string Mm(double value) => value.ToString("0.##", Localizer.Instance.Culture);

    private void ComposeHeader(IContainer container)
    {
        container.PaddingBottom(12).Row(row =>
        {
            row.ConstantItem(36).Image(Logo).FitWidth();
            row.Spacing(10);
            row.RelativeItem().AlignMiddle().Text($"{L("Report_Title")} – {(data.Name.Length > 0 ? data.Name : data.DeviceName)}")
                .FontSize(18).Bold().FontColor(Colors.Black);
        });
    }

    private void ComposeFooter(IContainer container)
    {
        container.PaddingTop(8).Row(row =>
        {
            row.RelativeItem().Text($"{AppName} – {L("Report_Version")} {AppVersion}").FontSize(8);
            row.RelativeItem().AlignCenter().Text(_created.ToString("g", CultureInfo.CurrentCulture)).FontSize(8);
            row.RelativeItem().AlignRight().Text(text =>
            {
                text.DefaultTextStyle(t => t.FontSize(8));
                text.Span(L("Report_Page"));
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        });
    }

    /// <summary>
    /// In the order of the work: what the fixture is and what to get (bill of materials); the mechanical assembly of
    /// every plate, its probes by type, pins and push rods and its drawing; then the wiring, its table, the probes not
    /// wired and the drawing of every probe plate. A drawing whose probe numbers are too small gets detail pages.
    /// </summary>
    private void ComposeContent(IContainer container)
    {
        container.Column(col =>
        {
            col.Spacing(14);

            col.Item().Row(row =>
            {
                row.Spacing(16);
                row.RelativeItem().Element(ComposeFixtureInfo);
                row.RelativeItem().Element(ComposeBoardInfo);
            });

            if (!string.IsNullOrWhiteSpace(data.Notes))
            {
                col.Item().Column(c =>
                {
                    c.Item().Text(L("Report_Notes")).SemiBold();
                    c.Item().Text(data.Notes);
                });
            }

            // Heading and the start of its table stay together; long tables continue on the next page
            if (BillOfMaterials().Count > 0)
            {
                col.Item().EnsureSpace(90).Column(c =>
                {
                    c.Item().Element(x => Section(x, L("Report_Bom")));
                    c.Item().PaddingTop(6).Element(ComposeBomTable);
                });
            }

            // Assembly: every plate something goes into, from the bottom up; a fixture without probes and parts yet gets
            // the drawings of all its plates
            var plates = data.PlateOutlines.Keys.Order().ToList();
            var filled = plates.Where(p => data.ProbesIn(p).Count > 0 || data.PartsIn(p).Count > 0).ToList();
            foreach (var plate in filled.Count > 0 ? filled : plates)
            {
                var probes = data.ProbesIn(plate);
                var parts = data.PartsIn(plate);
                if (probes.Count == 0 && parts.Count == 0)
                {
                    ComposeDrawings(col, plate, wiring: false);
                    continue;
                }

                // Short tables go on the page of the drawing, unless its probe numbers would then need more detail pages
                var height = PlateTablesHeight(probes, parts);
                var isShort = height <= MaxTablesOnDrawing &&
                              Plan(plate, false, DrawingAreaHeight - height).Details.Count <= Plan(plate, false, DrawingAreaHeight).Details.Count;
                if (!isShort)
                {
                    col.Item().PageBreak();
                    col.Item().Element(c => Section(c, BoardSvg.Caption(plate, wiring: false)));
                    col.Item().Element(c => ComposePlateTables(c, probes, parts));
                }

                ComposeDrawings(col, plate, wiring: false, isShort ? c => ComposePlateTables(c, probes, parts) : null, isShort ? height : 0);
            }

            // Wiring: the table of all wires and the probes not wired, then the probe plate of every side with probes,
            // seen from its outside where the wires go, the bottom one from below
            var wiringPlates = data.Probes.Where(p => p.Pad is not null).Select(p => data.ProbePlate(p.Side)).Distinct().Order().ToList();
            var rows = WiringRows();
            if (rows.Count > 0 || data.Probes.Count > 0)
            {
                col.Item().PageBreak();
                col.Item().Column(c =>
                {
                    c.Spacing(6);
                    c.Item().Element(x => Section(x, L("Report_Wiring")));
                    ComposeWiringTables(c, rows);
                    ComposeNotWired(c);
                });
            }

            foreach (var plate in wiringPlates)
                ComposeDrawings(col, plate, wiring: true);
        });
    }

    /// <summary>The tables of what goes into a plate: its probes, its pins or push rods.</summary>
    private static void ComposePlateTables(IContainer container, IReadOnlyList<Probe> probes, IReadOnlyList<FixturePart> parts)
    {
        container.Column(c =>
        {
            c.Spacing(6);
            if (probes.Count > 0)
            {
                c.Item().Element(x => SubSection(x, L("Report_ProbesByType")));
                c.Item().Element(x => ComposeTypeTable(x, probes));
            }

            if (parts.Count > 0)
            {
                // The rods are in the pressure plate, the pins in the moving plate
                c.Item().Element(x => SubSection(x, L(parts[0].Kind == FixturePartKind.PushRod ? "Board_LegendPushRods" : "Report_Pins")));
                c.Item().Element(x => ComposePartTable(x, parts));
            }
        });
    }

    /// <summary>Tables up to this height (pt) are put on the page of the drawing: about five types.</summary>
    private const float MaxTablesOnDrawing = 140;

    /// <summary>
    /// Height of the tables of a plate (pt), estimated from the lines their texts take; the drawing fills what is really left.
    /// </summary>
    private static float PlateTablesHeight(IReadOnlyList<Probe> probes, IReadOnlyList<FixturePart> parts)
    {
        const float heading = 45; // Name of the table, header row and spacing
        static int Lines(string text, int charsPerLine) => Math.Max(1, (text.Length + charsPerLine - 1) / charsPerLine);
        static float Row(int lines) => 7 + 11 * lines;

        var height = 0f;
        // Without notes their column is left out and the probes get its width
        var probesPerLine = NotesOf(probes).Length > 0 ? 38 : 80;
        if (probes.Count > 0)
            height += heading + probes.GroupBy(p => p.Type).Sum(g =>
                Row(Math.Max(Lines(g.Key?.Name ?? "", 24), Math.Max(Lines(Ranges(g), probesPerLine), Lines(NotesOf(g), 38)))));
        if (parts.Count > 0)
            height += heading + parts.GroupBy(p => (p.Kind, p.Type)).Sum(g =>
                Row(Math.Max(Lines(g.Key.Type?.Name ?? "", 24), Lines(Ranges(g.Select(p => p.Number), FixturePart.Prefix(g.Key.Kind)), 80))));
        return height;
    }

    /// <summary>The notes of single probes, e.g. "P3: long stroke".</summary>
    private static string NotesOf(IEnumerable<Probe> probes) => string.Join(", ",
        probes.Where(p => !string.IsNullOrWhiteSpace(p.Note)).OrderBy(p => p.Number).Select(p => $"{p.Name}: {p.Note.Trim()}"));

    /// <summary>Space between the right-aligned quantity and the hole diameter, so they don't read as one number.</summary>
    private const float HoleIndent = 10;

    /// <summary>A size of a type (mm); "-" if it has none.</summary>
    private static string Size(double? value) => value is > 0 and var v ? Mm(v) : "-";

    /// <summary>Area of the page left to a drawing below its caption, hint and legend (pt), for its scale.</summary>
    private const float DrawingAreaWidth = 800;

    private const float DrawingAreaHeight = 380;

    private BoardDrawing Plan(FixturePlate plate, bool wiring, float areaHeight) =>
        BoardSvg.Plan(data.Board, plate, plate.Side(data.IsBoardFlipped), wiring, data.ProbesIn(plate), wiring ? [] : data.PartsIn(plate),
            wiring ? [] : data.OpeningsIn(plate), data.PlateOutlines.GetValueOrDefault(plate) ?? [], DrawingAreaWidth, areaHeight);

    /// <summary>
    /// The pages with the drawing of a plate: for the assembly with its parts and openings, seen from the side facing the
    /// board, where the receptacles, pins and rods go in; for the wiring with the probes only, seen from the outside. The
    /// whole plate first, its detail areas framed, then a page for every detail.
    /// </summary>
    /// <param name="tables">What to show above the whole drawing, with its height (pt).</param>
    private void ComposeDrawings(ColumnDescriptor col, FixturePlate plate, bool wiring, Action<IContainer>? tables = null, float tablesHeight = 0)
    {
        var side = plate.Side(data.IsBoardFlipped);
        var drawing = Plan(plate, wiring, DrawingAreaHeight - tablesHeight);
        var style = (data.Layers ?? new()).StyleFor(ViewKey(side, wiring), DefaultLayers(ViewKey(side, wiring)));
        var caption = BoardSvg.Caption(plate, wiring);

        foreach (var detail in new DrawingDetail?[] { null }.Concat(drawing.Details))
        {
            var hint = BoardSvg.ViewHint(plate, wiring);
            if (detail is null && drawing.Details.Count > 0)
                hint += ". " + L("Report_DetailHint");

            col.Item().PageBreak();
            col.Item().Element(c => Section(c, detail is null ? caption : Localizer.Format("Report_Detail", detail.Letter, caption)));
            if (detail is null && tables is not null)
                col.Item().Element(tables);
            col.Item().Text(hint).FontColor(Colors.Grey.Darken2);
            col.Item().PaddingTop(4).Element(c => ComposeLegend(c, drawing));
            col.Item().ExtendVertical().AlignCenter().AlignMiddle()
                .Svg(BoardSvg.Render(drawing, data.Board, style, detail)).FitArea();
        }
    }

    /// <summary>
    /// Probe names as ranges in the order of their numbers, e.g. "P1–P4, P7, P9–P12": runs of consecutive numbers are
    /// joined.
    /// </summary>
    private static string Ranges(IEnumerable<Probe> probes) => Ranges(probes.Select(p => p.Number), "P");

    /// <summary>The same for the numbers of any names with a common prefix, e.g. "S" for support pins.</summary>
    private static string Ranges(IEnumerable<int> source, string prefix)
    {
        var numbers = source.Distinct().Order().ToList();
        var parts = new List<string>();
        for (var i = 0; i < numbers.Count;)
        {
            var j = i;
            while (j + 1 < numbers.Count && numbers[j + 1] == numbers[j] + 1)
                j++;
            parts.Add(j == i ? $"{prefix}{numbers[i]}"
                : j == i + 1 ? $"{prefix}{numbers[i]}, {prefix}{numbers[j]}"
                : $"{prefix}{numbers[i]}–{prefix}{numbers[j]}");
            i = j + 1;
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// The probe types of a plate, in the order of the bill of materials, with how many and which probes get them. The
    /// column of the notes is left out if no probe has one.
    /// </summary>
    private static void ComposeTypeTable(IContainer container, IReadOnlyList<Probe> probes)
    {
        var hasNotes = NotesOf(probes).Length > 0;
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(130); // Type
                c.ConstantColumn(50);  // Quantity
                c.ConstantColumn(85);  // Hole
                c.ConstantColumn(90);  // Height above the plate
                c.RelativeColumn();    // Probes
                if (hasNotes)
                    c.RelativeColumn(); // Notes of single probes
                c.ConstantColumn(30);  // Tick
            });

            table.Header(h =>
            {
                foreach (var key in new[] { "Column_ProbeType", "Column_Quantity", "Report_HoleDiameter", "Report_AbovePlate", "Column_Probes", "Column_Note" }.Where(k => hasNotes || k != "Column_Note"))
                    h.Cell().Element(HeaderCell).PaddingLeft(key == "Report_HoleDiameter" ? HoleIndent : 0).Text(L(key)).SemiBold();
                h.Cell().Element(HeaderCell).AlignCenter().Text(L("Column_Done")).SemiBold();
            });

            foreach (var group in probes.GroupBy(p => p.Type).OrderBy(g => g.Key is null).ThenBy(g => g.Key?.Name, StringComparer.CurrentCulture))
            {
                table.Cell().Element(BodyCell).Text(group.Key?.Name ?? L("Report_NoType")).SemiBold();
                table.Cell().Element(BodyCell).AlignRight().Text(group.Count().ToString(CultureInfo.CurrentCulture)).SemiBold();
                table.Cell().Element(BodyCell).PaddingLeft(HoleIndent).Text(Size(group.Key?.DrillDiameter));
                table.Cell().Element(BodyCell).Text(Size(group.Key?.Height));
                table.Cell().Element(BodyCell).Text(Ranges(group));
                if (hasNotes)
                    table.Cell().Element(BodyCell).Text(NotesOf(group));
                table.Cell().Element(TickBox);
            }
        });
    }

    /// <summary>The fixture has probes in two plates: the wires are then listed by plate.</summary>
    private bool HasTwoProbePlates => data.Probes.Select(p => p.Side).Distinct().Count() > 1;

    /// <summary>
    /// The probes no wire goes to, as ranges, to check that none was forgotten; by plate when there are probes in two.
    /// </summary>
    private void ComposeNotWired(ColumnDescriptor col)
    {
        foreach (var group in data.Probes.Where(p => !p.IsWired).GroupBy(p => data.ProbePlate(p.Side)).OrderBy(g => g.Key))
        {
            var label = HasTwoProbePlates
                ? Localizer.Format("Report_NotWiredSide", ViewModels.PlateRow.NameOf(group.Key))
                : L("Report_NotWired");
            col.Item().PaddingTop(4).Text(text =>
            {
                text.Span(label + ": ").SemiBold();
                text.Span(Ranges(group));
            });
        }
    }

    private static void Section(IContainer container, string title)
    {
        container.Column(c =>
        {
            c.Item().Text(title).FontSize(14).SemiBold().FontColor(Colors.Black);
            c.Item().PaddingTop(2).BorderBottom(2).BorderColor(Colors.Grey.Darken1);
        });
    }

    private static void SubSection(IContainer container, string title) =>
        container.Text(title).FontSize(11).SemiBold().FontColor(Colors.Black);

    private static void Fact(ColumnDescriptor col, string label, string? value, float labelWidth = 95)
    {
        col.Item().Row(r =>
        {
            r.ConstantItem(labelWidth).Text(label);
            r.RelativeItem().Text(string.IsNullOrWhiteSpace(value) ? "-" : value).SemiBold();
        });
    }

    private void ComposeFixtureInfo(IContainer container)
    {
        container.Column(col =>
        {
            col.Spacing(4);
            col.Item().Element(c => Section(c, L("Report_Fixture")));
            Fact(col, L("Report_FixtureName"), data.Name);
            Fact(col, L("Report_FixtureFile"), data.FixtureFile is null ? L("Text_Unsaved") : Path.GetFileName(data.FixtureFile));
            Fact(col, L("Report_Author"), data.Author);
            var orientation = new List<string>();
            if (data.IsBoardFlipped)
                orientation.Add(L("Report_BoardFlipped"));
            if (data.Board.Rotation % 360 != 0)
            {
                // Half a turn is the same in both directions
                var isHalfTurn = Math.Abs(data.Board.Rotation % 360) == 180;
                orientation.Add(Localizer.Format(isHalfTurn ? "Report_BoardRotatedHalf" : "Report_BoardRotated",
                    data.Board.Rotation.ToString("0.###", Localizer.Instance.Culture)));
            }

            if (orientation.Count > 0)
                Fact(col, L("Report_Orientation"), string.Join("\n", orientation));
            Fact(col, L("Report_Adapter"), $"{data.Pinout.TestHardware.Name} ({data.Pinout.TestHardware.DeviceId})");

            // Only the sides with probes
            var sides = data.Probes.GroupBy(p => p.Side).OrderBy(g => g.Key).ToList();
            string Name(BoardSide side) => Localizer.Enum(side).ToLower(Localizer.Instance.Culture);
            Fact(col, L("Report_ProbeCount"), sides.Count switch
            {
                0 => "0",
                1 => $"{data.Probes.Count} ({Name(sides[0].Key)})",
                _ => $"{data.Probes.Count} ({string.Join(", ", sides.Select(g => $"{g.Count()} {Name(g.Key)}"))})"
            });
        });
    }

    private void ComposeBoardInfo(IContainer container)
    {
        var board = data.Board;
        container.Column(col =>
        {
            col.Spacing(4);
            col.Item().Element(c => Section(c, L("Report_Board")));
            Fact(col, L("Report_Device"), data.DeviceName);
            Fact(col, L("Report_Revision"), data.DeviceRevision);
            Fact(col, L("Report_BoardFile"), Path.GetFileName(board.FilePath));
            Fact(col, L("Report_BoardSize"), $"{Mm(board.Bounds.Width)} × {Mm(board.Bounds.Height)} mm");
        });
    }

    /// <summary>The symbols of the drawing of a plate with their names, in one or more lines.</summary>
    private static void ComposeLegend(IContainer container, BoardDrawing drawing)
    {
        container.Inlined(inline =>
        {
            inline.HorizontalSpacing(14);
            inline.VerticalSpacing(4);
            foreach (var (symbol, label) in BoardSvg.Legend(drawing))
            {
                inline.Item().Row(row =>
                {
                    row.ConstantItem(10).Height(10).Svg(symbol);
                    row.AutoItem().PaddingLeft(4).Text(label).FontSize(9).FontColor(Colors.Grey.Darken3);
                });
            }
        });
    }

    // The border takes no space of its own: without the padding inside it, the line runs through letters like "g"
    private static IContainer HeaderCell(IContainer c) => c.PaddingHorizontal(3).PaddingTop(3).PaddingBottom(1).BorderBottom(1).BorderColor(Colors.Grey.Darken1).PaddingBottom(2);
    private static IContainer BodyCell(IContainer c) => c.PaddingHorizontal(3).PaddingTop(3).PaddingBottom(1).BorderBottom(1).BorderColor(Colors.Grey.Lighten3).PaddingBottom(2);

    /// <summary>Empty box for ticking off a probe or wire while building.</summary>
    private static void TickBox(IContainer c) =>
        c.Element(BodyCell).AlignCenter().AlignMiddle().PaddingBottom(1).Width(9).Height(9).Border(0.8f).BorderColor(Colors.Grey.Darken2);

    /// <summary>A wire to make: its number and both ends.</summary>
    private sealed record WiringRow(string Name, WireEndpoint From, WireEndpoint To, string Note);

    /// <summary>
    /// Every wire of the fixture: first the wires of the Wiring tab under their names there, then the connections of the
    /// probes, numbered on by plate and pin, so the wires of a plate and the probes of a pin are together.
    /// </summary>
    private List<WiringRow> WiringRows()
    {
        var rows = data.Wires.OrderBy(w => w.Number).Select(w => new WiringRow(w.Name, w.From!, w.To!, w.Note)).ToList();
        var number = data.FirstProbeWireNumber;
        foreach (var (probe, end) in data.Probes.SelectMany(p => p.Connections.Select(e => (Probe: p, End: e)))
                     .OrderBy(c => data.ProbePlate(c.Probe.Side)).ThenBy(c => c.End.Pin is null)
                     .ThenBy(c => c.End.Pin?.SortKey.Row).ThenBy(c => c.End.Pin?.SortKey.Number)
                     .ThenBy(c => c.End.Probe?.Number).ThenBy(c => c.End.Name).ThenBy(c => c.Probe.Number))
            rows.Add(new WiringRow(Wire.NameOf(number++), WireEndpoint.Of(probe), end, probe.WiringNote));

        return rows;
    }

    /// <summary>The plate a wire is made at: that of its probes; null for a wire without a probe or between two plates.</summary>
    private FixturePlate? PlateOf(WiringRow row)
    {
        var plates = new[] { row.From.Probe, row.To.Probe }.OfType<Probe>().Select(p => data.ProbePlate(p.Side)).Distinct().ToList();
        return plates.Count == 1 ? plates[0] : null;
    }

    /// <summary>The wires in one table, or with probes in two plates in a table for each plate and one for the others.</summary>
    private void ComposeWiringTables(ColumnDescriptor col, IReadOnlyList<WiringRow> rows)
    {
        if (!HasTwoProbePlates)
        {
            if (rows.Count > 0)
                col.Item().Element(x => ComposeWiringTable(x, rows));
            return;
        }

        foreach (var group in rows.GroupBy(PlateOf).OrderBy(g => g.Key is null).ThenBy(g => g.Key))
        {
            col.Item().EnsureSpace(70).Column(c =>
            {
                c.Spacing(6);
                c.Item().Element(x => SubSection(x, group.Key is { } plate ? ViewModels.PlateRow.NameOf(plate) : L("Report_OtherWires")));
                c.Item().Element(x => ComposeWiringTable(x, group.ToList()));
            });
        }
    }

    private static void ComposeWiringTable(IContainer container, IReadOnlyList<WiringRow> rows)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(40);  // Wire
                c.RelativeColumn(3);   // From
                c.RelativeColumn(3);   // To
                c.RelativeColumn(2);   // Note
                c.ConstantColumn(30);  // Tick
            });

            table.Header(h =>
            {
                foreach (var key in new[] { "Column_Wire", "Column_From", "Column_To", "Column_Note" })
                    h.Cell().Element(HeaderCell).Text(L(key)).SemiBold();
                h.Cell().Element(HeaderCell).AlignCenter().Text(L("Column_Done")).SemiBold();
            });

            static void End(IContainer cell, WireEndpoint end) => cell.Text(text =>
            {
                text.Span(end.Name).SemiBold();
                text.Span("  " + end.Detail).FontColor(Colors.Grey.Darken2);
            });

            foreach (var row in rows)
            {
                table.Cell().Element(BodyCell).Text(row.Name).SemiBold();
                End(table.Cell().Element(BodyCell), row.From);
                End(table.Cell().Element(BodyCell), row.To);
                table.Cell().Element(BodyCell).Text(row.Note);
                table.Cell().Element(TickBox);
            }
        });
    }

    /// <summary>
    /// A line of the bill of materials: a type of probe, pin or rod and how many of it the fixture needs.
    /// </summary>
    private sealed record BomLine(string Kind, string Type, int Quantity, string Manufacturer, string PartNumber, string Note);

    /// <summary>
    /// The probe types, then the types of the tooling, pre-centering and support pins and push rods, each with the
    /// number in use; probes or parts without a type are counted in a line of their own.
    /// </summary>
    private List<BomLine> BillOfMaterials()
    {
        var lines = new List<BomLine>();
        var probe = L("Report_KindProbe");
        var receptacle = L("Report_KindReceptacle");
        foreach (var group in data.Probes.GroupBy(p => p.Type).OrderBy(g => g.Key is null).ThenBy(g => g.Key?.Name, StringComparer.CurrentCulture))
        {
            if (group.Key is not { } type)
            {
                lines.Add(new BomLine(probe, L("Report_NoType"), group.Count(), "", "", string.Empty));
                continue;
            }

            lines.Add(new BomLine(probe, type.Name, group.Count(), type.Manufacturer, type.PartNumber, type.Note));
            lines.Add(new BomLine(receptacle, type.Name, group.Count(), type.ReceptacleManufacturer, type.ReceptaclePartNumber, string.Empty));
        }

        foreach (var group in data.Parts.GroupBy(p => (p.Kind, p.Type)).OrderBy(g => g.Key.Kind).ThenBy(g => g.Key.Type is null)
                     .ThenBy(g => g.Key.Type?.Name, StringComparer.CurrentCulture))
        {
            var kind = Localizer.Get(FixturePart.KindKey(group.Key.Kind));
            lines.Add(group.Key.Type is { } type
                ? new BomLine(kind, type.Name, group.Count(), type.Manufacturer, type.PartNumber, type.Note)
                : new BomLine(kind, L("Report_NoType"), group.Count(), "", "", string.Empty));
        }

        // The plates, with their size before the note; made to the drawing, so without a manufacturer
        var plate = L("Report_KindPlate");
        foreach (var p in data.Plates)
        {
            var size = $"{Mm(p.Width)} × {Mm(p.Height)} × {Mm(p.Thickness)} mm";
            lines.Add(new BomLine(plate, Localizer.Get("Plate_" + p.Kind), 1, "", p.PartNumber,
                p.Note.Length > 0 ? $"{size}, {p.Note}" : size));
        }

        // Components of the wiring, one line for those that agree in all columns; the
        // designators belong to the wiring tables
        var component = L("Report_KindComponent");
        foreach (var group in data.Components.GroupBy(c => (Description: c.Description.Trim(), Manufacturer: c.Manufacturer.Trim(),
                         PartNumber: c.PartNumber.Trim(), Note: c.Note.Trim()))
                     .OrderBy(g => g.Key.Description, StringComparer.CurrentCulture)
                     .ThenBy(g => g.Key.PartNumber, StringComparer.CurrentCulture))
        {
            var type = group.Key.Description;
            lines.Add(new BomLine(component, type.Length > 0 ? type : "-", group.Count(), group.Key.Manufacturer,
                group.Key.PartNumber, group.Key.Note));
        }

        return lines;
    }

    private void ComposeBomTable(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(110); // Kind
                c.ConstantColumn(130); // Type
                c.ConstantColumn(50);  // Quantity
                c.ConstantColumn(120); // Manufacturer
                c.ConstantColumn(140); // Part number
                c.RelativeColumn();    // Note
            });

            table.Header(h =>
            {
                foreach (var key in new[] { "Column_PartKind", "Column_PartType", "Column_Quantity", "Column_Manufacturer", "Column_PartNumber", "Column_Note" })
                    h.Cell().Element(HeaderCell).Text(L(key)).SemiBold();
            });

            foreach (var line in BillOfMaterials())
            {
                table.Cell().Element(BodyCell).Text(line.Kind);
                table.Cell().Element(BodyCell).Text(line.Type).SemiBold();
                table.Cell().Element(BodyCell).AlignRight().Text(line.Quantity.ToString(CultureInfo.CurrentCulture)).SemiBold();
                table.Cell().Element(BodyCell).Text(line.Manufacturer);
                table.Cell().Element(BodyCell).Text(line.PartNumber);
                table.Cell().Element(BodyCell).Text(line.Note);
            }
        });
    }

    /// <summary>
    /// The types of the tooling, pre-centering and support pins and push rods of a plate, in the order of the bill of
    /// materials, with how many and which parts get them.
    /// </summary>
    private static void ComposePartTable(IContainer container, IReadOnlyList<FixturePart> parts)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(130); // Type
                c.ConstantColumn(50);  // Quantity
                c.ConstantColumn(85);  // Hole
                c.ConstantColumn(90);  // Height above the plate
                c.RelativeColumn();    // Parts
                c.ConstantColumn(30);  // Tick
            });

            table.Header(h =>
            {
                foreach (var key in new[] { "Column_PartType", "Column_Quantity", "Report_HoleDiameter", "Report_AbovePlate", "Column_Parts" })
                    h.Cell().Element(HeaderCell).PaddingLeft(key == "Report_HoleDiameter" ? HoleIndent : 0).Text(L(key)).SemiBold();
                h.Cell().Element(HeaderCell).AlignCenter().Text(L("Column_Done")).SemiBold();
            });

            foreach (var group in parts.GroupBy(p => (p.Kind, p.Type)).OrderBy(g => g.Key.Kind).ThenBy(g => g.Key.Type is null)
                         .ThenBy(g => g.Key.Type?.Name, StringComparer.CurrentCulture))
            {
                table.Cell().Element(BodyCell).Text(group.Key.Type?.Name ??
                    $"{L(FixturePart.KindKey(group.Key.Kind))} ({L("Report_NoType")})").SemiBold();
                table.Cell().Element(BodyCell).AlignRight().Text(group.Count().ToString(CultureInfo.CurrentCulture)).SemiBold();
                table.Cell().Element(BodyCell).PaddingLeft(HoleIndent).Text(Size(group.Key.Type?.DrillDiameter));
                table.Cell().Element(BodyCell).Text(Size(group.Key.Type?.Height));
                table.Cell().Element(BodyCell).Text(Ranges(group.Select(p => p.Number), FixturePart.Prefix(group.Key.Kind)));
                table.Cell().Element(TickBox);
            }
        });
    }

    private static byte[] LoadResource(string name)
    {
        using var stream = typeof(BuildSheet).Assembly.GetManifestResourceStream(name);
        if (stream is null)
            return [];
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}