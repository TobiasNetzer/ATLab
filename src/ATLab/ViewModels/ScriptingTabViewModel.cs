using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>
/// Scripting tab: lists, creates, edits and deletes the scripts of the script folder, and runs the selected script
/// for testing.
/// </summary>
public partial class ScriptingTabViewModel : ViewModelBase
{
    private readonly IScriptService _scriptService;
    private readonly IScriptRepository _repository;
    private readonly IMessageBoxService _messageBoxService;

    [ObservableProperty]
    private string? _scriptFolderPath;

    public ObservableCollection<ScriptViewModel> Scripts => _scriptService.Scripts;

    public ScriptRunnerViewModel ScriptRunner { get; }

    [ObservableProperty]
    private ScriptViewModel? _selectedScript;

    public ScriptingTabViewModel(
        IScriptService scriptService,
        IScriptRepository repository,
        IMessageBoxService messageBoxService,
        ScriptRunnerViewModel testRun,
        ProjectModel projectModel)
    {
        _scriptService = scriptService;
        ScriptRunner = testRun;
        _repository = repository;
        _messageBoxService = messageBoxService;
        ScriptFolderPath = projectModel.ScriptFolderPath;

        UpdateTitle();
        LocalizationService.Instance.PropertyChanged += (_, _) => UpdateTitle();
        
        _repository.RepositoryFolderChanged += async (_, folderPath) =>
        {
            await LoadScripts();
            ScriptFolderPath = projectModel.ScriptFolderPath;
        };
    }

    private bool CanExecute() => SelectedScript != null;

    partial void OnSelectedScriptChanged(ScriptViewModel? value)
    {
        DeleteScriptCommand.NotifyCanExecuteChanged();
        SaveScriptCommand.NotifyCanExecuteChanged();
        ScriptRunner.Script = value;
    }

    private void Script_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScriptViewModel.IsDirty))
            UpdateTitle();
    }

    private void UpdateTitle()
    {
        var baseTitle = LocalizationService.Instance["Tab_Scripting"];
        Title = Scripts.Any(s => s.IsDirty) ? $"{baseTitle}*" : baseTitle;
    }

    [RelayCommand]
    private async Task ReloadScripts()
    {
        if (await _scriptService.ConfirmUnsavedAsync())
            await LoadScripts();
    }

    private async Task LoadScripts()
    {
        var selectedId = SelectedScript?.Id;

        await _scriptService.LoadAllAsync();

        foreach (var script in Scripts)
        {
            script.PropertyChanged -= Script_PropertyChanged;
            script.PropertyChanged += Script_PropertyChanged;
        }

        UpdateTitle();

        SelectedScript = Scripts.FirstOrDefault(s => s.Id == selectedId) ?? Scripts.FirstOrDefault();
    }

    [RelayCommand]
    private async Task NewScript()
    {
        var vm = _scriptService.CreateNew();
        Scripts.Add(vm);

        vm.PropertyChanged += Script_PropertyChanged;
        SelectedScript = vm;

        await _scriptService.SaveAsync(vm);
        UpdateTitle();
    }

    [RelayCommand(CanExecute = nameof(CanExecute))]
    private async Task DeleteScript()
    {
        if (SelectedScript is null) return;

        var confirm = await _messageBoxService.ShowConfirmationDestructiveAsync(
            LocalizationService.Instance["Title_DeleteScript"],
            LocalizationService.Instance["Text_DeleteScript"]);

        if (!confirm) return;

        var vmToRemove = SelectedScript;
        var index = Scripts.IndexOf(vmToRemove);

        if (!await _scriptService.DeleteAsync(vmToRemove)) return;

        vmToRemove.PropertyChanged -= Script_PropertyChanged;
        SelectedScript = Scripts.ElementAtOrDefault(index) ?? Scripts.LastOrDefault();
        UpdateTitle();
    }

    [RelayCommand(CanExecute = nameof(CanExecute))]
    private async Task SaveScript()
    {
        if (SelectedScript is null) return;

        await _scriptService.SaveAsync(SelectedScript);
        UpdateTitle();
    }

    [RelayCommand]
    private async Task ChangeRepository()
    {
        // Setting the folder loads its scripts
        if (await _repository.PickFolderAsync() is { } folder && await _scriptService.ConfirmUnsavedAsync())
            _repository.SetRepositoryFolder(folder);
    }
}