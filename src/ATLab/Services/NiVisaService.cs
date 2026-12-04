using System;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;
using Ivi.Visa;
using NationalInstruments.Visa;

namespace ATLab.Services;

/// <summary>Transport through an NI-VISA session (USB, GPIB, LAN instruments). Windows only.</summary>
public class NiVisaService : ICommunication, IBinaryBlockTransport
{
    private ResourceManager? _resourceManager;
    private MessageBasedSession? _session;
    private bool _disposed;
    private bool _connected;

    private readonly int _timeoutMs;
    private readonly VisaTerminationMode _terminationMode;

    public string Resource { get; }
    public bool IsConnected => _connected;

    public NiVisaService(string resource, int timeoutMs, VisaTerminationMode terminationMode)
    {
        Resource = resource ?? throw new ArgumentNullException(nameof(resource));
        _timeoutMs = timeoutMs;
        _terminationMode = terminationMode;
    }

    public Task<OperationResult> ConnectAsync()
    {
        if (_disposed)
            return Task.FromResult(OperationResult.Failure("Instance already disposed."));

        if (_connected)
            return Task.FromResult(OperationResult.Success());

        try
        {
            _resourceManager = new ResourceManager();
            var opened = _resourceManager.Open(Resource);
            if (opened is not MessageBasedSession session)
            {
                opened.Dispose();
                CloseSession();
                return Task.FromResult(OperationResult.Failure($"'{Resource}' is not a message-based VISA resource."));
            }
            _session = session;

            _session.TimeoutMilliseconds = _timeoutMs;

            var termByte = ToTerminationByte(_terminationMode);
            _session.TerminationCharacterEnabled = _terminationMode != VisaTerminationMode.NONE;
            _session.TerminationCharacter = termByte;

            _connected = true;

            return Task.FromResult(OperationResult.Success());
        }
        catch (VisaException ex)
        {
            CloseSession();

            return Task.FromResult(OperationResult.Failure($"VISA error: {ex.Message}"));
        }
        catch (Exception ex)
        {
            CloseSession();

            return Task.FromResult(OperationResult.Failure($"Unexpected error: {ex.Message}"));
        }
    }

    public async Task<OperationResult> ReconnectAsync()
    {
        try
        {
            await DisconnectAsync();
            return await ConnectAsync();
        }
        catch (Exception ex)
        {
            return OperationResult.Failure($"Reconnect failed: {ex.Message}");
        }
    }

    public Task<OperationResult> DisconnectAsync()
    {
        if (_disposed)
            return Task.FromResult(OperationResult.Failure("Instance already disposed."));

        try
        {
            CloseSession();

            return Task.FromResult(OperationResult.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(OperationResult.Failure($"Disconnect failed: {ex.Message}"));
        }
    }

    public void SendRaw(byte[] data)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (_disposed) throw new ObjectDisposedException(nameof(NiVisaService));
        if (_session == null) throw new InvalidOperationException("Not connected.");

        _session.RawIO.Write(WithWriteTermination(data));
    }

    public async Task<byte[]> SendAsync(byte[] data, int timeoutMs = 1000)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (_disposed) throw new ObjectDisposedException(nameof(NiVisaService));
        // capture the session, as a disconnect during the blocking read sets the field to null
        var session = _session ?? throw new InvalidOperationException("Not connected.");

        return await Task.Run(() =>
        {
            session.TimeoutMilliseconds = timeoutMs;
            try
            {
                session.RawIO.Write(WithWriteTermination(data));
                return session.RawIO.Read();
            }
            catch (IOTimeoutException)
            {
                throw new TimeoutException("Timed out waiting for response from device.");
            }
            finally
            {
                session.TimeoutMilliseconds = _timeoutMs;
            }
        });
    }

    public async Task<byte[]> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(NiVisaService));
        var session = _session ?? throw new InvalidOperationException("Not connected.");

        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return session.RawIO.Read();
            }
            catch (IOTimeoutException)
            {
                throw new TimeoutException("Timed out waiting for data from device.");
            }
        }, cancellationToken);
    }

    public void SendLine(byte[] command)
    {
        // SendRaw adds the configured termination; without one, a line feed ends the command also on socket resources
        SendRaw(_terminationMode != VisaTerminationMode.NONE ? command : [.. command, (byte)'\n']);
    }

    public async Task<string> QueryLineAsync(byte[] command, int timeoutMs, CancellationToken token = default)
    {
        if (command == null) throw new ArgumentNullException(nameof(command));
        if (_disposed) throw new ObjectDisposedException(nameof(NiVisaService));
        var session = _session ?? throw new InvalidOperationException("Not connected.");

        return await Task.Run(() =>
        {
            var wasTermEnabled = session.TerminationCharacterEnabled;
            var termChar = session.TerminationCharacter;
            session.TerminationCharacter = (byte)'\n';
            session.TerminationCharacterEnabled = true;
            session.TimeoutMilliseconds = timeoutMs;
            try
            {
                token.ThrowIfCancellationRequested();
                session.RawIO.Write([.. command, (byte)'\n']);
                return System.Text.Encoding.ASCII.GetString(session.RawIO.Read()).Trim();
            }
            catch (IOTimeoutException)
            {
                throw new TimeoutException("Timed out waiting for response from device.");
            }
            finally
            {
                session.TerminationCharacter = termChar;
                session.TerminationCharacterEnabled = wasTermEnabled;
                session.TimeoutMilliseconds = _timeoutMs;
            }
        }, token);
    }

    public async Task<byte[]> QueryBinaryBlockAsync(byte[] command, int timeoutMs, CancellationToken token = default)
    {
        if (command == null) throw new ArgumentNullException(nameof(command));
        if (_disposed) throw new ObjectDisposedException(nameof(NiVisaService));
        var session = _session ?? throw new InvalidOperationException("Not connected.");

        return await Task.Run(() =>
        {
            var deadline = Environment.TickCount64 + timeoutMs;
            var wasTermEnabled = session.TerminationCharacterEnabled;
            // Binary data contains bytes equal to the termination character, the block is read by its length
            session.TerminationCharacterEnabled = false;
            try
            {
                session.RawIO.Write([.. command, (byte)'\n']);

                var header = new byte[64];
                var received = 0;
                var status = ReadStatus.Unknown;
                int dataOffset;
                long dataLength;
                while (!Helpers.BinaryBlockParser.TryParseHeader(header.AsSpan(0, received), out dataOffset, out dataLength))
                {
                    if (received == header.Length || status == ReadStatus.EndReceived)
                        throw new System.IO.InvalidDataException("Invalid binary block header.");
                    // One byte at a time, so no data byte is read into the header buffer by accident
                    status = ReadChunk(session, header, received, 1, deadline, token, out var actual);
                    received += (int)actual;
                }

                if (dataLength > int.MaxValue)
                    throw new System.IO.InvalidDataException($"Binary block of {dataLength} bytes is too large.");

                var data = new byte[dataLength];
                long copied = 0;
                while (copied < data.Length)
                {
                    if (status == ReadStatus.EndReceived)
                        throw new System.IO.InvalidDataException(
                            $"The device ended the binary block after {copied} of {data.Length} bytes.");
                    var chunk = Math.Min(data.Length - copied, 1 << 20);
                    status = ReadChunk(session, data, copied, chunk, deadline, token, out var actual);
                    copied += actual;
                }

                // The terminator that follows the block
                if (status != ReadStatus.EndReceived)
                {
                    try
                    {
                        var rest = new byte[16];
                        ReadChunk(session, rest, 0, rest.Length, Math.Min(deadline, Environment.TickCount64 + 200), token, out _);
                    }
                    catch (TimeoutException)
                    {
                        // nothing followed the block
                    }
                }

                return data;
            }
            finally
            {
                session.TerminationCharacterEnabled = wasTermEnabled;
                session.TimeoutMilliseconds = _timeoutMs;
            }
        }, token);
    }

    private static ReadStatus ReadChunk(MessageBasedSession session, byte[] buffer, long index, long count, long deadline,
        CancellationToken token, out long actual)
    {
        token.ThrowIfCancellationRequested();
        var remaining = deadline - Environment.TickCount64;
        if (remaining <= 0)
            throw new TimeoutException("Timed out while reading binary data from the device.");
        session.TimeoutMilliseconds = (int)Math.Min(remaining, int.MaxValue);

        try
        {
            session.RawIO.Read(buffer, index, count, out actual, out var status);
            return status;
        }
        catch (IOTimeoutException)
        {
            throw new TimeoutException("Timed out while reading binary data from the device.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;

        await DisconnectAsync();
        _disposed = true;
    }

    private void CloseSession()
    {
        _connected = false;

        _session?.Dispose();
        _session = null;

        _resourceManager?.Dispose();
        _resourceManager = null;
    }

    /// <summary>
    /// Adds the configured termination to a raw write, unless the command already ends with it. USB and GPIB end a
    /// message with EOI anyway, socket resources need the termination characters.
    /// </summary>
    private byte[] WithWriteTermination(byte[] data)
    {
        byte[] termination = _terminationMode switch
        {
            VisaTerminationMode.LF => [(byte)'\n'],
            VisaTerminationMode.CR => [(byte)'\r'],
            VisaTerminationMode.CRLF => [(byte)'\r', (byte)'\n'],
            _ => []
        };

        if (termination.Length == 0 || data.AsSpan().EndsWith(termination))
            return data;

        return [.. data, .. termination];
    }

    private static byte ToTerminationByte(VisaTerminationMode mode)
    {
        return mode switch
        {
            VisaTerminationMode.LF   => 10,
            VisaTerminationMode.CR   => 13,
            VisaTerminationMode.CRLF => 10, // VISA uses LF; CR must be written manually
            VisaTerminationMode.NONE => 0,
            _ => 10
        };
    }
}