using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NationalInstruments.Visa;

namespace ATLab.ViewModels;

/// <summary>
/// Entry of the instrument profile list: none, a profile of the profile folders (by id) or a file anywhere. Source is
/// null for an id that is in neither folder.
/// </summary>
public sealed record InstrumentProfileOption(string? ProfileId, bool IsFile, string Display, InstrumentProfileSource? Source = null)
{
    public bool IsNone => ProfileId == null && !IsFile;
}

/// <summary>Probe attenuation of one oscilloscope channel in the Device Manager.</summary>
public sealed partial class ProbeChannelItem : ObservableObject
{
    private readonly Action _changed;

    public ProbeChannelItem(int channel, double attenuation, Action changed)
    {
        Channel = channel;
        _attenuation = (decimal)attenuation;
        _changed = changed;
    }

    public int Channel { get; }

    public string Label => $"CH{Channel}";

    [ObservableProperty]
    private decimal? _attenuation;

    partial void OnAttenuationChanged(decimal? value) => _changed();
}

/// <summary>
/// Device Manager: adds and removes devices and edits their connection settings (serial, TCP, VISA).
/// </summary>
public partial class DeviceManagerViewModel : ViewModelBase
{
    private readonly ILoggingService _loggingService;
    private readonly ProjectModel _projectModel;
    private readonly IFileDialogService _fileDialogService;
    
    public ObservableCollection<Device> Devices => _projectModel.Devices;

    [ObservableProperty]
    private Device? _selectedDevice;
    
    [ObservableProperty]
    private string? _selectedSerialPort;
    
    [ObservableProperty]
    private string? _selectedVisaResource;
    
    [ObservableProperty]
    private string _framingTimeoutMsString = "100";
    
    [ObservableProperty]
    private string _visaTimeoutMsString = "2000";

    [ObservableProperty]
    private string _tcpTimeoutMsString = "2000";

    public ObservableCollection<string> AvailableSerialPorts { get; } = new();
    public ObservableCollection<string> AvailableVisaResources { get; } = new();

    public List<DeviceType> AvailableDeviceTypes { get; } =
        new(Enum.GetValues<DeviceType>());

    public List<int> AvailableBaudRates { get; } = [110, 300, 600, 1200, 2400, 4800, 9600, 14400, 19200, 28800, 38400, 56000, 57600, 115200, 128000, 230400, 256000, 460800, 500000, 576000, 921600];

    public List<int> AvailableDataBits { get; } =
        new() { 5, 6, 7, 8 };

    public List<Parity> AvailableParities { get; } =
        new(Enum.GetValues<Parity>());

    public List<StopBits> AvailableStopBits { get; } =
        new(Enum.GetValues<StopBits>());

    public List<Handshake> AvailableHandshakes { get; } =
        new(Enum.GetValues<Handshake>());
    
    public List<SerialTerminationMode> AvailableSerialTermination { get; } =
        new(Enum.GetValues<SerialTerminationMode>());
    
    public List<MessageFramingMode> AvailableFramingModes { get; } =
        new(Enum.GetValues<MessageFramingMode>());

    public List<VisaTerminationMode> AvailableVisaTerminations { get; } =
        new(Enum.GetValues<VisaTerminationMode>());

    public List<TcpTerminationMode> AvailableTcpTerminations { get; } =
        new(Enum.GetValues<TcpTerminationMode>());

    public DeviceManagerViewModel(ILoggingService loggingService, ProjectModel projectModel, IFileDialogService fileDialogService)
    {
        _loggingService = loggingService;
        _projectModel = projectModel;
        _fileDialogService = fileDialogService;
    }

    // ----- Instrument profile -----

    /// <summary>None, the profiles of both profile folders and "Profile file"; read again whenever a device is selected.</summary>
    [ObservableProperty]
    private List<InstrumentProfileOption> _instrumentProfileOptions = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInstrumentProfileFile), nameof(IsShippedInstrumentProfile))]
    private InstrumentProfileOption? _selectedInstrumentProfileOption;

    public bool IsInstrumentProfileFile => SelectedInstrumentProfileOption?.IsFile == true;

    /// <summary>A shipped profile the user has not adapted yet: it can be copied into the user's folder.</summary>
    public bool IsShippedInstrumentProfile => SelectedInstrumentProfileOption?.Source == InstrumentProfileSource.Shipped;

    private bool _isLoadingInstrumentProfile;

    // ----- Probe attenuation -----

    /// <summary>One entry per channel when the device has an oscilloscope profile with probe commands.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProbeChannels))]
    private List<ProbeChannelItem> _probeChannels = [];

    public bool HasProbeChannels => ProbeChannels.Count > 0;

    private void LoadProbeChannels()
    {
        ProbeChannels = [];
        if (SelectedDevice is not { } device || !InstrumentProfileService.IsScope(device))
            return;

        var profile = InstrumentProfileService.Resolve<ScopeProfile>(device);
        // Without probe commands the attenuation stays as set on the scope: no fields
        if (profile.IsFailure || profile.Value!.Probe.Count == 0)
            return;

        var channels = Math.Clamp(profile.Value.Channels, 1, 16);
        var items = new List<ProbeChannelItem>();
        for (var channel = 1; channel <= channels; channel++)
            items.Add(new ProbeChannelItem(channel, device.ProbeAttenuationOf(channel), () => StoreProbeChannels(device)));
        ProbeChannels = items;
    }

    /// <summary>Writes the attenuations back as a new list, so the project sees the change. An empty field counts as 1.</summary>
    private void StoreProbeChannels(Device device)
    {
        if (!ReferenceEquals(device, SelectedDevice))
            return;

        var values = ProbeChannels.Select(c => c.Attenuation is > 0 ? (double)c.Attenuation.Value : 1).ToList();
        // Factors beyond the channels the list shows (from a profile with more channels) are kept
        values.AddRange(device.ProbeAttenuation.Skip(values.Count));
        if (!values.SequenceEqual(device.ProbeAttenuation))
            device.ProbeAttenuation = values;
    }

    /// <summary>Lists the profile folders again and selects the device's profile.</summary>
    private void LoadInstrumentProfileOption()
    {
        _isLoadingInstrumentProfile = true;
        try
        {
            var device = SelectedDevice;
            var loc = LocalizationService.Instance;
            var options = new List<InstrumentProfileOption> { new(null, false, loc["InstrumentProfile_None"]) };
            foreach (var entry in InstrumentProfileService.Available())
            {
                var details = new List<string>();
                if (entry.Kind != null)
                    details.Add(loc.GetString($"InstrumentKind_{entry.Kind}"));
                if (entry.Source == InstrumentProfileSource.User)
                    details.Add(loc["InstrumentProfile_Own"]);
                if (entry.Error != null)
                    details.Add(loc["InstrumentProfile_Invalid"]);
                options.Add(new InstrumentProfileOption(entry.Id, false,
                    $"{entry.Name ?? entry.Id} ({string.Join(", ", details)})", entry.Source));
            }

            // A project from another PC can name a profile this PC does not have; it stays selected, marked as missing
            if (device is { InstrumentProfilePath.Length: 0, InstrumentProfile.Length: > 0 }
                && options.All(o => !string.Equals(o.ProfileId, device.InstrumentProfile, StringComparison.OrdinalIgnoreCase)))
                options.Add(new InstrumentProfileOption(device.InstrumentProfile, false,
                    $"{device.InstrumentProfile} ({loc["InstrumentProfile_Missing"]})"));

            options.Add(new InstrumentProfileOption(null, true, loc["InstrumentProfile_File"]));
            InstrumentProfileOptions = options;

            SelectedInstrumentProfileOption = device == null
                ? null
                : device.InstrumentProfilePath.Length > 0
                    ? options.First(o => o.IsFile)
                    : options.FirstOrDefault(o => o.ProfileId != null
                                                  && string.Equals(o.ProfileId, device.InstrumentProfile, StringComparison.OrdinalIgnoreCase))
                      ?? options[0];
        }
        finally
        {
            _isLoadingInstrumentProfile = false;
        }

        LoadProbeChannels();
    }

    partial void OnSelectedInstrumentProfileOptionChanged(InstrumentProfileOption? value)
    {
        if (_isLoadingInstrumentProfile || value == null || SelectedDevice is not { } device)
            return;

        if (value.IsFile)
        {
            device.InstrumentProfile = string.Empty;
            return;
        }

        device.InstrumentProfilePath = string.Empty;
        device.InstrumentProfile = value.ProfileId ?? string.Empty;
        LoadProbeChannels();
    }

    [RelayCommand]
    private async Task SelectInstrumentProfileFile()
    {
        if (SelectedDevice is not { } device)
            return;

        var file = await _fileDialogService.OpenFileAsync(LocalizationService.Instance["ToolTip_SelectInstrumentProfileFile"], ["json"]);
        if (file == null)
            return;

        device.InstrumentProfile = string.Empty;
        device.InstrumentProfilePath = file.Path.LocalPath;
        LoadInstrumentProfileOption();
    }

    /// <summary>
    /// Copies the selected shipped profile into the user's profile folder and shows it there, to be adapted. The
    /// device keeps the id, which now names the user's copy.
    /// </summary>
    [RelayCommand]
    private void AdaptInstrumentProfile()
    {
        if (SelectedInstrumentProfileOption is not { ProfileId: { } id, Source: InstrumentProfileSource.Shipped })
            return;

        try
        {
            var path = InstrumentProfileService.CopyToUserFolder(id);
            LoadInstrumentProfileOption();
            ShowInFileManager(path);
        }
        catch (Exception ex)
        {
            _loggingService.Error($"Failed to copy the instrument profile: {ex.Message}");
        }
    }

    /// <summary>Opens the user's profile folder, where own profiles are added.</summary>
    [RelayCommand]
    private void OpenInstrumentProfileFolder()
    {
        try
        {
            Directory.CreateDirectory(InstrumentProfileService.UserFolder);
            var path = SelectedInstrumentProfileOption is { ProfileId: { } id, Source: InstrumentProfileSource.User }
                ? InstrumentProfileService.PathOf(id)
                : null;
            ShowInFileManager(path ?? InstrumentProfileService.UserFolder);
        }
        catch (Exception ex)
        {
            _loggingService.Error($"Failed to open the instrument profile folder: {ex.Message}");
        }
    }

    /// <summary>Opens a folder, or the folder of a file with the file selected (Windows).</summary>
    private static void ShowInFileManager(string path)
    {
        if (File.Exists(path) && OperatingSystem.IsWindows())
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = File.Exists(path) ? Path.GetDirectoryName(path)! : path,
            UseShellExecute = true
        });
    }
    
    [RelayCommand]
    private void RefreshResources()
    {
        switch (SelectedDevice?.Type)
        {
            case DeviceType.SERIAL: RefreshSerialPorts();
                break;
            case DeviceType.VISA: RefreshVisaResources();
                break;
            case DeviceType.TCP_IP:
                break;
            case null:
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private void RefreshSerialPorts()
    {
        AvailableSerialPorts.Clear();

        foreach (var port in SerialPort.GetPortNames())
            AvailableSerialPorts.Add(port);
    }

    private void RefreshVisaResources()
    {
        AvailableVisaResources.Clear();

        try
        {
            using var rm = new ResourceManager();
            foreach (var res in rm.Find("(USB|GPIB|ASRL|TCPIP)?*"))
                AvailableVisaResources.Add(res);
        }
        catch (Exception ex)
        {
            _loggingService.Error($"An unexpected error occurred while accessing VISA: {ex.Message}");
        }
    }
    
    partial void OnSelectedDeviceChanged(Device? value)
    {
        if (value == null)
            return;
        
        LoadInstrumentProfileOption();
        FramingTimeoutMsString = SelectedDevice?.Configuration.FramingTimeoutMs.ToString(CultureInfo.CurrentCulture) ?? "";
        VisaTimeoutMsString = SelectedDevice?.Configuration.VisaTimeoutMs.ToString(CultureInfo.CurrentCulture) ?? "";
        TcpTimeoutMsString = SelectedDevice?.Configuration.TcpTimeoutMs.ToString(CultureInfo.CurrentCulture) ?? "";
    }

    partial void OnFramingTimeoutMsStringChanged(string? oldValue, string newValue)
    {
        if (oldValue == newValue)
            return;

        if (SelectedDevice == null)
            return;
        
        if (string.IsNullOrWhiteSpace(newValue))
            return;
        
        SelectedDevice.Configuration.FramingTimeoutMs = (int) double.Parse(newValue, CultureInfo.InvariantCulture);
    }

    partial void OnVisaTimeoutMsStringChanged(string? oldValue, string newValue)
    {
        if (oldValue == newValue)
            return;

        if (SelectedDevice == null)
            return;
        
        if (string.IsNullOrWhiteSpace(newValue))
            return;
        
        SelectedDevice.Configuration.VisaTimeoutMs = (int) double.Parse(newValue, CultureInfo.InvariantCulture);
    }

    partial void OnTcpTimeoutMsStringChanged(string? oldValue, string newValue)
    {
        if (oldValue == newValue)
            return;

        if (SelectedDevice == null)
            return;
        
        if (string.IsNullOrWhiteSpace(newValue))
            return;
        
        SelectedDevice.Configuration.TcpTimeoutMs = (int) double.Parse(newValue, CultureInfo.InvariantCulture);
    }

    partial void OnSelectedSerialPortChanged(string? oldValue, string? newValue)
    {
        if (SelectedDevice is null)
            return;

        if (!string.IsNullOrWhiteSpace(newValue))
            SelectedDevice.ResourceString = newValue;
    }

    partial void OnSelectedVisaResourceChanged(string? oldValue, string? newValue)
    {
        if (SelectedDevice is null)
            return;

        if (!string.IsNullOrWhiteSpace(newValue))
            SelectedDevice.ResourceString = newValue;
    }

    [RelayCommand]
    private void AddDevice()
    {
        var newDevice = new Device
        {
            Name = "New Device",
            Type = DeviceType.SERIAL,
            ResourceString = string.Empty,

            Configuration = new DeviceConfiguration()
        };

        Devices.Add(newDevice);
        SelectedDevice = newDevice;
    }

    [RelayCommand]
    private void RemoveDevice()
    {
        if (SelectedDevice is null)
            return;

        Devices.Remove(SelectedDevice);
        SelectedDevice = null;
    }
}