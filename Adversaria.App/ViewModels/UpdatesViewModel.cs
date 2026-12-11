using Adversaria.Core.Updates;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>Drives the "updates" section of the settings dialog: check, download and restart.</summary>
public sealed partial class UpdatesViewModel : ViewModelBase
{
    private readonly IUpdateService _service;
    private readonly string _fallbackVersion;

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    [NotifyPropertyChangedFor(nameof(HasUpdate))]
    public partial string? AvailableVersion { get; private set; }

    /// <summary>Creates the view model; <paramref name="fallbackVersion"/> is shown when not installed.</summary>
    public UpdatesViewModel(IUpdateService service, string fallbackVersion)
    {
        _service = service;
        _fallbackVersion = fallbackVersion;
    }

    /// <summary>True when the last check found a newer version.</summary>
    public bool HasUpdate => AvailableVersion is not null;

    /// <summary>The running version, shown even for builds that were not installed.</summary>
    public string VersionText =>
        $"version {(string.IsNullOrEmpty(_service.CurrentVersion) ? _fallbackVersion : _service.CurrentVersion)}";

    /// <summary>Asks the update feed whether a newer version exists and reports the outcome.</summary>
    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        IsBusy = true;
        AvailableVersion = null;
        StatusText = "checking…";
        try
        {
            var result = await _service.CheckAsync();
            AvailableVersion = result.Status == UpdateStatus.Available ? result.Version : null;
            StatusText = result.Status switch
            {
                UpdateStatus.NotInstalled => "updates only work in an installed copy of the app.",
                UpdateStatus.NoSource => "no update source is configured.",
                UpdateStatus.UpToDate => "you're up to date.",
                UpdateStatus.Available => $"version {result.Version} is available.",
                _ => $"couldn't check for updates: {result.Error}",
            };
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Whether a check may start now.</summary>
    private bool CanCheck() => !IsBusy;

    /// <summary>Downloads the found update, then restarts into it.</summary>
    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        IsBusy = true;
        StatusText = "downloading… 0%";
        try
        {
            var progress = new Progress<int>(p => StatusText = $"downloading… {p}%");
            await _service.DownloadAsync(progress);
            StatusText = "restarting…";
            _service.ApplyAndRestart();
        }
        catch (Exception ex)
        {
            StatusText = $"couldn't install the update: {ex.Message}";
            IsBusy = false;
        }
    }

    /// <summary>Whether an update was found and nothing else is running.</summary>
    private bool CanInstall() => !IsBusy && HasUpdate;
}
