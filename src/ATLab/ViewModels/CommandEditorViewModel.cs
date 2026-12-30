using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using ATLab.Interfaces;
using ATLab.Models;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>Step editor for the Command source: device, command and timeout.</summary>
public partial class CommandEditorViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly ProjectModel _projectModel;
    
    public ObservableCollection<Device> Devices => _projectModel.Devices;

    [ObservableProperty]
    private Device? _selectedDevice;
    
    [ObservableProperty]
    private ScriptCommand _command = new();
    
    [ObservableProperty]
    private string _timeoutMs = string.Empty;
    
    [ObservableProperty]
    private bool _isExpanded;
    
    private TestStep? _currentTestStep;
    
    public CommandEditorViewModel(
        ISettingsService settingsService,
        ProjectModel projectModel)
    {
        _settingsService = settingsService;
        _projectModel = projectModel;
        
        IsExpanded = settingsService.Settings.IsCommandEditorExpanded;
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
        _settingsService.Settings.IsCommandEditorExpanded = value;
    }
    
    partial void OnTimeoutMsChanged(string value)
    {
        // An invalid entry is replaced by the previous value
        if (int.TryParse(value, out var result) && result >= 0)
            Command.TimeoutMs = result;

        Dispatcher.UIThread.Post(UpdateStringProperties);
    }

    private void UpdateStringProperties()
    {
        if (_currentTestStep == null)
            return;

        TimeoutMs = _currentTestStep.Command.TimeoutMs.ToString();
        OnPropertyChanged(nameof(TimeoutMs));
    }
    
    public void LoadTestStep(TestStepViewModel? testStepViewModel)
    {
        if (_currentTestStep != null)
            _currentTestStep.PropertyChanged -= TestStepPropertyChanged;

        _currentTestStep = testStepViewModel?.TestStep;

        if (_currentTestStep == null)
            return;

        _currentTestStep.PropertyChanged += TestStepPropertyChanged;
        SelectedDevice = Devices.FirstOrDefault(d => d.Id == _currentTestStep.TargetDeviceId);
        Command =  _currentTestStep.Command;
        UpdateStringProperties();
    }

    private void TestStepPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Another editor may have changed the device, all of them use the same one
        if (e.PropertyName == nameof(TestStep.TargetDeviceId))
            SelectedDevice = Devices.FirstOrDefault(d => d.Id == _currentTestStep?.TargetDeviceId);
    }

    [RelayCommand]
    void RemoveDevice()
    {
        SelectedDevice = null;
        
        if (_currentTestStep != null)
            _currentTestStep.TargetDeviceId = string.Empty;
    }
    
    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;
}