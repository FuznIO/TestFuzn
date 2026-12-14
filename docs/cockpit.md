# Cockpit

Cockpit shows the results of all your test frameworks in one place. TestFuzn has two kinds of runs, and each has one way to reach Cockpit:

- A **test run** is your normal run: `dotnet test`, Test Explorer or the test exe. It runs standard tests and load tests together.
- A **load run** runs one load test alone, with the live view in the terminal: `load <test name>`. Use it for a long or heavy load test.

| Run | Where | You want | You do |
|-----|-------|----------|--------|
| Test run | A pipeline | The results in Cockpit | `cockpit upload --framework testfuzn` after the tests, the same way as for every other framework (see Cockpit's **Send results** page). It runs again safely: Cockpit imports a run once. |
| Test run | Your computer | The results in Cockpit | `"SendResults": true` under `TestFuzn:Cockpit` in appsettings. TestFuzn sends the report after each test run, from Test Explorer too. |
| Load run | Anywhere | One load test live in Cockpit, here or on the workers | `load <test name> --mode=<mode>`. See [Modes](#modes). |

A normal test run with no `SendResults` sends nothing to Cockpit.

## Modes

```bash
dotnet run --project MyTests -- load MyTests.Checkout.Peak --mode=cluster-save
```

`--mode` says everything a load run does. Each value is complete, so there is nothing to combine:

| Mode | The load runs | Live in | Added to Test runs in Cockpit | The terminal |
|------|---------------|---------|-------------------------------|--------------|
| `local` (default) | Here | Terminal | No | Waits |
| `local-cockpit` | Here | Terminal and Cockpit | No | Waits |
| `local-cockpit-save` | Here | Terminal and Cockpit | Yes | Waits |
| `cluster` | On the workers | Terminal and Cockpit | No | Waits |
| `cluster-save` | On the workers | Terminal and Cockpit | Yes | Waits |
| `cluster-detach` | On the workers | Cockpit | No | Returns at once |
| `cluster-save-detach` | On the workers | Cockpit | Yes | Returns at once |

How to read a mode:

- The first word says where the load runs: `local` on the node where you start it, `cluster` on the workers (see [Cluster Runs](cluster-runs.md)).
- `-cockpit` shows a local run live in Cockpit too. A cluster run is always live in Cockpit.
- `-save` adds the run to **Test runs**, Cockpit's run history. It is then kept, it counts in the test's history, and later runs are compared with it.
- Without `-save`, the run is only on Cockpit's [Live load tests page](#the-live-load-tests-page), and Cockpit deletes it with the old live data. Use this to try things out. If the run was good, click **Add to Test runs** on its live page to keep it.
- `-detach` sends the run to the workers and returns at once, with exit code 0. You can close your computer. Follow or stop the run on its live page in Cockpit.

Rules:

- `--mode` is not a setting. It exists only on the command line, after `load <test name>`. No file and no variable can set it, so a run from Test Explorer never goes live or to the workers by mistake. With `dotnet test` or the test exe without `load`, `--mode` stops the run: "--mode is for a load run. It runs one load test: load <test name> --mode=<mode>."
- A wrong value stops the run and prints this table.
- Every mode but `local` runs one load test and needs Cockpit's [URL, API key and suite](#settings). A standard test stops with a message: run it without `--mode`.
- A load run sends only what its mode says. `SendResults` is for test runs, and a load run ignores it.
- TestFuzn prints the link to the live page, `Live: <link>`. It never opens a browser.
- With a detach mode, the exit code says only that the run was sent. A pipeline that must fail when the load test fails uses `cluster-save`.

## Settings

```json
{
  "TestFuzn": {
    "Cockpit": {
      "Url": "https://cockpit.example.com",
      "Suite": "checkout",
      "SendResults": true
    }
  }
}
```

| Setting | Option | Variable | appsettings key |
|---------|--------|----------|-----------------|
| URL | `--cockpit-url` | `TESTFUZN_COCKPIT_URL` | `TestFuzn:Cockpit:Url` |
| API key | `--cockpit-api-key` | `TESTFUZN_COCKPIT_API_KEY` | `TestFuzn:Cockpit:ApiKey` |
| Suite | `--cockpit-suite` | `TESTFUZN_COCKPIT_SUITE` | `TestFuzn:Cockpit:Suite` |
| Send the results after a test run | `--cockpit-send-results` | `TESTFUZN_COCKPIT_SEND_RESULTS` | `TestFuzn:Cockpit:SendResults` |

- An option wins, then a variable, then your node file, then the other appsettings files.
- `--cockpit-send-results` is a switch. The bare option or `=true` turns it on, `=false` turns it off. In a variable or appsettings, use `true` or `false`.
- The key belongs to a Cockpit project. Do not commit it: put it in your node file, `appsettings.node-{node name}.json`, or in a variable.
- The suite is the key of the suite in Cockpit, such as `checkout`. Cockpit makes the key from the suite name, and a rename in Cockpit keeps it. It is never the suite name in code, so renaming it in code changes nothing in Cockpit.
- There is no source setting. A TestFuzn report lists every test, so a TestFuzn suite in Cockpit has only the source Default, and every run goes there.
- The suite must exist in Cockpit. Create it on Cockpit's **Send results** page; Cockpit refuses a suite it does not have.
- Url, API key and suite alone send nothing. With `SendResults`, or a mode other than `local`, a missing URL, API key or suite stops the run at the start, with one message that lists every missing value and where to set it.
- Branch, commit, build number and pull request come from what GitHub Actions, Azure Pipelines, GitLab CI and Jenkins set, the same way as in `cockpit upload`. In a pull request build, the branch is the pull request's branch and the commit its head, and Cockpit gets the pull request's number, target branch, link and title. Without CI variables, the branch and commit come from git, when the tests run inside a git repository.
- The full log file is never sent, because it can be very large. Each test sends its short log instead: the start and the end of its lines (see [Logging](steps.md#logging)). In a pipeline, Cockpit also links to the build page of GitHub Actions, Azure Pipelines or GitLab.

## What `SendResults` Does

It is for test runs: `dotnet test`, Test Explorer and the test exe.

- At the end of the run, TestFuzn sends the report to Cockpit (`/api/reports/import`, the same as `cockpit upload`), without log files. Nothing is live.
- The report lists every test of the project. A test that did not run is Skipped, so a run of one test from Test Explorer removes no test in Cockpit.
- A run can have any number of load tests. Each one gets its result and its charts in Cockpit after the run.
- The test exe prints `Sent the report to Cockpit: <link>`; `dotnet test` and Test Explorer do not show that line.
- If Cockpit refuses the report, the run fails with Cockpit's reason.
- It works the same on every node. In a pipeline, use `cockpit upload` and leave `SendResults` off there, or Cockpit gets the same run from both. Cockpit imports a run once, so nothing breaks, but one way is enough.
- A load run (`load <test name>`) ignores it. Its [mode](#modes) decides.

Put `SendResults` where it fits your team. In your node file, `appsettings.node-{node name}.json`, only your runs go to Cockpit. In `appsettings.json`, the runs of every node go there, also a pipeline's.

## From Visual Studio or Rider

Test Explorer runs never go live. To get the results of your Test Explorer runs into Cockpit, set `SendResults` and your API key in your node file, next to the project's `appsettings.json`:

```json
// appsettings.node-MYLAPTOP.json (your node name)
{ "TestFuzn": { "Cockpit": { "SendResults": true, "ApiKey": "<your project API key>" } } }
```

To start a load run, add a launch profile to `Properties/launchSettings.json`, pick the profile and press F5. Each test project has its own file, and both Visual Studio and Rider read it:

```json
{
  "profiles": {
    "Checkout peak": { "commandName": "Project", "commandLineArgs": "load MyTests.Checkout.Peak" },
    "Checkout peak live in Cockpit": { "commandName": "Project", "commandLineArgs": "load MyTests.Checkout.Peak --mode=local-cockpit" },
    "Checkout peak on the cluster": { "commandName": "Project", "commandLineArgs": "load MyTests.Checkout.Peak --mode=cluster-save-detach" }
  }
}
```

## From a Pipeline

Run `dotnet test`, then a separate `cockpit upload` step. A load test that must run on the workers is a load run: `load <test name> --mode=cluster-save` (see [Pipelines](pipelines.md)). Cockpit adds it to Test runs itself, so it needs no upload step.

## Keep a Run in Cockpit's History

Test runs is Cockpit's history. A load run gets there in two ways:

- A `-save` mode: Cockpit adds the run when it ends, and links the live charts to it.
- **Add to Test runs** on the run's live page, for a run without `-save`. TestFuzn gives Cockpit the report at the end of every load run with Cockpit, so the button works for as long as the run is on the live page.

When no report arrives, e.g. the process was killed, the run stays on the [Live load tests page](#the-live-load-tests-page) with no button, and Cockpit deletes it with the old live data.

## What a Load Run Sends

For the modes `local-cockpit` and `local-cockpit-save`:

| When | What |
|------|------|
| Before the load test starts | Opens the run's live page (`POST /api/testfuzn/live`, type `start`) with the test run id, suite, branch, commit and environments. Cockpit answers with the link to the run on the project's Live load tests page. |
| Every sink write | One point per scenario and step for the interval since the previous write: ok and failed counts, mean, p50, p90, p95, p99. One row per worker: CPU, memory, start lag. The test has the same full name as in the report and in cluster runs. |
| When the load test is done | The result of each scenario, so the live page shows if it passed or failed. |
| At the end of the run | The report with all tests, without log files. With `local-cockpit-save` Cockpit adds it to Test runs (`POST /api/reports/import`). With `local-cockpit` Cockpit only keeps it for **Add to Test runs** (`POST /api/testfuzn/live/report`). |

Live points are per interval, because a cumulative p95 flattens as a run goes on and hides spikes; TestFuzn computes them from its histograms. The report's end numbers are for the whole measurement.

A failed live send is not retried and never fails the test; the live chart gets a gap and the end result still comes from the report. The API key goes in the `X-Api-Key` header.

In a [cluster run](cluster-runs.md) the controller sends the live points and the report itself, and the suite, branch, commit, build number and pull request go with the run. The API key stays on the node that started the run.

## The Live Load Tests Page

Every project in Cockpit has a **Live load tests** page in its menu, after **Tests**. **All projects** has it too. It shows the load runs: their live data and the cluster. Test runs come in through **Test runs**: from `SendResults`, from `cockpit upload` in CI, or from a load run that is added to Test runs.

- One list of the runs, newest first: local runs (the `local-cockpit` modes) and [cluster runs](cluster-runs.md) together. Each row shows the test (its group and name, as in Tests), the suite, the type (Local or Cluster), the status (Queued, Starting, Running, Passed, Failed, Stopped, Lost, or No result when the run sent no result), how long it took, where it runs (the node, or the pool), the number of workers of a cluster run, who started a cluster run and when it started. The chips Local, Cluster, Running, Passed and Failed show the count of each and filter the list. The suite and source lists show the number of runs too.
- Open a run for its details and its live charts (iterations per second, durations, CPU per worker); they start at the run's beginning even when you open the page late. A run that is in Test runs links to its results there. A run that is not has the button **Add to Test runs**.
- A cluster run also has a **Stop** button. The person who started the run sees who stopped it. On a queued run, Stop takes it out of the queue.
- **Cluster workers**, above the list: the free workers, the cluster runs that run now, and the cluster runs that passed and failed. Open it for every pool with how many workers are free, and a warning when its workers run different TestFuzn versions; every worker, free or busy, with which run, test and person, and the runs it is the controller of. All projects share the workers.

Cluster runs go through Cockpit: it is the hub of a TestFuzn cluster. Clients, workers and controllers call it over HTTP(S), and it keeps the runs, the builds and the reports. Turn the cluster on in Cockpit's settings; until then **Cluster workers** shows how to turn it on, and local runs still show. **Cockpit settings → Integrations** (the gear icon at the top right) shows whether it is on:

| Cockpit setting | Or the environment variable | Meaning |
|-----------------|-----------------------------|---------|
| `Cockpit:TestFuzn:WorkerKey` | `COCKPIT_TESTFUZN_WORKER_KEY` | The key workers use (`TESTFUZN_WORKER_KEY`). Setting it turns the integration on. |
| `Cockpit:TestFuzn:StorePath` | `COCKPIT_TESTFUZN_STORE` | Where builds and reports are kept. Default `data/testfuzn` under Cockpit's folder; in Docker, put it on a volume. |

- Test projects and pipelines use a project API key; the run belongs to that project.
- A cluster run and its report are kept 7 days. Live data is kept 7 days after the last data, and an Admin can change that in Cockpit under Data retention. A build is kept a day after it was last used.
- Cockpit, the workers and the test projects must use the same TestFuzn version.

---

[← Back to Table of Contents](README.md)
