using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

namespace Fuzn.TestFuzn;

/// <summary>
/// Builds and configures load simulation patterns for load tests.
/// </summary>
public class SimulationsBuilder
{
    private readonly Scenario _scenario;
    private readonly bool _isWarmup;
    private readonly string? _stage;

    internal SimulationsBuilder(Scenario scenario, bool isWarmup, string? stage = null)
    {
        _scenario = scenario;
        _isWarmup = isWarmup;
        _stage = stage;
    }

    /// <summary>
    /// Adds a named stage. The iterations that its simulations make get their own stats, which asserts read with <c>stats.GetStage(name)</c>.
    /// </summary>
    /// <param name="name">The name of the stage. It must be unique in the scenario.</param>
    /// <param name="simulations">Adds the simulations of the stage.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    public SimulationsBuilder Stage(string name, Action<SimulationsBuilder> simulations)
    {
        if (_isWarmup)
            throw new InvalidOperationException($"Stage '{name}' is in the warmup. Warmup is not measured, so it cannot have stages.");
        if (_stage != null)
            throw new InvalidOperationException($"Stage '{name}' is inside stage '{_stage}'. Stages cannot be nested.");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A stage needs a name.", nameof(name));
        if (simulations == null)
            throw new ArgumentNullException(nameof(simulations));
        if (_scenario.SimulationsInternal.Any(simulation => simulation.Stage == name))
            throw new InvalidOperationException($"Scenario '{_scenario.Name}' already has a stage named '{name}'. Stage names must be unique.");

        var count = _scenario.SimulationsInternal.Count;
        simulations(new SimulationsBuilder(_scenario, _isWarmup, name));
        if (_scenario.SimulationsInternal.Count == count)
            throw new InvalidOperationException($"Stage '{name}' has no simulations.");

        return this;
    }

    /// <summary>
    /// Starts a number of iterations all at once.
    /// </summary>
    /// <param name="count">The number of iterations to start. Must be 0 or more.</param>
    /// <returns>The current <see cref="SimulationsBuilder"/> instance for method chaining.</returns>
    public SimulationsBuilder OneTimeLoad(int count)
    {
        AddSimulation(new OneTimeLoadConfiguration(count));
        return this;
    }

    /// <summary>
    /// Changes the number of iterations started per second evenly from a start rate to an end rate over a duration.
    /// An end rate below the start rate ramps the load down.
    /// </summary>
    /// <param name="startRate">Iterations started per second at the start. Must be 0 or more.</param>
    /// <param name="endRate">Iterations started per second at the end. Must be 0 or more.</param>
    /// <param name="duration">How long the change takes. Must be more than 0.</param>
    /// <returns>The current <see cref="SimulationsBuilder"/> instance for method chaining.</returns>
    public SimulationsBuilder GradualLoadIncrease(int startRate, int endRate, TimeSpan duration)
    {
        AddSimulation(new GradualLoadIncreaseConfiguration(startRate, endRate, duration));
        return this;
    }

    /// <summary>
    /// Starts a fixed number of iterations per second, spread evenly, for a duration.
    /// </summary>
    /// <param name="rate">Iterations started per second. Must be 0 or more; 0 is a pause.</param>
    /// <param name="duration">How long the load runs. Must be more than 0.</param>
    /// <returns>The current <see cref="SimulationsBuilder"/> instance for method chaining.</returns>
    public SimulationsBuilder FixedLoad(int rate, TimeSpan duration)
    {
        return FixedLoad(rate, TimeSpan.FromSeconds(1), duration);
    }

    /// <summary>
    /// Starts a fixed number of iterations per interval, spread evenly, for a duration.
    /// The load stops when the duration ends, also partway through an interval.
    /// </summary>
    /// <param name="rate">Iterations started per interval. Must be 0 or more; 0 is a pause.</param>
    /// <param name="interval">The length of each interval. Must be more than 0.</param>
    /// <param name="duration">How long the load runs. Must be more than 0.</param>
    /// <returns>The current <see cref="SimulationsBuilder"/> instance for method chaining.</returns>
    public SimulationsBuilder FixedLoad(int rate, TimeSpan interval, TimeSpan duration)
    {
        AddSimulation(new FixedLoadConfiguration(rate, interval, duration));
        return this;
    }

    /// <summary>
    /// Keeps a fixed number of iterations running at the same time (virtual users) for a duration.
    /// A new iteration starts as soon as one finishes.
    /// </summary>
    /// <param name="count">The number of iterations running at the same time. Must be 0 or more.</param>
    /// <param name="duration">How long the load runs. Must be more than 0.</param>
    /// <returns>The current <see cref="SimulationsBuilder"/> instance for method chaining.</returns>
    public SimulationsBuilder FixedConcurrentLoad(int count, TimeSpan duration)
    {
        AddSimulation(new FixedConcurrentLoadConfiguration(count, duration));
        return this;
    }

    /// <summary>
    /// Changes the number of iterations running at the same time (virtual users) evenly from a start count to an end count
    /// over a duration. An end count below the start count ramps the users down: no new iteration starts until enough have ended.
    /// </summary>
    /// <param name="startCount">The number of iterations running at the same time at the start. Must be 0 or more.</param>
    /// <param name="endCount">The number of iterations running at the same time at the end. Must be 0 or more.</param>
    /// <param name="duration">How long the change takes. Must be more than 0.</param>
    /// <returns>The current <see cref="SimulationsBuilder"/> instance for method chaining.</returns>
    public SimulationsBuilder GradualConcurrentLoadIncrease(int startCount, int endCount, TimeSpan duration)
    {
        AddSimulation(new GradualConcurrentLoadIncreaseConfiguration(startCount, endCount, duration));
        return this;
    }

    /// <summary>
    /// Starts a random number of iterations each second, between a minimum and a maximum, spread evenly over the second.
    /// </summary>
    /// <param name="minRate">The fewest iterations started in a second. Must be 0 or more and not more than <paramref name="maxRate"/>.</param>
    /// <param name="maxRate">The most iterations started in a second. Must be 0 or more.</param>
    /// <param name="duration">How long the load runs. Must be more than 0.</param>
    /// <returns>The current <see cref="SimulationsBuilder"/> instance for method chaining.</returns>
    public SimulationsBuilder RandomLoadPerSecond(int minRate, int maxRate, TimeSpan duration)
    {
        AddSimulation(new RandomLoadPerSecondConfiguration(minRate, maxRate, duration));
        return this;
    }

    /// <summary>
    /// Starts no iterations for a duration.
    /// </summary>
    /// <param name="duration">How long the pause lasts. Must be 0 or more.</param>
    /// <returns>The current <see cref="SimulationsBuilder"/> instance for method chaining.</returns>
    public SimulationsBuilder Pause(TimeSpan duration)
    {
        AddSimulation(new PauseLoadConfiguration(duration));
        return this;
    }

    private void AddSimulation(ILoadConfiguration loadConfiguration)
    {   
        loadConfiguration.IsWarmup = _isWarmup;
        loadConfiguration.Stage = _stage;
        _scenario.SimulationsInternal.Add(loadConfiguration);   
    }
}
