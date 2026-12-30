using System;
using ATLab.Models;

namespace ATLab.Interfaces;

/// <summary>
/// Personal settings of the user (window, theme, language, last project), stored outside the project.
/// </summary>
public interface ISettingsService
{
    AppSettings Settings { get; }

    /// <summary>Why settings.json could not be used at start; null if it could. The defaults apply then.</summary>
    string? LoadProblem { get; }

    /// <summary>Raised with a message for the log when settings.json could not be written.</summary>
    event Action<string>? SaveFailed;

    void Save();
}
