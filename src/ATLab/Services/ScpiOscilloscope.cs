using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// An oscilloscope of the Device Manager driven with the commands of its profile, through the connection of the
/// command executor (TCP/IP or VISA, which read binary waveform data).
/// </summary>
public sealed class ScpiOscilloscope : IOscilloscope
{
    private readonly ICommandExecutor _commandExecutor;
    private readonly string _deviceId;
    private readonly ScopeProfile _profile;
    private bool _isReset;

    public ScpiOscilloscope(ICommandExecutor commandExecutor, string deviceId, ScopeProfile profile)
    {
        _commandExecutor = commandExecutor;
        _deviceId = deviceId;
        _profile = profile;
    }

    public ScopeCapabilities Capabilities => new(Math.Clamp(_profile.Channels, 1, 16));

    public Task<OperationResult<bool>> ArmAsync(ScopeStepConfig config, List<string> log, CancellationToken token)
    {
        return _commandExecutor.UseDeviceAsync<bool>(_deviceId, async (device, transport) =>
        {
            var context = CreateContext(device, transport, config, log);
            if (context.IsFailure)
                return OperationResult<bool>.Failure(context.ErrorMessage);
            var (profile, io) = context.Value!;

            // The profile's reset commands, once per run: the scope starts from its defaults, whatever was set on it
            if (!_isReset)
            {
                await io.ResetAsync(profile, token);
                _isReset = true;
            }

            // The probe attenuations before the rest: most scopes rescale volts/div and offset when the attenuation changes
            var setup = ProbeCommands(profile, config, device)
                .Concat(profile.Configure.Select(c => Expand(c, profile, config)))
                .ToList();
            foreach (var command in setup)
                io.Write(command);

            var errors = await io.ReadErrorsAsync(profile.ErrorQuery, profile.QueryTimeoutMs, token);
            if (errors.Count > 0)
                return OperationResult<bool>.Failure(
                    $"The oscilloscope reported errors after the setup, {await io.DescribeErrorsAsync(setup, errors, profile.ErrorQuery, profile.QueryTimeoutMs, token)}");

            foreach (var command in profile.Arm)
                io.Write(Expand(command, profile, config));

            if (profile.ArmDelayMs > 0)
                await Task.Delay(profile.ArmDelayMs, token);

            return OperationResult<bool>.Success(true);
        }, token);
    }

    public Task<OperationResult<ScopeWaveform>> AcquireAsync(ScopeStepConfig config, List<string> log, CancellationToken token)
    {
        return _commandExecutor.UseDeviceAsync<ScopeWaveform>(_deviceId, async (device, transport) =>
        {
            var context = CreateContext(device, transport, config, log);
            if (context.IsFailure)
                return OperationResult<ScopeWaveform>.Failure(context.ErrorMessage);
            var (profile, io) = context.Value!;

            if (!await WaitForCompletionAsync(io, profile, config, log, token))
            {
                foreach (var command in profile.Stop)
                    io.Write(Expand(command, profile, config));
                return OperationResult<ScopeWaveform>.Timeout(string.Format(CultureInfo.InvariantCulture,
                    "No trigger within {0} s.", config.TriggerTimeout));
            }

            var fetchSetup = profile.Fetch.Setup.Select(c => Expand(c, profile, config)).ToList();
            foreach (var command in fetchSetup)
                io.Write(command);

            var errors = await io.ReadErrorsAsync(profile.ErrorQuery, profile.QueryTimeoutMs, token);
            if (errors.Count > 0)
                return OperationResult<ScopeWaveform>.Failure(
                    $"The oscilloscope reported errors before the readout, {await io.DescribeErrorsAsync(fetchSetup, errors, profile.ErrorQuery, profile.QueryTimeoutMs, token)}");

            return await FetchAsync(io, profile, config, log, token);
        }, token);
    }

    private OperationResult<(ScopeProfile Profile, InstrumentIo Io)> CreateContext(
        Device device, ICommunication transport, ScopeStepConfig config, List<string> log)
    {
        if (transport is not IBinaryBlockTransport)
            return OperationResult<(ScopeProfile, InstrumentIo)>.Failure(
                $"Device '{device.Name}': oscilloscopes need a TCP/IP or VISA connection.");

        var channels = Capabilities.Channels;
        if (config.Channel < 1 || config.Channel > channels)
            return OperationResult<(ScopeProfile, InstrumentIo)>.Failure(
                $"Channel {config.Channel} does not exist, the oscilloscope has {channels} channels.");

        if (log.Count == 0)
            log.Add($"Oscilloscope '{device.Name}', profile '{_profile.Name}'");

        return OperationResult<(ScopeProfile, InstrumentIo)>.Success((_profile, new InstrumentIo(transport, log)));
    }

    // ----- Commands -----

    /// <summary>
    /// Replaces the placeholders of a profile command with the step's settings. <c>{-name}</c> negates a number, for
    /// scopes whose offset or position counts the other way.
    /// </summary>
    public static string Expand(string command, ScopeProfile profile, ScopeStepConfig config) =>
        InstrumentCommands.Expand(command, profile.Maps, (name, isNegated) => PlaceholderValue(name, config, isNegated));

    /// <summary>
    /// The profile's probe commands for the measured channel and, if it is another channel, the trigger channel, with
    /// the probe attenuations of the device.
    /// </summary>
    public static IEnumerable<string> ProbeCommands(ScopeProfile profile, ScopeStepConfig config, Device device)
    {
        if (profile.Probe.Count == 0)
            yield break;

        var channels = new List<int> { config.Channel };
        if (TriggerChannel(config.TriggerSource) is { } trigger && trigger != config.Channel)
            channels.Add(trigger);

        foreach (var channel in channels)
        {
            var attenuation = device.ProbeAttenuationOf(channel);
            foreach (var command in profile.Probe)
                yield return InstrumentCommands.Expand(command, profile.Maps, (name, isNegated) =>
                    name.ToLowerInvariant() switch
                    {
                        "channel" when !isNegated => channel.ToString(CultureInfo.InvariantCulture),
                        "probe" when !isNegated => Number(attenuation),
                        "probegain" when !isNegated => Number(1 / attenuation),
                        _ => PlaceholderValue(name, config, isNegated)
                    });
        }
    }

    /// <summary>The channel number of a trigger source, null for the external trigger input.</summary>
    private static int? TriggerChannel(ScopeTriggerSource source)
    {
        var name = source.ToString();
        return name.StartsWith("CH", StringComparison.Ordinal)
               && int.TryParse(name.AsSpan(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var channel)
            ? channel
            : null;
    }

    private static string? PlaceholderValue(string name, ScopeStepConfig config, bool isNegated)
    {
        name = name.ToLowerInvariant();
        if (!isNegated)
            return PlaceholderValue(name, config);

        double? value = name switch
        {
            "verticaloffset" => config.VerticalOffset,
            "timeposition" => config.TimePosition,
            "triggerlevel" => config.TriggerLevel,
            "verticalposition" => VerticalPosition(config),
            _ => null
        };
        return value is { } number ? Number(-number) : null;
    }

    private static string? PlaceholderValue(string name, ScopeStepConfig config) => name switch
    {
        "channel" => config.Channel.ToString(CultureInfo.InvariantCulture),
        "coupling" => config.Coupling.ToString(),
        "verticalscale" => Number(config.VerticalScale),
        "verticaloffset" => Number(config.VerticalOffset),
        "timescale" => Number(config.TimeScale),
        "timeposition" => Number(config.TimePosition),
        "triggersource" => config.TriggerSource.ToString(),
        "triggerslope" => config.TriggerSlope.ToString(),
        "triggermode" => config.TriggerMode.ToString(),
        "triggerlevel" => Number(config.TriggerLevel),
        "verticalposition" => Number(VerticalPosition(config)),
        _ => null
    };

    /// <summary>The offset as position in divisions (trace moved up), for scopes that set position instead of offset.</summary>
    private static double VerticalPosition(ScopeStepConfig config) =>
        config.VerticalScale > 0 ? Math.Round(-config.VerticalOffset / config.VerticalScale, 4) + 0.0 : 0;

    private static string Number(double value) => InstrumentCommands.Number(value);

    private static async Task<bool> WaitForCompletionAsync(InstrumentIo io, ScopeProfile profile, ScopeStepConfig config,
        List<string> log, CancellationToken token)
    {
        var complete = profile.Complete;
        var deadline = Environment.TickCount64 + (long)(Math.Max(0, config.TriggerTimeout) * 1000);
        var polls = 0;

        while (true)
        {
            token.ThrowIfCancellationRequested();
            var answer = await io.QueryAsync(Expand(complete.Query, profile, config), profile.QueryTimeoutMs, token,
                logAnswer: false);
            polls++;

            if (IsComplete(answer, complete))
            {
                log.Add($"> {complete.Query}  < {answer}  (complete after {polls} queries)");
                return true;
            }

            if (Environment.TickCount64 >= deadline)
            {
                log.Add($"> {complete.Query}  < {answer}  (no trigger after {polls} queries)");
                return false;
            }

            await Task.Delay(Math.Max(1, complete.PollIntervalMs), token);
        }
    }

    private static bool IsComplete(string answer, ScopeProfileComplete complete)
    {
        if (complete.Mask != 0)
            return double.TryParse(answer, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
                   ((long)value & complete.Mask) != 0 != complete.Inverted;

        return complete.Text.Length > 0 && answer.Contains(complete.Text, StringComparison.OrdinalIgnoreCase);
    }

    // ----- Waveform -----

    private static async Task<OperationResult<ScopeWaveform>> FetchAsync(InstrumentIo io, ScopeProfile profile,
        ScopeStepConfig config, List<string> log, CancellationToken token)
    {
        var fetch = profile.Fetch;
        var header = fetch.Header;

        string[] fields = [];
        if (!string.IsNullOrWhiteSpace(header.Query))
        {
            var answer = await io.QueryAsync(Expand(header.Query, profile, config), profile.QueryTimeoutMs, token);
            var separators = string.IsNullOrEmpty(header.Separators) ? [','] : header.Separators.ToCharArray();
            fields = answer.Split(separators, StringSplitOptions.TrimEntries);
        }

        double? Field(int index)
        {
            if (index < 0)
                return null;
            if (index >= fields.Length ||
                !double.TryParse(fields[index].Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                throw new FormatException($"Field {index} of the waveform header is missing or not a number.");
            return value;
        }

        var valuesPerSample = Field(header.ValuesPerSample) ?? 1;
        if (valuesPerSample > 1)
            return OperationResult<ScopeWaveform>.Failure(
                $"The oscilloscope sends {valuesPerSample} values per sample (peak detect or envelope); set the channel to sample mode.");

        var dataQuery = Expand(fetch.Data, profile, config);
        var bytes = await io.Block!.QueryBinaryBlockAsync(Encoding.ASCII.GetBytes(dataQuery), fetch.TimeoutMs, token);
        log.Add($"> {dataQuery}  < {bytes.Length} bytes");

        var raw = Decode(bytes, fetch.Format, !string.Equals(fetch.ByteOrder, "big", StringComparison.OrdinalIgnoreCase));

        var points = Field(header.Points);
        var count = points is > 0 ? (int)Math.Min(raw.Length, points.Value) : raw.Length;
        if (count < 2)
            return OperationResult<ScopeWaveform>.Failure("The oscilloscope sent no waveform data.");

        var yIncrement = Field(header.YIncrement) ?? 1;
        var yOrigin = Field(header.YOrigin) ?? 0;
        var yReference = Field(header.YReference) ?? 0;
        var values = new float[count];
        for (var i = 0; i < count; i++)
            values[i] = header.YOriginInCounts
                ? (float)((raw[i] - yOrigin - yReference) * yIncrement)
                : (float)((raw[i] - yReference) * yIncrement + yOrigin);

        double xStart, xIncrement;
        if (Field(header.XIncrement) is { } increment)
        {
            xIncrement = increment;
            xStart = (Field(header.XOrigin) ?? 0) - (Field(header.XReference) ?? 0) * increment;
        }
        else if (Field(header.XStart) is { } start && Field(header.XStop) is { } stop)
        {
            xStart = start;
            xIncrement = (stop - start) / (count - 1);
        }
        else
        {
            return OperationResult<ScopeWaveform>.Failure(
                "The oscilloscope profile gives no time axis (header xIncrement or xStart/xStop).");
        }

        if (!(xIncrement > 0))
            return OperationResult<ScopeWaveform>.Failure("The waveform header has no valid time axis.");

        return OperationResult<ScopeWaveform>.Success(new ScopeWaveform(xStart, xIncrement, values)
        {
            VerticalScale = config.VerticalScale
        });
    }

    public static double[] Decode(byte[] bytes, string format, bool littleEndian)
    {
        switch (format.Trim().ToLowerInvariant())
        {
            case "float32":
            case "real32":
            {
                var values = new double[bytes.Length / 4];
                for (var i = 0; i < values.Length; i++)
                {
                    var span = bytes.AsSpan(i * 4, 4);
                    values[i] = littleEndian ? BinaryPrimitives.ReadSingleLittleEndian(span) : BinaryPrimitives.ReadSingleBigEndian(span);
                }
                return values;
            }
            case "int8":
                return bytes.Select(b => (double)(sbyte)b).ToArray();
            case "uint8":
                return bytes.Select(b => (double)b).ToArray();
            case "int16":
            {
                var values = new double[bytes.Length / 2];
                for (var i = 0; i < values.Length; i++)
                {
                    var span = bytes.AsSpan(i * 2, 2);
                    values[i] = littleEndian ? BinaryPrimitives.ReadInt16LittleEndian(span) : BinaryPrimitives.ReadInt16BigEndian(span);
                }
                return values;
            }
            case "uint16":
            {
                var values = new double[bytes.Length / 2];
                for (var i = 0; i < values.Length; i++)
                {
                    var span = bytes.AsSpan(i * 2, 2);
                    values[i] = littleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(span) : BinaryPrimitives.ReadUInt16BigEndian(span);
                }
                return values;
            }
            default:
                throw new FormatException($"Unknown waveform format '{format}' (float32, int8, uint8, int16, uint16).");
        }
    }
}
