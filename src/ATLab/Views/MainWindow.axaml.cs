using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia;
using Avalonia.Data;
using Avalonia.Threading;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.ViewModels;
using ShadUI;
using Window = ShadUI.Window;

namespace ATLab.Views;

/// <summary>Main window. Restores its size and position and asks about unsaved changes before closing.</summary>
public partial class MainWindow : Window
{
    private readonly ISettingsService? _settingsService;
    private readonly IProjectDocumentService? _projectDocumentService;
    private readonly ProjectModel? _projectModel;
    private readonly IScriptService? _scriptService;

    private const int ShadUiWidthOffset = 16;
    private const int ShadUiHeightOffset = 9;

    public MainWindow()
    {
        InitializeComponent();
        Closing += MainWindow_Closing;
    }

    public MainWindow(
        ISettingsService settingsService,
        IProjectDocumentService projectDocumentService,
        IScriptService scriptService,
        ProjectModel projectModel) : this()
    {
        _scriptService = scriptService;
        _settingsService = settingsService;
        _projectDocumentService = projectDocumentService;
        _projectModel = projectModel;

        var s = _settingsService.Settings;

        var (restorePosition, restoreSize) = WindowPlacement.Fit(
            new PixelPoint((int)Math.Round(s.WindowX), (int)Math.Round(s.WindowY)),
            new Size(
                Math.Max(0, (s.WindowWidth > 0 ? s.WindowWidth : Width) - ShadUiWidthOffset),
                Math.Max(0, (s.WindowHeight > 0 ? s.WindowHeight : Height) - ShadUiHeightOffset)),
            Screens.All.Select(m => new WindowPlacement.Monitor(m.WorkingArea, m.Scaling, m.IsPrimary)).ToList());

        Width = restoreSize.Width;
        Height = restoreSize.Height;

        // Set before the state: a maximized window fills the monitor it is on
        Position = restorePosition;
        WindowState = s.WindowState == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;

        Opened += (_, _) =>
        {
            if (WindowState == WindowState.Normal)
            {
                Position = restorePosition;
            }
        };
    }

    public MainWindow(
        MainWindowViewModel vm,
        ISettingsService settingsService,
        IProjectDocumentService projectDocumentService,
        IScriptService scriptService,
        ProjectModel projectModel)
        : this(settingsService, projectDocumentService, scriptService, projectModel)
    {
        DataContext = vm;
        vm.ProjectOpened += () => _ = PrepareViewsAsync(vm);
    }

    /// <summary>
    /// Lays out every tab that is not shown, one after the other, so it opens at once when it is clicked the first
    /// time. A hidden control is not laid out, so each tab is shown for one layout pass, fully transparent and not
    /// clickable, under the loading dialog. The values are set above the tab bindings and removed again.
    /// </summary>
    private async Task PrepareViewsAsync(MainWindowViewModel vm)
    {
        if (vm.IsPreparingViews)
            return;

        vm.IsPreparingViews = true;
        try
        {
            // Let the dialog appear before the first tab is laid out
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            foreach (var view in TabViews.Children.OfType<UserControl>().Where(v => !v.IsVisible).ToList())
            {
                using (view.SetValue(IsVisibleProperty, true, BindingPriority.Animation))
                using (view.SetValue(OpacityProperty, 0d, BindingPriority.Animation))
                using (view.SetValue(IsHitTestVisibleProperty, false, BindingPriority.Animation))
                {
                    UpdateLayout();
                    await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                }
            }
        }
        finally
        {
            vm.IsPreparingViews = false;
        }
    }

    // The user has answered the questions about unsaved scripts and the project
    private bool _isCloseConfirmed;
    private bool _isConfirmingClose;

    private async void MainWindow_Closing(
        object? sender,
        System.ComponentModel.CancelEventArgs e)
    {
        // Text that is still being edited counts as a change
        FocusExtensions.CommitPendingText(this);

        if (!_isCloseConfirmed && _projectDocumentService != null && _projectModel != null && _scriptService != null &&
            (_projectModel.IsDirty || _scriptService.Scripts.Any(s => s.IsDirty)))
        {
            e.Cancel = true;

            if (_isConfirmingClose)
                return;

            _isConfirmingClose = true;
            try
            {
                // The scripts first: saving one can change the project, when its variables were renamed
                _isCloseConfirmed = await _scriptService.ConfirmUnsavedAsync()
                                    && await _projectDocumentService.ConfirmAndContinueIfDirtyAsync();
            }
            finally
            {
                _isConfirmingClose = false;
            }

            if (_isCloseConfirmed)
                Close();

            return;
        }

        if (_settingsService == null)
            return;

        var settings = _settingsService.Settings;

        if (WindowState == WindowState.Maximized)
        {
            settings.WindowState = WindowState.Maximized;

            // Tells the monitor
            settings.WindowX = Position.X;
            settings.WindowY = Position.Y;
        }
        else if (WindowState == WindowState.Minimized)
        {
            // A minimized window has no usable position, the last one stays
            settings.WindowState = WindowState.Normal;
        }
        else
        {
            settings.WindowState = WindowState.Normal;
            settings.WindowWidth = Width;
            settings.WindowHeight = Height;
            settings.WindowX = Position.X;
            settings.WindowY = Position.Y;
        }

        _settingsService.Save();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        if (this.FindControl<DialogHost>("PART_DialogHost") is { } dialogHost)
        {
            dialogHost.Dispose();
        }

        if (DataContext is IDisposable disposable)
        {
            disposable.Dispose();
        }

        DataContext = null;
    }
}