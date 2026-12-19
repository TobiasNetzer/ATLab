using ATLab.FixtureDesigner.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace ATLab.FixtureDesigner.Controls;

/// <summary>Pins, component terminals and probes as tiles, to wire the selected probe or the end of a wire.</summary>
public partial class ConnectionPicker : UserControl
{
    public ConnectionPicker()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, OnPreviewPointerPressed, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// The first click already moved on to the next probe, so the second one of a double-click would wire that probe to
    /// the same pin.
    /// </summary>
    private static void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.ClickCount > 1 && (e.Source as Control)?.FindAncestorOfType<Button>(includeSelf: true) is { DataContext: PickerTile })
            e.Handled = true;
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || e.KeyModifiers != KeyModifiers.None)
            return;

        if (e.Key == Key.Enter)
        {
            vm.PickBestMatchCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && vm.PickerSearch.Length > 0)
        {
            vm.PickerSearch = string.Empty;
            e.Handled = true;
        }
    }
}
