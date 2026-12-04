using System.Threading;
using System.Threading.Tasks;

namespace ATLab.Interfaces;

/// <summary>
/// Transport that can read an IEEE 488.2 definite length block (<c>#&lt;n&gt;&lt;length&gt;&lt;data&gt;</c>), the
/// binary answer of an instrument to a waveform query. TCP and VISA support it, the serial port does not.
/// </summary>
public interface IBinaryBlockTransport
{
    /// <summary>
    /// Sends the command (with the termination of the transport) and returns the data of the block without its
    /// header and the terminator that follows it. The timeout applies to the whole transfer.
    /// </summary>
    Task<byte[]> QueryBinaryBlockAsync(byte[] command, int timeoutMs, CancellationToken token = default);

    /// <summary>
    /// Sends a text command followed by a line feed, unless the transport adds its own termination. SCPI devices
    /// need the terminator to execute the command.
    /// </summary>
    void SendLine(byte[] command);

    /// <summary>Sends a text query like <see cref="SendLine"/> and reads its answer up to the line feed.</summary>
    Task<string> QueryLineAsync(byte[] command, int timeoutMs, CancellationToken token = default);
}
