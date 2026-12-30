using System;
using ATLab.ViewModels;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace ATLab.Controls;

public partial class DeviceManager : UserControl
{
    public DeviceManager()
    {
        InitializeComponent();
    }

    private void ResourceList_DropDownOpened(object? sender, EventArgs e)
    {
        if (DataContext is DeviceManagerViewModel { RefreshResourcesCommand: { IsRunning: false } refresh })
            refresh.Execute(null);
    }
}
