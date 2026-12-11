using System.Collections.ObjectModel;
using Adversaria.App.Services;
using Adversaria.Core.Covers;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>One candidate cover offered by the picker, already downloaded and converted.</summary>
public sealed class CoverCandidateViewModel : ViewModelBase
{
    /// <summary>Wraps a downloaded cover. <paramref name="pick"/> receives its WebP bytes.</summary>
    public CoverCandidateViewModel(byte[] webp, Bitmap? thumbnail, Action<byte[]> pick)
    {
        Webp = webp;
        Thumbnail = thumbnail;
        PickCommand = new RelayCommand(() => pick(webp));
    }

    public byte[] Webp { get; }
    public Bitmap? Thumbnail { get; }
    public IRelayCommand PickCommand { get; }
}

/// <summary>
/// Lets the user replace a cover: candidates found through the catalogs for the book's title and
/// author, or an image file from disk. Used by the add-book form and the book detail page.
/// </summary>
public sealed partial class CoverPickerViewModel : ViewModelBase
{
    private const int MaxCandidates = 8;
    private const int ThumbnailWidth = 200;

    private readonly CatalogServices _catalog;
    private readonly IFileDialogService _dialogs;
    private readonly Func<string> _query;
    private readonly Action<byte[]> _picked;
    private CancellationTokenSource? _cancellation;

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    /// <summary>Creates a picker. <paramref name="picked"/> receives the chosen cover as WebP bytes.</summary>
    /// <param name="query">Supplies the title and author text to search covers for.</param>
    public CoverPickerViewModel(
        CatalogServices catalog,
        IFileDialogService dialogs,
        Func<string> query,
        Action<byte[]> picked
    )
    {
        _catalog = catalog;
        _dialogs = dialogs;
        _query = query;
        _picked = picked;
    }

    public ObservableCollection<CoverCandidateViewModel> Candidates { get; } = [];

    /// <summary>Opens the panel and searches for candidates, or closes it again.</summary>
    [RelayCommand]
    private async Task ToggleAsync()
    {
        if (IsOpen)
        {
            Close();
            return;
        }

        IsOpen = true;
        await LoadCandidatesAsync();
    }

    /// <summary>Closes the panel and abandons any search in flight.</summary>
    [RelayCommand]
    private void Close()
    {
        _cancellation?.Cancel();
        IsOpen = false;
        IsLoading = false;
    }

    /// <summary>Lets the user pick an image file, converts it and returns it as the cover.</summary>
    [RelayCommand]
    private async Task ChooseFileAsync()
    {
        if (await _dialogs.PickImageAsync() is not { } path)
            return;

        try
        {
            _picked(await _catalog.Covers.ReadWebpAsync(path));
            Close();
        }
        catch (CoverException ex)
        {
            Message = ex.Message;
        }
    }

    /// <summary>Searches the catalogs for the book and downloads up to a few distinct covers.</summary>
    public async Task LoadCandidatesAsync()
    {
        _cancellation?.Cancel();
        var cancellation = _cancellation = new CancellationTokenSource();
        var token = cancellation.Token;

        Candidates.Clear();
        Message = "";
        IsLoading = true;
        try
        {
            var outcome = await _catalog.Search.SearchAsync(_query(), token);
            var urls = outcome
                .Results.SelectMany(r => r.CoverUrls.Take(2))
                .Distinct()
                .Take(MaxCandidates)
                .ToList();

            var downloads = await Task.WhenAll(urls.Select(url => TryDownloadAsync(url, token)));
            foreach (var webp in downloads.OfType<byte[]>())
                Candidates.Add(new CoverCandidateViewModel(webp, Thumbnail(webp), Pick));

            Message =
                Candidates.Count > 0 ? ""
                : outcome.Warnings.Count > 0 ? string.Join("; ", outcome.Warnings)
                : "no covers found. choose an image file instead.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A newer search or closing the panel superseded this one.
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation))
                IsLoading = false;
        }
    }

    /// <summary>Hands a chosen cover to the owner and closes the panel.</summary>
    private void Pick(byte[] webp)
    {
        _picked(webp);
        Close();
    }

    /// <summary>Downloads one cover, returning null when it can't be fetched.</summary>
    private async Task<byte[]?> TryDownloadAsync(string url, CancellationToken cancellation)
    {
        try
        {
            return await _catalog.Covers.FetchWebpAsync(url, cancellation);
        }
        catch (CoverException)
        {
            return null;
        }
    }

    /// <summary>Decodes a small preview of a candidate, or null when it can't be decoded.</summary>
    private static Bitmap? Thumbnail(byte[] webp)
    {
        try
        {
            using var stream = new MemoryStream(webp);
            return Bitmap.DecodeToWidth(stream, ThumbnailWidth);
        }
        catch (Exception ex)
            when (ex is InvalidOperationException or ArgumentException or NullReferenceException)
        {
            return null;
        }
    }
}
