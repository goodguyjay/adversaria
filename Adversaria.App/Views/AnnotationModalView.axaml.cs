using Adversaria.App.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;

namespace Adversaria.App.Views;

public sealed partial class AnnotationModalView : UserControl
{
    /// <summary>Creates the modal; clicking outside the dialog closes it (Escape is handled by the main window).</summary>
    public AnnotationModalView()
    {
        InitializeComponent();
        Scrim.PointerPressed += OnScrimPressed;
    }

    /// <summary>Closes the modal when the click landed on the scrim itself.</summary>
    private void OnScrimPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ReferenceEquals(e.Source, Scrim) && DataContext is AnnotationModalViewModel vm)
            vm.CloseCommand.Execute(null);
    }
}
