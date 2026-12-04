using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Serial port transport with configurable framing. Used for instruments and for the Test Interface Adapter.
/// </summary>
public class SerialPortService : ICommunication
{
    private readonly SerialPort _port;
    private readonly object _lock = new();
    private TaskCompletionSource<byte[]>? _pendingTcs;
    private readonly Queue<byte[]> _incomingQueue = new();
    private readonly IMessageFramer _framer;
    private readonly List<byte> _rxBuffer = new();
    private readonly byte[] _terminationBytes;


    private bool _disposed;

    public string Resource => _port.PortName;
    public bool IsConnected => _port.IsOpen;

    public SerialPortService(
        string portName,
        int baudRate,
        int dataBits,
        Parity parity,
        StopBits stopBits,
        Handshake handshake,
        MessageFramingMode framingMode,
        int framingTimeoutMs = 100,
        SerialTerminationMode terminationMode = SerialTerminationMode.NONE)
        : this(portName, baudRate, dataBits, parity, stopBits, handshake, terminationMode,
            self => framingMode switch
            {
                MessageFramingMode.LF_TERMINATED => new LfMessageFramer(),
                MessageFramingMode.CHUNK => new ChunkMessageFramer(),
                MessageFramingMode.CR_LF_TERMINATED => new CrLfMessageFramer(),
                MessageFramingMode.TIMEOUT_BASED => new TimeoutMessageFramer(framingTimeoutMs, self._rxBuffer, self._lock, self.ProcessTimeoutMessage),
                _ => new ChunkMessageFramer()
            })
    {
    }

    /// <summary>Serial port with a framer of its own, e.g. for the binary frames of the cTIA protocol.</summary>
    public SerialPortService(
        string portName,
        int baudRate,
        int dataBits,
        Parity parity,
        StopBits stopBits,
        Handshake handshake,
        IMessageFramer framer,
        SerialTerminationMode terminationMode = SerialTerminationMode.NONE)
        : this(portName, baudRate, dataBits, parity, stopBits, handshake, terminationMode, _ => framer)
    {
    }

    private SerialPortService(
        string portName,
        int baudRate,
        int dataBits,
        Parity parity,
        StopBits stopBits,
        Handshake handshake,
        SerialTerminationMode terminationMode,
        Func<SerialPortService, IMessageFramer> createFramer)
    {
        _terminationBytes = terminationMode switch
        {
            SerialTerminationMode.LF => new[] { (byte)'\n' },
            SerialTerminationMode.CR => new[] { (byte)'\r' },
            SerialTerminationMode.CRLF => new[] { (byte)'\r', (byte)'\n' },
            _ => Array.Empty<byte>()
        };

        _framer = createFramer(this);

        _port = new SerialPort(portName, baudRate, parity, dataBits, stopBits)
        {
            Handshake = handshake,
            ReadTimeout = 1000,
            WriteTimeout = 1000
        };

        _port.DataReceived += SerialPort_DataReceived;
    }

    public Task<OperationResult> ConnectAsync()
    {
        if (_port.IsOpen)
            return Task.FromResult(OperationResult.Success());

        try
        {
            _port.Open();
            return Task.FromResult(OperationResult.Success());
        }
        catch (UnauthorizedAccessException ex)
        {
            return Task.FromResult(OperationResult.Failure($"Access denied: {ex.Message}"));
        }
        catch (IOException ex)
        {
            return Task.FromResult(OperationResult.Failure($"I/O error: {ex.Message}"));
        }
        catch (ArgumentException ex)
        {
            return Task.FromResult(OperationResult.Failure($"Invalid argument: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(OperationResult.Failure($"Unexpected error: {ex.Message}"));
        }
    }
    
    public Task<OperationResult> DisconnectAsync()
    {
        try
        {
            lock (_lock)
            {
                // Cancel pending receive
                if (_pendingTcs != null && !_pendingTcs.Task.IsCompleted)
                {
                    _pendingTcs.TrySetCanceled();
                    _pendingTcs = null;
                }

                _incomingQueue.Clear();
                _rxBuffer.Clear();

                if (_port.IsOpen)
                    _port.Close();
            }

            return Task.FromResult(OperationResult.Success());
        }
        catch (IOException ex)
        {
            return Task.FromResult(OperationResult.Failure(
                $"I/O error while disconnecting: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(OperationResult.Failure(
                $"Unexpected error while disconnecting: {ex.Message}"));
        }
    }

    public async Task<OperationResult> ReconnectAsync()
    {
        try
        {
            var disconnectResult = await DisconnectAsync();
            if (!disconnectResult.IsSuccess)
                return disconnectResult;

            await Task.Delay(100);
            
            return await ConnectAsync();
        }
        catch (Exception ex)
        {
            return OperationResult.Failure($"Reconnect failed: {ex.Message}");
        }
    }

    private void ProcessTimeoutMessage()
    {
        lock (_lock)
        {
            if (_rxBuffer.Count == 0) return;

            var msg = _rxBuffer.ToArray();
            _rxBuffer.Clear();

            if (_pendingTcs != null)
            {
                _pendingTcs.TrySetResult(msg);
                _pendingTcs = null;
            }
            else
            {
                _incomingQueue.Enqueue(msg);
            }
        }
    }

    private void SerialPort_DataReceived(object? sender, SerialDataReceivedEventArgs e)
    {
        try
        {
            var bytesToRead = _port.BytesToRead;
            if (bytesToRead <= 0) return;

            var buffer = new byte[bytesToRead];
            var read = _port.Read(buffer, 0, bytesToRead);
            if (read <= 0) return;

            lock (_lock)
            {
                _rxBuffer.AddRange(buffer);

                if (!_framer.TryExtractMessages(_rxBuffer, out var messages))
                    return;
                
                foreach (var msg in messages)
                {
                    if (_pendingTcs != null)
                    {
                        _pendingTcs.TrySetResult(msg);
                        _pendingTcs = null;
                    }
                    else
                    {
                        _incomingQueue.Enqueue(msg);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // A waiting request gets the error at once instead of running into its timeout
            lock (_lock)
            {
                if (_pendingTcs != null)
                {
                    _pendingTcs.TrySetException(new IOException($"Receive error on {_port.PortName}: {ex.Message}", ex));
                    _pendingTcs = null;
                }
            }
        }
    }


    public void SendRaw(byte[] data)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));

        if (_terminationBytes.Length > 0)
        {
            var combined = new byte[data.Length + _terminationBytes.Length];
            Buffer.BlockCopy(data, 0, combined, 0, data.Length);
            Buffer.BlockCopy(_terminationBytes, 0, combined, data.Length, _terminationBytes.Length);
            _port.Write(combined, 0, combined.Length);
        }
        else
        {
            _port.Write(data, 0, data.Length);
        }
    }

    public async Task<byte[]> SendAsync(byte[] data, int timeoutMs = 1000)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));

        var dataToSend = data;
        if (_terminationBytes.Length > 0)
        {
            dataToSend = new byte[data.Length + _terminationBytes.Length];
            Buffer.BlockCopy(data, 0, dataToSend, 0, data.Length);
            Buffer.BlockCopy(_terminationBytes, 0, dataToSend, data.Length, _terminationBytes.Length);
        }

        Task<byte[]> waitTask;
        lock (_lock)
        {
            if (_pendingTcs != null)
                throw new InvalidOperationException("Another request is already pending.");

            // discard late answers to earlier (timed out) requests, so they are not taken as the answer to this one
            _incomingQueue.Clear();
            _rxBuffer.Clear();

            _pendingTcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            waitTask = _pendingTcs.Task;
        }

        try
        {
            _port.Write(dataToSend, 0, dataToSend.Length);

            using var cts = new CancellationTokenSource(timeoutMs);
            var completed = await Task.WhenAny(waitTask, Task.Delay(Timeout.Infinite, cts.Token));
            if (completed == waitTask)
            {
                return await waitTask;
            }
            else
            {
                lock (_lock) { _pendingTcs = null; }
                throw new TimeoutException($"Timed out waiting for response from device ({_port.PortName}).");
            }
        }
        finally
        {
            lock (_lock)
            {
                if (_pendingTcs != null && !_pendingTcs.Task.IsCompleted)
                {
                    _pendingTcs.TrySetException(new TimeoutException("SendAsync aborted."));
                    _pendingTcs = null;
                }
            }
        }
    }

    public Task<byte[]> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (_incomingQueue.Count > 0)
            {
                return Task.FromResult(_incomingQueue.Dequeue());
            }

            if (_pendingTcs != null)
                throw new InvalidOperationException("A request is already pending.");

            var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pendingTcs = tcs;

            // only cancel this receive, not a request that became pending later
            var registration = cancellationToken.Register(() =>
            {
                lock (_lock)
                {
                    if (_pendingTcs == tcs)
                        _pendingTcs = null;
                }

                tcs.TrySetCanceled();
            });

            // remove the registration once the receive is done, so they don't pile up on long-lived tokens
            tcs.Task.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default);

            return tcs.Task;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;

        await DisconnectAsync();
        _disposed = true;

        _port.DataReceived -= SerialPort_DataReceived;
        if (_framer is IDisposable disposableFramer) disposableFramer.Dispose();
        _port.Dispose();
    }
}