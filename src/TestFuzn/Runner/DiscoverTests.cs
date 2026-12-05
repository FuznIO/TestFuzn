using System.Reflection;
using Fuzn.TestFuzn.Internals;

namespace Fuzn.TestFuzn.Runner;

internal class DiscoverTests
{
    public virtual List<DiscoveredTest> GetTests(Assembly assembly)
    {
        return TestMethods.Find(assembly)
            .Select(test => new DiscoveredTest
            {
                Name = test.Class.FullName + "." + test.Method.Name,
                Class = test.Class,
                Method = test.Method,
            })
            .OrderBy(test => test.Name)
            .ToList();
    }
}
