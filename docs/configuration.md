# Configuration Management

TestFuzn provides a flexible configuration system that allows you to manage test settings through `appsettings.json` files.

For environment-specific configuration file overrides, see [Environments](environments.md).

---

## Basic Configuration

Configuration is loaded from `appsettings.json` in your test project directory. All TestFuzn-specific settings should be placed under the `TestFuzn` section:

```json
{
  "TestFuzn": {
    "Values": {
      "BaseUrl": "https://localhost:44316",
      "Timeout": 30,
      "MaxRetries": 3
    },
    "Auth": {
      "Username": "admin",
      "Password": "admin123"
    }
  }
}
```

---

## TestFuzn Settings

TestFuzn settings work in every run: `dotnet test`, Test Explorer, the test exe and the [TestFuzn runner](test-runners.md) (`testfuzn <test name>`). Every setting has a flag, a variable and an appsettings key. It can come from four places. The first one found wins:

1. A flag, e.g. `--target-environment=staging`. Flags work in `dotnet test` (`dotnet test --target-environment=staging`), with the test exe, and after `testfuzn <test name>`. `dotnet test --help` lists them. Test Explorer in an IDE passes no flags: use appsettings there. `dotnet test` gives the flags to every test project it runs, and a project without TestFuzn rejects them as unknown, so run it on the TestFuzn project or use variables. A flag never picks the runner.
2. A variable, e.g. `TESTFUZN_TARGET_ENVIRONMENT`.
3. Your node file, `appsettings.node-{node name}.json`. It loads last, so it wins over the other files.
4. The other appsettings files, e.g. `"TestFuzn": { "TargetEnvironment": "staging" }`.

| Setting | Flag | Variable | appsettings key |
|---------|------|----------|-----------------|
| Target environment | `--target-environment` | `TESTFUZN_TARGET_ENVIRONMENT` | `TestFuzn:TargetEnvironment` |
| Execution environment | `--execution-environment` | `TESTFUZN_EXECUTION_ENVIRONMENT` | `TestFuzn:ExecutionEnvironment` |
| Tags to include | `--tags-filter-include` | `TESTFUZN_TAGS_FILTER_INCLUDE` | `TestFuzn:TagsFilterInclude` |
| Tags to exclude | `--tags-filter-exclude` | `TESTFUZN_TAGS_FILTER_EXCLUDE` | `TestFuzn:TagsFilterExclude` |
| Results folder | `--results-directory` | `TESTFUZN_RESULTS_DIRECTORY` | `TestFuzn:ResultsDirectory` |
| Result folders to keep | `--keep-last-n-runs` | `TESTFUZN_KEEP_LAST_N_RUNS` | `TestFuzn:KeepLastNRuns` |
| Send to Cockpit (a switch, see [Cockpit](cockpit.md)) | `--cockpit` | `TESTFUZN_COCKPIT_ENABLED` | `TestFuzn:Cockpit:Enabled` |
| Cockpit URL | `--cockpit-url` | `TESTFUZN_COCKPIT_URL` | `TestFuzn:Cockpit:Url` |
| Cockpit API key | `--cockpit-api-key` | `TESTFUZN_COCKPIT_API_KEY` | `TestFuzn:Cockpit:ApiKey` |
| Cockpit suite | `--cockpit-suite` | `TESTFUZN_COCKPIT_SUITE` | `TestFuzn:Cockpit:Suite` |
| Cockpit source | `--cockpit-source` | `TESTFUZN_COCKPIT_SOURCE` | `TestFuzn:Cockpit:Source` |
| Open the live page in the browser (a switch, default `true`, never in CI) | `--cockpit-open-browser` | `TESTFUZN_COCKPIT_OPEN_BROWSER` | `TestFuzn:Cockpit:OpenBrowser` |
| Run on the cluster (a switch, see [Cluster Runs](cluster-runs.md)) | `--cluster` | `TESTFUZN_CLUSTER_ENABLED` | `TestFuzn:Cluster:Enabled` |
| Cluster pool | `--cluster-pool` | `TESTFUZN_CLUSTER_POOL` | `TestFuzn:Cluster:Pool` |
| Cluster workers | `--cluster-workers` | `TESTFUZN_CLUSTER_WORKERS` | `TestFuzn:Cluster:Workers` |
| Cluster package path | `--cluster-package-path` | `TESTFUZN_CLUSTER_PACKAGE_PATH` | `TestFuzn:Cluster:PackagePath` |

A switch is on with the bare flag (`--cockpit`) or `=true`, and off with `=false`. In a variable or appsettings, use `true` or `false`. Other flags take a value after `=`, e.g. `--cluster-pool=docker`.

Under `dotnet test` and the test exe without `testfuzn`, `--results-directory` is MSTest's own option. TestFuzn's results folder then comes from `TESTFUZN_RESULTS_DIRECTORY` or `TestFuzn:ResultsDirectory`.

Tags take a comma-separated list (`"smoke,api"`) or a JSON array (`["smoke", "api"]`).

The target and execution environment pick which appsettings files load (see [Environments](environments.md)). So in appsettings they are read only from `appsettings.json` and your node file. In the files they pick, e.g. `appsettings.target-staging.json`, they are ignored.

Some advice:
- **In the IDE:** `appsettings.json` for the project, your node file for you. Each test project has its own files, so each can run against its own environment, in Rider too.
- **Cockpit and cluster:** put `Enabled` in your node file, e.g. `{ "TestFuzn": { "Cockpit": { "Enabled": true } } }` in `appsettings.node-MYLAPTOP.json`. In `appsettings.json` every run of every developer would send.
- **API key:** in CI, take it from a secret. Do not commit a node file that holds a key.
- **runsettings:** it still works, because it sets variables. A variable wins over your files, so a runsettings file shared by all projects overrides every project's `appsettings.json`.

Copy all the files to the output folder, so a new node file needs no project change:

```xml
<ItemGroup>
  <None Update="appsettings*.json" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

---

## Accessing Configuration Values

### Simple Values

Use `context.AppConfiguration.GetRequiredValue<T>()` to retrieve values from `TestFuzn:Values`:

```csharp
// Get a string value
var baseUrl = context.AppConfiguration.GetRequiredValue<string>("BaseUrl");

// Get a numeric value
var timeout = context.AppConfiguration.GetRequiredValue<int>("Timeout");

// Check if a value exists before accessing
if (context.AppConfiguration.HasValue("MaxRetries"))
{
    var retries = context.AppConfiguration.GetRequiredValue<int>("MaxRetries");
}
```

### Configuration Sections

Use `context.AppConfiguration.GetRequiredSection<T>()` to bind entire sections to strongly-typed objects:

```csharp
public class AuthConfig
{
    public string Username { get; set; }
    public string Password { get; set; }
}

// Retrieve and bind the section
var authConfig = context.AppConfiguration.GetRequiredSection<AuthConfig>("Auth");

// Check if a section exists
if (context.AppConfiguration.HasSection("Auth"))
{
    var config = context.AppConfiguration.GetRequiredSection<AuthConfig>("Auth");
}
```

---

## Using Configuration in Tests

```csharp
[TestClass]
public class ProductHttpTests : Test
{
    [Test]
    public async Task Call_api_with_configured_settings()
    {
        await Scenario()
            .Step("Call Products API", async context =>
            {
                var baseUrl = context.AppConfiguration.GetRequiredValue<string>("BaseUrl");
                var timeout = context.AppConfiguration.GetRequiredValue<int>("Timeout");

                var response = await context.CreateHttpRequest($"{baseUrl}/api/Products")
                    .WithTimeout(TimeSpan.FromSeconds(timeout))
                    .Get();

                Assert.IsTrue(response.IsSuccessful);
            });
    }
}
```

---

## Accessing Configuration Outside of Steps

You can also access configuration values outside of step actions using `GlobalState.AppConfiguration`:

```csharp
var baseUrl = GlobalState.AppConfiguration.GetRequiredValue<string>("BaseUrl");
```

This is useful in lifecycle hooks (`IBeforeSuite`, `IBeforeTest`, etc.) or anywhere you don't have access to the step context.

---

## API Reference

| Method | Description |
|--------|-------------|
| `context.AppConfiguration.HasValue(key)` | Returns `true` if `TestFuzn:Values:{key}` exists |
| `context.AppConfiguration.GetRequiredValue<T>(key)` | Gets value from `TestFuzn:Values:{key}`, throws if not found |
| `context.AppConfiguration.HasSection(sectionName)` | Returns `true` if `TestFuzn:{sectionName}` exists |
| `context.AppConfiguration.GetRequiredSection<T>(sectionName)` | Binds `TestFuzn:{sectionName}` to type `T`, throws if not found |

---

[← Back to Table of Contents](README.md)
