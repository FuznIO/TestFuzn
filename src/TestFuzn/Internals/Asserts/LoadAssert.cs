using System.Globalization;

namespace Fuzn.TestFuzn.Internals.Asserts;

internal enum LoadAssertPhase
{
    WhileWarmingUp,
    WhileRunning,
    WhenDone
}

internal enum LoadAssertKind
{
    Stat,
    Value,
    IsTrue
}

internal enum LoadAssertOutcome
{
    NotChecked,
    Passed,
    Failed
}

internal class LoadAssertCheck
{
    public double? Value { get; set; }
    public string? ValueText { get; set; }
    public string? Error { get; set; }
}

internal class LoadAssert
{
    public LoadAssertPhase Phase { get; set; }
    public LoadAssertKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string? Stage { get; set; }
    public string? Step { get; set; }
    public string Limit { get; set; } = "";
    public int? AfterIterations { get; set; }
    public Func<object, LoadAssertCheck> Evaluate { get; set; } = _ => new LoadAssertCheck();
    public LoadAssertOutcome Outcome { get; set; }
    public double? Value { get; set; }
    public string? ValueText { get; set; }
    public string? Error { get; set; }
    public TimeSpan? FailedAt { get; set; }
    public bool StoppedRun { get; set; }

    public LoadAssertResult ToResult()
    {
        return new LoadAssertResult
        {
            Phase = Phase.ToString(),
            Kind = Kind.ToString(),
            Name = Name,
            Limit = Limit,
            Value = Value,
            ValueText = ValueText,
            Outcome = Outcome.ToString(),
            Error = Error,
            FailedAtSeconds = FailedAt != null ? FailedAt.Value.TotalSeconds : null,
            StoppedRun = StoppedRun
        };
    }
}

internal class LoadAssertResult
{
    public string Phase { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string Limit { get; set; } = "";
    public double? Value { get; set; }
    public string? ValueText { get; set; }
    public string Outcome { get; set; } = "";
    public string? Error { get; set; }
    public double? FailedAtSeconds { get; set; }
    public bool StoppedRun { get; set; }

    public bool IsFailed => Outcome == nameof(LoadAssertOutcome.Failed);
    public bool IsPassed => Outcome == nameof(LoadAssertOutcome.Passed);

    public string OutcomeText()
    {
        if (IsFailed)
            return "Failed";
        if (IsPassed)
            return "Passed";
        return "Not checked";
    }

    public static string PhaseText(string phase)
    {
        if (phase == nameof(LoadAssertPhase.WhileWarmingUp))
            return "While warming up";
        if (phase == nameof(LoadAssertPhase.WhileRunning))
            return "While running";
        return "When done";
    }

    public static string HookName(string phase)
    {
        return "Assert" + phase;
    }
}

internal enum LoadAssertUnit
{
    Count,
    Rate,
    Number,
    Duration
}

internal static class LoadAssertFormat
{
    public static string Text(double value, LoadAssertUnit unit)
    {
        if (unit == LoadAssertUnit.Count)
            return value.ToString("0", CultureInfo.InvariantCulture);
        if (unit == LoadAssertUnit.Rate)
            return (value * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%";
        if (unit == LoadAssertUnit.Duration)
        {
            if (Math.Abs(value) >= 1000)
                return (value / 1000).ToString("0.##", CultureInfo.InvariantCulture) + " s";
            return value.ToString("0.#", CultureInfo.InvariantCulture) + " ms";
        }
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
