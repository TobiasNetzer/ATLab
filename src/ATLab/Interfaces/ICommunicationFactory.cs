using ATLab.Models;

namespace ATLab.Interfaces;

/// <summary>Creates the transport for a device type with the settings from its device configuration.</summary>
public interface ICommunicationFactory
{
    ICommunication CreateSerial(string portName, DeviceConfiguration config);

    /// <summary>Serial connection to the test hardware, framed by the length of the cTIA frames.</summary>
    ICommunication CreateCtiaSerial(string portName);
    ICommunication CreateVisa(string resource, DeviceConfiguration config);
    ICommunication CreateTcp(string ipAddress, DeviceConfiguration config);
}