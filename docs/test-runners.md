# Test Runners

TestFuzn tests run with MSTest: in Test Explorer, with `dotnet test`, or with the test exe. That is a test run, and it is the normal way to run them.

There is a second way, for one load test at a time: a load run. It starts with the word `load` and shows live output in the terminal. The same test code works in both, and TestFuzn settings work in both.

| How the tests start | Runner |
|---|---|
| `dotnet test`, or Test Explorer in an IDE | **MSTest**: no console output while a test runs |
| The test exe with no arguments, or with arguments that do not start with the word `load`, e.g. `--tags-filter-include=smoke`, `--target-environment=staging` | **MSTest** |
| The test exe with `load` as the first argument: `MyTests.exe load MyTests.Checkout.Peak` | **Load run**: one test, with a live view while a load test runs |

In short: run tests in your IDE or with `dotnet test` as usual. Put `load <test name>` after the exe to watch one test in the terminal.

---

## Test runs with MSTest

```bash
# All tests
dotnet test

# With a TestFuzn option
dotnet test --target-environment=staging

# The built test exe: the same run, with no SDK and no rebuild
MyProject.Tests.exe
MyProject.Tests.exe --tags-filter-include=smoke
```

- Standard tests and load tests run together. A load test here is one more test: it passes or fails on its assertions.
- There is no live view. The summary of a load test goes to MSTest's test output as plain tables.
- TestFuzn options work here, e.g. `--target-environment=staging`; see [TestFuzn Settings](configuration.md#testfuzn-settings). To run a part of the tests, use tags; see [Filtering Tests](filtering.md). Test Explorer passes no options: use `appsettings.json` or variables there.
- Reports are written to the `TestFuznResults` folder next to the test assembly; see [Test Reports](test-reports.md).
- To send the results to Cockpit, set `TestFuzn:Cockpit:SendResults`, or use `cockpit upload` in a pipeline; see [Cockpit](cockpit.md).

---

## Load runs

A load run is for a load test that you want to watch, or that is too heavy to run with the other tests.

```bash
# One test, by its full name: Namespace.Class.Method
MyProject.Tests.exe load MyProject.Tests.ProductLoadTests.Load_products_endpoint

# The same with dotnet run
dotnet run --project MyProject.Tests -- load MyProject.Tests.ProductLoadTests.Load_products_endpoint

# One test, by a part of its name that matches only that test
MyProject.Tests.exe load Load_products

# A menu to pick the test from
MyProject.Tests.exe load

# The full name of every test, one per line
MyProject.Tests.exe load list

# Only the tests whose name contains the text. * matches any text
MyProject.Tests.exe load list products
MyProject.Tests.exe load list *LoadTests.Load_*

# The help: usage and every option
MyProject.Tests.exe load --help
```

- `load` runs one test. A load test shows the live view in the terminal. A standard test runs as normal, when no mode with Cockpit is given.
- The built executable needs no SDK and no rebuild, which suits containers and CI.
- The test name can be a part of the name. Case does not matter. With a `*`, the whole name must match, and `*` is any text. A full name, or a method name that only one test has, always wins.
- No test name, or a part that matches more than one test: a menu shows the tests to pick from. Arrow keys move, typing filters, Enter picks, Esc quits.
- No `--mode`: a menu shows the modes to pick from, with the cursor on `local`.
- Without a real terminal (CI, a log file) there are no menus. A missing or unclear name prints the matches or the usage and exits with code 1. A missing `--mode` is `local`.
- Two names, or a name that matches no test: the run exits with code 1 and tells you to use `load list`.
- Options come after the name, e.g. `load MyTests.Checkout.Peak --target-environment=staging`. They are the same options as in a test run; see [TestFuzn Settings](configuration.md#testfuzn-settings).
- One option works only here: `--mode`. It says where the load runs and what goes to Cockpit, e.g. `--mode=local-cockpit` shows the load test live in Cockpit too, and `--mode=cluster` runs it on the workers. `local` sends nothing to Cockpit. See [Cockpit](cockpit.md#modes) and [Cluster Runs](cluster-runs.md).
- Cluster workers start the exe with their own internal options. You never use them.

### A shortcut script

To skip the long command, put a script for each test project in the root of your repository, e.g. `load-myproject.ps1`. It has one line:

```powershell
dotnet run --no-launch-profile --project $PSScriptRoot/src/MyProject.Tests -- load @args
```

```powershell
.\load-myproject.ps1
.\load-myproject.ps1 list
.\load-myproject.ps1 list products
.\load-myproject.ps1 Load_products --mode=local-cockpit
```

### The live view

A load test updates live while it runs, then prints the same sections as the summary when it ends. The names and columns match the HTML report. With a mode that sends to Cockpit, a `Live:` line with the link to the live page is under the environments:

```
────────────────────────────────────────────────────────────────────────────────────────────────
  ⬢ TestFuzn
  Execution Environment: -    Target Environment: test

  Scenario - Checkout flow                                                    ⠙ Running   2m 15s

  Test Phases ──────────────────────────────────────────────────────────────────────────────────
  Phase           Duration  Started   Ended
  Init            2s        14:04:21  14:04:23
  Warmup          30s       14:04:23  14:04:53
    Fixed Load - Rate: 10, Interval: 0:00:01, Duration: 0:00:30 (Warmup)
  Execution       1m 43s    14:04:53  —
    Fixed Load - Rate: 400, Interval: 0:00:01, Duration: 0:05:00
  Cleanup         —         —         —
  Total Test Run  2m 15s    14:04:21  —

  Iterations ───────────────────────────────────────────────────────────────────────────────────
  Total Iterations 12512    Successful 12480 (99.7%)    Failed 32 (0.3%)    Iterations/s 142
  Warmup 1203

  Step Performance ─────────────────────────────────────────────────────────────────────────────
  Step                 Type    Count  Per Second    Mean  Median     P75     P90     P95     P99
  All Steps (Summary)  Ok      12480         142   38 ms   35 ms   48 ms   60 ms   72 ms   94 ms
                       Failed     32           1  102 ms   99 ms  110 ms  125 ms  140 ms  160 ms
  Add to cart          Ok       6250          71   18 ms   16 ms   22 ms   31 ms   40 ms   55 ms
                       Failed      2           1  102 ms   99 ms  110 ms  125 ms  140 ms  160 ms
  Checkout             Ok       6230          69   58 ms   52 ms   70 ms   80 ms   90 ms  130 ms
                       Failed     30           1  102 ms   99 ms  110 ms  125 ms  140 ms  160 ms
    → Pay              Ok       6230          69   22 ms   20 ms   26 ms   44 ms   61 ms
  q quit
```

Press `q`, or `Ctrl+C` at any time, to stop the run: the load producers stop, in-flight iterations and the cleanup hooks complete, the summary is written for what completed, and the runner exits with code 1.

### Without a terminal

In CI, in a container, or with the output piped to a file, the runner writes no escape sequences. It prints one line per scenario per second instead, plus a line for each phase change, then the summary:

```
[Checkout flow] phase: Warmup
[Checkout flow] elapsed 00:00:08  iterations 105  successful 104  failed 1  iterations/s 40  p95 513 ms
[Checkout flow] phase: Execution
[Checkout flow] completed  elapsed 00:00:19  iterations 840  successful 807  failed 33  p95 519 ms
```

`iterations`, `successful` and `failed` count measurement iterations only; warmup is excluded. The final line reads `completed`, `stopped`, `failed` or `skipped`. Set `NO_COLOR` to drop the colors and keep the layout, and wrap the runner in `timeout --foreground`, not plain `timeout`, or it cannot read the terminal.

### Exit codes

| Code | Meaning |
|------|---------|
| 0 | Test passed (or was skipped) |
| 1 | Test failed, the run was stopped, no test name or more than one was given, the name matched no test or more than one, or the arguments were invalid |

Reports are written to the `TestFuznResults` folder next to the test assembly, the same place as in a test run. The summary prints the path of the HTML report as its last line.

## Setup

There is nothing to set up. `Fuzn.TestFuzn.Adapters.MSTest` adds an entry point to the test project. It calls `TestFuznHost.Run(args)`, which finds your `Startup` class and picks the runner as above.

### Your own Main

To run code around the test run, or to pick the startup class yourself, turn off the added entry point in the test project:

```xml
<TestFuznGenerateEntryPoint>false</TestFuznGenerateEntryPoint>
```

Then add a `Program.cs`:

```csharp
using Fuzn.TestFuzn;

namespace MyProject.Tests;

internal static class Program
{
    public static Task<int> Main(string[] args) => TestFuznHost.Run<Startup>(args);
}
```

A test project with more than one `IStartup` class needs this, because `TestFuznHost.Run(args)` cannot pick one.

---

See [Load Testing](load-testing.md) for simulations and assertions, and [Cluster Runs](cluster-runs.md) for running a load test on other nodes with `--mode=cluster`. To watch a load test in Cockpit, add `--mode=local-cockpit` after `load <test name>`; see [Cockpit](cockpit.md#modes).

---

[← Back to Table of Contents](README.md)
