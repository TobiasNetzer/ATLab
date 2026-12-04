using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>Raw TCP socket transport for LAN instruments (e.g. SCPI port 5025).</summary>
public class TcpService : ICommunication, IBinaryBlockTransport
{
    private TcpClient? _client;
    private NetworkStream? _stream;
    private bool _disposed;
    private bool _connected;
    private readonly byte[] _terminationBytes;
    private readonly int _timeoutMs;

    public string Resource { get; }
    private readonly int _port;
    public bool IsConnected => _connected && _client != null && _client.Connected;

    public TcpService(string ipAddress, int port, int timeoutMs, TcpTerminationMode terminationMode)
    {
        Resource = ipAddress;
        _port = port;
        _timeoutMs = timeoutMs;
        _terminationBytes = terminationMode switch
        {
            TcpTerminationMode.LF => new[] { (byte)'\n' },
            TcpTerminationMode.CR => new[] { (byte)'\r' },
            TcpTerminationMode.CRLF => new[] { (byte)'\r', (byte)'\n' },
            _ => Array.Empty<byte>()
        };
    }

    public async Task<OperationResult> ConnectAsync()
    {
        if (_disposed)
            return OperationResult.Failure("Instance already disposed.");

        if (IsConnected)
            return OperationResult.Success();

        try
        {
            // a connection dropped by the remote side is no longer connected, but still has to be released
            CloseConnection();

            _client = new TcpClient();

            using var cts = new CancellationTokenSource(_timeoutMs);

            var connectTask = _client.ConnectAsync(Resource, _port, cts.Token);

            await connectTask;

            _stream = _client.GetStream();
            _stream.ReadTimeout = _timeoutMs;
            _stream.WriteTimeout = _timeoutMs;

            _connected = true;
            return OperationResult.Success();
        }
        catch (OperationCanceledException)
        {
            _client?.Dispose();
            _client = null;
            return OperationResult.Failure("Connection timed out.");
        }
        catch (Exception ex)
        {
            _client?.Dispose();
            _client = null;
            return OperationResult.Failure($"TCP connection error: {ex.Message}");
        }
    }

    public Task<OperationResult> DisconnectAsync()
    {
        if (_disposed)
            return Task.FromResult(OperationResult.Failure("Instance already disposed."));

        try
        {
            CloseConnection();

            return Task.FromResult(OperationResult.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(OperationResult.Failure($"Disconnect failed: {ex.Message}"));
        }
    }

    public async Task<OperationResult> ReconnectAsync()
    {
        await DisconnectAsync();
        return await ConnectAsync();
    }

    public void SendRaw(byte[] data)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (_disposed) throw new ObjectDisposedException(nameof(TcpService));
        if (!IsConnected || _stream == null) throw new InvalidOperationException("Not connected.");

        if (_terminationBytes.Length > 0)
        {
            var combined = new byte[data.Length + _terminationBytes.Length];
            Buffer.BlockCopy(data, 0, combined, 0, data.Length);
            Buffer.BlockCopy(_terminationBytes, 0, combined, data.Length, _terminationBytes.Length);
            _stream.Write(combined, 0, combined.Length);
        }
        else
        {
            _stream.Write(data, 0, data.Length);
        }
    }

    public async Task<byte[]> SendAsync(byte[] data, int timeoutMs = 1000)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (_disposed) throw new ObjectDisposedException(nameof(TcpService));
        if (!IsConnected || _stream == null) throw new InvalidOperationException("Not connected.");

        DiscardStaleData(_stream);
        SendRaw(data);

        var buffer = new byte[8192];
        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            var read = await _stream.ReadAsync(buffer, 0, buffer.Length, cts.Token);
            var result = new byte[read];
            Buffer.BlockCopy(buffer, 0, result, 0, read);
            return result;
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("Timed out waiting for response from device.");
        }
    }

    public async Task<byte[]> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TcpService));
        if (!IsConnected || _stream == null) throw new InvalidOperationException("Not connected.");

        var buffer = new byte[8192];
        var read = await _stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
        var result = new byte[read];
        Buffer.BlockCopy(buffer, 0, result, 0, read);
        return result;
    }

    public void SendLine(byte[] command)
    {
        // The configured termination is added by SendRaw; without one, SCPI needs the line feed
        SendRaw(_terminationBytes.Length > 0 ? command : [.. command, (byte)'\n']);
    }

    public async Task<string> QueryLineAsync(byte[] command, int timeoutMs, CancellationToken token = default)
    {
        if (command == null) throw new ArgumentNullException(nameof(command));
        if (_disposed) throw new ObjectDisposedException(nameof(TcpService));
        if (!IsConnected || _stream == null) throw new InvalidOperationException("Not connected.");

        var stream = _stream;
        DiscardStaleData(stream);
        SendLine(command);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        cts.CancelAfter(timeoutMs);

        var answer = new System.Collections.Generic.List<byte>();
        var buffer = new byte[4096];
        try
        {
            while (true)
            {
                var read = await stream.ReadAsync(buffer, cts.Token);
                if (read == 0)
                    throw new System.IO.IOException("The connection was closed by the device.");
                for (var i = 0; i < read; i++)
                {
                    if (buffer[i] == (byte)'\n')
                        return System.Text.Encoding.ASCII.GetString(answer.ToArray()).Trim();
                    answer.Add(buffer[i]);
                }
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Timed out waiting for response from device.");
        }
    }

    public async Task<byte[]> QueryBinaryBlockAsync(byte[] command, int timeoutMs, CancellationToken token = default)
    {
        if (command == null) throw new ArgumentNullException(nameof(command));
        if (_disposed) throw new ObjectDisposedException(nameof(TcpService));
        if (!IsConnected || _stream == null) throw new InvalidOperationException("Not connected.");

        var stream = _stream;
        DiscardStaleData(stream);
        SendLine(command);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        cts.CancelAfter(timeoutMs);

        try
        {
            // The header first, it says how many bytes follow
            var buffer = new byte[65536];
            var received = 0;
            int dataOffset;
            long dataLength;
            while (!Helpers.BinaryBlockParser.TryParseHeader(buffer.AsSpan(0, received), out dataOffset, out dataLength))
            {
                if (received == buffer.Length)
                    throw new System.IO.InvalidDataException("Invalid binary block header.");
                var read = await stream.ReadAsync(buffer.AsMemory(received), cts.Token);
                if (read == 0)
                    throw new System.IO.IOException("The connection was closed by the device.");
                received += read;
            }

            if (dataLength > int.MaxValue)
                throw new System.IO.InvalidDataException($"Binary block of {dataLength} bytes is too large.");

            var data = new byte[dataLength];
            var copied = (int)Math.Min(dataLength, received - dataOffset);
            Buffer.BlockCopy(buffer, dataOffset, data, 0, copied);

            while (copied < data.Length)
            {
                var read = await stream.ReadAsync(data.AsMemory(copied), cts.Token);
                if (read == 0)
                    throw new System.IO.IOException("The connection was closed by the device.");
                copied += read;
            }

            // The terminator after the block is dropped before the next query (DiscardStaleData)
            return data;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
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

    private static void DiscardStaleData(NetworkStream stream)
    {
        var buffer = new byte[8192];
        while (stream.DataAvailable)
        {
            if (stream.Read(buffer, 0, buffer.Length) == 0)
                break; // connection closed by the remote side
        }
    }

    private void CloseConnection()
    {
        _connected = false;

        _stream?.Dispose();
        _stream = null;

        _client?.Dispose();
        _client = null;
    }
}