using Adversaria.Core.Model;

namespace Adversaria.Core.Greetings;

/// <summary>A book the greeting may talk about.</summary>
public sealed record GreetingBook(string Title, string AuthorName, ReadingStatus Status);

/// <summary>
/// A greeting chosen once per session. The text is rendered lazily so a later change of the
/// user's name updates the displayed greeting without re-drawing it.
/// </summary>
public sealed class PickedGreeting
{
    private readonly GreetingTemplate _template;
    private readonly GreetingBook? _book;

    /// <summary>Wraps the chosen template and, for book greetings, the chosen book.</summary>
    internal PickedGreeting(GreetingTemplate template, GreetingBook? book)
    {
        _template = template;
        _book = book;
    }

    public GreetingCategory Category => _template.Category;

    /// <summary>Fills the placeholders; <paramref name="userName"/> may be empty.</summary>
    public string Render(string? userName)
    {
        var name = userName?.Trim() ?? "";
        return _template
            .Text.Replace("{,name}", name.Length == 0 ? "" : ", " + name, StringComparison.Ordinal)
            .Replace("{book}", _book?.Title ?? "", StringComparison.Ordinal)
            .Replace("{author}", _book?.AuthorName ?? "", StringComparison.Ordinal);
    }
}

/// <summary>Draws greetings from the catalog: category by weight, then template by weight.</summary>
public static class GreetingPicker
{
    /// <summary>Maps an hour of the day (0–23) to a part of the day.</summary>
    public static DayPeriod PeriodFor(int hour) =>
        hour switch
        {
            >= 5 and < 12 => DayPeriod.Morning,
            >= 12 and < 17 => DayPeriod.Afternoon,
            >= 17 and < 22 => DayPeriod.Evening,
            _ => DayPeriod.Night,
        };

    /// <summary>Lists the books of a library as greeting subjects.</summary>
    public static IReadOnlyList<GreetingBook> BooksOf(Library library) =>
        library
            .Books.Where(b => !string.IsNullOrWhiteSpace(b.Title))
            .Select(b => new GreetingBook(
                b.Title,
                library.Authors.TryGetValue(b.AuthorId, out var author) ? author.Name : "",
                b.Status
            ))
            .ToList();

    /// <summary>
    /// Draws one greeting. Categories with nothing applicable (no book in the needed status, no
    /// template for this part of the day) are skipped and the remaining weights are used as is.
    /// </summary>
    public static PickedGreeting Pick(
        IReadOnlyList<GreetingBook> books,
        DateTime localNow,
        Random random
    )
    {
        var period = PeriodFor(localNow.Hour);
        var eligible = GreetingCatalog.Templates.Where(t => IsEligible(t, period, books)).ToList();

        var categories = eligible.Select(t => t.Category).Distinct().ToList();
        var category = WeightedPick(categories, c => GreetingCatalog.CategoryWeights[c], random);
        var template = WeightedPick(
            eligible.Where(t => t.Category == category).ToList(),
            t => t.Weight,
            random
        );

        GreetingBook? book = null;
        if (template.BookStatus is { } status)
        {
            var candidates = books.Where(b => b.Status == status).ToList();
            book = candidates[random.Next(candidates.Count)];
        }

        return new PickedGreeting(template, book);
    }

    /// <summary>Returns whether a template applies to the current part of day and library.</summary>
    private static bool IsEligible(
        GreetingTemplate template,
        DayPeriod period,
        IReadOnlyList<GreetingBook> books
    )
    {
        if (template.Period is { } required && required != period)
            return false;

        if (template.BookStatus is { } status)
        {
            var needsAuthor = template.Text.Contains("{author}", StringComparison.Ordinal);
            return books.Any(b => b.Status == status && (!needsAuthor || b.AuthorName.Length > 0));
        }

        return true;
    }

    /// <summary>Picks one item with probability proportional to its weight.</summary>
    private static T WeightedPick<T>(
        IReadOnlyList<T> items,
        Func<T, double> weightOf,
        Random random
    )
    {
        var total = items.Sum(weightOf);
        var roll = random.NextDouble() * total;
        foreach (var item in items)
        {
            roll -= weightOf(item);
            if (roll < 0)
                return item;
        }

        return items[^1];
    }
}
