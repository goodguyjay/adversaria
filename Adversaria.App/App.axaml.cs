using Adversaria.App.Services;
using Adversaria.App.ViewModels;
using Adversaria.App.Views;
using Adversaria.Core.Storage;
using Adversaria.Core.Updates;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Adversaria.App;

public sealed partial class App : Application
{
    /// <summary>Loads the application's XAML.</summary>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>Builds the services, applies the default theme and opens the last workspace.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var workspaces = new WorkspaceService(AppPaths.DefaultRoot);
            var themes = new ThemeService();
            themes.Apply(ThemeCatalog.ModernDark, ThemeCatalog.All[0].DefaultAccent.ToString());

            var window = new MainWindow();
            var viewModel = new MainWindowViewModel(
                workspaces,
                new AvaloniaFileDialogService(() => window),
                themes,
                CatalogServices.CreateDefault(() => workspaces.GoogleBooksApiKey),
                updates: new VelopackUpdateService(
                    UpdateSource.Resolve(
                        UpdateSource.FromEnvironment(),
                        new AppConfigStore(AppPaths.DefaultRoot).Load().UpdateSource
                    )
                )
            );
            window.DataContext = viewModel;
            desktop.MainWindow = window;
            desktop.Exit += (_, _) => workspaces.Dispose();
            viewModel.Initialize();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
