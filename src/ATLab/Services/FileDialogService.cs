using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using ATLab.Interfaces;

namespace ATLab.Services;

/// <summary>File and folder pickers of the main window's storage provider.</summary>
public class FileDialogService : IFileDialogService
{
    private IStorageProvider? GetStorageProvider()
    {
        var desktop = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        return desktop?.MainWindow?.StorageProvider;
    }

    public async Task<IStorageFile?> OpenFileAsync(string title, IEnumerable<string>? extensions = null)
    {
        var storageProvider = GetStorageProvider();
        if (storageProvider == null) return null;

        var options = new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        };
        
        if (extensions != null)
        {
            var enumerable = extensions.ToList();
            var filters = new List<FilePickerFileType>
            {
                new FilePickerFileType("All Files")
                {
                    Patterns = enumerable.Select(e => $"*.{e}").ToList() 
                }
            };
            
            foreach (var ext in enumerable)
            {
                filters.Add(new FilePickerFileType($"{ext.ToUpper()} Files (*.{ext})")
                {
                    Patterns = new[] { $"*.{ext}" }
                });
            }
            options.FileTypeFilter = filters;
        }

        var results = await storageProvider.OpenFilePickerAsync(options);
        return results.Count > 0 ? results[0] : null;
    }

    public async Task<IStorageFile?> SaveFileAsync(
        string title,
        string suggestedName,
        string defaultExtension,
        IEnumerable<string>? extensions = null,
        bool showOverwritePrompt = true)
    {
        var storageProvider = GetStorageProvider();
        if (storageProvider == null) return null;

        var options = new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = defaultExtension,
            ShowOverwritePrompt = showOverwritePrompt
        };

        if (extensions != null)
        {
            options.FileTypeChoices = new List<FilePickerFileType>
            {
                new FilePickerFileType(title) { Patterns = extensions.Select(e => $"*.{e}").ToList() }
            };
        }

        return await storageProvider.SaveFilePickerAsync(options);
    }

    public async Task<IStorageFolder?> OpenFolderAsync(string title)
    {
        var storageProvider = GetStorageProvider();
        if (storageProvider == null) return null;

        var options = new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        };

        var results = await storageProvider.OpenFolderPickerAsync(options);
        return results.Count > 0 ? results[0] : null;
    }
}
