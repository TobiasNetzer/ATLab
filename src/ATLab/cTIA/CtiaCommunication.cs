using System;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.CTIA
{
    /// <summary>
    /// Sends cTIA command frames over the serial connection of the adapter and waits for the matching response.
    /// </summary>
    public class CtiaCommunication: ICtiaCommunication
    {
        private readonly ICommunication _communication;
        private readonly ILoggingService _loggingService;
        private bool _isDisposed;

        // After a timeout the late answer may still arrive; it is waited for and dropped (the next send clears the
        // receive buffer), so it is not taken as the answer to the next command. The protocol has no request ID.
        private bool _isLastTimedOut;
        private const int LateAnswerSettleMs = 100;

        public CtiaCommunication(ICommunication communication, ILoggingService loggingService)
        {
            _communication = communication;
            _loggingService = loggingService;
        }
        
        /// <summary>
        /// Sends a frame and returns the response, or null on timeout. Reconnects once if the port was lost.
        /// </summary>
        public async Task<CtiaCommandFrame?> SendCommandAsync(CtiaCommandFrame frame, int timeoutMs = 1000)
        {
            try
            {
                // This reconnection attempt is not functioning on Linux.
                // It seems to be a problem with the serial port library that doesn't handle the disconnect properly and doesn't update
                // its state to 'disconnected'
                if (!_communication.IsConnected)
                {
                    var reconnectResult = await _communication.ReconnectAsync();
                    if (!reconnectResult.IsSuccess)
                    {
                        _loggingService.Error("Test hardware is no longer connected. Reconnection attempt failed.");
                        return null;
                    }
                }

                if (_isLastTimedOut)
                {
                    _isLastTimedOut = false;
                    await Task.Delay(LateAnswerSettleMs);
                }

                var responseBytes = await _communication.SendAsync(frame.ToByteArray(), timeoutMs);
                return CtiaCommandFrame.Parse(responseBytes);
            }
            catch (TimeoutException)
            {
                _isLastTimedOut = true;
                _loggingService.Error("Timeout during communication with test hardware.");
                return null;
            }
            catch (Exception ex)
            {
                _loggingService.Error($"Unexpected error while sending command to test hardware: {ex.Message}");
                return null;
            }
        }

        /// <summary>Sends a frame without waiting for a response (for frames that ask the adapter not to send one).</summary>
        public void WriteCommand(CtiaCommandFrame frame)
        {
            try
            {
                if (_communication.IsConnected)
                    _communication.SendRaw(frame.ToByteArray());
            }
            catch (Exception ex)
            {
                _loggingService.Error($"Unexpected error while sending command to test hardware: {ex.Message}");
            }
        }

        public async Task<OperationResult> ReconnectAsync()
        {
            return await _communication.ReconnectAsync();
        }

        public async Task<CtiaCommandFrame> ReceiveCommandAsync(CancellationToken cancellationToken = default)
        {
            var receivedData = await _communication.ReceiveAsync(cancellationToken);
            return CtiaCommandFrame.Parse(receivedData);
        }

        public async ValueTask DisposeAsync()
        {
            if (_isDisposed)
                return;

            await _communication.DisposeAsync();
            _isDisposed = true;
        }
    }
}