using System;
using ATLab.CTIA;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Services;
using ATLab.ViewModels;
using ATLab.Views;
using Microsoft.Extensions.DependencyInjection;
using ShadUI;
using ATLab.Controls;

namespace ATLab;

/// <summary>
/// Registration of all services, view models and views. Almost everything is a singleton, as the application works
/// on one project at a time.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBackendServices(this IServiceCollection services)
    {
        services.AddSingleton<ILocalizationService>(LocalizationService.Instance);
        services.AddSingleton<IStatusService, StatusService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IProjectFileService, ProjectFileService>();
        services.AddSingleton<ISerialNumberDialogService, SerialNumberDialogService>();
        services.AddSingleton<IMessageBoxService, MessageBoxService>();
        services.AddSingleton<ILoggingService, LoggingService>();
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddSingleton<IProjectDocumentService, ProjectDocumentService>();
        services.AddSingleton<IScriptRepository, FileScriptRepository>();
        services.AddSingleton<IScriptService, ScriptService>();
        services.AddSingleton<IScriptRunner, ScriptRunner>();
        services.AddSingleton<ICommandExecutor, CommandExecutor>();
        services.AddSingleton<IInterfaceCommandExecuter, InterfaceCommandExecuter>();
        services.AddSingleton<ITestStepEvaluator, TestStepEvaluator>();
        services.AddSingleton<ICsvExportService, CsvExportService>();
        services.AddSingleton<IPdfExportService, PdfExportService>();
        services.AddSingleton<IJsonExportService, JsonExportService>();
        services.AddSingleton<IDatabaseExportService, DatabaseExportService>();
        services.AddSingleton<ITestResultBuilder, TestResultBuilder>();
        services.AddSingleton<ITestResultExportService, TestResultExportService>();
        services.AddSingleton<IProjectController, ProjectController>();
        services.AddSingleton<ITestStepEditor, TestStepEditor>();
        services.AddSingleton<ITestModuleEditor, TestModuleEditor>();
        services.AddSingleton<IDeviceIdentificationService, DeviceIdentificationService>();
        services.AddSingleton<IFileContentReader, FileContentReader>();
        services.AddSingleton<IAttachmentLauncherService, AttachmentLauncherService>();
        
        services.AddSingleton<ITestStepRunner, TestStepRunner>();
        services.AddSingleton<ITestExecutor, TestExecutor>();

        services.AddSingleton<IHardwareInitializer, HardwareInitializer>();
        services.AddTransient<ICtiaCommunication, CtiaCommunication>();
        services.AddTransient<CtiaHardware>();
        services.AddSingleton<TestHardwareSimulator>();
        services.AddSingleton<IHardwareAccessor, HardwareAccessor>();
        
        services.AddSingleton<IExternalProgramRunner, ExternalProgramRunner>();
        services.AddSingleton<ICommunicationFactory, CommunicationFactory>();
        services.AddSingleton<IBoundaryScanService, BoundaryScanService>();
        services.AddSingleton<IBoundaryScanTestSession, BoundaryScanTestSession>();
        services.AddSingleton<IInstrumentProvider, InstrumentProvider>();
        services.AddSingleton<IScopeSession, ScopeSession>();
        
        services.AddSingleton<ControlModuleService>();
        
        services.AddSingleton<ProjectSettings>();
        services.AddSingleton<ProjectModel>();
        services.AddSingleton<BoardService>();
        services.AddSingleton<ApplicationState>();

        services.AddSingleton<DialogManager>();
        services.AddSingleton<ToastManager>();

        return services;
    }

    public static IServiceCollection AddViewModels(this IServiceCollection services)
    {
        services.AddSingleton<TestHardwareRelayChannelsViewModel>();
        services.AddSingleton<TestStepConfiguratorViewModel>();
        services.AddSingleton<DeviceManagerViewModel>();
        services.AddSingleton<ProjectSettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<BoardViewerViewModel>();
        services.AddSingleton<TestingTabViewModel>();
        services.AddSingleton<BoardLinkEditorViewModel>();
        services.AddSingleton<ConfigTabViewModel>();
        services.AddSingleton<ScriptingTabViewModel>();
        services.AddSingleton<AboutTabViewModel>();
        services.AddSingleton<HardwareTabViewModel>();
        services.AddSingleton<BoundaryScanTabViewModel>();
        services.AddSingleton<DocumentationTabViewModel>();
        services.AddSingleton<TestHardwareInfoViewModel>();
        services.AddSingleton<ScriptSelectorViewModel>();
        services.AddSingleton<CommandEditorViewModel>();
        services.AddSingleton<TestHardwareConnectWindowViewModel>();
        services.AddSingleton<ExternalProgramEditorViewModel>();
        services.AddSingleton<ExpressionEditorViewModel>();
        services.AddSingleton<FilePathEditorViewModel>();
        services.AddSingleton<BoundaryScanStepEditorViewModel>();
        services.AddSingleton<BoundaryScanBusStepEditorViewModel>();
        services.AddSingleton<ScopeStepEditorViewModel>();
        services.AddSingleton<MultimeterStepEditorViewModel>();
        services.AddSingleton<ScopeViewerViewModel>();
        services.AddSingleton<ResponseMaskEditorViewModel>();
        services.AddSingleton<ProjectDocumentationViewModel>();
        services.AddSingleton<DeviceUnderTestInfoPanelViewModel>();
        services.AddSingleton<TestHardwareDiagnosticsViewModel>();
        services.AddSingleton<SerialNumberEntryDialogViewModel>();
        services.AddSingleton<RuntimeVariableEditorViewModel>();
        services.AddSingleton<TestInterfaceCommunicationViewModel>();
        services.AddSingleton<WorkspaceEditorViewModel>();
        services.AddSingleton<MessageBoxViewModel>();
        services.AddSingleton<AppSettingsDialogViewModel>();
        services.AddSingleton<ScriptRunnerViewModel>();
        services.AddSingleton<ResultDetailsDialogViewModel>();

        return services;
    }

    public static IServiceCollection AddViews(this IServiceCollection services)
    {
        services.AddTransient<MainWindow>();
        services.AddTransient<TestHardwareConnectWindow>();
        return services;
    }
    
    public static void RegisterDialogs(IServiceProvider service)
    {
        var dialogService = service.GetRequiredService<DialogManager>();

        dialogService.Register<MessageBox, MessageBoxViewModel>();
        dialogService.Register<SerialNumberEntryDialog, SerialNumberEntryDialogViewModel>();
        dialogService.Register<AppSettingsDialog, AppSettingsDialogViewModel>();
        dialogService.Register<ResultDetailsDialog, ResultDetailsDialogViewModel>();
    }
}