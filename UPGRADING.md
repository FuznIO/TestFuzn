# Upgrading

Breaking changes and the steps to move across them. Newest first.

---

## 0.9.0 - load asserts are declared, and the stats types have new names

`AssertWhileWarmingUp`, `AssertWhileRunning` and `AssertWhenDone` keep their names, but they no longer get the stats to run `Assert.*` on. They get a builder, and you declare the asserts on it. TestFuzn checks them and shows every assert with its limit, value and result in the terminal, the reports and Cockpit. See [Assertions](docs/load-testing.md#assertions).

The lambda now runs **one time, before the load starts**. Old code does not compile, so nothing changes without you seeing it.

```csharp
// Before
.Load().AssertWhileWarmingUp((context, warmup) =>
{
    if (warmup.Count >= 10 && warmup.FailedRate > 0.8)
        throw new Exception("Too many failures during warmup");
})
.Load().AssertWhenDone((context, stats) =>
{
    Assert.AreEqual(0, stats.Failed.Count);
    Assert.IsTrue(stats.Ok.DurationPercentile95 < TimeSpan.FromMilliseconds(500));
    Assert.IsTrue(stats.GetStep("Login").Ok.DurationMean < TimeSpan.FromMilliseconds(300));
    Assert.AreEqual(0, stats.GetStage("Recovery").Failed.Count);
})

// Now
.Load().AssertWhileWarmingUp((context, asserts) => asserts
    .FailedRate(max: 0.8, afterIterations: 10))
.Load().AssertWhenDone((context, asserts) => asserts
    .Failed.Count(max: 0)
    .Ok.DurationPercentile95(max: TimeSpan.FromMilliseconds(500))
    .Step("Login", step => step.Ok.DurationMean(max: TimeSpan.FromMilliseconds(300)))
    .Stage("Recovery", stage => stage.Failed.Count(max: 0)))
```

| Before | Now |
|--------|-----|
| `Assert.AreEqual(n, stats.X)` | `asserts.X(equal: n)` |
| `Assert.IsTrue(stats.X < limit)` | `asserts.X(max: limit)`. A value equal to the limit now passes |
| `Assert.IsTrue(stats.X > limit)` | `asserts.X(min: limit)` |
| `stats.GetStep("name")`, `stats.GetStage("name")` | `asserts.Step("name", step => ...)`, `asserts.Stage("name", stage => ...)` |
| `if (stats.Count >= n) ...` | `afterIterations: n` on the assert |
| A check on something else, such as a queue length | `asserts.Value("Order queue length", stats => queue.Count, max: 0)` |
| Any other code | `asserts.IsTrue("name", stats => { ...; return true; })`. `Assert.*` calls work in it: an exception fails the assert |
| `if (context.Info.TargetEnvironment == "prod") ...` around asserts | The same `if` in the lambda, around the declarations |

What else changed:

- `AssertWhileWarmingUp` is checked about one time each second and when the warmup ends, not after every warmup iteration.
- While the load warms up or runs, an assert is checked only when its stats have at least 1 iteration.
- `AssertWhenDone` checks every assert, also when one fails. A failed assert no longer hides the ones after it.
- A failed assert fails the test with `LoadAssertException`, not with the exception of the assert library. Change `catch (AssertFailedException)` around a load test.
- An assert on a stage that the scenario does not have fails the test before the load starts.

The stats types lost the word `Assert`. Only code that names the types needs a change:

| Before | Now |
|--------|-----|
| `AssertScenarioStats` | `ScenarioStats` |
| `AssertStageStats` | `StageStats` |
| `AssertStepStats` | `StepStats` |
| `AssertIterationStats` | `IterationStats` |
| `AssertStats` (the type of `Ok` and `Failed`) | `LoadStats` |
| `WarmupOutcomeStats` | `WarmupLoadStats` |
| `AssertStepStats.StepName` | `StepStats.Name` |

In the load XML report, `<AssertWhileWarmingUpFailure>`, `<AssertWhileRunningFailure>` and `<AssertWhenDoneFailure>` are gone. A scenario now has `<Asserts>` with one `<Assert>` for each declared assert. See [Test Reports](docs/test-reports.md#xml-report-shape).

---

## 0.9.0 - phases and simulations in the XML reports

The XML reports changed shape. Only tools that read the XML files need a change.

| Before | Now |
|--------|-----|
| `InitStartTime`, `ExecuteStartTime`, `CleanupEndTime` and the other flat phase elements on a test and an iteration | `<Phases>` with `<Init>`, `<Execution>` and `<Cleanup>`, each with `StartTime`, `EndTime` and `Duration` |
| `WarmupStartTime`, `MeasurementStartTime` and the other flat phase elements on a load scenario | `<Phases>` with `<Init>`, `<Warmup>`, `<Measurement>` and `<Cleanup>` |
| `<Simulations>` on a load scenario, with one line of text for each simulation | The simulations of the warmup in `<Warmup>`, the others in their stage in `<Measurement><Stages>`. Each simulation has `Type` and its values, such as `Rate` and `Duration` |
| `<Stages>` on a load scenario | `<Stages>` in `<Measurement>`. A scenario without stages has one stage without a `Name` |

The warmup now has `OkCount` and `FailedCount`. In a load test, the `Execution` phase of the test starts when `Init` ends, so it also holds the warmup. The console calls the measured phase of a load scenario `Measurement`, not `Execution`. See [Test Reports](docs/test-reports.md#xml-report-shape).

---

## 0.9.0 - three load simulations have new names

Three load simulations had a name that did not say what they do. `GradualLoadIncrease` can also ramp the load down, and `RandomLoadPerSecond` was the only name with "PerSecond". Rename the calls in your tests:

| Before | Now |
|--------|-----|
| `GradualLoadIncrease(startRate, endRate, duration)` | `GradualLoad(startRate, endRate, duration)` |
| `GradualConcurrentLoadIncrease(startCount, endCount, duration)` | `GradualConcurrentLoad(startCount, endCount, duration)` |
| `RandomLoadPerSecond(minRate, maxRate, duration)` | `RandomLoad(minRate, maxRate, duration)` |

The parameters and what the simulations do did not change. The load text in the reports and in Cockpit now says "Random Load", not "Random Load per Second". Runs saved before keep their old text.

---

## 0.9.0 - `load <test name> --mode` starts a load run; `SendResults` sends test runs

A test run (`dotnet test`, Test Explorer, the test exe) and a load run are now two things. A load run runs one load test alone: `load <test name>`. One option, `--mode`, says where its load runs and what goes to Cockpit. No file and no variable can set the mode, so a run from Test Explorer never goes live or to the workers by mistake.

| Before | Now |
|--------|-----|
| `testfuzn <test name>`, `testfuzn list` | `load <test name>`, `load list`. The name can be a part of the name. `load` with no name shows a menu to pick the test from. Without `--mode`, a menu to pick the mode follows. |
| `--cockpit`, `TestFuzn:Cockpit:Enabled`, `TESTFUZN_COCKPIT_ENABLED` | Removed. To watch one load test live in Cockpit: `load <test name> --mode=local-cockpit`, or `--mode=local-cockpit-save` to also add the run to Test runs. To send the results of test runs: `TestFuzn:Cockpit:SendResults` (`--cockpit-send-results`, `TESTFUZN_COCKPIT_SEND_RESULTS`). |
| `--cluster`, `TestFuzn:Cluster:Enabled`, `TESTFUZN_CLUSTER_ENABLED` | Removed. `load <test name> --mode=cluster`, or `--mode=cluster-save` to also add the run to Test runs. In a pipeline, use `cluster-save`. |
| The terminal had to stay open for a cluster run | `--mode=cluster-detach` or `--mode=cluster-save-detach` sends the run and returns at once, with exit code 0. |
| `dotnet test --cockpit`, `dotnet test --cluster` | `dotnet test --mode=...` stops with the usage. In a pipeline, run `dotnet test`, then `cockpit upload`. |
| `TestFuzn:Cockpit:OpenBrowser`, `--cockpit-open-browser`, `TESTFUZN_COCKPIT_OPEN_BROWSER` | Removed. TestFuzn prints the link to the live page and never opens a browser. |
| A runsettings file that sets `TESTFUZN_CLUSTER_ENABLED` | A launch profile in `Properties/launchSettings.json` with `load <test name> --mode=cluster`. |

The modes:

| Mode | The load runs | Live in | Added to Test runs in Cockpit | The terminal |
|------|---------------|---------|-------------------------------|--------------|
| `local` (default) | Here | Terminal | No | Waits |
| `local-cockpit` | Here | Terminal and Cockpit | No | Waits |
| `local-cockpit-save` | Here | Terminal and Cockpit | Yes | Waits |
| `cluster` | On the workers | Terminal and Cockpit | No | Waits |
| `cluster-save` | On the workers | Terminal and Cockpit | Yes | Waits |
| `cluster-detach` | On the workers | Cockpit | No | Returns at once |
| `cluster-save-detach` | On the workers | Cockpit | Yes | Returns at once |

- **A load run is no longer added to Test runs by itself.** Before, `--cockpit` and `--cluster` always sent their report into Cockpit's history. Now only a `-save` mode does. A run without it stays on Cockpit's Live load tests page, where **Add to Test runs** keeps it.
- `SendResults` sends the report at the end of a test run, with no live data, for any number of tests. It works the same on every node. A load run ignores it.
- TestFuzn no longer checks if it runs on a CI server. It still reads the CI variables for the branch, commit, build number and pull request.
- `Cluster:Pool`, `Cluster:Workers`, `Cluster:PackagePath`, `Cockpit:Url`, `Cockpit:ApiKey` and `Cockpit:Suite` did not change. They start nothing, so they can be in `appsettings.json`.
- Update Cockpit together with TestFuzn: it needs the new **Add to Test runs**.
- The docs now say "option" for `--name=value`, not "flag".

See [Cockpit](docs/cockpit.md#modes) and [Cluster Runs](docs/cluster-runs.md).

---

## 0.9.0 - no Cockpit source setting; pull request builds send their branch

The Cockpit source setting is gone: remove `--cockpit-source`, `TESTFUZN_COCKPIT_SOURCE` and `TestFuzn:Cockpit:Source`. A TestFuzn report lists every test, so a TestFuzn suite in Cockpit has only the source Default, and every run goes there. Only Url, ApiKey and Suite are needed.

Branch, commit and build number now come from the CI system the same way as in `cockpit upload`. Nothing to change in your pipeline. What is new:

- In a pull request build, the branch is the pull request's branch, not `123/merge` (GitHub) or the last part of the branch name (Azure Pipelines), and on GitHub the commit is the pull request's head, not the merge commit. Cockpit also gets the pull request's number, target branch, link and title.
- Azure Pipelines sends the whole branch name, e.g. `feature/cart`, not `cart`.
- GitLab sends the pipeline's number in the project (`CI_PIPELINE_IID`) as the build number. Jenkins is detected too.
- The CI variables count only on their own CI system (`GITHUB_ACTIONS`, `TF_BUILD`, `GITLAB_CI`, `JENKINS_URL`). Elsewhere the branch and commit come from git.

---

## 0.9.0 - the reports list every test

`TestReport.xml` and `TestReport.html` now list every test in the project. A test that did not run, because `--filter` or Test Explorer left it out, is Skipped. Before, a filtered run listed only the tests that ran. If you count the skipped tests in `TestReport.xml`, they now include the tests that were left out.

---

## 0.9.0 - every scenario needs a name in a test with more than one

In a load test with `Load().IncludeScenario(...)`, the main scenario must now have a name too: `Scenario("...")`. A test without one stops with an error that names the test.

Scenario ids changed with it. A test with one scenario gives the scenario the test id, as before. In a test with more than one scenario, each id now comes from the test id and the scenario name; before, the main scenario used the test id. So the ids follow the names and not the order. The main scenario of such a test gets a new id once, and its history in reports and Cockpit starts again. Set `.Id("...")` to choose the id yourself.

---

## 0.9.0 - HTTP requests send no trace headers unless you ask

The HTTP plugin now measures the wait for a connection, the server time and the download of every request. See [HTTP timing](docs/http-testing.md#http-timing).

To measure the wait, the plugin listens to .NET's request activities. So that this adds no `traceparent` header to your requests, HTTP clients made by the plugin send no trace headers by default. If your tests use OpenTelemetry or another tracing listener and the system under test needs the header, turn it on:

```csharp
configuration.UseHttp(httpConfig => httpConfig.SendTraceHeaders = true);
```

In `TestReport` load XML, a `<Step>` can now have an `<Http>` element, and a timeline `<Point>` can have `<HttpWaitForConnectionMs>`, `<HttpServerMs>` and `<HttpDownloadMs>`.

---

## 0.9.0 - `PerSecond` has decimals

`PerSecond` on the load stats (`stats.Ok.PerSecond`, `stats.GetStep("...").Ok.PerSecond`) is now a `double`, not an `int`.
A slow rate such as 0.4 per second no longer shows as 0 or 1. Change `int rate = stats.Ok.PerSecond;` to `double` (or `var`).
In `TestReport` load XML, `<PerSecond>` can now have decimals.

---

## 0.9.0 - load tests save no attachments

Nothing to change in your tests. What is new:

- `context.Attach` does nothing in a load test, and saves no file. A step in a load test runs once for every iteration, so it could save many thousands of files, and no report showed them. See [Attachments](docs/steps.md#attachments).
- The Playwright plugin takes no screenshot and saves no page HTML when a step fails in a load test.

---

## 0.9.0 - each test has a short log; log lines name their test

Nothing to change in your tests. What is new:

- Each line in `TestFuzn_Log.log` now names its test: `[time] [level] [test] [scenario] [Step n] …`. If you parse the log, add the test field.
- The reports have a short log for each test: the start and the end of its lines. `TestReport.xml` has it in `<Test><Log>`, and the lines that belong to no test in `<TestRun><Log>`. Cockpit shows them. See [Logging](docs/steps.md#logging).

---

## 0.9.0 - `ScenarioContext` and `GroupInfo` are internal

Most tests need no change. `ScenarioContext`, `GroupInfo` and the `StepInfo` constructor are now internal.
Hooks and load callbacks get a `Context`, so use `Context` where you wrote `ScenarioContext`.
The MSTest hook methods on `Test` (`TestFuznClassInitialize`, `TestFuznClassCleanup`, `TestFuznTestCleanup`)
are hidden from IntelliSense. MSTest still calls them.

---

## 0.9.0 - `[Group]` is removed; `configuration.Suite` is now `configuration.SuiteName`

**1. `[Group]` is removed.** Reports group tests by namespace and class. Delete `[Group(...)]` from your
test classes. To regroup tests, move them to another namespace. For more ways to slice tests, use `[Tags]`.
Cockpit shows a `/` in a tag as levels, for example `webshop/payment`.

**2. `configuration.Suite` is now `configuration.SuiteName`.** The suite id and suite metadata are removed.
Cockpit used neither of them.

| Before | Now |
|---|---|
| `configuration.Suite = new SuiteInfo { Name = "My Tests", Id = "...", Metadata = ... };` | `configuration.SuiteName = "My Tests";` |

The XML reports no longer write `Suite/Id` or `Suite/Metadata`.

---

## 0.9.0 - `context.ServicesProvider` is now `context.ServiceProvider`

The name now matches `GlobalState.ServiceProvider`. Replace `context.ServicesProvider` with
`context.ServiceProvider` in your tests and plugins.

---

## 0.9.0 - `--cockpit` and `--cluster` send to Cockpit; `testfuzn <test name>` picks TestFuzn's runner

TestFuzn now sends to Cockpit only with `--cockpit` or `--cluster`. Cluster runs use protocol 3: update Cockpit, the worker
app and your test projects together.

**1. Send the report with `cockpit upload`** after the tests, for example in CI:

```bash
cockpit upload --framework testfuzn --suite "My tests"
```

Cockpit's Send results page shows the full step for your CI. This stays the default in CI. `--cockpit` is
an alternative (see 2). Cluster runs need no upload: the controller sends the report when the run ends.

**Cockpit needs a suite.** Set it with `--cockpit-suite`, `TESTFUZN_COCKPIT_SUITE` or `TestFuzn:Cockpit:Suite`
in appsettings, and create it in Cockpit first (Send results). There is no source setting (see above). The suite name in code is no longer sent. On your own machine, the branch and commit now come from
git when no CI variable sets them.

**2. Turn on `--cockpit` or `--cluster` to send to Cockpit.** Settings alone no longer send anything.

| Before | Now |
|---|---|
| `--runner=testfuzn --test-name=X` | `testfuzn X` |
| `--runner=testfuzn` (the test picker) | `testfuzn list`, then `testfuzn X` |
| `--cluster`, `TESTFUZN_CLUSTER=true` | `--cluster`, `TESTFUZN_CLUSTER_ENABLED=true` or `TestFuzn:Cluster:Enabled` |
| Live data from a normal run when the suite and source were set | Only with `--cockpit`, `TESTFUZN_COCKPIT_ENABLED=true` or `TestFuzn:Cockpit:Enabled`. Now the report goes to Cockpit at the end of the run too. |
| `TestFuzn:Cluster:OpenBrowser` | `TestFuzn:Cockpit:OpenBrowser` (`--cockpit-open-browser`, `TESTFUZN_COCKPIT_OPEN_BROWSER`) |
| `TESTFUZN_TEST_NAME` | Removed. Put the test name after `testfuzn`. |
| `TESTFUZN_COCKPIT_BRANCH`, `_COMMIT`, `_BUILD`, `_LOG_URL` | Removed. Branch, commit, build number and log link come from the CI system or git. |

`--cockpit` works the same in `dotnet test`, Test Explorer and `testfuzn`. A run takes one load test: it
sends live data, and the browser opens the live page when it starts (never in CI). A second load test in the
same run fails without running; standard tests run as normal. At the end, TestFuzn sends the report with all
tests, without log files. If Cockpit refuses the report, the run fails
with Cockpit's reason. In Visual Studio or Rider, put `"Enabled": true` under `TestFuzn:Cockpit` in your
node file and run a load test from Test Explorer.

`--cluster` runs the first load test of the run on the workers. A second load test in the same run fails
at once, and so does a standard test: run standard tests without `--cluster`. With `--cockpit` or `--cluster`, a missing setting
stops the run at the start with one message that lists every missing value. See [Cockpit](docs/cockpit.md)
and [Cluster Runs](docs/cluster-runs.md).

**3. `--runner` is removed.** The MSTest runner is the default: `dotnet test`, Test Explorer, and the test
exe with any arguments that do not start with the word `testfuzn`. TestFuzn's own runner starts only when
the first argument is `testfuzn`: `MyTests.exe testfuzn <full test name>` runs one test, `testfuzn list`
prints the full name of every test, and `testfuzn --help` shows the help. Drop `--runner=testfuzn` from
scripts. For `--runner=mstest`, drop the flag. The exe with no arguments runs all tests with MSTest; there
is no test picker. `--test-name`, `TESTFUZN_TEST_NAME` and `TestFuzn:TestName` are removed. `dotnet test`
now takes TestFuzn's flags too, e.g. `dotnet test --target-environment=staging`, and `dotnet test --help`
lists them. A flag never picks the runner. See [Test Runners](docs/test-runners.md).

**4. Live data uses the test's full name**, the same as the report and cluster runs, so live and cluster
runs of a test line up in Cockpit.

**5. Watch cluster runs in Cockpit.** The terminal prints the live link, a `Running…` line every 30 s,
the result and the link to the run.

**6. `--detach`, `--runs`, `--results` and `--stop` are removed.** Use the Live load tests page of the project in Cockpit
to see runs, their results and to stop them. A CI job runs `testfuzn <full test name> --cluster` and waits
for the result.

**7. Runs queue when the workers are busy.** A run no longer fails because the pool's workers are busy:
it waits its turn and starts by itself. Update Cockpit together with TestFuzn.

**8. Every test, scenario and step has an id.** Without `Id = "..."`, `.Id("...")` or a step id, TestFuzn
makes one from the names (12 characters of a SHA-256 hash), and the XML reports always carry it; step ids
set by hand were left out of the report before. Two steps with the same id in a scenario, or two tests with
the same id, now stop the test with an error that names both: give one of them another id.

**9. Node files start with `node-`.** Rename `appsettings.{machine}.json` to `appsettings.node-{machine}.json`,
for example `appsettings.worker-01.json` to `appsettings.node-worker-01.json`, and update the file name in
the test project's `.csproj`. The old name is no longer loaded. The prefix stops a machine named, for example,
`Development` from loading `appsettings.Development.json`.

**10. Load errors are grouped by shape.** Error messages that differ only by an id, a decimal or a number of
4 or more digits count as one error, shown with a placeholder: `Order {n} not found`. A step still keeps 10
kinds of error; the rest now show as one `Other errors` row instead of being dropped, so the counts add up
to the failed total.

**11. Every setting has a flag, a variable and an appsettings key.** The first one found wins: a flag,
then a variable, then your node file, then the other appsettings files. Flags work in `dotnet test`, with
the test exe and after `testfuzn`. New are `TestFuzn:TargetEnvironment`, `TestFuzn:ExecutionEnvironment`,
`TestFuzn:TagsFilterInclude` and `TagsFilterExclude`, `TestFuzn:ResultsDirectory` and `TestFuzn:KeepLastNRuns`
in appsettings; the switches `--cockpit`, `--cluster` and `--cockpit-open-browser` with their variables and
keys; the flags `--cockpit-url` and `--cockpit-api-key`; and `--cluster-pool`, `--cluster-workers` and
`--cluster-package-path` with their `TESTFUZN_CLUSTER_*` variables. A switch is on with the bare flag or
`=true`, off with `=false`; in a variable or appsettings, use `true` or `false`. The two environments are read only from
`appsettings.json` and the node file, because they pick the other files. A variable you set before, e.g. in a
runsettings file, still wins over your files: an empty one no longer does. Move values that are fixed for a
project from runsettings to its `appsettings.json`, and your own choices (e.g. `"Cockpit": { "Enabled": true }`)
to your node file. See [TestFuzn Settings](docs/configuration.md#testfuzn-settings).

---

## 0.9.0 - load simulations do what their docs say

A **rate** is now iterations started per second, unless you give an interval, and starts are spread
evenly instead of sent in bursts. Every simulation ends when its duration ends. The amount of load
changes for these calls:

| Call | Before | Now |
|---|---|---|
| `FixedLoad(50, 30s)` | 50 in total, spread over 30 s | 50 per second: 1,500 in total |
| `FixedLoad(100, 2s, 3s)` | 2 whole intervals: 200 in 4 s | stops at 3 s: 150 |
| `GradualLoad(5, 50, 5s)` | bursts of 5, 6, … 50 every 0.11 s: about 45/s to 450/s, 1,265 in total | 5/s rising evenly to 50/s: about 138 in total |
| `GradualLoad(50, 5, 10s)` | nothing ran | ramps down from 50/s to 5/s |
| `RandomLoad(10, 50, 1min)` | each second's iterations started at once | spread over the second |
| `FixedConcurrentLoad(10, 1min)` | a free slot was refilled every 10-15 ms, so fast iterations ran well below 10 at once | the next iteration starts as soon as one finishes |

**1. Check the load your tests ask for.** To keep the old `FixedLoad(rate, duration)` behaviour of
`rate` iterations in total, give the duration as the interval:

```csharp
// Before
simulations.FixedLoad(50, TimeSpan.FromSeconds(30));

// After, same load as before
simulations.FixedLoad(50, interval: TimeSpan.FromSeconds(30), duration: TimeSpan.FromSeconds(30));
```

**2. Invalid values now throw.** An `ArgumentOutOfRangeException` is thrown when the simulation is built
for a count or rate below 0, a duration or interval of 0 or less (a `Pause` may be 0), or a `minRate`
above `maxRate`. Before, an interval of 0 looped forever and `minRate` above `maxRate` failed during
the run.

---

## 0.9.0 - load stats count iterations

One pass through a scenario is an iteration. The load stats called it a request, which reads like one HTTP
call. They now use one shape everywhere: the object tells you what is counted. Durations are named
`Duration…`, and the time a phase has run is `Elapsed`.

**1. Rename the members** in `AssertWhileRunning`, `AssertWhenDone` and `AssertWhileWarmingUp`:

| Before | After |
|--------|-------|
| `stats.RequestCount` | `stats.Count` |
| `stats.Ok.RequestCount`, `stats.Failed.RequestCount` | `stats.Ok.Count`, `stats.Failed.Count` |
| `stats.Ok.RequestsPerSecond` | `stats.Ok.PerSecond` |
| `stats.Ok.ResponseTimeMin`, `…Max`, `…Mean`, `…Median`, `…StandardDeviation` | `stats.Ok.DurationMin`, `…Max`, `…Mean`, `…Median`, `…StandardDeviation` |
| `stats.Ok.ResponseTimePercentile75`, `…90`, `…95`, `…99` | `stats.Ok.DurationPercentile75`, `…90`, `…95`, `…99` |
| `step.Ok.RequestCount`, `step.Ok.RequestsPerSecond` | `step.Ok.Count`, `step.Ok.PerSecond` |
| `warmup.TotalCount` | `warmup.Count` |
| `warmup.OkCount`, `warmup.FailedCount` | `warmup.Ok.Count`, `warmup.Failed.Count` |
| `warmup.Duration` | `warmup.Elapsed` |

`step` is `stats.GetStep("name")`. It now also has `Count`, `OkRate` and `FailedRate`, like the scenario.

```csharp
// Before
Assert.AreEqual(0, stats.Failed.RequestCount);
Assert.IsTrue(stats.Ok.ResponseTimePercentile95 < TimeSpan.FromSeconds(1));

// After
Assert.AreEqual(0, stats.Failed.Count);
Assert.IsTrue(stats.Ok.DurationPercentile95 < TimeSpan.FromSeconds(1));
```

**2. Reports and console output** say "Iterations" and "Iterations/s" for a scenario, and "Count" and
"Per second" for a step. In the XML report, `RequestCount` and `RequestsPerSecond` are now `Count` and
`PerSecond`, the timeline's `RequestsPerSecond` is `OkPerSecond`, and a worker's `Requests` is `Iterations`.

---

## 0.9.0 - no setup code in the test project

The MSTest adapter now starts TestFuzn before the first test and writes the reports after the last test.
It also adds the test project's entry point. `TestFuznIntegration` is gone.

**1. Remove the MSTest setup code** from your `Startup` class: the `[TestClass]` attribute and the
`[AssemblyInitialize]` and `[AssemblyCleanup]` methods that call `TestFuznIntegration`:

```csharp
// Before
[TestClass]
public class Startup : IStartup
{
    [AssemblyInitialize]
    public static async Task Initialize(TestContext testContext)
        => await TestFuznIntegration.Init<Startup>(testContext);

    [AssemblyCleanup]
    public static async Task Cleanup(TestContext testContext)
        => await TestFuznIntegration.Cleanup(testContext);

    public void Configure(TestFuznConfiguration configuration) { }
}

// After
public class Startup : IStartup
{
    public void Configure(TestFuznConfiguration configuration) { }
}
```

**2. Move other code** from those methods to `IBeforeSuite` and `IAfterSuite` on the `Startup` class
(see [Lifecycle Hooks](docs/lifecycle.md)). These run under both runners.

**3. Delete `Program.cs`**, and remove these properties from the test project's `.csproj`:

```xml
<OutputType>Exe</OutputType>
<EnableMSTestRunner>true</EnableMSTestRunner>
<GenerateTestingPlatformEntryPoint>false</GenerateTestingPlatformEntryPoint>
```

`MSTest.Sdk` sets the first two, and the adapter package sets the third. To keep your own `Main`, add
`<TestFuznGenerateEntryPoint>false</TestFuznGenerateEntryPoint>` instead (see
[Test Runners](docs/test-runners.md#your-own-main)).

**4. Find the reports** in `TestFuznResults` in the test exe's folder, for example `bin/Debug/net10.0`.
The MSTest runner used to write them to `bin/TestFuznResults`.

---

## 0.9.0 - `.Run()` is removed

A scenario now runs when you `await` it, so `.Run()` is gone.

**1. Remove `.Run()`** from the end of each scenario chain:

```csharp
// Before
await Scenario()
    .Step("Step 1", context => { })
    .Run();

// After
await Scenario()
    .Step("Step 1", context => { });
```

**2. If you need a `Task`**, for example in a helper method or `Task.WhenAll`, make the method `async` and await the scenario:

```csharp
// Before
Task LoginFlow() => Scenario().Step("Log in", context => { }).Run();

// After
async Task LoginFlow() => await Scenario().Step("Log in", context => { });
```

A test that builds a scenario but never awaits it now fails, unless the scenario is passed to `Load().IncludeScenario(...)`.

---

## 0.9.0 - the scenario name can name a standard test

The name in `Scenario("...")` and `.Description()` were not used in a standard test. Now the test name is
the first one that is set: `[Test(Name = ...)]`, then the scenario name, then the method name. The
description works the same way (see [Test name](docs/scenarios.md#test-name)).

**1. Check the names in your reports.** A standard test that sets a scenario name but no `[Test(Name = ...)]`
now shows the scenario name, not the method name. Set `Id` to keep its history across the rename.

**2. Load tests:** a scenario with no name now gets the test name, not the raw method name. A scenario passed
to `Load().IncludeScenario(...)` must have a name.

---

## 0.9.0 - the InfluxDB sink is removed

Load tests can now run on a cluster of workers (see [Cluster Runs](docs/cluster-runs.md)).
Live graphs of a run come from the TestFuzn runner's live view, or from Cockpit through the Cockpit sink
built into TestFuzn. `Fuzn.TestFuzn.Sinks.InfluxDB` and the Grafana example are gone.

**1. Remove the package** from your test project:

```bash
dotnet remove package Fuzn.TestFuzn.Sinks.InfluxDB
```

**2. Remove** `configuration.UseInfluxDB()` and `using Fuzn.TestFuzn.Sinks.InfluxDB;` from your `Startup`.

**3. Remove the `TestFuzn:InfluxDB` section** from your `appsettings*.json` files.

**4. For live graphs**, run the test with `testfuzn <full test name>` for the TestFuzn runner's live view (see [Test Runners](docs/test-runners.md)),
or send the data to Cockpit with `--cockpit`. There is no package to add and nothing to call in `Startup`
(see [Cockpit](docs/cockpit.md)).

---

## 0.7.6 - one test project, no separate runner project

Live console output used to need a second project. Your test project now does both jobs, so the
runner project goes away.

**1. Add this to your test project's `.csproj`:**

```xml
<GenerateTestingPlatformEntryPoint>false</GenerateTestingPlatformEntryPoint>
```

**2. Add a `Program.cs` to your test project:**

```csharp
using Fuzn.TestFuzn;

namespace MyProject.Tests;

internal static class Program
{
    public static Task<int> Main(string[] args) => TestFuznHost.Run<Startup>(args);
}
```

**3. Delete the runner project**, and remove it from your solution file.

**4. Run with live console output like this:**

```bash
dotnet run --project MyProject.Tests -- --runner=testfuzn
```

`dotnet test`, Test Explorer and CI do not change.

See [Test Runners](docs/test-runners.md).

---

[← Back to README](README.md)
