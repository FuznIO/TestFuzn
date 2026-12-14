using Fuzn.TestFuzn.Internals.Asserts;

namespace Fuzn.TestFuzn;

/// <summary>
/// Declares the asserts of a load test on a set of statistics. Every assert shows in the reports with its limit, value and result.
/// </summary>
/// <typeparam name="TSelf">The type of the asserts, returned for method chaining.</typeparam>
/// <typeparam name="TStats">The type of the statistics that the asserts read.</typeparam>
public abstract class LoadAsserts<TSelf, TStats>
    where TSelf : LoadAsserts<TSelf, TStats>
{
    private readonly Func<TStats, LoadAssertStatsView> _view;

    internal LoadAssertScope Scope { get; }

    /// <summary>
    /// Asserts on the statistics of the ok iterations, or of the ok step runs.
    /// </summary>
    public LoadStatsAsserts<TSelf> Ok { get; }

    /// <summary>
    /// Asserts on the statistics of the failed iterations, or of the failed step runs.
    /// </summary>
    public LoadStatsAsserts<TSelf> Failed { get; }

    internal LoadAsserts(LoadAssertScope scope, Func<TStats, LoadAssertStatsView> view)
    {
        Scope = scope;
        _view = view;
        Ok = new LoadStatsAsserts<TSelf>("Ok", (label, read, max, min, equal, afterIterations, unit) =>
            AddStat(label, stats => read(_view(stats).Ok), max, min, equal, afterIterations, unit));
        Failed = new LoadStatsAsserts<TSelf>("Failed", (label, read, max, min, equal, afterIterations, unit) =>
            AddStat(label, stats => read(_view(stats).Failed), max, min, equal, afterIterations, unit));
    }

    /// <summary>
    /// Asserts on the number of iterations, or of step runs.
    /// </summary>
    /// <param name="max">The highest count that passes.</param>
    /// <param name="min">The lowest count that passes.</param>
    /// <param name="equal">The only count that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public TSelf Count(int? max = null, int? min = null, int? equal = null, int? afterIterations = null)
    {
        return AddStat("Count", stats => _view(stats).Count, max, min, equal, afterIterations, LoadAssertUnit.Count);
    }

    /// <summary>
    /// Asserts on the share of ok iterations, or of ok step runs (0.0 to 1.0).
    /// </summary>
    /// <param name="max">The highest share that passes.</param>
    /// <param name="min">The lowest share that passes.</param>
    /// <param name="equal">The only share that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public TSelf OkRate(double? max = null, double? min = null, double? equal = null, int? afterIterations = null)
    {
        return AddStat("Ok rate", stats => _view(stats).OkRate, max, min, equal, afterIterations, LoadAssertUnit.Rate);
    }

    /// <summary>
    /// Asserts on the share of failed iterations, or of failed step runs (0.0 to 1.0).
    /// </summary>
    /// <param name="max">The highest share that passes.</param>
    /// <param name="min">The lowest share that passes.</param>
    /// <param name="equal">The only share that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public TSelf FailedRate(double? max = null, double? min = null, double? equal = null, int? afterIterations = null)
    {
        return AddStat("Failed rate", stats => _view(stats).FailedRate, max, min, equal, afterIterations, LoadAssertUnit.Rate);
    }

    /// <summary>
    /// Asserts on a number that your code returns. The reports show the name, the limit and the number.
    /// </summary>
    /// <param name="name">The name of the assert in the reports.</param>
    /// <param name="value">Returns the number to check.</param>
    /// <param name="max">The highest number that passes.</param>
    /// <param name="min">The lowest number that passes.</param>
    /// <param name="equal">The only number that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public TSelf Value(string name, Func<TStats, double> value, double? max = null, double? min = null, double? equal = null, int? afterIterations = null)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        Scope.Asserts.Add(LoadAssertFactory.Number(Scope, LoadAssertKind.Value, LoadAssertFactory.ValueName(Scope, name), value, max, min, equal, afterIterations, LoadAssertUnit.Number));
        return (TSelf)this;
    }

    /// <summary>
    /// Asserts on a duration that your code returns. The reports show the name, the limit and the duration.
    /// </summary>
    /// <param name="name">The name of the assert in the reports.</param>
    /// <param name="value">Returns the duration to check.</param>
    /// <param name="max">The longest duration that passes.</param>
    /// <param name="min">The shortest duration that passes.</param>
    /// <param name="equal">The only duration that passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public TSelf Value(string name, Func<TStats, TimeSpan> value, TimeSpan? max = null, TimeSpan? min = null, TimeSpan? equal = null, int? afterIterations = null)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        Scope.Asserts.Add(LoadAssertFactory.Number<TStats>(Scope, LoadAssertKind.Value, LoadAssertFactory.ValueName(Scope, name), stats => value(stats).TotalMilliseconds,
            LoadAssertFactory.Milliseconds(max), LoadAssertFactory.Milliseconds(min), LoadAssertFactory.Milliseconds(equal), afterIterations, LoadAssertUnit.Duration));
        return (TSelf)this;
    }

    /// <summary>
    /// Asserts that your code returns true. It fails when the code returns false or throws an exception.
    /// </summary>
    /// <param name="name">The name of the assert in the reports.</param>
    /// <param name="check">Returns true when the assert passes.</param>
    /// <param name="afterIterations">The assert is checked only when its statistics have at least this many iterations.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public TSelf IsTrue(string name, Func<TStats, bool> check, int? afterIterations = null)
    {
        Scope.Asserts.Add(LoadAssertFactory.IsTrue(Scope, name, check, afterIterations));
        return (TSelf)this;
    }

    private TSelf AddStat(string label, Func<TStats, double> read, double? max, double? min, double? equal, int? afterIterations, LoadAssertUnit unit)
    {
        Scope.Asserts.Add(LoadAssertFactory.Number(Scope, LoadAssertKind.Stat, label, read, max, min, equal, afterIterations, unit));
        return (TSelf)this;
    }
}

/// <summary>
/// Declares the asserts on the statistics of a load test scenario.
/// </summary>
public sealed class ScenarioAsserts : LoadAsserts<ScenarioAsserts, ScenarioStats>
{
    internal ScenarioAsserts(LoadAssertScope scope)
        : base(scope, stats => new LoadAssertStatsView(stats.Count, stats.Ok, stats.Failed, stats.OkRate, stats.FailedRate))
    {
    }

    /// <summary>
    /// Declares asserts on the statistics of one stage.
    /// </summary>
    /// <param name="name">The name of the stage.</param>
    /// <param name="asserts">Adds the asserts of the stage.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public ScenarioAsserts Stage(string name, Action<StageAsserts> asserts)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A stage needs a name.", nameof(name));
        if (asserts == null)
            throw new ArgumentNullException(nameof(asserts));
        asserts(new StageAsserts(Scope.InStage(name)));
        return this;
    }

    /// <summary>
    /// Declares asserts on the statistics of one step.
    /// </summary>
    /// <param name="name">The name of the step.</param>
    /// <param name="asserts">Adds the asserts of the step.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public ScenarioAsserts Step(string name, Action<StepAsserts> asserts)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A step needs a name.", nameof(name));
        if (asserts == null)
            throw new ArgumentNullException(nameof(asserts));
        asserts(new StepAsserts(Scope.InStep(name)));
        return this;
    }
}

/// <summary>
/// Declares the asserts on the statistics of one stage of a load test scenario.
/// </summary>
public sealed class StageAsserts : LoadAsserts<StageAsserts, StageStats>
{
    internal StageAsserts(LoadAssertScope scope)
        : base(scope, stats => new LoadAssertStatsView(stats.Count, stats.Ok, stats.Failed, stats.OkRate, stats.FailedRate))
    {
    }

    /// <summary>
    /// Declares asserts on the statistics of one step in the stage.
    /// </summary>
    /// <param name="name">The name of the step.</param>
    /// <param name="asserts">Adds the asserts of the step.</param>
    /// <returns>The current asserts for method chaining.</returns>
    public StageAsserts Step(string name, Action<StepAsserts> asserts)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A step needs a name.", nameof(name));
        if (asserts == null)
            throw new ArgumentNullException(nameof(asserts));
        asserts(new StepAsserts(Scope.InStep(name)));
        return this;
    }
}

/// <summary>
/// Declares the asserts on the statistics of one step.
/// </summary>
public sealed class StepAsserts : LoadAsserts<StepAsserts, StepStats>
{
    internal StepAsserts(LoadAssertScope scope)
        : base(scope, stats => new LoadAssertStatsView(stats.Count, stats.Ok, stats.Failed, stats.OkRate, stats.FailedRate))
    {
    }
}
