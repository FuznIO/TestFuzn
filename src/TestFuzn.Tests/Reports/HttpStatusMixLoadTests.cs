using Fuzn.TestFuzn.Plugins.Http;
using Fuzn.TestFuzn.Tests.Http;

namespace Fuzn.TestFuzn.Tests.Reports;

[TestClass]
[Tags("integration", "load")]
public class HttpStatusMixLoadTests : Test
{
    [Test]
    public async Task Http_status_mix_over_many_steps()
    {
        await Shop("Shop with a mix of HTTP status codes", "HttpStatusMix")
            .Load().Simulations((context, simulations) => simulations.FixedLoad(20, TimeSpan.FromSeconds(15)));
    }

    [Test]
    public async Task Http_status_mix_with_many_simulations()
    {
        await Shop("Shop with many simulations", "HttpStatusMixSimulations")
            .Load().Warmup((context, simulations) => simulations.FixedLoad(10, TimeSpan.FromSeconds(3)))
            .Load().Simulations((context, simulations) => simulations
                .Stage("Warm start", stage => stage.OneTimeLoad(10))
                .Stage("Ramp up", stage => stage.GradualLoad(5, 30, TimeSpan.FromSeconds(8)))
                .Stage("Steady", stage => stage
                    .FixedLoad(30, TimeSpan.FromSeconds(8))
                    .Pause(TimeSpan.FromSeconds(2)))
                .Stage("Bursts", stage => stage
                    .RandomLoad(10, 40, TimeSpan.FromSeconds(6))
                    .Pause(TimeSpan.FromSeconds(1))
                    .FixedLoad(40, TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(3)))
                .Stage("Users", stage => stage.FixedConcurrentLoad(8, TimeSpan.FromSeconds(6)))
                .Stage("Ramp down", stage => stage.GradualConcurrentLoad(8, 1, TimeSpan.FromSeconds(5)))
                .Stage("Cool down", stage => stage.FixedLoad(10, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(6))));
    }

    [Test]
    public async Task Http_status_mix_with_many_simulations_and_no_stages()
    {
        await Shop("Shop with many simulations and no stages", "HttpStatusMixNoStages")
            .Load().Warmup((context, simulations) => simulations.OneTimeLoad(5))
            .Load().Simulations((context, simulations) => simulations
                .OneTimeLoad(10)
                .GradualLoad(5, 25, TimeSpan.FromSeconds(6))
                .FixedLoad(25, TimeSpan.FromSeconds(6))
                .Pause(TimeSpan.FromSeconds(2))
                .RandomLoad(5, 30, TimeSpan.FromSeconds(5))
                .FixedConcurrentLoad(6, TimeSpan.FromSeconds(5))
                .GradualConcurrentLoad(6, 1, TimeSpan.FromSeconds(4))
                .FixedLoad(10, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)));
    }

    private ScenarioBuilder<HttpStatusMixModel> Shop(string name, string id)
    {
        return Scenario<HttpStatusMixModel>(name)
            .Id(id)
            .Step("Log in", "log-in", async context =>
            {
                var password = Random.Shared.NextDouble() < 0.9 ? "admin123" : "wrong";
                var response = await context.CreateHttpRequest("/api/Auth/token")
                    .WithContent(new { Username = "admin", Password = password })
                    .Post<TokenResponse>();
                if (response.IsSuccessful && response.Data != null)
                    context.Model.Token = response.Data.Token;
            })
            .Step("List products", "list-products", async context =>
            {
                var request = context.CreateHttpRequest("/api/Products");
                if (context.Model.Token != null)
                    request = request.WithAuthBearer(context.Model.Token);
                await request.Get();
            })
            .Step("Open a product", "open-product", async context =>
            {
                var request = context.CreateHttpRequest($"/api/Products/{Guid.NewGuid()}");
                if (context.Model.Token != null)
                    request = request.WithAuthBearer(context.Model.Token);
                await request.Get();
            })
            .Step("Search", "search", async context =>
            {
                var code = Pick((200, 75), (304, 10), (400, 8), (429, 7));
                await context.CreateHttpRequest($"/api/Ping/status/{code}?delayMs={Random.Shared.Next(5, 40)}").Get();
            })
            .Step("Health check", "health-check", async context =>
            {
                await context.CreateHttpRequest("/api/Ping").Get();
            })
            .Step("Think time", "think-time", async context =>
            {
                await Task.Delay(Random.Shared.Next(10, 40));
            })
            .Step("Checkout", "checkout", async context =>
            {
                await context.Step("Reserve stock", "reserve-stock", async sub =>
                {
                    var code = Pick((200, 90), (409, 10));
                    await sub.CreateHttpRequest($"/api/Ping/status/{code}?delayMs={Random.Shared.Next(20, 60)}").Get();
                });
                await context.Step("Pay", "pay", async sub =>
                {
                    var code = Pick((200, 85), (500, 8), (503, 5), (504, 2));
                    var response = await sub.CreateHttpRequest($"/api/Ping/status/{code}?delayMs={Random.Shared.Next(50, 200)}").Get();
                    if (code == 500)
                        Assert.Fail($"Payment failed with {(int) response.StatusCode}");
                });
            })
            .Step("Load the receipt", "load-receipt", async context =>
            {
                await context.CreateHttpRequest($"/api/Ping/slow?delayMs={Random.Shared.Next(80, 250)}").Get();
            })
            .Step("Call the old API", "old-api", async context =>
            {
                var code = Pick((200, 60), (404, 25), (405, 15));
                await context.CreateHttpRequest($"/api/Ping/status/{code}").Get();
            });
    }

    private static int Pick(params (int Code, int Weight)[] choices)
    {
        var roll = Random.Shared.Next(choices.Sum(c => c.Weight));
        foreach (var choice in choices)
        {
            if (roll < choice.Weight)
                return choice.Code;
            roll -= choice.Weight;
        }
        return choices[^1].Code;
    }
}

public class HttpStatusMixModel
{
    public string? Token { get; set; }
}
