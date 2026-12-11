namespace Adversaria.App.ViewModels;

/// <summary>What a page may ask the shell to show next.</summary>
public interface INavigator
{
    /// <summary>Shows the library grid.</summary>
    void ShowLibrary();

    /// <summary>Shows the detail page of one book.</summary>
    void ShowBook(string bookId);

    /// <summary>Shows the add-book flow.</summary>
    void ShowAddBook();

    /// <summary>Shows the connections graph, optionally with a node preselected.</summary>
    void ShowGraph(string? nodeId = null);

    /// <summary>Shows the themes page.</summary>
    void ShowThemes();
}
