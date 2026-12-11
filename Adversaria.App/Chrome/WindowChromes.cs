namespace Adversaria.App.Chrome;

/// <summary>The operating systems the app distinguishes when choosing a window frame.</summary>
public enum ChromePlatform
{
    Windows,
    Linux,
    Other,
}

/// <summary>Picks the <see cref="IWindowChrome"/> for an operating system.</summary>
public static class WindowChromes
{
    /// <summary>Detects the operating system the app is running on.</summary>
    public static ChromePlatform DetectPlatform() =>
        OperatingSystem.IsWindows() ? ChromePlatform.Windows
        : OperatingSystem.IsLinux() ? ChromePlatform.Linux
        : ChromePlatform.Other;

    /// <summary>Creates the chrome for the operating system the app is running on.</summary>
    public static IWindowChrome ForCurrentPlatform() => For(DetectPlatform());

    /// <summary>
    /// Creates the chrome for a platform. This is the single place to change when a platform gets
    /// its own titlebar: Linux currently keeps the desktop environment's native one.
    /// </summary>
    public static IWindowChrome For(ChromePlatform platform) =>
        platform switch
        {
            ChromePlatform.Windows => new WindowsWindowChrome(),
            ChromePlatform.Linux => new NativeWindowChrome(ChromePlatform.Linux),
            _ => new NativeWindowChrome(ChromePlatform.Other),
        };
}
