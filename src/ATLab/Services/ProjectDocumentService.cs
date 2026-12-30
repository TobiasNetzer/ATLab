using System;
using System.IO;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// File dialogs, unsaved-changes confirmation and the remembered last project around the project file.
/// </summary>
public class ProjectDocumentService : IProjectDocumentService
{
    private readonly IFileDialogService _fileDialogService;
    private readonly IProjectFileService _projectFileService;
    private readonly ISettingsService _settingsService;
    private readonly IMessageBoxService _messageBoxService;
    private readonly IHardwareAccessor _hardwareAccessor;
    private readonly ApplicationState _applicationState;
    private readonly ILoggingService _loggingService;
    private readonly ProjectModel _projectModel;
    
    public ProjectDocumentService(
        IFileDialogService fileDialogService,
        IProjectFileService projectFileService,
        ISettingsService settingsService,
        IMessageBoxService messageBoxService,
        IHardwareAccessor hardwareAccessor,
        ApplicationState applicationState,
        ILoggingService loggingService,
        ProjectModel projectModel)
    {
        _fileDialogService = fileDialogService;
        _projectFileService = projectFileService;
        _settingsService = settingsService;
        _messageBoxService = messageBoxService;
        _hardwareAccessor = hardwareAccessor;
        _applicationState = applicationState;
        _loggingService = loggingService;
        _projectModel = projectModel;
    }

    public async Task<string?> PickProjectFileAsync()
    {
        var file = await _fileDialogService.OpenFileAsync("ATLab files", new[] { "atlab" });
        return file?.Path.LocalPath;
    }

    public async Task<AtlabFileDto?> OpenAsync(string path)
    {
        var dto = await _projectFileService.LoadAsync(path);
        if (dto == null)
            return dto;

        if (!await IsForActiveTestHardwareAsync(dto, path))
            return null;

        return dto;
    }

    public void Apply(AtlabFileDto dto, string path)
    {
        _projectModel.Load(dto, path);
        _settingsService.Settings.LastOpenedFile = path;
    }

    /// <summary>
    /// A project only opens on the test hardware it was developed for, compared by the device ID the hardware
    /// reports. The simulator is checked the same way: it reports the ID of the hardware it simulates.
    /// </summary>
    private async Task<bool> IsForActiveTestHardwareAsync(AtlabFileDto dto, string path)
    {
        var targetId = TestHardwareIdFormat.Parse(dto.TargetTestHardwareId);
        var active = _hardwareAccessor.Hardware.HardwareInfo;

        if (targetId == active.DeviceId)
            return true;

        var localization = LocalizationService.Instance;
        var message = string.Format(
            localization[_applicationState.IsSimulationMode ? "Text_WrongSimulatedTestHardware" : "Text_WrongTestHardware"],
            Path.GetFileName(path),
            TestHardwareIdFormat.Format(targetId),
            TestHardwareIdFormat.GetDisplayName(active.DeviceName, active.DeviceId));

        _loggingService.Error(message);
        await _messageBoxService.ShowMessageAsync(localization["Title_WrongTestHardware"], message);
        return false;
    }

    public async Task<bool> SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(_projectModel.FilePath))
            return await SaveAsAsync();

        return await WriteAsync(_projectModel.FilePath);
    }

    public async Task<bool> SaveAsAsync()
    {
        var suggestedName = string.IsNullOrWhiteSpace(_projectModel.FilePath)
            ? "Untitled.atlab"
            : Path.GetFileName(_projectModel.FilePath);
        var file = await _fileDialogService.SaveFileAsync("ATLab files", suggestedName, "atlab", new[] { "atlab" });

        if (file is null)
            return false;

        // Typed relative paths start at the folder the project had until now
        _projectModel.MakePathsAbsolute();
        return await WriteAsync(file.Path.LocalPath);
    }

    private async Task<bool> WriteAsync(string path)
    {
        // Cleared before writing, so a change made meanwhile marks the project again
        var wasDirty = _projectModel.IsDirty;
        try
        {
            var dto = _projectModel.ToDto(path);
            _projectModel.MarkSaved();
            await _projectFileService.SaveAsync(path, dto);
        }
        catch (Exception ex)
        {
            if (wasDirty)
                _projectModel.MarkDirty();

            await _messageBoxService.ShowMessageAsync(
                LocalizationService.Instance["Title_ProjectNotSaved"],
                string.Format(LocalizationService.Instance["Text_ProjectNotSaved"], Path.GetFileName(path), ex.Message));
            return false;
        }

        _projectModel.FilePath = path;
        _settingsService.Settings.LastOpenedFile = path;
        return true;
    }

    public async Task<bool> NewProjectAsync()
    {
        if (!await ConfirmAndContinueIfDirtyAsync())
            return false;

        _projectModel.Reset();
        return true;
    }

    /// <summary>
    /// Asks about unsaved changes, then empties the project. It is no longer the last opened file, so the next start
    /// shows the welcome screen.
    /// </summary>
    public async Task<bool> CloseProjectAsync()
    {
        if (!await ConfirmAndContinueIfDirtyAsync())
            return false;

        _projectModel.Reset();
        _settingsService.Settings.LastOpenedFile = "";
        return true;
    }

    /// <summary>
    /// Unsaved changes: saves them (Save As for a new project) or discards them, as the user chooses. False if the
    /// user canceled, also when the Save As dialog was canceled.
    /// </summary>
    public async Task<bool> ConfirmAndContinueIfDirtyAsync()
    {
        if (_projectModel.IsDirty)
        {
            var choice = await _messageBoxService.ShowSaveChangesAsync(
                LocalizationService.Instance["Title_UnsavedChanges"],
                LocalizationService.Instance["Text_UnsavedChanges"]);

            switch (choice)
            {
                case SaveChangesChoice.Save:
                    if (!await SaveAsync())
                        return false;
                    break;
                case SaveChangesChoice.Cancel:
                    return false;
            }
        }

        // Discarded changes stay marked until the project is replaced, in case that fails
        return true;
    }
}