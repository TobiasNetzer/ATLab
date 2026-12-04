using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using ATLab.Enums;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>A profile that ships with ATLab: its id (the resource name), the device family it covers and its kind.</summary>
public sealed record BuiltInInstrumentProfile(string Id, string Name, string Kind);

/// <summary>
/// Instrument profiles: the built-in ones (JSON resources in Assets/InstrumentProfiles) and JSON files of the user.
/// A device of the Device Manager names either a built-in profile or a file; the profile's kind decides whether
/// the device is an oscilloscope or a multimeter.
/// </summary>
public static class InstrumentProfileService
{
    private const string ResourcePrefix = "ATLab.InstrumentProfiles.";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly Lazy<IReadOnlyList<BuiltInInstrumentProfile>> BuiltInList = new(LoadBuiltInList);

    // Files are read again when they change, so an edited profile is used by the next step
    private static readonly Dictionary<string, (DateTime Modified, InstrumentProfile Profile)> FileCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, InstrumentProfile> BuiltInCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object CacheLock = new();

    public static IReadOnlyList<BuiltInInstrumentProfile> BuiltIn => BuiltInList.Value;

    public static bool IsScope(Device device) => KindOf(device) == InstrumentProfile.OscilloscopeKind;

    public static bool IsMultimeter(Device device) => KindOf(device) == InstrumentProfile.MultimeterKind;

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

    /// <summary>The profile of the device: its file if one is set, otherwise the built-in profile.</summary>
    public static OperationResult<InstrumentProfile> Resolve(Device device)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(device.InstrumentProfilePath))
                return OperationResult<InstrumentProfile>.Success(LoadFile(device.InstrumentProfilePath));

            if (!string.IsNullOrWhiteSpace(device.InstrumentProfile))
            {
                var builtIn = LoadBuiltIn(device.InstrumentProfile);
                return builtIn != null
                    ? OperationResult<InstrumentProfile>.Success(builtIn)
                    : OperationResult<InstrumentProfile>.Failure($"Instrument profile '{device.InstrumentProfile}' is not known.");
            }

            return OperationResult<InstrumentProfile>.Failure($"Device '{device.Name}' has no instrument profile.");
        }
        catch (Exception ex)
        {
            return OperationResult<InstrumentProfile>.Failure(ex.Message);
        }
    }

    /// <summary>A key that changes when the device gets another profile or its file is edited.</summary>
    public static string IdentityOf(Device device)
    {
        if (!string.IsNullOrWhiteSpace(device.InstrumentProfilePath))
        {
            var modified = File.Exists(device.InstrumentProfilePath)
                ? File.GetLastWriteTimeUtc(device.InstrumentProfilePath).Ticks
                : 0;
            return $"file:{device.InstrumentProfilePath}:{modified}";
        }

        return $"builtin:{device.InstrumentProfile}";
    }

    /// <summary>The JSON text of a built-in profile, e.g. to save it as a file the user can change.</summary>
    public static string? ReadBuiltInJson(string id)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{ResourcePrefix}{id}.json");
        if (stream == null)
            return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static InstrumentProfile? LoadBuiltIn(string id)
    {
        lock (CacheLock)
        {
            if (BuiltInCache.TryGetValue(id, out var cached))
                return cached;
        }

        var json = ReadBuiltInJson(id);
        if (json == null)
            return null;
        var profile = Parse(json, id);
        lock (CacheLock)
            BuiltInCache[id] = profile;
        return profile;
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

    private static IReadOnlyList<BuiltInInstrumentProfile> LoadBuiltInList()
    {
        var list = new List<BuiltInInstrumentProfile>();
        foreach (var resource in Assembly.GetExecutingAssembly().GetManifestResourceNames()
                     .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)))
        {
            var id = resource[ResourcePrefix.Length..^".json".Length];
            try
            {
                var profile = LoadBuiltIn(id)!;
                list.Add(new BuiltInInstrumentProfile(id, profile.Name, profile.Kind));
            }
            catch
            {
                // a broken built-in profile is a build error; it is left out rather than taking the list down
            }
        }

        return list
            .OrderBy(p => p.Kind == InstrumentProfile.MultimeterKind ? 0 : 1)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
