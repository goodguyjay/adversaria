using Adversaria.Core.Catalog;
using Adversaria.Core.Model;

namespace Adversaria.Core.Tests.Catalog;

public sealed class CatalogParsingTests
{
    /// <summary>Valid ISBN-13s and ISBN-10s normalize to ISBN-13; bad checksums and text do not.</summary>
    [Theory]
    [InlineData("9780143107637", "9780143107637")]
    [InlineData("978-0-14-310763-7", "9780143107637")]
    [InlineData(" 978 0143107637 ", "9780143107637")]
    [InlineData("0143107631", "9780143107637")]
    [InlineData("0-14-310763-1", "9780143107637")]
    [InlineData("0140449132", "9780140449136")]
    [InlineData("080442957X", "9780804429573")]
    [InlineData("080442957x", "9780804429573")]
    public void Isbn_NormalizesValidNumbers(string input, string expected)
    {
        Assert.True(Isbn.TryNormalize(input, out var isbn13));
        Assert.Equal(expected, isbn13);
    }

    /// <summary>Anything that isn't a checksum-valid ISBN is rejected.</summary>
    [Theory]
    [InlineData("9780143107638")]
    [InlineData("0143107632")]
    [InlineData("crime and punishment")]
    [InlineData("12345")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Isbn_RejectsInvalidInput(string? input)
    {
        Assert.False(Isbn.TryNormalize(input, out var isbn13));
        Assert.Equal("", isbn13);
    }

    /// <summary>Translator credits are extracted from typical statements of responsibility.</summary>
    [Theory]
    [InlineData(
        "Fyodor Dostoyevsky ; translated with an introduction and notes by Oliver Ready",
        "Oliver Ready",
        null
    )]
    [InlineData(
        "by Fyodor Dostoyevsky ; translated by Constance Garnett.",
        "Constance Garnett",
        null
    )]
    [InlineData(
        "Clarice Lispector ; translated from the Portuguese by Benjamin Moser",
        "Benjamin Moser",
        "portuguese"
    )]
    [InlineData(
        "trans. by Richard Pevear and Larissa Volokhonsky",
        "Richard Pevear and Larissa Volokhonsky",
        null
    )]
    [InlineData(
        "Franz Kafka ; translated by Willa and Edwin Muir ; introduction by Max Brod",
        "Willa and Edwin Muir",
        null
    )]
    [InlineData(
        "Elena Ferrante ; translated and with an introduction by Ann Goldstein",
        "Ann Goldstein",
        null
    )]
    [InlineData(
        "Mikhail Bulgakov ; translated from the Russian by Michael Glenny ; with an introduction by X.",
        "Michael Glenny",
        "russian"
    )]
    /// <summary>Translator credits are extracted from typical statements of responsibility.</summary>
    [InlineData("translated from French by Stuart Gilbert", "Stuart Gilbert", "french")]
    public void TranslatorCredit_ParsesCommonStatements(
        string statement,
        string translator,
        string? language
    )
    {
        var (parsedTranslator, parsedLanguage) = TranslatorCredit.Parse(statement);

        Assert.Equal(translator, parsedTranslator);
        Assert.Equal(language, parsedLanguage);
    }

    /// <summary>Statements without a translator yield nothing.</summary>
    [Theory]
    [InlineData("Albert Camus")]
    [InlineData("by Haruki Murakami ; illustrated by Someone")]
    [InlineData("")]
    [InlineData(null)]
    public void TranslatorCredit_IgnoresStatementsWithoutTranslator(string? statement)
    {
        Assert.Equal((null, null), TranslatorCredit.Parse(statement));
    }

    /// <summary>The edition text combines publisher and translator, whichever are known.</summary>
    [Fact]
    public void Edition_CombinesPublisherAndTranslator()
    {
        Assert.Equal(
            "Penguin Classics · trans. Constance Garnett",
            new BookSearchResult
            {
                Publisher = "Penguin Classics",
                Translator = "Constance Garnett",
            }.Edition
        );
        Assert.Equal("Penguin", new BookSearchResult { Publisher = "Penguin" }.Edition);
        Assert.Equal("trans. X", new BookSearchResult { Translator = "X" }.Edition);
        Assert.Equal("", new BookSearchResult().Edition);
    }

    /// <summary>Author slugs drop diacritics and punctuation.</summary>
    [Theory]
    [InlineData("Fyodor Dostoevsky", "fyodor-dostoevsky")]
    [InlineData("Fiódor Dostoievski", "fiodor-dostoievski")]
    [InlineData("  Clarice   Lispector ", "clarice-lispector")]
    [InlineData("J. R. R. Tolkien", "j-r-r-tolkien")]
    [InlineData("Gabriel García Márquez", "gabriel-garcia-marquez")]
    [InlineData("---", "unknown")]
    [InlineData("", "unknown")]
    public void Slug_NormalizesNames(string name, string expected)
    {
        Assert.Equal(expected, Slug.From(name));
    }
}
