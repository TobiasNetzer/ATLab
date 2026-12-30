using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using ATLab.Enums;
using ATLab.Services;
using Avalonia.Media.Imaging;
using ShadUI;

namespace ATLab.ViewModels;

/// <summary>Content of a dialog shown by the message box service: confirmation, result or text input.</summary>
public partial class MessageBoxViewModel : ViewModelBase, IDisposable
{
    private readonly ControlModuleService _controlModuleService;
    private readonly DialogManager _dialogManager;
    
    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;
    
    [ObservableProperty]
    private string? _resultText = string.Empty;
    
    [ObservableProperty]
    private string _okText = "Ok";

    [ObservableProperty]
    private string _cancelText = "Cancel";

    /// <summary>Third button of the unsaved-changes question: continue without saving.</summary>
    [ObservableProperty]
    private string _discardText = "Don't save";

    /// <summary>The dialog was closed with the discard button.</summary>
    public bool IsDiscardChosen { get; private set; }
    
    [ObservableProperty]
    private bool _isPassed;

    [ObservableProperty]
    private string _inputText = string.Empty;

    /// <summary>Why the entry was not accepted, empty until then.</summary>
    [ObservableProperty]
    private string _inputError = string.Empty;

    private Func<string, string?>? _validate;

    [ObservableProperty]
    private DialogFunction _dialogFunction = DialogFunction.INFORMATION;

    public Bitmap? Bitmap { get; set; }
    
    private event Action PassHandler;
    private event Action CancelHandler;
    
    public MessageBoxViewModel(ControlModuleService controlModuleService,
        DialogManager dialogManager)
    {
        _controlModuleService = controlModuleService;
        _dialogManager = dialogManager;
        
        PassHandler += async () => 
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
            {
                SubmitCommand.Execute(null);
            });
            
        CancelHandler += async () => 
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
            {
                CancelCommand.Execute(null);
            });
        
        _controlModuleService.PassPressed += PassHandler;
        _controlModuleService.FailPressed += CancelHandler;
    }

    public void Initialize(string title, string message, string okText = "Continue", string cancelText = "Cancel", DialogFunction dialogFunction = DialogFunction.INFORMATION, Bitmap? bitmap = null, string? resultText = null, bool isPassed = false, Func<string, string?>? validate = null)
    {
        Title = title;
        Message = message;
        ResultText = resultText;
        OkText = okText;
        CancelText = cancelText;
        DialogFunction = dialogFunction;
        Bitmap = bitmap;
        IsPassed = isPassed;
        InputText = string.Empty;
        InputError = string.Empty;
        _validate = validate;
        IsDiscardChosen = false;
    }

    partial void OnInputTextChanged(string value) => InputError = string.Empty;

    [RelayCommand]
    private void Submit()
    {
        if (_validate?.Invoke(InputText) is { } error)
        {
            InputError = error;

            // The green button ended the response mode, the next press must answer the dialog again
            _controlModuleService.SetUserResponseMode(true);
            return;
        }

        _dialogManager.Close(this, new CloseDialogOptions { Success = true });
    }

    [RelayCommand]
    private void Cancel()
    {
        _dialogManager.Close(this);
    }

    [RelayCommand]
    private void Discard()
    {
        IsDiscardChosen = true;
        _dialogManager.Close(this);
    }
    
    public void Dispose()
    {
        _controlModuleService.PassPressed -= PassHandler;
        _controlModuleService.FailPressed -= CancelHandler;
    }
}