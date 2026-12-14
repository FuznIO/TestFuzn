# Load Testing

Load tests are defined by adding `Load().Simulations()` to a scenario. This changes the test from a standard test to a load test.

Standard tests run once by default or once per input data item, while load tests instead run the number of iterations defined by their simulations.

---

## Single Scenario

A single scenario load test executes one scenario with a defined sequence of steps. 
Use this approach when you want to test a specific user journey or workflow under load. 
The scenario runs according to the simulations you configure, allowing you to measure performance metrics for that isolated flow.

```csharp
[Test]
public async Task Single_scenario_load_test()
{
    await Scenario()
        .Id("PROD-CRUD-001")
        .Step("Authenticate and retrieve JWT token", async (context) =>
        {
            // Get auth token from /api/Auth/token
        })
        .Step("Call GET /Products to list all products", async (context) =>
        {
            // Fetch product list
        })
        .Load().Simulations((context, simulations) =>
        {
            // Define load simulations here.
            simulations.GradualLoad(1, 10, TimeSpan.FromSeconds(5));
            simulations.FixedLoad(10, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(100));
            simulations.OneTimeLoad(100);
            simulations.Pause(TimeSpan.FromSeconds(5));
            simulations.FixedConcurrentLoad(1000, TimeSpan.FromSeconds(100));
            simulations.RandomLoad(10, 50, TimeSpan.FromSeconds(100));
        });
}
```

---

## Multiple Scenarios

Multiple-scenario load tests let you run several scenarios concurrently to simulate different user behaviors happening at the same time (for example, some users browsing products while others creating new products).

Each scenario runs **independently** with its own load simulations and statistics.
TestFuzn does **not** merge or aggregate load, timing, or metrics across scenarios-results are reported **per scenario only**.

When a test has more than one scenario, give every scenario a name with `Scenario("...")`, the main scenario too. A test that misses one stops with an error. A test with one scenario can leave the name out: the scenario then gets the test name.

Each scenario's id comes from the test id and the scenario name, so the ids follow the names and not the order. A renamed scenario gets a new id and starts a new history. To keep it, set the old id with `.Id("...")`: it is in the report. See [Ids](scenarios.md#ids).

```csharp
[Test]
public async Task Multiple_scenarios_load_test()
{
    var browseScenario = Scenario("Browse products")
        .Step("Call GET /Products", (context) =>
        {
            // Fetch product list
        })
        .Load().Simulations((context, simulations) =>
        {
            // Define load simulations here. Browse and create scenarios can have different simulations.
            simulations.FixedLoad(10, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(100));
            simulations.GradualLoad(1, 10, TimeSpan.FromSeconds(5));
            simulations.OneTimeLoad(100);
            simulations.Pause(TimeSpan.FromSeconds(5));
            simulations.FixedConcurrentLoad(1000, TimeSpan.FromSeconds(100));
            simulations.RandomLoad(10, 50, TimeSpan.FromSeconds(100));
        });

    await Scenario("Create products")
        .Id("PROD-CREATE-001")
        .Step("Authenticate and retrieve JWT token", (context) =>
        {
            // Get auth token
        })
        .Step("Call POST /Products to create a new product", async (context) =>
        {
            // Create product
        })
        .Load().Simulations((context, simulations) =>
        {
            // Define load simulations here. Browse and create scenarios can have different simulations.
            simulations.GradualLoad(1, 10, TimeSpan.FromSeconds(5));
            simulations.FixedLoad(10, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(100));
            simulations.OneTimeLoad(100);
            simulations.Pause(TimeSpan.FromSeconds(5));
            simulations.FixedConcurrentLoad(1000, TimeSpan.FromSeconds(100));
            simulations.RandomLoad(10, 50, TimeSpan.FromSeconds(100));
        })
        .Load().IncludeScenario(browseScenario);
}
```

---

## Warmup

Before a load test starts, warmup simulations can be executed to stabilize performance.
This is important because .NET performs runtime optimizations (JIT compilation, caching, thread pool ramp-up) during initial execution.
No metrics or statistics are collected during the warmup phase. Only iterations in the Measurement phase count in the results. The reports show how many warmup iterations ran and failed, and the warmup simulations under the Warmup phase.

```csharp
.Load().Warmup((context, simulations) =>
{
    simulations.FixedConcurrentLoad(10, TimeSpan.FromSeconds(5));
})
```

### Assert While Warming Up

Stop the test early if things are fundamentally broken (e.g., the target service is down).
Some failures during warmup are expected, so use `afterIterations` to wait for enough iterations before the assert is checked:

```csharp
.Load().AssertWhileWarmingUp((context, asserts) => asserts
    // Stop if more than 80% of the iterations fail, after at least 10 have ended
    .FailedRate(max: 0.8, afterIterations: 10))
```

The warmup asserts are checked about one time each second, and one last time when the warmup ends. Warmup has counts and rates only: `Count`, `OkRate`, `FailedRate`, `Ok.Count` and `Failed.Count`, plus `Value` and `IsTrue` for your own code. See [Assertions](#assertions).

Available properties on `WarmupStats`, which `Value` and `IsTrue` get:

| Property | Description |
|----------|-------------|
| `Count` | Number of warmup iterations |
| `Ok.Count` | Number of ok warmup iterations |
| `Failed.Count` | Number of failed warmup iterations |
| `OkRate` | Share of ok iterations (0.0 to 1.0) |
| `FailedRate` | Share of failed iterations (0.0 to 1.0) |
| `Elapsed` | Time since warmup started |

---

## Watching a Load Test Run

Under the default MSTest runner there is no console output while a load test runs. Run it with `load` as the first argument, e.g. `dotnet run --project <test project> -- load <full test name>`, to start a load run instead, which prints live statistics as the test executes. To watch it in Cockpit too, add `--mode=local-cockpit` after the test name. See [Test Runners](test-runners.md).

To run the load on other nodes, see [Cluster Runs](cluster-runs.md).

Under the MSTest runner, tests can run in parallel. That is fine for short load tests. Mark a long load test with `[DoNotParallelize]`, so it runs alone and other tests do not take its CPU and change its numbers. A load run (`load <test name>`) runs one test.

In the load report, the charts over time show each interval on its own: the iterations per second (ok, failed and the planned target), the P50, P95 and P99 duration, and the virtual users, which is the average number of iterations running at the same time (an iteration that still runs counts too), with the planned users for `FixedConcurrentLoad` and `GradualConcurrentLoad`. Virtual users below the planned users mean the workers could not start them fast enough. Each point covers the iterations that ended since the point before. A spike late in a long run therefore shows. A point is written also when no iteration ended, so a pause or a system that hangs shows as 0 iterations per second. A run keeps at most 100 points, evenly spread: 3 s apart at first, and further apart as the run gets longer. The snapshot table shows the totals from the start of the measurement.

## Run-Once Hooks

`.Load().BeforeScenarioOnce` runs once before the load starts and may return data; read it anywhere in the scenario with `context.OnceData<T>()`. `.Load().AfterScenarioOnce` runs once after the load, also after a stop or failure:

```csharp
await Scenario()
    .Load().BeforeScenarioOnce(async context => await api.CreateItems(100))
    .InputDataFromList(context => context.OnceData<List<Item>>().Cast<object>().ToList())
    .Step("Use item", async context => { /* ... */ })
    .Load().Simulations((context, simulations) => simulations.OneTimeLoad(100))
    .Load().AfterScenarioOnce(async context => await api.DeleteItems(context.OnceData<List<Item>>()));
```

The data must be JSON-serializable: in a cluster run the hooks run once on the controller and the data goes to every load worker as JSON.

## Simulations

Define load patterns to simulate real-world traffic. A **rate** is iterations started per second, unless you give an interval. A **count** is a total, or a number running at the same time. A rate is spread evenly over each second or interval instead of started in one burst, and a simulation with a duration stops starting iterations when its duration ends.

| Simulation | What it does |
|---|---|
| `OneTimeLoad(count)` | Starts `count` iterations all at once |
| `FixedLoad(rate, duration)` | Starts `rate` iterations per second |
| `FixedLoad(rate, interval, duration)` | Starts `rate` iterations per interval |
| `GradualLoad(startRate, endRate, duration)` | Changes the rate per second evenly from `startRate` to `endRate`; a lower `endRate` ramps down |
| `FixedConcurrentLoad(count, duration)` | Keeps `count` iterations running at the same time (virtual users) |
| `GradualConcurrentLoad(startCount, endCount, duration)` | Changes the number running at the same time (virtual users) evenly from `startCount` to `endCount`; a lower `endCount` ramps down |
| `RandomLoad(minRate, maxRate, duration)` | Starts a random number per second, between `minRate` and `maxRate` |
| `Pause(duration)` | Starts nothing |

Invalid values throw an `ArgumentOutOfRangeException` when the simulation is built: a count or rate below 0, a duration or interval of 0 or less (a pause may be 0), or `minRate` above `maxRate`.

### One-Time Load

Start a number of iterations all at once:

```csharp
simulations.OneTimeLoad(1000); // 1000 iterations at once
```

### Gradual Load

Change the rate evenly over a duration:

```csharp
simulations.GradualLoad(
    startRate: 1,                          // 1 per second at the start
    endRate: 100,                          // 100 per second at the end
    duration: TimeSpan.FromSeconds(30)     // about 1,515 iterations in total
);

simulations.GradualLoad(100, 10, TimeSpan.FromSeconds(30)); // ramps down
```

### Fixed Load

Start a fixed number of iterations per second:

```csharp
simulations.FixedLoad(
    rate: 50,                              // 50 per second
    duration: TimeSpan.FromMinutes(5)      // 15,000 iterations in total
);

// Or per interval of your choice
simulations.FixedLoad(
    rate: 100,                             // 100 every 2 seconds
    interval: TimeSpan.FromSeconds(2),
    duration: TimeSpan.FromMinutes(5)
);

// 50 in total, spread evenly over 30 seconds
simulations.FixedLoad(50, interval: TimeSpan.FromSeconds(30), duration: TimeSpan.FromSeconds(30));
```

The load stops when the duration ends, also partway through an interval.

### Fixed Concurrent Load

Keep a number of iterations running at the same time. A new iteration starts as soon as one finishes:

```csharp
simulations.FixedConcurrentLoad(
    count: 500,                            // 500 virtual users
    duration: TimeSpan.FromMinutes(10)
);
```

### Gradual Concurrent Load

Change the number of iterations running at the same time evenly over a duration. Use it to ramp virtual users up before a steady load, and down after it:

```csharp
simulations.GradualConcurrentLoad(
    startCount: 0,                         // no virtual users at the start
    endCount: 200,                         // 200 virtual users at the end
    duration: TimeSpan.FromMinutes(2)
);
simulations.FixedConcurrentLoad(200, TimeSpan.FromMinutes(10));              // the same 200 keep running
simulations.GradualConcurrentLoad(200, 0, TimeSpan.FromMinutes(1));  // ramps down
```

The simulations share their virtual users: the fixed load above goes on with the 200 that the ramp started. When the count goes down, no new iteration starts until enough have ended; a running iteration is never stopped.

### Random Load

Start a random number of iterations each second, spread over the second:

```csharp
simulations.RandomLoad(
    minRate: 10,
    maxRate: 100,
    duration: TimeSpan.FromMinutes(5)
);
```

### Pause

Add pauses between simulations:

```csharp
simulations.Pause(TimeSpan.FromSeconds(30));
```

### Combined Simulations

Chain multiple simulations together:

```csharp
.Load().Simulations((context, simulations) =>
{
    simulations.GradualLoad(1, 50, TimeSpan.FromSeconds(20));
    simulations.FixedLoad(50, TimeSpan.FromMinutes(2));
    simulations.Pause(TimeSpan.FromSeconds(10));
    simulations.FixedConcurrentLoad(100, TimeSpan.FromMinutes(3));
})
```

### Stages

Give parts of the load a name with `Stage(name, ...)`. Each stage gets its own stats, so you can assert on one part of the run, such as the peak or the recovery after a spike:

```csharp
.Load().Simulations((context, simulations) => simulations
    .Stage("Ramp up", stage => stage.GradualConcurrentLoad(1, 100, TimeSpan.FromMinutes(1)))
    .Stage("Peak", stage => stage.FixedConcurrentLoad(100, TimeSpan.FromMinutes(5)))
    .Stage("Spike", stage => stage.FixedConcurrentLoad(300, TimeSpan.FromSeconds(30)))
    .Stage("Recovery", stage => stage.FixedConcurrentLoad(100, TimeSpan.FromMinutes(2))))
.Load().AssertWhenDone((context, asserts) => asserts
    .Stage("Peak", stage => stage.Ok.DurationPercentile95(max: TimeSpan.FromMilliseconds(500)))
    .Stage("Recovery", stage => stage.Failed.Count(max: 0)))
```

- An iteration counts in the stage that started it, also when it ends after that stage ended.
- If a scenario uses stages, every simulation must be in a stage, also a `Pause`. So the stage counts add up to the count of the whole run. To wait between two stages, give the pause a stage of its own, such as `.Stage("Cool off", stage => stage.Pause(TimeSpan.FromSeconds(30)))`. It shows in the reports with 0 iterations.
- A stage has one or more simulations. Its name must be unique in the scenario.
- Warmup cannot have stages, and a stage cannot be inside another stage.
- An `AssertWhileRunning` assert on a stage is not checked before the stage has an iteration. Before a stage starts, its stats are 0.
- An assert on a stage that the scenario does not have fails the test before the load starts.
- The report and Cockpit show a table of the stages, and a band for each stage on the charts.
- A scenario without stages has one stage without a name in the XML report. It holds all simulations and covers the whole Measurement phase. Asserts cannot read it: use the stats of the scenario.

---

## Assertions

An assert is a requirement that the load test must meet to pass. You declare the asserts; TestFuzn checks them and shows every assert in the terminal, the reports and Cockpit, with its limit, its value and its result. So a reader sees what the test requires without reading the code, also when the test passed.

```csharp
.Load().AssertWhileWarmingUp((context, asserts) => asserts
    .FailedRate(max: 0.8, afterIterations: 10))
.Load().AssertWhileRunning((context, asserts) => asserts
    .FailedRate(max: 0.2))
.Load().AssertWhenDone((context, asserts) => asserts
    .FailedRate(max: 0.01)
    .Ok.DurationPercentile95(max: TimeSpan.FromMilliseconds(500))
    .Step("Checkout", step => step.Ok.DurationMean(max: TimeSpan.FromMilliseconds(300))))
```

| Method | Checked | A failed assert |
|--------|---------|-----------------|
| `AssertWhileWarmingUp` | About one time each second during warmup, and when the warmup ends | Stops the run and fails the test |
| `AssertWhileRunning` | About one time each second while the load runs, and one last time at the end | Stops the run and fails the test |
| `AssertWhenDone` | One time, when the load is done. Not after a stop | Fails the test |

- The lambda runs **one time, before the load starts**. It only declares the asserts. Do not call `Assert.*` in it: there are no stats yet. Put your own checks in `Value` or `IsTrue`.
- Every assert of a phase is checked, also when one fails. The test fails with a `LoadAssertException` that lists every failed assert.
- When the run stops early, the asserts that were not reached show **Not checked**.
- A value equal to the limit passes.
- A load test that declares no asserts passes whatever the numbers are. The terminal, the HTML report and Cockpit say so.

### What you can assert on

The names are the same as on the [statistics](#statistics): what you read as `stats.Ok.DurationPercentile95`, you limit as `asserts.Ok.DurationPercentile95(...)`.

| Assert | Limit type |
|--------|-----------|
| `Count`, `Ok.Count`, `Failed.Count` | `int` |
| `OkRate`, `FailedRate` (0.0 to 1.0) | `double` |
| `Ok.PerSecond`, `Failed.PerSecond` | `double` |
| `Ok.DurationMean`, `DurationMedian`, `DurationMin`, `DurationMax`, `DurationStandardDeviation`, `DurationPercentile75`, `90`, `95`, `99`, and the same on `Failed` | `TimeSpan` |

Every assert takes `max:`, `min:` or `equal:`. `min:` and `max:` together give a range. An assert without a limit fails the test before the load starts.

```csharp
asserts.Failed.Count(max: 0);
asserts.Ok.PerSecond(min: 100);
asserts.Ok.Count(equal: 50);
asserts.Ok.DurationMean(min: TimeSpan.FromMilliseconds(5), max: TimeSpan.FromMilliseconds(500));
```

### Steps and stages

`Step(name, ...)` and `Stage(name, ...)` assert on the stats of one step or one [stage](#stages). A stage can have steps:

```csharp
.Load().AssertWhenDone((context, asserts) => asserts
    .Step("Login", step => step.Ok.DurationPercentile95(max: TimeSpan.FromMilliseconds(300)))
    .Stage("Peak", stage => stage
        .Ok.PerSecond(min: 100)
        .Step("Checkout", step => step.FailedRate(max: 0.01))))
```

### Wait for enough iterations

While the load warms up or runs, an assert is checked only when its stats have at least 1 iteration. So an assert on a stage waits until the stage starts. `afterIterations:` raises that number, for a limit that is not stable with only a few iterations:

```csharp
.Load().AssertWhileRunning((context, asserts) => asserts
    .FailedRate(max: 0.2, afterIterations: 100))
```

In `AssertWhenDone`, an assert is always checked, except when it has `afterIterations` and its stats have fewer iterations.

### Your own code: Value and IsTrue

`Value` checks a number or a duration that your code returns. The reports show the name, the limit and the value. `IsTrue` checks any code: it passes when the code returns `true`, and fails when it returns `false` or throws an exception. The reports show the name and the result, and the exception message on a failure.

```csharp
.Load().AssertWhenDone((context, asserts) => asserts
    .Value("Order queue length", stats => orderQueue.Count, max: 0)
    .Value("Slowest login", stats => stats.GetStep("Login").Ok.DurationMax, max: TimeSpan.FromSeconds(2))
    .IsTrue("Spike is slower than Peak", stats =>
        stats.GetStage("Spike").Ok.DurationPercentile95 > stats.GetStage("Peak").Ok.DurationPercentile95))
```

Both get the [statistics](#statistics) of where they are declared: the scenario, a stage or a step. Prefer a stat assert, then `Value`, then `IsTrue`: the reader sees more.

### The environment picks the limits

The lambda is plain code and gets the `context`. The reports show only the asserts that it declares, not the code that picked them:

```csharp
.Load().AssertWhenDone((context, asserts) =>
{
    var isProd = context.Info.TargetEnvironment == "prod";

    asserts.Ok.DurationPercentile95(max: isProd ? TimeSpan.FromMilliseconds(300) : TimeSpan.FromMilliseconds(800));

    if (context.Info.TargetEnvironment != "dev")
        asserts.Ok.PerSecond(min: 100);
})
```

---

## Statistics

`Value` and `IsTrue` in the [assertions](#assertions) get the stats (`ScenarioStats`, `StageStats` or `StepStats`). One pass through the scenario is an iteration. The scenario stats count iterations; the stats of a step (`stats.GetStep("name")`) count the times that step ran; the stats of a [stage](#stages) (`stats.GetStage("name")`) count the iterations that stage started, and also have `GetStep`. All have the same shape:

| Metric | Description |
|--------|-------------|
| `Count` | Number of iterations (or step runs) |
| `OkRate` | Share of ok iterations (0.0 to 1.0) |
| `FailedRate` | Share of failed iterations (0.0 to 1.0) |
| `Ok`, `Failed` | The statistics below, for the ok and the failed ones |

On `Ok` and `Failed`:

| Metric | Description |
|--------|-------------|
| `Count` | Number of iterations (or step runs) |
| `PerSecond` | Iterations (or step runs) per second, with decimals (e.g. `0.4`) |
| `DurationMin` | Shortest duration |
| `DurationMax` | Longest duration |
| `DurationMean` | Average duration |
| `DurationMedian` | 50th percentile duration |
| `DurationPercentile75` | 75th percentile duration |
| `DurationPercentile90` | 90th percentile duration |
| `DurationPercentile95` | 95th percentile duration |
| `DurationPercentile99` | 99th percentile duration |
| `DurationStandardDeviation` | Standard deviation of the durations |

```csharp
stats.Count                  // All iterations
stats.Ok.Count               // Ok iterations
stats.Failed.Count           // Failed iterations
stats.Ok.DurationMean        // Average duration of the ok iterations
stats.GetStep("Login").Ok.PerSecond   // Ok runs of the Login step per second
```

---

[← Back to Table of Contents](README.md)
