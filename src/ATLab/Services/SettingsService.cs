using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Pcb.Files;

namespace ATLab.Services;

/// <summary>Loads and saves settings.json in the user's application data folder.</summary>
public class SettingsService : ISettingsService
{
    private const string DamagedFileName = "settings.damaged.json";

    private readonly string _filePath;

    // The file exists but could not be read: saving would replace it with the defaults
    private bool _isFileUnreadable;
    private bool _isSaveFailureReported;

    public AppSettings Settings { get; private set; }

    public string? LoadProblem { get; private set; }

    public event Action<string>? SaveFailed;

    public SettingsService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ATLab",
        "settings.json"))
    {
    }

    public SettingsService(string filePath)
    {
        _filePath = filePath;
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        Settings = Load();
    }

    private AppSettings Load()
    {
        if (!File.Exists(_filePath))
            return new AppSettings();

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_filePath)) ?? new AppSettings();
            if (!IsKnownLanguage(settings.Language))
                settings.Language = new AppSettings().Language;
            return settings;
        }
        catch (JsonException ex)
        {
            LoadProblem = $"The personal settings are damaged, the defaults are used. {KeepDamagedFile()} {ex.Message}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _isFileUnreadable = true;
            LoadProblem = $"The personal settings could not be read, the defaults are used and changes are not saved. {ex.Message}";
        }

        return new AppSettings();
    }

    private string KeepDamagedFile()
    {
        try
        {
            File.Copy(_filePath, Path.Combine(Path.GetDirectoryName(_filePath)!, DamagedFileName), overwrite: true);
            return $"The damaged file is kept as '{DamagedFileName}'.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "The damaged file could not be copied.";
        }
    }

    private static bool IsKnownLanguage(string? language)
    {
        try
        {
            return !string.IsNullOrWhiteSpace(language) && CultureInfo.GetCultureInfo(language) is not null;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    public void Save()
    {
        if (_isFileUnreadable)
            return;

        try
        {
            AtomicFile.WriteAllText(_filePath,
                JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true }));
            _isSaveFailureReported = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Saved often, e.g. while the board view is adjusted: one message is enough
            if (_isSaveFailureReported)
                return;

            _isSaveFailureReported = true;
            SaveFailed?.Invoke($"The personal settings could not be saved. {ex.Message}");
        }
    }
}
