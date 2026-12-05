# Cluster Runs

A load test can run on a cluster: one or more workers instead of your own node. Use it when your laptop is too slow, when one node cannot make enough load, or when a long test must keep running after you close the laptop.

Nothing in your test code changes. The same test runs locally or on the cluster; `--cluster` decides.

---

## How It Works

```
 Laptop / CI / Test Explorer               Cockpit                  Workers (one pool)
+---------------------------+       +------------------+       +-------------------------------+
| test exe --cluster        | ----> | runs, workers    | <---- | testfuzn-worker               |
|  - uploads the build once |       | builds, reports  |       |  - controller child (1 a run) |
|  - prints the live link   |       | live stats       |       |  - load child (1 a worker)    |
|  - prints the result      |       +------------------+       +-------------------------------+
+---------------------------+                                         load ---> system under test
```

- **[Cockpit](cockpit.md)** is the hub: every node calls it over HTTP(S), and nothing calls back. Workers open no ports. Cockpit keeps the runs, the builds and the reports, and shows the runs and the workers on each project's [Live load tests page](cockpit.md#the-live-load-tests-page).
- **The worker app** (`testfuzn-worker`) runs on each worker and joins a pool. It asks Cockpit for work every 3 seconds (every second while it runs a load job).
- **Your test exe** with `--cluster` sends the first load test of the run to the pool. It uploads the build (only when it changed), hands the run to the pool, prints the link to the live charts in Cockpit, waits and prints the result.
- **The controller** runs on one of the workers. It starts the load on N workers, merges their stats, runs your asserts and the run-once hooks, writes the report and sends it to Cockpit.
- **One load test per run.** A cluster run runs exactly one load test. A second load test in the same run fails at once, and so does a standard test: "--cluster runs one load test. '<test>' is a standard test: run it without --cluster."
- **The load children** run the iterations, each with its part of the load.

---

## Try It Locally

Start Cockpit with its TestFuzn integration turned on (a worker key set, see [The Live Load Tests Page](cockpit.md#the-live-load-tests-page)), and make a project API key in the project's settings. Then start two workers:

```bash
dotnet tool install -g Fuzn.TestFuzn.Worker
export TESTFUZN_COCKPIT_URL=http://localhost:5170
export TESTFUZN_WORKER_KEY=<the worker key set in Cockpit>
testfuzn-worker --pool local          # terminal 1
testfuzn-worker --pool local          # terminal 2
```

Cluster runs are part of TestFuzn: no package to add, nothing to call in `Startup`. Set the pool and Cockpit in `appsettings.json`:

```json
// appsettings.json
{
  "TestFuzn": {
    "Cluster": { "Pool": "local", "Workers": 2 },
    "Cockpit": { "Url": "http://localhost:5170", "ApiKey": "<your project API key>" }
  }
}
```

```bash
dotnet run --project MyTests -- testfuzn MyTests.ProductLoadTests.Load_products --cluster
```

The workers start your test exe, with internal flags that you never use. Its entry point comes from `Fuzn.TestFuzn.Adapters.MSTest`; if you write your own `Main`, it must call `TestFuznHost.Run<Startup>(args)` (see [Test Runners](test-runners.md#your-own-main)).

---

## Configuration

**Run options** (`appsettings*.json`, normal file rules, so they can differ per environment):

```json
{
  "TestFuzn": {
    "Cluster": {
      "Pool": "playwright",
      "Workers": 3,
      "PackagePath": null
    },
    "Cockpit": { "Url": "https://cockpit.example.com", "ApiKey": null, "OpenBrowser": true }
  }
}
```

| Setting | Default | Meaning |
|---------|---------|---------|
| `Enabled` | `false` | Sends the first load test of the run to the workers. The same as `--cluster` or `TESTFUZN_CLUSTER_ENABLED=true`. Put it in your node file, not in `appsettings.json` |
| `Pool` | `default` | Which workers run the test |
| `Workers` | `1` | How many workers share the load |
| `PackagePath` | – | A folder to upload instead of your `bin` folder, e.g. a `dotnet publish -r linux-x64` output when native packages only copy files for your own OS |

`Cockpit:OpenBrowser` (default `true`) opens the run's live page in your browser when the run is handed to the pool. Never on a CI server (`CI`, `TF_BUILD`, `GITHUB_ACTIONS` and the like are set). It is useful in Visual Studio, whose Test Explorer shows the output only when the test ends.

**Cockpit connection** (`TestFuzn:Cockpit` above, or environment variables; a variable wins over the file):

| Setting | Variable | Meaning |
|---------|----------|---------|
| `Cockpit:Url` | `TESTFUZN_COCKPIT_URL` | Cockpit's address |
| `Cockpit:ApiKey` | `TESTFUZN_COCKPIT_API_KEY` | A project API key, made in the project's settings in Cockpit. The run belongs to that project. |

A key in `appsettings.json` is fine for a local Cockpit, so other developers can run without setting anything up. For a real Cockpit, keep the key in `TESTFUZN_COCKPIT_API_KEY`. Workers, and the controller on one of them, use the worker key (see [Set Up Workers](worker-setup.md)); the API key stays on your node.

Every cluster run needs a suite (`Cockpit:Suite` or `TESTFUZN_COCKPIT_SUITE`) and a source (`Cockpit:Source` or `TESTFUZN_COCKPIT_SOURCE`, e.g. `local` or `nightly-load`): the suite in Cockpit that gets the run, and Cockpit's name for the kind of run, so it knows which runs to compare. Both must exist in Cockpit. Without them, the run stops before it starts, with a message that lists every missing setting. See [Cockpit](cockpit.md#settings). While the run goes on, it shows on the project's Live load tests page in Cockpit. When it ends, the controller sends the report, and the run goes into the project's test runs, with the branch, commit and build number of your node or pipeline. On your own node, the branch and commit come from git.

---

## Running

```bash
dotnet run --project MyTests -- testfuzn MyTests.ProductLoadTests.Load_products --cluster  # run, wait, print the result
```

- `--cluster` (or `TESTFUZN_CLUSTER_ENABLED=true`) prints the link to the live charts, a `Running…` line every 30 s, then the summary, the error and the link to the run in Cockpit, and exits with pass or fail.
- `--cluster` is a switch: the bare flag or `--cluster=true` turns it on, `--cluster=false` turns it off. In a variable or appsettings, use `true` or `false`.
- `--cluster` needs no `--cockpit`: the controller sends the load test's report. With `--cluster`, the session itself sends no report.
- Outside CI, the live charts also open in your browser. Turn this off with `Cockpit:OpenBrowser: false`.
- Ctrl+C or the quit key stops the run on all workers.
- Everything else is in Cockpit: the live charts, the list of runs, their results and a **Stop** button. See [The Live load tests page](cockpit.md#the-live-load-tests-page).
- If your laptop loses Cockpit during a run, the run continues on the workers and the client prints the link to it.

### The queue

When the pool's workers are busy, the run waits in the pool's queue and starts by itself when enough workers are free. The terminal shows its place, such as `Queued: 2nd in line`.

- Runs start in the order they were sent.
- To take a run out of the queue, press Ctrl+C in the terminal that started it, or click **Stop** on the run in the project's Live load tests page in Cockpit.
- A run still waiting after 24 hours is removed from the queue.
- A run fails at once when its pool has no connected workers, or fewer workers in total than the run needs.

### Test Explorer and `dotnet test`

Put `"Cluster": { "Enabled": true }` under `TestFuzn` in your node file, as for [Cockpit](cockpit.md#from-visual-studio-or-rider), or set `TESTFUZN_CLUSTER_ENABLED=true` in a runsettings file. Then run a load test: it runs on the cluster and passes or fails with its run. Cancelling the test stops the run. From the terminal, `dotnet test --cluster` does the same.

`--cluster` runs one load test per run. The first load test of the run goes to the workers, with live charts in Cockpit. A second load test in the same run fails at once with the message `--cluster runs one load test per run`. The test runner does not tell TestFuzn which tests you selected, so TestFuzn checks while the tests run. A standard test fails at once too, because its result would reach Cockpit nowhere: run standard tests without `--cluster`. Under MSTest your suite and class hooks also run on this node.

---

## What Runs Where

| Work | Your node | Controller | Load workers |
|------|--------------|------------|--------------|
| `IStartup.Configure` | ✔ | ✔ | ✔ |
| `BeforeSuite` / `AfterSuite`, `BeforeClass` / `AfterClass`, context plugins | – (✔ under MSTest) | – | ✔ |
| `BeforeTest` / `AfterTest`, `BeforeScenario` / `AfterScenario`, input data, iteration hooks, steps | – | – | ✔ |
| `.Load().BeforeScenarioOnce` / `.Load().AfterScenarioOnce` | – | ✔ (once) | – |
| `AssertWhileWarmingUp`, `AssertWhileRunning`, `AssertWhenDone` | – | ✔ (merged stats) | – |
| Sinks | – | ✔ (merged stats) | – |
| Live charts | – (in Cockpit) | – | – |
| Report | – | written, sent to Cockpit | – |

With `testfuzn <test name> --cluster` your node runs no suite or class hooks, so a build agent never starts browsers or other tools. Under MSTest (`dotnet test`, Test Explorer) your suite and class hooks also run on your node. Asserts and run-once hooks run on the controller: set breakpoints in a local run.

---

## Splitting the Load

The test states the **total** load. Each of N workers runs its part; the leftover goes to the lowest worker indexes, so the totals are exact (`OneTimeLoad(1)` runs once in the whole cluster).

| Simulation | Split |
|------------|-------|
| `FixedLoad`, `FixedConcurrentLoad`, `OneTimeLoad` | Rate or count |
| `GradualLoadIncrease` | Start and end rate |
| `GradualConcurrentLoadIncrease` | Start and end count |
| `RandomLoadPerSecond` | Every worker draws the same rate from the same seed and runs its part |
| `Pause` | Unchanged |

In warmup every worker gets at least one iteration, so each warms its own connections. Measurement starts on all workers when all have finished warmup; that is the only sync point.

`context.Info.WorkerIndex` and `context.Info.WorkerCount` tell a step which part it runs (0 and 1 in a run without a cluster).

## Input Data

Each worker loads the full list itself and owns the items at its index, index + N, index + 2N, … so no item is used on two workers at once while looping.

| Behavior | Cluster |
|----------|---------|
| `Loop` | Each worker loops over its own slice |
| `Random` | Random from the full list |
| `LoopThenRepeatLast` | Own slice once, then the last item of the full list |
| `LoopThenRandom` | Own slice once, then random from the full list |

Workers compare the list count and hash; the report warns when they differ (e.g. a database query without `ORDER BY`). For data that must be created once, use `BeforeScenarioOnce`:

## Run-Once Hooks

```csharp
await Scenario()
    .Load().BeforeScenarioOnce(async context =>
    {
        var items = await api.CreateItems(100);
        return items;                                   // must be JSON-serializable
    })
    .InputDataFromList(context => context.OnceData<List<Item>>().Cast<object>().ToList())
    .Step("Use item", async context => { /* ... */ })
    .Load().Simulations((context, simulations) => simulations.OneTimeLoad(100))
    .Load().AfterScenarioOnce(async context => await api.DeleteItems(context.OnceData<List<Item>>()));
```

- Runs once per run: on the controller in a cluster, in the test process in a run without a cluster. The data goes to every worker as JSON; without a cluster it is round-tripped too, so serialization problems show up locally first.
- `AfterScenarioOnce` also runs after a stop or failure, so created data is cleaned up.
- The controller must reach the API these hooks use.

---

## Environments

| Setting | Belongs to | In a cluster run |
|---------|------------|-----------------|
| Execution environment | The worker | Each worker's own `TESTFUZN_EXECUTION_ENVIRONMENT`, set where the worker app starts |
| Target environment | The run | Chosen on your node and sent to the controller and every worker |
| Node name | The node | Each worker loads its own `appsettings.node-{node name}.json` |

---

## Workers, Logs and Reports

- The live charts and the report show a row per worker: CPU, memory and iteration start lag (how late iterations start because the worker is busy). Above 80 % CPU the row is marked: an overloaded worker makes durations look slow while the system under test is fine.
- Only report files go to Cockpit. The report has a short log of the test: the start and the end of the controller's log, and of each worker's. The full logs stay on the workers, under `TESTFUZN_KEEP_LAST_N_RUNS`, and the report shows the folder on each worker. A load test saves no attachments, so a worker has none.
- A worker runs one load child at a time. A busy worker is not claimed; the run waits in the queue until enough workers are free. See [The queue](#the-queue).
- [Cockpit](cockpit.md#the-live-load-tests-page) can show the whole cluster: every pool and worker, the runs going on with live charts, and a Stop button.

---

## Builds and Platforms

The build is uploaded to Cockpit once per hash; an unchanged build uploads nothing. Cockpit keeps a build for a day after it was last used. Each worker hashes the unpacked build again and does not run a build that does not match its hash. Only the `runtimes/` and `.playwright/node/` folders of the workers' OS family are uploaded. Workers can run Windows, Linux or macOS on x64 or ARM; one pool can mix them.

- Keep `AnyCPU` (the default); a fixed `PlatformTarget` does not run on ARM workers.
- `Fuzn.TestFuzn.Plugins.Playwright` copies Playwright's node driver for every OS (`PlaywrightPlatform=all`); with `InstallPlaywright`, workers install only the configured browsers.
- Packages that copy native files only for your OS: set `Cluster:PackagePath` to a `dotnet publish -r <rid> --self-contained false` folder for the workers' platform. You get a warning when it is older than your build.
- Use `/` in file paths (`context.Files` turns `\` into `/`) and match the case of file names: Linux file names are case sensitive.
- Workers need the .NET runtime your test project targets.

---

## Known Limitations

- Cluster runs need a Cockpit with its TestFuzn integration turned on. Cockpit, the workers and your test project must use the same TestFuzn version (protocol 3).
- Workers must be running before a run; TestFuzn does not start or stop workers.
- The split assumes equal workers; there are no per-worker weights.
- `AssertWhileRunning` runs once per tick (every 2 s) on the merged stats, not after every iteration.
- A start reaches the workers through Cockpit, so it takes effect about 3 seconds after the controller sends it; all workers then start at the same moment.

See [Set Up Workers](worker-setup.md) and [Run From a Pipeline](pipelines.md).

---

[← Back to Table of Contents](README.md)
