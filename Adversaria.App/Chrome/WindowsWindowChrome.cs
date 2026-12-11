using Adversaria.App.Views;
using Avalonia.Controls;

namespace Adversaria.App.Chrome;

/// <summary>
/// Windows frame: the client area extends over the native titlebar, which is replaced by a
/// theme-driven <see cref="WindowsTitleBar"/>. The native border (resize edges, shadow, Windows 11
/// rounded corners) is kept.
/// </summary>
public sealed class WindowsWindowChrome : IWindowChrome
{
    /// <summary>Always <see cref="ChromePlatform.Windows"/>.</summary>
    public ChromePlatform Platform => ChromePlatform.Windows;

    /// <summary>Always true: the app draws the titlebar.</summary>
    public bool HasCustomTitleBar => true;

    /// <summary>Extends the client area and drops the native titlebar while keeping the window border.</summary>
    public void Configure(Window window)
    {
        window.ExtendClientAreaToDecorationsHint = true;
        window.WindowDecorations = WindowDecorations.BorderOnly;
    }

    /// <summary>Builds the Windows titlebar.</summary>
    public Control? CreateTitleBar() => new WindowsTitleBar();
}
