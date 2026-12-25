using System.Threading.Tasks;
using ATLab.Results;

namespace ATLab.Interfaces;

/// <summary>Adds the results of a run to the result database.</summary>
public interface IDatabaseExportService
{
    /// <param name="result">The run to add.</param>
    /// <param name="path">Path of the database file; the file and its folder are created if necessary.</param>
    Task ExportAsync(TestResultFile result, string path);
}
