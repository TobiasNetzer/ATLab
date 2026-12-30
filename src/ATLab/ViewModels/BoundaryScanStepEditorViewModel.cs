using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using ATLab.BoundaryScan;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>One row of the pin action table, resolves device and pin for display.</summary>
public class BoundaryScanPinActionViewModel
{
    public BoundaryScanPinAction Model { get; }
    public string DeviceName { get; }
    public string PinText { get; }

    /// <summary>False when the device was removed from the chain, the step fails until the row is fixed.</summary>
    public bool IsResolved { get; }

    public BoundaryScanPinActionType Action
    {
        get => Model.Action;
        set => Model.Action = value;
    }

    public BoundaryScanPinActionViewModel(BoundaryScanPinAction model, BoundaryScanDeviceViewModel? device)
    {
        Model = model;
        IsResolved = device != null;
        DeviceName = device?.DisplayName ?? "?";

        var label = device?.Config.GetPinLabel(model.Port) ?? string.Empty;
        PinText = label.Length > 0 ? $"{model.Port} · {label}" : model.Port;
    }
}

/// <summary>Test mode button of one chip.</summary>
public partial class BoundaryScanTestModeViewModel(BoundaryScanDeviceViewModel device) : ObservableObject
{
    public BoundaryScanDeviceViewModel Device { get; } = device;

    [ObservableProperty]
    private bool _isOn;

    /// <summary>A pin of the chip is driven, so it has to be in test mode.</summary>
    [ObservableProperty]
    private bool _isLocked;
}

/// <summary>
/// Boundary scan pins of a step, available with every evaluation source: chips held in test mode, list of pin actions
/// and settle time.
/// </summary>
public partial class BoundaryScanStepEditorViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly BoundaryScanTabViewModel _boundaryScanTab;

    private BoundaryScanStepConfig? _observedConfig;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private TestStep? _testStep;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveActionCommand))]
    private BoundaryScanPinActionViewModel? _selectedAction;

    [ObservableProperty]
    private BoundaryScanDeviceViewModel? _newDevice;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddActionCommand))]
    private BoundaryScanPinViewModel? _newPin;

    [ObservableProperty]
    private BoundaryScanPinActionType _newAction = BoundaryScanPinActionType.DRIVE_HIGH;

    /// <summary>Pins that cannot be set at the same time, empty if there are none.</summary>
    [ObservableProperty]
    private string _conflict = string.Empty;

    /// <summary>
    /// Only projects with a chain have pins to set. Without one the panel stays as long as the step lists pins, so
    /// they can be removed.
    /// </summary>
    public bool IsAvailable => Devices.Count > 0 || Actions.Count > 0;

    public ObservableCollection<BoundaryScanTestModeViewModel> TestModes { get; } = new();

    public ObservableCollection<BoundaryScanPinActionViewModel> Actions { get; } = new();

    public ObservableCollection<BoundaryScanDeviceViewModel> Devices => _boundaryScanTab.Devices;

    public ObservableCollection<BoundaryScanPinViewModel> NewPins { get; } = new();

    public List<BoundaryScanPinActionType> AvailableActions { get; } = new(Enum.GetValues<BoundaryScanPinActionType>());

    public BoundaryScanStepEditorViewModel(
        ISettingsService settingsService,
        BoundaryScanTabViewModel boundaryScanTab)
    {
        _settingsService = settingsService;
        _boundaryScanTab = boundaryScanTab;

        IsExpanded = settingsService.Settings.IsBoundaryScanEditorExpanded;

        Devices.CollectionChanged += (_, _) =>
        {
            SelectNewDevice();
            RebuildActions();
        };
    }

    partial void OnIsExpandedChanged(bool value)
    {
        _settingsService.Settings.IsBoundaryScanEditorExpanded = value;
    }

    public void LoadTestStep(TestStep testStep)
    {
        if (_observedConfig != null)
        {
            _observedConfig.PinActions.CollectionChanged -= PinActionsChanged;
            _observedConfig.PropertyChanged -= ConfigChanged;
        }

        TestStep = testStep;
        _observedConfig = testStep.BoundaryScan;
        _observedConfig.PinActions.CollectionChanged += PinActionsChanged;
        _observedConfig.PropertyChanged += ConfigChanged;

        SelectNewDevice();
        RebuildActions();
    }

    private void SelectNewDevice()
    {
        // The chain may have changed since the last step was loaded
        if (NewDevice == null || !Devices.Contains(NewDevice))
            NewDevice = Devices.FirstOrDefault();
        else
            RefreshNewPins();
    }

    partial void OnNewDeviceChanged(BoundaryScanDeviceViewModel? oldValue, BoundaryScanDeviceViewModel? newValue)
    {
        // The pins are rebuilt when a BSDL file is assigned or the package changes after the device was selected
        if (oldValue != null)
            oldValue.PinsRebuilt -= DevicePinsRebuilt;

        if (newValue != null)
            newValue.PinsRebuilt += DevicePinsRebuilt;

        RefreshNewPins();
    }

    private void DevicePinsRebuilt(BoundaryScanDeviceViewModel device)
    {
        RefreshNewPins();
        RebuildActions();
    }

    private void RefreshNewPins()
    {
        var port = NewPin?.Port;

        NewPins.Clear();

        // TAP and power pins cannot be used in a test step
        foreach (var pin in NewDevice?.Pins.Where(p => !p.IsTapPin && (p.CanDrive || p.CanRead)) ?? [])
            NewPins.Add(pin);

        NewPin = NewPins.FirstOrDefault(p => p.Port == port) ?? NewPins.FirstOrDefault();
    }

    private bool CanAddAction() => TestStep != null && NewDevice != null && NewPin != null;

    [RelayCommand(CanExecute = nameof(CanAddAction))]
    private void AddAction()
    {
        if (NewDevice == null || NewPin == null)
            return;

        SetAction(NewDevice, NewPin.Port, NewAction);
    }

    private bool HasSelectedAction() => SelectedAction != null;

    [RelayCommand(CanExecute = nameof(HasSelectedAction))]
    private void RemoveAction()
    {
        if (SelectedAction != null)
            TestStep?.BoundaryScan.PinActions.Remove(SelectedAction.Model);
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    [RelayCommand]
    private void ToggleTestMode(BoundaryScanTestModeViewModel testMode)
    {
        if (TestStep == null || testMode.IsLocked)
            return;

        var devices = TestStep.BoundaryScan.TestModeDevices;
        if (!devices.Remove(testMode.Device.Config.Id))
            devices.Add(testMode.Device.Config.Id);
    }

    /// <summary>A pin is driven or checked at most once per step, an existing action of the same kind is replaced.</summary>
    private void SetAction(BoundaryScanDeviceViewModel device, string port, BoundaryScanPinActionType type)
    {
        var actions = TestStep!.BoundaryScan.PinActions;
        var isDrive = BoundaryScanPinAction.IsDriveAction(type);

        var existing = actions.FirstOrDefault(a =>
            a.DeviceId == device.Config.Id &&
            string.Equals(a.Port, port, StringComparison.OrdinalIgnoreCase) &&
            a.IsDrive == isDrive);

        if (existing != null)
        {
            existing.Action = type;
            RebuildActions();
            return;
        }

        actions.Add(new BoundaryScanPinAction { DeviceId = device.Config.Id, Port = port, Action = type });
    }

    private void PinActionsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildActions();

    // Also raised when the action of a row changes
    private void ConfigChanged(object? sender, PropertyChangedEventArgs e) => UpdateChipState();

    /// <summary>Updates what follows from the pin actions: the test mode of the chips and the conflicts.</summary>
    private void UpdateChipState()
    {
        if (!TestModes.Select(t => t.Device).SequenceEqual(Devices))
        {
            TestModes.Clear();
            foreach (var device in Devices)
                TestModes.Add(new BoundaryScanTestModeViewModel(device));
        }

        var config = TestStep?.BoundaryScan;
        var conflicts = new List<string>();

        foreach (var testMode in TestModes)
        {
            var device = testMode.Device;
            var drives = config?.PinActions.Where(a => a.IsDrive && a.DeviceId == device.Config.Id).ToList() ?? [];

            testMode.IsLocked = drives.Count > 0;
            testMode.IsOn = testMode.IsLocked || config?.TestModeDevices.Contains(device.Config.Id) == true;

            var conflict = PinDrive.FindConflict(drives
                .Select(a => (Action: a, Cell: device.Bsdl?.GetPortCells(a.Port).Output))
                .Where(a => a.Cell != null)
                .Select(a => new PinDrive(a.Action.Port, a.Cell!, a.Action.DriveState)));

            if (conflict != null)
                conflicts.Add($"{device.DisplayName}: {conflict}");
        }

        Conflict = string.Join(Environment.NewLine, conflicts);
    }

    private void RebuildActions()
    {
        var selected = SelectedAction?.Model;

        Actions.Clear();

        foreach (var action in TestStep?.BoundaryScan.PinActions ?? [])
        {
            var device = Devices.FirstOrDefault(d => d.Config.Id == action.DeviceId);
            Actions.Add(new BoundaryScanPinActionViewModel(action, device));
        }

        SelectedAction = Actions.FirstOrDefault(a => a.Model == selected);

        UpdateChipState();
        OnPropertyChanged(nameof(IsAvailable));
    }
}