using Adversaria.Core.Model;

namespace Adversaria.Core.Tests.Model;

public sealed class BookRulesTests
{
    /// <summary>Common spellings of a month all normalize to yyyy-MM.</summary>
    [Theory]
    [InlineData("Feb 2026", "2026-02")]
    [InlineData("feb 2026", "2026-02")]
    [InlineData("February 2026", "2026-02")]
    [InlineData("2026-02", "2026-02")]
    [InlineData("2026-2", "2026-02")]
    [InlineData("2/2026", "2026-02")]
    [InlineData("  Oct 2026  ", "2026-10")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void TryParse_AcceptsCommonSpellings(string? input, string? expected)
    {
        Assert.True(MonthYear.TryParse(input, out var stored));
        Assert.Equal(expected, stored);
    }

    /// <summary>Nonsense and day-level dates are rejected.</summary>
    [Theory]
    [InlineData("soon")]
    [InlineData("2026-13")]
    [InlineData("13 2026")]
    [InlineData("2026-02-14")]
    public void TryParse_RejectsInvalidInput(string input)
    {
        Assert.False(MonthYear.TryParse(input, out var stored));
        Assert.Null(stored);
    }

    /// <summary>Stored months display as an abbreviated month and year.</summary>
    [Fact]
    public void Format_ShowsAbbreviatedMonth()
    {
        Assert.Equal("Feb 2026", MonthYear.Format("2026-02"));
        Assert.Equal("", MonthYear.Format(null));
        Assert.Equal("garbage", MonthYear.Format("garbage"));
    }

    /// <summary>Each status shows exactly the documented fields.</summary>
    [Fact]
    public void Visibility_MatchesTheStatusModel()
    {
        Assert.False(BookStatusRules.ShowsStarted(ReadingStatus.Planned));
        Assert.True(BookStatusRules.ShowsStarted(ReadingStatus.Reading));
        Assert.False(BookStatusRules.ShowsFinished(ReadingStatus.Reading));
        Assert.True(BookStatusRules.ShowsFinished(ReadingStatus.Finished));
        Assert.True(BookStatusRules.ShowsStarted(ReadingStatus.Abandoned));
        Assert.False(BookStatusRules.ShowsFinished(ReadingStatus.Abandoned));
        Assert.True(BookStatusRules.ShowsReason(ReadingStatus.Abandoned));
        Assert.False(BookStatusRules.ShowsReason(ReadingStatus.Finished));
    }

    /// <summary>Switching status clears irrelevant fields but keeps the rating.</summary>
    [Theory]
    [InlineData(ReadingStatus.Planned, null, null, null)]
    [InlineData(ReadingStatus.Reading, "2026-02", null, null)]
    [InlineData(ReadingStatus.Finished, "2026-02", "2026-03", null)]
    [InlineData(ReadingStatus.Abandoned, "2026-02", null, "boring")]
    public void Apply_ClearsFieldsThatNoLongerApply(
        ReadingStatus status,
        string? started,
        string? finished,
        string? reason
    )
    {
        var book = new Book
        {
            Status = ReadingStatus.Finished,
            StartedAt = "2026-02",
            FinishedAt = "2026-03",
            AbandonedReason = "boring",
            Rating = 7,
        };

        BookStatusRules.Apply(book, status);

        Assert.Equal(status, book.Status);
        Assert.Equal(started, book.StartedAt);
        Assert.Equal(finished is null ? null : "2026-03", book.FinishedAt);
        Assert.Equal(reason, book.AbandonedReason);
        Assert.Equal(7, book.Rating);
    }
}
