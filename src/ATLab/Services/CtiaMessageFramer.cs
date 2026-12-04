using System.Collections.Generic;
using ATLab.Interfaces;

namespace ATLab.Services;

/// <summary>
/// Splits received data into cTIA frames: header 0x55 0xAA, command, control byte, payload size, payload and CRC.
/// A frame that arrives in several pieces is completed first; bytes before a header are dropped.
/// </summary>
public class CtiaMessageFramer : IMessageFramer
{
    private const byte HeaderLow = 0x55;
    private const byte HeaderHigh = 0xAA;
    private const int MinFrameSize = 7;
    private const int PayloadSizeIndex = 5;

    public bool TryExtractMessages(List<byte> buffer, out List<byte[]> messages)
    {
        messages = new List<byte[]>();

        while (true)
        {
            DropUntilHeader(buffer);

            if (buffer.Count < MinFrameSize)
                break;

            var frameLength = MinFrameSize + buffer[PayloadSizeIndex];
            if (buffer.Count < frameLength)
                break;

            messages.Add(buffer.GetRange(0, frameLength).ToArray());
            buffer.RemoveRange(0, frameLength);
        }

        return messages.Count > 0;
    }

    private static void DropUntilHeader(List<byte> buffer)
    {
        var start = 0;
        while (start < buffer.Count)
        {
            if (buffer[start] == HeaderLow && (start + 1 == buffer.Count || buffer[start + 1] == HeaderHigh))
                break;
            start++;
        }

        if (start > 0)
            buffer.RemoveRange(0, start);
    }
}
