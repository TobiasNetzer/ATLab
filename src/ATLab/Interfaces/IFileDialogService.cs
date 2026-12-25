using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;

namespace ATLab.Interfaces;

/// <summary>Shows the platform file and folder pickers.</summary>
public interface IFileDialogService
{
    Task<IStorageFile?> OpenFileAsync(string title, IEnumerable<string>? extensions = null);

    /// <param name="title">Title of the dialog.</param>
    /// <param name="suggestedName">File name that is filled in.</param>
    /// <param name="defaultExtension">Added if the user enters a name without extension.</param>
    /// <param name="extensions">File types to choose from.</param>
    /// <param name="showOverwritePrompt">False if choosing an existing file does not replace it.</param>
    Task<IStorageFile?> SaveFileAsync(
        string title,
        string suggestedName,
        string defaultExtension,
        IEnumerable<string>? extensions = null,
        bool showOverwritePrompt = true);

    Task<IStorageFolder?> OpenFolderAsync(string title);
}
