using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Pcb.Files;

namespace ATLab.Services;

/// <summary>Reads and writes project files as JSON.</summary>
public class ProjectFileService : IProjectFileService
{
    // Selections are stored by name: a number would mean something else as soon as a list changes
    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
    };

    /// <summary>The part of a project file that every version has.</summary>
    private sealed record FileHeader(string? FormatId, int FormatVersion);

    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly ILoggingService _loggingService;

    public ProjectFileService(ILoggingService loggingService)
    {
        _loggingService = loggingService;
    }

    private string Serialize(AtlabFileDto dto)
    {
        return JsonSerializer.Serialize(dto, _options);
    }

    private AtlabFileDto? Deserialize(string json)
    {
        return JsonSerializer.Deserialize<AtlabFileDto>(json, _options);
    }

    /// <summary>A section written as null, e.g. after editing the file by hand, cannot be loaded.</summary>
    private static bool IsComplete(AtlabFileDto project)
    {
        return project is
               {
                   Modules: not null, StimChannelNames: not null, ExtStimChannelNames: not null, MeasChannelNames: not null,
                   RuntimeVariables: not null, Devices: not null, ProjectSettings: not null, ProjectDocumentation: not null,
                   DeviceUnderTestInfo: not null, BoundaryScan: not null
               }
               && project.Modules.All(m => m is { TestSteps: not null } && m.TestSteps.All(s => s is not null))
               && project.StimChannelNames.Concat(project.ExtStimChannelNames).Concat(project.MeasChannelNames).All(c => c is not null)
               && project.RuntimeVariables.All(v => v is not null)
               && project.Devices.All(d => d is not null);
    }

    public async Task SaveAsync(string path, AtlabFileDto dto)
    {
        await _semaphore.WaitAsync();

        try
        {
            var json = Serialize(dto);

            await Task.Run(() => AtomicFile.WriteAllText(path, json));

            _loggingService.Info(
                $"Project '{Path.GetFileName(path)}' saved.");
        }
        catch (Exception ex)
        {
            _loggingService.Error(
                $"Failed to save project '{Path.GetFileName(path)}'. {ex.Message}");

            throw;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<AtlabFileDto?> LoadAsync(string path)
    {
        await _semaphore.WaitAsync();

        try
        {
            var json = await File.ReadAllTextAsync(path);

            // Checked first, the content of another version may not be readable at all
            var header = JsonSerializer.Deserialize<FileHeader>(json);

            if (header == null || header.FormatId != AtlabFileDto.CurrentFormatId)
            {
                throw new NotSupportedException("The file is not an ATLab project file.");
            }

            if (header.FormatVersion != AtlabFileDto.CurrentFormatVersion)
            {
                throw new NotSupportedException(
                    $"Unsupported project file format version {header.FormatVersion} (expected {AtlabFileDto.CurrentFormatVersion}).");
            }

            var project = Deserialize(json);

            if (project == null || !IsComplete(project))
            {
                throw new InvalidDataException("The project file is incomplete.");
            }

            if (!TestHardwareIdFormat.TryParse(project.TargetTestHardwareId, out _))
            {
                throw new NotSupportedException(
                    $"The project file has no valid target test hardware ID ('{project.TargetTestHardwareId}').");
            }

            //_loggingService.Info($"Project '{Path.GetFileName(path)}' loaded.");

            return project;
        }
        catch (Exception ex)
        {
            // Logged here only, callers treat null as "nothing loaded"
            _loggingService.Error(
                $"Failed to load project '{Path.GetFileName(path)}'. {ex.Message}");

            return null;
        }
        finally
        {
            _semaphore.Release();
        }
    }
}