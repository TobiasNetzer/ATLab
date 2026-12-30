using System;
using System.Threading.Tasks;
using ATLab.Enums;

namespace ATLab.Interfaces;

/// <summary>Shows modal dialogs: confirmations, operator questions with optional image and input prompts.</summary>
public interface IMessageBoxService
{
    bool IsDialogOpen { get; }
    Task<bool> ShowConfirmationDestructiveAsync(string title, string message);
    Task<bool> ShowConfirmationImageAsync(string title, string message, string imagePath, DialogFunction dialogFunction = DialogFunction.CONFIRMATION);
    Task<bool> ShowResultConfirmationImageAsync(string title, string message, string imagePath, string? resultText, bool isPassed = false, DialogFunction dialogFunction = DialogFunction.CONFIRMATION);
    /// <param name="validate">Returns why an entry is not accepted, or null. The dialog stays open until it is.</param>
    Task<string?> ShowInputImageAsync(string title, string message, string imagePath, Func<string, string?>? validate = null);
    Task<string?> ShowPasswordInputAsync(string title, string message);
    Task ShowMessageAsync(string title, string message);
    Task<SaveChangesChoice> ShowSaveChangesAsync(string title, string message);
}