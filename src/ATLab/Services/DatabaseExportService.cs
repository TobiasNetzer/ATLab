using System;
using System.IO;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Results;
using ATLab.Results.Database;

namespace ATLab.Services;

/// <summary>Adds every run to the SQLite result database of the project.</summary>
public class DatabaseExportService : IDatabaseExportService
{
    private readonly ILoggingService _loggingService;

    public DatabaseExportService(ILoggingService loggingService)
    {
        _loggingService = loggingService;
    }

    public async Task ExportAsync(TestResultFile result, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            _loggingService.Error("No file for the result database provided.");
            return;
        }

        if (Directory.Exists(path) || Path.EndsInDirectorySeparator(path))
        {
            _loggingService.Error($"The path of the result database '{path}' is a folder, not a file.");
            return;
        }

        // The Analyzer finds databases in a folder by their extension
        if (!Path.HasExtension(path))
            path += ".db";

        try
        {
            // SQLite has no asynchronous access and waits while another program has the database locked
            await Task.Run(() =>
            {
                if (Path.GetDirectoryName(path) is { Length: > 0 } directory)
                    Directory.CreateDirectory(directory);

                new ResultDatabase(path).AddRun(result);
            });

            _loggingService.Info($"Results added to database '{path}'.");
        }
        catch (Exception ex)
        {
            _loggingService.Error($"Failed to add results to database '{path}'. {ex.Message}");
        }
    }
}
