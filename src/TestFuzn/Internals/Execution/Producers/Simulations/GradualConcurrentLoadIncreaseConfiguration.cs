using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

internal class GradualConcurrentLoadIncreaseConfiguration : ILoadConfiguration
{
    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }
    public int StartCount { get; }
    public int EndCount { get; }
    public TimeSpan Duration { get; }

    public GradualConcurrentLoadIncreaseConfiguration(int startCount, int endCount, TimeSpan duration)
    {
        SimulationGuard.NotNegative(startCount, nameof(startCount));
        SimulationGuard.NotNegative(endCount, nameof(endCount));
        SimulationGuard.Positive(duration, nameof(duration));
        StartCount = startCount;
        EndCount = endCount;
        Duration = duration;
    }

    // The number of iterations that run at the same time, this long after the start.
    internal int CountAt(TimeSpan elapsed)
    {
        if (elapsed <= TimeSpan.Zero)
            return StartCount;
        if (elapsed >= Duration)
            return EndCount;

        var share = elapsed.Ticks / (double) Duration.Ticks;
        return (int) Math.Round(StartCount + (EndCount - StartCount) * share);
    }

    public string GetDescription() => $"Gradual Concurrent Load - Start count: {StartCount}, End count: {EndCount}, Duration: {Duration:g} {DescriptionHelper.AddWarmupIfWarmup(IsWarmup)}";

    public ILoadConfiguration Split(int workerIndex, int workerCount, int seed)
    {
        return new GradualConcurrentLoadIncreaseConfiguration(
            LoadSplit.Part(StartCount, workerIndex, workerCount, IsWarmup),
            LoadSplit.Part(EndCount, workerIndex, workerCount, IsWarmup),
            Duration) { IsWarmup = IsWarmup, Stage = Stage };
    }
}