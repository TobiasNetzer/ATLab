using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using ATLab.Enums;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.Models;

/// <summary>Instrument or other device from the Device Manager, referenced by test steps through its id.</summary>
public partial class Device : ObservableObject
{
    
    public Device()
    {
        Id = Guid.NewGuid().ToString("N");
    }
    
    [JsonConstructor]
    public Device(string id)
    {
        Id = id;
    }
    
    public string Id { get; }
    
    [ObservableProperty]
    private string _name = string.Empty;
    
    [ObservableProperty]
    private bool _isIncludeInReport;
    
    [ObservableProperty]
    private string _identificationQuery = string.Empty;

    [ObservableProperty]
    private string _resourceString = string.Empty;

    [ObservableProperty]
    private DeviceType _type;
    
    [ObservableProperty]
    private DeviceConfiguration _configuration = new();

    /// <summary>
    /// Id of the instrument profile (oscilloscope or multimeter) in the profile folders: the user's folder first, then
    /// the profiles shipped with ATLab. Empty if the device has none or uses a profile file.
    /// </summary>
    [ObservableProperty]
    private string _instrumentProfile = string.Empty;

    /// <summary>Instrument profile file anywhere, e.g. on a network drive; takes precedence over the id.</summary>
    [ObservableProperty]
    private string _instrumentProfilePath = string.Empty;

    /// <summary>
    /// Probe attenuation per oscilloscope channel (index 0 = channel 1), e.g. 10 for a 10:1 probe; a missing entry
    /// counts as 1. Sent with the probe commands of the scope profile, because the profile's reset clears the scope's
    /// own setting.
    /// </summary>
    [ObservableProperty]
    private List<double> _probeAttenuation = [];

    /// <summary>The probe attenuation of a channel (from 1), 1 if not set.</summary>
    public double ProbeAttenuationOf(int channel) =>
        channel >= 1 && channel <= ProbeAttenuation.Count && ProbeAttenuation[channel - 1] > 0
            ? ProbeAttenuation[channel - 1]
            : 1;

    /// <summary>Copy for the project file, with the profile path relative to the project.</summary>
    public Device ForSave(Services.PathService? pathService) => new(Id)
    {
        Name = Name,
        IsIncludeInReport = IsIncludeInReport,
        IdentificationQuery = IdentificationQuery,
        ResourceString = ResourceString,
        Type = Type,
        Configuration = Configuration,
        InstrumentProfile = InstrumentProfile,
        ProbeAttenuation = [..ProbeAttenuation],
        InstrumentProfilePath = pathService != null && InstrumentProfilePath.Length > 0
            ? pathService.ToRelative(InstrumentProfilePath)
            : InstrumentProfilePath
    };

    public void RestoreAfterLoad(Services.PathService pathService)
    {
        if (InstrumentProfilePath.Length > 0)
            InstrumentProfilePath = pathService.ToAbsolute(InstrumentProfilePath);
    }
}