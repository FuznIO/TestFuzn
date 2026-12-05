using Fuzn.TestFuzn.Contracts.Results.Load;
using Fuzn.TestFuzn.Internals.Utils;

namespace Fuzn.TestFuzn.Internals.Terminal;

internal static class StagesLayout
{
    internal const string Header = "Stages";

    private static readonly TableColumn[] Columns =
    {
        MetricsTableLayout.HeaderColumn("Stage"),
        MetricsTableLayout.HeaderColumn("Duration"),
        MetricsTableLayout.HeaderColumn("Started"),
        MetricsTableLayout.HeaderColumn("Ended"),
        MetricsTableLayout.NumberColumn("Iterations"),
        MetricsTableLayout.NumberColumn("Per Second"),
        MetricsTableLayout.NumberColumn("P95"),
        MetricsTableLayout.NumberColumn("Failed")
    };

    private static readonly int[][] ColumnTiers =
    {
        new[] { 0, 1, 2, 3, 4, 5, 6, 7 },
        new[] { 0, 1, 4, 5, 6, 7 },
        new[] { 0, 4, 6, 7 }
    };

    public static IReadOnlyList<LiveStageMetrics> Of(IEnumerable<StageLoadResult> stages)
    {
        return stages.Select(stage => new LiveStageMetrics
        {
            Name = stage.Name,
            StartTime = stage.StartTime,
            EndTime = stage.EndTime,
            OkCount = stage.Ok.Count,
            FailedCount = stage.Failed.Count,
            PerSecond = stage.PerSecond,
            OkPercentile95 = stage.Ok.DurationPercentile95
        }).ToList();
    }

    public static IReadOnlyList<RenderedLine> Render(IReadOnlyList<LiveStageMetrics> stages, DateTime now, int innerWidth, ColorMode colorMode)
    {
        if (stages == null)
            throw new ArgumentNullException(nameof(stages), "Stages cannot be null.");

        var rows = stages.Select(stage => Row(stage, now)).ToList();
        for (var tier = 0; tier < ColumnTiers.Length; tier++)
        {
            var columns = ColumnTiers[tier].Select(index => Columns[index]).ToArray();
            var tierRows = rows.Select(row => (IReadOnlyList<string?>)ColumnTiers[tier].Select(index => row[index]).ToArray()).ToList();
            var isNarrowestTier = tier == ColumnTiers.Length - 1;
            if (isNarrowestTier || TableWidget.MeasureNaturalWidth(columns, tierRows) <= innerWidth)
                return TableWidget.Render(columns, tierRows, innerWidth, colorMode);
        }

        return Array.Empty<RenderedLine>();
    }

    private static string?[] Row(LiveStageMetrics stage, DateTime now)
    {
        var name = MarkupParser.Escape(stage.Name);
        if (stage.IsRunning)
            name = MetricsTableLayout.Styled(LiveDashboardLayout.OkStyle, name);

        var failed = LiveDashboardLayout.FormatCount(stage.FailedCount);
        if (stage.FailedCount > 0)
            failed = MetricsTableLayout.Styled(LiveDashboardLayout.FailedStyle, failed);

        return new[]
        {
            name,
            TestPhasesLayout.FormatDuration(stage.StartTime, stage.EndTime, now),
            TestPhasesLayout.FormatTime(stage.StartTime),
            TestPhasesLayout.FormatTime(stage.EndTime),
            LiveDashboardLayout.FormatCount((long)stage.OkCount + stage.FailedCount),
            LiveDashboardLayout.FormatRate(stage.PerSecond),
            stage.OkCount > 0 ? stage.OkPercentile95.ToTestFuznDuration() : TestPhasesLayout.UnsetValueText,
            failed
        };
    }
}
