using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ATLab.Enums;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>Where a profile of the profile folders comes from.</summary>
public enum InstrumentProfileSource
{
    /// <summary>Shipped with ATLab, in the program folder; replaced by every update.</summary>
    Shipped,

    /// <summary>The user's own, in the user's profile folder; wins over a shipped profile with the same id.</summary>
    User
}

/// <summary>
/// A profile of the profile folders: its id (the file name without .json), the device family it covers, its kind and
/// where it comes from. Name and kind are null if the file cannot be read; <see cref="Error"/> says why.
/// </summary>
public sealed record InstrumentProfileEntry(
    string Id, string? Name, string? Kind, InstrumentProfileSource Source, string Path, string? Error);

/// <summary>
/// Instrument profiles. A device names a profile either by id or by the path of a file anywhere (e.g. a network
/// drive). An id is looked up in the user's profile folder first, then in the profiles shipped next to the exe, so a
/// user can adapt a shipped profile without touching the program folder, and updates still reach every profile the
/// user did not adapt. The profile's kind decides whether the device is an oscilloscope or a multimeter.
/// </summary>
public static class InstrumentProfileService
{
    private const string FolderName = "InstrumentProfiles";
    private const string Extension = ".json";

    /// <summary>The profiles shipped with ATLab; written by the installer, not to be edited.</summary>
    public static string ShippedFolder { get; } = Path.Combine(AppContext.BaseDirectory, FolderName);

    /// <summary>The user's own profiles, next to the settings.</summary>
    public static string UserFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ATLab", FolderName);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    // Files are read again when they change, so an edited profile is used by the next step
    private static readonly Dictionary<string, (DateTime Modified, InstrumentProfile Profile)> FileCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object CacheLock = new();

    public static bool IsScope(Device device) => KindOf(device) == InstrumentProfile.OscilloscopeKind;

    public static bool IsMultimeter(Device device) => KindOf(device) == InstrumentProfile.MultimeterKind;

    /// <summary>
    /// The profiles of both folders, read now so files added or changed while ATLab runs are listed: one entry per
    /// id, the user's profile in place of a shipped one with the same id.
    /// </summary>
    public static IReadOnlyList<InstrumentProfileEntry> Available()
    {
        var entries = new Dictionary<string, InstrumentProfileEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var (folder, source) in new[] { (ShippedFolder, InstrumentProfileSource.Shipped), (UserFolder, InstrumentProfileSource.User) })
        {
            foreach (var path in FilesIn(folder))
            {
                var id = Path.GetFileNameWithoutExtension(path);
                try
                {
                    var profile = LoadFile(path);
                    entries[id] = new InstrumentProfileEntry(id, profile.Name, profile.Kind, source, path, null);
                }
                catch (Exception ex)
                {
                    entries[id] = new InstrumentProfileEntry(id, null, null, source, path, ex.Message);
                }
            }
        }

        return entries.Values
            .OrderBy(e => e.Kind == InstrumentProfile.MultimeterKind ? 0 : e.Kind == InstrumentProfile.OscilloscopeKind ? 1 : 2)
            .ThenBy(e => e.Name ?? e.Id, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>The kind of the device's profile; null without a (valid) profile.</summary>
    public static string? KindOf(Device device)
    {
        if (string.IsNullOrWhiteSpace(device.InstrumentProfilePath) && string.IsNullOrWhiteSpace(device.InstrumentProfile))
            return null;
        var profile = Resolve(device);
        return profile.IsSuccess ? profile.Value!.Kind : null;
    }

    /// <summary>The profile of the device if it has the expected kind, otherwise a failure that says why.</summary>
    public static OperationResult<T> Resolve<T>(Device device) where T : InstrumentProfile
    {
        var profile = Resolve(device);
        if (profile.IsFailure)
            return OperationResult<T>.Failure(profile.ErrorMessage);
        if (profile.Value is T typed)
            return OperationResult<T>.Success(typed);

        var expected = typeof(T) == typeof(ScopeProfile) ? "an oscilloscope" : "a multimeter";
        return OperationResult<T>.Failure(
            $"Device '{device.Name}' is not {expected}: its profile '{profile.Value!.Name}' is for a {profile.Value.Kind}.");
    }

    /// <summary>The profile of the device: its file if one is set, otherwise the profile with its id.</summary>
    public static OperationResult<InstrumentProfile> Resolve(Device device)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(device.InstrumentProfilePath))
                return OperationResult<InstrumentProfile>.Success(LoadFile(device.InstrumentProfilePath));

            if (!string.IsNullOrWhiteSpace(device.InstrumentProfile))
            {
                var path = PathOf(device.InstrumentProfile);
                return path != null
                    ? OperationResult<InstrumentProfile>.Success(LoadFile(path))
                    : OperationResult<InstrumentProfile>.Failure(
                        $"Instrument profile '{device.InstrumentProfile}' is not known. Profiles are looked up in '{UserFolder}' and '{ShippedFolder}'.");
            }

            return OperationResult<InstrumentProfile>.Failure($"Device '{device.Name}' has no instrument profile.");
        }
        catch (Exception ex)
        {
            return OperationResult<InstrumentProfile>.Failure(ex.Message);
        }
    }

    /// <summary>A key that changes when the device gets another profile or its file is edited, added or removed.</summary>
    public static string IdentityOf(Device device)
    {
        var path = !string.IsNullOrWhiteSpace(device.InstrumentProfilePath)
            ? device.InstrumentProfilePath
            : PathOf(device.InstrumentProfile);
        if (path == null)
            return $"id:{device.InstrumentProfile}";

        var modified = File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0;
        return $"file:{path}:{modified}";
    }

    /// <summary>
    /// The file of the profile with this id: the user's if there is one, otherwise the shipped one; null if neither
    /// exists.
    /// </summary>
    public static string? PathOf(string id)
    {
        if (!IsValidId(id))
            return null;

        foreach (var folder in new[] { UserFolder, ShippedFolder })
        {
            var path = Path.Combine(folder, id + Extension);
            if (File.Exists(path))
                return path;
        }

        return null;
    }

    /// <summary>
    /// Copies a shipped profile into the user's profile folder, where it can be adapted and then replaces the shipped
    /// one for every device with this id. An existing user profile is kept. Returns the user's file.
    /// </summary>
    public static string CopyToUserFolder(string id)
    {
        if (!IsValidId(id))
            throw new ArgumentException($"'{id}' is not a valid profile id.", nameof(id));

        var target = Path.Combine(UserFolder, id + Extension);
        if (File.Exists(target))
            return target;

        var source = Path.Combine(ShippedFolder, id + Extension);
        if (!File.Exists(source))
            throw new FileNotFoundException($"Instrument profile '{id}' is not shipped with ATLab.");

        Directory.CreateDirectory(UserFolder);
        File.Copy(source, target);
        return target;
    }

    // An id comes from a project file, so it must not reach outside the profile folders
    private static bool IsValidId(string id) =>
        !string.IsNullOrWhiteSpace(id)
        && id.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && id.IndexOfAny(['/', '\\']) < 0
        && id != "." && id != "..";

    private static IEnumerable<string> FilesIn(string folder)
    {
        try
        {
            return Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*" + Extension)
                : [];
        }
        catch (Exception)
        {
            // an unreadable folder lists no profiles; a device using one of them reports it when its step runs
            return [];
        }
    }

    private static InstrumentProfile LoadFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Instrument profile '{path}' not found.");

        var modified = File.GetLastWriteTimeUtc(path);
        lock (CacheLock)
        {
            if (FileCache.TryGetValue(path, out var cached) && cached.Modified == modified)
                return cached.Profile;
        }

        var profile = Parse(File.ReadAllText(path), Path.GetFileName(path));
        lock (CacheLock)
            FileCache[path] = (modified, profile);
        return profile;
    }

    public static InstrumentProfile Parse(string json, string source)
    {
        InstrumentProfile? profile;
        try
        {
            string kind;
            using (var document = JsonDocument.Parse(json, new JsonDocumentOptions
                   {
                       CommentHandling = JsonCommentHandling.Skip,
                       AllowTrailingCommas = true
                   }))
            {
                kind = document.RootElement.EnumerateObject()
                    .FirstOrDefault(p => string.Equals(p.Name, "kind", StringComparison.OrdinalIgnoreCase))
                    .Value is { ValueKind: JsonValueKind.String } value
                    ? value.GetString()!.Trim().ToLowerInvariant()
                    : string.Empty;
            }

            profile = kind switch
            {
                InstrumentProfile.OscilloscopeKind => JsonSerializer.Deserialize<ScopeProfile>(json, Options),
                InstrumentProfile.MultimeterKind => JsonSerializer.Deserialize<MultimeterProfile>(json, Options),
                _ => throw new InvalidDataException(
                    $"Instrument profile '{source}' needs \"kind\": \"oscilloscope\" or \"multimeter\".")
            };
            if (profile != null)
                profile.Kind = kind;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Instrument profile '{source}' is not valid JSON: {ex.Message}");
        }

        switch (profile)
        {
            case null:
                throw new InvalidDataException($"Instrument profile '{source}' is empty.");
            case ScopeProfile scope:
                Validate(scope, source);
                break;
            case MultimeterProfile multimeter:
                Validate(multimeter, source);
                break;
        }

        return profile;
    }

    private static void Validate(ScopeProfile profile, string source)
    {
        if (string.IsNullOrWhiteSpace(profile.Fetch.Data))
            throw new InvalidDataException($"Oscilloscope profile '{source}' has no data query (fetch.data).");
        if (profile.Arm.Count == 0)
            throw new InvalidDataException($"Oscilloscope profile '{source}' has no arm commands.");
        if (profile.Complete.Mask == 0 && string.IsNullOrEmpty(profile.Complete.Text))
            throw new InvalidDataException($"Oscilloscope profile '{source}' has neither complete.mask nor complete.text.");
    }

    private static void Validate(MultimeterProfile profile, string source)
    {
        if (profile.Functions.Count == 0)
            throw new InvalidDataException($"Multimeter profile '{source}' has no functions.");

        foreach (var (name, function) in profile.Functions)
        {
            if (!Enum.TryParse<MultimeterFunction>(name, true, out _))
                throw new InvalidDataException(
                    $"Multimeter profile '{source}': unknown function '{name}'. Known: {string.Join(", ", Enum.GetNames<MultimeterFunction>())}.");
            if (function.Configure.Count == 0)
                throw new InvalidDataException($"Multimeter profile '{source}': function '{name}' has no configure commands.");
            if (function.Ranges.Count > 0 && function.Range.Count == 0)
                throw new InvalidDataException($"Multimeter profile '{source}': function '{name}' has ranges but no range command.");

            foreach (var (id, option) in function.Options)
            {
                if (option.Values.Count == 0)
                    throw new InvalidDataException($"Multimeter profile '{source}': option '{id}' of '{name}' has no values.");
                // An option without commands of its own is used as placeholder in the function's commands
                var placeholder = "{" + id;
                if (option.Commands.Count == 0 && !function.Configure.Concat(function.Range).Concat(function.AutoRange)
                        .Any(c => c.Contains(placeholder, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException(
                        $"Multimeter profile '{source}': option '{id}' of '{name}' has no commands and is used in none.");
            }
        }
    }
}
