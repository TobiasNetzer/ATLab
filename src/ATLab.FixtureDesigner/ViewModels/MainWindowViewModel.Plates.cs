using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ATLab.Pcb.Controls;
using ATLab.FixtureDesigner.Fixture;
using ATLab.Pcb.Fixture;
using ATLab.Pcb.Kicad;
using ATLab.Pcb.Rendering;
using ATLab.FixtureDesigner.Localization;
using ATLab.FixtureDesigner.Plates;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.FixtureDesigner.ViewModels;

/// <summary>A format of the manufacturing export, as offered in its dropdown.</summary>
public sealed class ExportFormatOption(string labelKey, string extension, bool forPrinting = false) : ObservableObject
{
    /// <summary>Names the format in the settings.</summary>
    public string Key { get; } = labelKey;

    public string Extension { get; } = extension;

    /// <summary>The parts marked for printing stand on their plate as one solid, instead of having a hole.</summary>
    public bool ForPrinting { get; } = forPrinting;

    public string Label => Localizer.Get(Key);

    public void RefreshText() => OnPropertyChanged(nameof(Label));
}

/// <summary>Probe types, plate files and the layers of the board view.</summary>
public partial class MainWindowViewModel
{
    private readonly HashSet<ProbeType> _observedTypes = [];

    private void InitializePlates()
    {
        // Like the probes: Clear() reports no old items, so compare after every change
        ProbeTypes.CollectionChanged += (_, _) => Sync(ProbeTypes, _observedTypes, OnProbeTypeChanged);

        LibraryTypes = ProbeLibrary.Load();

        foreach (var row in PlateRows)
            row.PropertyChanged += OnPlateRowChanged;

        // New probes and parts learn which way the board lies
        Probes.CollectionChanged += (_, _) => ApplyBoardOrientation();
        Parts.CollectionChanged += (_, _) => ApplyBoardOrientation();

        BuildLayerOptions();
        BuildSheetLayers.Changed += MarkDirty;
        BuildSheetLayers.DefaultSaved += OnBuildSheetLayersDefaultSaved;
    }

    private static void Sync<T>(IEnumerable<T> items, HashSet<T> observed, PropertyChangedEventHandler handler)
        where T : INotifyPropertyChanged
    {
        var current = items.ToHashSet();
        foreach (var item in observed.Where(i => !current.Contains(i)).ToList())
        {
            item.PropertyChanged -= handler;
            observed.Remove(item);
        }

        foreach (var item in current.Where(observed.Add))
            item.PropertyChanged += handler;
    }

    // ----- Probe types -----

    public ObservableCollection<ProbeType> ProbeTypes { get; } = [];

    /// <summary>Type new probes get.</summary>
    [ObservableProperty] private ProbeType? _defaultProbeType;

    partial void OnDefaultProbeTypeChanged(ProbeType? value) => MarkDirty();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveProbeTypeCommand), nameof(SaveTypeToLibraryCommand), nameof(ApplyTypeToAllCommand))]
    private ProbeType? _selectedProbeType;

    /// <summary>Types of the user's library, offered by "Add from library".</summary>
    [ObservableProperty] private IReadOnlyList<ProbeType> _libraryTypes = [];

    private void OnProbeTypeChanged(object? sender, PropertyChangedEventArgs e)
    {
        MarkDirty();
        if (e.PropertyName is nameof(ProbeType.OpeningDiameter) or nameof(ProbeType.DrillDiameter))
        {
            foreach (var probe in Probes.Where(p => p.Type == sender))
                probe.RefreshOpening();
        }

        if (e.PropertyName != nameof(ProbeType.Note))
            RunChecks();
    }

    /// <summary>Type of a probe in a file; the default type if the ID is unknown (or the file has no types).</summary>
    private ProbeType? TypeOf(string? id) => ProbeTypes.FirstOrDefault(t => t.Id == id) ?? DefaultProbeType;

    [RelayCommand]
    private void AddProbeType()
    {
        var template = SelectedProbeType ?? DefaultProbeType;
        var type = template?.Copy(newId: true) ?? new ProbeType();
        type.Name = Localizer.Get("Text_NewProbeType");
        type.Note = string.Empty;
        ProbeTypes.Add(type);
        UseForUntypedProbes(type);
        SelectedProbeType = type;
        MarkDirty();
        RunChecks();
    }

    /// <summary>
    /// The first type of a fixture becomes the type for new probes; probes set before there was a type get it too.
    /// </summary>
    private void UseForUntypedProbes(ProbeType type)
    {
        DefaultProbeType ??= type;

        _isBatchChange = true;
        try
        {
            foreach (var probe in Probes.Where(p => p.Type is null))
                probe.Type = DefaultProbeType;
        }
        finally
        {
            _isBatchChange = false;
        }
    }

    /// <summary>
    /// Removes the type; its probes get the default type (another one if the default is removed), or none if it was the
    /// last type.
    /// </summary>
    [RelayCommand(CanExecute = nameof(HasSelectedProbeType))]
    private void RemoveProbeType()
    {
        if (SelectedProbeType is not { } type)
            return;

        var index = ProbeTypes.IndexOf(type);
        ProbeTypes.Remove(type);
        if (DefaultProbeType == type)
            DefaultProbeType = ProbeTypes.FirstOrDefault();

        _isBatchChange = true;
        try
        {
            foreach (var probe in Probes.Where(p => p.Type == type))
                probe.Type = DefaultProbeType;
        }
        finally
        {
            _isBatchChange = false;
        }

        SelectedProbeType = ProbeTypes.Count == 0 ? null : ProbeTypes[Math.Clamp(index, 0, ProbeTypes.Count - 1)];
        MarkDirty();
        RunChecks();
    }

    private bool HasSelectedProbeType() => SelectedProbeType is not null;

    /// <summary>Gives every probe the selected type, e.g. after choosing the probes for the whole fixture.</summary>
    [RelayCommand(CanExecute = nameof(HasSelectedProbeType))]
    private void ApplyTypeToAll()
    {
        if (SelectedProbeType is not { } type)
            return;

        _isBatchChange = true;
        try
        {
            foreach (var probe in Probes)
                probe.Type = type;
        }
        finally
        {
            _isBatchChange = false;
        }

        RunChecks();
        SetStatus(() => Localizer.Format("Status_TypeApplied", type.Name, Probes.Count));
    }

    /// <summary>Stores the selected type in the user's library, for other fixtures.</summary>
    [RelayCommand(CanExecute = nameof(HasSelectedProbeType))]
    private async Task SaveTypeToLibrary()
    {
        if (SelectedProbeType is not { } type)
            return;

        try
        {
            ProbeLibrary.Store(type);
            LibraryTypes = ProbeLibrary.Load();
            SetStatus(() => Localizer.Format("Status_TypeStored", type.Name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await ShowErrorAsync(Localizer.Get("Error_Library"), ex.Message);
        }
    }

    /// <summary>Adds a type of the library to the fixture, or updates the fixture's copy of it.</summary>
    [RelayCommand]
    private void AddFromLibrary(ProbeType? libraryType)
    {
        if (libraryType is null)
            return;

        if (ProbeTypes.FirstOrDefault(t => t.Id == libraryType.Id) is { } existing)
        {
            existing.Name = libraryType.Name;
            existing.MinPadSize = libraryType.MinPadSize;
            existing.Diameter = libraryType.Diameter;
            existing.DrillDiameter = libraryType.DrillDiameter;
            existing.OpeningDiameter = libraryType.OpeningDiameter;
            existing.Height = libraryType.Height;
            existing.FullTravel = libraryType.FullTravel;
            existing.RecommendedTravel = libraryType.RecommendedTravel;
            existing.MinSpacing = libraryType.MinSpacing;
            existing.ComponentClearance = libraryType.ComponentClearance;
            existing.Manufacturer = libraryType.Manufacturer;
            existing.PartNumber = libraryType.PartNumber;
            existing.ReceptacleManufacturer = libraryType.ReceptacleManufacturer;
            existing.ReceptaclePartNumber = libraryType.ReceptaclePartNumber;
            existing.Note = libraryType.Note;
            SelectedProbeType = existing;
        }
        else
        {
            var copy = libraryType.Copy();
            ProbeTypes.Add(copy);
            UseForUntypedProbes(copy);
            SelectedProbeType = copy;
        }

        MarkDirty();
        RunChecks();
    }

    /// <summary>Deletes a type from the user's library after asking; the fixture keeps its copy.</summary>
    [RelayCommand]
    private async Task DeleteLibraryType(ProbeType? libraryType)
    {
        if (libraryType is null || !await ConfirmLibraryDeleteAsync(libraryType.Name))
            return;

        try
        {
            ProbeLibrary.Remove(libraryType.Id);
            LibraryTypes = ProbeLibrary.Load();
            SetStatus(() => Localizer.Format("Status_LibraryTypeDeleted", libraryType.Name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await ShowErrorAsync(Localizer.Get("Error_Library"), ex.Message);
        }
    }

    private async Task<bool> ConfirmLibraryDeleteAsync(string name) =>
        await AskAsync(Localizer.Get("Dialog_DeleteLibraryTypeTitle"), Localizer.Format("Dialog_DeleteLibraryType", name),
            [new(Localizer.Get("Button_Delete"), DialogResult.Yes, true), new(Localizer.Get("Button_Cancel"), DialogResult.Cancel)])
        == DialogResult.Yes;

    // ----- Plates -----

    /// <summary>The plates of a fixture from the bottom up; the top probe plate only counts with top probes.</summary>
    public IReadOnlyList<PlateRow> PlateRows { get; } = Enum.GetValues<FixturePlate>().Select(p => new PlateRow(p)).ToList();

    private PlateRow RowOf(FixturePlate plate) => PlateRows.First(r => r.Plate == plate);

    /// <summary>
    /// The board lies upside down in the fixture: its top side faces the bottom probe plate and the moving plate, its
    /// bottom side the top probe plate and the pressure plate.
    /// </summary>
    [ObservableProperty] private bool _isBoardFlipped;

    partial void OnIsBoardFlippedChanged(bool value)
    {
        ApplyBoardOrientation();
        MarkDirty();
        RunChecks();
    }

    /// <summary>Height of the tallest component on the side the push rods press on, in mm; 0 if not entered.</summary>
    [ObservableProperty] private double _tallestComponent;

    partial void OnTallestComponentChanged(double value)
    {
        MarkDirty();
        RunChecks();
    }

    /// <summary>
    /// Degrees the board is turned in the fixture from how it is drawn in KiCad, counterclockwise as seen from the top.
    /// The probes, pins and push rods turn with it; the plates with a fixed size or an imported outline do not.
    /// </summary>
    [ObservableProperty] private double _boardRotation;

    partial void OnBoardRotationChanged(double value)
    {
        if (!_isLoading && Board is not null)
            RotateBoard(value);
    }

    /// <summary>Texts that would be upside down on the turned board are turned over to stay readable; else they turn like everything else.</summary>
    [ObservableProperty] private bool _keepBoardTextsUpright;

    partial void OnKeepBoardTextsUprightChanged(bool value)
    {
        if (!_isLoading && Board is not null)
            RotateBoard(BoardRotation);
    }

    // The buttons turn the board as it is seen: the bottom view is mirrored, so it turns the other way there
    [RelayCommand(CanExecute = nameof(CanEditProbes))]
    private void RotateBoardLeft() => BoardRotation = (BoardRotation + (IsTopView ? 90 : -90)) % 360;

    [RelayCommand(CanExecute = nameof(CanEditProbes))]
    private void RotateBoardRight() => BoardRotation = (BoardRotation + (IsTopView ? -90 : 90)) % 360;

    /// <summary>The turned board has pads of its own: the probes, the parts and the selection move over to it.</summary>
    private void RotateBoard(double degrees)
    {
        var previous = Board!;
        var board = previous.WithRotation(degrees, KeepBoardTextsUpright);
        Point2 Turn(Point2 p) => previous.ToKicad(p).Rotate(degrees);

        var selectedPad = SelectedPad;
        var selectedProbe = SelectedProbe;
        var testPointsOnly = TestPointsOnly;

        Board = board;
        foreach (var probe in Probes)
            Resolve(probe, probe.Pad is { } pad ? board.FindPad(pad.Key, Turn(pad.Position)) : null);

        _isSyncingPart = true;
        try
        {
            foreach (var part in Parts)
                part.MoveTo(Turn(new Point2(part.BoardX, part.BoardY)));
        }
        finally
        {
            _isSyncingPart = false;
        }

        ResolveParts();
        BuildPadRows();
        TestPointsOnly = testPointsOnly;
        SelectedPad = selectedPad is null ? null : board.FindPad(selectedPad.Key, Turn(selectedPad.Position));
        SelectedProbe = selectedProbe;
        MarkDirty();
        RunChecks();
    }

    /// <summary>
    /// One plate above the board holds the top probes and the push rods: the pressure plate, without a top probe plate
    /// and its openings for the push rods. Only makes a difference when there are probes from above.
    /// </summary>
    [ObservableProperty] private bool _isTopPlateCombined;

    partial void OnIsTopPlateCombinedChanged(bool value)
    {
        MarkDirty();
        RunChecks();
    }

    private void ApplyBoardOrientation()
    {
        foreach (var probe in Probes)
            probe.IsBoardFlipped = IsBoardFlipped;
        foreach (var part in Parts)
            part.IsBoardFlipped = IsBoardFlipped;
    }

    private void OnPlateRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not PlateRow row)
            return;

        switch (e.PropertyName)
        {
            case nameof(PlateRow.HasOwnOutline):
                OnOwnOutlineChanged(row);
                break;
            case nameof(PlateRow.Thickness) when !_isApplyingOutline:
                OnHeightChanged();
                break;
            case nameof(PlateRow.PartNumber) or nameof(PlateRow.Note):
                MarkDirty();
                break;
            case nameof(PlateRow.IsExported) or nameof(PlateRow.IsPresent):
                ExportPlatesCommand.NotifyCanExecuteChanged();
                break;
        }
    }

    // ----- What the export writes -----

    public IReadOnlyList<ExportFormatOption> ExportFormats { get; } =
    [
        new("Export_Dxf", ".dxf"),
        new("Export_Svg", ".svg"),
        new("Export_Step", ".step"),
        new("Export_Print", ".step", forPrinting: true)
    ];

    private ExportFormatOption? _selectedExportFormat;

    /// <summary>
    /// The format the export writes, kept in the settings for the next start. A dropdown clears its selection when its
    /// flyout closes, which is ignored.
    /// </summary>
    public ExportFormatOption SelectedExportFormat
    {
        get => _selectedExportFormat ?? ExportFormats[0];
        set
        {
            if (value is null || !SetProperty(ref _selectedExportFormat, value) || _settings is null)
                return;

            _settings.ExportFormat = value.Key;
            _settings.Save();
        }
    }

    private bool CanExportPlates() => Board is not null && PlateRows.Any(r => r.IsPresent && r.IsExported);

    private List<Plate> BuildPlates(bool forPrinting = false) =>
        Plate.Build(Board!, Probes, CurrentOutline, Parts, IsBoardFlipped, IsTopPlateCombined, forPrinting);

    private void UpdatePlateSummary(IReadOnlyList<Plate>? plates = null)
    {
        if (Board is null)
        {
            foreach (var row in PlateRows)
            {
                row.IsPresent = false;
                row.Summary = string.Empty;
            }

            return;
        }

        plates ??= BuildPlates();
        UpdateOutlineState();
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        foreach (var row in PlateRows)
        {
            var plate = plates.FirstOrDefault(p => p.Kind == row.Plate);
            row.IsPresent = plate is not null;
            row.Summary = plate is not null ? PlateSummaryOf(plate, culture)
                : Localizer.Get(IsTopPlateCombined && Probes.Any(p => p.Side != FixturePlates.DownSide(IsBoardFlipped))
                    ? "Text_PlateCombined"
                    : "Text_PlateNotNeeded");
        }
    }

    /// <summary>Size of the plate and what it has, e.g. "169.0 × 119.6 mm, 12 probe holes, 2 frame holes".</summary>
    private static string PlateSummaryOf(Plate plate, System.Globalization.CultureInfo culture)
    {
        var parts = new List<string> { Localizer.Format("Text_PlateSize", plate.Width.ToString("0.0", culture), plate.Height.ToString("0.0", culture)) };
        foreach (var (count, key) in new[]
                 {
                     (plate.Holes.Count(h => h.Kind == PlateHoleKind.Probe), "Text_PlateProbeHoles"),
                     (plate.Holes.Count(h => h.Kind is PlateHoleKind.ProbeOpening or PlateHoleKind.PushRodOpening), "Text_PlateOpenings"),
                     (plate.MergedOpenings.Count, "Text_PlateMergedOpenings"),
                     (plate.Holes.Count(h => h.Kind is PlateHoleKind.ToolingPin or PlateHoleKind.PreCenteringPin or PlateHoleKind.SupportPin
                         or PlateHoleKind.PushRod), "Text_PlatePartHoles"),
                     (plate.Holes.Count(h => h.Kind == PlateHoleKind.Frame && h.Pocket is null), "Text_PlateFrameHoles"),
                     (plate.Cutouts.Count(c => c.Pocket is null), "Text_PlateCutouts"),
                     (plate.Holes.Count(h => h.Pocket is not null) + plate.Cutouts.Count(c => c.Pocket is not null), "Text_PlatePockets")
                 })
        {
            if (count > 0)
                parts.Add(Localizer.Format(key, count));
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// Writes the chosen plates in the chosen format into a folder: drawing (DXF or SVG), 3D model (STEP), or STEP for a
    /// 3D printer. Plates with overlapping holes or holes at the edge are not written, since they cannot be made as drawn.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanExportPlates))]
    private async Task ExportPlates()
    {
        if (Dialogs is null || Board is null)
            return;

        var format = SelectedExportFormat;
        if (format.ForPrinting && !Parts.Any(p => p.Type is { IsPrinted: true }))
        {
            await ShowErrorAsync(Localizer.Get("Error_Plates"), Localizer.Get("Text_NoPrintedParts"));
            return;
        }

        var plates = BuildPlates(format.ForPrinting).Where(p => RowOf(p.Kind).IsExported).ToList();
        if (plates.Count == 0)
        {
            await ShowErrorAsync(Localizer.Get("Error_Plates"), Localizer.Get("Text_NoPlates"));
            return;
        }

        var problems = plates.SelectMany(p => p.Problems.Select(problem => $"{PlateRow.NameOf(p.Kind)}: {problem.Message}")).ToList();
        if (problems.Count > 0)
        {
            await ShowErrorAsync(Localizer.Get("Error_Plates"),
                Localizer.Format("Error_PlateProblems", string.Join("\n", problems.Take(12)) + (problems.Count > 12 ? "\n…" : "")));
            return;
        }

        if (await Dialogs.OpenFolderAsync(Localizer.Get("Dialog_PlateFolder")) is not { } folder)
            return;

        var baseName = SafeFileName(FixturePath is not null ? Path.GetFileNameWithoutExtension(FixturePath) : Name.Length > 0 ? Name : "Fixture");
        var nameSuffix = format.ForPrinting ? Localizer.Get("File_PrintSuffix") : string.Empty;
        var files = plates.Select(p =>
        {
            var name = $"{baseName} - {Localizer.Get("File_" + p.Kind)}{nameSuffix}";
            return (Plate: p, Name: name, Path: Path.Combine(folder, name + format.Extension));
        }).ToList();

        var existing = files.Where(f => File.Exists(f.Path)).ToList();
        if (existing.Count > 0)
        {
            var choice = await AskAsync(Localizer.Get("Dialog_OverwriteTitle"),
                Localizer.Format("Dialog_Overwrite", string.Join("\n", existing.Select(f => Path.GetFileName(f.Path)))),
                [new(Localizer.Get("Button_Overwrite"), DialogResult.Yes, true), new(Localizer.Get("Button_Cancel"), DialogResult.Cancel)]);
            if (choice != DialogResult.Yes)
                return;
        }

        try
        {
            var thickness = PlateThicknesses;
            await Task.Run(() =>
            {
                foreach (var (plate, name, path) in files)
                {
                    if (path.EndsWith(".dxf", StringComparison.Ordinal))
                        DxfWriter.Save(plate, path);
                    else if (path.EndsWith(".svg", StringComparison.Ordinal))
                        SvgWriter.Save(plate, path);
                    else
                        StepWriter.Save(plate, thickness[plate.Kind], name, path);
                }
            });
            SetStatus(() => Localizer.Format("Status_PlatesSaved", files.Count, folder));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await ShowErrorAsync(Localizer.Get("Error_Plates"), ex.Message);
        }
    }

    // ----- File -----

    /// <summary>A new fixture: no types yet, the default plate settings.</summary>
    private void ResetPlates()
    {
        ProbeTypes.Clear();
        LibraryTypes = ProbeLibrary.Load();
        DefaultProbeType = null;
        SelectedProbeType = null;
        IsBoardFlipped = false;
        BoardRotation = 0;
        KeepBoardTextsUpright = false;
        TallestComponent = 0;
        IsTopPlateCombined = false;
        LoadThicknesses(null);
        LoadPlateDetails(null);
        LoadHeights(null, 0);
        ResetOutline();
        ResetParts();
        _buildSheetLayerSettings = new();
        LoadBuildSheetLayers();
    }

    /// <summary>Types, parts and plate settings of a file; the library is only offered, never added by itself.</summary>
    private void LoadPlates(FixtureFile file, string fixturePath)
    {
        ProbeTypes.Clear();
        LibraryTypes = ProbeLibrary.Load();

        foreach (var type in file.ProbeTypes)
            ProbeTypes.Add(type);
        DefaultProbeType = ProbeTypes.FirstOrDefault(t => t.Id == file.DefaultProbeType) ?? ProbeTypes.FirstOrDefault();
        SelectedProbeType = ProbeTypes.FirstOrDefault();

        IsBoardFlipped = file.IsBoardFlipped;
        BoardRotation = file.BoardRotation;
        KeepBoardTextsUpright = file.KeepBoardTextsUpright;
        TallestComponent = file.TallestComponent;
        IsTopPlateCombined = file.IsTopPlateCombined;
        LoadThicknesses(file.PlateThicknesses);
        LoadPlateDetails(file.PlateDetails);
        LoadHeights(file.PlateDistances, file.TallestComponentBelow);
        LoadOutline(file.PlateOutline, file.OwnPlateOutlines, fixturePath);
        LoadParts(file);
        _buildSheetLayerSettings = file.BuildSheetLayers?.Copy() ?? new();
        LoadBuildSheetLayers();
    }

    /// <summary>The thickness of every plate, the default for a plate the file does not list; every plate is exported again.</summary>
    private void LoadThicknesses(IReadOnlyDictionary<FixturePlate, double>? thicknesses)
    {
        _isApplyingOutline = true;
        try
        {
            foreach (var row in PlateRows)
            {
                row.Thickness = thicknesses?.TryGetValue(row.Plate, out var t) == true && t > 0 ? t : FixtureFile.DefaultPlateThickness;
                row.IsExported = true;
            }
        }
        finally
        {
            _isApplyingOutline = false;
        }
    }

    private void LoadPlateDetails(IReadOnlyDictionary<FixturePlate, PlateDetails>? details)
    {
        foreach (var row in PlateRows)
        {
            var entry = details?.GetValueOrDefault(row.Plate);
            row.PartNumber = entry?.PartNumber ?? string.Empty;
            row.Note = entry?.Note ?? string.Empty;
        }
    }

    /// <summary>The part numbers and notes, only of plates that have one; null if none has.</summary>
    private Dictionary<FixturePlate, PlateDetails>? SavePlateDetails()
    {
        var details = PlateRows
            .Select(r => (r.Plate, Details: new PlateDetails { PartNumber = r.PartNumber?.Trim() ?? "", Note = r.Note?.Trim() ?? "" }))
            .Where(d => d.Details.PartNumber.Length > 0 || d.Details.Note.Length > 0)
            .ToDictionary(d => d.Plate, d => d.Details);
        return details.Count > 0 ? details : null;
    }

    private void SavePlates(FixtureFile file, string fixturePath)
    {
        file.ProbeTypes = ProbeTypes.ToList();
        file.DefaultProbeType = DefaultProbeType?.Id;
        file.IsBoardFlipped = IsBoardFlipped;
        file.BoardRotation = BoardRotation;
        file.KeepBoardTextsUpright = KeepBoardTextsUpright;
        file.TallestComponent = TallestComponent;
        file.IsTopPlateCombined = IsTopPlateCombined;
        SaveHeights(file);
        file.PlateThicknesses = PlateRows.ToDictionary(r => r.Plate, r => r.Thickness);
        file.PlateDetails = SavePlateDetails();
        (file.PlateOutline, file.OwnPlateOutlines) = SaveOutline(fixturePath);
        file.BuildSheetLayers = BuildSheetLayers.Settings.Copy();
        SaveParts(file);
    }

    // ----- Layers of the build sheet -----

    /// <summary>
    /// Layers of the build sheet drawings: drawn when the plate faces the top or the bottom side, with their order,
    /// color and opacity, like the board pictures of ATLab's test report. Kept in the fixture.
    /// </summary>
    public ReportLayerList BuildSheetLayers { get; } = new(name => name switch
        {
            ATLab.Pcb.Controls.LayerColors.TopPads => Localizer.Get("Layer_TopPads"),
            ATLab.Pcb.Controls.LayerColors.BottomPads => Localizer.Get("Layer_BottomPads"),
            ATLab.Pcb.Controls.LayerColors.Holes => Localizer.Get("Layer_Holes"),
            _ => name
        },
        [
            SheetView(Reporting.BuildSheet.AssemblyTop, "LayerView_AssemblyTop", "Report_AssemblyTop"),
            SheetView(Reporting.BuildSheet.AssemblyBottom, "LayerView_AssemblyBottom", "Report_AssemblyBottom"),
            SheetView(Reporting.BuildSheet.WiringTop, "LayerView_WiringTop", "Report_WiringTop"),
            SheetView(Reporting.BuildSheet.WiringBottom, "LayerView_WiringBottom", "Report_WiringBottom")
        ]);

    private static ReportLayerView SheetView(string key, string label, string toolTip) =>
        new(key, () => Localizer.Get(label), Reporting.BuildSheet.DefaultLayers(key), () => Localizer.Get(toolTip));

    private ReportLayerSettings _buildSheetLayerSettings = new();

    private void LoadBuildSheetLayers()
    {
        BuildSheetLayers.UserDefault = _settings?.DefaultBuildSheetLayers;
        BuildSheetLayers.Load(Board, _buildSheetLayerSettings);
    }

    /// <summary>"Save as default": kept in the Designer's settings for new fixtures.</summary>
    private void OnBuildSheetLayersDefaultSaved(ReportLayerSettings layers)
    {
        if (_settings is null)
            return;

        _settings.DefaultBuildSheetLayers = layers;
        _settings.Save();
        SetStatus(() => Localizer.Get("Status_LayersDefaultSaved"));
    }

    // ----- Layers of the board view -----

    /// <summary>Layers a new installation shows: pads, holes and the silkscreen.</summary>
    private static readonly string[] DefaultLayers = [ATLab.Pcb.Controls.LayerColors.TopPads, ATLab.Pcb.Controls.LayerColors.BottomPads, ATLab.Pcb.Controls.LayerColors.Holes, "F.SilkS", "B.SilkS"];

    public ObservableCollection<LayerOption> LayerOptions { get; } = [];

    [ObservableProperty] private ISet<string>? _visibleLayers;

    /// <summary>Colors the user chose for KiCad layers, for the board view.</summary>
    [ObservableProperty] private IReadOnlyDictionary<string, Avalonia.Media.Color>? _layerColors;

    /// <summary>The layers of the board, plus pads and holes; visibility and colors as last chosen by the user.</summary>
    private void BuildLayerOptions()
    {
        var visible = (_settings?.VisibleLayers ?? [.. DefaultLayers]).ToHashSet();
        _layerColorHex = _settings?.LayerColors is { } stored ? new(stored) : [];
        LayerColors = ATLab.Pcb.Controls.LayerColors.Parse(_layerColorHex);
        LayerOptions.Clear();

        var names = new List<string> { ATLab.Pcb.Controls.LayerColors.TopPads, ATLab.Pcb.Controls.LayerColors.BottomPads, ATLab.Pcb.Controls.LayerColors.Holes };
        names.AddRange(Board?.Layers ?? []);
        foreach (var name in names)
        {
            var option = new LayerOption(name, IsDarkMode) { IsVisible = visible.Contains(name) };
            ApplyColors(option, IsDarkMode, LayerColors);
            option.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(LayerOption.IsVisible))
                    OnLayerVisibilityChanged();
                else if (e.PropertyName == nameof(LayerOption.Color) && !option.IsSettingColor)
                    OnLayerColorChanged(option.Name, option.Color);
            };
            LayerOptions.Add(option);
        }

        VisibleLayers = visible;
    }

    partial void OnBoardChanged(Board? value)
    {
        BuildLayerOptions();
        LoadBuildSheetLayers();
        OnPropertyChanged(nameof(OutlineLayerNames));
    }

    private void OnLayerVisibilityChanged()
    {
        // Layers this board does not have keep their setting for other boards
        var visible = (_settings?.VisibleLayers ?? [.. DefaultLayers]).ToHashSet();
        foreach (var option in LayerOptions)
        {
            if (option.IsVisible)
                visible.Add(option.Name);
            else
                visible.Remove(option.Name);
        }

        VisibleLayers = visible;
        if (_settings is not null)
        {
            _settings.VisibleLayers = visible.Order().ToList();
            _settings.Save();
        }
    }

    [RelayCommand]
    private void ShowAllLayers(bool visible)
    {
        foreach (var option in LayerOptions)
            option.IsVisible = visible || option.Name is ATLab.Pcb.Controls.LayerColors.TopPads or ATLab.Pcb.Controls.LayerColors.BottomPads or ATLab.Pcb.Controls.LayerColors.Holes;
    }

    /// <summary>Colors of the layer list follow the theme; chosen colors stay.</summary>
    private void UpdateLayerColors(bool dark)
    {
        foreach (var option in LayerOptions)
            ApplyColors(option, dark, LayerColors);
    }

    /// <summary>A layer color chosen by the user, kept in the Designer's settings; the default color is not stored.</summary>
    private void OnLayerColorChanged(string key, Avalonia.Media.Color color)
    {
        if (color == ATLab.Pcb.Controls.LayerColors.Get(key, IsDarkMode))
            _layerColorHex.Remove(key);
        else
            _layerColorHex[key] = ATLab.Pcb.Controls.LayerColors.ToHex(color);
        LayerColors = ATLab.Pcb.Controls.LayerColors.Parse(_layerColorHex);
        if (_settings is null)
            return;

        _settings.LayerColors = _layerColorHex.Count > 0 ? new(_layerColorHex) : null;

        // The picker changes the color continuously while dragging; the file is written once it rests
        _saveLayerColorsTimer ??= new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(600), Avalonia.Threading.DispatcherPriority.Background,
            (_, _) =>
            {
                _saveLayerColorsTimer!.Stop();
                _settings.Save();
            });
        _saveLayerColorsTimer.Stop();
        _saveLayerColorsTimer.Start();
    }

    private Avalonia.Threading.DispatcherTimer? _saveLayerColorsTimer;

    /// <summary>The chosen colors as stored ("#RRGGBB").</summary>
    private Dictionary<string, string> _layerColorHex = [];

    /// <summary>The color of a layer from the user's choice, else the theme's.</summary>
    private static void ApplyColors(LayerOption option, bool dark, IReadOnlyDictionary<string, Avalonia.Media.Color>? chosen) =>
        option.SetColor(ATLab.Pcb.Controls.LayerColors.Get(option.Name, dark, chosen));

    /// <summary>All layers back to their default colors.</summary>
    [RelayCommand]
    private void ResetLayerColors()
    {
        _layerColorHex.Clear();
        if (_settings is not null)
        {
            _settings.LayerColors = null;
            _settings.Save();
        }

        LayerColors = null;
        UpdateLayerColors(IsDarkMode);
    }
}

/// <summary>Layer in the layer list of the board view.</summary>
public partial class LayerOption : ObservableObject
{
    public LayerOption(string name, bool dark)
    {
        Name = name;
        _color = ATLab.Pcb.Controls.LayerColors.Get(name, dark);
    }

    public string Name { get; }

    /// <summary>KiCad name of the layer; the pseudo layers in the current language.</summary>
    public string Display => Name switch
    {
        ATLab.Pcb.Controls.LayerColors.TopPads => Localizer.Get("Layer_TopPads"),
        ATLab.Pcb.Controls.LayerColors.BottomPads => Localizer.Get("Layer_BottomPads"),
        ATLab.Pcb.Controls.LayerColors.Holes => Localizer.Get("Layer_Holes"),
        _ => Name
    };

    /// <summary>What the layer contains, e.g. "Top copper".</summary>
    public string Description => Name.StartsWith('@')
        ? string.Empty
        : Name.StartsWith("In", StringComparison.Ordinal) && Name.EndsWith(".Cu", StringComparison.Ordinal)
            ? Localizer.Format("Layer_Inner", Name[2..^3])
            : Localizer.Get("Layer_" + Name.Replace(".", "_")) is { } text && !text.StartsWith('[') ? text : string.Empty;

    [ObservableProperty] private bool _isVisible;

    /// <summary>Color of the layer in the board view; the color picker sets it, only for KiCad layers.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Brush))]
    private Avalonia.Media.Color _color;

    public Avalonia.Media.IBrush Brush => new Avalonia.Media.SolidColorBrush(Color);

    /// <summary>True while the color comes from the theme or the settings, not from the user.</summary>
    public bool IsSettingColor { get; private set; }

    /// <summary>A color from the theme or the settings, not a choice of the user.</summary>
    public void SetColor(Avalonia.Media.Color color)
    {
        IsSettingColor = true;
        try
        {
            Color = color;
        }
        finally
        {
            IsSettingColor = false;
        }
    }

    partial void OnColorChanged(Avalonia.Media.Color value)
    {
        if (value.A != 255)
            Color = Avalonia.Media.Color.FromRgb(value.R, value.G, value.B);
    }

    public void RefreshText()
    {
        OnPropertyChanged(nameof(Display));
        OnPropertyChanged(nameof(Description));
    }
}