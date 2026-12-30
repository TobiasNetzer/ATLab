using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using ATLab.Enums;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>A function of the selection list.</summary>
public sealed record MultimeterFunctionItem(MultimeterFunction Function, string Display);

/// <summary>A range of the selection list; null for auto range.</summary>
public sealed record MultimeterRangeItem(double? Value, string Display);

/// <summary>A value of an option with its display text.</summary>
public sealed record MultimeterOptionValueItem(string Value, string Display);

/// <summary>One option row of the editor, e.g. NPLC with its values.</summary>
public sealed partial class MultimeterOptionRow : ObservableObject
{
    private readonly MultimeterStepConfig _config;

    public MultimeterOptionRow(MultimeterStepConfig config, MultimeterOptionCapability option, string label,
        List<MultimeterOptionValueItem> values)
    {
        _config = config;
        Id = option.Id;
        Label = label;
        Values = values;
        var current = config.Options.TryGetValue(option.Id, out var stored) ? stored : option.Default;
        _selected = values.FirstOrDefault(v => string.Equals(v.Value, current, StringComparison.OrdinalIgnoreCase))
                    ?? values.FirstOrDefault(v => v.Value == option.Default)
                    ?? values[0];
    }

    public string Id { get; }
    public string Label { get; }
    public List<MultimeterOptionValueItem> Values { get; }

    [ObservableProperty]
    private MultimeterOptionValueItem _selected;

    partial void OnSelectedChanged(MultimeterOptionValueItem value)
    {
        // The ComboBox clears its selection while another step is loaded
        if (value != null!)
            _config.SetOption(Id, value.Value);
    }
}

/// <summary>
/// Step editor for the Multimeter source: device, function, range and the options the device's profile offers for
/// the function (e.g. NPLC, input impedance).
/// </summary>
public partial class MultimeterStepEditorViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly ProjectModel _projectModel;
    private readonly IInstrumentProvider _instruments;
    private bool _isLoading;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private TestStep? _testStep;

    /// <summary>Devices of the Device Manager that have a multimeter profile.</summary>
    public ObservableCollection<Device> MultimeterDevices { get; } = new();

    public List<MultimeterFunctionItem> Functions { get; private set; } = [];

    public List<MultimeterRangeItem> Ranges { get; private set; } = [];

    public List<MultimeterOptionRow> Options { get; private set; } = [];

    public MultimeterStepEditorViewModel(ISettingsService settingsService, ProjectModel projectModel, IInstrumentProvider instruments)
    {
        _settingsService = settingsService;
        _projectModel = projectModel;
        _instruments = instruments;

        IsExpanded = settingsService.Settings.IsMultimeterEditorExpanded;

        projectModel.Devices.CollectionChanged += OnDevicesChanged;
        foreach (var device in projectModel.Devices)
            device.PropertyChanged += OnDeviceChanged;
        RebuildDevices();

        LocalizationService.Instance.PropertyChanged += (_, _) => Rebuild();
    }

    partial void OnIsExpandedChanged(bool value) => _settingsService.Settings.IsMultimeterEditorExpanded = value;

    public void LoadTestStep(TestStep testStep)
    {
        if (TestStep != null)
        {
            TestStep.Multimeter.PropertyChanged -= OnMultimeterChanged;
            TestStep.PropertyChanged -= OnTestStepChanged;
        }
        TestStep = testStep;
        TestStep.Multimeter.PropertyChanged += OnMultimeterChanged;
        TestStep.PropertyChanged += OnTestStepChanged;
        RebuildDevices();
    }

    private MultimeterStepConfig? Config => TestStep?.Multimeter;

    private void OnTestStepChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(TestStep.EvaluationSource) when TestStep?.EvaluationSource == TestEvaluationSource.MULTIMETER:
                ApplyFunctionUnit();
                break;
            // Set here or in another editor, all of them use the same device
            case nameof(TestStep.TargetDeviceId):
                OnPropertyChanged(nameof(SelectedDevice));
                Rebuild();
                break;
        }
    }

    private void OnMultimeterChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isLoading)
            return;
        if (e.PropertyName == nameof(MultimeterStepConfig.Function))
        {
            ApplyFunctionUnit();
            // Not while the function ComboBox is still writing its selection: replacing its lists then
            // makes it fall back to the previous function
            Dispatcher.UIThread.Post(Rebuild);
        }
    }

    // ----- Device -----

    public Device? SelectedDevice
    {
        get => MultimeterDevices.FirstOrDefault(d => d.Id == TestStep?.TargetDeviceId);
        set
        {
            // The ComboBox clears its selection while another step is loaded, that must not unassign the device
            if (value == null || TestStep == null)
                return;
            TestStep.TargetDeviceId = value.Id;
        }
    }

    [RelayCommand]
    private void RemoveDevice()
    {
        if (TestStep != null)
            TestStep.TargetDeviceId = string.Empty;
    }

    private void OnDevicesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (Device device in e.NewItems)
                device.PropertyChanged += OnDeviceChanged;
        if (e.OldItems != null)
            foreach (Device device in e.OldItems)
                device.PropertyChanged -= OnDeviceChanged;
        RebuildDevices();
    }

    private void OnDeviceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Device.InstrumentProfile) or nameof(Device.InstrumentProfilePath))
            RebuildDevices();
    }

    private void RebuildDevices()
    {
        var meters = _projectModel.Devices.Where(InstrumentProfileService.IsMultimeter).ToList();
        if (!meters.SequenceEqual(MultimeterDevices))
        {
            MultimeterDevices.Clear();
            foreach (var device in meters)
                MultimeterDevices.Add(device);
        }

        OnPropertyChanged(nameof(SelectedDevice));
        Rebuild();
    }

    // ----- Function, range, options -----

    /// <summary>The capabilities of the selected meter; null while none is selected.</summary>
    private MultimeterCapabilities? Capabilities =>
        SelectedDevice is { } device && _instruments.GetMultimeter(device.Id) is { IsSuccess: true } meter
            ? meter.Value!.Capabilities
            : null;

    private MultimeterFunctionCapability? FunctionCapability =>
        Capabilities?.Functions.FirstOrDefault(f => f.Function == Config?.Function);

    public MultimeterFunctionItem? SelectedFunction
    {
        get => Functions.FirstOrDefault(f => f.Function == Config?.Function);
        set
        {
            if (value == null || Config == null || _isLoading || value.Function == Config.Function)
                return;
            // Ranges belong to a function (10 V is no resistance range): a new function starts with auto range
            Config.Range = null;
            Config.Function = value.Function;
        }
    }

    public MultimeterRangeItem? SelectedRange
    {
        get => Ranges.FirstOrDefault(r => Nullable.Equals(r.Value, Config?.Range)) ?? Ranges.FirstOrDefault();
        set
        {
            if (value == null || Config == null || _isLoading)
                return;
            Config.Range = value.Value;
        }
    }

    public bool HasRanges => Ranges.Count > 1 || Ranges.Any(r => r.Value != null);

    public bool HasOptions => Options.Count > 0;

    /// <summary>The step's function is missing on the selected meter, e.g. after the device was changed.</summary>
    public bool IsFunctionMissing => Capabilities != null && FunctionCapability == null;

    public string FunctionMissingText => string.Format(LocalizationService.Instance["Multimeter_FunctionMissing"],
        LocalizationService.Instance.GetString($"Enum_MultimeterFunction_{Config?.Function}"));

    private void Rebuild()
    {
        if (Config == null)
            return;

        _isLoading = true;
        try
        {
            var capabilities = Capabilities;
            var functions = capabilities?.Functions.Select(f => f.Function).ToList()
                            ?? Enum.GetValues<MultimeterFunction>().ToList();
            if (!functions.Contains(Config.Function))
                functions.Add(Config.Function);
            // The lists are only replaced when their content changes, so a ComboBox keeps its items
            var functionItems = functions
                .Select(f => new MultimeterFunctionItem(f, LocalizationService.Instance.GetString($"Enum_MultimeterFunction_{f}")))
                .ToList();
            if (!functionItems.SequenceEqual(Functions))
                Functions = functionItems;

            var function = FunctionCapability;
            var unit = UnitOf(Config.Function);
            var ranges = new List<MultimeterRangeItem>();
            if (function == null || function.HasAutoRange)
                ranges.Add(new MultimeterRangeItem(null, LocalizationService.Instance["Multimeter_AutoRange"]));
            if (function != null)
                ranges.AddRange(function.Ranges.Select(r => new MultimeterRangeItem(r, UnitParser.Format(r, unit, 4))));
            // A fixed range the meter does not list stays selectable, so it is not changed by just looking at it
            if (Config.Range is { } stored && ranges.All(r => !Nullable.Equals(r.Value, stored)))
                ranges.Add(new MultimeterRangeItem(stored, UnitParser.Format(stored, unit, 4)));
            if (!ranges.SequenceEqual(Ranges))
                Ranges = ranges;

            Options = function?.Options
                .Select(o => new MultimeterOptionRow(Config, o, OptionLabel(o),
                    o.Values.Select(v => new MultimeterOptionValueItem(v, ValueLabel(o, v))).ToList()))
                .ToList() ?? [];
        }
        finally
        {
            _isLoading = false;
        }

        OnPropertyChanged(nameof(Functions));
        OnPropertyChanged(nameof(SelectedFunction));
        OnPropertyChanged(nameof(Ranges));
        OnPropertyChanged(nameof(SelectedRange));
        OnPropertyChanged(nameof(HasRanges));
        OnPropertyChanged(nameof(Options));
        OnPropertyChanged(nameof(HasOptions));
        OnPropertyChanged(nameof(IsFunctionMissing));
        OnPropertyChanged(nameof(FunctionMissingText));
    }

    private static string OptionLabel(MultimeterOptionCapability option)
    {
        var known = LocalizationService.Instance.GetString($"MultimeterOption_{option.Id}");
        if (!known.StartsWith('['))
            return known;
        return option.Label.Length > 0 ? option.Label : option.Id;
    }

    private static string ValueLabel(MultimeterOptionCapability option, string value)
    {
        if (option.Labels.TryGetValue(value, out var label))
            return label;

        var known = LocalizationService.Instance.GetString($"MultimeterValue_{value.ToUpperInvariant()}");
        if (!known.StartsWith('['))
            return known;

        if (option.Unit.Length > 0 && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            return UnitParser.Format(number, option.Unit, 4);
        return value;
    }

    /// <summary>The unit of the measured value of a function.</summary>
    public static string UnitOf(MultimeterFunction function) => function switch
    {
        MultimeterFunction.DC_VOLTAGE or MultimeterFunction.AC_VOLTAGE or MultimeterFunction.DIODE => "V",
        MultimeterFunction.DC_CURRENT or MultimeterFunction.AC_CURRENT => "A",
        MultimeterFunction.RESISTANCE or MultimeterFunction.RESISTANCE_4W or MultimeterFunction.CONTINUITY => "Ω",
        MultimeterFunction.FREQUENCY => "Hz",
        MultimeterFunction.PERIOD => "s",
        MultimeterFunction.CAPACITANCE => "F",
        MultimeterFunction.TEMPERATURE => "°C",
        _ => string.Empty
    };

    /// <summary>Sets the step's unit to the unit of the function while it is empty or one of these units.</summary>
    public void ApplyFunctionUnit()
    {
        if (TestStep != null && MeasurementUnits.IsReplaceable(TestStep.Unit))
            TestStep.Unit = UnitOf(TestStep.Multimeter.Function);
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;
}
