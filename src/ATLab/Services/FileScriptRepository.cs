using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Stores each script as <id>.json in the script folder of the project, or in the default folder. The file name is
/// the id, so a copied file is a script of its own.
/// </summary>
public sealed class FileScriptRepository : IScriptRepository
{
    public event EventHandler<string?>? RepositoryFolderChanged;

    private readonly IFileDialogService _fileDialogService;
    private readonly ILoggingService _loggingService;

    private string? _explicitFolder;
    private string? _folder;

    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly Dictionary<string, CustomScript> _cache = new();

    public FileScriptRepository(
        IFileDialogService fileDialogService,
        ILoggingService loggingService)
    {
        _fileDialogService = fileDialogService;
        _loggingService = loggingService;
    }

    public void SetRepositoryFolder(string? folderPath)
    {
        _explicitFolder = folderPath;
        _folder = null;

        lock (_cache)
        {
            _cache.Clear();
        }

        RepositoryFolderChanged?.Invoke(this, folderPath);
    }

    private async Task<string> GetFolderAsync()
    {
        await _semaphore.WaitAsync();

        try
        {
            if (!string.IsNullOrEmpty(_folder) && Directory.Exists(_folder))
            {
                return _folder;
            }

            var folderPath = _explicitFolder;

            if (!string.IsNullOrWhiteSpace(folderPath) &&
                !Directory.Exists(folderPath))
            {
                try
                {
                    Directory.CreateDirectory(folderPath);

                    _loggingService.Info(
                        $"Created script folder '{folderPath}'.");
                }
                catch (Exception ex)
                {
                    _loggingService.Error(
                        $"Failed to create script folder '{folderPath}'. {ex.Message}");

                    folderPath = string.Empty;
                }
            }

            if (string.IsNullOrWhiteSpace(folderPath) ||
                !Directory.Exists(folderPath))
            {
                folderPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ATLab",
                    "Scripts");

                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);

                    _loggingService.Info(
                        $"Created default script folder '{folderPath}'.");
                }
            }

            _folder = folderPath;

            return _folder;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private static JsonSerializerOptions CreateJsonOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private string GetPath(string folder, string id)
        => Path.Combine(folder, $"{id}.json");

    public async Task<IReadOnlyList<CustomScript>> LoadAllAsync(
        CancellationToken ct = default)
    {
        var result = new List<CustomScript>();
        string[] files;

        try
        {
            files = Directory.GetFiles(await GetFolderAsync(), "*.json");
        }
        catch (Exception ex)
        {
            _loggingService.Error($"Failed to read the script folder. {ex.Message}");
            files = [];
        }

        foreach (var file in files)
        {
            try
            {
                if (await ReadAsync(file, ct) is { } script)
                    result.Add(script);
                else
                    _loggingService.Info($"Skipped '{Path.GetFileName(file)}' in the script folder, it is not a script.");
            }
            catch (Exception ex)
            {
                _loggingService.Error(
                    $"Failed to load script '{Path.GetFileName(file)}'. {ex.Message}");
            }
        }

        var ordered = result
            .OrderBy(s => s.Name)
            .ToList();

        lock (_cache)
        {
            _cache.Clear();

            foreach (var script in ordered)
            {
                _cache[script.Id] = script;
            }
        }

        return ordered;
    }

    /// <summary>Reads a script file; null if the file is something else, e.g. an instrument profile.</summary>
    private static async Task<CustomScript?> ReadAsync(string path, CancellationToken ct)
    {
        var options = CreateJsonOptions();
        await using var stream = File.OpenRead(path);
        using var document = await JsonDocument.ParseAsync(stream, new JsonDocumentOptions
        {
            AllowTrailingCommas = options.AllowTrailingCommas,
            CommentHandling = options.ReadCommentHandling
        }, ct);

        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("commands", out var commands)
            || commands.ValueKind != JsonValueKind.Array)
            return null;

        var script = document.Deserialize<CustomScript>(options)!;
        script.Id = Path.GetFileNameWithoutExtension(path);

        // Only a response can be evaluated, a file edited by hand may say otherwise
        foreach (var command in script.Commands.Where(c => c.IsEvaluate))
            command.IsExpectResponse = true;

        return script;
    }

    public async Task<CustomScript?> LoadAsync(
        string id,
        CancellationToken ct = default)
    {
        lock (_cache)
        {
            if (_cache.TryGetValue(id, out var cached))
            {
                return cached;
            }
        }

        var folder = await GetFolderAsync();
        var path = GetPath(folder, id);

        if (!File.Exists(path))
        {
            _loggingService.Warning(
                $"Script '{id}' does not exist.");

            return null;
        }

        try
        {
            var script = await ReadAsync(path, ct);

            if (script != null)
            {
                lock (_cache)
                {
                    _cache[id] = script;
                }

                _loggingService.Info(
                    $"Loaded script '{script.Name}' ({script.Id}).");
            }

            return script;
        }
        catch (Exception ex)
        {
            _loggingService.Error(
                $"Failed to load script '{id}'. {ex.Message}");

            return null;
        }
    }

    public async Task SaveAsync(
        CustomScript script,
        CancellationToken ct = default)
    {
        try
        {
            var folder = await GetFolderAsync();

            if (string.IsNullOrWhiteSpace(script.Id))
            {
                script.Id = Guid.NewGuid().ToString("N");

                _loggingService.Info(
                    $"Generated new ID for script '{script.Name}'.");
            }

            var path = GetPath(folder, script.Id);

            await File.WriteAllBytesAsync(path, JsonSerializer.SerializeToUtf8Bytes(script, CreateJsonOptions()), ct);

            lock (_cache)
            {
                _cache[script.Id] = script;
            }

            _loggingService.Info(
                $"Saved script '{script.Name}'.");
        }
        catch (Exception ex)
        {
            _loggingService.Error(
                $"Failed to save script '{script.Name}'. {ex.Message}");

            throw;
        }
    }

    public async Task DeleteAsync(
        string id,
        string name,
        CancellationToken ct = default)
    {
        var folder = await GetFolderAsync();
        var path = GetPath(folder, id);

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);

                _loggingService.Info(
                    $"Script '{name}' deleted successfully.");
            }
            else
            {
                _loggingService.Warning(
                    $"Attempted to delete missing script '{name}' '{id}'.");
            }

            lock (_cache)
            {
                _cache.Remove(id);
            }
        }
        catch (Exception ex)
        {
            _loggingService.Error(
                $"Failed to delete script '{name}' '{id}'. {ex.Message}");

            throw;
        }
    }

    public async Task<string?> PickFolderAsync()
    {
        var folder = await _fileDialogService.OpenFolderAsync("Select Script Folder");
        return folder?.Path.LocalPath;
    }
}