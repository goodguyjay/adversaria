using Adversaria.App.Services;
using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.Core.Catalog;
using Adversaria.Core.Covers;
using Adversaria.Core.Storage;
using Avalonia.Headless.XUnit;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Adversaria.App.Tests;

public sealed class CoverPickerTests
{
    /// <summary>Creates a picker whose callback records the chosen bytes.</summary>
    private static (CoverPickerViewModel Picker, List<byte[]> Picked) Create(AppHost host)
    {
        var picked = new List<byte[]>();
        var picker = new CoverPickerViewModel(
            host.Catalog,
            host.Dialogs,
            () => "crime and punishment",
            picked.Add
        );
        return (picker, picked);
    }

    /// <summary>Makes the substituted search return results with the given cover URLs.</summary>
    private static void Search(AppHost host, params string[] urls) =>
        host
            .Search.SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new BookSearchOutcome(
                        [new BookSearchResult { Title = "T", CoverUrls = urls }],
                        []
                    )
                )
            );

    /// <summary>Opening searches for the query, downloads distinct covers and skips broken ones.</summary>
    [Fact]
    public async Task Toggle_FindsCandidates_SkippingBrokenOnes()
    {
        using var host = new AppHost();
        var (picker, _) = Create(host);
        Search(host, "https://c/1.jpg", "https://c/broken.jpg", "https://c/1.jpg");
        host.Covers.FetchWebpAsync("https://c/1.jpg", Arg.Any<CancellationToken>())
            .Returns([1, 2, 3]);
        host.Covers.FetchWebpAsync("https://c/broken.jpg", Arg.Any<CancellationToken>())
            .Throws(new CoverException("x"));

        await picker.ToggleCommand.ExecuteAsync(null);

        Assert.True(picker.IsOpen);
        var candidate = Assert.Single(picker.Candidates);
        Assert.Equal([1, 2, 3], candidate.Webp);
        Assert.False(picker.IsLoading);
        Assert.Equal("", picker.Message);
        await host
            .Search.Received(1)
            .SearchAsync("crime and punishment", Arg.Any<CancellationToken>());
    }

    /// <summary>Picking a candidate returns its bytes and closes the panel.</summary>
    [Fact]
    public async Task PickCandidate_ReturnsBytesAndCloses()
    {
        using var host = new AppHost();
        var (picker, picked) = Create(host);
        Search(host, "https://c/1.jpg");
        host.Covers.FetchWebpAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([9, 9]);
        await picker.ToggleCommand.ExecuteAsync(null);

        picker.Candidates[0].PickCommand.Execute(null);

        Assert.Equal(
            [
                [9, 9],
            ],
            picked
        );
        Assert.False(picker.IsOpen);
    }

    /// <summary>No covers found explains how to continue; warnings are surfaced when there is nothing else.</summary>
    [Fact]
    public async Task NoCandidates_ExplainsTheSituation()
    {
        using var host = new AppHost();
        var (picker, _) = Create(host);
        Search(host);

        await picker.ToggleCommand.ExecuteAsync(null);
        Assert.Contains("choose an image file", picker.Message);

        host.Search.SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new BookSearchOutcome([], ["Google Books refused the request"]))
            );
        await picker.LoadCandidatesAsync();
        Assert.Equal("Google Books refused the request", picker.Message);
    }

    /// <summary>Toggling twice closes the panel again.</summary>
    [Fact]
    public async Task Toggle_Twice_Closes()
    {
        using var host = new AppHost();
        var (picker, _) = Create(host);
        Search(host);

        await picker.ToggleCommand.ExecuteAsync(null);
        await picker.ToggleCommand.ExecuteAsync(null);

        Assert.False(picker.IsOpen);
    }

    /// <summary>Choosing a file converts it and hands it over. Cancelling the dialog does nothing.</summary>
    [Fact]
    public async Task ChooseFile_ConvertsAndPicks()
    {
        using var host = new AppHost();
        var (picker, picked) = Create(host);
        host.Dialogs.PickImageAsync().Returns(Task.FromResult<string?>(null));
        await picker.ChooseFileCommand.ExecuteAsync(null);
        Assert.Empty(picked);

        host.Dialogs.PickImageAsync().Returns(Task.FromResult<string?>("c:\\covers\\mine.png"));
        host.Covers.ReadWebpAsync("c:\\covers\\mine.png", Arg.Any<CancellationToken>())
            .Returns([7]);
        await picker.ChooseFileCommand.ExecuteAsync(null);

        Assert.Equal(
            [
                [7],
            ],
            picked
        );
    }

    /// <summary>An unreadable image file shows the reason and keeps the panel open.</summary>
    [Fact]
    public async Task ChooseFile_BadImage_ShowsMessage()
    {
        using var host = new AppHost();
        var (picker, picked) = Create(host);
        Search(host);
        await picker.ToggleCommand.ExecuteAsync(null);
        host.Dialogs.PickImageAsync().Returns(Task.FromResult<string?>("c:\\x.txt"));
        host.Covers.ReadWebpAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Throws(new CoverException("that file isn't an image adversaria can read"));

        await picker.ChooseFileCommand.ExecuteAsync(null);

        Assert.Empty(picked);
        Assert.Contains("isn't an image", picker.Message);
        Assert.True(picker.IsOpen);
    }

    /// <summary>On the detail page a picked cover is stored, shown and persisted.</summary>
    [AvaloniaFact]
    public async Task BookDetail_ChangeCover_StoresAndPersists()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill);
        host.Open(path);
        var detail = new BookDetailViewModel(
            host.Workspaces,
            Substitute.For<INavigator>(),
            host.Dialogs,
            host.Catalog,
            "b_crime"
        );
        Assert.False(detail.HasCover);
        var cover = SampleLibrary.WebpCover(tint: 150);
        Search(host, "https://c/1.jpg");
        host.Covers.FetchWebpAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(cover);

        await detail.CoverPicker!.ToggleCommand.ExecuteAsync(null);
        detail.CoverPicker.Candidates[0].PickCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.True(detail.HasCover);
        Assert.Equal(cover, Workspace.Open(path).GetCover("b_crime"));
        await host
            .Search.Received()
            .SearchAsync("Crime and Punishment Fyodor Dostoevsky", Arg.Any<CancellationToken>());
    }

    /// <summary>The Google Books key is remembered per machine and applied immediately.</summary>
    [Fact]
    public void GoogleKey_IsStoredInTheMachineConfig()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("lib.adversaria"));

        host.Shell.GoogleBooksApiKey = "  my-key ";
        Assert.Equal("my-key", host.Workspaces.GoogleBooksApiKey);

        using var other = new WorkspaceService(host.AppRoot);
        Assert.Equal("my-key", other.GoogleBooksApiKey);

        host.Shell.GoogleBooksApiKey = "";
        using var cleared = new WorkspaceService(host.AppRoot);
        Assert.Equal("", cleared.GoogleBooksApiKey);
        Assert.Null(new AppConfigStore(host.AppRoot).Load().GoogleBooksApiKey);
    }
}
