namespace Fuzn.TestFuzn.Contracts.Results.Load;

internal class HttpTimingResult
{
    public long Requests { get; set; }
    public long BytesSent { get; set; }
    public long BytesReceived { get; set; }
    public HttpTimingPart WaitForConnection { get; set; } = new();
    public HttpTimingPart Server { get; set; } = new();
    public HttpTimingPart Download { get; set; } = new();
}

internal class HttpTimingPart
{
    public TimeSpan Total { get; set; }
    public TimeSpan Mean { get; set; }
    public TimeSpan Percentile95 { get; set; }
    public TimeSpan Max { get; set; }
}
