using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using ATLab.Helpers;
using ATLab.Pcb.Fixture;
using ATLab.Records;
using ATLab.Services;
using ATLab.Interfaces;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.Models;

/// <summary>
/// The open project: modules and steps, devices, variables, channel names, settings, documentation and boundary
/// scan setup. Tracks unsaved changes.
/// </summary>
public partial class ProjectModel : ObservableObject
{
    private readonly IHardwareAccessor _hardwareAccessor;
    private IHardwareInfo HardwareInfo => _hardwareAccessor.Hardware.HardwareInfo;
    
    [ObservableProperty]
    private bool _isDirty;

    /// <summary>Raised when the content is given up for that of another project, whether it is new, opened or closed.</summary>
    public event Action? Replaced;

    /// <summary>False until a project was created or opened; the main window shows the welcome screen meanwhile.</summary>
    [ObservableProperty]
    private bool _isProjectOpen;
    
    [ObservableProperty]
    private string? _filePath;
    
    [ObservableProperty]
    private string? _scriptFolderPath;

    /// <summary>
    /// Device ID of the test hardware the project is developed for. New projects take the ID of the active hardware
    /// (or the simulated one); projects only open on hardware with the same ID.
    /// </summary>
    public ushort TargetTestHardwareId { get; private set; }

    public string ProjectName =>
        string.IsNullOrEmpty(FilePath)
            ? "Untitled"
            : Path.GetFileNameWithoutExtension(FilePath);
    
    public ProjectSettings Settings { get; }
    public ProjectDocumentation Documentation { get; } = new();
    public DeviceUnderTestInfo DeviceUnderTestInfo { get; } = new();
    public BoundaryScanConfiguration BoundaryScan { get; } = new();

    /// <summary>KiCad board of the device under test and the nets of the adapter pins.</summary>
    public BoardLink Board { get; } = new();

    public ObservableCollection<TestModule> Modules { get; } = new();
    public ObservableCollection<Device> Devices { get; } = new();
    public ObservableCollection<CustomVariable> RuntimeVariables { get; } = new();
    public ObservableCollection<CustomRelayChannelName> StimChannelNames { get; } = new();
    public ObservableCollection<CustomRelayChannelName> ExtStimChannelNames { get; } = new();
    public ObservableCollection<CustomRelayChannelName> MeasChannelNames { get; } = new();
    
    public Action? RuntimeVariableChanged;
    
    private int _suppressChangesCount;
    
    public ProjectModel(IHardwareAccessor hardwareAccessor, ProjectSettings settings)
    {
        _hardwareAccessor = hardwareAccessor;
        Settings = settings;
        TargetTestHardwareId = HardwareInfo.DeviceId;

        InitializeRelayChannels();
        
        Modules.CollectionChanged += ModulesChanged;
        Settings.SettingsChanged += MarkDirty;
        Documentation.DocumentationChanged += MarkDirty;
        DeviceUnderTestInfo.DeviceUnderTestInfoChanged += MarkDirty;
        BoundaryScan.ConfigurationChanged += MarkDirty;
        Board.ConfigurationChanged += MarkDirty;
        Board.ConfigurationChanged += ApplyNetChannelLabels;

        Devices.CollectionChanged += DevicesChanged;
        RuntimeVariables.CollectionChanged += RuntimeVariablesChanged;

        StimChannelNames.CollectionChanged += RelayChannelNamesChanged;
        ExtStimChannelNames.CollectionChanged += RelayChannelNamesChanged;
        MeasChannelNames.CollectionChanged += RelayChannelNamesChanged;

        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ScriptFolderPath))
                MarkDirty();
        };

        foreach (var device in Devices)
            SubscribeToDevice(device);

        foreach (var variable in RuntimeVariables)
            SubscribeToVariable(variable);

        foreach (var channel in StimChannelNames)
            SubscribeToRelayChannel(channel);

        foreach (var channel in ExtStimChannelNames)
            SubscribeToRelayChannel(channel);

        foreach (var channel in MeasChannelNames)
            SubscribeToRelayChannel(channel);
    }
    
    public void Reset()
    {
        using (SuppressDirtyTracking())
        {
            Settings.ResetToDefault();
            Documentation.ResetToDefault();
            DeviceUnderTestInfo.ResetToDefault();
            BoundaryScan.ResetToDefault();
            Board.ResetToDefault();
            
            Modules.Clear();
            
            Devices.Clear();
            
            RuntimeVariables.Clear();
            
            foreach (var channel in StimChannelNames)
                channel.SetManualName(string.Empty);

            foreach (var channel in ExtStimChannelNames)
                channel.SetManualName(string.Empty);

            foreach (var channel in MeasChannelNames)
                channel.SetManualName(string.Empty);

            FilePath = null;
            ScriptFolderPath = null;
            TargetTestHardwareId = HardwareInfo.DeviceId;
        }

        IsDirty = false;
        Replaced?.Invoke();
    }
    
    /// <summary>
    /// Creates the serializable form of the project. Paths inside the project folder are stored relative.
    /// </summary>
    /// <param name="filePath">File the project is written to; null for its current file.</param>
    public AtlabFileDto ToDto(string? filePath = null)
    {
        filePath ??= FilePath;
        var pathService = string.IsNullOrWhiteSpace(filePath)
            ? null
            : new PathService(filePath);

        var modulesClone = Modules.Select(module => module.Clone(true)).ToList();
        var documentationClone = Documentation.Clone();
        var settingsClone = Settings.Clone();
        var boundaryScanClone = BoundaryScan.Clone();

        foreach (var step in modulesClone.SelectMany(m => m.TestSteps))
            step.UpdateDtos(pathService);

        if (pathService != null)
        {
            documentationClone.PrepareForSave(pathService);
            settingsClone.PrepareForSave(pathService);
            boundaryScanClone.PrepareForSave(pathService);
        }

        return new AtlabFileDto
        {
            FormatId = AtlabFileDto.CurrentFormatId,
            FormatVersion = AtlabFileDto.CurrentFormatVersion,
            TargetTestHardwareId = TestHardwareIdFormat.Format(TargetTestHardwareId),
            ScriptFolderPath = pathService?.ToRelative(ScriptFolderPath ?? string.Empty) ?? ScriptFolderPath,
            Modules = modulesClone,
            // The labels entered by the user, also while net names are shown instead
            StimChannelNames = StimChannelNames.Select(c => new CustomRelayChannelName(c.ManualName, c.ChannelIndex)).ToList(),
            ExtStimChannelNames = ExtStimChannelNames.Select(c => new CustomRelayChannelName(c.ManualName, c.ChannelIndex)).ToList(),
            MeasChannelNames = MeasChannelNames.Select(c => new CustomRelayChannelName(c.ManualName, c.ChannelIndex)).ToList(),
            RuntimeVariables = RuntimeVariables.ToList(),
            Devices = Devices.Select(d => d.ForSave(pathService)).ToList(),
            ProjectSettings = settingsClone,
            ProjectDocumentation = documentationClone,
            DeviceUnderTestInfo = DeviceUnderTestInfo,
            BoundaryScan = boundaryScanClone,
            Board = Board.HasBoard || Board.IsNetNamesAsChannelLabels || Board.PinNets.Any(p => p.Net.Length > 0)
                ? Board.ForSave(pathService)
                : null
        };
    }
    
    public void CreateEmptyProject()
    {
        using (SuppressDirtyTracking())
        {
            Reset();

            var module = new TestModule
            {
                Name = TestModule.CreateDefaultName([], LocalizationService.Instance["Text_DefaultModuleName"])
            };

            var step = new TestStep();
            step.InitializeRuntimeState(HardwareInfo);
            module.TestSteps.Add(step);

            Modules.Add(module);

            MarkSaved(null);
        }
    }
    
    /// <summary>
    /// Makes the paths typed relative to the project folder absolute, before the project moves to another folder.
    /// </summary>
    public void MakePathsAbsolute()
    {
        if (string.IsNullOrWhiteSpace(FilePath))
            return;

        var pathService = new PathService(FilePath);
        using (SuppressDirtyTracking())
        {
            foreach (var step in Modules.SelectMany(m => m.TestSteps))
                step.RestoreAfterLoad(pathService);
            foreach (var device in Devices)
                device.RestoreAfterLoad(pathService);

            Settings.RestoreAfterLoad(pathService);
            Documentation.RestoreAfterLoad(pathService);
            BoundaryScan.RestoreAfterLoad(pathService);
            Board.RestoreAfterLoad(pathService);
            if (!string.IsNullOrWhiteSpace(ScriptFolderPath))
                ScriptFolderPath = pathService.ToAbsolute(ScriptFolderPath);
        }
    }

    /// <summary>
    /// Replaces the project with a loaded project file, restores absolute paths and the runtime state of the steps.
    /// The current project stays if the file turns out to be unusable.
    /// </summary>
    public void Load(AtlabFileDto dto, string filePath)
    {
        var board = dto.Board ?? new BoardLink();
        var pathService = new PathService(filePath);
        PrepareLoaded(dto, board, pathService);
        var scriptFolder = pathService.ToAbsolute(dto.ScriptFolderPath ?? string.Empty);

        using (SuppressDirtyTracking())
        {
            try
            {
                Reset();
                TakeOver(dto, board, scriptFolder);
                MarkSaved(filePath);
            }
            catch
            {
                // Half a project must not be saved over the file
                CreateEmptyProject();
                throw;
            }
        }
    }

    /// <summary>Everything that can fail with an unusable file, done before the current project is given up.</summary>
    private void PrepareLoaded(AtlabFileDto dto, BoardLink board, PathService pathService)
    {
        foreach (var module in dto.Modules)
        {
            foreach (var step in module.TestSteps)
            {
                step.RestoreAfterLoad(pathService);
                TestStepRuntimeInitializer.InitializeRuntimeValues(step);
                step.InitializeRuntimeState(HardwareInfo);
            }

            module.Renumber();
        }

        foreach (var device in dto.Devices)
            device.RestoreAfterLoad(pathService);

        dto.ProjectSettings.RestoreAfterLoad(pathService);
        dto.ProjectDocumentation.RestoreAfterLoad(pathService);
        dto.BoundaryScan.RestoreAfterLoad(pathService);
        board.RestoreAfterLoad(pathService);
    }

    private void TakeOver(AtlabFileDto dto, BoardLink board, string scriptFolder)
    {
        TargetTestHardwareId = TestHardwareIdFormat.Parse(dto.TargetTestHardwareId);

        foreach (var module in dto.Modules)
            Modules.Add(module);

        if (Modules.Count == 0)
        {
            Modules.Add(new TestModule
            {
                Name = TestModule.CreateDefaultName([], LocalizationService.Instance["Text_DefaultModuleName"])
            });
        }
        
        foreach (var device in dto.Devices)
            Devices.Add(device);

        foreach (var variable in dto.RuntimeVariables)
            RuntimeVariables.Add(variable);
        
        ApplyRelayChannelNames(StimChannelNames, dto.StimChannelNames);
        ApplyRelayChannelNames(ExtStimChannelNames, dto.ExtStimChannelNames);
        ApplyRelayChannelNames(MeasChannelNames, dto.MeasChannelNames);
        
        ScriptFolderPath = scriptFolder.Length > 0 ? scriptFolder : null;

        Settings.CopyFrom(dto.ProjectSettings);
        Documentation.CopyFrom(dto.ProjectDocumentation);
        DeviceUnderTestInfo.CopyFrom(dto.DeviceUnderTestInfo);
        BoundaryScan.CopyFrom(dto.BoundaryScan);

        Board.CopyFrom(board);
        ApplyNetChannelLabels();
    }
    
    /// <summary>
    /// Shows the nets of the channels as their labels while the project asks for it, otherwise the labels of the user.
    /// The nets come from the pinout of the target test hardware.
    /// </summary>
    public void ApplyNetChannelLabels()
    {
        var pinout = Board.IsNetNamesAsChannelLabels
            ? AdapterPinout.Find(TestHardwareIdFormat.Format(TargetTestHardwareId))
            : null;

        // Showing other labels does not change the project
        using (SuppressDirtyTracking())
        {
            Apply(MeasChannelNames, ResourceKind.Meas);
            Apply(StimChannelNames, ResourceKind.Stim);
            Apply(ExtStimChannelNames, ResourceKind.ExtStim);
        }

        void Apply(IEnumerable<CustomRelayChannelName> channels, ResourceKind kind)
        {
            foreach (var channel in channels)
                channel.NetLabel = pinout is not null && channel.ChannelIndex is { } index
                    ? Board.ChannelLabel(pinout, kind, index)
                    : null;
        }
    }

    public IDisposable SuppressDirtyTracking()
    {
        _suppressChangesCount++;
        return new ActionOnDispose(() => _suppressChangesCount--);
    }

    public void MarkDirty()
    {
        if (_suppressChangesCount > 0)
            return;

        IsDirty = true;
    }
    
    public void MarkSaved()
    {
        IsDirty = false;
    }
    
    public void MarkSaved(string? path)
    {
        FilePath = path;
        IsDirty = false;
    }
    
    private void ModulesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // A Move lists the item in both NewItems and OldItems, handling it would end up unsubscribing the item
        if (e.Action == NotifyCollectionChangedAction.Move)
        {
            MarkDirty();
            return;
        }

        if (e.NewItems != null)
        {
            foreach (TestModule module in e.NewItems)
                SubscribeToModule(module);
        }

        if (e.OldItems != null)
        {
            foreach (TestModule module in e.OldItems)
                UnsubscribeFromModule(module);
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var module in _subscribedModules.Where(m => !Modules.Contains(m)).ToList())
                UnsubscribeFromModule(module);
        }

        MarkDirty();
    }

    // Collection.Clear() raises Reset without OldItems, so subscriptions are tracked to unhook them reliably
    private readonly HashSet<TestModule> _subscribedModules = new();

    private void SubscribeToModule(TestModule module)
    {
        if (!_subscribedModules.Add(module))
            return;

        module.PropertyChanged += ModuleChanged;
        module.TestSteps.CollectionChanged += TestStepsChanged;

        foreach (var step in module.TestSteps)
            SubscribeToTestStep(step);
    }

    private void UnsubscribeFromModule(TestModule module)
    {
        if (!_subscribedModules.Remove(module))
            return;

        module.PropertyChanged -= ModuleChanged;
        module.TestSteps.CollectionChanged -= TestStepsChanged;

        foreach (var step in module.TestSteps)
            UnsubscribeFromTestStep(step);
    }

    private void ModuleChanged(object? sender, PropertyChangedEventArgs e)
    {
        MarkDirty();
    }

    private void TestStepsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // A Move lists the item in both NewItems and OldItems, handling it would end up unsubscribing the item
        if (e.Action == NotifyCollectionChangedAction.Move)
        {
            MarkDirty();
            return;
        }

        if (e.NewItems != null)
        {
            foreach (TestStep step in e.NewItems)
                SubscribeToTestStep(step);
        }

        if (e.OldItems != null)
        {
            foreach (TestStep step in e.OldItems)
                UnsubscribeFromTestStep(step);
        }

        MarkDirty();
    }
    
    private void SubscribeToTestStep(TestStep step)
    {
        step.PropertyChanged += TestStepChanged;
    }

    private void UnsubscribeFromTestStep(TestStep step)
    {
        step.PropertyChanged -= TestStepChanged;
    }

    private void TestStepChanged(object? sender, PropertyChangedEventArgs e)
    {
        MarkDirty();
    }
    
    private void RuntimeVariablesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (CustomVariable variable in e.NewItems)
                SubscribeToVariable(variable);

        if (e.OldItems != null)
            foreach (CustomVariable variable in e.OldItems)
                UnsubscribeFromVariable(variable);

        // Clear() raises Reset without OldItems
        if (e.Action == NotifyCollectionChangedAction.Reset)
            foreach (var variable in _variableNames.Keys.Where(v => !RuntimeVariables.Contains(v)).ToList())
                UnsubscribeFromVariable(variable);

        RuntimeVariableChanged?.Invoke();
        MarkDirty();
    }
    
    // The runtime variables with the name the steps know them by
    private readonly Dictionary<CustomVariable, string> _variableNames = new();

    /// <summary>True while steps follow a renamed variable, which is no edit of the selected step.</summary>
    public bool IsUpdatingReferences { get; private set; }

    /// <summary>
    /// Steps that assign their result to the variable follow its new name. An empty name or the name of another
    /// variable is not accepted, the variable keeps its previous name. Returns whether the name has changed.
    /// </summary>
    private bool RenameVariable(CustomVariable variable)
    {
        var oldName = _variableNames[variable];
        var newName = variable.Name;

        if (newName == oldName)
            return false;

        if (newName.Length == 0 || RuntimeVariables.Any(v => !ReferenceEquals(v, variable) && v.Name == newName))
        {
            variable.Name = oldName;
            return false;
        }

        _variableNames[variable] = newName;

        IsUpdatingReferences = true;
        try
        {
            foreach (var step in Modules.SelectMany(m => m.TestSteps).Where(s => s.VariableName == oldName && oldName.Length > 0))
                step.VariableName = newName;
        }
        finally
        {
            IsUpdatingReferences = false;
        }

        return true;
    }

    /// <summary>Steps that use the script keep their values under the new names of its variables.</summary>
    public void UpdateScriptVariables(string scriptId, ScriptVariableChanges changes)
    {
        if (changes.Renamed.Count == 0 && changes.Removed.Count == 0)
            return;

        IsUpdatingReferences = true;
        try
        {
            foreach (var step in Modules.SelectMany(m => m.TestSteps).Where(s => s.ScriptId == scriptId))
            {
                foreach (var variable in step.ScriptVariables.Where(v => changes.Removed.Contains(v.Name)).ToList())
                    step.ScriptVariables.Remove(variable);

                foreach (var variable in step.ScriptVariables)
                    if (changes.Renamed.TryGetValue(variable.Name, out var newName))
                        variable.Name = newName;
            }
        }
        finally
        {
            IsUpdatingReferences = false;
        }
    }

    private void SubscribeToVariable(CustomVariable variable)
    {
        if (_variableNames.TryAdd(variable, variable.Name))
            variable.PropertyChanged += VariableChanged;
    }

    private void UnsubscribeFromVariable(CustomVariable variable)
    {
        if (_variableNames.Remove(variable))
            variable.PropertyChanged -= VariableChanged;
    }

    private void VariableChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CustomVariable.Name) && sender is CustomVariable variable && !RenameVariable(variable))
            return;

        RuntimeVariableChanged?.Invoke();
        MarkDirty();
    }
    
    private void DevicesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (Device device in e.NewItems)
                SubscribeToDevice(device);
        }

        if (e.OldItems != null)
        {
            foreach (Device device in e.OldItems)
                UnsubscribeFromDevice(device);
        }

        MarkDirty();
    }

    private void SubscribeToDevice(Device device)
    {
        device.PropertyChanged += DeviceChanged;
        device.Configuration.PropertyChanged += DeviceConfigurationChanged;
    }

    private void UnsubscribeFromDevice(Device device)
    {
        device.PropertyChanged -= DeviceChanged;
        device.Configuration.PropertyChanged -= DeviceConfigurationChanged;
    }

    private void DeviceChanged(object? sender, PropertyChangedEventArgs e)
    {
        MarkDirty();
    }

    private void DeviceConfigurationChanged(object? sender, PropertyChangedEventArgs e)
    {
        MarkDirty();
    }
    
    private void InitializeRelayChannels()
    {
        for (var i = 1; i <= HardwareInfo.StimChannelCount; i++)
            StimChannelNames.Add(new CustomRelayChannelName(string.Empty, i));

        for (var i = 1; i <= HardwareInfo.ExtStimChannelCount; i++)
            ExtStimChannelNames.Add(new CustomRelayChannelName(string.Empty, i));

        for (var i = 1; i <= HardwareInfo.MeasChannelCount; i++)
            MeasChannelNames.Add(new CustomRelayChannelName(string.Empty, i));
    }
    
    private void RelayChannelNamesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (CustomRelayChannelName channel in e.NewItems)
                SubscribeToRelayChannel(channel);
        }

        if (e.OldItems != null)
        {
            foreach (CustomRelayChannelName channel in e.OldItems)
                UnsubscribeFromRelayChannel(channel);
        }

        MarkDirty();
    }

    private void SubscribeToRelayChannel(CustomRelayChannelName channel)
    {
        channel.PropertyChanged += RelayChannelChanged;
    }

    private void UnsubscribeFromRelayChannel(CustomRelayChannelName channel)
    {
        channel.PropertyChanged -= RelayChannelChanged;
    }

    private void RelayChannelChanged(object? sender, PropertyChangedEventArgs e)
    {
        MarkDirty();
    }
    
    private static void ApplyRelayChannelNames(
        ObservableCollection<CustomRelayChannelName> target,
        IReadOnlyList<CustomRelayChannelName> source)
    {
        for (var i = 0; i < Math.Min(target.Count, source.Count); i++)
        {
            target[i].SetManualName(source[i].ChannelName);
        }
    }
    
    partial void OnFilePathChanged(string? value)
    {
        OnPropertyChanged(nameof(ProjectName));
    }
}