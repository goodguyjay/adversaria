using Adversaria.Core.Model;

namespace Adversaria.Core.Tests.Model;

public sealed class AnnotationSearchTests
{
    /// <summary>Builds an annotation with the interesting fields filled.</summary>
    private static Annotation Make() =>
        new()
        {
            Title = "Raskolnikov's rationalization",
            Label = "insight",
            Page = "82",
            Note = "He rationalizes the crime before he commits it.",
            Quote = "the weight of what I've done",
            Replies = [new Reply { Label = "cross-reference", Text = "Ties into Porfiry." }],
        };

    /// <summary>An empty or blank query matches every annotation.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyQuery_MatchesAll(string? query)
    {
        Assert.True(AnnotationSearch.Matches(Make(), query));
    }

    /// <summary>Each searchable field is found, ignoring case.</summary>
    [Theory]
    [InlineData("RASKOLNIKOV")] // title
    [InlineData("insight")] // label
    [InlineData("82")] // page
    [InlineData("crime")] // note
    [InlineData("weight")] // quote
    [InlineData("porfiry")] // reply text
    [InlineData("cross-ref")] // reply label
    public void Query_FindsEveryField(string query)
    {
        Assert.True(AnnotationSearch.Matches(Make(), query));
    }

    /// <summary>All terms must match, but they may match different fields.</summary>
    [Fact]
    public void MultipleTerms_AreAnded()
    {
        Assert.True(AnnotationSearch.Matches(Make(), "insight crime"));
        Assert.False(AnnotationSearch.Matches(Make(), "insight banana"));
    }

    /// <summary>Text that is nowhere in the annotation does not match.</summary>
    [Fact]
    public void Query_WithoutHits_DoesNotMatch()
    {
        Assert.False(AnnotationSearch.Matches(Make(), "strawberry"));
    }

    /// <summary>Used labels are ordered by frequency, then alphabetically, case-insensitively.</summary>
    [Fact]
    public void UsedLabels_AreRankedByUse()
    {
        var library = new Library();
        library.Books.Add(
            new Book
            {
                Annotations =
                [
                    new Annotation { Label = "question" },
                    new Annotation { Label = "Insight" },
                    new Annotation { Label = "insight" },
                    new Annotation { Label = "" },
                ],
            }
        );
        library.Books.Add(new Book { Annotations = [new Annotation { Label = "alpha" }] });

        Assert.Equal(["Insight", "alpha", "question"], AnnotationSearch.UsedLabels(library));
    }
}
