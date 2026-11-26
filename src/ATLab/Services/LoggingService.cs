using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Records;
using CommunityToolkit.Mvvm.ComponentModel;
using ShadUI;

namespace ATLab.Services;

/// <summary>
/// Event log of the session: keeps all messages, shows toasts and writes the log file, both filtered by the
/// log level of the personal settings.
/// </summary>
public partial class LoggingService : ObservableObject, ILoggingService
{
    private readonly string _logFilePath;
    private readonly object _lock = new();
    private readonly ISettingsService _settingsService;

    public ObservableCollection<LogEntry> Events { get; } = new();

    [ObservableProperty]
    private ToastManager _toastManager;

    public LoggingService(ToastManager toastManager,
        ISettingsService settingsService)
    {
        ToastManager = toastManager;
        _settingsService = settingsService;

        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ATLab");

        Directory.CreateDirectory(dir);

        _logFilePath = Path.Combine(dir, "events.log");
    }

    public void Info(string message)
        => Log(LogLevel.INFO, message);

    public void Success(string message)
        => Log(LogLevel.INFO, message, isSuccess: true);

    public void Warning(string message)
        => Log(LogLevel.WARNING, message);

    public void Error(
        string message,
        [CallerFilePath] string file = "",
        [CallerMemberName] string member = "",
        [CallerLineNumber] int line = 0)
        => Log(LogLevel.ERROR, message, file, member, line);

    private void Log(
        LogLevel level,
        string message,
        string? file = null,
        string? member = null,
        int? line = null,
        bool isSuccess = false)
    {
        var entry = new LogEntry(
            DateTime.Now,
            level,
            message,
            file is not null ? Path.GetFileName(file) : null,
            member,
            line);

        ShowToast(level, message, isSuccess);

        Events.Insert(0, entry);
        
        if (level >= _settingsService.Settings.LogLevel)
            WriteToFile(entry);

        EventAdded?.Invoke(this, EventArgs.Empty);
    }

    private void WriteToFile(LogEntry entry)
    {
        lock (_lock)
        {
            try
            {
                File.AppendAllText(
                    _logFilePath,
                    FormatLogEntry(entry) + Environment.NewLine);
            }
            catch (Exception ex)
            {
                Events.Insert(0,
                    new LogEntry(
                        DateTime.Now,
                        LogLevel.ERROR,
                        $"Could not write to log file: {ex.Message}"));
            }
        }
    }

    private void ShowToast(LogLevel level, string message, bool isSuccess)
    {
        // Success messages are always shown, regardless of the selected log level
        if (!isSuccess && level < _settingsService.Settings.LogLevel)
            return;

        var toast = ToastManager.CreateToast(message)
            .WithContent(
                DateTime.Now.ToString(
                    "dddd, dd MMMM yyyy HH:mm",
                    CultureInfo.CurrentUICulture))
            .OnBottomLeft()
            .WithDelay(5);

        if (isSuccess)
        {
            toast.ShowSuccess();
            return;
        }

        switch (level)
        {
            case LogLevel.WARNING:
                toast.ShowWarning();
                break;

            case LogLevel.ERROR:
                toast.ShowError();
                break;

            default:
                toast.Show();
                break;
        }
    }

    private static string FormatLogEntry(LogEntry entry)
    {
        return entry.DisplayText;
    }

    public event EventHandler? EventAdded;
}