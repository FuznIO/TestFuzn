namespace Fuzn.TestFuzn.Contracts.Results.Standard;

internal class StepStandardResult
{
    public string Name { get; internal set; }
    public string Id { get; internal set; }
    internal bool IsIdAutomatic { get; set; }
    public StepStatus Status { get; internal set; } = StepStatus.Failed;
    public Exception Exception { get; internal set; }
    public TimeSpan Duration { get; internal set; }
    public List<Attachment> Attachments { get; internal set; }
    public List<Comment> Comments { get; internal set; }
    public List<StepStandardResult> StepResults { get; internal set; }
    internal Dictionary<int, int>? StatusCodes { get; set; }
    internal List<HttpTiming>? HttpTimings { get; set; }
}