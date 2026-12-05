using System.Reflection;

namespace Fuzn.TestFuzn.Internals;

// The one place that decides which methods of a project are tests.
internal static class TestMethods
{
    public static IEnumerable<(Type Class, MethodInfo Method, ITestInfoSource Attribute)> Find(Assembly assembly)
    {
        foreach (var type in GetTypes(assembly))
        {
            if (!type.IsClass || type.IsAbstract || !typeof(ITest).IsAssignableFrom(type))
                continue;

            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                var attribute = method.GetCustomAttributes(inherit: false).OfType<ITestInfoSource>().FirstOrDefault();
                if (attribute != null)
                    yield return (type, method, attribute);
            }
        }
    }

    private static IEnumerable<Type> GetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(type => type != null)!;
        }
    }
}
