using System.Collections.Generic;
using ATLab.Enums;

namespace ATLab.Models;

/// <summary>What an oscilloscope offers to the step editor, from its profile or its own driver.</summary>
public sealed record ScopeCapabilities(int Channels);

/// <summary>What a multimeter offers to the step editor, from its profile or its own driver.</summary>
public sealed record MultimeterCapabilities(IReadOnlyList<MultimeterFunctionCapability> Functions);

/// <summary>One function of a multimeter with its ranges (base unit) and options.</summary>
public sealed record MultimeterFunctionCapability(
    MultimeterFunction Function,
    bool HasAutoRange,
    IReadOnlyList<double> Ranges,
    IReadOnlyList<MultimeterOptionCapability> Options);

/// <summary>A setting of a function with its values; <see cref="Labels"/> holds display texts of values.</summary>
public sealed record MultimeterOptionCapability(
    string Id,
    string Label,
    string Unit,
    IReadOnlyList<string> Values,
    IReadOnlyDictionary<string, string> Labels,
    string Default);
