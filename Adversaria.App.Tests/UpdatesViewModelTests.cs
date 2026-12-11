using Adversaria.App.ViewModels;
using Adversaria.Core.Updates;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class UpdatesViewModelTests
{
    /// <summary>Builds a view model over a substituted service whose check returns <paramref name="result"/>.</summary>
    private static (UpdatesViewModel Vm, IUpdateService Service) Create(UpdateCheckResult result)
    {
        var service = Substitute.For<IUpdateService>();
        service.CheckAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(result));
        return (new UpdatesViewModel(service, "0.0.1"), service);
    }

    /// <summary>The fallback version is shown when the service does not know the installed one.</summary>
    [Fact]
    public void VersionText_FallsBackToAssemblyVersion()
    {
        var (vm, _) = Create(new UpdateCheckResult(UpdateStatus.UpToDate));

        Assert.Equal("version 0.0.1", vm.VersionText);
    }

    /// <summary>An available update is announced and enables the install command.</summary>
    [Fact]
    public async Task Check_Available_EnablesInstall()
    {
        var (vm, _) = Create(new UpdateCheckResult(UpdateStatus.Available, "1.2.0"));

        await vm.CheckCommand.ExecuteAsync(null);

        Assert.True(vm.HasUpdate);
        Assert.True(vm.InstallCommand.CanExecute(null));
        Assert.Contains("1.2.0", vm.StatusText);
    }

    /// <summary>When already current there is nothing to install.</summary>
    [Fact]
    public async Task Check_UpToDate_OffersNothing()
    {
        var (vm, _) = Create(new UpdateCheckResult(UpdateStatus.UpToDate));

        await vm.CheckCommand.ExecuteAsync(null);

        Assert.False(vm.HasUpdate);
        Assert.False(vm.InstallCommand.CanExecute(null));
        Assert.Contains("up to date", vm.StatusText);
    }

    /// <summary>A failed check surfaces its reason.</summary>
    [Fact]
    public async Task Check_Failed_ShowsError()
    {
        var (vm, _) = Create(new UpdateCheckResult(UpdateStatus.Failed, Error: "offline"));

        await vm.CheckCommand.ExecuteAsync(null);

        Assert.Contains("offline", vm.StatusText);
    }

    /// <summary>Installing downloads the update and then restarts into it.</summary>
    [Fact]
    public async Task Install_DownloadsThenRestarts()
    {
        var (vm, service) = Create(new UpdateCheckResult(UpdateStatus.Available, "1.2.0"));
        await vm.CheckCommand.ExecuteAsync(null);

        await vm.InstallCommand.ExecuteAsync(null);

        Received.InOrder(() =>
        {
            service.DownloadAsync(Arg.Any<IProgress<int>?>(), Arg.Any<CancellationToken>());
            service.ApplyAndRestart();
        });
    }

    /// <summary>A failed download is reported and does not restart the app.</summary>
    [Fact]
    public async Task Install_DownloadFails_ReportsAndDoesNotRestart()
    {
        var (vm, service) = Create(new UpdateCheckResult(UpdateStatus.Available, "1.2.0"));
        service
            .DownloadAsync(Arg.Any<IProgress<int>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("disk full")));
        await vm.CheckCommand.ExecuteAsync(null);

        await vm.InstallCommand.ExecuteAsync(null);

        service.DidNotReceive().ApplyAndRestart();
        Assert.Contains("disk full", vm.StatusText);
        Assert.True(vm.CheckCommand.CanExecute(null));
    }
}
