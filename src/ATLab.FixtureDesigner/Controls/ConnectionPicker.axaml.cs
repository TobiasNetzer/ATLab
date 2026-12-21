using ATLab.FixtureDesigner.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace ATLab.FixtureDesigner.Controls;

/// <summary>Pins, component terminals and probes as tiles, to wire the selected probe or the end of a wire.</summary>
public partial class ConnectionPicker : UserControl
{
    /// <summary>Ctrl was held when the tile was pressed: the probe stays selected.</summary>
    private bool _stay;

    public ConnectionPicker()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, OnPreviewPointerPressed, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// The first click already connected the probe, so the second one of a double-click would disconnect it again, or
    /// wire the next probe to the same pin.
    /// </summary>
    private void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.ClickCount > 1 && (e.Source as Control)?.FindAncestorOfType<Button>(includeSelf: true) is { DataContext: PickerTile })
            e.Handled = true;
        else
            _stay = e.KeyModifiers.HasFlag(KeyModifiers.Control);
    }

    private void OnTileClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm && sender is Control { DataContext: PickerTile tile })
            vm.Pick(tile, _stay);
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;

        if (e.Key == Key.Enter && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Control)
        {
            vm.PickBestMatch(stay: e.KeyModifiers == KeyModifiers.Control);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && vm.PickerSearch.Length > 0)
        {
            vm.PickerSearch = string.Empty;
            e.Handled = true;
        }
    }
}
