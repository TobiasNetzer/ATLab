using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.ViewModels;

namespace ATLab.Services;

/// <summary>
/// Runs test sequences. For each step it resolves limits and delay, lets the runner acquire the value, evaluates it
/// and follows the pass/fail action. Relays, devices and the boundary scan chain are released when a run ends.
/// </summary>
public class TestExecutor : ITestExecutor
{
    private readonly ITestHardware _testHardware;
    private readonly ITestStepRunner _runner;
    private readonly ILoggingService _loggingService;
    private readonly ITestStepEvaluator _evaluator;
    private readonly IMessageBoxService _messageBoxService;
    private readonly ProjectSettings _projectSettings;
    private readonly ICommandExecutor _commandExecutor;
    private readonly IBoundaryScanTestSession _boundaryScanSession;
    private readonly IScopeSession _scopeSession;
    private readonly IInstrumentProvider _instruments;

    private CancellationTokenSource? _cts;
    private bool _repeatTest;

    // Completes once the running test or single step has released the hardware; Stop waits for it, so it never
    // clears the relays while a step can still switch them
    private Task _execution = Task.CompletedTask;

    private readonly SemaphoreSlim _relaySemaphore = new(1, 1);
    private bool _relayStatesCleared;

    public event Action TestStarted = () => { };
    public event Action<int, TestStepViewModel> StepStarted = (index, step) => { };
    public event Action<int, TestStepViewModel> StepCompleted = (index, step) => { };
    public event Action StepRepeated = () => { };
    public event Func<Task> TestCompleted = () => Task.CompletedTask;
    public event Action TestCanceled = () => { };
    public event Action TestRepeated = () => { };
    public event Action ExecutionError = () => { };
    public event Action<int, TestStepViewModel, DebugPauseReason> Paused = (index, step, reason) => { };
    public event Action Resumed = () => { };

    private const int MinRepeatDelayMs = 5;
    private volatile bool _breakRepeatRequested;

    private volatile bool _isBreakpointsEnabled;
    private volatile bool _isStopOnFailure;

    // Set while the run is paused; its result says whether the run pauses again before the next step
    private volatile TaskCompletionSource<bool>? _resumeSignal;
    private bool _isStepping;

    public TestExecutor(
        IHardwareAccessor hardwareAccessor,
        ITestStepRunner runner,
        ILoggingService loggingService,
        ITestStepEvaluator evaluator,
        IMessageBoxService messageBoxService,
        ProjectModel projectModel,
        ICommandExecutor commandExecutor,
        IBoundaryScanTestSession boundaryScanSession,
        IScopeSession scopeSession,
        IInstrumentProvider instruments)
    {
        _testHardware = hardwareAccessor.Hardware;
        _runner = runner;
        _loggingService = loggingService;
        _evaluator = evaluator;
        _messageBoxService = messageBoxService;
        _projectSettings = projectModel.Settings;
        _commandExecutor = commandExecutor;
        _boundaryScanSession = boundaryScanSession;
        _scopeSession = scopeSession;
        _instruments = instruments;
    }

    private void ResetRelayClearFlag() => _relayStatesCleared = false;

    private async Task EnsureRelayStatesClearedAsync()
    {
        if (_relayStatesCleared)
            return;

        await _relaySemaphore.WaitAsync();
        try
        {
            if (_relayStatesCleared)
                return;

            var result = await _testHardware.ClearRelayStates();
            if (!result.IsSuccess)
                _loggingService.Error($"Error on resetting relay states: {result.ErrorMessage}");

            _relayStatesCleared = true;
        }
        finally
        {
            _relaySemaphore.Release();
        }
    }
    
    /// <summary>
    /// Runs the steps from the start index: clears the relays, executes the steps and releases all hardware
    /// afterwards, also when the run is canceled or fails.
    /// </summary>
    public async Task StartTestAsync(IReadOnlyList<TestStepViewModel> steps, int startIndex, List<CustomVariable> runtimeVariables)
    {
        if (steps.Count == 0)
        {
            _loggingService.Error("No test steps configured.");
            OnTestCanceled();
            return;
        }

        // A run that executes nothing must not end as passed
        if (startIndex >= 0 && startIndex < steps.Count && steps.Skip(startIndex).All(s => s.TestStep.IsIgnoreStep))
        {
            _loggingService.Error("No test steps to execute, all of them are set to 'Ignore Step'.");
            OnTestCanceled();
            return;
        }

        if (startIndex >= steps.Count || startIndex < 0)
        {
            _loggingService.Error("Test step index out of range.");
            OnTestCanceled();
            return;
        }

        var cts = new CancellationTokenSource();
        _cts = cts;
        var execution = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _execution = execution.Task;

        try
        {
            // A run starts with all chips running normally, whatever single steps or the Boundary Scan tab left behind
            await _boundaryScanSession.BeginRunAsync();

            ResetRelayClearFlag();
            await EnsureRelayStatesClearedAsync();
            ResetRelayClearFlag();

            await Task.Delay(200, cts.Token);

            // "Use previous capture" never evaluates a waveform of an earlier run
            _scopeSession.Reset();
            _instruments.BeginRun();
            OnTestStarted();

            await ExecuteAsync(steps, startIndex, runtimeVariables, cts.Token);
        }
        catch (OperationCanceledException)
        {
            OnTestCanceled();
        }
        catch (Exception ex)
        {
            _loggingService.Error("Test execution failed: " + ex.Message);
            OnExecutionError();
        }
        finally
        {
            try
            {
                // Release the boundary scan outputs before the relays switch
                await _boundaryScanSession.EndAsync();
                await EnsureRelayStatesClearedAsync();
                await _commandExecutor.ReleaseDeviceAsync();
                // Released devices may be changed by hand, the next step resets and sets them up again
                _instruments.BeginRun();
            }
            finally
            {
                if (_cts == cts)
                    _cts = null;
                cts.Dispose();
                execution.TrySetResult();
            }

            await OnTestCompleted();
        }
    }

    public async Task StartRepeatTestAsync(IReadOnlyList<TestStepViewModel> steps, int startIndex, List<CustomVariable> runtimeVariables)
    {
        _repeatTest = true;

        while (_repeatTest)
        {
            OnTestRepeated();
            await StartTestAsync(steps, startIndex, runtimeVariables);
        }
    }
    
    public async Task StartSingleStepTest(TestStepViewModel step, List<CustomVariable> runtimeVariables)
    {
        if (step.TestStep.IsIgnoreStep)
            return;
        
        var cts = new CancellationTokenSource();
        _cts = cts;
        var execution = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _execution = execution.Task;

        ResetRelayClearFlag();
        
        try
        {
            var resolved = ResolveStepValues(step.TestStep, runtimeVariables);
            if (resolved.IsFailure)
            {
                TestStepExecutionFailed(step, resolved.ErrorMessage);
                return;
            }
            
            var result = await _runner.ExecuteAsync(step, runtimeVariables, cts.Token);

            if (cts.Token.IsCancellationRequested)
                return;

            switch (result.Status)
            {
                case OperationStatus.SUCCESS:
                    EvaluateTestStep(step, result.Value, runtimeVariables);
                    break;
                
                case OperationStatus.TIMEOUT:
                    SetSpecialResult(step, "Timeout", runtimeVariables);
                    break;
                
                case OperationStatus.NACK:
                    SetSpecialResult(step, "NACK", runtimeVariables);
                    break;

                case OperationStatus.NO_SIGNAL:
                    SetSpecialResult(step, NoSignalResult, runtimeVariables);
                    break;

                case OperationStatus.PIN_MISMATCH:
                    SetSpecialResult(step, PinMismatchResult, runtimeVariables);
                    break;

                case OperationStatus.FAILURE:
                    TestStepExecutionFailed(step, result.ErrorMessage);
                    break;
                
                default:
                    throw new ArgumentOutOfRangeException();
            }

            LogResultDetails(step);
            
        }
        catch (OperationCanceledException)
        {
            //
        }
        catch (Exception ex)
        {
            _loggingService.Error("Test execution failed: " + ex.Message);
        }
        finally
        {
            // The boundary scan chain stays under test control so the next single step continues from this
            // pin state, Stop releases it
            if (_cts == cts)
                _cts = null;
            cts.Dispose();
            execution.TrySetResult();
        }
    }

    public async Task CancelTest()
    {
        _repeatTest = false;

        try
        {
            var cts = _cts;
            if (cts != null)
                await cts.CancelAsync();
        }
        catch (ObjectDisposedException)
        {
            // the run ended meanwhile
        }

        // The step may still be finishing an instrument command and switch relays; release the hardware only after it
        await _execution;

        // Relays are cleared again even if the run already did, a single step leaves them switched
        ResetRelayClearFlag();
        await _boundaryScanSession.EndAsync();
        await EnsureRelayStatesClearedAsync();
        await _commandExecutor.ReleaseDeviceAsync();
        _instruments.BeginRun();
    }
    
    public void RequestBreakRepeat() => _breakRepeatRequested = true;

    public void RequestSingleStepContinue() => _resumeSignal?.TrySetResult(true);

    public void RequestContinue() => _resumeSignal?.TrySetResult(false);

    public void SetDebugOptions(bool breakpointsEnabled, bool stopOnFailure)
    {
        _isBreakpointsEnabled = breakpointsEnabled;
        _isStopOnFailure = stopOnFailure;
    }

    /// <summary>
    /// Waits until Continue or Advance single step is requested, or the run is stopped. Relays, boundary scan pins
    /// and instruments keep their state meanwhile.
    /// </summary>
    private async Task PauseAsync(int index, TestStepViewModel step, DebugPauseReason reason, CancellationToken token)
    {
        var signal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _resumeSignal = signal;
        Paused.Invoke(index, step, reason);

        try
        {
            _isStepping = await signal.Task.WaitAsync(token);
        }
        finally
        {
            _resumeSignal = null;
            Resumed.Invoke();
        }
    }

    private bool IsPauseBeforeStep(TestStepViewModel step) =>
        _isStepping || (_isBreakpointsEnabled && step.IsBreakpoint);

    /// <summary>
    /// Main loop of a run. Handles the debug pauses, the comment dialog, value resolution, evaluation and the jump to
    /// the next step.
    /// </summary>
    private async Task ExecuteAsync(
        IReadOnlyList<TestStepViewModel> steps,
        int startIndex,
        List<CustomVariable> runtimeVariables,
        CancellationToken token)
    {
        _isStepping = false;
        var repeatingIndex = -1;

        for (var i = startIndex; i < steps.Count; i++)
        {
            TestStepViewModel? currentStep = null;
            var isResultLogged = false;

            try
            {
                var step = steps[i];
                currentStep = step;

                OnStepStarted(i, step);

                if (step.TestStep.IsIgnoreStep)
                    continue;

                // A repeating step pauses only before its first attempt
                if (i != repeatingIndex && IsPauseBeforeStep(step))
                    await PauseAsync(i, step, DebugPauseReason.BEFORE_STEP, token);

                repeatingIndex = -1;

                OperationResult<double> stepExecutionResult;

                if (step.TestStep.IsShowComment && step.TestStep.EvaluationSource is not (TestEvaluationSource.USER_CONFIRMATION or TestEvaluationSource.USER_INPUT))
                {
                    var resolvedComment = CommandProcessor.CompileToString(step.TestStep.Comment, runtimeVariables);
                    
                    var result = await _messageBoxService.ShowConfirmationImageAsync(
                        LocalizationService.Instance["Title_UserInformation"],
                        resolvedComment,
                        step.TestStep.CustomMessageBoxImagePath);

                    if (!result)
                        throw new OperationCanceledException();
                }
                
                var resolved = ResolveStepValues(step.TestStep, runtimeVariables);
                if (resolved.IsFailure)
                {
                    TestStepExecutionFailed(step, resolved.ErrorMessage);
                    OnStepCompleted(i, step);
                    isResultLogged = true;

                    if (_isStopOnFailure)
                        await PauseAsync(i, step, DebugPauseReason.FAILURE, token);

                    OnExecutionError();
                    break; // END_TEST
                }

                stepExecutionResult = await _runner.ExecuteAsync(step, runtimeVariables, token);

                token.ThrowIfCancellationRequested();

                switch (stepExecutionResult.Status)
                {
                    case OperationStatus.SUCCESS:
                        EvaluateTestStep(step, stepExecutionResult.Value, runtimeVariables);
                        break;
                
                    case OperationStatus.TIMEOUT:
                        SetSpecialResult(step, "Timeout", runtimeVariables);
                        break;
                
                    case OperationStatus.NACK:
                        SetSpecialResult(step, "NACK", runtimeVariables);
                        break;

                    case OperationStatus.NO_SIGNAL:
                        SetSpecialResult(step, NoSignalResult, runtimeVariables);
                        break;

                    case OperationStatus.PIN_MISMATCH:
                        SetSpecialResult(step, PinMismatchResult, runtimeVariables);
                        break;

                    case OperationStatus.FAILURE:
                        TestStepExecutionFailed(step, stepExecutionResult.ErrorMessage);
                        break;
                
                    default:
                        throw new ArgumentOutOfRangeException();
                }
                
                // An execution error ends the run as it is: its Fail action (jump, comment, inverted result) does not
                // apply, so a step that measured nothing never shows as passed
                var nextIndex = stepExecutionResult.IsFailure
                    ? null
                    : await EvaluateNextStepIndex(steps, i, step, runtimeVariables);

                // Only the last attempt of a repeating step counts and is logged, whatever the others ended with
                // (a value, NACK, Timeout, No signal or Pin mismatch)
                if (i == nextIndex)
                {
                    OnStepRepeated();
                    
                    if (_breakRepeatRequested)
                    {
                        _breakRepeatRequested = false;
                        nextIndex = i + 1;
                        LogResultDetails(step);
                        OnStepCompleted(i, step);
                        isResultLogged = true;
                    }
                }
                else
                {
                    _breakRepeatRequested = false;
                    LogResultDetails(step);
                    OnStepCompleted(i, step);
                    isResultLogged = true;
                }

                if (nextIndex == i)
                    repeatingIndex = i;

                // Stop on failure: the final result of the step counts (inverted results included), not every failed
                // attempt of a repeating step. The run jumps or ends only on Continue, so the hardware keeps its state.
                var isFinalAttempt = nextIndex != i || stepExecutionResult.IsFailure;
                if (_isStopOnFailure && !step.IsPassed && isFinalAttempt)
                    await PauseAsync(i, step, DebugPauseReason.FAILURE, token);

                if (stepExecutionResult.IsFailure)
                {
                    OnExecutionError();
                    break; // END_TEST
                }
                
                if (nextIndex == null)
                    break; // END_TEST

                // Minimum delay when a step repeats or jumps back, a loop without any delay would lock up the UI
                if (nextIndex <= i && step.TestStep.Delay <= 0)
                    await Task.Delay(MinRepeatDelayMs, token);

                i = nextIndex.Value - 1;
            }
            catch (OperationCanceledException)
            {
                // Stopped while the step repeated: its last result is final now
                if (currentStep != null && !isResultLogged)
                    LogResultDetails(currentStep);

                throw;
            }
        }
    }

    private void EvaluateTestStep(TestStepViewModel step, double value, List<CustomVariable> runtimeVariables)
    {
        CustomVariable? variable = null;
        
        if (step.TestStep.IsAssignResultToVariable)
            variable = runtimeVariables.FirstOrDefault(v => v.Name == step.TestStep.VariableName);
        
        // Nothing to evaluate; checked first, as negative infinity would also count as an overflow
        if (double.IsNegativeInfinity(value))
        {
            step.Result = step.EnteredText ?? string.Empty;
            step.ResultNoFormatting = string.Empty;
            step.IsPassed = true;
            step.Deviation = string.Empty;
            variable?.Value = step.EnteredText ?? string.Empty;
            return;
        }

        if (NumberHelper.IsOverflow(value))
        {
            step.Result = "Overflow";
            step.ResultNoFormatting = "Overflow";
            step.IsPassed = false;
            step.Deviation = string.Empty;
            variable?.Value = step.EnteredText ?? "Overflow";
            return;
        }

        step.Result = ResultFormatter.Format(value, step.TestStep.Unit, _projectSettings.DisplayedDecimalPlaces,
            step.TestStep.LowerLimit, step.TestStep.UpperLimit);
        
        step.ResultNoFormatting = value.ToString("G15", CultureInfo.CurrentCulture);

        var evaluation = _evaluator.Evaluate(step.TestStep, value);
        step.Deviation = evaluation.Deviation is { } deviation ? $"{deviation:F2} %" : string.Empty;
        step.IsPassed = evaluation.IsValid && !step.IsResponseCheckFailed;

        if (step.EnteredText != null)
            variable?.Value = step.EnteredText;
        else
            variable?.SetNumber(value);
    }
    
    // Called once the step has finished, also after repeats, so a step that repeats until a device answers only
    // warns when its final attempt still has something to report (e.g. a NACK), even if its limits let it pass
    private void LogResultDetails(TestStepViewModel step)
    {
        if (!step.HasResultDetails || !step.IsResultDetailsLogged)
            return;

        _loggingService.Warning(
            $"Module '{step.Module.Name}', step {step.TestStep.Number}: {string.Join("; ", step.ResultDetailLines)}");
    }

    // Result text of an oscilloscope measurement whose waveform has no amplitude, edge or pulse to measure; like
    // "Timeout" and "NACK" not translated, as variables and exports compare it
    private const string NoSignalResult = "No signal";

    // Result text of a step whose boundary scan pins do not have the expected levels
    private const string PinMismatchResult = "Pin mismatch";

    // Timeout, NACK, no signal or pin mismatch: shown as text, fails the step and the Fail-Action applies
    private void SetSpecialResult(TestStepViewModel step, string text, List<CustomVariable> runtimeVariables)
    {
        step.Result = text;
        step.ResultNoFormatting = text;
        step.IsPassed = false;
        step.Deviation = string.Empty;

        if (!step.TestStep.IsAssignResultToVariable)
            return;
        
        var variable = runtimeVariables.FirstOrDefault(v => v.Name == step.TestStep.VariableName);
            variable?.Value = text;
    }

    private void TestStepExecutionFailed(TestStepViewModel step, string errorMessage)
    {
        if (!string.IsNullOrEmpty(errorMessage))
            _loggingService.Error($"Error in module '{step.Module.Name}', step {step.TestStep.Number}: {errorMessage}");

        step.Result = string.Empty;
        step.IsPassed = false;
        step.Deviation = string.Empty;
    }
    
    private static int FindStepIndexById(IReadOnlyList<TestStepViewModel> steps, string id)
    {
        for (var i = 0; i < steps.Count; i++)
            if (steps[i].TestStep.Id == id)
                return i;

        return -1;
    }
    
    /// <summary>
    /// Applies the pass or fail action of a step and returns the index of the next step, or null to end the run.
    /// </summary>
    private async Task<int?> EvaluateNextStepIndex(
        IReadOnlyList<TestStepViewModel> steps,
        int currentIndex,
        TestStepViewModel step,
        List<CustomVariable> runtimeVariables)
    {
        var action = step.IsPassed ? step.TestStep.OnPass : step.TestStep.OnFail;
        
        if (action.IsInvertResult)
            step.IsPassed = !step.IsPassed;

        switch (action.Mode)
        {
            case PassFailMode.CONTINUE:
                return currentIndex + 1;

            case PassFailMode.REPEAT:
                return currentIndex;

            case PassFailMode.END_TEST:
                return null; // signals end test

            case PassFailMode.JUMP_TO:
                var targetIndex = FindStepIndexById(steps, action.JumpToId);
                
                if (targetIndex < 0)
                {
                    _loggingService.Error($"Step {step.TestStep.Number} {step.TestStep.Name} in module '{step.Module.Name}' tries to jump to a step that does not exist or belongs to a disabled module.");
                    step.IsPassed = false;
                    return null;
                }

                if (steps[targetIndex].TestStep.IsIgnoreStep)
                {
                    _loggingService.Error($"Step {step.TestStep.Number} {step.TestStep.Name} in module '{step.Module.Name}' tries to jump to ignored step {steps[targetIndex].TestStep.Number} {steps[targetIndex].TestStep.Name} in module '{steps[targetIndex].Module.Name}'.");
                    step.IsPassed = false;
                    return null;
                }
                
                return targetIndex;

            case PassFailMode.SHOW_COMMENT:
                
                var resolvedComment = CommandProcessor.CompileToString(step.TestStep.Comment, runtimeVariables);
                
                if (action.IsIncludeResult)
                {
                    var result = await _messageBoxService.ShowResultConfirmationImageAsync(
                        LocalizationService.Instance["Title_UserInformation"],
                        resolvedComment,
                        step.TestStep.CustomMessageBoxImagePath,
                        step.Result,
                        step.IsPassed);
    
                    if (!result)
                        throw new OperationCanceledException();
                }
                else
                {
                    var result = await _messageBoxService.ShowConfirmationImageAsync(
                        LocalizationService.Instance["Title_UserInformation"],
                        resolvedComment,
                        step.TestStep.CustomMessageBoxImagePath);
    
                    if (!result)
                        throw new OperationCanceledException();
                }
                
                return currentIndex + 1;

            default:
                throw new ArgumentOutOfRangeException();
        }
    }
    
    /// <summary>
    /// Resolves nominal value, limits and delay before the step runs. A variable expression that does not give a
    /// number is an execution error, so a step is never evaluated against the limits of an earlier run.
    /// </summary>
    private static OperationResult ResolveStepValues(TestStep stepModel, List<CustomVariable> runtimeVariables)
    {
        var nominal = ResolveNumeric("nominal value", stepModel.NominalValueExpression, stepModel.NominalValue, stepModel.Unit, runtimeVariables);
        if (nominal.IsFailure)
            return OperationResult.Failure(nominal.ErrorMessage);

        var lower = ResolveNumeric("lower limit", stepModel.LowerLimitExpression, stepModel.LowerLimit, stepModel.Unit, runtimeVariables);
        if (lower.IsFailure)
            return OperationResult.Failure(lower.ErrorMessage);

        var upper = ResolveNumeric("upper limit", stepModel.UpperLimitExpression, stepModel.UpperLimit, stepModel.Unit, runtimeVariables);
        if (upper.IsFailure)
            return OperationResult.Failure(upper.ErrorMessage);

        var delaySeconds = ResolveNumeric("delay", stepModel.DelayExpression, stepModel.Delay / 1000.0, "s", runtimeVariables);
        if (delaySeconds.IsFailure)
            return OperationResult.Failure(delaySeconds.ErrorMessage);

        // -1 ms would wait forever
        if (delaySeconds.Value is < 0 or > int.MaxValue / 1000)
            return OperationResult.Failure(
                $"The delay must be between 0 and {int.MaxValue / 1000} s, is {delaySeconds.Value.ToString("G15", CultureInfo.CurrentCulture)} s.");

        // Checked before the step measures, its result would otherwise be lost
        if (stepModel.IsAssignResultToVariable && !string.IsNullOrEmpty(stepModel.VariableName)
            && runtimeVariables.All(v => v.Name != stepModel.VariableName))
            return OperationResult.Failure($"Cannot store the result. {CommandProcessor.DescribeMissing(stepModel.VariableName)}");

        if (stepModel.EvaluationSource is not (TestEvaluationSource.NONE or TestEvaluationSource.EXPRESSION)
            && CommandProcessor.DescribeMissingVariable(
                stepModel.ResultExpression, runtimeVariables, SystemVariables.MeasuredValueName) is { } missing)
            return OperationResult.Failure($"Failed to evaluate expression: {stepModel.ResultExpression}. {missing}");

        stepModel.NominalValue = nominal.Value;
        stepModel.LowerLimit = lower.Value;
        stepModel.UpperLimit = upper.Value;
        stepModel.Delay = (int)Math.Round(delaySeconds.Value * 1000);

        return OperationResult.Success();
    }
    
    private static OperationResult<double> ResolveNumeric(
        string name,
        string expression,
        double runtimeFallback,
        string unit,
        List<CustomVariable> runtimeVariables)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return OperationResult<double>.Success(runtimeFallback);
        
        if (expression.Contains("{"))
        {
            var resolved = CommandProcessor.CompileToString(expression, runtimeVariables);
            if (UnitParser.TryParse(resolved, out var result, unit))
                return OperationResult<double>.Success(result);

            var format = CultureInfo.CurrentCulture.NumberFormat;
            var hint = resolved.Contains(format.PositiveInfinitySymbol) || resolved.Contains(format.NaNSymbol)
                ? "The calculation divides by zero."
                : CommandProcessor.DescribeNonNumericVariable(expression, runtimeVariables);
            return OperationResult<double>.Failure($"Failed to resolve {name} '{expression}'. Resolved to: '{resolved}'. {hint}".TrimEnd());
        }
        
        // Literals are already validated by the step editor
        return OperationResult<double>.Success(UnitParser.TryParse(expression, out var litResult, unit) ? litResult : runtimeFallback);
    }

    private void OnTestStarted() =>
        TestStarted.Invoke();
    
    private void OnStepStarted(int index, TestStepViewModel step) =>
        StepStarted.Invoke(index, step);

    private void OnStepCompleted(int index, TestStepViewModel step) =>
        StepCompleted.Invoke(index, step);
    
    private void OnStepRepeated() =>
        StepRepeated.Invoke();

    // Invoking a multicast Func<Task> only returns the last subscriber's task. Every handler is awaited, so a
    // continuous run starts its next loop only after the previous one is evaluated and exported.
    private async Task OnTestCompleted()
    {
        foreach (var handler in TestCompleted.GetInvocationList().Cast<Func<Task>>())
            await handler();
    }

    private void OnTestCanceled()
    {
        TestCanceled.Invoke();
        _repeatTest = false;
    }
    
    private void OnTestRepeated() =>
        TestRepeated.Invoke();
    
    // A continuous run does not restart after an execution error, it would only repeat the error
    private void OnExecutionError()
    {
        _repeatTest = false;
        ExecutionError.Invoke();
    }
}