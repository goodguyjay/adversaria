using Avalonia.Controls;

namespace Adversaria.App.Chrome;

/// <summary>Leaves the window frame to the operating system: no custom titlebar, default decorations.</summary>
public sealed class NativeWindowChrome(ChromePlatform platform) : IWindowChrome
{
    /// <summary>Which platform this chrome stands in for.</summary>
    public ChromePlatform Platform { get; } = platform;

    /// <summary>Always false: the system titlebar is used.</summary>
    public bool HasCustomTitleBar => false;

    /// <summary>Does nothing; the window keeps its default system decorations.</summary>
    public void Configure(Window window) { }

    /// <summary>Returns null because the system draws the titlebar.</summary>
    public Control? CreateTitleBar() => null;
}
