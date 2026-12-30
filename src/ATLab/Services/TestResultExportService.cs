using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Records;
using ATLab.ViewModels;

namespace ATLab.Services;

/// <summary>
/// Exports CSV, PDF and JSON files after a run according to the project settings, named after serial number and start
/// time, and adds the run to the result database. Each format is written on its own: a problem with one of them does not
/// affect the others.
/// </summary>
public class TestResultExportService : ITestResultExportService
{
    private readonly ProjectModel _projectModel;
    private readonly ProjectSettings _settings;
    private readonly ICsvExportService _csvExportService;
    private readonly IPdfExportService _pdfExportService;
    private readonly IJsonExportService _jsonExportService;
    private readonly IDatabaseExportService _databaseExportService;
    private readonly ITestResultBuilder _testResultBuilder;
    private readonly IDeviceIdentificationService _deviceIdentificationService;
    private readonly ILoggingService _loggingService;

    public TestResultExportService(
        ProjectModel projectModel,
        ICsvExportService csvExportService,
        IPdfExportService pdfExportService,
        IJsonExportService jsonExportService,
        IDatabaseExportService databaseExportService,
        ITestResultBuilder testResultBuilder,
        IDeviceIdentificationService deviceIdentificationService,
        ILoggingService loggingService)
    {
        _projectModel = projectModel;
        _settings = projectModel.Settings;
        _csvExportService = csvExportService;
        _pdfExportService = pdfExportService;
        _jsonExportService = jsonExportService;
        _databaseExportService = databaseExportService;
        _testResultBuilder = testResultBuilder;
        _deviceIdentificationService = deviceIdentificationService;
        _loggingService = loggingService;
    }

    public async Task SaveAsync(IEnumerable<TestStepViewModel> steps, TestInfo testInfo)
    {
        if (!_settings.IsSaveTestResult || !_settings.IsUseSerialNumber) return;
        if (_settings.SaveTestResultOptions == SaveTestResultOptions.ONLY_WHEN_PASSED && testInfo.FailedSteps > 0) return;

        try
        {
            var timestamp = testInfo.StartTime.ToString("yyyy-MM-dd_HH-mm-ss");
            var filename = $"{ToFileName(testInfo.SerialNumber)}_{timestamp}";
            // The loops of a continuous run can start within the same second
            if (testInfo.LoopIndex is { } loop)
                filename += $"_Loop{loop}";
            var stepList = steps.ToList();

            // Each format resolves its own folder, so a missing path only skips that format
            var csvPath = _settings.IsExportCsv
                ? GetFilePath(_settings.CsvOutputPath, "CSV", filename, testInfo)
                : null;
            var pdfPath = _settings.IsExportPdf
                ? GetFilePath(_settings.PdfOutputPath, "PDF", filename, testInfo)
                : null;
            var jsonPath = _settings.IsExportJson
                ? GetFilePath(_settings.JsonOutputPath, "JSON", filename, testInfo)
                : null;

            (csvPath, pdfPath, jsonPath) = GetUnusedPaths(csvPath, pdfPath, jsonPath);

            if (csvPath != null)
                await _csvExportService.ExportToPathAsync(stepList, csvPath);

            if (pdfPath == null && jsonPath == null && !_settings.IsExportDatabase)
                return;

            // Queried once for all formats: a device that is switched off delays the export by its timeout
            var testEquipment = await IdentifyDevicesAsync();

            if (pdfPath != null)
                await _pdfExportService.ExportToPathAsync(stepList, testInfo, testEquipment, pdfPath);

            if (jsonPath == null && !_settings.IsExportDatabase)
                return;

            var result = await _testResultBuilder.BuildAsync(stepList, testInfo, testEquipment);

            if (jsonPath != null)
                await _jsonExportService.ExportToPathAsync(result, jsonPath);

            // One database for all runs, so there are no Pass/Fail subfolders
            if (_settings.IsExportDatabase)
            {
                if (TryGetAbsolutePath(_settings.DatabasePath, "database", out var databasePath))
                    await _databaseExportService.ExportAsync(result, databasePath);
            }
        }
        catch (Exception ex)
        {
            _loggingService.Error(ex.Message);
        }
    }

    private async Task<IReadOnlyList<DeviceIdentification>> IdentifyDevicesAsync()
    {
        try
        {
            return await _deviceIdentificationService.IdentifyReportDevicesAsync(_projectModel.Devices, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _loggingService.Error($"Could not identify the test equipment. {ex.Message}");
            return _projectModel.Devices
                .Where(d => d.IsIncludeInReport)
                .Select(d => new DeviceIdentification(d.Name, null))
                .ToList();
        }
    }

    // The characters Windows does not allow, on every system: the files may end up on a network share
    private static string ToFileName(string? serialNumber) =>
        string.Concat((serialNumber ?? string.Empty).Select(c => char.IsControl(c) || "\\/:*?\"<>|".Contains(c) ? '_' : c));

    /// <summary>Adds a number to the file names if one of the files exists, so no result is overwritten.</summary>
    private static (string? Csv, string? Pdf, string? Json) GetUnusedPaths(string? csv, string? pdf, string? json)
    {
        var suffix = string.Empty;
        for (var number = 2; Exists(csv, ".csv") || Exists(pdf, ".pdf") || Exists(json, ".json"); number++)
            suffix = $" ({number})";

        return (Add(csv), Add(pdf), Add(json));

        bool Exists(string? path, string extension) => path != null && Path.Exists(path + suffix + extension);
        string? Add(string? path) => path == null ? null : path + suffix;
    }

    /// <summary>A relative path starts at the folder of the project file. False (and an error) without a project file.</summary>
    private bool TryGetAbsolutePath(string path, string format, out string absolutePath)
    {
        absolutePath = path;
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path))
            return true;

        if (string.IsNullOrWhiteSpace(_projectModel.FilePath))
        {
            _loggingService.Error($"The path '{path}' for the {format} export is relative to the project file. Save the project first.");
            return false;
        }

        absolutePath = new PathService(_projectModel.FilePath).ToAbsolute(path);
        return true;
    }

    /// <summary>
    /// Path without extension for one export format: its folder plus the Pass/Fail subfolder. Null (and an error
    /// in the log) if the format has no folder or the folder is not accessible.
    /// </summary>
    private string? GetFilePath(string directory, string format, string filename, TestInfo testInfo)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            _loggingService.Error($"No output path for the {format} export provided.");
            return null;
        }

        if (!TryGetAbsolutePath(directory, format, out directory))
            return null;

        // Folder names are fixed (not localized) so scripts and tools can rely on them
        if (_settings.IsSortResultsByVerdict)
            directory = Path.Combine(directory, testInfo.FailedSteps > 0 ? "Fail" : "Pass");

        try
        {
            Directory.CreateDirectory(directory);
        }
        catch (Exception ex)
        {
            // E.g. a network share that is offline: the other formats must still be written
            _loggingService.Error($"Cannot access the output path for the {format} export. {ex.Message}");
            return null;
        }

        return Path.Combine(directory, filename);
    }
}