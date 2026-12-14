# Run From a Pipeline

A pipeline runs a load test on the cluster the same way a developer does: the build agent only needs outbound access to Cockpit. It uploads the build, waits, prints the result and fails the job when the test fails. Do not use a detach mode here: it returns at once with exit code 0, whatever the result.

```yaml
name: load-test
on: workflow_dispatch
jobs:
  load:
    runs-on: ubuntu-latest
    env:
      TESTFUZN_COCKPIT_URL: https://cockpit.example.com
      TESTFUZN_COCKPIT_API_KEY: ${{ secrets.COCKPIT_API_KEY }}
      TESTFUZN_COCKPIT_SUITE: load-tests
    steps:
      - uses: actions/checkout@v4
      - run: dotnet build MyTests/MyTests.csproj -c Release
      - run: dotnet MyTests/bin/Release/net10.0/MyTests.dll load MyTests.ProductLoadTests.Load_products --mode=cluster-save
```

The same file is in [`examples/cluster/github-actions.yml`](../examples/cluster/github-actions.yml). Other CI systems use the same steps.

- The API key is the project's API key from its settings in Cockpit; the run belongs to that project.
- One command runs one load test. For several load tests, run one command per test.

## Results in Cockpit

A cluster run needs a suite (`TESTFUZN_COCKPIT_SUITE`, or `TestFuzn:Cockpit:Suite` in appsettings), and it must exist in Cockpit; without it the run stops before it starts. The run goes to the suite's source Default. With `--mode=cluster-save`, the run goes into the project's Test runs when it ends: the controller sends the report, with the branch, commit, build number and pull request of the pipeline. No upload step is needed. With `--mode=cluster`, the run stays on the Live load tests page, and its **Add to Test runs** button keeps it later.

Standard tests, and load tests that run on the build agent itself, send their report with a `cockpit upload` step after `dotnet test` (see Cockpit's **Send results** page). `TestFuzn:Cockpit:SendResults` works the same in a pipeline as on your computer: leave it off there when a `cockpit upload` step sends the report. Cockpit imports a run once, so nothing breaks, but one way is enough (see [Cockpit](cockpit.md#from-a-pipeline)).

---

[← Back to Table of Contents](README.md)
