using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using ATLab.Enums;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.Models;

/// <summary>
/// Boundary scan pins of a test step. Like the relays they belong to the step: pins that are not listed are at their
/// safe values, and chips without driven pin or test mode run normally.
/// </summary>
public partial class BoundaryScanStepConfig : ObservableObject
{
    /// <summary>Wait time between setting and checking the pins.</summary>
    [ObservableProperty]
    private int _settleTimeMs;

    /// <summary>
    /// Reads back every pin driven to 0 or 1 and fails the step on a different level, which finds shorts and
    /// broken drivers. Pins without input cell are not checked.
    /// </summary>
    [ObservableProperty]
    private bool _isVerifyDrivenPins = true;

    [ObservableProperty]
    private ObservableCollection<BoundaryScanPinAction> _pinActions = new();

    /// <summary>
    /// Ids of the chips held in test mode by hand, with all pins that are not listed at their safe values. A chip with
    /// a driven pin is in test mode anyway.
    /// </summary>
    [ObservableProperty]
    private ObservableCollection<string> _testModeDevices = new();

    public BoundaryScanStepConfig()
    {
        Subscribe(PinActions);
        TestModeDevices.CollectionChanged += TestModeDevicesCollectionChanged;
    }

    public BoundaryScanStepConfig(BoundaryScanStepConfig other) : this()
    {
        SettleTimeMs = other.SettleTimeMs;
        IsVerifyDrivenPins = other.IsVerifyDrivenPins;

        foreach (var action in other.PinActions)
            PinActions.Add(new BoundaryScanPinAction(action));

        foreach (var deviceId in other.TestModeDevices)
            TestModeDevices.Add(deviceId);
    }

    partial void OnTestModeDevicesChanged(ObservableCollection<string>? oldValue, ObservableCollection<string> newValue)
    {
        if (oldValue != null)
            oldValue.CollectionChanged -= TestModeDevicesCollectionChanged;

        newValue.CollectionChanged += TestModeDevicesCollectionChanged;
    }

    private void TestModeDevicesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        OnPropertyChanged(nameof(TestModeDevices));

    partial void OnPinActionsChanged(ObservableCollection<BoundaryScanPinAction>? oldValue, ObservableCollection<BoundaryScanPinAction> newValue)
    {
        if (oldValue != null)
        {
            oldValue.CollectionChanged -= PinActionsCollectionChanged;
            foreach (var action in oldValue)
                action.PropertyChanged -= PinActionChanged;
        }

        Subscribe(newValue);
    }

    private void Subscribe(ObservableCollection<BoundaryScanPinAction> actions)
    {
        actions.CollectionChanged += PinActionsCollectionChanged;
        foreach (var action in actions)
            action.PropertyChanged += PinActionChanged;
    }

    private void PinActionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
        {
            foreach (var action in e.OldItems.OfType<BoundaryScanPinAction>())
                action.PropertyChanged -= PinActionChanged;
        }

        if (e.NewItems != null)
        {
            foreach (var action in e.NewItems.OfType<BoundaryScanPinAction>())
                action.PropertyChanged += PinActionChanged;
        }

        OnPropertyChanged(nameof(PinActions));
    }

    // Lets the owning test step report the change, which marks the project dirty. Computed flags are skipped.
    private void PinActionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BoundaryScanPinAction.DeviceId) or nameof(BoundaryScanPinAction.Port) or nameof(BoundaryScanPinAction.Action))
            OnPropertyChanged(nameof(PinActions));
    }
}