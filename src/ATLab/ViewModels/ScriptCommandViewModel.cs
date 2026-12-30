using System;
using System.Globalization;
using ATLab.Helpers;
using ATLab.Models;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.ViewModels;

/// <summary>One command of a script, with the settings of its response check.</summary>
public partial class ScriptCommandViewModel : ViewModelBase
{
    private readonly ScriptCommand _model;
    private readonly ScriptViewModel _parent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandToolTip))]
    private string _command;
    
    public string? CommandToolTip => string.IsNullOrEmpty(Command) ? null : Command;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheckResponse), nameof(IsResponseChecked))]
    private bool _isExpectResponse;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheckResponse), nameof(IsResponseChecked))]
    private bool _isEvaluate;

    [ObservableProperty]
    private string _delayMs;

    [ObservableProperty]
    private string _timeoutMs;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsResponseChecked))]
    private bool _isCheckResponse;

    [ObservableProperty]
    private string _checkMask;

    [ObservableProperty]
    private string _checkSkip;

    [ObservableProperty]
    private string _checkLength;

    [ObservableProperty]
    private string _checkLowerLimit;

    [ObservableProperty]
    private string _checkUpperLimit;

    // The evaluated response is processed by the step, only the other responses can be checked in the script
    public bool CanCheckResponse => IsExpectResponse && !IsEvaluate;

    public bool IsResponseChecked => CanCheckResponse && IsCheckResponse;

    public ScriptCommandViewModel(ScriptCommand model, ScriptViewModel parent)
    {
        _model = model;
        _parent = parent;

        Command = model.Command;
        IsExpectResponse = model.IsExpectResponse;
        IsEvaluate = model.IsEvaluate;
        DelayMs = model.DelayMs.ToString();
        TimeoutMs = model.TimeoutMs.ToString();
        IsCheckResponse = model.IsCheckResponse;
        CheckMask = model.CheckMask ?? string.Empty;
        CheckSkip = model.CheckSkip.ToString();
        CheckLength = model.CheckLength.ToString();
        CheckLowerLimit = FormatLimit(model.CheckLowerLimit);
        CheckUpperLimit = FormatLimit(model.CheckUpperLimit);
    }

    partial void OnCommandChanged(string value) => _model.Command = value;
    // Only a command with a response can be evaluated
    partial void OnIsExpectResponseChanged(bool value)
    {
        _model.IsExpectResponse = value;

        if (!value)
            IsEvaluate = false;
    }

    partial void OnIsEvaluateChanged(bool value)
    {
        _model.IsEvaluate = value;

        if (!value)
            return;

        IsExpectResponse = true;
        _parent.ClearEvaluateExcept(this);
    }

    partial void OnDelayMsChanged(string value)
    {
        if (TryParseCount(value, out var result))
            _model.DelayMs = result;
        ShowStored(() => DelayMs = _model.DelayMs.ToString());
    }

    partial void OnTimeoutMsChanged(string value)
    {
        if (TryParseCount(value, out var result))
            _model.TimeoutMs = result;
        ShowStored(() => TimeoutMs = _model.TimeoutMs.ToString());
    }

    private static bool TryParseCount(string value, out int result) => int.TryParse(value, out result) && result >= 0;

    /// <summary>
    /// Shows the stored value again after the field has written its text: an invalid entry goes back to the previous
    /// value.
    /// </summary>
    private static void ShowStored(Action show) => Dispatcher.UIThread.Post(show);

    partial void OnIsCheckResponseChanged(bool value) => _model.IsCheckResponse = value;

    partial void OnCheckMaskChanged(string value) =>
        _model.CheckMask = string.IsNullOrWhiteSpace(value) ? null : value;

    // Skip and length: an empty field is 0
    partial void OnCheckSkipChanged(string value)
    {
        if (TryParseCount(string.IsNullOrWhiteSpace(value) ? "0" : value, out var result))
            _model.CheckSkip = result;
        ShowStored(() => CheckSkip = _model.CheckSkip.ToString());
    }

    partial void OnCheckLengthChanged(string value)
    {
        if (TryParseCount(string.IsNullOrWhiteSpace(value) ? "0" : value, out var result))
            _model.CheckLength = result;
        ShowStored(() => CheckLength = _model.CheckLength.ToString());
    }

    partial void OnCheckLowerLimitChanged(string value)
    {
        if (NumberHelper.TryParseDecimal(value, out var result))
            _model.CheckLowerLimit = result;
        ShowStored(() => CheckLowerLimit = FormatLimit(_model.CheckLowerLimit));
    }

    partial void OnCheckUpperLimitChanged(string value)
    {
        if (NumberHelper.TryParseDecimal(value, out var result))
            _model.CheckUpperLimit = result;
        ShowStored(() => CheckUpperLimit = FormatLimit(_model.CheckUpperLimit));
    }

    private static string FormatLimit(double value) => value.ToString("G15", CultureInfo.CurrentCulture);

    public ScriptCommand GetModel() => _model;
}