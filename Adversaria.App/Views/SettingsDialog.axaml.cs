using Avalonia.Controls;

namespace Adversaria.App.Views;

public sealed partial class SettingsDialog : UserControl
{
    /// <summary>Creates the dialog overlay (Escape is handled by the main window).</summary>
    public SettingsDialog()
    {
        InitializeComponent();
    }
}
