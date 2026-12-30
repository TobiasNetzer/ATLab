using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using ATLab.ViewModels;

namespace ATLab.Interfaces;

/// <summary>Keeps the scripts of the script folder in sync with the Scripting tab.</summary>
public interface IScriptService
{
    ObservableCollection<ScriptViewModel> Scripts { get; }
    Task LoadAllAsync();
    event Action<ScriptViewModel>? ScriptSaved;

    /// <summary>
    /// Saves the script; the steps of the open project follow renamed and removed variables. If it fails, a message
    /// says why, the script keeps its changes and the result is false.
    /// </summary>
    Task<bool> SaveAsync(ScriptViewModel script);

    /// <summary>Deletes the script and its file. If it fails, a message says why and the result is false.</summary>
    Task<bool> DeleteAsync(ScriptViewModel script);

    /// <summary>
    /// Asks whether to save unsaved scripts, before they would be lost. False if the user canceled or saving failed.
    /// </summary>
    Task<bool> ConfirmUnsavedAsync();

    ScriptViewModel CreateNew();
}