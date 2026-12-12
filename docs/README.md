# TestFuzn Documentation

**TestFuzn** (pronounced "testfusion") is a unified testing framework that brings together **unit tests**, **end-to-end tests**, and **load tests** in a single, streamlined experience.

---

## Table of Contents

### Getting Started
- [Upgrading](../UPGRADING.md) — Breaking changes and the steps to move across them
- [Getting Started](getting-started.md) — Installation, project setup, quick start
- [MSTest Compatibility](mstest.md) — Attribute mapping, lifecycle, what's supported
- [Test Runners](test-runners.md) — Test runs with MSTest, load runs with `load <test name>`, the live view
- [Use With AI](ai.md) — Prompts to set up TestFuzn and write tests and load tests with a coding agent

### Writing Tests
- [Scenarios](scenarios.md) — Standard vs load tests, `[Test]` attribute, execution flow
- [Steps](steps.md) — Steps, sub-steps, comments, attachments, logging
- [Input Data](input-data.md) — Static data, from functions, behaviors, display customization
- [Shared Data](shared-data.md) — Sharing data between steps, custom context models
- [Lifecycle Hooks](lifecycle.md) — Scenario, iteration, test, and suite level hooks
- [Shared Steps](shared-steps.md) — Helper methods, action references, extension methods

### Test Selection
- [Filtering Tests](filtering.md) — `[Tags]`, `[Skip]`, `[TargetEnvironments]`
- [Environments](environments.md) — Target/execution environments, config file overrides

### Plugins
- [HTTP Testing](http-testing.md) — HTTP client setup, requests, authentication, response handling
- [WebSocket Testing](websocket-testing.md) — WebSocket connections, messaging, streaming, auto-reconnect
- [Web UI Testing with Playwright](playwright-testing.md) — Browser automation, device emulation, UI load testing

### Load Testing
- [Load Testing](load-testing.md) — Simulations, warmup, assertions, run-once hooks, statistics
- [Cluster Runs](cluster-runs.md) — `--mode=cluster`, load split, input data
- [Set Up Workers](worker-setup.md) — Cockpit, the worker app, Docker, Kubernetes
- [Run From a Pipeline](pipelines.md) — Cluster load tests in CI
- [Cockpit](cockpit.md) — `SendResults`, `--mode`, live graphs and results in Cockpit

### Configuration
- [Configuration](configuration.md) — `appsettings.json`, `ConfigurationManager` API

### Reporting
- [Test Reports](test-reports.md) — HTML/XML reports, groups, suite name, `[Metadata]`

### Reference
- [API Reference](api-reference.md) — Quick-reference tables for all APIs

---

## 💸 License & Usage

TestFuzn is **100% free** — for personal, organizational, and commercial use.