using System;
using System.IO;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Results;

namespace ATLab.Services;

/// <summary>Writes the JSON test result file.</summary>
public class JsonExportService : IJsonExportService
{
    private readonly ILoggingService _loggingService;

    public JsonExportService(ILoggingService loggingService)
    {
        _loggingService = loggingService;
    }

    public async Task ExportToPathAsync(TestResultFile result, string path)
    {
        var outputPath = $"{path}.json";

        try
        {
            await using var stream = File.Open(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await TestResultJson.WriteAsync(stream, result);

            _loggingService.Info($"JSON exported to '{outputPath}'.");
        }
        catch (Exception ex)
        {
            _loggingService.Error($"Failed to export JSON to '{outputPath}'. {ex.Message}");
        }
    }
}
