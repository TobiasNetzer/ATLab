using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using ATLab.FixtureDesigner.Fixture;
using ATLab.FixtureDesigner.Localization;
using ATLab.Pcb.Fixture;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.FixtureDesigner.ViewModels;

/// <summary>
/// The wiring: the connections of the probes, components between the board and the test hardware (series resistors, relays …)
/// and wires between pins, component terminals and probes. Wiring only, the components get no place on a plate.
/// </summary>
public partial class MainWindowViewModel
{
    private readonly HashSet<FixtureComponent> _observedComponents = [];
    private readonly HashSet<Wire> _observedWires = [];

    /// <summary>The conductors as of the last check run, for the lists.</summary>
    private FixtureWiringModel _wiring = FixtureWiringModel.Empty;

    public ObservableCollection<FixtureComponent> Components { get; } = [];
    public ObservableCollection<Wire> Wires { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveComponentCommand))]
    private FixtureComponent? _selectedComponent;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveWireCommand))]
    private Wire? _selectedWire;

    public bool HasComponents => Components.Count > 0;
    public bool HasWires => Wires.Count > 0;

    private void InitializeWiring()
    {
        Components.CollectionChanged += (_, _) =>
        {
            Sync(Components, _observedComponents, OnComponentChanged);
            OnPropertyChanged(nameof(HasComponents));
            BuildPickerPoints();
        };
        Wires.CollectionChanged += (_, _) =>
        {
            Sync(Wires, _observedWires, OnWireChanged);
            for (var i = 0; i < Wires.Count; i++)
                Wires[i].Number = i + 1;
            OnPropertyChanged(nameof(HasWires));
        };
        // While many probes change at once or are loaded, the tiles are built once afterwards
        Probes.CollectionChanged += (_, _) =>
        {
            if (!_isBatchChange && !_isLoading)
                BuildPickerPoints();
        };
    }

    // ----- Components -----

    /// <summary>A new line to fill in: designator "?" and two terminals 1, 2.</summary>
    [RelayCommand(CanExecute = nameof(CanEditProbes))]
    private void AddComponent()
    {
        var component = new FixtureComponent { Terminals = ["1", "2"] };
        Components.Add(component);
        SelectedComponent = component;
        AfterWiringChanged();
    }

    private bool HasSelectedComponent() => SelectedComponent is not null;

    /// <summary>Removes the component and everything wired to its terminals.</summary>
    [RelayCommand(CanExecute = nameof(HasSelectedComponent))]
    private void RemoveComponent()
    {
        if (SelectedComponent is not { } component)
            return;

        var index = Components.IndexOf(component);
        RemoveConnectionsTo(e => e.Terminal?.Component == component);
        Components.Remove(component);
        SelectedComponent = Components.Count == 0 ? null : Components[Math.Clamp(index, 0, Components.Count - 1)];
        AfterWiringChanged();
        SetStatus(() => Localizer.Format("Status_ProbeRemoved", component.Label));
    }

    private void OnComponentChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not FixtureComponent component)
            return;

        switch (e.PropertyName)
        {
            case nameof(FixtureComponent.Terminals):
                RenameTerminals(component);
                BuildPickerPoints();
                AfterWiringChanged();
                break;
            case nameof(FixtureComponent.Designator):
                BuildPickerPoints();
                AfterWiringChanged();
                break;
            case nameof(FixtureComponent.Description) or nameof(FixtureComponent.Manufacturer)
                or nameof(FixtureComponent.PartNumber) or nameof(FixtureComponent.Note):
                MarkDirty();
                break;
        }
    }

    /// <summary>
    /// Connections to a terminal that was renamed follow it: with as many terminals as before, one that is gone is
    /// replaced by a new one in its place, e.g. 1, 2 typed over as A, K. Those to a removed terminal stay and are reported
    /// by the checks, so nothing moves to a terminal that was there before.
    /// </summary>
    private void RenameTerminals(FixtureComponent component)
    {
        var old = component.PreviousTerminals;
        var now = component.Terminals;
        if (old.Count != now.Count)
            return;

        [return: NotNullIfNotNull(nameof(end))]
        WireEndpoint? Renamed(WireEndpoint? end)
        {
            if (end?.Terminal is not { } terminal || terminal.Component != component || now.Contains(terminal.Terminal))
                return end;
            var index = old.ToList().IndexOf(terminal.Terminal);
            return index >= 0 && !old.Contains(now[index]) ? WireEndpoint.Of(component, now[index]) : end;
        }

        foreach (var probe in Probes)
            SetConnections(probe, probe.Connections.Select(e => Renamed(e)).Distinct().ToList());
        foreach (var wire in Wires)
        {
            wire.From = Renamed(wire.From);
            wire.To = Renamed(wire.To);
        }
    }

    // ----- Wires -----

    /// <summary>A new wire; its ends are picked one after the other. The wires of a probe are made by picking for the probe.</summary>
    [RelayCommand(CanExecute = nameof(CanEditProbes))]
    private void AddWire()
    {
        var wire = new Wire();
        Wires.Add(wire);
        AfterWiringChanged();
        SetPickWire(wire);
    }

    private bool HasSelectedWire() => SelectedWire is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedWire))]
    private void RemoveWire()
    {
        if (SelectedWire is not { } wire)
            return;

        var index = Wires.IndexOf(wire);
        Wires.Remove(wire);
        SelectedWire = Wires.Count == 0 ? null : Wires[Math.Clamp(index, 0, Wires.Count - 1)];
        AfterWiringChanged();
    }

    private void OnWireChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Wire.From) or nameof(Wire.To))
            AfterWiringChanged();
        else if (e.PropertyName is nameof(Wire.Note))
            MarkDirty();
    }

    /// <summary>The wires and connections to a removed probe go with it.</summary>
    private void RemoveWiresOf(Probe probe) => RemoveConnectionsTo(e => e.Probe == probe);

    /// <summary>Removes the connections of the probes to the points, and the wires that end there.</summary>
    private void RemoveConnectionsTo(Func<WireEndpoint, bool> isPoint)
    {
        foreach (var probe in Probes)
            SetConnections(probe, probe.Connections.Where(e => !isPoint(e)).ToList());
        foreach (var wire in Wires.Where(w => w.Ends.Any(isPoint)).ToList())
            Wires.Remove(wire);
    }

    /// <summary>Sets the connections without running the checks; the caller does so once afterwards.</summary>
    private void SetConnections(Probe probe, IReadOnlyList<WireEndpoint> connections)
    {
        if (probe.Connections.SequenceEqual(connections))
            return;

        var wasBatch = _isBatchChange;
        _isBatchChange = true;
        try
        {
            probe.Connections = connections;
        }
        finally
        {
            _isBatchChange = wasBatch;
        }
    }

    private void AfterWiringChanged()
    {
        MarkDirty();
        if (!_isBatchChange && !_isLoading)
            RunChecks();
    }

    /// <summary>The points wired to a probe directly: by itself, by another probe or by a wire.</summary>
    private IEnumerable<WireEndpoint> ConnectionsOf(Probe probe)
    {
        var self = WireEndpoint.Of(probe);
        return probe.Connections
            .Concat(Probes.Where(p => p.Connections.Contains(self)).Select(WireEndpoint.Of))
            .Concat(Wires.Where(w => w.IsComplete && (w.From == self) != (w.To == self)).Select(w => w.From == self ? w.To! : w.From!))
            .Distinct();
    }

    /// <summary>What is wired to each probe, for the list; pins come first and with their resource.</summary>
    private void UpdateConnectionTexts()
    {
        foreach (var probe in Probes)
        {
            var ends = ConnectionsOf(probe).OrderBy(e => e.Pin is null).ToList();
            probe.ConnectionsText = string.Join(", ", ends.Select(e => e.Pin?.Display ?? e.Name));
            probe.ConnectionsToolTip = ends.Count == 0 ? null : string.Join(Environment.NewLine, ends.Select(e => e.Display));
        }
    }

    // ----- File -----

    private void ResetWiring()
    {
        Wires.Clear();
        Components.Clear();
        SelectedWire = null;
        SelectedComponent = null;
        BuildPickerPoints();
    }

    /// <summary>Components and wires of the file; the probes must be loaded first, the connections refer to them by number.</summary>
    private void LoadWiring(FixtureFile file)
    {
        ResetWiring();
        foreach (var entry in file.Components)
        {
            Components.Add(new FixtureComponent
            {
                Designator = entry.Designator,
                Description = entry.Description,
                Manufacturer = entry.Manufacturer,
                PartNumber = entry.PartNumber,
                Terminals = entry.Terminals.ToList(),
                Note = entry.Note
            });
        }

        var probes = Probes.GroupBy(p => p.Number).ToDictionary(g => g.Key, g => g.First());
        WireEndpoint? End(WireEnd end)
        {
            if (end.Probe is { } number)
                return probes.TryGetValue(number, out var probe) ? WireEndpoint.Of(probe) : null;
            if (Pinout.FindFixturePin(end.Pin) is { } pin)
                return WireEndpoint.Of(pin);
            if (end.Component is { } index && index >= 0 && index < Components.Count && end.Terminal is { } terminal)
                return WireEndpoint.Of(Components[index], terminal);
            return null;
        }

        foreach (var entry in file.Probes)
            if (probes.TryGetValue(entry.Number, out var probe))
                probe.Connections = entry.Connections.Select(End).OfType<WireEndpoint>().Distinct().ToList();

        foreach (var entry in file.Wires)
            Wires.Add(new Wire { From = End(entry.From), To = End(entry.To), Note = entry.Note });

        BuildPickerPoints();
    }

    private WireEnd ToFile(WireEndpoint? end) => new()
    {
        Probe = end?.Probe?.Number,
        Pin = end?.Pin?.Pin,
        Component = end?.Terminal is { } terminal ? Components.IndexOf(terminal.Component) : null,
        Terminal = end?.Terminal?.Terminal
    };

    private void SaveWiring(FixtureFile file)
    {
        file.Components = Components.Select(c => new ComponentEntry
        {
            Designator = c.Designator,
            Description = c.Description,
            Manufacturer = c.Manufacturer,
            PartNumber = c.PartNumber,
            Terminals = c.Terminals.ToList(),
            Note = c.Note
        }).ToList();

        file.Wires = Wires.Select(w => new WireEntry { From = ToFile(w.From), To = ToFile(w.To), Note = w.Note }).ToList();
    }
}
