using Fuzn.TestFuzn.Internals.Utils;

namespace Fuzn.TestFuzn.Internals.Cluster;

internal class SimulationState
{
    public const string OneTimeLoad = "OneTimeLoad";
    public const string FixedLoad = "FixedLoad";
    public const string FixedConcurrentLoad = "FixedConcurrentLoad";
    public const string GradualLoad = "GradualLoad";
    public const string GradualConcurrentLoad = "GradualConcurrentLoad";
    public const string RandomLoad = "RandomLoad";
    public const string Pause = "Pause";

    public string Type { get; set; } = "";
    public int? Count { get; set; }
    public int? TotalCount { get; set; }
    public int? Rate { get; set; }
    public int? StartRate { get; set; }
    public int? EndRate { get; set; }
    public int? MinRate { get; set; }
    public int? MaxRate { get; set; }
    public int? StartCount { get; set; }
    public int? EndCount { get; set; }
    public TimeSpan? Interval { get; set; }
    public TimeSpan? Duration { get; set; }
    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }

    public string ToText()
    {
        var parts = new List<string>();
        Add(parts, "Count", Count);
        Add(parts, "Total count", TotalCount);
        Add(parts, "Rate", Rate);
        Add(parts, "Start rate", StartRate);
        Add(parts, "End rate", EndRate);
        Add(parts, "Min rate", MinRate);
        Add(parts, "Max rate", MaxRate);
        Add(parts, "Start count", StartCount);
        Add(parts, "End count", EndCount);
        if (Interval != null)
            parts.Add("Interval: " + Interval.Value.ToTestFuznReadableString());
        if (Duration != null)
            parts.Add("Duration: " + Duration.Value.ToTestFuznReadableString());

        var name = TypeName();
        return parts.Count == 0 ? name : name + " - " + string.Join(", ", parts);
    }

    private string TypeName()
    {
        switch (Type)
        {
            case OneTimeLoad:
                return "One Time Load";
            case FixedLoad:
                return "Fixed Load";
            case FixedConcurrentLoad:
                return "Fixed Concurrent Load";
            case GradualLoad:
                return "Gradual Load";
            case GradualConcurrentLoad:
                return "Gradual Concurrent Load";
            case RandomLoad:
                return "Random Load";
            case Pause:
                return "Pause";
            default:
                return Type;
        }
    }

    private static void Add(List<string> parts, string label, int? value)
    {
        if (value != null)
            parts.Add(label + ": " + value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
