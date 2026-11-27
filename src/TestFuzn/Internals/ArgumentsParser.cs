namespace Fuzn.TestFuzn.Internals;

internal class ArgumentsParser
{
    public const string FlagValue = "true";

    private const string ArgumentPrefix = "--";

    public Dictionary<string, string> Parse(string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (args == null || args.Length == 0)
            return result;

        foreach (var arg in args)
        {
            if (!arg.StartsWith(ArgumentPrefix))
                continue;

            var parts = arg.Split('=', 2);
            if (parts.Length != 2)
            {
                var flag = parts[0].Substring(ArgumentPrefix.Length);
                if (flag.Length == 0)
                    continue;

                result[flag] = FlagValue;
                continue;
            }

            var key = parts[0].Substring(ArgumentPrefix.Length);
            var value = parts[1].Trim().Trim('\'', '"');
            result[key] = value;
        }

        return result;
    }
}
