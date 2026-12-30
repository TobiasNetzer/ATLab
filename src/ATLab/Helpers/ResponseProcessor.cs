using ATLab.Models;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ATLab.Enums;
using ATLab.Services;

namespace ATLab.Helpers;

/// <summary>A response could not be processed with the configured mask, e.g. because it is too short.</summary>
public sealed class ResponseProcessingException : Exception
{
    /// <summary>The mask itself is wrong, not the response.</summary>
    public bool IsInvalidMask { get; init; }

    public ResponseProcessingException(string message) : base(message) { }
}

/// <summary>
/// Applies a step's response mask to received bytes: Skip/Length, match rules and the numeric extraction that
/// yields the measured value.
/// </summary>
public static class ResponseProcessor
{
    /// <summary>
    /// Returns the value text of the response. Without mask, or with one that is switched off, the response is used as
    /// ASCII text. The mask keeps the response and its result for the editor's preview.
    /// </summary>
    public static string Process(byte[] input, ResponseMask? mask)
    {
        if (mask == null)
            return Encoding.ASCII.GetString(input);

        mask.RawOriginal = input.ToArray();
        return ProcessOriginal(mask);
    }

    /// <summary>Processes the last response again after the mask was changed, for the editor's preview.</summary>
    public static void UpdatePreview(ResponseMask mask)
    {
        if (mask.RawOriginal == null)
            return;

        try
        {
            ProcessOriginal(mask);
        }
        catch (ResponseProcessingException)
        {
            // shown in the preview as its result
        }
    }

    private static string ProcessOriginal(ResponseMask mask)
    {
        var input = mask.RawOriginal!;
        mask.RawProcessed = mask.IsEnabled ? ApplySkipAndLength(input, mask.Skip, mask.Length) : input;
        UpdateDisplayedData(mask);

        if (!mask.IsEnabled)
        {
            var text = Encoding.ASCII.GetString(input);
            mask.Result = NumberHelper.TryParseDecimal(text, out var number)
                ? number.ToString(CultureInfo.InvariantCulture)
                : "The response is not a number.";
            return text;
        }

        try
        {
            return mask.Result = ApplyMask(input, mask.RawProcessed, mask);
        }
        catch (ResponseProcessingException ex)
        {
            mask.Result = ex.Message;
            throw;
        }
    }

    /// <summary>Shows the last response in the display mode of the mask.</summary>
    public static void UpdateDisplayedData(ResponseMask mask)
    {
        mask.OriginalResponse = FormatPreview(mask.RawOriginal, mask.ResponseDisplayMode);
        mask.ProcessedInput = FormatPreview(mask.RawProcessed, mask.ResponseDisplayMode);
    }

    private static string ApplyMask(byte[] input, byte[] processedInput, ResponseMask mask)
    {
        string resultString;

        var skip = Math.Max(mask.Skip, 0);

        if (mask.Length > 0 && processedInput.Length < mask.Length)
            throw new ResponseProcessingException(
                $"Response too short: expected {mask.Length} bytes after skipping {skip}, " +
                $"but only {processedInput.Length} available ({input.Length} bytes received).");

        if (processedInput.Length == 0)
            throw new ResponseProcessingException(input.Length == 0
                ? "Response is empty."
                : $"Response too short: no data left after skipping {skip} of {input.Length} received bytes.");

        // empty mask: parse the processed data as a number, like a step without a custom mask
        var maskText = string.IsNullOrWhiteSpace(mask.Mask) ? "{float}" : mask.Mask;

        ParsedMask parsed;
        try
        {
            parsed = MaskParser.Parse(maskText);
        }
        catch (FormatException ex)
        {
            throw new ResponseProcessingException($"Invalid mask '{mask.Mask}': {ex.Message}") { IsInvalidMask = true };
        }

        var ascii = Encoding.ASCII.GetString(processedInput);

        var textCursor = 0;
        var byteCursor = 0;

        var matched = true;

        // position right after the match rule preceding the extraction; ASCII decoding maps one byte to one
        // char, so byte positions are also positions in the text
        int? extractionStart = null;

        for (var r = 0; r < parsed.MatchRules.Count; r++)
        {
            var rule = parsed.MatchRules[r];

            matched = rule switch
            {
                TextMatchRule tr => tr.IsMatch(processedInput, ref textCursor),
                ByteSequenceMatchRule br => br.IsMatch(processedInput, ref byteCursor),
                _ => true
            };

            if (!matched)
                break;

            if (r == parsed.ExtractionAfterRule)
                extractionStart = rule is TextMatchRule ? textCursor : byteCursor;
        }

        if (!matched)
        {
            resultString = "0";
        }
        else if (parsed.NumericExtraction != null)
        {
            var spec = parsed.NumericExtraction;
            var isBinary = spec.Type is NumericExtractionType.BYTE or NumericExtractionType.FLOAT32;
            var shownData = isBinary
                ? FormatPreview(processedInput, ResponseDisplayMode.HEX)
                : FormatPreview(Encoding.ASCII.GetBytes(ascii.Trim()), ResponseDisplayMode.ASCII);

            double? result;

            if (extractionStart is { } start)
            {
                // extraction after a match rule: binary types read the bytes following the match,
                // text types read the number token following the match
                var remaining = processedInput[start..];
                result = ExtractNumeric(remaining, isBinary ? "" : ReadNumberToken(ascii[start..], spec.Type), spec);

                if (result == null)
                    throw new ResponseProcessingException(
                        $"Numeric extraction {spec} failed after the match at position {start} of processed data '{shownData}' ({processedInput.Length} bytes).");
            }
            else
            {
                result = ExtractNumeric(processedInput, ascii, spec)
                         ?? throw new ResponseProcessingException(
                             $"Numeric extraction {spec} failed on processed data '{shownData}' ({processedInput.Length} bytes).");
            }

            resultString = result.Value.ToString(CultureInfo.InvariantCulture);
        }
        else if (parsed.MatchRules.Count == 0)
        {
            resultString = "0";
        }
        else
        {
            resultString = "1";
        }

        return resultString;
    }

    private const int PreviewLength = 1000;

    /// <summary>The start of the data, long responses would take up the whole panel.</summary>
    private static string FormatPreview(byte[]? data, ResponseDisplayMode mode)
    {
        if (data == null || data.Length <= PreviewLength)
            return Format(data, mode);

        return Format(data[..PreviewLength], mode)
               + string.Format(LocalizationService.Instance["Text_ResponsePreviewTruncated"], PreviewLength, data.Length);
    }

    /// <summary>
    /// The data as text. Line endings are made visible, they often decide whether a mask matches.
    /// </summary>
    public static string Format(byte[]? data, ResponseDisplayMode mode)
    {
        if (data == null)
            return string.Empty;

        return mode switch
        {
            ResponseDisplayMode.ASCII => Encoding.ASCII.GetString(data)
                .Replace("\r", "\\r")
                .Replace("\n", "\\n")
                .Replace("\t", "\\t"),
            ResponseDisplayMode.HEX   => BitConverter.ToString(data).Replace("-", " "),
            _ => throw new NotSupportedException()
        };
    }

    private static byte[] ApplySkipAndLength(byte[] input, int skip, int length)
    {
        var processed = input;

        if (skip > 0)
        {
            processed = skip < processed.Length
                ? processed.Skip(skip).ToArray()
                : Array.Empty<byte>();
        }

        if (length > 0 && length < processed.Length)
        {
            processed = processed.Take(length).ToArray();
        }

        return processed;
    }

    private static double? ExtractNumeric(byte[] input, string ascii, NumericExtractionSpec spec)
    {
        switch (spec.Type)
        {
            case NumericExtractionType.BYTE:
            {
                if (input.Length < spec.ByteCount)
                    return null;

                var raw = ReadUnsigned(input, spec.ByteCount, spec.Endian);

                if (!spec.Signed)
                    return raw;

                // sign-extend from N bytes to 64 bit
                var bits = spec.ByteCount * 8;
                if (bits < 64 && (raw & (1UL << (bits - 1))) != 0)
                    raw |= ulong.MaxValue << bits;

                return (long)raw;
            }

            case NumericExtractionType.FLOAT32:
            {
                if (input.Length < 4)
                    return null;

                var f = spec.Endian == Endianness.BIG
                    ? BinaryPrimitives.ReadSingleBigEndian(input)
                    : BinaryPrimitives.ReadSingleLittleEndian(input);

                if (!float.IsFinite(f))
                    return null;

                // via the shortest round-trip string, so 3.3f gives 3.3 instead of 3.299999952316284
                return double.Parse(f.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            }

            case NumericExtractionType.HEX_ASCII:
            {
                var digits = ascii.Trim();
                if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    digits = digits[2..];

                if (ulong.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex))
                    return hex;

                return null;
            }

            case NumericExtractionType.BIN_ASCII:
            {
                var digits = ascii.Trim();
                if (digits.Length == 0)
                    return null;

                try
                {
                    return Convert.ToUInt64(digits, 2);
                }
                catch
                {
                    return null;
                }
            }

            case NumericExtractionType.DEC_ASCII:
            {
                if (ascii.Length == 0)
                    return null;

                if (long.TryParse(ascii, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dec))
                    return dec;

                return null;
            }
            case NumericExtractionType.FLOAT_ASCII:
            {
                if (ascii.Length == 0)
                    return null;

                // accepts ',' as decimal separator, like results without a custom mask
                if (NumberHelper.TryParseDecimal(ascii, out var f))
                    return f;

                return null;
            }
            default:
                throw new NotSupportedException($"Numeric extraction {spec} is not supported.");
        }
    }

    // Another separator and digit right after the number means only a part of it was read: "1,234.5" is not 1.234
    private static readonly Regex FloatToken = new(@"^\s*((?>[+-]?(?:\d+(?:[.,]\d*)?|[.,]\d+)(?:[eE][+-]?\d+)?))(?![.,]?\d)", RegexOptions.Compiled);
    private static readonly Regex DecToken = new(@"^\s*((?>[+-]?\d+))(?![.,]\d)", RegexOptions.Compiled);

    // A letter or digit right after the number means it is none: "FAIL" is not 0xFA, "1029" is not binary 10
    private static readonly Regex HexToken = new(@"^\s*(?:0[xX])?([0-9A-Fa-f]+)(?![0-9A-Za-z])", RegexOptions.Compiled);
    private static readonly Regex BinToken = new(@"^\s*([01]+)(?![0-9A-Za-z])", RegexOptions.Compiled);
    
    private static string ReadNumberToken(string text, NumericExtractionType type)
    {
        var regex = type switch
        {
            NumericExtractionType.FLOAT_ASCII => FloatToken,
            NumericExtractionType.DEC_ASCII => DecToken,
            NumericExtractionType.HEX_ASCII => HexToken,
            NumericExtractionType.BIN_ASCII => BinToken,
            _ => throw new NotSupportedException($"{type} is not a text extraction.")
        };

        var match = regex.Match(text);
        return match.Success ? match.Groups[1].Value : "";
    }

    private static ulong ReadUnsigned(byte[] input, int byteCount, Endianness endian)
    {
        ulong raw = 0;
        for (var b = 0; b < byteCount; b++)
        {
            var index = endian == Endianness.BIG ? b : byteCount - 1 - b;
            raw = (raw << 8) | input[index];
        }

        return raw;
    }
}

#region Mask parsing and rules

/// <summary>Number formats a mask can extract, text based or raw binary.</summary>
internal enum NumericExtractionType
{
    BYTE,
    HEX_ASCII,
    BIN_ASCII,
    DEC_ASCII,
    FLOAT_ASCII,
    FLOAT32
}

/// <summary>Byte order of a binary extraction.</summary>
internal enum Endianness
{
    BIG,
    LITTLE
}

/// <summary>A parsed numeric extraction of a mask, e.g. {byte:2,le,signed}.</summary>
internal sealed class NumericExtractionSpec
{
    public NumericExtractionType Type { get; }
    public int ByteCount { get; }
    public Endianness Endian { get; }
    public bool Signed { get; }

    private string EndianSuffix => Endian == Endianness.BIG ? "be" : "le";

    public NumericExtractionSpec(NumericExtractionType type, int byteCount = 0, Endianness endian = Endianness.BIG,
        bool signed = false)
    {
        Type = type;
        ByteCount = byteCount;
        Endian = endian;
        Signed = signed;
    }

    public override string ToString() => Type switch
    {
        NumericExtractionType.BYTE => $"{{byte:{ByteCount},{EndianSuffix}{(Signed ? ",signed" : "")}}}",
        NumericExtractionType.FLOAT32 => $"{{f32:{EndianSuffix}}}",
        NumericExtractionType.HEX_ASCII => "{hex}",
        NumericExtractionType.BIN_ASCII => "{bin}",
        NumericExtractionType.DEC_ASCII => "{dec}",
        NumericExtractionType.FLOAT_ASCII => "{float}",
        _ => Type.ToString()
    };
}

/// <summary>A rule that must match at the current position of the response.</summary>
internal interface IMatchRule { }

/// <summary>
/// Mask rule that requires a text after the previous text rule, e.g. "U1=". Compares bytes: characters outside ASCII
/// such as ° and µ are found in UTF-8 and in Latin-1 responses.
/// </summary>
internal sealed class TextMatchRule : IMatchRule
{
    private readonly List<byte[]> _encodings;

    public TextMatchRule(string text)
    {
        _encodings = [Encoding.UTF8.GetBytes(text)];

        // The same bytes for plain ASCII text
        if (text.Any(c => c > 0x7F) && text.All(c => c <= 0xFF))
            _encodings.Add(Encoding.Latin1.GetBytes(text));
    }

    public bool IsMatch(byte[] input, ref int cursor)
    {
        var end = -1;
        var first = int.MaxValue;

        foreach (var bytes in _encodings)
        {
            var index = input.AsSpan(cursor).IndexOf(bytes);
            if (index < 0 || index >= first)
                continue;

            first = index;
            end = cursor + index + bytes.Length;
        }

        if (end < 0)
            return false;

        cursor = end;
        return true;
    }
}

/// <summary>Mask rule that requires a byte sequence after the previous byte rule.</summary>
internal sealed class ByteSequenceMatchRule : IMatchRule
{
    private readonly byte[] _sequence;

    public ByteSequenceMatchRule(byte[] sequence)
    {
        _sequence = sequence;
    }

    public bool IsMatch(byte[] input, ref int cursor)
    {
        var index = input.AsSpan(cursor).IndexOf(_sequence);
        if (index < 0)
            return false;

        cursor += index + _sequence.Length;
        return true;
    }
}

/// <summary>Match rules and numeric extraction of a mask, as produced by MaskParser.</summary>
internal sealed class ParsedMask
{
    public List<IMatchRule> MatchRules { get; } = new();
    public NumericExtractionSpec? NumericExtraction { get; set; }
    
    public int ExtractionAfterRule { get; set; } = -1;
}

/// <summary>
/// Parses the mask syntax of the response processing. Anything it does not understand is an error: a rule that is
/// skipped silently could let a wrong response pass.
/// </summary>
internal static class MaskParser
{
    public static ParsedMask Parse(string pattern)
    {
        var result = new ParsedMask();
        var i = 0;

        while (i < pattern.Length)
        {
            SkipWhitespace(pattern, ref i);
            if (i >= pattern.Length)
                break;

            var c = pattern[i];

            switch (c)
            {
                case '"':
                {
                    var literal = ParseQuotedString(pattern, ref i);
                    result.MatchRules.Add(new TextMatchRule(literal));
                    break;
                }
                case '0' when i + 1 < pattern.Length && (pattern[i + 1] == 'x' || pattern[i + 1] == 'X'):
                {
                    var bytes = ParseHexBytes(pattern, ref i);
                    result.MatchRules.Add(new ByteSequenceMatchRule(bytes));
                    break;
                }
                case '{':
                {
                    var spec = ParseNumericExtraction(pattern, ref i);
                    if (result.NumericExtraction != null)
                        throw new FormatException("only one numeric extraction is allowed");

                    result.NumericExtraction = spec;
                    result.ExtractionAfterRule = result.MatchRules.Count - 1;
                    break;
                }
                default:
                {
                    var start = i;
                    while (i < pattern.Length && !char.IsWhiteSpace(pattern[i]))
                        i++;
                    throw new FormatException(
                        $"unexpected '{pattern[start..i]}', texts need quotes (\"OK\") and bytes 0x without spaces (0xAA55)");
                }
            }
        }

        return result;
    }

    private static void SkipWhitespace(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i]))
            i++;
    }

    private static string ParseQuotedString(string s, ref int i)
    {
        i++;
        var literal = new StringBuilder();

        while (i < s.Length && s[i] != '"')
        {
            if (s[i] != '\\')
            {
                literal.Append(s[i++]);
                continue;
            }

            if (i + 1 >= s.Length)
                throw new FormatException("closing quote is missing");

            literal.Append(s[i + 1] switch
            {
                'r' => '\r',
                'n' => '\n',
                't' => '\t',
                '"' => '"',
                '\\' => '\\',
                _ => throw new FormatException($"unknown '\\{s[i + 1]}', a backslash is written as '\\\\'")
            });
            i += 2;
        }

        if (i >= s.Length)
            throw new FormatException("closing quote is missing");

        i++;

        return literal.Length > 0 ? literal.ToString() : throw new FormatException("text between the quotes is empty");
    }

    private static byte[] ParseHexBytes(string s, ref int i)
    {
        i += 2;

        var start = i;
        while (i < s.Length && IsHexChar(s[i]))
            i++;

        var hex = s.Substring(start, i - start);

        if (hex.Length == 0)
            throw new FormatException("hexadecimal digits are missing after 0x");

        if (hex.Length % 2 != 0)
            throw new FormatException($"'0x{hex}' has an odd number of digits, every byte needs two");

        var bytes = new byte[hex.Length / 2];

        for (var b = 0; b < bytes.Length; b++)
        {
            bytes[b] = byte.Parse(hex.AsSpan(b * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        return bytes;
    }

    private static bool IsHexChar(char c)
    {
        return (c >= '0' && c <= '9')
               || (c >= 'a' && c <= 'f')
               || (c >= 'A' && c <= 'F');
    }

    private static NumericExtractionSpec ParseNumericExtraction(string s, ref int i)
    {
        i++;
        var start = i;

        while (i < s.Length && s[i] != '}')
            i++;

        if (i >= s.Length)
            throw new FormatException("closing brace is missing");

        var content = s.Substring(start, i - start);
        i++;

        // {name} or {name:option,option,…}
        var colon = content.IndexOf(':');
        var name = (colon < 0 ? content : content[..colon]).Trim().ToLowerInvariant();
        var options = colon < 0
            ? Array.Empty<string>()
            : content[(colon + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (colon >= 0 && name is ("hex" or "bin" or "dec" or "float"))
            throw new FormatException($"'{name}' has no options");

        switch (name)
        {
            case "hex": return new NumericExtractionSpec(NumericExtractionType.HEX_ASCII);
            case "bin": return new NumericExtractionSpec(NumericExtractionType.BIN_ASCII);
            case "dec": return new NumericExtractionSpec(NumericExtractionType.DEC_ASCII);
            case "float": return new NumericExtractionSpec(NumericExtractionType.FLOAT_ASCII);

            case "byte":
            {
                if (options.Length == 0
                    || !int.TryParse(options[0], NumberStyles.None, CultureInfo.InvariantCulture, out var byteCount)
                    || byteCount is < 1 or > 8)
                    throw new FormatException("byte count must be between 1 and 8");

                var (endian, signed) = ParseBinaryOptions(options.Skip(1), allowSigned: true);
                return new NumericExtractionSpec(NumericExtractionType.BYTE, byteCount, endian, signed);
            }

            case "f32":
            {
                var (endian, _) = ParseBinaryOptions(options, allowSigned: false);
                return new NumericExtractionSpec(NumericExtractionType.FLOAT32, 4, endian);
            }

            default:
                throw new FormatException($"unknown numeric extraction '{name}'");
        }
    }

    private static (Endianness Endian, bool Signed) ParseBinaryOptions(IEnumerable<string> options, bool allowSigned)
    {
        var endian = Endianness.BIG;
        var signed = false;

        foreach (var option in options)
        {
            switch (option.ToLowerInvariant())
            {
                case "be":
                    endian = Endianness.BIG;
                    break;
                case "le":
                    endian = Endianness.LITTLE;
                    break;
                case "signed" when allowSigned:
                    signed = true;
                    break;
                default:
                    throw new FormatException($"unknown option '{option}'");
            }
        }

        return (endian, signed);
    }
}

#endregion