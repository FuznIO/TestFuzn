# Cluster Runs

A load test can run on a cluster: one or more workers instead of your own node. Use it when your laptop is too slow, when one node cannot make enough load, or when a long test must keep running after you close the laptop.

Nothing in your test code changes. The same test runs locally or on the cluster; `load <test name> --mode=cluster` decides.

---

## How It Works

```
       Laptop / CI                         Cockpit                  Workers (one pool)
+---------------------------+       +------------------+       +-------------------------------+
| load --mode=cluster       | ----> | runs, workers    | <---- | testfuzn-worker               |
|  - uploads the build once |       | builds, reports  |       |  - controller child (1 a run) |
|  - prints the live link   |       | live stats       |       |  - load child (1 a worker)    |
|  - prints the result      |       +------------------+       +-------------------------------+
+---------------------------+                                         load ---> system under test
```

- **[Cockpit](cockpit.md)** is the hub: every node calls it over HTTP(S), and nothing calls back. Workers open no ports. Cockpit keeps the runs, the builds and the reports, and shows the runs and the workers on each project's [Live load tests page](cockpit.md#the-live-load-tests-page).
- **The worker app** (`testfuzn-worker`) runs on each worker and joins a pool. It asks Cockpit for work every 3 seconds (every second while it runs a load job).
- **Your test exe** with `load <test name> --mode=cluster` sends that load test to the pool. It uploads the build (only when it changed), hands the run to the pool, prints the link to the live charts in Cockpit, waits and prints the result.
- **The controller** runs on one of the workers. It starts the load on N workers, merges their stats, runs your asserts and the run-once hooks, writes the report and sends it to Cockpit.
- **One load test per run.** A cluster run runs exactly one load test, the one you name. A standard test stops with a message: "--mode=cluster runs one load test. '<test>' is a standard test: run it without --mode."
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
dotnet run --project MyTests -- load MyTests.ProductLoadTests.Load_products --mode=cluster
```

The workers start your test exe, with internal options that you never use. Its entry point comes from `Fuzn.TestFuzn.Adapters.MSTest`; if you write your own `Main`, it must call `TestFuznHost.Run<Startup>(args)` (see [Test Runners](test-runners.md#your-own-main)).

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
    "Cockpit": { "Url": "https://cockpit.example.com", "ApiKey": null, "Suite": "checkout" }
  }
}
```

| Setting | Default | Meaning |
|---------|---------|---------|
| `Pool` | `default` | Which workers run the test |
| `Workers` | `1` | How many workers share the load |
| `PackagePath` | - | A folder to upload instead of your `bin` folder, e.g. a `dotnet publish -r linux-x64` output when native packages only copy files for your own OS |

These settings only say how the cluster runs. They start nothing, so they can be in `appsettings.json` for the whole team. Each one is also an option and a variable (`--cluster-workers`, `TESTFUZN_CLUSTER_WORKERS`; see [TestFuzn Settings](configuration.md#testfuzn-settings)), so one run can use another number: `load <test name> --mode=cluster --cluster-workers=5`.

TestFuzn prints the link to the run's live page, `Live: <link>`, when the run is handed to the pool. It never opens a browser.

**Cockpit connection** (`TestFuzn:Cockpit` above, or environment variables; a variable wins over the file):

| Setting | Variable | Meaning |
|---------|----------|---------|
| `Cockpit:Url` | `TESTFUZN_COCKPIT_URL` | Cockpit's address |
| `Cockpit:ApiKey` | `TESTFUZN_COCKPIT_API_KEY` | A project API key, made in the project's settings in Cockpit. The run belongs to that project. |

A key in `appsettings.json` is fine for a local Cockpit, so other developers can run without setting anything up. For a real Cockpit, keep the key in `TESTFUZN_COCKPIT_API_KEY`. Workers, and the controller on one of them, use the worker key (see [Set Up Workers](worker-setup.md)); the API key stays on your node.

Every cluster run needs a suite (`Cockpit:Suite` or `TESTFUZN_COCKPIT_SUITE`): the suite in Cockpit that gets the run. It must exist in Cockpit. Without it, the run stops before it starts, with a message that lists every missing setting. The run goes to the suite's source Default. See [Cockpit](cockpit.md#settings). While the run goes on, it shows on the project's Live load tests page in Cockpit. When it ends, the controller sends the report to Cockpit. With a `-save` mode, the run goes into the project's Test runs, with the branch, commit, build number and pull request of your node or pipeline. Without it, the run stays on the Live load tests page, and its **Add to Test runs** button keeps it later. On your own node, the branch and commit come from git.

---

## Running

```bash
dotnet run --project MyTests -- load MyTests.ProductLoadTests.Load_products --mode=cluster              # run, wait, print the result
dotnet run --project MyTests -- load MyTests.ProductLoadTests.Load_products --mode=cluster-save         # the same, and add the run to Test runs
dotnet run --project MyTests -- load MyTests.ProductLoadTests.Load_products --mode=cluster-save-detach  # send the run and return at once
```

`--mode` says where the load runs and what goes to Cockpit. The four `cluster` modes run on the workers:

| Mode | The load runs | Live in | Added to Test runs in Cockpit | The terminal |
|------|---------------|---------|-------------------------------|--------------|
| `local` (default) | Here | Terminal | No | Waits |
| `local-cockpit` | Here | Terminal and Cockpit | No | Waits |
| `local-cockpit-save` | Here | Terminal and Cockpit | Yes | Waits |
| `cluster` | On the workers | Terminal and Cockpit | No | Waits |
| `cluster-save` | On the workers | Terminal and Cockpit | Yes | Waits |
| `cluster-detach` | On the workers | Cockpit | No | Returns at once |
| `cluster-save-detach` | On the workers | Cockpit | Yes | Returns at once |

- `--mode` exists only on the command line, after `load <test name>`. It is not a setting: no file and no variable can start a cluster run. A wrong value prints the list of modes. See [Cockpit](cockpit.md#modes).
- `cluster` and `cluster-save` print the link to the live charts (`Live: <link>`), a `Running…` line every 30 s, then the summary, the error and the link to the run in Cockpit, and exit with pass or fail.
- A `-save` mode adds the run to Test runs in Cockpit when it ends. Without it, the run stays on the Live load tests page, and its **Add to Test runs** button keeps it later. `Cockpit:SendResults` does not matter here: a load run sends only what its mode says.
- A `-detach` mode sends the run to the pool, prints the live link and exits with code 0 at once. The run goes on, on the workers, so you can close the terminal or your laptop. Follow or stop it on its live page in Cockpit. The exit code says nothing about the result, so a pipeline that must fail on a failed load test must not use a detach mode.
- Without detach, Ctrl+C or the quit key stops the run on all workers.
- Everything else is in Cockpit: the live charts, the list of runs, their results and a **Stop** button. See [The Live load tests page](cockpit.md#the-live-load-tests-page).
- If your laptop loses Cockpit during a run, the run continues on the workers and the client prints the link to it.

### The queue

When the pool's workers are busy, the run waits in the pool's queue and starts by itself when enough workers are free. The terminal shows its place, such as `Queued: 2nd in line`.

- Runs start in the order they were sent.
- To take a run out of the queue, press Ctrl+C in the terminal that started it, or click **Stop** on the run in the project's Live load tests page in Cockpit.
- A run still waiting after 24 hours is removed from the queue.
- A run fails at once when its pool has no connected workers, or fewer workers in total than the run needs.

### Visual Studio, Rider and `dotnet test`

Test Explorer and `dotnet test` never start a cluster run. `dotnet test --mode=cluster` stops with the message `--mode is for a load run. It runs one load test: load <test name> --mode=<mode>.`

To start a cluster run from the IDE, add a launch profile to `Properties/launchSettings.json`, pick the profile and press F5 (see [Cockpit](cockpit.md#from-visual-studio-or-rider)):

```json
{
  "profiles": {
    "Load products on the cluster": { "commandName": "Project", "commandLineArgs": "load MyTests.ProductLoadTests.Load_products --mode=cluster" }
  }
}
```

---

## What Runs Where

| Work | Your node | Controller | Load workers |
|------|--------------|------------|--------------|
| `IStartup.Configure` | ✔ | ✔ | ✔ |
| `BeforeSuite` / `AfterSuite`, `BeforeClass` / `AfterClass`, context plugins | - | - | ✔ |
| `BeforeTest` / `AfterTest`, `BeforeScenario` / `AfterScenario`, input data, iteration hooks, steps | - | - | ✔ |
| `.Load().BeforeScenarioOnce` / `.Load().AfterScenarioOnce` | - | ✔ (once) | - |
| `AssertWhileWarmingUp`, `AssertWhileRunning`, `AssertWhenDone` | - | ✔ (merged stats) | - |
| Sinks | - | ✔ (merged stats) | - |
| Live charts | - (in Cockpit) | - | - |
| Report | - | written, sent to Cockpit | - |

With `load <test name> --mode=cluster` your node runs no suite or class hooks, so a build agent never starts browsers or other tools. Asserts and run-once hooks run on the controller: set breakpoints in a local run.

---

## Splitting the Load

The test states the **total** load. Each of N workers runs its part; the leftover goes to the lowest worker indexes, so the totals are exact (`OneTimeLoad(1)` runs once in the whole cluster).

| Simulation | Split |
|------------|-------|
| `FixedLoad`, `FixedConcurrentLoad`, `OneTimeLoad` | Rate or count |
| `GradualLoad` | Start and end rate |
| `GradualConcurrentLoad` | Start and end count |
| `RandomLoad` | Every worker draws the same rate from the same seed and runs its part |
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

- The live charts and the report show a row per worker: CPU, memory and iteration start lag (how late iterations start because the worker is busy). Above 80% CPU the row is marked: an overloaded worker makes durations look slow while the system under test is fine.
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
- The `AssertWhileWarmingUp` and `AssertWhileRunning` asserts are checked once per tick (every 2 s) on the merged stats, not after every iteration.
- A start reaches the workers through Cockpit, so it takes effect about 3 seconds after the controller sends it; all workers then start at the same moment.

See [Set Up Workers](worker-setup.md) and [Run From a Pipeline](pipelines.md).

---

[← Back to Table of Contents](README.md)
