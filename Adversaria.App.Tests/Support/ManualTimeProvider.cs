namespace Adversaria.App.Tests.Support;

/// <summary>A <see cref="TimeProvider"/> whose clock only moves when a test advances it.</summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    /// <summary>Starts the clock at 2026-10-23T12:00:00Z.</summary>
    public ManualTimeProvider() =>
        _now = new DateTimeOffset(new DateTime(2026, 10, 23, 12, 0, 0, DateTimeKind.Utc));

    /// <summary>Returns the current manual time.</summary>
    public override DateTimeOffset GetUtcNow() => _now;

    /// <summary>Moves the clock forward.</summary>
    public void Advance(TimeSpan by) => _now += by;
}
