using System;
using System.Collections.Generic;
using System.Globalization;

namespace ATLab.Helpers;

/// <summary>
/// Evaluates arithmetic and bitwise expressions with C# operator precedence. Used for the {expr:...} blocks in
/// commands, limits, delays and the Expression source.
/// </summary>
public static class ExpressionEvaluator
{
    private enum TokenType { NUMBER, OPERATOR, LEFT_PAREN, RIGHT_PAREN }

    private record Token(TokenType Type, string Value);

    // Operator precedence and associativity follow C#:
    // unary + -  >  * / %  >  + -  >  << >>  >  &  >  ^  >  |
    private const string UnaryMinus = "u-";
    private const string UnaryPlus = "u+";

    private static readonly Dictionary<string, (int prec, bool rightAssoc)> Ops = new()
    {
        { "|",  (1, false) },
        { "^",  (2, false) },
        { "&",  (3, false) },

        { "<<", (4, false) },
        { ">>", (4, false) },

        { "+",  (5, false) },
        { "-",  (5, false) },

        { "*",  (6, false) },
        { "/",  (6, false) },
        { "%",  (6, false) },

        { UnaryMinus, (7, true) },
        { UnaryPlus,  (7, true) },
    };

    /// <summary>Tokenizes the expression, converts it to reverse polish notation and evaluates it.</summary>
    public static double Evaluate(string expr)
    {
        var tokens = Tokenize(expr);
        var rpn = ToRpn(tokens);
        return EvalRpn(rpn);
    }

    private static List<Token> Tokenize(string expr)
    {
        var tokens = new List<Token>();
        var i = 0;

        while (i < expr.Length)
        {
            char c = expr[i];

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }
            
            if (c == '0' && i + 1 < expr.Length &&
                (expr[i + 1] == 'x' || expr[i + 1] == 'X'))
            {
                var start = i;
                i += 2; // skip 0x

                while (i < expr.Length && Uri.IsHexDigit(expr[i]))
                    i++;

                tokens.Add(new Token(TokenType.NUMBER, expr[start..i]));
                continue;
            }

            // number
            if (char.IsDigit(c) || c == '.')
            {
                var start = i;
                while (i < expr.Length && (char.IsDigit(expr[i]) || expr[i] == '.'))
                    i++;

                if (i < expr.Length && (expr[i] == 'e' || expr[i] == 'E'))
                {
                    i++;
                    if (i < expr.Length && (expr[i] == '+' || expr[i] == '-'))
                        i++;

                    while (i < expr.Length && char.IsDigit(expr[i]))
                        i++;
                }

                tokens.Add(new Token(TokenType.NUMBER, expr[start..i]));
                continue;
            }

            switch (c)
            {
                case '(':
                    tokens.Add(new Token(TokenType.LEFT_PAREN, "("));
                    i++;
                    continue;
                case ')':
                    tokens.Add(new Token(TokenType.RIGHT_PAREN, ")"));
                    i++;
                    continue;
            }

            if (i + 1 < expr.Length)
            {
                var two = expr.Substring(i, 2);
                if (Ops.ContainsKey(two))
                {
                    tokens.Add(new Token(TokenType.OPERATOR, two));
                    i += 2;
                    continue;
                }
            }

            var one = c.ToString();

            // A '+' or '-' at the start, after an operator or after '(' is a sign, not a binary operator
            if ((c == '-' || c == '+') && IsUnaryPosition(tokens))
            {
                tokens.Add(new Token(TokenType.OPERATOR, c == '-' ? UnaryMinus : UnaryPlus));
                i++;
                continue;
            }

            if (Ops.ContainsKey(one))
            {
                tokens.Add(new Token(TokenType.OPERATOR, one));
                i++;
                continue;
            }

            throw new FormatException($"Unexpected character '{c}'");
        }

        return tokens;
    }

    private static bool IsUnaryPosition(List<Token> tokens)
    {
        if (tokens.Count == 0)
            return true;

        var previous = tokens[^1].Type;
        return previous is TokenType.OPERATOR or TokenType.LEFT_PAREN;
    }

    private static List<Token> ToRpn(List<Token> tokens)
    {
        var output = new List<Token>();
        var stack = new Stack<Token>();
        var isOperandExpected = true;

        foreach (var t in tokens)
        {
            // Operands and operators must alternate, otherwise "5 3 +" would be calculated too
            var startsOperand = t.Type is TokenType.NUMBER or TokenType.LEFT_PAREN || t.Value is UnaryMinus or UnaryPlus;
            if (startsOperand != isOperandExpected)
                throw new FormatException(isOperandExpected
                    ? $"Invalid expression: missing operand before '{t.Value}'"
                    : $"Invalid expression: missing operator before '{t.Value}'");

            isOperandExpected = t.Type is TokenType.OPERATOR or TokenType.LEFT_PAREN;

            switch (t.Type)
            {
                case TokenType.NUMBER:
                    output.Add(t);
                    break;
                case TokenType.OPERATOR:
                {
                    while (stack.Count > 0 && stack.Peek().Type == TokenType.OPERATOR)
                    {
                        var top = stack.Peek();
                        var (p1, r1) = Ops[t.Value];
                        var (p2, _) = Ops[top.Value];

                        if ((r1 == false && p1 <= p2) || (r1 == true && p1 < p2))
                            output.Add(stack.Pop());
                        else
                            break;
                    }
                    stack.Push(t);
                    break;
                }
                case TokenType.LEFT_PAREN:
                    stack.Push(t);
                    break;
                case TokenType.RIGHT_PAREN:
                {
                    while (stack.Count > 0 && stack.Peek().Type != TokenType.LEFT_PAREN)
                        output.Add(stack.Pop());

                    if (stack.Count == 0)
                        throw new FormatException("Mismatched parentheses");

                    stack.Pop();
                    break;
                }
            }
        }

        if (isOperandExpected)
            throw new FormatException("Invalid expression: missing operand at the end");

        while (stack.Count > 0)
        {
            var t = stack.Pop();
            if (t.Type == TokenType.LEFT_PAREN)
                throw new FormatException("Mismatched parentheses");

            output.Add(t);
        }

        return output;
    }

    private static double EvalRpn(List<Token> rpn)
    {
        var stack = new Stack<double>();

        foreach (var t in rpn)
        {
            if (t.Type == TokenType.NUMBER)
            {

                if (t.Value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    stack.Push(Convert.ToInt64(t.Value, 16));
                }
                else
                {
                    stack.Push(double.Parse(t.Value, CultureInfo.InvariantCulture));
                }

                continue;
            }

            if (t.Value is UnaryMinus or UnaryPlus)
            {
                if (stack.Count < 1)
                    throw new FormatException("Invalid expression: missing operand");

                var operand = stack.Pop();
                stack.Push(t.Value == UnaryMinus ? -operand : operand);
                continue;
            }

            if (stack.Count < 2)
                throw new FormatException($"Invalid expression: missing operand for '{t.Value}'");

            var b = stack.Pop();
            var a = stack.Pop();

            stack.Push(t.Value switch
            {
                "+"  => a + b,
                "-"  => a - b,
                "*"  => a * b,
                "/"  => a / b,
                "%"  => a % b,

                "<<" => ToInteger(a) << ToShift(b),
                ">>" => ToInteger(a) >> ToShift(b),
                "&"  => ToInteger(a) & ToInteger(b),
                "|"  => ToInteger(a) | ToInteger(b),
                "^"  => ToInteger(a) ^ ToInteger(b),

                _ => throw new FormatException($"Unknown operator {t.Value}")
            });
        }

        if (stack.Count != 1)
            throw new FormatException("Invalid expression");

        return stack.Pop();
    }

    /// <summary>
    /// Operand of a bit operation. The rounding error of a calculation is removed before the decimals are cut off:
    /// 0.29*100 is 28.999999999999996, but means 29.
    /// </summary>
    private static long ToInteger(double value)
    {
        if (value != Math.Truncate(value))
            value = NumberHelper.RoundToSignificantDigits(value);

        if (!double.IsFinite(value) || value < long.MinValue || value >= -(double)long.MinValue)
            throw new OverflowException($"{value} is too large for a bit operation");

        return (long)value;
    }

    private static int ToShift(double value) =>
        ToInteger(value) is var shift and >= 0 and <= 63
            ? (int)shift
            : throw new OverflowException($"Cannot shift by {value} bits, only by 0 to 63");
}