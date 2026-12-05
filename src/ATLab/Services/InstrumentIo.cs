using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Text commands to an instrument for the profile drivers, with every exchange written to the step's log. TCP/IP and
/// VISA connections end each line with LF themselves; a serial port uses the termination of the device settings.
/// </summary>
public sealed class InstrumentIo
{
    private readonly ICommunication _transport;
    private readonly List<string> _log;

    public InstrumentIo(ICommunication transport, List<string> log)
    {
        _transport = transport;
        _log = log;
    }

    /// <summary>The connection, if it can read IEEE 488.2 binary blocks (TCP/IP and VISA).</summary>
    public IBinaryBlockTransport? Block => _transport as IBinaryBlockTransport;

    public List<string> Log => _log;

    public void Write(string command)
    {
        _log.Add($"> {command}");
        var bytes = Encoding.ASCII.GetBytes(command);
        if (Block is { } block)
            block.SendLine(bytes);
        else
            _transport.SendRaw(bytes);
    }

    /// <summary>
    /// Sends the reset commands of a profile; a command that ends with <c>?</c> is queried, so the reset is finished
    /// (e.g. <c>*OPC?</c>) before the next command goes out.
    /// </summary>
    public async Task ResetAsync(InstrumentProfile profile, CancellationToken token)
    {
        foreach (var command in profile.Reset)
        {
            if (command.TrimEnd().EndsWith('?'))
                await QueryAsync(command, Math.Max(profile.QueryTimeoutMs, profile.ResetTimeoutMs), token);
            else
                Write(command);
        }
    }

    public async Task<string> QueryAsync(string query, int timeoutMs, CancellationToken token, bool logAnswer = true)
    {
        var bytes = Encoding.ASCII.GetBytes(query);
        var answer = Block is { } block
            ? await block.QueryLineAsync(bytes, timeoutMs, token)
            : Encoding.ASCII.GetString(await _transport.SendAsync(bytes, timeoutMs));
        answer = answer.Trim();
        if (logAnswer)
            _log.Add($"> {query}  < {answer}");
        return answer;
    }

    /// <summary>Reads the error queue until it reports no error (number 0); the errors found, empty if none.</summary>
    public async Task<List<string>> ReadErrorsAsync(string errorQuery, int timeoutMs, CancellationToken token)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(errorQuery))
            return errors;

        // A bounded number of reads, a device that never reports "no error" must not hang the step
        for (var i = 0; i < 20; i++)
        {
            var answer = await QueryAsync(errorQuery, timeoutMs, token);
            var code = answer.Split(',')[0].Trim().Trim('"');
            if (int.TryParse(code, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number == 0)
                break;
            errors.Add(answer);
        }

        return errors;
    }

    /// <summary>
    /// After the error queue reported errors for a group of commands: sends the commands again one at a time, each
    /// followed by the error query, and names the rejected ones. Falls back to the errors themselves if no single
    /// command is rejected on its own (the error came from the order of the commands).
    /// </summary>
    public async Task<string> DescribeErrorsAsync(IReadOnlyList<string> commands, List<string> errors, string errorQuery,
        int timeoutMs, CancellationToken token)
    {
        _log.Add("(sending the commands one at a time to find the rejected one)");
        var rejected = new List<string>();
        foreach (var command in commands)
        {
            Write(command);
            var commandErrors = await ReadErrorsAsync(errorQuery, timeoutMs, token);
            if (commandErrors.Count > 0)
                rejected.Add($"'{command}': {string.Join("; ", commandErrors)}");
        }

        return rejected.Count > 0
            ? $"rejected {string.Join(", ", rejected)}"
            : string.Join("; ", errors);
    }
}

/// <summary>Placeholders in profile commands: <c>{name}</c>, <c>{-name}</c> (negated number) and <c>{name|map}</c>.</summary>
public static partial class InstrumentCommands
{
    [GeneratedRegex(@"\{(-?)([A-Za-z]+)(?:\|([A-Za-z0-9_]+))?\}")]
    private static partial Regex PlaceholderRegex();

    /// <summary>
    /// Replaces the placeholders of a command. <paramref name="value"/> gives the text of a placeholder (null if
    /// unknown); its second argument asks for the negated number. A value goes through the map of the same name, or the
    /// map named after '|', if the profile has one.
    /// </summary>
    public static string Expand(string command, Dictionary<string, Dictionary<string, string>> maps,
        Func<string, bool, string?> value)
    {
        return PlaceholderRegex().Replace(command, match =>
        {
            var isNegated = match.Groups[1].Length > 0;
            var name = match.Groups[2].Value;
            var text = value(name, isNegated)
                       ?? throw new InvalidOperationException($"Unknown placeholder '{{{match.Groups[1].Value}{name}}}' in the instrument profile.");

            var mapName = match.Groups[3].Success ? match.Groups[3].Value : name;
            var map = maps.FirstOrDefault(m => string.Equals(m.Key, mapName, StringComparison.OrdinalIgnoreCase)).Value;
            if (map == null)
            {
                if (match.Groups[3].Success)
                    throw new InvalidOperationException($"The instrument profile has no map '{mapName}'.");
                return text;
            }

            var entry = map.FirstOrDefault(e => string.Equals(e.Key, text, StringComparison.OrdinalIgnoreCase));
            return entry.Key != null
                ? entry.Value
                : throw new InvalidOperationException(
                    $"The instrument profile has no value for {name} = {text} (map '{mapName}').");
        });
    }

    public static string Number(double value) => value.ToString("G10", CultureInfo.InvariantCulture);
}
