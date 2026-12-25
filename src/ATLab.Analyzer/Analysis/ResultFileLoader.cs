using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Analyzer.Localization;
using ATLab.Results;
using ATLab.Results.Database;

namespace ATLab.Analyzer.Analysis;

public sealed record LoadError(string FilePath, string Message);

/// <summary>A file that was read: a JSON file with one run or a database with any number of runs.</summary>
public sealed record LoadedFile(string FilePath, IReadOnlyList<LoadedRun> Runs);

public sealed record LoadResult(IReadOnlyList<LoadedFile> Files, IReadOnlyList<LoadError> Errors);

/// <summary>Reads JSON test result files and result databases, expanding folders to all such files below them.</summary>
public static class ResultFileLoader
{
    private static readonly string[] FolderPatterns = ["*.json", "*.db"];

    public static async Task<LoadResult> LoadAsync(IEnumerable<string> paths, CancellationToken cancellationToken = default)
    {
        var files = ExpandPaths(paths, out var errors);

        var loaded = new ConcurrentBag<LoadedFile>();
        var readErrors = new ConcurrentBag<LoadError>(errors);

        await Parallel.ForEachAsync(
            files,
            new ParallelOptions { CancellationToken = cancellationToken, MaxDegreeOfParallelism = Environment.ProcessorCount },
            async (file, ct) =>
            {
                try
                {
                    loaded.Add(new LoadedFile(file, await ReadAsync(file, ct)));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                                               or JsonException or NotSupportedException or DbException)
                {
                    readErrors.Add(new LoadError(file, ex.Message));
                }
            });

        return new LoadResult(
            loaded.OrderBy(f => f.FilePath, StringComparer.OrdinalIgnoreCase).ToList(),
            readErrors.OrderBy(e => e.FilePath, StringComparer.OrdinalIgnoreCase).ToList());
    }

    private static async Task<IReadOnlyList<LoadedRun>> ReadAsync(string file, CancellationToken cancellationToken)
    {
        if (Path.GetExtension(file).Equals(".db", StringComparison.OrdinalIgnoreCase) || ResultDatabase.IsDatabaseFile(file))
            return new ResultDatabase(file).ReadRuns(cancellationToken).Select(r => new LoadedRun(file, r)).ToList();

        await using var stream = File.OpenRead(file);
        return [new LoadedRun(file, await TestResultJson.ReadAsync(stream, cancellationToken))];
    }

    private static List<string> ExpandPaths(IEnumerable<string> paths, out List<LoadError> errors)
    {
        errors = [];
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                try
                {
                    foreach (var pattern in FolderPatterns)
                        foreach (var file in Directory.EnumerateFiles(path, pattern, SearchOption.AllDirectories))
                            files.Add(Path.GetFullPath(file));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    errors.Add(new LoadError(path, ex.Message));
                }
            }
            else if (File.Exists(path))
            {
                files.Add(Path.GetFullPath(path));
            }
            else
            {
                errors.Add(new LoadError(path, Localizer.Get("Error_NotFound")));
            }
        }

        return files.ToList();
    }
}