using ATLab.ViewModels;
using Avalonia;
using Avalonia.Controls;

namespace ATLab.Controls;

public partial class MultimeterStepEditor : UserControl
{
    public static readonly StyledProperty<MultimeterStepEditorViewModel?> MultimeterStepEditorVmProperty =
        AvaloniaProperty.Register<MultimeterStepEditor, MultimeterStepEditorViewModel?>(nameof(MultimeterStepEditorVm));

    public MultimeterStepEditorViewModel? MultimeterStepEditorVm
    {
        get => GetValue(MultimeterStepEditorVmProperty);
        set => SetValue(MultimeterStepEditorVmProperty, value);
    }

    public MultimeterStepEditor()
    {
        InitializeComponent();
    }
}
