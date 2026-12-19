using System;
using System.Collections.Generic;
using System.Linq;
using ATLab.FixtureDesigner.Fixture;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.FixtureDesigner.ViewModels;

/// <summary>A point that can be picked as the end of a connection: a pin, a component terminal or a probe.</summary>
public partial class PickerTile(WireEndpoint end, string label, params string?[] searchTexts) : ObservableObject
{
    private readonly List<string> _texts = searchTexts.OfType<string>().Where(t => t.Length > 0).ToList();

    public WireEndpoint End { get; } = end;

    /// <summary>Short text on the tile, e.g. "7" in the group MEAS.</summary>
    public string Label { get; } = label;

    /// <summary>Nets of the board on it, for the search.</summary>
    public IReadOnlyList<string> Nets { get; set; } = [];

    [ObservableProperty] private string _toolTip = string.Empty;

    /// <summary>Something is wired to it.</summary>
    [ObservableProperty] private bool _isUsed;

    /// <summary>It is what the edited probe or wire end is wired to.</summary>
    [ObservableProperty] private bool _isCurrent;

    /// <summary>The first match of the search, taken with Enter.</summary>
    [ObservableProperty] private bool _isBestMatch;

    /// <summary>False for the point the connection starts at.</summary>
    [ObservableProperty] private bool _isPickable = true;

    [ObservableProperty] private bool _isVisible = true;

    /// <summary>How well it matches the search, 0 is best; null if it does not. Every word must be found.</summary>
    public int? Match(IReadOnlyList<string> words)
    {
        if (words.Count == 0)
            return 0;
        if (!words.All(w => _texts.Concat(Nets).Any(t => t.Contains(w, StringComparison.OrdinalIgnoreCase))))
            return null;

        // Exact before longer names: "MEAS 1" before "MEAS 10"; names before the nets on them
        var phrase = string.Concat(words);
        var own = _texts.Select(t => t.Replace(" ", string.Empty)).ToList();
        if (own.Any(t => t.Equals(phrase, StringComparison.OrdinalIgnoreCase)))
            return 0;
        return own.Any(t => t.StartsWith(phrase, StringComparison.OrdinalIgnoreCase)) ? 1 : 2;
    }
}

/// <summary>Tiles that belong together, e.g. In and Out of a stimulation channel or the terminals of a component.</summary>
public partial class PickerItem(string caption, IReadOnlyList<PickerTile> tiles) : ObservableObject
{
    /// <summary>Channel or component; empty for a single tile.</summary>
    public string Caption { get; } = caption;
    public bool HasCaption => Caption.Length > 0;
    public IReadOnlyList<PickerTile> Tiles { get; } = tiles;

    [ObservableProperty] private bool _isVisible = true;
}

/// <summary>A group of the picker: a kind of resource, the components or the probes.</summary>
public partial class PickerGroup(string key) : ObservableObject
{
    public string Key { get; } = key;

    [ObservableProperty] private string _header = key;

    /// <summary>How many of its points are in use, e.g. "5 / 32".</summary>
    [ObservableProperty] private string _usage = string.Empty;

    [ObservableProperty] private IReadOnlyList<PickerItem> _items = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    private bool _isExpanded = true;

    /// <summary>A search shows its results in collapsed groups, too.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    private bool _isSearching;

    [ObservableProperty] private bool _isVisible = true;

    public bool IsOpen => IsExpanded || IsSearching;

    public IEnumerable<PickerTile> Tiles => Items.SelectMany(i => i.Tiles);

    [RelayCommand]
    private void Toggle() => IsExpanded = !IsExpanded;
}
