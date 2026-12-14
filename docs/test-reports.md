# Test Reports

TestFuzn automatically generates HTML and XML reports for both standard tests and load tests.

The HTML reports look like [Cockpit](cockpit.md), so a run reads the same in both places. They follow the light or dark mode of your browser.

---

## Standard Test Reports

| File | Description |
|------|-------------|
| `TestReport.html` | Visual HTML report with test status, step details, comments, and attachments |
| `TestReport.xml` | Machine-readable XML report for CI/CD integration |
| `TestFuzn_Log.log` | The full log of the run. Each test's short log is in both reports (see [Logging](steps.md#logging)) |

The reports list every test in the project. A test that did not run, because a filter or Test Explorer left it out, is Skipped. So [Cockpit](cockpit.md) always knows which tests exist, also after a run of one test.

---

## Load Test Reports

Each load test generates its own dedicated report files:

| File | Description |
|------|-------------|
| `LoadTestReport-{GroupName}-{TestName}.html` | Visual HTML report with performance metrics |
| `LoadTestReport-{GroupName}-{TestName}.xml` | Machine-readable XML report with detailed statistics |

The load test reports include:
- Phase timings (Init, Warmup, Measurement, Cleanup), with the simulations under the phase and stage they ran in
- Performance metrics for ok and failed iterations: count, iterations per second, mean, median, P75, P90, P95, P99, min, max and standard deviation
- Charts over the run: iterations per second, duration (P95, mean, P50, P90, P99) and virtual users
- Response time against load: P95 next to iterations per second, when the load changed enough during the run
- Duration distribution: how many ok and failed iterations fell in each time range
- Per-step breakdown and error summary
- Snapshot details with the totals at each snapshot
- Workers: CPU, memory and iteration start lag of each worker that made the load. A run without a cluster shows one row, named after the node; above 80% CPU the row is marked, because a busy worker makes durations look slow.

---

## XML Report Shape

Each test, each iteration of a standard test, and each scenario of a load test has its phases in `<Phases>`. Every phase has `StartTime`, `EndTime` and `Duration`.

- A test and an iteration have `Init`, `Execution` and `Cleanup`. In a load test, the `Execution` of the test goes from the end of `Init` to the start of `Cleanup`, so it holds the warmup and the measurement of all scenarios.
- A load scenario has `Init`, `Warmup` (only with warmup simulations), `Measurement` and `Cleanup`. Only iterations in `Measurement` count in the results.
- `Warmup` has `OkCount`, `FailedCount` and its `Simulations`.
- `Measurement` has `Stages`. Each stage has its `Simulations` and its own results. A scenario without stages has one stage without a `Name`, with the same times and results as `Measurement` and the scenario.

A simulation is data, not text. `Type` is the name of the method, and the values have the names of its parameters. Times use `hh:mm:ss.fff`:

```xml
<Simulation>
  <Type>FixedLoad</Type>
  <Rate>40</Rate>
  <Interval>00:00:00.500</Interval>
  <Duration>00:00:03.000</Duration>
</Simulation>
```

A load scenario has its [asserts](load-testing.md#assertions) in `<Asserts>`, in the order they were declared. Every assert is listed, also when it passed or was not checked. A scenario that declares no asserts has an empty `<Asserts />`:

```xml
<Assert>
  <Phase>WhileRunning</Phase>
  <Kind>Stat</Kind>
  <Name>Failed rate</Name>
  <Limit>max 20%</Limit>
  <Value>0.31</Value>
  <ValueText>31%</ValueText>
  <Result>Failed</Result>
  <Error>31% is over max 20%</Error>
  <FailedAtSeconds>102.4</FailedAtSeconds>
  <StoppedRun>true</StoppedRun>
</Assert>
```

- `Name` starts with the stage and the step the assert reads, such as `Stage Peak - Step Checkout - Failed rate`.
- `Phase` is `WhileWarmingUp`, `WhileRunning` or `WhenDone`. `Kind` is `Stat`, `Value` or `IsTrue`. `Result` is `Passed`, `Failed` or `NotChecked`.
- `Value` is the number: a duration in milliseconds, a rate from 0 to 1. `ValueText` is the same value as text. An assert that was not checked has neither.
- `Error`, `FailedAtSeconds` (seconds since the phase started) and `StoppedRun` are there only for a failed assert.

---

## Report Location

By default, reports are saved under a `TestFuznResults` directory in the test exe's folder, for example `bin/Debug/net10.0`. Both runners use this folder:

```
{base}/TestFuznResults/{assembly-name}/{run-id}/
├──  TestReport.html
├──  TestReport.xml
├──  LoadTestReport-*.html
├──  LoadTestReport-*.xml
├──  Attachments/
```

You can override the location with:
- Command line (after `load <test name>`): `--results-directory=<path>`. Under `dotnet test`, `--results-directory` is MSTest's own option
- Environment variable: `TESTFUZN_RESULTS_DIRECTORY`
- appsettings: `TestFuzn:ResultsDirectory`

When a custom results directory is supplied, the extra `TestFuznResults` segment is **not** appended - TestFuzn writes directly into the directory you specified:

```
{custom-results-directory}/{assembly-name}/{run-id}/
```

### Report Retention

By default, TestFuzn keeps the last **10 test runs** per assembly and automatically deletes older ones during cleanup. Only directories created by TestFuzn (identified by an internal `.testfuzn` marker file) are deleted.

To change the retention limit:
- Command line: `--keep-last-n-runs=<number>` (`dotnet test`, the test exe, or after `load <test name>`)
- Environment variable: `TESTFUZN_KEEP_LAST_N_RUNS`
- appsettings: `TestFuzn:KeepLastNRuns`

Set to `0` to disable cleanup and keep all runs.

---

## Groups

The group is the full class name, as it is in the code: `MyApp.Tests.Api.ProductHttpTests`. On screen,
reports hide `Tests` or `Test` at the end of each level and show `_` as a space, so this group shows as
`MyApp.Api.ProductHttp`. Cockpit does the same by default (a suite setting). To regroup tests, move them to
another namespace or class. For more ways to slice tests, use [`[Tags]`](filtering.md#tags-attribute).

---

## Suite Name

The reports show the suite name at the top. It is the test assembly name unless you set it in `Startup`:

```csharp
public void Configure(TestFuznConfiguration configuration)
{
    configuration.SuiteName = "Product API Tests";
}
```

Cockpit does not use this name: it takes the suite from `--cockpit-suite`. See [Cockpit](cockpit.md).

---

## `[Metadata]` Attribute

Adds key-value metadata pairs to tests. Multiple attributes can be applied. Metadata is displayed in test reports.

```csharp
[Test]
[Metadata("Category", "API")]
[Metadata("Priority", "High")]
[Metadata("Owner", "Team-Backend")]
public async Task Verify_product_crud_operations() { ... }
```

---

[← Back to Table of Contents](README.md)
