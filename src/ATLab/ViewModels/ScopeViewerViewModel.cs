using System.ComponentModel;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Services;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>
/// The scope view below the test steps: shows the waveform of the selected (or running) step while that step is a
/// scope step, with the levels of its measurement. The waveform of an envelope step can be taught as reference waveform.
/// </summary>
public partial class ScopeViewerViewModel : ObservableObject
{
    /// <summary>Default waveform colors: violet on the light background, yellow on the dark one.</summary>
    public static readonly Color DefaultTraceLight = Color.Parse("#FF7C3AED");
    public static readonly Color DefaultTraceDark = Color.Parse("#FFFACC15");

    private readonly ISettingsService _settingsService;
    private TestStepViewModel? _step;
    private bool _isDark;
    private bool _isLoadingColor;

    public ScopeViewerViewModel(ISettingsService settingsService)
    {
        _settingsService = settingsService;
        if (Application.Current is { } app)
        {
            _isDark = app.ActualThemeVariant != ThemeVariant.Light;
            app.ActualThemeVariantChanged += (_, _) =>
            {
                _isDark = app.ActualThemeVariant != ThemeVariant.Light;
                LoadTraceColor();
            };
        }

        LoadTraceColor();
    }

    // ----- Waveform color, a user setting per theme -----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TraceBrush))]
    private Color _traceColor = DefaultTraceDark;

    public IBrush TraceBrush => new SolidColorBrush(TraceColor);

    private void LoadTraceColor()
    {
        var stored = _isDark ? _settingsService.Settings.ScopeTraceColorDark : _settingsService.Settings.ScopeTraceColorLight;
        _isLoadingColor = true;
        TraceColor = stored != null && Color.TryParse(stored, out var color)
            ? color
            : _isDark ? DefaultTraceDark : DefaultTraceLight;
        _isLoadingColor = false;
    }

    partial void OnTraceColorChanged(Color value)
    {
        if (_isLoadingColor)
            return;

        // The default is not stored, so a later change of the default applies
        var isDefault = value == (_isDark ? DefaultTraceDark : DefaultTraceLight);
        var hex = isDefault ? null : $"#{value.R:X2}{value.G:X2}{value.B:X2}";
        if (_isDark)
            _settingsService.Settings.ScopeTraceColorDark = hex;
        else
            _settingsService.Settings.ScopeTraceColorLight = hex;
    }

    public TestStepViewModel? Step => _step;

    /// <summary>Only scope steps have a scope view.</summary>
    public bool IsVisible => _step?.TestStep.EvaluationSource == TestEvaluationSource.SCOPE;

    public ScopeWaveform? Waveform => IsVisible ? _step!.ScopeCapture : null;

    public ScopeEvaluation? Evaluation => IsVisible ? _step!.ScopeEvaluation : null;

    public ScopeWaveform? Reference => IsVisible && _step!.TestStep.Scope.Measurement == ScopeMeasurement.ENVELOPE
        ? _step.TestStep.Scope.ReferenceWaveform?.Waveform
        : null;

    /// <summary>The step's scope settings, for the axes of the empty diagram before the step ran.</summary>
    public ScopeStepConfig? Settings => IsVisible ? _step!.TestStep.Scope : null;

    public string Title => _step == null
        ? string.Empty
        : $"{_step.TestStep.Number} - {_step.TestStep.Name}";

    /// <summary>Measurement and, after a run, its result; the title of a failed step is shown in the error color.</summary>
    public string Subtitle
    {
        get
        {
            if (!IsVisible)
                return string.Empty;
            var measurement = LocalizationService.Instance.GetString($"Enum_ScopeMeasurement_{_step!.TestStep.Scope.Measurement}");
            return _step.IsExecuted && _step.Result != null ? $"{measurement}: {_step.Result}" : measurement;
        }
    }

    public bool IsTitleFailed => _step is { IsExecuted: true, IsPassed: false };

    public bool IsEnvelope => IsVisible && _step!.TestStep.Scope.Measurement == ScopeMeasurement.ENVELOPE;

    public bool HasCapture => Waveform != null;

    public void ShowStep(TestStepViewModel? step)
    {
        if (ReferenceEquals(step, _step))
            return;

        if (_step != null)
            _step.PropertyChanged -= OnStepChanged;
        _step = step;
        if (_step != null)
            _step.PropertyChanged += OnStepChanged;

        RaiseAll();
    }

    private void OnStepChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The step's capture is set by the runner, which may not run on the UI thread
        Dispatcher.UIThread.Post(RaiseAll);
    }

    private void RaiseAll()
    {
        OnPropertyChanged(nameof(Step));
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(Waveform));
        OnPropertyChanged(nameof(Evaluation));
        OnPropertyChanged(nameof(Reference));
        OnPropertyChanged(nameof(Settings));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(IsTitleFailed));
        OnPropertyChanged(nameof(IsEnvelope));
        OnPropertyChanged(nameof(HasCapture));
        TeachCommand.NotifyCanExecuteChanged();
    }

    private bool CanTeach() => IsEnvelope && Waveform != null;

    /// <summary>Takes the waveform of the last run as reference waveform of the envelope.</summary>
    [RelayCommand(CanExecute = nameof(CanTeach))]
    private void Teach()
    {
        if (_step?.ScopeCapture is not { } capture)
            return;

        _step.TestStep.Scope.ReferenceWaveform = ScopeReferenceWaveform.From(capture);
        // The band is shown around the new reference waveform; the step's result stays the one of its run
        _step.ScopeEvaluation = ScopeAnalyzer.Evaluate(capture, _step.TestStep.Scope).Value;
    }
}
