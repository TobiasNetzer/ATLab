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
    
    // {hex:…}, {expr:…}; anything else before the colon, e.g. "key" in JSON, is no block
    private static readonly Regex BlockNameRegex =
        new(@"\G\{\s*([A-Za-z][A-Za-z0-9]*)\s*:", RegexOptions.Compiled);

    // A number without sign, which can be used in a calculation without parentheses
    private static readonly Regex UnsignedNumberRegex =
        new(@"^\s*(0[xX][0-9A-Fa-f]+|[0-9.,]+([eE][+-]?[0-9]+)?)\s*$", RegexOptions.Compiled);

    private static readonly string[] TextEncodings = ["ascii", "upper", "lower", "len", "hex", "bin"];

    /// <summary>
    /// Compiles a command for sending. A variable that does not exist, an unknown block or a calculation without a
    /// result is an error, so a wrong command is never sent.
    /// </summary>
    /// <exception cref="FormatException">The command cannot be compiled.</exception>
    public static byte[] CompileToBytes(string command, IEnumerable<CustomVariable>? vars) =>
        EncodeBlocks(Compile(command, vars, isCommand: true));

    /// <summary>
    /// Compiles a text. Comments show numbers in the culture of the user, and what cannot be resolved stays visible;
    /// commands (e.g. of external programs) get numbers with a decimal point and the errors of
    /// <see cref="CompileToBytes"/>.
    /// </summary>
    public static string CompileToString(string command, IEnumerable<CustomVariable>? vars, bool isCommand = false) =>
        Concat(Compile(command, vars, isCommand));

    /// <summary>Calculates an expression. The result is infinite or NaN after a division by zero.</summary>
    /// <param name="resolved">The expression with the values of the variables, for error messages.</param>
    public static bool TryEvaluate(string expression, IEnumerable<CustomVariable>? vars, out double result, out string resolved)
    {
        resolved = Concat(Compile(expression, vars, isCommand: false, isCalculated: true));
        return TryCalculate(resolved, out result);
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

    private static bool IsNumber(string value) => TryCalculate(value, out _);

    private static bool TryCalculate(string expression, out double result)
    {
        try
        {
            // ',' is always accepted as decimal separator, independent of the culture, as it has no other meaning in
            // expressions
            result = ExpressionEvaluator.Evaluate(expression
                .Replace(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, ".")
                .Replace(',', '.'));
            return true;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        {
            result = 0;
            return false;
        }
    }

    /// <summary>
    /// Inserts script variables, which can themselves refer to other script and runtime variables. In a calculation
    /// each one counts as one value.
    /// </summary>
    public static string InsertScriptVariables(string command, IReadOnlyCollection<CustomVariable> scriptVariables) =>
        InsertScriptVariables(command, scriptVariables, isCalculated: false);

    private static string InsertScriptVariables(string text, IReadOnlyCollection<CustomVariable> variables, bool isCalculated)
    {
        var output = new StringBuilder();

        for (var i = 0; i < text.Length;)
        {
            if (VariableAt(text, i) is { } reference)
            {
                var variable = variables.FirstOrDefault(v => v.Name == reference.Groups[1].Value);
                if (variable == null)
                {
                    output.Append(reference.Value);
                }
                else
                {
                    // Without the variable itself, so two variables that refer to each other do not go on forever
                    var others = variables.Where(v => v != variable).ToList();
                    var value = InsertScriptVariables(variable.Value, others, isCalculated: false);
                    output.Append(isCalculated ? AsOperand(value) : value);
                }

                i += reference.Length;
            }
            else if (BlockAt(text, i) is { } block && IsKnownBlock(block.Name))
            {
                output.Append(text, i, block.ContentStart - i)
                    .Append(InsertScriptVariables(text[block.ContentStart..block.End], variables, IsCalculation(block.Name)))
                    .Append('}');
                i = block.End + 1;
            }
            else
            {
                output.Append(text[i++]);
            }
        }

        return output.ToString();
    }

    /// <summary>
    /// The value of a variable as one operand: "10+5" becomes "(10+5)", so {Sum}*2 is 30. Text stays as it is, e.g. "A"
    /// in 0x{Reg}.
    /// </summary>
    private static string AsOperand(string value)
    {
        if (UnsignedNumberRegex.IsMatch(value) || VariableAt(value, 0)?.Length == value.Length)
            return value;

        return value.Contains('{') || IsNumber(value) ? $"({value})" : value;
    }

    private static Match? VariableAt(string text, int index) =>
        text.Length > index && text[index] == '{' && VarRegex.Match(text, index) is { Success: true } match && match.Index == index
            ? match
            : null;

    /// <summary>The block {name:content} that starts at the index; End is the index of its closing brace.</summary>
    private static (string Name, int ContentStart, int End)? BlockAt(string text, int index)
    {
        if (text[index] != '{' || BlockNameRegex.Match(text, index) is not { Success: true } name)
            return null;

        var depth = 0;
        for (var i = index; i < text.Length; i++)
        {
            if (text[i] == '{')
                depth++;
            else if (text[i] == '}' && --depth == 0)
                return (name.Groups[1].Value.ToLowerInvariant(), index + name.Length, i);
        }

        return null;
    }

    private static bool IsKnownBlock(string name) => TextEncodings.Contains(name) || IsCalculation(name);

    private static bool IsCalculation(string name) => name == "expr" || GetNumericEncoding(name) != null;

    /// <summary>
    /// Resolves variables and blocks from the outside in. In a command everything that cannot be resolved is an error,
    /// in other texts it stays as it is written. Braces that are neither, e.g. in JSON, are normal text.
    /// </summary>
    /// <param name="isCalculated">The text is a calculation: every variable is one operand with a decimal point.</param>
    private static List<Block> Compile(string text, IEnumerable<CustomVariable>? vars, bool isCommand, bool isCalculated = false)
    {
        var blocks = new List<Block>();
        var plain = new StringBuilder();

        for (var i = 0; i < text.Length;)
        {
            if (VariableAt(text, i) is { } reference)
            {
                plain.Append(ResolveVariable(reference, vars, isCommand, isCalculated));
                i += reference.Length;
            }
            else if (BlockAt(text, i) is { } block && (isCommand || IsKnownBlock(block.Name)))
            {
                if (!IsKnownBlock(block.Name))
                    throw new FormatException(
                        $"Unknown block '{{{block.Name}:…}}'. Supported: expr, {string.Join(", ", TextEncodings)}, u8, i8, u16, i16, u32, i32, f32 (with optional be/le suffix).");

                if (plain.Length > 0)
                    blocks.Add(new Block("ascii", plain.ToString()));
                plain.Clear();

                var source = text[i..(block.End + 1)];
                blocks.Add(CompileBlock(block.Name, text[block.ContentStart..block.End], source, vars, isCommand, isCalculated));
                i = block.End + 1;
            }
            else
            {
                plain.Append(text[i++]);
            }
        }

        if (plain.Length > 0)
            blocks.Add(new Block("ascii", plain.ToString()));

        return blocks;
    }

    private static string ResolveVariable(Match reference, IEnumerable<CustomVariable>? vars, bool isCommand, bool isCalculated)
    {
        var name = reference.Groups[1].Value;
        var variable = vars?.FirstOrDefault(v => v.Name == name);

        if (variable == null || isCalculated && string.IsNullOrWhiteSpace(variable.Value))
        {
            return isCommand
                ? throw new FormatException(variable == null ? DescribeMissing(name) : DescribeEmpty(name))
                : reference.Value;
        }

        if (isCalculated)
            return AsOperand(variable.GetCommandValue());

        return isCommand ? variable.GetCommandValue() : variable.Value;
    }

    /// <param name="source">The block as written, shown when it cannot be calculated.</param>
    private static Block CompileBlock(string name, string content, string source, IEnumerable<CustomVariable>? vars,
        bool isCommand, bool isInCalculation)
    {
        var isCalculation = IsCalculation(name);
        var value = Concat(Compile(content, vars, isCommand, isCalculation));

        if (!isCalculation)
        {
            return name switch
            {
                "upper" => new Block("ascii", value.ToUpperInvariant()),
                "lower" => new Block("ascii", value.ToLowerInvariant()),
                "len" => new Block("ascii", value.Length.ToString(CultureInfo.InvariantCulture)),
                _ => new Block(name, value)
            };
        }

        if (!TryCalculate(value, out var number))
        {
            return isCommand
                ? throw new FormatException(
                    $"{{{name}:…}}: '{value.Trim()}' cannot be calculated. {DescribeNonNumericVariable(content, vars)}".TrimEnd())
                : new Block("ascii", source);
        }

        if (isCommand && !double.IsFinite(number))
            throw new FormatException($"{{{name}:…}}: '{value.Trim()}' has no finite result, e.g. because of a division by zero.");

        var culture = isCommand || isInCalculation ? CultureInfo.InvariantCulture : CultureInfo.CurrentCulture;
        var result = number.ToString("G15", culture);
        return new Block(name == "expr" ? "ascii" : name, isInCalculation ? AsOperand(result) : result);
    }

    private static string Concat(List<Block> blocks) => string.Concat(blocks.Select(b => b.Value));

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
                    output.AddRange(EncodeText(block.Value));
                    break;
            }
        }

        return output.ToArray();
    }
    
    private static byte[] EncodeText(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (!rune.IsAscii)
                throw new FormatException(
                    $"The character '{rune}' is not ASCII and cannot be sent as text. Send its bytes with {{hex:…}}.");
        }

        return Encoding.ASCII.GetBytes(text);
    }

    /// <summary>Groups are separated by spaces, "-" or "0x"; each one gives whole bytes, so "1 2" is 01 02.</summary>
    private static byte[] ParseHex(string hex)
    {
        var bytes = new List<byte>();

        foreach (var group in hex.Replace("0x", " ", StringComparison.OrdinalIgnoreCase)
                     .Split([' ', '-', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!group.All(char.IsAsciiHexDigit))
                throw new FormatException($"{{hex:…}}: '{group}' is not hexadecimal.");

            bytes.AddRange(Convert.FromHexString(group.Length % 2 == 0 ? group : "0" + group));
        }

        return bytes.ToArray();
    }

    private static byte[] ParseBinary(string bin)
    {
        bin = bin.Replace(" ", "");

        if (bin.Any(c => c is not ('0' or '1')))
            throw new FormatException($"{{bin:…}}: '{bin}' is not binary.");

        if (bin.Length % 8 != 0)
            bin = bin.PadLeft(((bin.Length / 8) + 1) * 8, '0');

        var bytes = new byte[bin.Length / 8];
        for (var i = 0; i < bytes.Length; i++)
            bytes[i] = Convert.ToByte(bin.Substring(i * 8, 8), 2);

        return bytes;
    }

    /// <summary>Null if the name is no supported number type.</summary>
    private static NumericEncoding? GetNumericEncoding(string encoding)
    {
        var match = NumericEncodingRegex.Match(encoding);
        if (!match.Success)
            return null;

        var type = match.Groups["type"].Value[0];
        var bits = int.TryParse(match.Groups["bits"].Value, CultureInfo.InvariantCulture, out var size) ? size : 0;

        var supported = type == 'f'
            ? bits == 32
            : bits is 8 or 16 or 32;

        if (!supported)
            return null;

        return new NumericEncoding(type, bits, match.Groups["order"].Value != "le");
    }

    private static byte[] EncodeNumber(string value, NumericEncoding numeric, string encoding)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            throw new FormatException($"{{{encoding}:…}}: '{value}' is not a number.");

        var bytes = new byte[numeric.Bits / 8];

        if (numeric.Type == 'f')
        {
            if (!float.IsFinite((float)number))
                throw new FormatException($"{{{encoding}:…}}: {value} is out of range.");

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

    /// <summary>A piece of a compiled command and how it is encoded: as text ("ascii"), hex, bin or a number type.</summary>
    private sealed record Block(string Encoding, string Value);
}