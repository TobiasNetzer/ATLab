using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Threading.Tasks;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Services;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ivi.Visa;
using ResourceManager = NationalInstruments.Visa.ResourceManager;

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
    
    // The number fields: an emptied field goes back to the device's value
    [ObservableProperty]
    private decimal? _framingTimeoutMs;

    [ObservableProperty]
    private decimal? _visaTimeoutMs;

    [ObservableProperty]
    private decimal? _tcpTimeoutMs;

    [ObservableProperty]
    private decimal? _tcpPort;

    public ObservableCollection<string> AvailableSerialPorts { get; } = new();
    public ObservableCollection<string> AvailableVisaResources { get; } = new();

    public List<DeviceType> AvailableDeviceTypes { get; } =
        new(Enum.GetValues<DeviceType>());

    public List<int> AvailableBaudRates { get; } = [110, 300, 600, 1200, 2400, 4800, 9600, 14400, 19200, 28800, 38400, 56000, 57600, 115200, 128000, 230400, 256000, 460800, 500000, 576000, 921600];

    public List<int> AvailableDataBits { get; } =
        new() { 5, 6, 7, 8 };

    public List<Parity> AvailableParities { get; } =
        new(Enum.GetValues<Parity>());

    // SerialPort does not support StopBits.None
    public List<StopBits> AvailableStopBits { get; } =
        [StopBits.One, StopBits.OnePointFive, StopBits.Two];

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

        // The previous profile stays in use until a file is chosen
        if (value.IsFile)
            return;

        device.InstrumentProfile = value.ProfileId ?? string.Empty;
        device.InstrumentProfilePath = string.Empty;
    }

    private void SelectedDevicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Device device
            || e.PropertyName is not (nameof(Device.InstrumentProfile) or nameof(Device.InstrumentProfilePath)))
            return;

        // A chosen file replaces the profile of the list
        if (e.PropertyName == nameof(Device.InstrumentProfilePath) && device.InstrumentProfilePath.Length > 0)
            device.InstrumentProfile = string.Empty;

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
    
    /// <summary>Reads the serial ports or VISA resources again, also whenever one of the lists is opened.</summary>
    [RelayCommand]
    private async Task RefreshResources()
    {
        switch (SelectedDevice?.Type)
        {
            case DeviceType.SERIAL:
                ShowResources(AvailableSerialPorts, SerialPort.GetPortNames().Distinct().OrderBy(p => p.Length).ThenBy(p => p));
                break;
            case DeviceType.VISA:
                try
                {
                    // Searching the network can take a while
                    ShowResources(AvailableVisaResources, await Task.Run(FindVisaResources));
                }
                catch (Exception ex)
                {
                    AvailableVisaResources.Clear();
                    _loggingService.Error($"An unexpected error occurred while accessing VISA: {ex.Message}");
                }
                break;
        }
    }

    private static List<string> FindVisaResources()
    {
        using var rm = new ResourceManager();
        try
        {
            return rm.Find("(USB|GPIB|ASRL|TCPIP)?*").ToList();
        }
        catch (NativeVisaException ex) when (ex.ErrorCode == NativeErrorCode.ResourceNotFound)
        {
            // VISA reports an empty search result as an error
            return [];
        }
    }

    private static void ShowResources(ObservableCollection<string> list, IEnumerable<string> found)
    {
        var resources = found.ToList();
        if (resources.SequenceEqual(list))
            return;

        list.Clear();
        foreach (var resource in resources)
            list.Add(resource);
    }

    partial void OnSelectedDeviceChanged(Device? oldValue, Device? newValue)
    {
        if (oldValue != null)
            oldValue.PropertyChanged -= SelectedDevicePropertyChanged;

        if (newValue == null)
            return;

        newValue.PropertyChanged += SelectedDevicePropertyChanged;
        LoadInstrumentProfileOption();
        ShowNumbers();
    }

    private void ShowNumbers()
    {
        if (SelectedDevice?.Configuration is not { } configuration)
            return;

        FramingTimeoutMs = configuration.FramingTimeoutMs;
        VisaTimeoutMs = configuration.VisaTimeoutMs;
        TcpTimeoutMs = configuration.TcpTimeoutMs;
        TcpPort = configuration.TcpPort;
    }

    partial void OnFramingTimeoutMsChanged(decimal? value) => StoreNumber(value, (c, number) => c.FramingTimeoutMs = number);

    partial void OnVisaTimeoutMsChanged(decimal? value) => StoreNumber(value, (c, number) => c.VisaTimeoutMs = number);

    partial void OnTcpTimeoutMsChanged(decimal? value) => StoreNumber(value, (c, number) => c.TcpTimeoutMs = number);

    partial void OnTcpPortChanged(decimal? value) => StoreNumber(value, (c, number) => c.TcpPort = number);

    private void StoreNumber(decimal? value, Action<DeviceConfiguration, int> store)
    {
        if (SelectedDevice is not { } device)
            return;

        if (value is { } number)
            store(device.Configuration, (int)number);
        else
            Dispatcher.UIThread.Post(ShowNumbers); // after the field has written its empty value
    }

    partial void OnSelectedSerialPortChanged(string? value)
    {
        if (UseResource(value))
            Dispatcher.UIThread.Post(() => SelectedSerialPort = null);
    }

    partial void OnSelectedVisaResourceChanged(string? value)
    {
        if (UseResource(value))
            Dispatcher.UIThread.Post(() => SelectedVisaResource = null);
    }

    /// <summary>
    /// Takes over an entry picked from a list. The list is then cleared of its selection, so the same entry can be
    /// picked again, e.g. for another device.
    /// </summary>
    private bool UseResource(string? resource)
    {
        if (string.IsNullOrWhiteSpace(resource))
            return false;

        if (SelectedDevice != null)
            SelectedDevice.ResourceString = resource;
        return true;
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