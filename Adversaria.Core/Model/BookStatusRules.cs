namespace Adversaria.Core.Model;

/// <summary>Which reading-status fields are relevant for each status, and how to switch status.</summary>
public static class BookStatusRules
{
    /// <summary>Whether a "started" month is shown for the status (everything except planned).</summary>
    public static bool ShowsStarted(ReadingStatus status) => status != ReadingStatus.Planned;

    /// <summary>Whether a "finished" month is shown for the status.</summary>
    public static bool ShowsFinished(ReadingStatus status) => status == ReadingStatus.Finished;

    /// <summary>Whether the free-text abandon reason is shown for the status.</summary>
    public static bool ShowsReason(ReadingStatus status) => status == ReadingStatus.Abandoned;

    /// <summary>
    /// Switches a book's status and clears the fields that no longer apply, so the saved file
    /// never carries a finish date on an unfinished book or a reason on a book that wasn't dropped.
    /// The rating is independent of status and is never touched.
    /// </summary>
    public static void Apply(Book book, ReadingStatus status)
    {
        book.Status = status;
        if (!ShowsStarted(status))
            book.StartedAt = null;
        if (!ShowsFinished(status))
            book.FinishedAt = null;
        if (!ShowsReason(status))
            book.AbandonedReason = null;
    }
}
