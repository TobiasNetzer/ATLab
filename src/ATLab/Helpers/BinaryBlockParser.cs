using System;
using System.IO;

namespace ATLab.Helpers;

/// <summary>
/// Reads the header of an IEEE 488.2 definite length block: '#', one digit n, then n digits with the number of data
/// bytes. Leading whitespace (a terminator left over from an earlier answer) is skipped.
/// </summary>
public static class BinaryBlockParser
{
    /// <summary>
    /// Finds the header in the bytes received so far. Returns false while the header is not complete; otherwise the
    /// offset of the first data byte and the number of data bytes.
    /// </summary>
    public static bool TryParseHeader(ReadOnlySpan<byte> received, out int dataOffset, out long dataLength)
    {
        dataOffset = 0;
        dataLength = 0;

        var start = 0;
        while (start < received.Length && received[start] is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t')
            start++;

        if (start >= received.Length)
            return false;

        if (received[start] != (byte)'#')
            throw new InvalidDataException(
                $"The device did not answer with a binary block (starts with '{Describe(received[start..])}').");

        if (start + 1 >= received.Length)
            return false;

        var digitsChar = received[start + 1];
        if (digitsChar is < (byte)'0' or > (byte)'9')
            throw new InvalidDataException("Invalid binary block header.");

        var digits = digitsChar - '0';
        if (digits == 0)
            throw new InvalidDataException("Binary blocks of indefinite length are not supported.");

        if (start + 2 + digits > received.Length)
            return false;

        long length = 0;
        for (var i = 0; i < digits; i++)
        {
            var c = received[start + 2 + i];
            if (c is < (byte)'0' or > (byte)'9')
                throw new InvalidDataException("Invalid binary block header.");
            length = length * 10 + (c - '0');
        }

        dataOffset = start + 2 + digits;
        dataLength = length;
        return true;
    }

    private static string Describe(ReadOnlySpan<byte> bytes)
    {
        var count = Math.Min(bytes.Length, 40);
        var text = System.Text.Encoding.ASCII.GetString(bytes[..count]).Trim();
        return count < bytes.Length ? text + "…" : text;
    }
}
