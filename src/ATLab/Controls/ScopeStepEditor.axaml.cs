using ATLab.ViewModels;
using Avalonia;
using Avalonia.Controls;

namespace ATLab.Controls;

public partial class ScopeStepEditor : UserControl
{
    public static readonly StyledProperty<ScopeStepEditorViewModel?> ScopeStepEditorVmProperty =
        AvaloniaProperty.Register<ScopeStepEditor, ScopeStepEditorViewModel?>(nameof(ScopeStepEditorVm));

    public ScopeStepEditorViewModel? ScopeStepEditorVm
    {
        get => GetValue(ScopeStepEditorVmProperty);
        set => SetValue(ScopeStepEditorVmProperty, value);
    }

    public ScopeStepEditor()
    {
        InitializeComponent();
    }
}
