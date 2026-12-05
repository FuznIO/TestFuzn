using System.Reflection;

namespace Fuzn.TestFuzn.Internals;

// The adapter's test attribute, so the core can describe a test that did not run.
internal interface ITestInfoSource
{
    string? TestSessionId { get; }
    TestInfo GetTestInfo(MethodInfo methodInfo);
}
