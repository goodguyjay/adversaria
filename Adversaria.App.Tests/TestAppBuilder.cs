using Adversaria.App;
using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(Adversaria.App.Tests.TestAppBuilder))]

namespace Adversaria.App.Tests;

public static class TestAppBuilder
{
    /// <summary>Builds the Avalonia application used by headless UI tests, with real rendering.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
