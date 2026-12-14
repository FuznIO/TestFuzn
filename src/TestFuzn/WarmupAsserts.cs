using Fuzn.TestFuzn.Internals.Asserts;

namespace Fuzn.TestFuzn;

/// <summary>
/// Declares the asserts on the statistics of the warmup phase. Warmup has counts and rates only.
/// </summary>
public sealed class WarmupAsserts
{
    private readonly LoadAssertScope _scope;

    /// <summary>
    /// Asserts on the ok warmup iterations.
    /// </summary>
    public WarmupLoadStatsAsserts Ok { get; }

    /// <summary>
    /// Asserts on the failed warmup iterations.
    /// </summary>
    public WarmupLoadStatsAsserts Failed { get; }

    internal WarmupAsserts(LoadAssertScope scope)
    {
        _scope = scope;
        Ok = new WarmupLoadStatsAsserts(this, "Ok", stats => stats.Ok);
        Failed = new WarmupLoadStatsAsserts(this, "Failed", stats => stats.Failed);
    }

    /// <summary>
    /// Asserts on the number of warmup iterations.
    /// </summary>
    /// <param name="max">The highest count that passes.</param>
    /// <param name="min">The lowest count that passes.</param>
    /// <param name="equal">The only count that passes.</param>
    /// <param name="afterIterations">The assert is checked only when the warmup has at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public WarmupAsserts Count(int? max = null, int? min = null, int? equal = null, int? afterIterations = null)
    {
        return AddStat("Count", stats => stats.Count, max, min, equal, afterIterations, LoadAssertUnit.Count);
    }

    /// <summary>
    /// Asserts on the share of ok warmup iterations (0.0 to 1.0).
    /// </summary>
    /// <param name="max">The highest share that passes.</param>
    /// <param name="min">The lowest share that passes.</param>
    /// <param name="equal">The only share that passes.</param>
    /// <param name="afterIterations">The assert is checked only when the warmup has at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public WarmupAsserts OkRate(double? max = null, double? min = null, double? equal = null, int? afterIterations = null)
    {
        return AddStat("Ok rate", stats => stats.OkRate, max, min, equal, afterIterations, LoadAssertUnit.Rate);
    }

    /// <summary>
    /// Asserts on the share of failed warmup iterations (0.0 to 1.0).
    /// </summary>
    /// <param name="max">The highest share that passes.</param>
    /// <param name="min">The lowest share that passes.</param>
    /// <param name="equal">The only share that passes.</param>
    /// <param name="afterIterations">The assert is checked only when the warmup has at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public WarmupAsserts FailedRate(double? max = null, double? min = null, double? equal = null, int? afterIterations = null)
    {
        return AddStat("Failed rate", stats => stats.FailedRate, max, min, equal, afterIterations, LoadAssertUnit.Rate);
    }

    /// <summary>
    /// Asserts on a number that your code returns. The reports show the name, the limit and the number.
    /// </summary>
    /// <param name="name">The name of the assert in the reports.</param>
    /// <param name="value">Returns the number to check.</param>
    /// <param name="max">The highest number that passes.</param>
    /// <param name="min">The lowest number that passes.</param>
    /// <param name="equal">The only number that passes.</param>
    /// <param name="afterIterations">The assert is checked only when the warmup has at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public WarmupAsserts Value(string name, Func<WarmupStats, double> value, double? max = null, double? min = null, double? equal = null, int? afterIterations = null)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        _scope.Asserts.Add(LoadAssertFactory.Number(_scope, LoadAssertKind.Value, LoadAssertFactory.ValueName(_scope, name), value, max, min, equal, afterIterations, LoadAssertUnit.Number));
        return this;
    }

    /// <summary>
    /// Asserts on a duration that your code returns. The reports show the name, the limit and the duration.
    /// </summary>
    /// <param name="name">The name of the assert in the reports.</param>
    /// <param name="value">Returns the duration to check.</param>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when the warmup has at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public WarmupAsserts Value(string name, Func<WarmupStats, TimeSpan> value, TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        _scope.Asserts.Add(LoadAssertFactory.Number<WarmupStats>(_scope, LoadAssertKind.Value, LoadAssertFactory.ValueName(_scope, name), stats => value(stats).TotalMilliseconds,
            LoadAssertFactory.Milliseconds(max), LoadAssertFactory.Milliseconds(min), LoadAssertFactory.Milliseconds(equal), afterIterations, LoadAssertUnit.Duration));
        return this;
    }

    /// <summary>
    /// Asserts that your code returns true. It fails when the code returns false or throws an exception.
    /// </summary>
    /// <param name="name">The name of the assert in the reports.</param>
    /// <param name="check">Returns true when the assert passes.</param>
    /// <param name="afterIterations">The assert is checked only when the warmup has at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public WarmupAsserts IsTrue(string name, Func<WarmupStats, bool> check, int? afterIterations = null)
    {
        _scope.Asserts.Add(LoadAssertFactory.IsTrue(_scope, name, check, afterIterations));
        return this;
    }

    internal WarmupAsserts AddStat(string label, Func<WarmupStats, double> read, double? max, double? min, double? equal, int? afterIterations, LoadAssertUnit unit)
    {
        _scope.Asserts.Add(LoadAssertFactory.Number(_scope, LoadAssertKind.Stat, label, read, max, min, equal, afterIterations, unit));
        return this;
    }
}

/// <summary>
/// Declares asserts on the count of the ok or the failed warmup iterations.
/// </summary>
public sealed class WarmupLoadStatsAsserts
{
    private readonly WarmupAsserts _parent;
    private readonly string _prefix;
    private readonly Func<WarmupStats, WarmupLoadStats> _stats;

    internal WarmupLoadStatsAsserts(WarmupAsserts parent, string prefix, Func<WarmupStats, WarmupLoadStats> stats)
    {
        _parent = parent;
        _prefix = prefix;
        _stats = stats;
    }

    /// <summary>
    /// Asserts on the number of warmup iterations.
    /// </summary>
    /// <param name="max">The highest count that passes.</param>
    /// <param name="min">The lowest count that passes.</param>
    /// <param name="equal">The only count that passes.</param>
    /// <param name="afterIterations">The assert is checked only when the warmup has at least this many iterations.</param>
    /// <returns>The warmup asserts for method chaining.</returns>
    public WarmupAsserts Count(int? max = null, int? min = null, int? equal = null, int? afterIterations = null)
    {
        return _parent.AddStat(_prefix + " count", stats => _stats(stats).Count, max, min, equal, afterIterations, LoadAssertUnit.Count);
    }
}
