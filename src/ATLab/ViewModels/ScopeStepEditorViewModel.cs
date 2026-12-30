using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using ATLab.Enums;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>
/// Step editor for the Oscilloscope source: device, channel, time base, trigger, arm timing and measurement. Number
/// fields take SI prefixes like the limits (500m, 2u).
/// </summary>
public partial class ScopeStepEditorViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly ProjectModel _projectModel;
    private readonly IInstrumentProvider _instruments;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private TestStep? _testStep;

    /// <summary>Devices of the Device Manager that have an oscilloscope profile.</summary>
    public ObservableCollection<Device> ScopeDevices { get; } = new();

    public List<int> Channels { get; private set; } = [1, 2, 3, 4];

    public List<ScopeCoupling> Couplings { get; } = [.. Enum.GetValues<ScopeCoupling>()];
    public List<ScopeTriggerSource> TriggerSources { get; private set; } = [.. Enum.GetValues<ScopeTriggerSource>()];
    public List<ScopeTriggerSlope> TriggerSlopes { get; } = [.. Enum.GetValues<ScopeTriggerSlope>()];
    public List<ScopeTriggerMode> TriggerModes { get; } = [.. Enum.GetValues<ScopeTriggerMode>()];
    public List<ScopeArmTiming> ArmTimings { get; } = [.. Enum.GetValues<ScopeArmTiming>()];
    public List<ScopeMeasurement> Measurements { get; } = [.. Enum.GetValues<ScopeMeasurement>()];

    public ScopeStepEditorViewModel(ISettingsService settingsService, ProjectModel projectModel, IInstrumentProvider instruments)
    {
        _settingsService = settingsService;
        _projectModel = projectModel;
        _instruments = instruments;

        IsExpanded = settingsService.Settings.IsScopeEditorExpanded;

        projectModel.Devices.CollectionChanged += OnDevicesChanged;
        foreach (var device in projectModel.Devices)
            device.PropertyChanged += OnDeviceChanged;
        RebuildDevices();

        // The localized enum texts are read when the lists are bound again
        LocalizationService.Instance.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Measurements));
    }

    partial void OnIsExpandedChanged(bool value) => _settingsService.Settings.IsScopeEditorExpanded = value;

    public void LoadTestStep(TestStep testStep)
    {
        if (TestStep != null)
        {
            TestStep.Scope.PropertyChanged -= OnScopeChanged;
            TestStep.PropertyChanged -= OnTestStepChanged;
        }
        TestStep = testStep;
        TestStep.Scope.PropertyChanged += OnScopeChanged;
        TestStep.PropertyChanged += OnTestStepChanged;
        RebuildDevices();
        RaiseAll();
    }

    private void OnTestStepChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(TestStep.EvaluationSource) when TestStep?.EvaluationSource == TestEvaluationSource.SCOPE:
                ApplyMeasurementUnit();
                break;
            // Set here or in another editor, all of them use the same device
            case nameof(TestStep.TargetDeviceId):
                UpdateChannels();
                OnPropertyChanged(nameof(SelectedDevice));
                break;
        }
    }

    private void OnScopeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScopeStepConfig.Measurement))
            ApplyMeasurementUnit();
        RaiseAll();
    }

    private void RaiseAll()
    {
        OnPropertyChanged(nameof(Scope));
        OnPropertyChanged(nameof(SelectedDevice));
        OnPropertyChanged(nameof(IsCapturing));
        OnPropertyChanged(nameof(IsEnvelope));
        OnPropertyChanged(nameof(ReferenceInfo));
        OnPropertyChanged(nameof(VerticalScaleText));
        OnPropertyChanged(nameof(VerticalOffsetText));
        OnPropertyChanged(nameof(TimeScaleText));
        OnPropertyChanged(nameof(TimePositionText));
        OnPropertyChanged(nameof(TriggerLevelText));
        OnPropertyChanged(nameof(TriggerTimeoutText));
        OnPropertyChanged(nameof(EnvelopeVoltageToleranceText));
        OnPropertyChanged(nameof(EnvelopeTimeToleranceText));
        ClearReferenceWaveformCommand.NotifyCanExecuteChanged();
    }

    public ScopeStepConfig? Scope => TestStep?.Scope;

    /// <summary>A new capture: the settings of the scope matter. Off when the previous capture is evaluated.</summary>
    public bool IsCapturing => Scope is { IsUsePreviousCapture: false };

    public bool IsEnvelope => Scope?.Measurement == ScopeMeasurement.ENVELOPE;

    // ----- Device -----

    public Device? SelectedDevice
    {
        get => ScopeDevices.FirstOrDefault(d => d.Id == TestStep?.TargetDeviceId);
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
        var scopes = _projectModel.Devices.Where(InstrumentProfileService.IsScope).ToList();
        if (!scopes.SequenceEqual(ScopeDevices))
        {
            ScopeDevices.Clear();
            foreach (var device in scopes)
                ScopeDevices.Add(device);
        }

        UpdateChannels();
        OnPropertyChanged(nameof(SelectedDevice));
    }

    /// <summary>The channels and trigger sources of the selected scope, 4 channels while none is selected.</summary>
    private void UpdateChannels()
    {
        var count = 4;
        if (SelectedDevice is { } device && _instruments.GetOscilloscope(device.Id) is { IsSuccess: true } scope)
            count = scope.Value!.Capabilities.Channels;

        if (Channels.Count == count)
            return;
        Channels = Enumerable.Range(1, count).ToList();
        OnPropertyChanged(nameof(Channels));

        // Channel trigger sources only for the channels the scope has, the external input always
        TriggerSources = Enum.GetValues<ScopeTriggerSource>()
            .Where(s => s == ScopeTriggerSource.EXT || (int)s < count)
            .ToList();
        OnPropertyChanged(nameof(TriggerSources));
    }

    // ----- Measurement -----

    /// <summary>Sets the step's unit to the unit of the measurement while it is empty or one of these units.</summary>
    public void ApplyMeasurementUnit()
    {
        if (TestStep != null && MeasurementUnits.IsReplaceable(TestStep.Unit))
            TestStep.Unit = ScopeAnalyzer.UnitOf(TestStep.Scope.Measurement);
    }

    public string ReferenceInfo
    {
        get
        {
            if (Scope?.ReferenceWaveform?.Waveform is not { Count: > 0 } reference)
                return LocalizationService.Instance["Scope_NoReferenceWaveform"];
            return string.Format(LocalizationService.Instance["Scope_ReferenceWaveformInfo"], reference.Count,
                UnitParser.Format(reference.XStart, "s", 4), UnitParser.Format(reference.XEnd, "s", 4));
        }
    }

    private bool CanClearReferenceWaveform() => Scope?.ReferenceWaveform != null;

    [RelayCommand(CanExecute = nameof(CanClearReferenceWaveform))]
    private void ClearReferenceWaveform()
    {
        if (Scope != null)
            Scope.ReferenceWaveform = null;
    }

    // ----- Number fields -----

    public string VerticalScaleText
    {
        get => Format(Scope?.VerticalScale, "V");
        set => Parse(value, "V", v => Scope!.VerticalScale = v, positive: true);
    }

    public string VerticalOffsetText
    {
        get => Format(Scope?.VerticalOffset, "V");
        set => Parse(value, "V", v => Scope!.VerticalOffset = v);
    }

    public string TimeScaleText
    {
        get => Format(Scope?.TimeScale, "s");
        set => Parse(value, "s", v => Scope!.TimeScale = v, positive: true);
    }

    public string TimePositionText
    {
        get => Format(Scope?.TimePosition, "s");
        set => Parse(value, "s", v => Scope!.TimePosition = v);
    }

    public string TriggerLevelText
    {
        get => Format(Scope?.TriggerLevel, "V");
        set => Parse(value, "V", v => Scope!.TriggerLevel = v);
    }

    public string TriggerTimeoutText
    {
        get => Format(Scope?.TriggerTimeout, "s");
        set => Parse(value, "s", v => Scope!.TriggerTimeout = v, positive: true);
    }

    public string EnvelopeVoltageToleranceText
    {
        get => Format(Scope?.EnvelopeVoltageTolerance, "V");
        set => Parse(value, "V", v => Scope!.EnvelopeVoltageTolerance = Math.Max(0, v));
    }

    public string EnvelopeTimeToleranceText
    {
        get => Format(Scope?.EnvelopeTimeTolerance, "s");
        set => Parse(value, "s", v => Scope!.EnvelopeTimeTolerance = Math.Max(0, v));
    }

    private static string Format(double? value, string unit) =>
        value is { } v ? UnitParser.Format(v, unit) : string.Empty;

    /// <summary>Takes a valid entry; an invalid one is replaced by the stored value again.</summary>
    private void Parse(string text, string unit, Action<double> apply, bool positive = false,
        [CallerMemberName] string? property = null)
    {
        if (Scope != null && UnitParser.TryParse(text, out var value, unit) && (!positive || value > 0))
            apply(value);
        OnPropertyChanged(property);
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;
}
