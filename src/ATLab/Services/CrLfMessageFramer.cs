using System.Collections.Generic;
using ATLab.Interfaces;

namespace ATLab.Services;

/// <summary>Splits received data into messages at CR LF; a lone LF stays part of the message.</summary>
public class CrLfMessageFramer : IMessageFramer
{
    public bool TryExtractMessages(List<byte> buffer, out List<byte[]> messages)
    {
        messages = new List<byte[]>();

        var searchFrom = 1;
        while (searchFrom < buffer.Count)
        {
            var idx = buffer.IndexOf((byte)'\n', searchFrom);
            if (idx < 0)
                break;

            if (buffer[idx - 1] != (byte)'\r')
            {
                searchFrom = idx + 1;
                continue;
            }

            var end = idx + 1;
            messages.Add(buffer.GetRange(0, end).ToArray());
            buffer.RemoveRange(0, end);
            searchFrom = 1;
        }

        return messages.Count > 0;
    }
}
