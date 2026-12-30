using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;
using ATLab.Models;

namespace ATLab.Helpers;

/// <summary>
/// Applies a change of the edited step to the other selected steps. Only what was changed is copied: a step reports a
/// change of nested settings (e.g. one relay) as a change of the whole group, so the group is compared with its state
/// before the change. The steps never share objects.
/// </summary>
public sealed class TestStepChangeCopier
{
    private TestStep? _step;
    private TestStep? _before;

    /// <summary>Remembers the state of the edited step, later changes are compared with it.</summary>
    public void Track(TestStep? step)
    {
        _step = step;
        _before = step?.Clone(preserveId: true);
    }

    /// <summary>Copies the change of a property of the tracked step to the other steps.</summary>
    public void Apply(string propertyName, IEnumerable<TestStep> targets)
    {
        if (_step == null || _before == null)
            return;

        foreach (var target in targets)
            Copy(propertyName, _before, _step, target);

        Track(_step);
    }

    private static void Copy(string propertyName, TestStep before, TestStep now, TestStep target)
    {
        switch (propertyName)
        {
            case nameof(TestStep.Number):
                // The position in the module, not a setting
                break;
            case nameof(TestStep.OnPass):
                CopyChangedValues(before.OnPass, now.OnPass, target.OnPass);
                break;
            case nameof(TestStep.OnFail):
                CopyChangedValues(before.OnFail, now.OnFail, target.OnFail);
                break;
            case nameof(TestStep.Command):
                CopyChangedValues(before.Command, now.Command, target.Command);
                break;
            case nameof(TestStep.InterfaceConfig):
                CopyChangedValues(before.InterfaceConfig, now.InterfaceConfig, target.InterfaceConfig);
                break;
            case nameof(TestStep.ExternalProgram):
                CopyChangedValues(before.ExternalProgram, now.ExternalProgram, target.ExternalProgram);
                break;
            case nameof(TestStep.ResponseMask):
                CopyChangedValues(before.ResponseMask, now.ResponseMask, target.ResponseMask);
                break;
            case nameof(TestStep.MatrixState):
                CopyChangedValues(before.MatrixState, now.MatrixState, target.MatrixState);
                break;
            case nameof(TestStep.LiveStimState):
                CopyChangedRelays(before.LiveStimState, now.LiveStimState, target.LiveStimState);
                break;
            case nameof(TestStep.LiveExtStimState):
                CopyChangedRelays(before.LiveExtStimState, now.LiveExtStimState, target.LiveExtStimState);
                break;
            case nameof(TestStep.BoundaryScan):
                CopyBoundaryScan(before.BoundaryScan, now.BoundaryScan, target.BoundaryScan);
                break;
            case nameof(TestStep.BoundaryScanBus):
                CopyChangedValues(before.BoundaryScanBus, now.BoundaryScanBus, target.BoundaryScanBus);
                break;
            case nameof(TestStep.Scope):
                CopyChangedValues(before.Scope, now.Scope, target.Scope);
                break;
            case nameof(TestStep.Multimeter):
                CopyMultimeter(before.Multimeter, now.Multimeter, target.Multimeter);
                break;
            case nameof(TestStep.ScriptId):
                target.ScriptId = now.ScriptId;
                CopyScriptVariables(before, now, target);
                break;
            case nameof(TestStep.ScriptVariables):
                // The variables belong to the script, a step with another script keeps its own
                if (target.ScriptId == now.ScriptId)
                    CopyScriptVariables(before, now, target);
                break;
            default:
                var property = typeof(TestStep).GetProperty(propertyName);
                if (property is { CanWrite: true })
                    property.SetValue(target, property.GetValue(now));
                break;
        }
    }

    /// <summary>Copies the stored values that differ. Only for values that are never changed in place.</summary>
    private static void CopyChangedValues<T>(T before, T now, T target, params string[] except) where T : class
    {
        foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            // Values that are not stored belong to the last run, e.g. the last response of the mask editor
            if (!property.CanRead || !property.CanWrite || except.Contains(property.Name) ||
                property.GetCustomAttribute<JsonIgnoreAttribute>() is { Condition: JsonIgnoreCondition.Always })
                continue;

            var value = property.GetValue(now);
            if (!Equals(property.GetValue(before), value))
                property.SetValue(target, value);
        }
    }

    private static void CopyChangedRelays(RelayGroup before, RelayGroup now, RelayGroup target)
    {
        foreach (var channel in now.Channels)
        {
            if (before.Channels.FirstOrDefault(c => c.ChannelIndex == channel.ChannelIndex)?.IsEnabled == channel.IsEnabled)
                continue;

            if (target.Channels.FirstOrDefault(c => c.ChannelIndex == channel.ChannelIndex) is { } targetChannel)
                targetChannel.IsEnabled = channel.IsEnabled;
        }
    }

    private static void CopyMultimeter(MultimeterStepConfig before, MultimeterStepConfig now, MultimeterStepConfig target)
    {
        CopyChangedValues(before, now, target, nameof(MultimeterStepConfig.Options));

        foreach (var (id, value) in now.Options)
        {
            if (!before.Options.TryGetValue(id, out var old) || old != value)
                target.SetOption(id, value);
        }
    }

    private static void CopyBoundaryScan(BoundaryScanStepConfig before, BoundaryScanStepConfig now, BoundaryScanStepConfig target)
    {
        CopyChangedValues(before, now, target,
            nameof(BoundaryScanStepConfig.PinActions), nameof(BoundaryScanStepConfig.TestModeDevices));

        foreach (var action in before.PinActions.Where(a => FindPin(now, a) == null))
        {
            if (FindPin(target, action) is { } removed)
                target.PinActions.Remove(removed);
        }

        foreach (var action in now.PinActions.Where(a => FindPin(before, a)?.Action != a.Action))
        {
            if (FindPin(target, action) is { } existing)
                existing.Action = action.Action;
            else
                target.PinActions.Add(new BoundaryScanPinAction(action));
        }

        foreach (var deviceId in before.TestModeDevices.Except(now.TestModeDevices).ToList())
            target.TestModeDevices.Remove(deviceId);

        foreach (var deviceId in now.TestModeDevices.Except(before.TestModeDevices).Except(target.TestModeDevices).ToList())
            target.TestModeDevices.Add(deviceId);
    }

    private static BoundaryScanPinAction? FindPin(BoundaryScanStepConfig config, BoundaryScanPinAction pin) =>
        config.PinActions.FirstOrDefault(a => a.DeviceId == pin.DeviceId && a.Port == pin.Port);

    /// <summary>The target gets the same variables, but keeps its values except for the ones that were changed.</summary>
    private static void CopyScriptVariables(TestStep before, TestStep now, TestStep target)
    {
        foreach (var variable in target.ScriptVariables.Where(t => now.ScriptVariables.All(v => v.Name != t.Name)).ToList())
            target.ScriptVariables.Remove(variable);

        foreach (var variable in now.ScriptVariables)
        {
            if (target.ScriptVariables.FirstOrDefault(v => v.Name == variable.Name) is not { } existing)
                target.ScriptVariables.Add(variable.Clone());
            else if (before.ScriptVariables.FirstOrDefault(v => v.Name == variable.Name) is { } old && old.Value != variable.Value)
                existing.Value = variable.Value;
        }
    }
}
