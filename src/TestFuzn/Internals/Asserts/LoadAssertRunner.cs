using Fuzn.TestFuzn.Contracts.Results.Load;
using Fuzn.TestFuzn.Internals.Results.Load;

namespace Fuzn.TestFuzn.Internals.Asserts;

internal static class LoadAssertRunner
{
    public static async Task Build(Scenario scenario, Func<string, ScenarioContext> createContext)
    {
        scenario.Asserts.Clear();

        if (scenario.AssertWhileWarmingUpAction != null)
            await scenario.AssertWhileWarmingUpAction(createContext("AssertWhileWarmingUp"), new WarmupAsserts(new LoadAssertScope(LoadAssertPhase.WhileWarmingUp, scenario.Asserts)));
        if (scenario.AssertWhileRunningAction != null)
            await scenario.AssertWhileRunningAction(createContext("AssertWhileRunning"), new ScenarioAsserts(new LoadAssertScope(LoadAssertPhase.WhileRunning, scenario.Asserts)));
        if (scenario.AssertWhenDoneAction != null)
            await scenario.AssertWhenDoneAction(createContext("AssertWhenDone"), new ScenarioAsserts(new LoadAssertScope(LoadAssertPhase.WhenDone, scenario.Asserts)));

        var stages = scenario.SimulationsInternal
            .Select(simulation => simulation.Stage)
            .OfType<string>()
            .Distinct()
            .ToList();

        foreach (var assert in scenario.Asserts)
        {
            if (assert.Stage != null && !stages.Contains(assert.Stage))
                throw new InvalidOperationException($"The assert '{assert.Name}' in {LoadAssertResult.HookName(assert.Phase.ToString())} reads the stage '{assert.Stage}', but scenario '{scenario.Name}' has no stage with that name.");
        }
    }

    public static bool Has(Scenario scenario, LoadAssertPhase phase)
    {
        lock (scenario.Asserts)
            return scenario.Asserts.Any(assert => assert.Phase == phase);
    }

    public static List<LoadAssertResult> Results(Scenario scenario)
    {
        lock (scenario.Asserts)
            return scenario.Asserts.Select(assert => assert.ToResult()).ToList();
    }

    public static LoadAssertException? CheckWarmup(Scenario scenario, ScenarioLoadCollector collector, WarmupStats stats)
    {
        return Check(scenario, collector, LoadAssertPhase.WhileWarmingUp, _ => (stats, stats.Count), stats.Elapsed, true);
    }

    public static LoadAssertException? CheckWhileRunning(Scenario scenario, ScenarioLoadCollector collector, ScenarioLoadResult result)
    {
        var stats = new ScenarioStats(result);
        var elapsed = TimeSpan.Zero;
        if (result.MeasurementStartTime != default)
        {
            var end = result.MeasurementEndTime != default ? result.MeasurementEndTime : DateTime.UtcNow;
            elapsed = end - result.MeasurementStartTime;
        }
        return Check(scenario, collector, LoadAssertPhase.WhileRunning, assert => Scope(assert, stats), elapsed, true);
    }

    public static LoadAssertException? CheckWhenDone(Scenario scenario, ScenarioLoadCollector collector, ScenarioLoadResult result)
    {
        var stats = new ScenarioStats(result);
        return Check(scenario, collector, LoadAssertPhase.WhenDone, assert => Scope(assert, stats), null, false);
    }

    private static (object? Stats, int Count) Scope(LoadAssert assert, ScenarioStats stats)
    {
        IterationStats iterations = stats;
        if (assert.Stage != null)
        {
            var stage = stats.FindStage(assert.Stage);
            if (stage == null)
                return (null, 0);
            iterations = stage;
        }

        if (assert.Step == null)
            return (iterations, iterations.Count);

        var step = iterations.FindStep(assert.Step);
        if (step == null)
            return (null, 0);
        return (step, step.Count);
    }

    private static LoadAssertException? Check(Scenario scenario, ScenarioLoadCollector collector, LoadAssertPhase phase,
        Func<LoadAssert, (object? Stats, int Count)> scopeOf, TimeSpan? elapsed, bool stopsRun)
    {
        var failures = new List<string>();

        lock (scenario.Asserts)
        {
            foreach (var assert in scenario.Asserts)
            {
                if (assert.Phase != phase)
                    continue;

                if (assert.Outcome == LoadAssertOutcome.Failed)
                {
                    failures.Add(assert.Name + ": " + assert.Error);
                    continue;
                }

                var scope = scopeOf(assert);
                var required = phase == LoadAssertPhase.WhenDone ? 0 : 1;
                if (assert.AfterIterations != null)
                    required = assert.AfterIterations.Value;
                if (scope.Count < required)
                    continue;

                var check = Evaluate(assert, scope.Stats);
                assert.Value = check.Value;
                assert.ValueText = check.ValueText;
                if (check.Error == null)
                {
                    assert.Outcome = LoadAssertOutcome.Passed;
                    continue;
                }

                assert.Outcome = LoadAssertOutcome.Failed;
                assert.Error = check.Error;
                assert.FailedAt = elapsed;
                assert.StoppedRun = stopsRun;
                failures.Add(assert.Name + ": " + assert.Error);
            }

            collector.SetAsserts(scenario.Asserts.Select(assert => assert.ToResult()).ToList());
        }

        if (failures.Count == 0)
            return null;

        return new LoadAssertException(Message(phase, failures));
    }

    private static LoadAssertCheck Evaluate(LoadAssert assert, object? stats)
    {
        if (stats == null)
        {
            var error = assert.Step == null
                ? $"the stage '{assert.Stage}' never ran"
                : assert.Stage == null
                    ? $"no step named '{assert.Step}' ran"
                    : $"no step named '{assert.Step}' ran in the stage '{assert.Stage}'";
            return new LoadAssertCheck { Error = error };
        }

        try
        {
            return assert.Evaluate(stats);
        }
        catch (Exception ex)
        {
            return new LoadAssertCheck { Error = ex.GetType().Name + ": " + ex.Message };
        }
    }

    private static string Message(LoadAssertPhase phase, List<string> failures)
    {
        var hook = LoadAssertResult.HookName(phase.ToString());
        if (failures.Count == 1)
            return hook + " failed. " + failures[0];

        return hook + " failed." + Environment.NewLine + string.Join(Environment.NewLine, failures.Select(failure => "- " + failure));
    }
}
