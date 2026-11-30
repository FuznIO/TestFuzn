using Fuzn.TestFuzn.Plugins.Http;
using Fuzn.TestFuzn.Plugins.Playwright;
using Fuzn.TestFuzn.Plugins.WebSocket;
using Fuzn.TestFuzn.Tests.Cancellation;
using Fuzn.TestFuzn.Tests.IocContainer;
using Microsoft.Extensions.DependencyInjection;

namespace Fuzn.TestFuzn.Tests;

public class Startup : IStartup, IBeforeSuite, IAfterSuite
{
    public static bool BeforeSuiteExecuted = false;
    public static bool AfterSuiteExecuted = false;
    public static readonly TrackingContextPlugin TrackingPlugin = new();

    public void Configure(TestFuznConfiguration configuration)
    {
        configuration.SuiteName = "TestFuzn Tests";

        configuration.UsePlaywright(c =>
        {
            c.InstallPlaywright = false;
            c.BrowserTypes = ["chromium"];
            c.ConfigureBrowserLaunchOptions = (browserType, launchOptions) =>
            {
                launchOptions.Args =
                [
                    "--disable-web-security",
                    "--disable-features=IsolateOrigins,site-per-process"
                ];
                launchOptions.Headless = true;
            };
            c.ConfigureBrowserContextOptions = (browserType, contextOptions) =>
            {
                contextOptions.IgnoreHTTPSErrors = true;
            };
            c.AfterBrowserPageCreated = (browserType, page) =>
            {
                page.SetDefaultTimeout(10000);
                return Task.CompletedTask;
            };
        });

        configuration.UseHttp(httpConfig =>
        {
            // Register the default HTTP client
            httpConfig.Services.AddHttpClient<DefaultHttpClient>(client =>
            {
                client.BaseAddress = new Uri("https://localhost:7058");
                client.Timeout = TimeSpan.FromSeconds(5);
            });

            // Register typed HTTP client with usage tracking for testing
            httpConfig.Services.AddHttpClient<TestHttpClient>();

            // One connection, so a second request at the same time must wait for it
            httpConfig.Services.AddHttpClient<SingleConnectionHttpClient>(client =>
            {
                client.BaseAddress = new Uri("https://localhost:7058");
            }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { MaxConnectionsPerServer = 1 });

            httpConfig.DefaultHttpClient<DefaultHttpClient>();
        });
        configuration.UseWebSocket(config =>
        {
            config.DefaultConnectionTimeout = TimeSpan.FromSeconds(10);
            config.DefaultKeepAliveInterval = TimeSpan.FromSeconds(30);
            config.LogFailedConnectionsToTestConsole = true;
            // Configure custom serializer for WebSocket JSON messages
            // config.Serializer = new NewtonsoftSerializerProvider();
        });
        configuration.AddContextPlugin(TrackingPlugin);

        configuration.Services.AddSingleton<SingletonMarker>();
        configuration.Services.AddScoped<ScopedMarker>();
        configuration.Services.AddTransient<TransientMarker>();
    }

    public Task BeforeSuite(Context context)
    {
        BeforeSuiteExecuted = true;
        return Task.CompletedTask;
    }

    public Task AfterSuite(Context context)
    {
        AfterSuiteExecuted = true;
        return Task.CompletedTask;
    }
}
