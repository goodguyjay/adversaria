using Adversaria.Core.Model;

namespace Adversaria.Core.Greetings;

/// <summary>The broad kinds of greeting; each kind has its own weight in the draw.</summary>
public enum GreetingCategory
{
    /// <summary>Time-of-day hellos ("Good morning").</summary>
    Time,

    /// <summary>Gentle, generic prompts ("What are you reading today?").</summary>
    Soft,

    /// <summary>Remarks about one specific book in the user's library.</summary>
    Book,

    /// <summary>Rare sarcastic or silly lines, shown well under one percent of the time.</summary>
    Easter,
}

/// <summary>A part of the day, derived from the user's local clock.</summary>
public enum DayPeriod
{
    Morning,
    Afternoon,
    Evening,
    Night,
}

/// <summary>
/// One greeting line. Placeholders: <c>{,name}</c> becomes ", Jay" or nothing when no name is
/// set. <c>{book}</c> and <c>{author}</c> are filled from the chosen book.
/// </summary>
/// <param name="Category">Which category's weight this template competes under.</param>
/// <param name="Text">The template text with placeholders.</param>
/// <param name="Weight">Relative weight among the templates of the same category.</param>
/// <param name="Period">For <see cref="GreetingCategory.Time"/>: the part of day it fits.</param>
/// <param name="BookStatus">For <see cref="GreetingCategory.Book"/>: the status the book must have.</param>
public sealed record GreetingTemplate(
    GreetingCategory Category,
    string Text,
    double Weight = 1,
    DayPeriod? Period = null,
    ReadingStatus? BookStatus = null
);

/// <summary>The built-in dictionary of greetings and the weight of each category.</summary>
public static class GreetingCatalog
{
    /// <summary>
    /// Category weights. Easter eggs are tuned so they appear roughly 0.5–1% of the time
    /// depending on which other categories are available.
    /// </summary>
    public static IReadOnlyDictionary<GreetingCategory, double> CategoryWeights { get; } =
        new Dictionary<GreetingCategory, double>
        {
            [GreetingCategory.Time] = 50,
            [GreetingCategory.Soft] = 22,
            [GreetingCategory.Book] = 27,
            [GreetingCategory.Easter] = 0.6,
        };

    public static IReadOnlyList<GreetingTemplate> Templates { get; } =
    [
        // Time of day
        Time(DayPeriod.Morning, "Good morning{,name}!", 4),
        Time(DayPeriod.Morning, "Mornin'{,name}. Coffee ready yet?.", 2),
        Time(DayPeriod.Morning, "Rise and read{,name}.", 1.5),
        Time(DayPeriod.Morning, "Good morning{,name}. The pages are awake.", 1),
        Time(DayPeriod.Morning, "Early start{,name}? Nice.", 1),
        Time(DayPeriod.Morning, "Starting already{,name}? That's some amazing dedication.", 1),
        Time(DayPeriod.Afternoon, "Good afternoon{,name}!", 4),
        Time(DayPeriod.Afternoon, "Afternoon{,name}. Perfect light for a chapter or two.", 2),
        Time(DayPeriod.Afternoon, "Good afternoon{,name}. Lunch break read?", 1.5),
        Time(DayPeriod.Afternoon, "Hello again{,name}. Plenty of afternoon left for pages.", 1),
        Time(DayPeriod.Evening, "Good evening{,name}!", 4),
        Time(DayPeriod.Evening, "Evenin'{,name}. Time to unwind with a book.", 2),
        Time(DayPeriod.Evening, "Good evening{,name}. The best chapters happen after dinner.", 1.5),
        Time(DayPeriod.Evening, "Settling in for the evening{,name}?", 1),
        Time(DayPeriod.Night, "Still up{,name}?", 3),
        Time(DayPeriod.Night, "Good night{,name}... or just one more chapter?", 2),
        Time(
            DayPeriod.Night,
            "Late-night reading{,name}? Are you trying to like, ruminate all night?.",
            1.5
        ),
        Time(DayPeriod.Night, "The night shift of readers welcomes you{,name}.", 1),
        // Soft prompts
        Soft("What are you reading today{,name}?", 4),
        Soft("Back for more{,name}?", 3),
        Soft("Ready to pick up where you left off{,name}?", 3),
        Soft("Welcome back{,name}.", 2),
        Soft("What's on the shelf today{,name}?", 2),
        Soft("Anything good lately{,name}?", 2),
        Soft("How's the reading going{,name}?", 2),
        Soft("Let's find your next page{,name}.", 1),
        Soft("Your library missed you{,name}.", 1),
        // About a specific book
        About(ReadingStatus.Reading, "Did you finish {book}?", 3),
        About(ReadingStatus.Reading, "Still on {book}{,name}?", 2),
        About(ReadingStatus.Reading, "How far into {book} are you now?", 2),
        About(ReadingStatus.Reading, "{book}: love it or just tolerating it?", 1),
        About(ReadingStatus.Reading, "More {author} today{,name}?", 1.5),
        About(ReadingStatus.Finished, "Still thinking about {book}{,name}?", 2),
        About(ReadingStatus.Finished, "{book}. Would you read it again?", 2),
        About(ReadingStatus.Finished, "Any new thoughts on {book}?", 1),
        About(ReadingStatus.Finished, "Time for another {author}{,name}?", 1),
        About(ReadingStatus.Planned, "Is {book} ever going to leave the planned pile?", 2),
        About(ReadingStatus.Planned, "{book} is waiting patiently{,name}.", 2),
        About(ReadingStatus.Planned, "Today could be the day for {book}.", 1.5),
        About(ReadingStatus.Planned, "Isn't it time to start {book}?", 1),
        About(ReadingStatus.Abandoned, "Yeah, I wasn't a fan of {book} either.", 3),
        About(ReadingStatus.Abandoned, "Not giving {book} another chance?", 2),
        About(ReadingStatus.Abandoned, "{book}: gone, but not forgotten.", 1),
        About(ReadingStatus.Abandoned, "Still mad at {book}{,name}?", 1),
        // Easter eggs
        Egg("Less reading, more partying.", 2),
        Egg("Stop using drugs. Leave them to me.", 2),
        Egg("How do I spell strawberry?", 2),
        Egg("How did you get in here?", 1.5),
        Egg("This is my very first vibe coded app. Do you like it? (no) or (n)", 1.5),
        Egg("I can't read.", 1),
        Egg("Shouldn't you be doing something else? Stop procrastinating.", 1),
        Egg("Insert generic AI quote", 1),
        Egg("I hate quirky apps.", 1),
        Egg("Reading is just hallucinating with extra steps.", 1),
        Egg("Violence is not the answer. It's the question. The answer is yes", 1),
        Egg("Have the AI bubble burst yet?", 1),
        Egg("Another book? Bold of you to assume you'll finish it.", 1.5),
        Egg("Have you considered touching some grass?", 1),
        Egg("Sometimes I read just out of spite.", 0.5),
        Egg("TL;DR?", 0.5),
    ];

    /// <summary>Creates a time-of-day template.</summary>
    private static GreetingTemplate Time(DayPeriod period, string text, double weight) =>
        new(GreetingCategory.Time, text, weight, Period: period);

    /// <summary>Creates a soft-prompt template.</summary>
    private static GreetingTemplate Soft(string text, double weight) =>
        new(GreetingCategory.Soft, text, weight);

    /// <summary>Creates a template about a book with the given status.</summary>
    private static GreetingTemplate About(ReadingStatus status, string text, double weight) =>
        new(GreetingCategory.Book, text, weight, BookStatus: status);

    /// <summary>Creates an easter-egg template.</summary>
    private static GreetingTemplate Egg(string text, double weight) =>
        new(GreetingCategory.Easter, text, weight);
}
