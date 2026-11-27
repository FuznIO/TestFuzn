# Environments

TestFuzn supports two types of environments and node-specific overrides. Environments control both **which configuration files are loaded** and **which tests are executed**.

---

## Target Environment

The **target environment** represents the system under test (e.g., dev, staging, production).

Set via (the first one found wins):
- Command line: `--target-environment=<value>` (`dotnet test`, the test exe, or after `testfuzn <test name>`)
- Environment variable: `TESTFUZN_TARGET_ENVIRONMENT`
- `TestFuzn:TargetEnvironment` in your node file or in `appsettings.json`

Example files:
- `appsettings.target-dev.json` - Settings for testing against dev
- `appsettings.target-staging.json` - Settings for testing against staging
- `appsettings.target-prod.json` - Settings for testing against production

```json
// appsettings.target-staging.json
{
  "TestFuzn": {
    "Values": {
      "BaseUrl": "https://staging.example.com",
      "ApiKey": "staging-key-12345"
    }
  }
}
```

### Filtering Tests by Target Environment

Use the `[TargetEnvironments]` attribute to restrict a test to specific environments. Tests are skipped when the current target environment does not match:

```csharp
[Test]
[TargetEnvironments("Dev", "Test", "Staging")]
public async Task Test_that_should_not_run_in_production() { ... }
```

See [Filtering Tests](filtering.md) for more on `[Tags]`, `[Skip]`, and other test selection options.

---

## Execution Environment

The **execution environment** represents where the tests are running (e.g., local machine, CI server, cloud agent).

Set via (the first one found wins):
- Command line: `--execution-environment=<value>` (`dotnet test`, the test exe, or after `testfuzn <test name>`)
- Environment variable: `TESTFUZN_EXECUTION_ENVIRONMENT`
- `TestFuzn:ExecutionEnvironment` in your node file or in `appsettings.json`

Example files:
- `appsettings.exec-local.json` - Settings for local development
- `appsettings.exec-ci.json` - Settings for CI/CD pipeline
- `appsettings.exec-cloud.json` - Settings for cloud-based test agents

```json
// appsettings.exec-ci.json
{
  "TestFuzn": {
    "Values": {
      "Timeout": 60,
      "Headless": true
    }
  }
}
```

---

## Combined Environment Overrides

You can create files that apply only when both execution and target environments match:

```json
// appsettings.exec-ci.target-staging.json
{
  "TestFuzn": {
    "Values": {
      "BaseUrl": "https://internal-staging.example.com",
      "UseInternalNetwork": true
    }
  }
}
```

---

## Node-Specific Overrides

You can have node-specific configuration. The **node name** comes from **Environment.MachineName**, and the file name starts with `node-`.

Example: on a machine named `worker-01`, TestFuzn loads `appsettings.node-worker-01.json`.

The node file is also your own file: it works only on your machine. Put what you want different from the team there, e.g. `{ "TestFuzn": { "TargetEnvironment": "staging" } }` to run this project against staging.

The two environments pick which files load, so TestFuzn reads them first from `appsettings.json` and the node file (the node file wins), then loads the files below. A `TargetEnvironment` or `ExecutionEnvironment` inside an environment file is ignored.

---

## Configuration File Loading Order

Environment and node-specific configuration files are loaded in a specific order, with later files overriding values from earlier ones:

1. `appsettings.json` (required)
2. `appsettings.exec-{executionEnv}.json` (optional)
3. `appsettings.target-{targetEnv}.json` (optional)
4. `appsettings.exec-{executionEnv}.target-{targetEnv}.json` (optional)
5. `appsettings.node-{nodeName}.json` (optional)

### Precedence Example

Given:
- Execution environment: `ci`
- Target environment: `staging`
- Node name: `worker-01`

Files are loaded in this order (later values override earlier):

1. `appsettings.json`
2. `appsettings.exec-ci.json`
3. `appsettings.target-staging.json`
4. `appsettings.exec-ci.target-staging.json`
5. `appsettings.node-worker-01.json`

See [Configuration](configuration.md) for details on `appsettings.json` structure and the `AppConfigurationManager` API.

---

[← Back to Table of Contents](README.md)
