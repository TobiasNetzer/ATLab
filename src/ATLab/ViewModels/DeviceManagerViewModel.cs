using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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

/// <summary>Entry of the instrument profile list: none, a built-in profile or a file of the user.</summary>
public sealed record InstrumentProfileOption(string? BuiltInId, bool IsFile, string Display)
{
    public bool IsNone => BuiltInId == null && !IsFile;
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

        InstrumentProfileOptions =
        [
            new InstrumentProfileOption(null, false, LocalizationService.Instance["InstrumentProfile_None"]),
            .. InstrumentProfileService.BuiltIn.Select(p => new InstrumentProfileOption(p.Id, false,
                $"{p.Name} ({LocalizationService.Instance.GetString($"InstrumentKind_{p.Kind}")})")),
            new InstrumentProfileOption(null, true, LocalizationService.Instance["InstrumentProfile_File"])
        ];
    }

    // ----- Instrument profile -----

    public List<InstrumentProfileOption> InstrumentProfileOptions { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInstrumentProfileFile), nameof(IsBuiltInInstrumentProfile))]
    private InstrumentProfileOption? _selectedInstrumentProfileOption;

    public bool IsInstrumentProfileFile => SelectedInstrumentProfileOption?.IsFile == true;

    public bool IsBuiltInInstrumentProfile => SelectedInstrumentProfileOption?.BuiltInId != null;

    private bool _isLoadingInstrumentProfile;

    private void LoadInstrumentProfileOption()
    {
        _isLoadingInstrumentProfile = true;
        try
        {
            var device = SelectedDevice;
            SelectedInstrumentProfileOption = device == null
                ? null
                : device.InstrumentProfilePath.Length > 0
                    ? InstrumentProfileOptions.First(o => o.IsFile)
                    : InstrumentProfileOptions.FirstOrDefault(o => o.BuiltInId == device.InstrumentProfile && o.BuiltInId != null)
                      ?? InstrumentProfileOptions[0];
        }
        finally
        {
            _isLoadingInstrumentProfile = false;
        }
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
        device.InstrumentProfile = value.BuiltInId ?? string.Empty;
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

    /// <summary>Saves the selected built-in profile as a file and lets the device use that file, to be adapted.</summary>
    [RelayCommand]
    private async Task SaveInstrumentProfile()
    {
        if (SelectedDevice is not { } device || SelectedInstrumentProfileOption?.BuiltInId is not { } id)
            return;

        var json = InstrumentProfileService.ReadBuiltInJson(id);
        if (json == null)
            return;

        var file = await _fileDialogService.SaveFileAsync(LocalizationService.Instance["ToolTip_SaveInstrumentProfile"],
            $"{id}.json", "json", ["json"]);
        if (file == null)
            return;

        try
        {
            await File.WriteAllTextAsync(file.Path.LocalPath, json);
            device.InstrumentProfile = string.Empty;
            device.InstrumentProfilePath = file.Path.LocalPath;
            LoadInstrumentProfileOption();
        }
        catch (Exception ex)
        {
            _loggingService.Error($"Failed to save the instrument profile: {ex.Message}");
        }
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