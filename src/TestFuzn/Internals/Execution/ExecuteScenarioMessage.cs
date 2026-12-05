using System.Diagnostics;

namespace Fuzn.TestFuzn.Internals.Execution;

internal class ExecuteScenarioMessage
{
    public Guid MessageId { get; set; }
    public Scenario Scenario { get; }
    public string ScenarioName => Scenario.Name;
    public bool IsWarmup { get; }
    public string? Stage { get; }
    public long EnqueuedTimestamp { get; } = Stopwatch.GetTimestamp();

    public ExecuteScenarioMessage(Scenario scenario, ILoadConfiguration simulation)
    {
        MessageId = Guid.NewGuid();
        Scenario = scenario;
        IsWarmup = simulation.IsWarmup;
        Stage = simulation.Stage;
    }
}
