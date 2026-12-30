using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Project commands of the toolbar: creates, opens and saves projects and checks a loaded project against the
/// connected hardware.
/// </summary>
public class ProjectController : IProjectController
{
    private readonly IProjectDocumentService _projectDocumentService;
    private readonly ILoggingService _loggingService;
    private readonly IHardwareInfo _hardwareInfo;
    private readonly ProjectModel _projectModel;
    private readonly IMessageBoxService _messageBoxService;
    private readonly IScriptRepository _scriptRepository;
    private readonly IScriptService _scriptService;
    private readonly ApplicationState _applicationState;

    public ProjectController(
        IProjectDocumentService projectDocumentService,
        ILoggingService loggingService,
        IHardwareAccessor hardwareAccessor,
        ProjectModel projectModel,
        IMessageBoxService messageBoxService,
        IScriptRepository scriptRepository,
        IScriptService scriptService,
        ApplicationState applicationState)
    {
        _applicationState = applicationState;
        _projectDocumentService = projectDocumentService;
        _loggingService = loggingService;
        _hardwareInfo = hardwareAccessor.Hardware.HardwareInfo;
        _projectModel = projectModel;
        _messageBoxService = messageBoxService;
        _scriptRepository = scriptRepository;
        _scriptService = scriptService;

        _scriptRepository.RepositoryFolderChanged += (_, folderPath) =>
        {
            _projectModel.ScriptFolderPath = folderPath;
        };
    }

    public async Task<bool> NewProjectAsync()
    {
        if (!await _scriptService.ConfirmUnsavedAsync() || !await _projectDocumentService.NewProjectAsync())
            return false;

        _projectModel.CreateEmptyProject();
        _scriptRepository.SetRepositoryFolder(null);
        _projectModel.IsProjectOpen = true;
        return true;
    }

    /// <summary>Closes the project after asking about unsaved changes; the main window returns to the welcome screen.</summary>
    public async Task<bool> CloseProjectAsync()
    {
        if (!await _scriptService.ConfirmUnsavedAsync() || !await _projectDocumentService.CloseProjectAsync())
            return false;

        _scriptRepository.SetRepositoryFolder(null);
        _projectModel.IsProjectOpen = false;
        return true;
    }

    public async Task SaveFileAsync() => await _projectDocumentService.SaveAsync();

    public async Task SaveFileAsAsync() => await _projectDocumentService.SaveAsAsync();

    public async Task<bool> LoadFileWithDialogAsync()
    {
        try
        {
            var path = await _projectDocumentService.PickProjectFileAsync();
            return path != null && await OpenPathAsync(path);
        }
        catch (Exception ex)
        {
            _loggingService.Error("Failed to load file: " + ex.Message);
            return false;
        }
    }

    public async Task<bool> LoadFileAsync(string path)
    {
        try
        {
            return await OpenPathAsync(Path.GetFullPath(path));
        }
        catch (Exception ex)
        {
            _loggingService.Error($"Failed to load file {path}: " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Reads the project file and takes it over; the open project is only replaced once the file was read. Unsaved
    /// changes are asked about before reading, the file may be the open project itself. The main window shows the
    /// progress dialog meanwhile; reading a file on a network share can take a while.
    /// </summary>
    private async Task<bool> OpenPathAsync(string path)
    {
        if (!await _scriptService.ConfirmUnsavedAsync() || !await _projectDocumentService.ConfirmAndContinueIfDirtyAsync())
            return false;

        _applicationState.LoadingProjectPath = path;
        try
        {
            var dto = await _projectDocumentService.OpenAsync(path);
            if (dto == null)
                return false;

            await CheckForHardwareCompatibility(_hardwareInfo, dto);

            using (_projectModel.SuppressDirtyTracking())
            {
                _projectDocumentService.Apply(dto, path);
                _scriptRepository.SetRepositoryFolder(_projectModel.ScriptFolderPath);
            }

            _projectModel.IsProjectOpen = true;
            return true;
        }
        finally
        {
            _applicationState.LoadingProjectPath = null;
        }
    }

    private async Task CheckForHardwareCompatibility(IHardwareInfo hardwareInfo, AtlabFileDto dto)
    {
        List<string> warnings = [];

        var allSteps = dto.Modules.SelectMany(m => m.TestSteps).ToList();

        var highestUsedMatrixChannel =
            allSteps
                .Select(s => Math.Max(s.MatrixState.ActiveChannelHigh, s.MatrixState.ActiveChannelLow))
                .DefaultIfEmpty(-1)
                .Max();

        var highestUsedStimChannel =
            allSteps
                .Where(s => s.StimState?.EnabledChannels != null)
                .SelectMany(s => s.StimState!.EnabledChannels)
                .DefaultIfEmpty(-1)
                .Max();

        var highestUsedExtStimChannel =
            allSteps
                .Where(s => s.ExtStimState?.EnabledChannels != null)
                .SelectMany(s => s.ExtStimState!.EnabledChannels)
                .DefaultIfEmpty(-1)
                .Max();

        var localization = LocalizationService.Instance;

        if (hardwareInfo.MeasChannelCount < highestUsedMatrixChannel)
            warnings.Add(string.Format(localization["Text_MissingMatrixChannels"], hardwareInfo.MeasChannelCount, highestUsedMatrixChannel));

        if (hardwareInfo.StimChannelCount < highestUsedStimChannel)
            warnings.Add(string.Format(localization["Text_MissingStimChannels"], hardwareInfo.StimChannelCount, highestUsedStimChannel));

        if (hardwareInfo.ExtStimChannelCount < highestUsedExtStimChannel)
            warnings.Add(string.Format(localization["Text_MissingExtStimChannels"], hardwareInfo.ExtStimChannelCount, highestUsedExtStimChannel));

        if (warnings.Count > 0)
        {
            warnings.Insert(0, localization["Text_MissingHardwareChannels"]);
            warnings.Insert(1,"");
            warnings.Add("");
            warnings.Add(localization["Text_UnavailableChannelsLostOnSave"]);

            var message = string.Join(Environment.NewLine, warnings);
            await _messageBoxService.ShowMessageAsync(localization["Title_Warning"], message);
        }
    }
}