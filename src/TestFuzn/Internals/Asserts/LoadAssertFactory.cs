namespace Fuzn.TestFuzn.Internals.Asserts;

internal static class LoadAssertFactory
{
    public static LoadAssert Number<TStats>(LoadAssertScope scope, LoadAssertKind kind, string label, Func<TStats, double> read,
        double? max, double? min, double? equal, int? afterIterations, LoadAssertUnit unit)
    {
        var name = scope.NameOf(label);
        if (max == null && min == null && equal == null)
            throw new ArgumentException($"The assert '{name}' in {LoadAssertResult.HookName(scope.Phase.ToString())} has no limit. Set max, min or equal.");
        if (equal != null && (max != null || min != null))
            throw new ArgumentException($"The assert '{name}' in {LoadAssertResult.HookName(scope.Phase.ToString())} has equal and also max or min. Use equal alone.");
        CheckAfterIterations(scope, name, afterIterations);

        var limits = new List<string>();
        if (min != null)
            limits.Add("min " + LoadAssertFormat.Text(min.Value, unit));
        if (max != null)
            limits.Add("max " + LoadAssertFormat.Text(max.Value, unit));
        if (equal != null)
            limits.Add("equal " + LoadAssertFormat.Text(equal.Value, unit));

        return new LoadAssert
        {
            Phase = scope.Phase,
            Kind = kind,
            Name = name,
            Stage = scope.Stage,
            Step = scope.Step,
            Limit = string.Join(", ", limits),
            AfterIterations = afterIterations,
            Evaluate = stats =>
            {
                var value = read((TStats)stats);
                var text = LoadAssertFormat.Text(value, unit);
                var check = new LoadAssertCheck { Value = value, ValueText = text };
                if (max != null && value > max.Value)
                    check.Error = $"{text} is over max {LoadAssertFormat.Text(max.Value, unit)}";
                else if (min != null && value < min.Value)
                    check.Error = $"{text} is under min {LoadAssertFormat.Text(min.Value, unit)}";
                else if (equal != null && value != equal.Value)
                    check.Error = $"{text} is not equal to {LoadAssertFormat.Text(equal.Value, unit)}";
                return check;
            }
        };
    }

    public static LoadAssert IsTrue<TStats>(LoadAssertScope scope, string name, Func<TStats, bool> check, int? afterIterations)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException($"An IsTrue assert in {LoadAssertResult.HookName(scope.Phase.ToString())} needs a name.");
        if (check == null)
            throw new ArgumentNullException(nameof(check));
        var fullName = scope.NameOf(name);
        CheckAfterIterations(scope, fullName, afterIterations);

        return new LoadAssert
        {
            Phase = scope.Phase,
            Kind = LoadAssertKind.IsTrue,
            Name = fullName,
            Stage = scope.Stage,
            Step = scope.Step,
            Limit = "true",
            AfterIterations = afterIterations,
            Evaluate = stats =>
            {
                var isTrue = check((TStats)stats);
                var result = new LoadAssertCheck { Value = isTrue ? 1 : 0, ValueText = isTrue ? "true" : "false" };
                if (!isTrue)
                    result.Error = "returned false";
                return result;
            }
        };
    }

    public static string ValueName(LoadAssertScope scope, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException($"A Value assert in {LoadAssertResult.HookName(scope.Phase.ToString())} needs a name.");
        return name;
    }

    public static double? Milliseconds(TimeSpan? duration)
    {
        if (duration == null)
            return null;
        return duration.Value.TotalMilliseconds;
    }

    private static void CheckAfterIterations(LoadAssertScope scope, string name, int? afterIterations)
    {
        if (afterIterations != null && afterIterations.Value < 1)
            throw new ArgumentException($"The assert '{name}' in {LoadAssertResult.HookName(scope.Phase.ToString())} has afterIterations {afterIterations.Value}. It must be 1 or more.");
    }
}

internal class LoadAssertScope
{
    public LoadAssertPhase Phase { get; }
    public string? Stage { get; }
    public string? Step { get; }
    public List<LoadAssert> Asserts { get; }

    public LoadAssertScope(LoadAssertPhase phase, List<LoadAssert> asserts, string? stage = null, string? step = null)
    {
        Phase = phase;
        Asserts = asserts;
        Stage = stage;
        Step = step;
    }

    public LoadAssertScope InStage(string stage)
    {
        return new LoadAssertScope(Phase, Asserts, stage, null);
    }

    public LoadAssertScope InStep(string step)
    {
        return new LoadAssertScope(Phase, Asserts, Stage, step);
    }

    public string NameOf(string label)
    {
        var name = label;
        if (Step != null)
            name = "Step " + Step + " - " + name;
        if (Stage != null)
            name = "Stage " + Stage + " - " + name;
        return name;
    }
}

internal readonly record struct LoadAssertStatsView(int Count, LoadStats Ok, LoadStats Failed, double OkRate, double FailedRate);
