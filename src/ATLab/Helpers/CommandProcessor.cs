using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ATLab.Models;

namespace ATLab.Helpers;

/// <summary>
/// Turns command texts into bytes or strings: resolves {Variable} references, evaluates {expr:...} blocks and
/// applies encodings such as {hex:...} or {u16be:...}.
/// </summary>
public static class CommandProcessor
{
    private static readonly Regex VarRegex =
        new(@"\{\s*([A-Za-z0-9_.]+)\s*\}", RegexOptions.Compiled);

    // {u16be:…}, {i8:…}, {f32le:…}: number as raw binary, multi-byte without suffix = big-endian
    private static readonly Regex NumericEncodingRegex =
        new(@"^(?<type>[uif])(?<bits>\d+)(?<order>be|le)?$", RegexOptions.Compiled);
    
    /// <summary>Compiles a command for sending: variables first, then expressions, then encodings.</summary>
    public static byte[] CompileToBytes(string command, IEnumerable<CustomVariable>? vars)
    {
        var blocks = CompileInternal(command, vars, isCommand: true);
        return EncodeBlocks(blocks);
    }

    /// <summary>
    /// Compiles a text: comments show measured numbers in the culture of the user, commands (e.g. of external
    /// programs) get them with a decimal point.
    /// </summary>
    public static string CompileToString(string command, IEnumerable<CustomVariable>? vars, bool isCommand = false)
    {
        var blocks = CompileInternal(command, vars, isCommand);
        return string.Concat(blocks.Select(b => b.Value));
    }

    public static string EvaluateExpression(string expression, IEnumerable<CustomVariable>? vars)
    {
        if (string.IsNullOrWhiteSpace(expression)) return "0";
        
        var blocks = new List<Block> { new(BlockType.ENCODED, expression, "expr") };

        ResolveVariables(blocks, vars);
        EvaluateInlineExpression(blocks);

        return blocks[0].Value;
    }
    
    /// <summary>
    /// Explains why an expression did not give a number: names the first variable it uses that does not exist, is
    /// empty or holds text, e.g. a step result like NACK or Timeout. Null if all variables are numbers.
    /// </summary>
    public static string? DescribeNonNumericVariable(string expression, IEnumerable<CustomVariable>? vars)
    {
        foreach (Match match in VarRegex.Matches(expression))
        {
            var variable = vars?.FirstOrDefault(v => v.Name == match.Groups[1].Value);
            if (variable == null)
                return DescribeMissing(match.Groups[1].Value);
            if (string.IsNullOrWhiteSpace(variable.Value))
                return DescribeEmpty(variable.Name);
            if (IsNumber(variable.Value))
                continue;

            return $"Variable '{variable.Name}' holds '{variable.Value}', which is not a number.";
        }

        return null;
    }

    public static bool UsesVariable(string text, string name) =>
        VarRegex.Matches(text).Any(m => m.Groups[1].Value == name);

    /// <summary>Names the first variable a text uses that does not exist; null if all of them do.</summary>
    public static string? DescribeMissingVariable(string text, IEnumerable<CustomVariable> vars,
        params string[] otherNames)
    {
        var names = vars.Select(v => v.Name).Concat(otherNames).ToHashSet();
        var missing = VarRegex.Matches(text).Select(m => m.Groups[1].Value).FirstOrDefault(name => !names.Contains(name));
        return missing == null ? null : DescribeMissing(missing);
    }

    public static string DescribeMissing(string name) => $"Variable '{name}' does not exist.";

    private static string DescribeEmpty(string name) => $"Variable '{name}' is empty, which is not a number.";

    private static bool IsNumber(string value)
    {
        try
        {
            ExpressionEvaluator.Evaluate(value.Replace(',', '.'));
            return true;
        }
        catch
        {
            return false;
        }
    }
    
    private static List<Block> CompileInternal(string command, IEnumerable<CustomVariable>? vars, bool isCommand)
    {
        var blocks = Tokenize(command);
        
        ResolveVariables(blocks, vars, isCommand);
        
        EvaluateInlineExpression(blocks);
        
        ApplyFormatting(blocks);

        return blocks;
    }
    
    private static List<Block> Tokenize(string input)
    {
        var blocks = new List<Block>();
        var i = 0;

        while (i < input.Length)
        {
            // A quotation mark without a second one is normal text, e.g. 5" for inches
            if (input[i] == '"' && input.IndexOf('"', i + 1) is var end and >= 0)
            {
                var text = input.Substring(i, end - i + 1);
                blocks.Add(new Block(BlockType.ASCII, text, "ascii"));
                i = end + 1;
            }
            else if (input[i] == '{')
            {
                var close = -1;
                var depth = 0;
                for (var j = i; j < input.Length; j++)
                {
                    if (input[j] == '{') depth++;
                    else if (input[j] == '}')
                    {
                        depth--;
                        if (depth != 0)
                            continue;
                        
                        close = j;
                        break;
                    }
                }

                if (close < 0)
                {
                    blocks.Add(new Block(BlockType.ASCII, input[i].ToString(), "ascii"));
                    i++;
                    continue;
                }

                var inner = input.Substring(i + 1, close - i - 1);
                var parts = inner.Split(':', 2);

                if (parts.Length == 2)
                {
                    // {enc:content} (enc can be hex/bin/ascii/upper/lower/len/expr or a numeric type like u16be)
                    blocks.Add(new Block(BlockType.ENCODED, parts[1].Trim(), parts[0].Trim().ToLowerInvariant()));
                }
                else
                {
                    // {Var} → preserve braces so VarRegex can match
                    var name = parts[0].Trim();
                    blocks.Add(new Block(BlockType.ENCODED, "{" + name + "}", "ascii"));
                }

                i = close + 1;
            }
            else
            {
                blocks.Add(new Block(BlockType.ASCII, input[i].ToString(), "ascii"));
                i++;
            }
        }

        return blocks;
    }
    
    /// <summary>
    /// Replaces the variable references. A variable that does not exist, or an empty one in a calculation, is an
    /// error in a command; elsewhere the reference stays as text, which is no number.
    /// </summary>
    private static void ResolveVariables(List<Block> blocks, IEnumerable<CustomVariable>? vars, bool isCommand = false)
    {
        foreach (var block in blocks)
        {
            var isCalculated = IsCalculated(block);
            block.Value = VarRegex.Replace(block.Value, m =>
            {
                var name = m.Groups[1].Value;
                var variable = vars?.FirstOrDefault(v => v.Name == name);

                if (variable != null && !(isCalculated && string.IsNullOrWhiteSpace(variable.Value)))
                    return isCommand ? variable.GetCommandValue() : variable.Value;

                if (isCommand)
                    throw new FormatException(variable == null ? DescribeMissing(name) : DescribeEmpty(name));

                return m.Value;
            });
        }
    }

    private static bool IsCalculated(Block block) =>
        block.Encoding == "expr" || GetNumericEncoding(block.Encoding) != null;

    private static void EvaluateInlineExpression(List<Block> blocks)
    {
        foreach (var block in blocks)
        {
            if (!IsCalculated(block))
                continue;

            var expr = block.Value;

            try
            {
                // Normalize decimal separator to dot for internal math evaluation. ',' is always
                // accepted, independent of the culture, as it has no other meaning in expressions
                expr = expr
                    .Replace(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, ".")
                    .Replace(',', '.');

                var result = ExpressionEvaluator.Evaluate(expr);
                block.Value = result.ToString("G15", CultureInfo.InvariantCulture);
            }
            catch
            {
                // if math fails, keep original block value
            }
        }
    }

    private static void ApplyFormatting(List<Block> blocks)
    {
        foreach (var block in blocks)
        {
            if (block.Type != BlockType.ENCODED)
                continue;

            var v = block.Value;

            block.Value = block.Encoding switch
            {
                "ascii"  => v,
                "upper"  => v.ToUpperInvariant(),
                "lower"  => v.ToLowerInvariant(),
                "len"    => v.Length.ToString(CultureInfo.InvariantCulture),
                _        => v
            };
        }
    }
    
    private static byte[] EncodeBlocks(List<Block> blocks)
    {
        var output = new List<byte>();

        foreach (var block in blocks)
        {
            switch (block.Encoding)
            {
                case "hex":
                    output.AddRange(ParseHex(block.Value));
                    break;

                case "bin":
                    output.AddRange(ParseBinary(block.Value));
                    break;

                case var encoding when GetNumericEncoding(encoding) is { } numeric:
                    output.AddRange(EncodeNumber(block.Value, numeric, encoding));
                    break;

                default:
                    output.AddRange(Encoding.ASCII.GetBytes(block.Value));
                    break;
            }
        }

        return output.ToArray();
    }
    
    private static byte[] ParseHex(string hex)
    {
        hex = hex.Replace("0x", "", StringComparison.OrdinalIgnoreCase)
                 .Replace(" ", "")
                 .Replace("-", "");

        if (hex.Length % 2 != 0)
            hex = "0" + hex;

        var bytes = new byte[hex.Length / 2];
        for (var i = 0; i < bytes.Length; i++)
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);

        return bytes;
    }

    private static byte[] ParseBinary(string bin)
    {
        bin = bin.Replace(" ", "");

        if (bin.Length % 8 != 0)
            bin = bin.PadLeft(((bin.Length / 8) + 1) * 8, '0');

        var bytes = new byte[bin.Length / 8];
        for (var i = 0; i < bytes.Length; i++)
            bytes[i] = Convert.ToByte(bin.Substring(i * 8, 8), 2);

        return bytes;
    }

    private static NumericEncoding? GetNumericEncoding(string encoding)
    {
        var match = NumericEncodingRegex.Match(encoding);
        if (!match.Success)
            return null;

        var type = match.Groups["type"].Value[0];
        var bits = int.Parse(match.Groups["bits"].Value, CultureInfo.InvariantCulture);

        var supported = type == 'f'
            ? bits == 32
            : bits is 8 or 16 or 32;

        if (!supported)
            throw new FormatException(
                $"Unknown encoding '{encoding}'. Supported: u8, i8, u16, i16, u32, i32, f32 (with optional be/le suffix).");

        return new NumericEncoding(type, bits, match.Groups["order"].Value != "le");
    }

    private static byte[] EncodeNumber(string value, NumericEncoding numeric, string encoding)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            throw new FormatException($"{{{encoding}:…}}: '{value}' is not a number.");

        var bytes = new byte[numeric.Bits / 8];

        if (numeric.Type == 'f')
        {
            if (numeric.BigEndian)
                BinaryPrimitives.WriteSingleBigEndian(bytes, (float)number);
            else
                BinaryPrimitives.WriteSingleLittleEndian(bytes, (float)number);

            return bytes;
        }

        var rounded = Math.Round(number, MidpointRounding.AwayFromZero);
        var min = numeric.Type == 'i' ? -Math.Pow(2, numeric.Bits - 1) : 0;
        var max = numeric.Type == 'i' ? Math.Pow(2, numeric.Bits - 1) - 1 : Math.Pow(2, numeric.Bits) - 1;

        if (!double.IsFinite(rounded) || rounded < min || rounded > max)
            throw new FormatException(
                $"{{{encoding}:…}}: {value} is out of range ({min.ToString(CultureInfo.InvariantCulture)} … {max.ToString(CultureInfo.InvariantCulture)}).");

        // two's complement for negative values
        var raw = (ulong)(long)rounded;

        for (var b = 0; b < bytes.Length; b++)
        {
            var shift = 8 * (numeric.BigEndian ? bytes.Length - 1 - b : b);
            bytes[b] = (byte)(raw >> shift);
        }

        return bytes;
    }

    private sealed record NumericEncoding(char Type, int Bits, bool BigEndian);

    private enum BlockType { ASCII, ENCODED }

    private sealed class Block
    {
        public BlockType Type { get; }
        public string Encoding { get; }
        public string Value { get; set; }

        public Block(BlockType type, string value, string encoding)
        {
            Type = type;
            Value = value;
            Encoding = encoding;
        }
    }
}