using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.ViewModels;

namespace ATLab.Services;

/// <summary>Keeps the script list of the Scripting tab in sync with the script repository.</summary>
public class ScriptService : IScriptService
{
    private readonly IScriptRepository _repository;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public ObservableCollection<ScriptViewModel> Scripts { get; } = new();

    private readonly IMessageBoxService _messageBoxService;
    private readonly ProjectModel _projectModel;

    public event Action<ScriptViewModel>? ScriptSaved;

    public ScriptService(IScriptRepository repository, IMessageBoxService messageBoxService, ProjectModel projectModel)
    {
        _repository = repository;
        _messageBoxService = messageBoxService;
        _projectModel = projectModel;
    }

    public async Task LoadAllAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            var models = await _repository.LoadAllAsync();
            
            // Sync logic
            Scripts.Clear();
            foreach (var model in models)
                Scripts.Add(new ScriptViewModel(_repository, model));
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<bool> SaveAsync(ScriptViewModel script)
    {
        try
        {
            var changes = await script.SaveAsync();
            _projectModel.UpdateScriptVariables(script.Id, changes);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Text_ScriptSaveFailed", script, ex);
            return false;
        }

        // If it's a new script not yet in the collection, add it
        if (!Scripts.Contains(script))
            Scripts.Add(script);

        ScriptSaved?.Invoke(script);
        return true;
    }

    public async Task<bool> DeleteAsync(ScriptViewModel script)
    {
        try
        {
            await _repository.DeleteAsync(script.Id, script.Name);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Text_ScriptDeleteFailed", script, ex);
            return false;
        }

        Scripts.Remove(script);
        return true;
    }

    private Task ShowErrorAsync(string text, ScriptViewModel script, Exception ex) =>
        _messageBoxService.ShowMessageAsync(
            LocalizationService.Instance["Title_Warning"],
            string.Format(LocalizationService.Instance[text], script.Name, ex.Message));

    public async Task<bool> ConfirmUnsavedAsync()
    {
        var unsaved = Scripts.Where(s => s.IsDirty).ToList();
        if (unsaved.Count == 0)
            return true;

        var choice = await _messageBoxService.ShowSaveChangesAsync(
            LocalizationService.Instance["Title_UnsavedChanges"],
            string.Format(LocalizationService.Instance["Text_UnsavedScripts"], string.Join(", ", unsaved.Select(s => $"'{s.Name}'"))));

        switch (choice)
        {
            case SaveChangesChoice.Cancel:
                return false;
            case SaveChangesChoice.Save:
                foreach (var script in unsaved)
                    if (!await SaveAsync(script))
                        return false;
                break;
        }

        return true;
    }

    public ScriptViewModel CreateNew()
    {
        const string baseName = "New Script";
        var name = baseName;
        for (var number = 2; Scripts.Any(s => s.Name == name); number++)
            name = $"{baseName} {number}";

        return new ScriptViewModel(_repository, new CustomScript { Name = name, Description = "" }, isNew: true);
    }
}