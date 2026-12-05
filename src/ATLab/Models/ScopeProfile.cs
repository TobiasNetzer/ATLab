using System.Collections.Generic;

namespace ATLab.Models;

/// <summary>
/// The commands of an oscilloscope family. ATLab only sets up, arms and reads out the scope; all measurements are
/// calculated from the waveform.
/// </summary>
public sealed class ScopeProfile : InstrumentProfile
{
    /// <summary>Number of analog channels.</summary>
    public int Channels { get; set; } = 4;

    /// <summary>
    /// Sets the probe attenuation of a channel, sent before <see cref="Configure"/> for the measured channel and the
    /// trigger channel. <c>{probe}</c> is the attenuation set in the Device Manager (10 for 10:1), <c>{probeGain}</c>
    /// its inverse (0.1). Empty: the probe attenuation is left as set on the scope.
    /// </summary>
    public List<string> Probe { get; set; } = [];

    /// <summary>Sets up channel, time base and trigger before each capture.</summary>
    public List<string> Configure { get; set; } = [];

    /// <summary>Starts a single acquisition.</summary>
    public List<string> Arm { get; set; } = [];

    /// <summary>Time the scope needs after the arm commands before it can trigger.</summary>
    public int ArmDelayMs { get; set; } = 100;

    /// <summary>How the end of the acquisition is detected.</summary>
    public ScopeProfileComplete Complete { get; set; } = new();

    /// <summary>Stops a running acquisition, e.g. when no trigger came.</summary>
    public List<string> Stop { get; set; } = [];

    public ScopeProfileFetch Fetch { get; set; } = new();
}

/// <summary>
/// The query polled until the acquisition is complete: done when <see cref="Mask"/> bits are set in the numeric answer
/// (e.g. *ESR? after *OPC) or, without a mask, when the answer contains <see cref="Text"/>. With
/// <see cref="Inverted"/>, done when the mask bits are clear (e.g. the run bit of an operation status register).
/// </summary>
public sealed class ScopeProfileComplete
{
    public string Query { get; set; } = "*ESR?";
    public int Mask { get; set; } = 1;
    public string Text { get; set; } = string.Empty;
    public bool Inverted { get; set; }
    public int PollIntervalMs { get; set; } = 50;
}

/// <summary>Reads the waveform: setup commands, the header query with its fields and the binary data query.</summary>
public sealed class ScopeProfileFetch
{
    public List<string> Setup { get; set; } = [];

    public ScopeProfileHeader Header { get; set; } = new();

    /// <summary>Query that answers with an IEEE 488.2 binary block.</summary>
    public string Data { get; set; } = string.Empty;

    /// <summary>float32, int8, uint8, int16 or uint16.</summary>
    public string Format { get; set; } = "float32";

    /// <summary>little or big.</summary>
    public string ByteOrder { get; set; } = "little";

    /// <summary>Timeout of the waveform transfer in ms.</summary>
    public int TimeoutMs { get; set; } = 20000;
}

/// <summary>
/// The header query and which field holds which value (index from 0, -1 = not given). Time:
/// xStart/xStop or xIncrement/xOrigin/xReference. Volts: (raw - yReference) * yIncrement + yOrigin, or with
/// <see cref="YOriginInCounts"/> (raw - yOrigin - yReference) * yIncrement.
/// </summary>
public sealed class ScopeProfileHeader
{
    public string Query { get; set; } = string.Empty;

    /// <summary>Characters that separate the fields of the answer.</summary>
    public string Separators { get; set; } = ",";

    /// <summary>The y origin is given in raw counts instead of volts (Rigol).</summary>
    public bool YOriginInCounts { get; set; }

    public int XStart { get; set; } = -1;
    public int XStop { get; set; } = -1;
    public int XIncrement { get; set; } = -1;
    public int XOrigin { get; set; } = -1;
    public int XReference { get; set; } = -1;
    public int YIncrement { get; set; } = -1;
    public int YOrigin { get; set; } = -1;
    public int YReference { get; set; } = -1;
    public int Points { get; set; } = -1;
    public int ValuesPerSample { get; set; } = -1;
}
