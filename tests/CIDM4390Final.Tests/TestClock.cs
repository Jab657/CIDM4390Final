namespace CIDM4390Final.Tests;

/// <summary>
/// A clock that stands still at whatever time a test sets, so date rules such as the
/// submission window give the same answer on every run.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset _utcNow = new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;

    public void Advance(TimeSpan by) => _utcNow += by;
}
