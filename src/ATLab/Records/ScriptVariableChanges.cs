using System.Collections.Generic;

namespace ATLab.Records;

/// <summary>Variables of a script that were renamed (old name to new name) or removed since it was last saved.</summary>
public sealed record ScriptVariableChanges(IReadOnlyDictionary<string, string> Renamed, IReadOnlySet<string> Removed);
