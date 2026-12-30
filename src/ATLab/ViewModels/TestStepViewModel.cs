using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using ATLab.Services;
using ATLab.Interfaces;
using ATLab.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.ViewModels;
/// <summary>A step in the step list with the result of its last execution, or a snapshot of one execution for the export.</summary>
public partial class TestStepViewModel : ViewModelBase
{
    [ObservableProperty]
    private TestStep _testStep;

    [ObservableProperty]
    private string? _result;
    
    [ObservableProperty]
    private string? _resultNoFormatting;
    
    [ObservableProperty]
    private bool _isPassed;

    [ObservableProperty]
    private string? _deviation;

    [ObservableProperty]
    private bool _isExecuted;

    /// <summary>A run in development mode pauses before this step. Kept for the session, not saved with the project.</summary>
    [ObservableProperty]
    private bool _isBreakpoint;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResultDetails), nameof(ResultDetails))]
    private IReadOnlyList<string> _resultDetailLines = [];

    public bool HasResultDetails => ResultDetailLines.Count > 0;

    /// <summary>Text the operator entered, if the step stores it in a variable; otherwise null.</summary>
    public string? EnteredText { get; set; }

    /// <summary>The step stores the entered text and has no response processing that gives a value to evaluate.</summary>
    public bool IsTextOnly => EnteredText != null && !TestStep.ResponseMask.IsEnabled;

    /// <summary>Waveform of the last run of a scope step, shown in the scope view and the report.</summary>
    [ObservableProperty]
    private ScopeWaveform? _scopeCapture;

    /// <summary>What the measurement of the last run drew on the waveform (levels, envelope band).</summary>
    [ObservableProperty]
    private ScopeEvaluation? _scopeEvaluation;

    // A response check of the step's script failed: the step fails even if its value is within the limits
    public bool IsResponseCheckFailed { get; set; }

    // False for details of a result the board under test is expected to give at times (an oscilloscope without
    // trigger or signal): they stay in the result details dialog and the export, but go to no log
    public bool IsResultDetailsLogged { get; set; } = true;

    // All detail lines, shown in the result details dialog
    public string? ResultDetails => ResultDetailLines.Count == 0
        ? null
        : string.Join(Environment.NewLine, ResultDetailLines);

    // The module the step belongs to, used for navigation during execution and in reports
    public TestModule Module { get; }

    public TestStepViewModel(TestStep testStep, TestModule module, IHardwareInfo hardwareInfo)
    {
        TestStep = testStep;
        Module = module;
        
        TestStep.InitializeRuntimeState(hardwareInfo);
    }

    // For snapshots: the step copy keeps its relay states and resolved limits as they were
    private TestStepViewModel(TestStep testStep, TestModule module)
    {
        TestStep = testStep;
        Module = module;
    }

    /// <summary>
    /// A detached copy of the step with its current result, for the export: a step that runs again (e.g. after a jump)
    /// overwrites its result here, the copies of the earlier executions keep theirs.
    /// </summary>
    public TestStepViewModel CreateExecutionSnapshot() => new(TestStep.Clone(preserveId: true), Module)
    {
        Result = Result,
        ResultNoFormatting = ResultNoFormatting,
        IsPassed = IsPassed,
        Deviation = Deviation,
        IsExecuted = IsExecuted,
        ResultDetailLines = ResultDetailLines.ToList(),
        IsResponseCheckFailed = IsResponseCheckFailed,
        ScopeCapture = ScopeCapture,
        ScopeEvaluation = ScopeEvaluation
    };

    partial void OnTestStepChanged(TestStep? oldValue, TestStep newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= TestStep_PropertyChanged;
        newValue.PropertyChanged += TestStep_PropertyChanged;
    }
    
    private void TestStep_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(e.PropertyName);
    }

    public void ResetResults()
    {
        Result = null;
        ResultNoFormatting = null;
        EnteredText = null;
        Deviation = null;
        IsPassed  = false;
        IsExecuted = false;
        ResultDetailLines = [];
        IsResponseCheckFailed = false;
        IsResultDetailsLogged = true;
        ScopeCapture = null;
        ScopeEvaluation = null;
    }
}