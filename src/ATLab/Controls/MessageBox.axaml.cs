using ATLab.Enums;
using ATLab.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace ATLab.Controls;

public partial class MessageBox : UserControl
{
    private TopLevel? _topLevel;

    public MessageBox()
    {
        InitializeComponent();
    }

    // Escape answers the dialog like the cancel button. The dialog host takes the key without doing anything if the
    // dialog is not dismissible, so it is read here even though it is already handled
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _topLevel = TopLevel.GetTopLevel(this);
        _topLevel?.AddHandler(KeyDownEvent, OnTopLevelKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _topLevel?.RemoveHandler(KeyDownEvent, OnTopLevelKeyDown);
        _topLevel = null;

        base.OnDetachedFromVisualTree(e);
    }

    private void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !IsEffectivelyVisible
            || DataContext is not MessageBoxViewModel { DialogFunction: not DialogFunction.INFORMATION } viewModel)
            return;

        e.Handled = true;
        viewModel.CancelCommand.Execute(null);
    }
}