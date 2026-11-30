namespace Fuzn.TestFuzn.Contracts.Results.Standard;

// One HTTP request: the wait for a connection, the time until the response headers, and the body download.
internal readonly record struct HttpTiming(TimeSpan WaitForConnection, TimeSpan Server, TimeSpan Download, long BytesSent, long BytesReceived);
