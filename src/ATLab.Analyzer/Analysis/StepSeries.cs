using System;
using System.Collections.Generic;
using System.Linq;
using ATLab.Results;

namespace ATLab.Analyzer.Analysis;

/// <summary>The result of one step in one run.</summary>
public sealed record StepSample(LoadedRun Run, TestStepResult Result)
{
    public bool IsPassed => Result.Result == TestVerdict.Pass;
    public bool IsMeasured => Result.Status == TestValueStatus.Measured && Result.Value is { } v && double.IsFinite(v);
}

/// <summary>Identifies a step across the runs.</summary>
/// <param name="Project">See <see cref="LoadedRun.ProjectKey"/>.</param>
public readonly record struct StepKey(string Project, string StepId);

/// <summary>
/// All results of one step across the imported runs. Steps are matched by project and by their stable step ID, so renaming
/// or renumbering a step does not split its history. A project saved under another name keeps the step IDs, but usually
/// tests another product, so its steps are kept apart.
/// </summary>
public sealed class StepSeries
{
    private StepSeries(StepKey key, IReadOnlyList<StepSample> samples)
    {
        Key = key;
        Project = samples[^1].Run.ProjectName ?? string.Empty;
        Samples = samples;

        // Name, number and limits as in the newest run, older runs may have used other values
        var latest = samples[^1].Result;
        ModuleId = latest.ModuleId;
        Module = latest.Module;
        Number = latest.Number;
        Name = latest.Name;
        Unit = latest.Unit;
        LowerLimit = latest.LowerLimit;
        UpperLimit = latest.UpperLimit;

        LimitsChanged = samples.Any(s =>
            s.Result.LowerLimit != LowerLimit || s.Result.UpperLimit != UpperLimit || !HasNewestUnit(s));

        Executed = samples.Count;
        Failed = samples.Count(s => !s.IsPassed);
        Measured = samples.Where(s => s.IsMeasured && HasNewestUnit(s)).ToArray();
        Values = Measured.Select(s => s.Result.Value!.Value).ToArray();
        Invalid = samples.Count(s => s.Result.Status is not (TestValueStatus.Measured or TestValueStatus.NoValue));
        Statistics = DescriptiveStatistics.Compute(Values, LowerLimit, UpperLimit);
    }

    // Values in another unit cannot be averaged with the others
    private bool HasNewestUnit(StepSample sample) =>
        ValueFormatter.DisplayUnit(sample.Result.Unit) == ValueFormatter.DisplayUnit(Unit);

    public StepKey Key { get; }
    public string StepId => Key.StepId;
    public string Project { get; }
    public string ModuleId { get; }
    public string Module { get; }
    public int Number { get; }
    public string Name { get; }
    public string Unit { get; }
    public double? LowerLimit { get; }
    public double? UpperLimit { get; }

    /// <summary>True if older runs used other limits or another unit than the newest run.</summary>
    public bool LimitsChanged { get; }

    /// <summary>Samples ordered by the start time of their run.</summary>
    public IReadOnlyList<StepSample> Samples { get; }

    /// <summary>The samples with a value in the unit of the newest run; only these are evaluated.</summary>
    public IReadOnlyList<StepSample> Measured { get; }

    /// <summary>The values of <see cref="Measured"/>.</summary>
    public IReadOnlyList<double> Values { get; }

    public int Executed { get; }
    public int Failed { get; }
    public int Passed => Executed - Failed;
    public double FailRate => Executed == 0 ? 0 : (double)Failed / Executed;

    /// <summary>Samples with Timeout, NACK, Overflow, No signal, Pin mismatch or an unreadable value.</summary>
    public int Invalid { get; }

    public int MeasuredCount => Values.Count;
    public bool HasValues => Values.Count > 0;
    public DescriptiveStatistics? Statistics { get; }

    /// <summary>Groups the step results of the runs by project and step ID.</summary>
    /// <remarks>
    /// Steps are listed in the order of the newest run that contains them, steps that only older runs contain follow.
    /// </remarks>
    public static IReadOnlyList<StepSeries> Build(IEnumerable<LoadedRun> runs)
    {
        var chronological = runs.OrderBy(r => r.StartTime).ToList();
        var samples = new Dictionary<StepKey, List<StepSample>>();
        var order = new Dictionary<StepKey, (int Run, int Position)>();

        for (var runIndex = 0; runIndex < chronological.Count; runIndex++)
        {
            var run = chronological[runIndex];
            var steps = run.File.Steps;

            for (var position = 0; position < steps.Count; position++)
            {
                var step = steps[position];
                var key = new StepKey(run.ProjectKey, step.StepId);
                if (!samples.TryGetValue(key, out var list))
                    samples[key] = list = [];

                list.Add(new StepSample(run, step));

                // Newer runs win, so the order follows the newest run that contains the step
                order[key] = (runIndex, position);
            }
        }

        return samples
            .OrderByDescending(kv => order[kv.Key].Run)
            .ThenBy(kv => order[kv.Key].Position)
            .Select(kv => new StepSeries(kv.Key, kv.Value))
            .ToList();
    }
}