using Fuzn.TestFuzn.Plugins.Http;

namespace Fuzn.TestFuzn.Tests.DefaultHttpClient;

public class Startup : IStartup
{
    public void Configure(TestFuznConfiguration configuration)
    {
        configuration.SuiteName = "TestFuzn Default HTTP Client Tests";

        configuration.UseHttp();
    }
}
