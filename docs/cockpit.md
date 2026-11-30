# Cockpit

Cockpit shows the results of all your test frameworks in one place. A normal test run sends nothing to it. To send, pick one of these:

| What | How | What happens |
|------|-----|--------------|
| **Upload** | `cockpit upload --framework testfuzn` after the tests | A finished run goes into Cockpit, the same way as for every other framework (see [Importing results](https://fuznlabs.com/docs/cockpit/importing-results) and Cockpit's **Send results** page). It runs again safely: Cockpit imports a run once. |
| **Cockpit** | `--cockpit`, `TESTFUZN_COCKPIT_ENABLED=true` or `"Enabled": true` under `TestFuzn:Cockpit` in your node file | The tests run on your machine. One load test sends live charts while it runs; a second load test in the same run fails. At the end of the run, TestFuzn sends the report with all tests. |
| **Cluster** | `--cluster`, `TESTFUZN_CLUSTER_ENABLED=true` or `"Enabled": true` under `TestFuzn:Cluster` in your node file | One load test runs on the workers, live in Cockpit. The controller sends its report. See [Cluster Runs](cluster-runs.md). |

`--cockpit` and `--cluster` are settings like any other (see [TestFuzn Settings](configuration.md#testfuzn-settings)). They work the same in every runner: `dotnet test`, Test Explorer and `testfuzn`. Put `Enabled` in your node file, `appsettings.node-{machine}.json`, not in `appsettings.json`: there every run of every developer would send.

## Settings

```json
{
  "TestFuzn": {
    "Cockpit": {
      "Url": "https://cockpit.example.com",
      "Suite": "Checkout",
      "Source": "local"
    }
  }
}
```

| Setting | Flag | Variable | appsettings key |
|---------|------|----------|-----------------|
| Send to Cockpit | `--cockpit` | `TESTFUZN_COCKPIT_ENABLED` | `TestFuzn:Cockpit:Enabled` |
| URL | `--cockpit-url` | `TESTFUZN_COCKPIT_URL` | `TestFuzn:Cockpit:Url` |
| API key | `--cockpit-api-key` | `TESTFUZN_COCKPIT_API_KEY` | `TestFuzn:Cockpit:ApiKey` |
| Suite | `--cockpit-suite` | `TESTFUZN_COCKPIT_SUITE` | `TestFuzn:Cockpit:Suite` |
| Source | `--cockpit-source` | `TESTFUZN_COCKPIT_SOURCE` | `TestFuzn:Cockpit:Source` |
| Open the live page in the browser | `--cockpit-open-browser` | `TESTFUZN_COCKPIT_OPEN_BROWSER` | `TestFuzn:Cockpit:OpenBrowser` |

- A flag wins, then a variable, then your node file, then the other appsettings files.
- `--cockpit` and `--cockpit-open-browser` are switches. The bare flag (`--cockpit`) or `=true` turns one on, `=false` turns it off. In a variable or appsettings, use `true` or `false`.
- The key belongs to a Cockpit project. In CI, take it from a secret.
- The suite is the name of the suite in Cockpit. Never the suite name in code, so renaming it in code changes nothing in Cockpit.
- The source is Cockpit's name for the kind of run, e.g. `local` or `nightly`.
- Put `"Source": "local"` in the project's appsettings, so a run from a laptop never mixes into the team's history. A pipeline sets `TESTFUZN_COCKPIT_SOURCE=nightly` (or similar) for its own runs.
- The suite and the source must exist in Cockpit. Create them on Cockpit's **Send results** page; Cockpit refuses a suite or source it does not have.
- Settings alone send nothing. With `--cockpit` or `--cluster`, a missing URL, API key, suite or source stops the run at the start, with one message that lists every missing value and where to set it.
- `OpenBrowser` is on by default. It opens the live page in your browser when the load test starts. It never opens on a CI server (`CI`, `TF_BUILD`, `GITHUB_ACTIONS` and the like are set).
- Branch, commit and build number come from what GitHub Actions, Azure Pipelines and GitLab set. Without those, the branch and commit come from git, when the tests run inside a git repository.
- The full log file is never sent, because it can be very large. Each test sends its short log instead: the start and the end of its lines (see [Logging](steps.md#logging)). In a pipeline, Cockpit also links to the build page of GitHub Actions, Azure Pipelines or GitLab.

## What `--cockpit` Does

It is the same in every runner: `dotnet test`, Test Explorer and `testfuzn`.

- A run takes one load test. It sends live data while it runs, and its result when it is done, so the live page shows if each scenario passed or failed. A second load test in the same run fails at once without running: "--cockpit runs one load test per run". Standard tests run as normal and send no live data.
- To send several load tests, run `dotnet test` without `--cockpit`, then `cockpit upload`.
- TestFuzn prints the live link, `Live: <link>`. The browser opens the live page when the load test starts (`OpenBrowser`, never in CI). This matters in Test Explorer, which shows the test output only at the end.
- At the end of the run, TestFuzn sends the report with all tests to Cockpit (`/api/reports/import`, the same as `cockpit upload`), without log files. The exe and `testfuzn` print `Sent the report to Cockpit: <link>`; `dotnet test` and Test Explorer do not show that line. Cockpit links the report to the live data.
- If Cockpit refuses the report, the run fails with Cockpit's reason.

## From the Terminal

```bash
# All tests, under MSTest
dotnet test --cockpit

# One test, with the live view in the terminal too
dotnet run --project MyTests -- testfuzn MyTests.Checkout.Peak --cockpit
```

`dotnet test` gives the flags to every test project it runs (see [TestFuzn Settings](configuration.md#testfuzn-settings)).

## From Visual Studio or Rider

Put `Enabled` in your node file, next to the project's `appsettings.json`. It works only on your machine:

```json
// appsettings.node-MYLAPTOP.json (your machine name)
{ "TestFuzn": { "Cockpit": { "Enabled": true, "ApiKey": "<your project API key>" } } }
```

Then right-click a load test in Test Explorer and click **Run** (or **Debug**). No launch profile and no flags are needed.

- Url, Suite and Source can be in `appsettings.json`, for the whole team. Put `Enabled` in your node file, so only your machine sends. Put Url, ApiKey, Suite or Source there too when you need your own.
- Set `"Enabled": false`, or remove it, to turn it off.
- `TESTFUZN_COCKPIT_ENABLED=true` does the same, e.g. from a runsettings file, but it wins over every project's files.

A launch profile is optional. Use it only for the live view in the terminal with the debugger. Add it to `Properties/launchSettings.json`, pick the profile and press F5:

```json
{
  "profiles": {
    "Checkout peak in Cockpit": { "commandName": "Project", "commandLineArgs": "testfuzn MyTests.Checkout.Peak --cockpit" }
  }
}
```

## From a Pipeline

The default stays: run `dotnet test`, then a separate `cockpit upload` step. `--cockpit` is an alternative: `dotnet test --cockpit` sends the live charts of the load tests while they run, and the report at the end. The browser never opens in CI.

## Keep a Run in Cockpit's History

Cockpit makes the run from its report and links the live charts to it, matched by the test run id. With `--cockpit` the report arrives at the end of the run. When no report arrives, e.g. the process was killed, the live data stays on the [Live load tests page](#the-live-load-tests-page) for a day, then Cockpit deletes it.

## What `--cockpit` Sends

| When | What |
|------|------|
| Before the load test starts | Opens the run's live page (`POST /api/testfuzn/live`, type `start`) with the test run id, suite, source, branch, commit and environments. Cockpit answers with the link to the run on the project's Live load tests page. |
| Every sink write | One point per scenario and step for the interval since the previous write: ok and failed counts, mean, p50, p90, p95, p99. One row per load machine: CPU, memory, start lag. The test has the same full name as in the report and in cluster runs. |
| At the end of the run | The report with all tests (`POST /api/reports/import`), without log files. |

Live points are per interval, because a cumulative p95 flattens as a run goes on and hides spikes; TestFuzn computes them from its histograms. The report's end numbers are for the whole measurement.

A failed live send is not retried and never fails the test; the live chart gets a gap and the end result still comes from the report. The API key goes in the `X-Api-Key` header.

In a [cluster run](cluster-runs.md) the controller sends the live points itself, and the suite, source, branch, commit and build number go with the run. The API key stays on the machine that started the run.

## The Live Load Tests Page

Every project in Cockpit has a **Live load tests** page in its menu, after **Tests**. **All projects** has it too. It shows live data and cluster data only. The full results always come in through **Test runs**: from the report that TestFuzn sends at the end of a run, or from `cockpit upload` in CI.

- One list of the runs from the last day, newest first: local runs (`--cockpit`) and [cluster runs](cluster-runs.md) together. Each row shows the test (its group and name, as in Tests), the suite, the type (Local or Cluster), the status (Queued, Starting, Running, Passed, Failed, Stopped, Lost, or No result when no report came in), how long it took, where it runs (the machine, or the pool), the number of workers of a cluster run, who started a cluster run and when it started. The chips Local, Cluster, Running, Passed and Failed show the count of each and filter the list. The suite and source lists show the number of runs too.
- Open a run for its details and its live charts (iterations per second, durations, CPU per load machine); they start at the run's beginning even when you open the page late. When the report is in, the run links to its results in Test runs.
- A cluster run also has a **Stop** button. The person who started the run sees who stopped it. On a queued run, Stop takes it out of the queue.
- **Cluster workers**, above the list: the free workers, the cluster runs that run now, and the cluster runs that passed and failed in the last day. Open it for every pool with how many workers are free, and a warning when its workers run different TestFuzn versions; every worker, free or busy, with which run, test and person, and the runs it is the controller of. All projects share the workers.

Cluster runs go through Cockpit: it is the hub of a TestFuzn cluster. Clients, workers and controllers call it over HTTP(S), and it keeps the runs, the builds and the reports. Turn the cluster on in Cockpit's settings; until then **Cluster workers** shows how to turn it on, and local runs still show. **Cockpit settings → Integrations** (the gear icon at the top right) shows whether it is on:

| Cockpit setting | Or the environment variable | Meaning |
|-----------------|-----------------------------|---------|
| `Cockpit:TestFuzn:WorkerKey` | `COCKPIT_TESTFUZN_WORKER_KEY` | The key workers use (`TESTFUZN_WORKER_KEY`). Setting it turns the integration on. |
| `Cockpit:TestFuzn:StorePath` | `COCKPIT_TESTFUZN_STORE` | Where builds and reports are kept. Default `data/testfuzn` under Cockpit's folder; in Docker, put it on a volume. |

- Test projects and pipelines use a project API key; the run belongs to that project.
- Runs and their reports are kept 7 days, live points a day, and a build a day after it was last used.
- Cockpit, the workers and the test projects must use the same TestFuzn version.

---

[← Back to Table of Contents](README.md)
