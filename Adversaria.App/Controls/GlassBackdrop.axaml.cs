using Avalonia.Controls;

namespace Adversaria.App.Controls;

/// <summary>
/// A blurred copy of whatever is drawn behind it (Avalonia's acrylic "digger" material), shown only
/// when the active theme sets <c>UsesGlass</c>. Place it behind a translucent panel and give it the
/// panel's <c>CornerRadius</c>.
/// </summary>
public sealed partial class GlassBackdrop : UserControl
{
    /// <summary>Creates the backdrop.</summary>
    public GlassBackdrop()
    {
        InitializeComponent();
    }
}
