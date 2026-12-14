namespace Fuzn.TestFuzn;

/// <summary>
/// Provides the count of the ok or the failed warmup iterations.
/// </summary>
public class WarmupLoadStats
{
    /// <summary>
    /// Gets the number of warmup iterations.
    /// </summary>
    public int Count { get; }

    internal WarmupLoadStats(int count)
    {
        Count = count;
    }
}
