using Avalonia.Controls;

namespace Adversaria.App.Chrome;

/// <summary>
/// The window frame strategy of one operating system: whether the app draws its own titlebar and,
/// if so, how the window is configured and what the titlebar looks like.
/// </summary>
public interface IWindowChrome
{
    /// <summary>Which platform this chrome is for.</summary>
    ChromePlatform Platform { get; }

    /// <summary>Whether the app draws its own titlebar instead of the operating system's.</summary>
    bool HasCustomTitleBar { get; }

    /// <summary>Prepares the window for this chrome (extending the client area, hiding native decorations).</summary>
    void Configure(Window window);

    /// <summary>Builds the titlebar shown above the page, or null when the system titlebar is used.</summary>
    Control? CreateTitleBar();
}
