using Fuzn.TestFuzn.Contracts.Results.Load;
using Fuzn.TestFuzn.Contracts.Sinks;
using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Results.Load;

// Cumulative HTTP time of one step or of all steps of a scenario. Two of them give the means of the
// interval in between; means need no histogram.
internal readonly record struct HttpTotals(long Requests, long WaitForConnectionTicks, long ServerTicks, long DownloadTicks)
{
    public static HttpTotals Of(HttpTimingState? state)
    {
        if (state == null)
            return default;

        return new HttpTotals(state.Server.Count, state.WaitForConnection.TotalTicks, state.Server.TotalTicks, state.Download.TotalTicks);
    }

    public static HttpTotals OfSteps(IEnumerable<StepStatsState>? steps)
    {
        var total = default(HttpTotals);
        if (steps == null)
            return total;

        foreach (var step in steps)
            total = total.Plus(Of(step.Http)).Plus(OfSteps(step.Steps));
        return total;
    }

    public static HttpTotals OfSteps(IEnumerable<StepLoadResult>? steps)
    {
        var total = default(HttpTotals);
        if (steps == null)
            return total;

        foreach (var step in steps)
        {
            if (step.Http != null)
                total = total.Plus(new HttpTotals(step.Http.Requests, step.Http.WaitForConnection.Total.Ticks, step.Http.Server.Total.Ticks, step.Http.Download.Total.Ticks));
            total = total.Plus(OfSteps(step.Steps));
        }
        return total;
    }

    public HttpTotals Plus(HttpTotals other) =>
        new(Requests + other.Requests, WaitForConnectionTicks + other.WaitForConnectionTicks, ServerTicks + other.ServerTicks, DownloadTicks + other.DownloadTicks);

    // Null when no request ended in the interval.
    public HttpInterval? Since(HttpTotals previous)
    {
        var requests = Requests - previous.Requests;
        if (requests <= 0)
            return null;

        return new HttpInterval
        {
            Requests = requests,
            WaitForConnectionMs = MeanMs(WaitForConnectionTicks - previous.WaitForConnectionTicks, requests),
            ServerMs = MeanMs(ServerTicks - previous.ServerTicks, requests),
            DownloadMs = MeanMs(DownloadTicks - previous.DownloadTicks, requests)
        };
    }

    private static double MeanMs(long ticks, long requests) =>
        Math.Round(TimeSpan.FromTicks(Math.Max(0, ticks) / requests).TotalMilliseconds, 3);
}
