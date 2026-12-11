using Adversaria.Core.Greetings;
using Adversaria.Core.Model;

namespace Adversaria.Core.Tests.Greetings;

public sealed class GreetingTests
{
    private static readonly DateTime Morning = new(2026, 10, 23, 8, 0, 0);

    /// <summary>Hour boundaries map to the documented parts of the day.</summary>
    [Theory]
    [InlineData(0, DayPeriod.Night)]
    [InlineData(4, DayPeriod.Night)]
    [InlineData(5, DayPeriod.Morning)]
    [InlineData(11, DayPeriod.Morning)]
    [InlineData(12, DayPeriod.Afternoon)]
    [InlineData(16, DayPeriod.Afternoon)]
    [InlineData(17, DayPeriod.Evening)]
    [InlineData(21, DayPeriod.Evening)]
    [InlineData(22, DayPeriod.Night)]
    [InlineData(23, DayPeriod.Night)]
    public void PeriodFor_MapsHours(int hour, DayPeriod expected)
    {
        Assert.Equal(expected, GreetingPicker.PeriodFor(hour));
    }

    /// <summary>Every template is well formed and every part of the day has something to say.</summary>
    [Fact]
    public void Catalog_IsConsistent()
    {
        var templates = GreetingCatalog.Templates;

        Assert.All(templates, t => Assert.True(t.Weight > 0, t.Text));
        Assert.Equal(templates.Count, templates.Select(t => t.Text).Distinct().Count());
        Assert.All(
            templates.Where(t => t.Category == GreetingCategory.Time),
            t => Assert.NotNull(t.Period)
        );
        Assert.All(
            templates.Where(t => t.Category == GreetingCategory.Book),
            t => Assert.NotNull(t.BookStatus)
        );
        Assert.All(
            templates.Where(t => t.Category != GreetingCategory.Book),
            t =>
            {
                Assert.DoesNotContain("{book}", t.Text);
                Assert.DoesNotContain("{author}", t.Text);
            }
        );
        Assert.All(
            templates.Where(t => t.Category == GreetingCategory.Book),
            t => Assert.True(t.Text.Contains("{book}") || t.Text.Contains("{author}"), t.Text)
        );
        foreach (var period in Enum.GetValues<DayPeriod>())
            Assert.Contains(templates, t => t.Period == period);
        foreach (var status in Enum.GetValues<ReadingStatus>())
            Assert.Contains(templates, t => t.BookStatus == status);
        foreach (var category in Enum.GetValues<GreetingCategory>())
            Assert.True(GreetingCatalog.CategoryWeights.ContainsKey(category));
    }

    /// <summary>Placeholders are filled, and the comma disappears when no name is set.</summary>
    [Fact]
    public void Render_FillsNameBookAndAuthor()
    {
        var books = new[] { new GreetingBook("The Trial", "Franz Kafka", ReadingStatus.Abandoned) };
        var seen = new HashSet<string>();
        var random = new Random(7);

        for (var i = 0; i < 400; i++)
        {
            var greeting = GreetingPicker.Pick(books, Morning, random);
            var withName = greeting.Render("Jay");
            var withoutName = greeting.Render("  ");
            Assert.DoesNotContain("{", withName);
            Assert.DoesNotContain("{", withoutName);
            Assert.DoesNotContain(", ,", withoutName);
            Assert.DoesNotContain(" ,", withoutName);
            seen.Add(withName);
        }

        Assert.Contains("Good morning, Jay!", seen);
        Assert.Contains("Yeah, I wasn't a fan of The Trial either.", seen);
    }

    /// <summary>With an empty library no book greeting is ever drawn.</summary>
    [Fact]
    public void Pick_WithoutBooks_NeverDrawsBookGreetings()
    {
        var random = new Random(1);

        for (var i = 0; i < 5000; i++)
        {
            var greeting = GreetingPicker.Pick([], Morning, random);
            Assert.NotEqual(GreetingCategory.Book, greeting.Category);
        }
    }

    /// <summary>Time-of-day greetings only use templates that fit the current part of the day.</summary>
    [Fact]
    public void Pick_TimeGreetingsMatchThePeriod()
    {
        var random = new Random(2);
        var nightTexts = GreetingCatalog
            .Templates.Where(t => t.Period == DayPeriod.Night)
            .Select(t => t.Text.Replace("{,name}", ""))
            .ToHashSet();

        for (var i = 0; i < 2000; i++)
        {
            var greeting = GreetingPicker.Pick([], new DateTime(2026, 10, 23, 23, 0, 0), random);
            if (greeting.Category == GreetingCategory.Time)
                Assert.Contains(greeting.Render(null), nightTexts);
        }
    }

    /// <summary>Book greetings only talk about a book whose status they were written for.</summary>
    [Fact]
    public void Pick_BookGreetingsRespectStatus()
    {
        var books = new[]
        {
            new GreetingBook("Planned One", "A. Author", ReadingStatus.Planned),
            new GreetingBook("Reading One", "B. Author", ReadingStatus.Reading),
        };
        var random = new Random(3);
        var plannedTexts = GreetingCatalog
            .Templates.Where(t => t.BookStatus == ReadingStatus.Planned)
            .Select(t => t.Text)
            .ToList();

        for (var i = 0; i < 3000; i++)
        {
            var text = GreetingPicker.Pick(books, Morning, random).Render("");
            Assert.DoesNotContain("wasn't a fan", text);
            Assert.DoesNotContain("Still thinking about", text);
        }

        Assert.NotEmpty(plannedTexts);
    }

    /// <summary>Author-based greetings are skipped when the book has no known author.</summary>
    [Fact]
    public void Pick_AuthorTemplatesNeedAnAuthor()
    {
        var books = new[] { new GreetingBook("Anonymous Work", "", ReadingStatus.Reading) };
        var random = new Random(4);

        for (var i = 0; i < 3000; i++)
        {
            var text = GreetingPicker.Pick(books, Morning, random).Render("");
            Assert.DoesNotContain("More  today", text);
        }
    }

    /// <summary>Easter eggs show up well under one percent of the time, but they do show up.</summary>
    [Fact]
    public void Pick_EasterEggsAreRare()
    {
        var books = new[]
        {
            new GreetingBook("A", "X", ReadingStatus.Reading),
            new GreetingBook("B", "Y", ReadingStatus.Planned),
        };
        var random = new Random(12345);
        const int draws = 200_000;
        var eggs = 0;

        for (var i = 0; i < draws; i++)
        {
            if (GreetingPicker.Pick(books, Morning, random).Category == GreetingCategory.Easter)
                eggs++;
        }

        var rate = eggs / (double)draws;
        Assert.InRange(rate, 0.004, 0.010);
    }

    /// <summary>Books are listed with their author's display name.</summary>
    [Fact]
    public void BooksOf_ResolvesAuthorNames()
    {
        var library = new Library();
        library.Authors["a"] = new Author { Name = "Ann Author" };
        library.Books.Add(
            new Book
            {
                Title = "T",
                AuthorId = "a",
                Status = ReadingStatus.Finished,
            }
        );
        library.Books.Add(new Book { Title = "U", AuthorId = "missing" });
        library.Books.Add(new Book { Title = " " });

        var books = GreetingPicker.BooksOf(library);

        Assert.Equal(2, books.Count);
        Assert.Equal("Ann Author", books[0].AuthorName);
        Assert.Equal("", books[1].AuthorName);
    }
}
