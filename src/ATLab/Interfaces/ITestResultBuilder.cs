using System.Collections.Generic;
using System.Threading.Tasks;
using ATLab.Models;
using ATLab.Records;
using ATLab.Results;
using ATLab.ViewModels;

namespace ATLab.Interfaces;

/// <summary>Collects the results of a run with its metadata for the JSON file and the result database.</summary>
public interface ITestResultBuilder
{
    Task<TestResultFile> BuildAsync(
        IEnumerable<TestStepViewModel> steps,
        TestInfo testInfo,
        IReadOnlyList<DeviceIdentification> testEquipment);
}
