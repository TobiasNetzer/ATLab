using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>Creates serial, TCP and VISA transports.</summary>
public class CommunicationFactory : ICommunicationFactory
{
    public ICommunication CreateSerial(string portName, DeviceConfiguration config)
        => new SerialPortService(
            portName,
            config.BaudRate,
            config.DataBits,
            config.Parity,
            config.StopBits,
            config.Handshake,
            config.FramingMode,
            config.FramingTimeoutMs,
            config.SerialTerminationMode);

    public ICommunication CreateCtiaSerial(string portName)
    {
        var config = new DeviceConfiguration();
        return new SerialPortService(
            portName,
            config.BaudRate,
            config.DataBits,
            config.Parity,
            config.StopBits,
            config.Handshake,
            new CtiaMessageFramer());
    }

    public ICommunication CreateVisa(string resourceString, DeviceConfiguration config)
        => new NiVisaService(
            resourceString,
            config.VisaTimeoutMs,
            config.VisaTerminationMode);

    public ICommunication CreateTcp(string ipAddress, DeviceConfiguration config)
        => new TcpService(
            ipAddress,
            config.TcpPort,
            config.TcpTimeoutMs,
            config.TcpTerminationMode);
}