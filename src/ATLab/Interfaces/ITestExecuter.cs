using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Models;
using ATLab.ViewModels;

namespace ATLab.Interfaces;

/// <summary>
/// Runs test sequences: full runs, repeated runs and single steps, including relay handling, pass/fail actions and
/// debug pauses (debug mode, breakpoints, stop on failure).
/// </summary>
public interface ITestExecutor
{
    event Action TestStarted;
    event Action<int, TestStepViewModel> StepStarted;
    event Action<int, TestStepViewModel> StepCompleted;
    event Action StepRepeated;
    event Func<Task> TestCompleted;
    event Action TestCanceled;
    event Action TestRepeated;
    event Action ExecutionError;
    /// <summary>The run waits for Continue or Advance single step (development mode only).</summary>
    event Action<int, TestStepViewModel, DebugPauseReason> Paused;
    event Action Resumed;

    Task StartTestAsync(IReadOnlyList<TestStepViewModel> steps, int index, List<CustomVariable> runtimeVariables);
    Task StartRepeatTestAsync(IReadOnlyList<TestStepViewModel> steps, int startIndex, List<CustomVariable> runtimeVariables);
    Task StartSingleStepTest(TestStepViewModel step, List<CustomVariable> runtimeVariables);
    Task CancelTest();
    public void RequestBreakRepeat();
    public void RequestSingleStepContinue();
    public void RequestContinue();

    /// <summary>
    /// Sets when a run pauses. The caller passes the effective state: everything is off unless debug mode is on in
    /// development mode.
    /// </summary>
    public void SetDebugOptions(bool breakpointsEnabled, bool stopOnFailure);
}