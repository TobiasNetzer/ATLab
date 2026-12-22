using System.Collections.Generic;
using System.Linq;
using ATLab.FixtureDesigner.Controls;
using ATLab.FixtureDesigner.Fixture;
using ATLab.FixtureDesigner.Plates;
using ATLab.Pcb.Fixture;
using ATLab.Pcb.Kicad;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.FixtureDesigner.ViewModels;

/// <summary>The heights in the fixture: distances between the plates, and the travel of the probes that follows from them.</summary>
public partial class MainWindowViewModel
{
    /// <summary>Bottom probe plate to moving plate, open, in mm; null if not entered.</summary>
    [ObservableProperty] private double? _distanceBottomOpen;

    partial void OnDistanceBottomOpenChanged(double? value) => OnHeightChanged();

    /// <summary>Bottom probe plate to moving plate, closed, in mm; null if not entered.</summary>
    [ObservableProperty] private double? _distanceBottomClosed;

    partial void OnDistanceBottomClosedChanged(double? value) => OnHeightChanged();

    /// <summary>Moving plate to top probe plate, closed, in mm; null if not entered.</summary>
    [ObservableProperty] private double? _distanceMovingToTopProbe;

    partial void OnDistanceMovingToTopProbeChanged(double? value) => OnHeightChanged();

    /// <summary>Top probe plate to pressure plate, closed, in mm; null if not entered.</summary>
    [ObservableProperty] private double? _distanceTopProbeToPressure;

    partial void OnDistanceTopProbeToPressureChanged(double? value) => OnHeightChanged();

    /// <summary>Moving plate to pressure plate, closed, in mm; null if not entered.</summary>
    [ObservableProperty] private double? _distanceMovingToPressure;

    partial void OnDistanceMovingToPressureChanged(double? value) => OnHeightChanged();

    /// <summary>Height of the tallest component on the side facing the moving plate, in mm; 0 if not entered.</summary>
    [ObservableProperty] private double _tallestComponentBelow;

    partial void OnTallestComponentBelowChanged(double value) => OnHeightChanged();

    private void OnHeightChanged()
    {
        MarkDirty();
        if (!_isLoading)
            RunChecks();
    }

    /// <summary>The fixture has a top probe plate, so the distances above the board are those to and from it.</summary>
    [ObservableProperty] private bool _hasTopProbePlate;

    /// <summary>The plates, the board and the probes for the side view.</summary>
    [ObservableProperty] private StackUp? _heights;

    /// <summary>The side view has all it needs.</summary>
    [ObservableProperty] private bool _canDrawHeights;

    /// <summary>Where the board rests and the travel of every probe type, in words.</summary>
    [ObservableProperty] private IReadOnlyList<string> _heightResults = [];

    private PlateDistances CurrentDistances => new()
    {
        BottomOpen = DistanceBottomOpen,
        BottomClosed = DistanceBottomClosed,
        MovingToTopProbe = DistanceMovingToTopProbe,
        TopProbeToPressure = DistanceTopProbeToPressure,
        MovingToPressure = DistanceMovingToPressure
    };

    private Dictionary<FixturePlate, double> PlateThicknesses =>
        PlateRows.ToDictionary(r => r.Plate, r => r.Thickness > 0 ? r.Thickness : FixtureFile.DefaultPlateThickness);

    private StackUp BuildStackUp(Board board) => StackUp.Build(Probes, Parts, CurrentDistances, PlateThicknesses, board.Thickness,
        Plate.PlatesOf(Probes, IsBoardFlipped, IsTopPlateCombined).Contains(FixturePlate.TopProbePlate));

    private void UpdateHeights(StackUp? stackUp)
    {
        HasTopProbePlate = stackUp?.HasTopProbePlate ?? false;
        Heights = stackUp;
        CanDrawHeights = StackUpDrawing.CanDraw(stackUp);
        HeightResults = stackUp is null ? [] : HeightChecks.Describe(stackUp);
    }

    private void LoadHeights(PlateDistances? distances, double tallestComponentBelow)
    {
        DistanceBottomOpen = distances?.BottomOpen;
        DistanceBottomClosed = distances?.BottomClosed;
        DistanceMovingToTopProbe = distances?.MovingToTopProbe;
        DistanceTopProbeToPressure = distances?.TopProbeToPressure;
        DistanceMovingToPressure = distances?.MovingToPressure;
        TallestComponentBelow = tallestComponentBelow;
    }

    private void SaveHeights(FixtureFile file)
    {
        file.PlateDistances = CurrentDistances is var distances && distances != new PlateDistances() ? distances : null;
        file.TallestComponentBelow = TallestComponentBelow;
    }
}
