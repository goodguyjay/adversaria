namespace Adversaria.Core.Tests.Support;

/// <summary>A <see cref="TimeProvider"/> whose clock only moves when a test advances it.</summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    /// <summary>Starts the clock at a fixed UTC instant.</summary>
    public ManualTimeProvider(DateTime startUtc) => _now = new DateTimeOffset(startUtc);

    /// <summary>Starts the clock at 2026-10-23T00:00:00Z.</summary>
    public ManualTimeProvider()
        : this(new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc)) { }

    /// <summary>Returns the current manual time.</summary>
    public override DateTimeOffset GetUtcNow() => _now;

    /// <summary>Moves the clock forward.</summary>
    public void Advance(TimeSpan by) => _now += by;
}
