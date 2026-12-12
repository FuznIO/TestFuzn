namespace Fuzn.TestFuzn.Internals;

internal sealed record RunMode(string Name, bool IsCockpit, bool IsCluster, bool IsSave, bool IsDetach, string Description)
{
    private const string NotAdded = "The run is not added to Test runs.";
    private const string Added = "The run is added to Test runs.";

    public static readonly RunMode Local = new("local", false, false, false, false,
        "The load runs here. Nothing goes to Cockpit. The default.");
    public static readonly RunMode LocalCockpit = new("local-cockpit", true, false, false, false,
        "The load runs here, live in Cockpit. " + NotAdded);
    public static readonly RunMode LocalCockpitSave = new("local-cockpit-save", true, false, true, false,
        "The load runs here, live in Cockpit. " + Added);
    public static readonly RunMode Cluster = new("cluster", false, true, false, false,
        "The load runs on the workers, live in Cockpit. " + NotAdded);
    public static readonly RunMode ClusterSave = new("cluster-save", false, true, true, false,
        "The load runs on the workers, live in Cockpit. " + Added);
    public static readonly RunMode ClusterDetach = new("cluster-detach", false, true, false, true,
        "The load runs on the workers. The terminal returns at once. " + NotAdded);
    public static readonly RunMode ClusterSaveDetach = new("cluster-save-detach", false, true, true, true,
        "The load runs on the workers. The terminal returns at once. " + Added);

    public static readonly RunMode[] All = [Local, LocalCockpit, LocalCockpitSave, Cluster, ClusterSave, ClusterDetach, ClusterSaveDetach];

    public bool UsesCockpit => IsCockpit || IsCluster;

    public static IEnumerable<string> TableLines()
    {
        return All.Select(mode => $"  {mode.Name,-21}{mode.Description}");
    }

    public static RunMode Parse(string? value)
    {
        var name = value == null ? "" : value.Trim();
        var mode = All.FirstOrDefault(candidate => candidate.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (mode != null)
            return mode;

        throw new InvalidOperationException(
            $"--mode is '{name}'. Use one of these:{Environment.NewLine}{string.Join(Environment.NewLine, TableLines())}");
    }
}
