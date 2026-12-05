using System.Reflection;

namespace Fuzn.TestFuzn.Internals.Results.Standard;

// Every test of the project goes in the report, so Cockpit knows which tests exist even after a filtered run.
internal static class NotRunTests
{
    public static void AddAsSkipped(StandardResultManager results, Assembly testAssembly, string sessionId)
    {
        var suite = results.GetSuiteResults();
        foreach (var test in TestMethods.Find(testAssembly))
        {
            var testSessionId = test.Attribute.TestSessionId;
            if (testSessionId == null)
                testSessionId = "default";
            if (testSessionId != sessionId)
                continue;

            var testInfo = test.Attribute.GetTestInfo(test.Method);
            if (suite.GroupResults.TryGetValue(testInfo.Group.Name, out var group) && group.TestResults.ContainsKey(testInfo.FullName))
                continue;

            testInfo.Skipped = true;
            results.AddSkippedTestResult(testInfo);
        }
    }
}
