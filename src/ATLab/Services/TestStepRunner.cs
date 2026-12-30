using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.ViewModels;

namespace ATLab.Services;

/// <summary>
/// Executes one step: switches the relays, waits for the delay and acquires the value from the step's evaluation
/// source.
/// </summary>
public class TestStepRunner : ITestStepRunner
{
    
    private readonly ITestHardware _testHardware;
    private readonly IScriptRunner _scriptRunner;
    private readonly ICommandExecutor _commandExecutor;
    private readonly IExternalProgramRunner _externalProgramRunner;
    private readonly IMessageBoxService _messageBoxService;
    private readonly IFileContentReader _fileContentReader;
    private readonly IInterfaceCommandExecuter _interfaceCommandExecuter;
    private readonly ProjectModel _projectModel;
    private readonly IStatusService _statusService;
    private readonly IBoundaryScanTestSession _boundaryScanSession;
    private readonly IScopeSession _scopeSession;
    private readonly IInstrumentProvider _instruments;

    public TestStepRunner(
        IHardwareAccessor hardwareAccessor,
        IScriptRunner scriptRunner,
        ICommandExecutor commandExecutor,
        IExternalProgramRunner externalProgramRunner,
        IMessageBoxService messageBoxService,
        IFileContentReader fileContentReader,
        IInterfaceCommandExecuter interfaceCommandExecuter,
        ProjectModel projectModel,
        IStatusService statusService,
        IBoundaryScanTestSession boundaryScanSession,
        IScopeSession scopeSession,
        IInstrumentProvider instruments)
    {
        _testHardware = hardwareAccessor.Hardware;
        _scriptRunner = scriptRunner;
        _commandExecutor = commandExecutor;
        _externalProgramRunner = externalProgramRunner;
        _messageBoxService = messageBoxService;
        _fileContentReader = fileContentReader;
        _interfaceCommandExecuter = interfaceCommandExecuter;
        _projectModel = projectModel;
        _statusService = statusService;
        _boundaryScanSession = boundaryScanSession;
        _scopeSession = scopeSession;
        _instruments = instruments;
    }
    
    /// <summary>
    /// Returns the measured value after the step's result expression. NegativeInfinity means the step has nothing to
    /// evaluate and passes: it has no source, or it only stores the entered text.
    /// </summary>
    public async Task<OperationResult<double>> ExecuteAsync(TestStepViewModel step, List<CustomVariable> runtimeVariables, CancellationToken token)
    {
        var mask = step.TestStep.ResponseMask;
        var previousResponse = mask.RawOriginal;
        OperationResult<double> measured;
        try
        {
            measured = await MeasureAsync(step, runtimeVariables, token);
        }
        finally
        {
            // No response processed (Timeout, NACK, stopped): the preview must not show the one of an earlier run.
            // Cleared only now, so it does not flicker while a step repeats
            if (previousResponse != null && ReferenceEquals(mask.RawOriginal, previousResponse))
                mask.ClearResponse();
        }

        if (!measured.IsSuccess)
            return measured;

        // Only such a step has nothing to evaluate. From any other source, negative infinity is an answer that
        // must not pass as "nothing to evaluate"
        if (double.IsNegativeInfinity(measured.Value)
            && step.TestStep.EvaluationSource != TestEvaluationSource.NONE
            && !step.IsTextOnly)
            return OperationResult<double>.Success(double.PositiveInfinity);

        return ApplyResultExpression(step, measured, runtimeVariables);
    }

    /// <summary>
    /// Applies the step's result expression. An overflow stays as it is, scaled down it would look like a reading.
    /// </summary>
    private static OperationResult<double> ApplyResultExpression(TestStepViewModel step, OperationResult<double> measured,
        List<CustomVariable> runtimeVariables)
    {
        var expression = step.TestStep.ResultExpression;
        var value = measured.Value;

        if (string.IsNullOrWhiteSpace(expression)
            || step.TestStep.EvaluationSource is TestEvaluationSource.NONE or TestEvaluationSource.EXPRESSION
            || double.IsNegativeInfinity(value)
            || NumberHelper.IsOverflow(value))
            return measured;

        // The value as measured is information only: without other messages there is nothing to warn about
        if (step.ResultDetailLines.Count == 0)
            step.IsResultDetailsLogged = false;
        step.ResultDetailLines =
            [.. step.ResultDetailLines, $"Measured value before applying the expression: {value.ToString("G15", CultureInfo.CurrentCulture)}"];

        // Without the measured value the result would be the same for every board
        if (!CommandProcessor.UsesVariable(expression, SystemVariables.MeasuredValueName))
            return OperationResult<double>.Failure(
                $"The applied expression '{expression}' does not use the measured value {{{SystemVariables.MeasuredValueName}}}.");

        var measuredValue = new CustomVariable
        {
            IsSystem = true,
            Name = SystemVariables.MeasuredValueName,
            Value = value.ToString("R", CultureInfo.InvariantCulture)
        };

        return Calculate(expression, [measuredValue, .. runtimeVariables]);
    }

    /// <summary>
    /// The value of an entry. A failure has a message for the operator, who can then correct the entry. Without
    /// response processing, an entry that is stored as text has no value to evaluate.
    /// </summary>
    private static OperationResult<double> ParseUserInput(string input, ResponseMask? mask, bool isTextStored)
    {
        try
        {
            var processed = ResponseProcessor.Process(Encoding.UTF8.GetBytes(input), mask).Trim();

            if (isTextStored && mask is not { IsEnabled: true })
                return string.IsNullOrWhiteSpace(input)
                    ? OperationResult<double>.Failure(LocalizationService.Instance["Text_InputEmpty"])
                    : OperationResult<double>.Success(double.NegativeInfinity);

            return NumberHelper.TryParseDecimal(processed, out var number)
                ? OperationResult<double>.Success(number)
                : OperationResult<double>.Failure(LocalizationService.Instance["Text_InputNoNumber"]);
        }
        catch (ResponseProcessingException ex)
        {
            // A wrong mask is a mistake in the test, no entry can correct it
            return OperationResult<double>.Failure(ex.IsInvalidMask
                ? ex.Message
                : LocalizationService.Instance["Text_InputWrongFormat"]);
        }
    }

    private static OperationResult<double> Calculate(string expression, List<CustomVariable> variables)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return OperationResult<double>.Failure("The expression is empty.");

        if (CommandProcessor.TryEvaluate(expression, variables, out var result, out var resolved))
            // A division by zero is an overflow. Negative infinity must not get out, it means "nothing to evaluate"
            return OperationResult<double>.Success(double.IsFinite(result) ? NumberHelper.RoundToSignificantDigits(result) : double.PositiveInfinity);

        var hint = CommandProcessor.DescribeNonNumericVariable(expression, variables);
        return OperationResult<double>.Failure($"Failed to evaluate expression: {expression}. Resolved to: {resolved}. {hint}".TrimEnd());
    }

    private async Task<OperationResult<double>> MeasureAsync(TestStepViewModel step, List<CustomVariable> runtimeVariables, CancellationToken token)
    {
        step.ResultDetailLines = [];
        step.EnteredText = null;
        step.IsResponseCheckFailed = false;
        step.IsResultDetailsLogged = true;
        step.ScopeCapture = null;
        step.ScopeEvaluation = null;

        try
        {
            // detect if the matrix channel is unset or not available
            if (step.TestStep.MatrixState.ActiveChannelHigh == -1 || step.TestStep.MatrixState.ActiveChannelLow == -1)
                return OperationResult<double>.Failure("Matrix Channel is not available.");

            // The multimeter goes into its function before the relays switch, so it is never connected in the wrong
            // one (e.g. still measuring current)
            var multimeterLog = new List<string>();
            IMultimeter? multimeter = null;
            if (step.TestStep.EvaluationSource == TestEvaluationSource.MULTIMETER)
            {
                var found = _instruments.GetMultimeter(step.TestStep.TargetDeviceId);
                if (found.IsFailure)
                    return OperationResult<double>.Failure(found.ErrorMessage);
                multimeter = found.Value!;

                var prepared = await multimeter.PrepareAsync(step.TestStep.Multimeter, multimeterLog, token);
                if (!prepared.IsSuccess)
                {
                    step.ResultDetailLines = multimeterLog;
                    return prepared.IsTimeout
                        ? OperationResult<double>.Timeout(prepared.ErrorMessage)
                        : OperationResult<double>.Failure(prepared.ErrorMessage);
                }
            }

            // A scope that should see what the stimulus causes is armed before the relays switch
            var scopeLog = new List<string>();
            var scope = step.TestStep.EvaluationSource == TestEvaluationSource.SCOPE ? step.TestStep.Scope : null;
            var isArmedBeforeStimulus = scope is { IsUsePreviousCapture: false, ArmTiming: ScopeArmTiming.BEFORE_STIMULUS };
            if (isArmedBeforeStimulus)
            {
                var armed = await _scopeSession.ArmAsync(scope!, step.TestStep.TargetDeviceId, scopeLog, token);
                if (!armed.IsSuccess)
                {
                    step.ResultDetailLines = scopeLog;
                    return armed.IsTimeout
                        ? OperationResult<double>.Timeout(armed.ErrorMessage)
                        : OperationResult<double>.Failure(armed.ErrorMessage);
                }
            }
            
            // Stopped while the instruments were prepared: the relays are not switched any more
            token.ThrowIfCancellationRequested();

            // Boundary scan pins belong to the step like the relays: what it no longer needs is released first
            var released = await _boundaryScanSession.PrepareStepAsync(step.TestStep, token);
            if (released.IsFailure)
                return OperationResult<double>.Failure(released.ErrorMessage);

            _testHardware.StimChannelStates = step.TestStep.LiveStimState.ToBoolArray();
            _testHardware.ExtStimChannelStates = step.TestStep.LiveExtStimState.ToBoolArray();
            _testHardware.ActiveMeasChannelH = Convert.ToByte(step.TestStep.MatrixState.ActiveChannelHigh);
            _testHardware.ActiveMeasChannelL = Convert.ToByte(step.TestStep.MatrixState.ActiveChannelLow);
            _testHardware.UseExternalProbe = Convert.ToByte(step.TestStep.MatrixState.IsExternalProbe);

            var result = await _testHardware.UpdateRelayStates();

            if (!result.IsSuccess)
            {
                return OperationResult<double>.Failure(result.ErrorMessage);
            }

            var mismatches = await _boundaryScanSession.ApplyPinsAsync(token);
            if (mismatches.IsFailure)
                return OperationResult<double>.Failure(mismatches.ErrorMessage);

            // A wrong pin level is a result of the board: the measurement would not mean anything
            if (mismatches.Value!.Count > 0)
            {
                step.ResultDetailLines = mismatches.Value;
                if (scope is { IsUsePreviousCapture: false })
                    _scopeSession.SkipCapture();
                return OperationResult<double>.PinMismatch(string.Join("; ", mismatches.Value));
            }

            const int updateIntervalMs = 100;

            if (step.TestStep.Delay <= 1000)
            {
                await Task.Delay(step.TestStep.Delay, token);
            }
            else
            {
                var totalMs = step.TestStep.Delay;
                var elapsedMs = 0;

                _statusService.Progress = 0;
                _statusService.Text = LocalizationService.Instance["StatusLabel_ExecuteDelay"];
                _statusService.IsVisible = true;

                while (elapsedMs < totalMs)
                {
                    var chunk = Math.Min(updateIntervalMs, totalMs - elapsedMs);

                    await Task.Delay(chunk, token);

                    elapsedMs += chunk;

                    _statusService.Progress = Math.Min(
                        (double)(elapsedMs + updateIntervalMs) / totalMs,
                        1.0);
                }
                
                _statusService.IsVisible = false;
                _statusService.Progress = 0;
            }
            
            var mask = step.TestStep.ResponseMask;

            switch (step.TestStep.EvaluationSource)
            {
                case TestEvaluationSource.NONE: return OperationResult<double>.Success(double.NegativeInfinity);
                
                case TestEvaluationSource.SCRIPT:
                {
                    var commandResults = new List<ScriptCommandResult>();
                    var scriptResult = await _scriptRunner.ExecuteAsync<double>(step.TestStep.ScriptId, step.TestStep.TargetDeviceId,
                        step.TestStep.ScriptVariables, token, runtimeVariables, mask, commandResults);
                    var checkFailures = commandResults
                        .Where(r => r.IsCheckPassed == false)
                        .Select(r => r.FailureText)
                        .ToList();
                    step.ResultDetailLines = checkFailures;
                    step.IsResponseCheckFailed = checkFailures.Count > 0;
                    return scriptResult;
                }
                
                case TestEvaluationSource.COMMAND:
                    return await _commandExecutor.ExecuteAsync<double>(step.TestStep.Command, step.TestStep.TargetDeviceId, token, runtimeVariables, mask);

                case TestEvaluationSource.INTERFACE:
                {
                    var details = new List<string>();
                    var interfaceResult = await _interfaceCommandExecuter.ExecuteAsync(step.TestStep.InterfaceConfig, runtimeVariables, mask, details, token);
                    step.ResultDetailLines = details;
                    return interfaceResult;
                }

                case TestEvaluationSource.EXTERNAL_PROGRAM:
                {
                    _statusService.Progress = 0;
                    _statusService.Text = LocalizationService.Instance["StatusLabel_WaitingForExternalApp"];
                    _statusService.IsIndeterminate = true;
                    _statusService.IsVisible = true;
                    var externalProgramResult = await _externalProgramRunner.RunAsync(step.TestStep.ExternalProgram,Path.GetDirectoryName(_projectModel.FilePath), token, runtimeVariables, mask);
                    _statusService.IsVisible = false;
                    _statusService.IsIndeterminate = false;
                    return externalProgramResult;
                }
                
                case TestEvaluationSource.USER_CONFIRMATION:
                {
                    var resolvedComment = CommandProcessor.CompileToString(step.TestStep.Comment, runtimeVariables);
                    
                    var operatorResponse = await _messageBoxService.ShowConfirmationImageAsync(
                        LocalizationService.Instance["Title_AwaitingUserConfirmation"],
                        resolvedComment,
                        step.TestStep.CustomMessageBoxImagePath,
                        DialogFunction.USER_CONFIRMATION);

                    return OperationResult<double>.Success(Convert.ToDouble(operatorResponse));
                }

                case TestEvaluationSource.USER_INPUT:
                {
                    var resolvedComment = CommandProcessor.CompileToString(step.TestStep.Comment, runtimeVariables);

                    var isTextStored = step.TestStep is { IsAssignResultToVariable: true, IsAssignEnteredText: true };

                    var userInput = await _messageBoxService.ShowInputImageAsync(
                        LocalizationService.Instance["Title_AwaitingUserInput"],
                        resolvedComment,
                        step.TestStep.CustomMessageBoxImagePath,
                        input => ParseUserInput(input, mask, isTextStored) is { IsFailure: true } invalid ? invalid.ErrorMessage : null);

                    if (userInput == null)
                        throw new OperationCanceledException();

                    if (isTextStored)
                    {
                        // Information only, nothing to warn about
                        step.EnteredText = userInput.Trim();
                        step.ResultDetailLines = [$"Entered text: {step.EnteredText}"];
                        step.IsResultDetailsLogged = false;
                    }

                    return ParseUserInput(userInput, mask, isTextStored);
                }
                
                case TestEvaluationSource.EXPRESSION:
                    return Calculate(step.TestStep.Expression, runtimeVariables);

                case TestEvaluationSource.FILE:
                {
                    // Also a path typed since the project was opened starts at the project folder
                    var path = PathService.TrimQuotes(step.TestStep.FilePath);
                    if (!string.IsNullOrWhiteSpace(_projectModel.FilePath))
                        path = new PathService(_projectModel.FilePath).ToAbsolute(path);

                    var fileResult = await _fileContentReader.ReadAsync(path, token);

                    if (!fileResult.IsSuccess)
                        return OperationResult<double>.Failure(fileResult.ErrorMessage);

                    var processed = ResponseProcessor.Process(fileResult.Value!, mask);

                    return NumberHelper.TryParseDecimal(processed, out var doubleResult)
                        ? OperationResult<double>.Success(doubleResult)
                        : OperationResult<double>.Failure($"Failed to parse file content to double: {NumberHelper.Shorten(processed)}");
                }
                
                case TestEvaluationSource.BOUNDARY_SCAN_INTERCONNECT:
                {
                    var interconnect = await _boundaryScanSession.ExecuteInterconnectAsync(token);
                    if (interconnect.IsFailure)
                        return OperationResult<double>.Failure(interconnect.ErrorMessage);

                    // The number of faults: opens, shorts and stuck nets
                    step.ResultDetailLines = interconnect.Value!.Messages;
                    return OperationResult<double>.Success(interconnect.Value.Faults);
                }

                case TestEvaluationSource.BOUNDARY_SCAN_BUS:
                {
                    var busConfig = step.TestStep.BoundaryScanBus;
                    var write = string.IsNullOrWhiteSpace(busConfig.Command)
                        ? []
                        : CommandProcessor.CompileToBytes(busConfig.Command, runtimeVariables);

                    var busResult = await _boundaryScanSession.ExecuteBusTransactionAsync(busConfig, write, token);
                    if (busResult.IsFailure)
                        return OperationResult<double>.Failure(busResult.ErrorMessage);

                    var transaction = busResult.Value!;
                    step.ResultDetailLines = transaction.Messages;

                    // Same results as the Interface source: NACK, 1 for a completed write, otherwise the response
                    if (!transaction.Acknowledged)
                        return OperationResult<double>.Nack();

                    if (busConfig.BytesToRead <= 0)
                        return OperationResult<double>.Success(1);

                    string processedBusResponse;
                    try
                    {
                        processedBusResponse = ResponseProcessor.Process(transaction.Data, mask);
                    }
                    catch (ResponseProcessingException ex)
                    {
                        return OperationResult<double>.Failure(ex.Message);
                    }

                    return NumberHelper.TryParseDecimal(processedBusResponse, out var busValue)
                        ? OperationResult<double>.Success(busValue)
                        : OperationResult<double>.Failure($"Failed to convert result '{NumberHelper.Shorten(processedBusResponse)}' to a number.");
                }

                case TestEvaluationSource.SCOPE:
                    return await ExecuteScopeAsync(step, scopeLog, isArmedBeforeStimulus, token);

                case TestEvaluationSource.MULTIMETER:
                {
                    var reading = await multimeter!.ReadAsync(step.TestStep.Multimeter, multimeterLog, token);
                    if (!reading.IsSuccess)
                        step.ResultDetailLines = multimeterLog;
                    return reading;
                }

                default: return OperationResult<double>.Failure("Unknown evaluation source");
            }
        }
        catch (OperationCanceledException)
        {
            _statusService.IsVisible = false;
            _statusService.IsIndeterminate = false;
            throw new OperationCanceledException();
        }
        catch (Exception ex)
        {
            return OperationResult<double>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Captures the waveform (or takes the previous capture) and calculates the step's measurement. The waveform is
    /// kept with the step for the scope view and the report, also when the measurement fails.
    /// </summary>
    private async Task<OperationResult<double>> ExecuteScopeAsync(TestStepViewModel step, List<string> log,
        bool isArmed, CancellationToken token)
    {
        var config = step.TestStep.Scope;
        ScopeWaveform waveform;

        if (config.IsUsePreviousCapture)
        {
            if (_scopeSession.IsCaptureMissing)
            {
                const string reason = "The previous scope step captured no waveform.";
                step.ResultDetailLines = [reason];
                step.IsResultDetailsLogged = false;
                return OperationResult<double>.NoSignal(reason);
            }
            if (_scopeSession.LastCapture is not { } previous)
                return OperationResult<double>.Failure("No waveform captured yet: a scope step that captures must run first.");
            waveform = previous;
        }
        else
        {
            if (!isArmed)
            {
                var armed = await _scopeSession.ArmAsync(config, step.TestStep.TargetDeviceId, log, token);
                if (!armed.IsSuccess)
                {
                    step.ResultDetailLines = log;
                    return armed.IsTimeout
                        ? OperationResult<double>.Timeout(armed.ErrorMessage)
                        : OperationResult<double>.Failure(armed.ErrorMessage);
                }
            }

            _statusService.Progress = 0;
            _statusService.Text = LocalizationService.Instance["StatusLabel_WaitingForScope"];
            _statusService.IsIndeterminate = true;
            _statusService.IsVisible = true;
            OperationResult<ScopeWaveform> acquired;
            try
            {
                acquired = await _scopeSession.AcquireAsync(config, step.TestStep.TargetDeviceId, log, token);
            }
            finally
            {
                _statusService.IsVisible = false;
                _statusService.IsIndeterminate = false;
            }

            if (!acquired.IsSuccess)
            {
                // No trigger is a result of the board: the step shows Timeout, the reason heads its details
                step.ResultDetailLines = acquired.IsTimeout ? [acquired.ErrorMessage, .. log] : log;
                step.IsResultDetailsLogged = !acquired.IsTimeout;
                return acquired.IsTimeout
                    ? OperationResult<double>.Timeout(acquired.ErrorMessage)
                    : OperationResult<double>.Failure(acquired.ErrorMessage);
            }

            waveform = acquired.Value!;
        }

        step.ScopeCapture = waveform;

        var evaluation = ScopeAnalyzer.Evaluate(waveform, config);
        if (evaluation.IsNoSignal)
        {
            // A flat or incomplete signal is a result of the board: the step fails, the reason is in its details
            step.ResultDetailLines = [evaluation.ErrorMessage];
            step.IsResultDetailsLogged = false;
            return OperationResult<double>.NoSignal(evaluation.ErrorMessage);
        }
        if (!evaluation.IsSuccess)
            return OperationResult<double>.Failure(evaluation.ErrorMessage);

        step.ScopeEvaluation = evaluation.Value;
        return OperationResult<double>.Success(evaluation.Value!.Value);
    }
}