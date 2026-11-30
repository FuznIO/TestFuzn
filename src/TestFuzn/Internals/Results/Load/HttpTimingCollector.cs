using Fuzn.TestFuzn.Contracts.Results.Load;
using Fuzn.TestFuzn.Contracts.Results.Standard;
using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Results.Load;

// Not thread-safe; the step collector locks around it.
internal class HttpTimingCollector
{
    private readonly Part _waitForConnection = new();
    private readonly Part _server = new();
    private readonly Part _download = new();
    private long _bytesSent;
    private long _bytesReceived;

    public void Record(HttpTiming timing)
    {
        _waitForConnection.Record(timing.WaitForConnection.Ticks);
        _server.Record(timing.Server.Ticks);
        _download.Record(timing.Download.Ticks);
        _bytesSent += timing.BytesSent;
        _bytesReceived += timing.BytesReceived;
    }

    public HttpTimingResult GetCurrentResult()
    {
        var result = new HttpTimingResult();
        result.Requests = _server.Count;
        result.BytesSent = _bytesSent;
        result.BytesReceived = _bytesReceived;
        result.WaitForConnection = _waitForConnection.GetCurrentResult();
        result.Server = _server.GetCurrentResult();
        result.Download = _download.GetCurrentResult();
        return result;
    }

    public HttpTimingState GetState()
    {
        var state = new HttpTimingState();
        state.BytesSent = _bytesSent;
        state.BytesReceived = _bytesReceived;
        state.WaitForConnection = _waitForConnection.GetState();
        state.Server = _server.GetState();
        state.Download = _download.GetState();
        return state;
    }

    public void Add(HttpTimingState state)
    {
        _bytesSent += state.BytesSent;
        _bytesReceived += state.BytesReceived;
        _waitForConnection.Add(state.WaitForConnection);
        _server.Add(state.Server);
        _download.Add(state.Download);
    }

    // A part is often 0 (a connection was free), so 0 is a value here, not "not set" as in StatsCollector.
    private class Part
    {
        private readonly Histogram _histogram = new();
        private long _totalTicks;
        private long _maxTicks;

        public int Count { get; private set; }

        public void Record(long ticks)
        {
            if (ticks < 0)
                ticks = 0;
            _histogram.Record(ticks);
            Count++;
            _totalTicks += ticks;
            if (ticks > _maxTicks)
                _maxTicks = ticks;
        }

        public StatsState GetState()
        {
            var state = new StatsState();
            state.Count = Count;
            state.TotalTicks = _totalTicks;
            state.MaxTicks = _maxTicks;
            if (_histogram.TotalCount > 0)
                state.Histogram = _histogram.Encode();
            return state;
        }

        public void Add(StatsState state)
        {
            if (state.Count == 0)
                return;

            if (state.Histogram != null)
                _histogram.Add(Histogram.Decode(state.Histogram));
            Count += state.Count;
            _totalTicks += state.TotalTicks;
            if (state.MaxTicks > _maxTicks)
                _maxTicks = state.MaxTicks;
        }

        public HttpTimingPart GetCurrentResult()
        {
            var part = new HttpTimingPart();
            if (Count == 0)
                return part;

            part.Total = TimeSpan.FromTicks(_totalTicks);
            part.Mean = TimeSpan.FromTicks(_totalTicks / Count);
            part.Max = TimeSpan.FromTicks(_maxTicks);
            part.Percentile95 = TimeSpan.FromTicks(Math.Min(_histogram.ValueAtPercentile(95), _maxTicks));
            return part;
        }
    }
}
