using Fuzn.TestFuzn.Internals.Asserts;

namespace Fuzn.TestFuzn;

/// <summary>
/// Declares asserts on the statistics of the ok or the failed iterations, or step runs.
/// </summary>
/// <typeparam name="TParent">The type of the asserts that own these, returned for method chaining.</typeparam>
public sealed class LoadStatsAsserts<TParent>
{
    internal delegate TParent AddAssert(string label, Func<LoadStats, double> read, double? max, double? min, double? equal, int? afterIterations, LoadAssertUnit unit);

    private readonly string _prefix;
    private readonly AddAssert _add;

    internal LoadStatsAsserts(string prefix, AddAssert add)
    {
        _prefix = prefix;
        _add = add;
    }

    /// <summary>
    /// Asserts on the number of iterations, or of step runs.
    /// </summary>
    /// <param name="max">The highest count that passes.</param>
    /// <param name="min">The lowest count that passes.</param>
    /// <param name="equal">The only count that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent Count(int? max = null, int? min = null, int? equal = null, int? afterIterations = null)
    {
        return _add(_prefix + " count", stats => stats.Count, max, min, equal, afterIterations, LoadAssertUnit.Count);
    }

    /// <summary>
    /// Asserts on the number of iterations, or of step runs, per second.
    /// </summary>
    /// <param name="max">The highest number that passes.</param>
    /// <param name="min">The lowest number that passes.</param>
    /// <param name="equal">The only number that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent PerSecond(double? max = null, double? min = null, double? equal = null, int? afterIterations = null)
    {
        return _add(_prefix + " per second", stats => stats.PerSecond, max, min, equal, afterIterations, LoadAssertUnit.Number);
    }

    /// <summary>
    /// Asserts on the shortest duration.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationMin(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("min", stats => stats.DurationMin, max, min, equal, afterIterations);
    }

    /// <summary>
    /// Asserts on the longest duration.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationMax(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("max", stats => stats.DurationMax, max, min, equal, afterIterations);
    }

    /// <summary>
    /// Asserts on the mean (average) duration.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationMean(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("mean", stats => stats.DurationMean, max, min, equal, afterIterations);
    }

    /// <summary>
    /// Asserts on the standard deviation of the durations.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationStandardDeviation(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("std dev", stats => stats.DurationStandardDeviation, max, min, equal, afterIterations);
    }

    /// <summary>
    /// Asserts on the median (50th percentile) duration.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationMedian(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("median", stats => stats.DurationMedian, max, min, equal, afterIterations);
    }

    /// <summary>
    /// Asserts on the 75th percentile duration.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationPercentile75(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("P75", stats => stats.DurationPercentile75, max, min, equal, afterIterations);
    }

    /// <summary>
    /// Asserts on the 90th percentile duration.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationPercentile90(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("P90", stats => stats.DurationPercentile90, max, min, equal, afterIterations);
    }

    /// <summary>
    /// Asserts on the 95th percentile duration.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationPercentile95(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("P95", stats => stats.DurationPercentile95, max, min, equal, afterIterations);
    }

    /// <summary>
    /// Asserts on the 99th percentile duration.
    /// </summary>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The asserts that own these, for method chaining.</returns>
    public TParent DurationPercentile99(TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        return Duration("P99", stats => stats.DurationPercentile99, max, min, equal, afterIterations);
    }

    private TParent Duration(string label, Func<LoadStats, TimeSpan> read, TimeSpan? max, TimeSpan? min, TimeSpan? equal, int? afterIterations)
    {
        return _add(_prefix + " " + label, stats => read(stats).TotalMilliseconds, LoadAssertFactory.Milliseconds(max), LoadAssertFactory.Milliseconds(min),
            LoadAssertFactory.Milliseconds(equal), afterIterations, LoadAssertUnit.Duration);
    }
}
