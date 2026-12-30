using System.Threading.Tasks;
using ATLab.Models;

namespace ATLab.Interfaces;

/// <summary>File dialogs and unsaved-changes handling around opening and saving project files.</summary>
public interface IProjectDocumentService
{
    /// <summary>Asks for a project file; null if the dialog was canceled.</summary>
    Task<string?> PickProjectFileAsync();

    /// <summary>Reads and checks a project file without touching the open project; null if it cannot be opened.</summary>
    Task<AtlabFileDto?> OpenAsync(string path);

    /// <summary>Replaces the open project with the one read from the file.</summary>
    void Apply(AtlabFileDto dto, string path);

    /// <summary>False if the user canceled or the file could not be written; the project keeps its changes then.</summary>
    Task<bool> SaveAsync();
    Task<bool> SaveAsAsync();
    Task<bool> NewProjectAsync();
    Task<bool> CloseProjectAsync();
    Task<bool> ConfirmAndContinueIfDirtyAsync();
}
