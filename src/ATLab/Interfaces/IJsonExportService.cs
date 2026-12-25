using System.Threading.Tasks;
using ATLab.Results;

namespace ATLab.Interfaces;

/// <summary>Exports the results of a run together with its metadata as JSON test result file.</summary>
public interface IJsonExportService
{
    /// <param name="result">The run to write.</param>
    /// <param name="path">Path of the file without extension.</param>
    Task ExportToPathAsync(TestResultFile result, string path);
}
