# TestFuzn
**TestFuzn** (pronounced "testfusion") is a unified testing framework that brings together **unit tests**, **end-to-end tests**, and **load tests** in a single, streamlined experience. It’s designed to bridge the gap between developers and testers by offering clean, readable tests, reports and a consistent testing approach.

🚧 **Pre-1.0**  
> TestFuzn is on a **0.x** version. Breaking changes may occur until 1.0.
> Upgrading? See [UPGRADING.md](UPGRADING.md) for the steps across each breaking change.

📚 **Documentation:**  
👉 https://fuznlabs.com/docs/testfuzn

## ✨ Key Features
- 🧪 **One framework for all test types**  
  Write and run unit, end-to-end, and load tests using the same framework - no need to mix and match tools.
- 📊 **Readable and useful reports**  
  Get clear test results that are easy to understand for both developers and testers.
- 🧼 **Slim and clean by design**  
  Built to be lightweight and focused - includes just the right features to stay easy to use and maintain.
- 💬 **Test any system over HTTP**  
  End-to-end and load tests support HTTP-based systems, regardless of the underlying technology stack.
- 🌐 **Web UI testing with Microsoft Playwright**  
  Automate and validate browser-based applications using Playwright - works with any web app, no matter what language or framework it’s built in.
- 💻 **C# / .NET first**  
  Write all your tests in C#. Leverages the power of .NET to keep things fast and flexible.
- ✅ **MSTest compatible**  
  Built-in support for the widely used MSTest framework - reuse what you already know and love.
- 🖥️ **Live load test view**  
  Run a load test from the terminal (`dotnet run --project <test project> -- load <full test name>`) and watch the phases, per-step stats and errors live in the terminal, with the same sections and names as the HTML report.

## 🚀 A Quick Look

A standard test - a scenario made of named steps:

```csharp
[TestClass]
public class ProductTests : Test
{
    [Test]
    public async Task Verify_product_can_be_created_and_read()
    {
        await Scenario<Product>()
            .Step("Create a product", async (context) =>
            {
                context.Model.Id = Guid.NewGuid();
                context.Model.Name = "Keyboard";
                context.Model.Price = 49;

                var response = await context.CreateHttpRequest("https://localhost:5001/api/products")
                    .WithContent(context.Model)
                    .Post();

                Assert.IsTrue(response.IsSuccessful);
            })
            .Step("Read the product back", async (context) =>
            {
                var response = await context.CreateHttpRequest($"https://localhost:5001/api/products/{context.Model.Id}")
                    .Get<Product>();

                Assert.IsTrue(response.IsSuccessful);
                Assert.AreEqual("Keyboard", response.Data!.Name);
            });
    }
}
```

Now make it a load test - same scenario, same steps, two extra lines:

```csharp
        await Scenario<Product>()
            .Step("Create a product", async (context) =>
            {
                context.Model.Id = Guid.NewGuid();
                context.Model.Name = "Keyboard";
                context.Model.Price = 49;

                var response = await context.CreateHttpRequest("https://localhost:5001/api/products")
                    .WithContent(context.Model)
                    .Post();

                Assert.IsTrue(response.IsSuccessful);
            })
            .Step("Read the product back", async (context) =>
            {
                var response = await context.CreateHttpRequest($"https://localhost:5001/api/products/{context.Model.Id}")
                    .Get<Product>();

                Assert.IsTrue(response.IsSuccessful);
                Assert.AreEqual("Keyboard", response.Data!.Name);
            })

            // 50 iterations per second for 30 seconds
            .Load().Simulations((context, simulations) =>
                simulations.FixedLoad(rate: 50, duration: TimeSpan.FromSeconds(30)))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Failed.Count(max: 0)
                .Ok.DurationPercentile95(max: TimeSpan.FromMilliseconds(500)));

```

That's the whole idea: the test you already wrote becomes the load test. No second tool, no rewriting your scenario in another DSL - and you get response-time percentiles, throughput and an HTML report out of it.

Other simulations include `OneTimeLoad`, `GradualLoad`, `FixedConcurrentLoad`, `GradualConcurrentLoad` and `RandomLoad`. Name parts of the load with `Stage(...)`, such as "Peak" or "Recovery", to get stats and asserts for each part. See [Load Testing](docs/load-testing.md) for the full set.

## 📦 NuGet Packages

| Package | Description |
|---------|-------------|
| [Fuzn.TestFuzn](https://www.nuget.org/packages/Fuzn.TestFuzn) | Core framework |
| [Fuzn.TestFuzn.Adapters.MSTest](https://www.nuget.org/packages/Fuzn.TestFuzn.Adapters.MSTest) | MSTest integration |
| [Fuzn.TestFuzn.Plugins.Http](https://www.nuget.org/packages/Fuzn.TestFuzn.Plugins.Http) | HTTP testing via Fuzn.FluentHttp |
| [Fuzn.TestFuzn.Plugins.Playwright](https://www.nuget.org/packages/Fuzn.TestFuzn.Plugins.Playwright) | Browser automation with Playwright |
| [Fuzn.TestFuzn.Plugins.WebSocket](https://www.nuget.org/packages/Fuzn.TestFuzn.Plugins.WebSocket) | WebSocket testing |
| [Fuzn.TestFuzn.Worker](https://www.nuget.org/packages/Fuzn.TestFuzn.Worker) | Worker app (`testfuzn-worker`) for cluster runs |

## 💸 License & Usage
- 100% **free** - for personal, organizational, and commercial use.
