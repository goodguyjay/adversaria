using Adversaria.App.Services;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>One book tile in the library grid.</summary>
public sealed partial class BookCardViewModel : ViewModelBase
{
    private const int ThumbnailWidth = 360;

    private readonly INavigator _navigator;

    /// <summary>Builds the tile for a book, decoding its cover thumbnail when it has one.</summary>
    public BookCardViewModel(Workspace workspace, Book book, INavigator navigator)
    {
        _navigator = navigator;
        Book = book;
        Id = book.Id;
        Title = book.Title;
        AuthorName = workspace.Library.Authors.TryGetValue(book.AuthorId, out var author)
            ? author.Name
            : "";
        Tag = book.Styles.FirstOrDefault() ?? "";
        Cover = CoverImages.Load(workspace, book.Id, ThumbnailWidth);
        CoverFallback = CoverPalette.BrushFor(book.Title);
    }

    public Book Book { get; }
    public string Id { get; }
    public string Title { get; }
    public string AuthorName { get; }
    public string Tag { get; }
    public bool HasTag => Tag.Length > 0;
    public Bitmap? Cover { get; }
    public bool HasCover => Cover is not null;
    public IBrush CoverFallback { get; }

    /// <summary>Opens the book's detail page.</summary>
    [RelayCommand]
    private void Open() => _navigator.ShowBook(Id);
}
