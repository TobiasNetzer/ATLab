using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ATLab.Pcb.Files;

namespace ATLab.FixtureDesigner.Fixture;

/// <summary>Types of the user in a JSON file. Without a file, or with an unreadable one, there are the example types.</summary>
public sealed class TypeLibrary<T>(string filePath, Func<T, string> idOf, Func<T, T> copy, Func<List<T>> examples)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonSerializerOptions ReadOptions = new(JsonOptions) { RespectNullableAnnotations = true };

    /// <summary>A file next to ATLab's settings.</summary>
    public static string PathOf(string fileName) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ATLab", fileName);

    /// <summary>The saved library, also if the user emptied it, or the examples if none is saved yet.</summary>
    public List<T> Load()
    {
        try
        {
            return Read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // The file stays as it is until the user changes the library
            return examples();
        }
    }

    /// <summary>Adds or replaces a type (same ID).</summary>
    public void Store(T type) => Change(library =>
    {
        library.RemoveAll(t => idOf(t) == idOf(type));
        library.Add(copy(type));
    });

    /// <summary>Deletes a type. Fixtures keep their copies.</summary>
    public void Remove(string id) => Change(library => library.RemoveAll(t => idOf(t) == id));

    private List<T> Read()
    {
        if (!File.Exists(filePath))
            return examples();

        var types = JsonSerializer.Deserialize<List<T>>(File.ReadAllText(filePath), ReadOptions);
        return types is not null && types.All(t => t is not null) ? types : throw new JsonException();
    }

    /// <summary>A damaged file is kept as a copy; one that cannot be read right now is not replaced.</summary>
    private void Change(Action<List<T>> change)
    {
        List<T> library;
        try
        {
            library = Read();
        }
        catch (JsonException)
        {
            File.Copy(filePath, Path.ChangeExtension(filePath, ".damaged.json"), overwrite: true);
            library = examples();
        }

        change(library);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        AtomicFile.WriteAllText(filePath, JsonSerializer.Serialize(library, JsonOptions));
    }
}
