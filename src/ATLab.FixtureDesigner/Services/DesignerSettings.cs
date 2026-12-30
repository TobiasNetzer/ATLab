using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ATLab.Pcb.Files;

namespace ATLab.FixtureDesigner.Services;

/// <summary>
/// Language and theme, saved as fixture-designer-settings.json next to ATLab's settings.json. Without saved settings the
/// Fixture Designer starts in ATLab's language and theme.
/// </summary>
public sealed class DesignerSettings
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ATLab");

    private const string FileName = "fixture-designer-settings.json";
    private const string DamagedFileName = "fixture-designer-settings.damaged.json";

    private string _folder = Folder;

    // The file exists but could not be read: saving would replace it with the defaults
    private bool _isFileUnreadable;

    public string? Language { get; set; }
    public bool IsDarkMode { get; set; } = true;

    /// <summary>The user's default layers of the build sheet drawings, for fixtures without a choice.</summary>
    public ATLab.Pcb.Rendering.ReportLayerSettings? DefaultBuildSheetLayers { get; set; }

    /// <summary>Layers shown in the board view; null for the defaults.</summary>
    public List<string>? VisibleLayers { get; set; }

    /// <summary>Colors ("#RRGGBB") the user chose for KiCad layers in the board view; the others keep their default.</summary>
    public Dictionary<string, string>? LayerColors { get; set; }

    /// <summary>Colors ("#RRGGBB") the user chose for probes, pins, rods and plates, by ColorItem name; the others keep their default.</summary>
    public Dictionary<string, string>? MarkerColors { get; set; }

    /// <summary>Key of the format the manufacturing export writes; null for the first one.</summary>
    public string? ExportFormat { get; set; }

    public static DesignerSettings Load() => Load(Folder);

    public static DesignerSettings Load(string folder)
    {
        var settings = Read(folder);
        settings._folder = folder;
        return settings;
    }

    private static DesignerSettings Read(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<DesignerSettings>(File.ReadAllText(path)) ?? new DesignerSettings();
        }
        catch (JsonException)
        {
            // Start with the defaults; the damaged file is kept as a copy
            return new DesignerSettings { _isFileUnreadable = !KeepDamagedFile(folder) };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new DesignerSettings { _isFileUnreadable = true };
        }

        try
        {
            // First start: take over ATLab's choice
            var atlab = Path.Combine(folder, "settings.json");
            if (File.Exists(atlab))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(atlab));
                var root = doc.RootElement;
                return new DesignerSettings
                {
                    Language = root.TryGetProperty("Language", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null,
                    IsDarkMode = !root.TryGetProperty("IsDarkMode", out var d) || d.ValueKind != JsonValueKind.False
                };
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Unreadable settings of ATLab: start with the defaults
        }

        return new DesignerSettings();
    }

    private static bool KeepDamagedFile(string folder)
    {
        try
        {
            File.Copy(Path.Combine(folder, FileName), Path.Combine(folder, DamagedFileName), overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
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
            Directory.CreateDirectory(_folder);
            AtomicFile.WriteAllText(Path.Combine(_folder, FileName), JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not saving the language is no reason to interrupt the user
        }
    }
}