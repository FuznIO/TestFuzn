using System.Diagnostics;

namespace Fuzn.TestFuzn.Plugins.Http.Internals;

internal class HttpTimingScope
{
    public long WaitForConnectionTicks;
}

// .NET reports the wait for a connection only as an activity under the request activity, so the plugin
// listens to both. It samples only requests sent through the TestFuzn handler; other HTTP clients in the
// process get no activity from this listener.
internal static class HttpTimingListener
{
    private const string HttpSource = "System.Net.Http";
    private const string ConnectionsSource = "Experimental.System.Net.Http.Connections";
    private const string WaitForConnection = "Experimental.System.Net.Http.Connections.WaitForConnection";

    internal static readonly AsyncLocal<HttpTimingScope?> Current = new();
    private static int _started;

    public static void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
            return;

        ActivitySource.AddActivityListener(new ActivityListener
        {
            ShouldListenTo = source => source.Name == HttpSource || source.Name == ConnectionsSource,
            Sample = Sample,
            ActivityStopped = Stopped
        });
    }

    private static ActivitySamplingResult Sample(ref ActivityCreationOptions<ActivityContext> options)
    {
        if (Current.Value == null)
            return ActivitySamplingResult.None;

        return ActivitySamplingResult.PropagationData;
    }

    private static void Stopped(Activity activity)
    {
        if (activity.OperationName != WaitForConnection)
            return;

        var scope = Current.Value;
        if (scope != null)
            Interlocked.Add(ref scope.WaitForConnectionTicks, activity.Duration.Ticks);
    }
}
