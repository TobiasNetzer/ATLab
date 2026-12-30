using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using ATLab.Interfaces;
using ATLab.Models;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>Step editor for the Script source: device, script and the values of the script variables.</summary>
public partial class ScriptSelectorViewModel : ViewModelBase
{
    private readonly IScriptService _scriptService;
    private readonly ISettingsService _settingsService;
    private readonly ProjectModel _projectModel;
    
    public ObservableCollection<Device> Devices => _projectModel.Devices;
    public ObservableCollection<ScriptViewModel> Scripts => _scriptService.Scripts;

    [ObservableProperty]
    private ObservableCollection<CustomVariable>? _scriptVariables;

    [ObservableProperty]
    private Device? _selectedDevice;

    [ObservableProperty]
    private ScriptViewModel? _selectedScript;

    private TestStep? _currentTestStep;

    [ObservableProperty]
    private bool _isBusy;
    
    [ObservableProperty]
    private bool _isExpanded;

    private bool _isSyncing;
    
    public ScriptSelectorViewModel(
        IScriptService scriptService,
        ISettingsService settingsService,
        ProjectModel projectModel)
    {
        _scriptService = scriptService;
        _settingsService = settingsService;
        _projectModel = projectModel;
        
        IsExpanded = settingsService.Settings.IsScriptSelectorExpanded;

        // The scripts are loaded in the background after a project was opened and when they are reloaded
        Scripts.CollectionChanged += (_, _) => RefreshScript();
    }

    private bool _isRefreshPending;

    private void RefreshScript()
    {
        if (_isRefreshPending)
            return;

        _isRefreshPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _isRefreshPending = false;
            if (_currentTestStep == null || SelectedScript != null && Scripts.Contains(SelectedScript))
                return;

            using (_projectModel.SuppressDirtyTracking())
                LoadScript();
        });
    }

    private void LoadScript()
    {
        _isSyncing = true;
        try
        {
            SelectedScript = Scripts.FirstOrDefault(s => s.Id == _currentTestStep?.ScriptId);
            SyncVariables();
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void TestStepPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Another editor may have changed the device, all of them use the same one
        if (e.PropertyName == nameof(TestStep.TargetDeviceId))
            SelectedDevice = Devices.FirstOrDefault(d => d.Id == _currentTestStep?.TargetDeviceId);
    }

    public void LoadTestStep(TestStepViewModel? testStepViewModel)
    {
        if (_currentTestStep != null)
            _currentTestStep.PropertyChanged -= TestStepPropertyChanged;

        _currentTestStep = testStepViewModel?.TestStep;
        LoadScript();

        if (_currentTestStep == null)
            return;

        _currentTestStep.PropertyChanged += TestStepPropertyChanged;
        SelectedDevice = Devices.FirstOrDefault(d => d.Id == _currentTestStep.TargetDeviceId);
    }

    partial void OnSelectedScriptChanged(ScriptViewModel? value)
    {
        if (value == null) return;
        if (_isSyncing) return;

        if (_currentTestStep != null)
        {
            _currentTestStep.ScriptId = value?.Id ?? string.Empty;
            SyncVariables();
            return;
        }
        
        if (SelectedScript == null)
        {
            ScriptVariables = null;
            return;
        }
        
        var stepVars = SelectedScript.Variables;
        if (stepVars.Count == 0)
        {
            ScriptVariables = null;
            return;
        }
        
        ScriptVariables = new();
        foreach (var v in stepVars)
        {
            ScriptVariables.Add(v);
        }
    }

    partial void OnSelectedDeviceChanged(Device? value)
    {
        if (value == null) return;
        if (_currentTestStep != null)
        {
            _currentTestStep.TargetDeviceId = value?.Id ?? string.Empty;
        }
    }
    
    partial void OnIsExpandedChanged(bool value)
    {
        _settingsService.Settings.IsScriptSelectorExpanded = value;
    }

    private void SyncVariables()
    {
        if (_currentTestStep == null)
        {
            ScriptVariables = null;
            return;
        }

        if (SelectedScript == null)
        {
            // A script that is not found (not loaded yet, or its folder is missing) keeps the values of the step
            if (_currentTestStep.ScriptId.Length == 0)
                _currentTestStep.ScriptVariables.Clear();

            ScriptVariables = null;
            return;
        }

        var scriptVars = SelectedScript.Variables;
        var stepVars = _currentTestStep.ScriptVariables;

        // Remove variables that are no longer in the script
        var toRemove = stepVars.Where(sv => scriptVars.All(v => v.Name != sv.Name)).ToList();
        foreach (var v in toRemove) stepVars.Remove(v);

        // Add or update variables from the script
        foreach (var v in scriptVars)
        {
            var existing = stepVars.FirstOrDefault(sv => sv.Name == v.Name);
            if (existing == null)
            {
                stepVars.Add(v.Clone());
            }
            // If it exists, we keep the user's value
        }

        if (stepVars.Count == 0)
        {
            ScriptVariables = null;
            return;
        }

        // Sync the local collection
        ScriptVariables = new();
        foreach (var v in stepVars)
        {
            ScriptVariables.Add(v);
        }
    }

    [RelayCommand]
    void RemoveDevice()
    {
        SelectedDevice = null;
        
        if (_currentTestStep != null)
            _currentTestStep.TargetDeviceId = string.Empty;
    } 
    

    [RelayCommand]
    void RemoveScript()
    { 
        SelectedScript = null;
        ScriptVariables = null;

        if (_currentTestStep == null)
             return;
        
        _currentTestStep.ScriptId = string.Empty;
        _currentTestStep.ScriptVariables.Clear();
    }
    
    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

}