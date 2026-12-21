using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ATLab.FixtureDesigner.Fixture;
using ATLab.FixtureDesigner.Localization;
using ATLab.Pcb.Fixture;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.FixtureDesigner.ViewModels;

/// <summary>
/// The connection picker of the Wiring tab: all pins, component terminals and probes as tiles, grouped by what they are.
/// A picked tile is connected to the selected probe or disconnected from it, or goes to the end of a wire that was chosen
/// in the wire list.
/// </summary>
public partial class MainWindowViewModel
{
    private const string ComponentsKey = "Components";
    private const string ProbesKey = "Probes";
    private const string OtherKey = "Other";

    /// <summary>Most entries the same-net suggestions show.</summary>
    private const int MaxSuggestions = 4;

    /// <summary>Wire whose end is being picked; null while picking for the selected probe.</summary>
    private Wire? _pickWire;
    private bool _pickWireTo;

    private PickerTile? _bestMatch;

    public ObservableCollection<PickerGroup> PickerGroups { get; } = [];

    /// <summary>What is already wired to the net of the edited probe or wire.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPickerSuggestions))]
    private IReadOnlyList<PickerTile> _pickerSuggestions = [];

    public bool HasPickerSuggestions => PickerSuggestions.Count > 0;

    [ObservableProperty] private string _pickerSearch = string.Empty;
    [ObservableProperty] private bool _pickerFreeOnly;
    [ObservableProperty] private bool _hasPickerMatches = true;

    partial void OnPickerSearchChanged(string value) => FilterPicker();
    partial void OnPickerFreeOnlyChanged(bool value) => FilterPicker();

    public bool IsPickingWire => _pickWire is not null;
    public bool IsPickingForProbe => _pickWire is null && SelectedProbe is not null;
    public bool HasPickTarget => _pickWire is not null || SelectedProbe is not null;

    /// <summary>What a picked tile is wired to, e.g. "P3 · TP5.1 · SDA" or "W2 · To".</summary>
    public string PickTargetText => _pickWire is { } wire
        ? $"{wire.Name} · {Localizer.Get(_pickWireTo ? "Column_To" : "Column_From")}"
        : SelectedProbe is { } probe
            ? string.Join(" · ", new[] { probe.Name, probe.PadDisplay, probe.ShortNet }.Where(s => s.Length > 0))
            : Localizer.Get("Picker_NoTarget");

    /// <summary>What the edited wire end or the selected probe is wired to.</summary>
    private HashSet<WireEndpoint> PickCurrent => _pickWire is { } wire
        ? (_pickWireTo ? wire.To : wire.From) is { } end ? [end] : []
        : SelectedProbe is { } probe ? ConnectionsOf(probe).ToHashSet() : [];

    /// <summary>The point at the other end of the connection.</summary>
    private WireEndpoint? PickStart => _pickWire is { } wire
        ? _pickWireTo ? wire.From : wire.To
        : SelectedProbe is { } probe ? WireEndpoint.Of(probe) : null;

    // ----- Groups -----

    private static (string Key, int Order) GroupOf(AdapterPin pin) => pin.Kind switch
    {
        ResourceKind.Meas => ("MEAS", 0),
        ResourceKind.Stim => ("STIM", 1),
        ResourceKind.ExtStim => ("EXT STIM", 2),
        ResourceKind.Sense => ("SENSE", 3),
        ResourceKind.MeasBus => ("DMM", 4),
        ResourceKind.ProgPassThrough => ("PROG", 5),
        ResourceKind.Interface => (pin.InterfaceName, 6),
        _ => (OtherKey, 7)
    };

    private static string LabelOf(AdapterPin pin)
    {
        var label = pin.Kind switch
        {
            ResourceKind.Meas => pin.Channel?.ToString(),
            ResourceKind.Stim => pin.Terminal,
            ResourceKind.ExtStim or ResourceKind.Sense or ResourceKind.MeasBus => pin.Polarity,
            ResourceKind.ProgPassThrough => pin.Line?.ToString(),
            ResourceKind.Interface => pin.Role,
            _ => pin.Signal
        };
        return string.IsNullOrEmpty(label) ? pin.Pin : label;
    }

    /// <summary>The groups of the test hardware follow its pinout, so more channels or interfaces need no change here.</summary>
    private void BuildPickerPins()
    {
        PickerGroups.Clear();
        foreach (var pins in Pinout.FixturePins.GroupBy(GroupOf).OrderBy(g => g.Key.Order))
        {
            // Stimulation channels have several pins each, which stay together
            var byChannel = pins.First().Kind is ResourceKind.Stim or ResourceKind.ExtStim;
            var items = new List<PickerItem>();
            foreach (var item in pins.OrderBy(p => p.Channel ?? p.Line ?? 0).ThenBy(p => p.SortKey)
                         .GroupBy(p => byChannel ? p.Channel?.ToString() ?? p.Pin : string.Empty))
            {
                var sameLabel = item.GroupBy(LabelOf).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
                var tiles = item.Select(p => new PickerTile(WireEndpoint.Of(p),
                    sameLabel.Contains(LabelOf(p)) ? $"{LabelOf(p)} {p.Pin}" : LabelOf(p),
                    p.Pin, p.Resource, p.Signal, $"{p.Interface} {p.Role}".Trim())).ToList();
                if (byChannel)
                    items.Add(new PickerItem(item.Key, tiles));
                else
                    items.AddRange(tiles.Select(t => new PickerItem(string.Empty, [t])));
            }

            PickerGroups.Add(new PickerGroup(pins.Key.Key) { Items = items });
        }

        PickerGroups.Add(new PickerGroup(ComponentsKey));
        PickerGroups.Add(new PickerGroup(ProbesKey));
        RefreshPickerHeaders();
    }

    private void RefreshPickerHeaders()
    {
        foreach (var group in PickerGroups)
        {
            group.Header = group.Key switch
            {
                ComponentsKey => Localizer.Get("Header_Components"),
                ProbesKey => Localizer.Get("Tab_Probes"),
                OtherKey => Localizer.Get("Picker_Other"),
                _ => group.Key
            };
        }
    }

    /// <summary>The tiles of the components and probes; called when one is added, removed or renamed.</summary>
    private void BuildPickerPoints()
    {
        foreach (var group in PickerGroups)
        {
            if (group.Key == ComponentsKey)
            {
                group.Items = Components.Where(c => c.Terminals.Count > 0)
                    .Select(c => new PickerItem(c.Label, c.Terminals.Select(t =>
                        new PickerTile(WireEndpoint.Of(c, t), t, $"{c.Label}.{t}", c.Label, c.Description)).ToList()))
                    .ToList();
            }
            else if (group.Key == ProbesKey)
            {
                group.Items = Probes.OrderBy(p => p.Number)
                    .Select(p => new PickerItem(string.Empty,
                        [new PickerTile(WireEndpoint.Of(p), p.Name, p.Name, p.PadDisplay, p.ShortNet)]))
                    .ToList();
            }
        }

        UpdatePickerUsage();
    }

    // ----- State of the tiles -----

    /// <summary>What is wired to the tiles, after the conductors changed.</summary>
    private void UpdatePickerUsage()
    {
        foreach (var group in PickerGroups)
        {
            var tiles = group.Tiles.ToList();
            foreach (var tile in tiles)
                UpdateUsage(tile);
            group.Usage = $"{tiles.Count(t => t.IsUsed)} / {tiles.Count}";
        }

        foreach (var wire in Wires)
            wire.RefreshTexts();
        RefreshPickTarget();
    }

    private void UpdateUsage(PickerTile tile)
    {
        var net = _wiring.NetOf(tile.End.Point);
        tile.IsUsed = net is not null;
        tile.Nets = net?.BoardNets.Select(Probe.ShortNetName).ToList() ?? [];

        var lines = new List<string> { tile.End.Display };
        if (net?.Describe(tile.End.Point) is { Length: > 0 } wiredTo)
            lines.Add(wiredTo);
        // The text of a probe has its net already
        if (tile.Nets.Count > 0 && tile.End.Probe is null)
            lines.Add($"{Localizer.Get("Column_Net")}: {string.Join(", ", tile.Nets)}");
        tile.ToolTip = string.Join(Environment.NewLine, lines);
    }

    /// <summary>The tiles and texts that depend on the probe or wire end being edited.</summary>
    private void RefreshPickTarget()
    {
        if (_pickWire is not null && !Wires.Contains(_pickWire))
            _pickWire = null;

        foreach (var wire in Wires)
        {
            wire.IsPickingFrom = wire == _pickWire && !_pickWireTo;
            wire.IsPickingTo = wire == _pickWire && _pickWireTo;
        }

        var current = PickCurrent;
        var start = PickStart;
        foreach (var tile in PickerGroups.SelectMany(g => g.Tiles))
        {
            tile.IsCurrent = current.Contains(tile.End);
            tile.IsPickable = tile.End != start;
        }

        PickerSuggestions = Suggestions(start);
        OnPropertyChanged(nameof(IsPickingWire));
        OnPropertyChanged(nameof(IsPickingForProbe));
        OnPropertyChanged(nameof(HasPickTarget));
        OnPropertyChanged(nameof(PickTargetText));
        FilterPicker();
    }

    /// <summary>Pins, else terminals, that other probes of the same net are wired to.</summary>
    private IReadOnlyList<PickerTile> Suggestions(WireEndpoint? start)
    {
        if (start is null)
            return [];

        var own = _wiring.NetOf(start.Point);
        var boardNet = start.Probe?.Net ?? (own?.BoardNets is { Count: 1 } nets ? nets[0] : string.Empty);
        if (boardNet.Length == 0)
            return [];

        var others = _wiring.Nets.Where(n => n != own && n.BoardNets.Contains(boardNet)).ToList();
        var ends = others.SelectMany(n => n.Pins).Select(WireEndpoint.Of).ToList();
        if (ends.Count == 0)
            ends = others.SelectMany(n => n.Terminals).Select(t => WireEndpoint.Of(t.Component, t.Terminal)).ToList();

        var tiles = ends.Take(MaxSuggestions).Select(e => new PickerTile(e, e.Display)).ToList();
        tiles.ForEach(UpdateUsage);
        return tiles;
    }

    private void FilterPicker()
    {
        var words = PickerSearch.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        PickerTile? best = null;
        var bestRank = int.MaxValue;
        foreach (var group in PickerGroups)
        {
            foreach (var item in group.Items)
            {
                foreach (var tile in item.Tiles)
                {
                    var rank = tile.Match(words);
                    tile.IsVisible = rank is not null && (!PickerFreeOnly || !tile.IsUsed || tile.IsCurrent);
                    if (tile is { IsVisible: true, IsPickable: true } && rank < bestRank)
                    {
                        best = tile;
                        bestRank = rank.Value;
                    }
                }

                item.IsVisible = item.Tiles.Any(t => t.IsVisible);
            }

            group.IsVisible = group.Items.Any(i => i.IsVisible);
            group.IsSearching = words.Length > 0;
        }

        HasPickerMatches = PickerGroups.Any(g => g.IsVisible);
        if (_bestMatch is not null)
            _bestMatch.IsBestMatch = false;
        _bestMatch = words.Length > 0 ? best : null;
        if (_bestMatch is not null)
            _bestMatch.IsBestMatch = true;
    }

    // ----- Picking -----

    /// <summary>Enter in the search: takes the marked match and clears the search for the next one.</summary>
    public void PickBestMatch(bool stay)
    {
        if (!HasPickTarget || _bestMatch is not { } tile)
            return;

        // Enter only connects, so a search for what is connected already does not take it off
        if (!tile.IsCurrent)
            Pick(tile, stay);
        PickerSearch = string.Empty;
    }

    /// <param name="tile">The picked tile.</param>
    /// <param name="stay">Keep the probe selected to connect more to it, instead of moving on to the next one.</param>
    public void Pick(PickerTile tile, bool stay)
    {
        if (tile.End == PickStart)
            return;

        if (_pickWire is { } wire)
            PickForWire(wire, tile.End);
        else if (SelectedProbe is { } probe)
            PickForProbe(probe, tile.End, stay);
    }

    /// <summary>Connects the probe to the point, or disconnects them if they are connected.</summary>
    private void PickForProbe(Probe probe, WireEndpoint end, bool stay)
    {
        if (ConnectionsOf(probe).Contains(end))
        {
            Disconnect(probe, end);
            SetStatus(() => Localizer.Format("Status_Disconnected", probe.Name, end.Display));
            return;
        }

        var wasOpen = !_wiring.IsWired(probe);
        probe.Connections = [.. probe.Connections, end];
        SetStatus(() => $"{probe.Name} – {end.Display}");

        // On to the next probe without a connection; a connected one stays selected to add more
        if (!wasOpen || stay)
            return;
        var index = Probes.IndexOf(probe);
        if (Probes.Skip(index + 1).Concat(Probes.Take(index)).FirstOrDefault(p => !_wiring.IsWired(p)) is { } next)
            SelectedProbe = next;
    }

    private void PickForWire(Wire wire, WireEndpoint end)
    {
        if (_pickWireTo)
            wire.To = end;
        else
            wire.From = end;

        // The other end follows if it is still open, then the picker is back at the selected probe
        if (wire.IsComplete)
            SetPickWire(null);
        else
            SetPickWire(wire, to: wire.To is null);
        SetStatus(() => $"{wire.Name}: {string.Join(" – ", wire.Ends.Select(e => e.Display))}");
    }

    /// <summary>Removes the connection of the probe to the point, whichever of the two or which wire makes it.</summary>
    private void Disconnect(Probe probe, WireEndpoint end)
    {
        var self = WireEndpoint.Of(probe);
        SetConnections(probe, probe.Connections.Where(e => e != end).ToList());
        if (end.Probe is { } other)
            SetConnections(other, other.Connections.Where(e => e != self).ToList());
        foreach (var wire in Wires.Where(w => (w.From == self && w.To == end) || (w.From == end && w.To == self)).ToList())
            Wires.Remove(wire);
        AfterWiringChanged();
    }

    private void SetPickWire(Wire? wire, bool to = false)
    {
        _pickWire = wire;
        _pickWireTo = to;
        if (wire is not null)
            SelectedWire = wire;
        RefreshPickTarget();
    }

    [RelayCommand]
    private void PickWireFrom(Wire? wire) => SetPickWire(wire);

    [RelayCommand]
    private void PickWireTo(Wire? wire) => SetPickWire(wire, to: true);

    /// <summary>Back to picking for the selected probe.</summary>
    [RelayCommand]
    private void CancelWirePick()
    {
        if (_pickWire is not null)
            SetPickWire(null);
    }
}
