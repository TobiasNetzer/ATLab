using System.Threading.Tasks;

namespace ATLab.Interfaces;

/// <summary>High-level project commands of the toolbar: new, open, save and save as.</summary>
public interface IProjectController
{
    Task<bool> NewProjectAsync();
    Task<bool> CloseProjectAsync();
    Task SaveFileAsync();
    Task SaveFileAsAsync();

    /// <summary>True if the project was replaced; the open project stays if the user canceled or the file cannot be opened.</summary>
    Task<bool> LoadFileWithDialogAsync();
    Task<bool> LoadFileAsync(string path);
}