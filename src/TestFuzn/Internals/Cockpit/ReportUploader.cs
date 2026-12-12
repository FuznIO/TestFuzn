using System.Net.Http.Json;
using System.Text.Json;
using Fuzn.TestFuzn.Contracts.Adapters;

namespace Fuzn.TestFuzn.Internals.Cockpit;

internal static class ReportUploader
{
    internal const string ImportPath = "/api/reports/import";
    internal const string StorePath = "/api/testfuzn/live/report";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task Upload(TestSession session, CockpitSettings settings, ITestFrameworkAdapter testFramework)
    {
        if (session == null)
            throw new ArgumentNullException(nameof(session), "Session cannot be null.");
        if (settings == null)
            throw new ArgumentNullException(nameof(settings), "Settings cannot be null.");

        var zipPath = Path.Combine(Path.GetTempPath(), $"testfuzn-report-{Guid.NewGuid():N}.zip");
        try
        {
            await ResultsZip.Write(session.TestsResultsDirectory, zipPath);

            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    var runUrl = await Send(http, session, settings, zipPath, ImportPath);
                    var line = runUrl == null ? "Sent the report to Cockpit." : $"Sent the report to Cockpit: {runUrl}";
                    testFramework.WriteMarkup(Terminal.MarkupParser.Escape(line));
                    session.Logger.LogInformation(line);
                    return;
                }
                catch (HttpRequestException ex) when (attempt < 3)
                {
                    session.Logger.LogWarning($"Could not send the report to Cockpit, trying again: {ex.Message}");
                    await Task.Delay(TimeSpan.FromSeconds(attempt * 2));
                }
                catch (TaskCanceledException) when (attempt < 3)
                {
                    session.Logger.LogWarning("Sending the report to Cockpit timed out, trying again.");
                }
            }
        }
        finally
        {
            try
            {
                File.Delete(zipPath);
            }
            catch (IOException)
            {
            }
        }
    }

    public static async Task Store(TestSession session, CockpitSettings settings, ITestFrameworkAdapter testFramework)
    {
        if (session == null)
            throw new ArgumentNullException(nameof(session), "Session cannot be null.");
        if (settings == null)
            throw new ArgumentNullException(nameof(settings), "Settings cannot be null.");

        var zipPath = Path.Combine(Path.GetTempPath(), $"testfuzn-report-{Guid.NewGuid():N}.zip");
        try
        {
            await ResultsZip.Write(session.TestsResultsDirectory, zipPath);
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            await Send(http, session, settings, zipPath, StorePath);
            var line = "The run is not added to Test runs in Cockpit. To keep it, click Add to Test runs on its live page.";
            testFramework.WriteMarkup(Terminal.MarkupParser.Escape(line));
            session.Logger.LogInformation(line);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or IOException)
        {
            session.Logger.LogWarning($"Could not give the report to the live run in Cockpit: {ex.Message}");
        }
        finally
        {
            try
            {
                File.Delete(zipPath);
            }
            catch (IOException)
            {
            }
        }
    }

    private static async Task<string?> Send(HttpClient http, TestSession session, CockpitSettings settings, string zipPath, string path)
    {
        using var content = new MultipartFormDataContent();
        Add(content, "framework", "testfuzn");
        Add(content, "runId", session.TestRunId);
        Add(content, "suite", settings.Suite);
        Add(content, "nodeName", session.NodeName);
        Add(content, "branch", settings.Branch);
        Add(content, "commit", settings.Commit);
        Add(content, "buildNumber", settings.BuildNumber);
        Add(content, "buildUrl", settings.BuildUrl);
        Add(content, "pullRequest", settings.PullRequest);
        Add(content, "pullRequestTarget", settings.PullRequestTarget);
        Add(content, "pullRequestUrl", settings.PullRequestUrl);
        Add(content, "pullRequestTitle", settings.PullRequestTitle);

        await using var zip = File.OpenRead(zipPath);
        var file = new StreamContent(zip);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip");
        content.Add(file, "file", "testfuzn-report.zip");

        using var request = new HttpRequestMessage(HttpMethod.Post, settings.Url + path) { Content = content };
        request.Headers.Add(CockpitSink.ApiKeyHeader, settings.ApiKey);

        using var response = await http.SendAsync(request);
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
            return null;
        if (response.IsSuccessStatusCode)
        {
            var reply = await response.Content.ReadFromJsonAsync<ImportReply>(JsonOptions);
            return reply == null || string.IsNullOrWhiteSpace(reply.RunUrl) ? null : reply.RunUrl;
        }

        if ((int) response.StatusCode >= 500)
            throw new HttpRequestException($"Cockpit answered {(int) response.StatusCode} {response.ReasonPhrase}.");

        string? error = null;
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ErrorReply>(JsonOptions);
            if (problem != null)
                error = problem.Error;
        }
        catch (JsonException)
        {
        }

        throw new InvalidOperationException($"Cockpit at {settings.Url} refused the report: {error ?? $"{(int) response.StatusCode} {response.ReasonPhrase}"}");
    }

    private static void Add(MultipartFormDataContent content, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            content.Add(new StringContent(value), name);
    }

    private sealed class ImportReply
    {
        public string? RunUrl { get; set; }
    }

    private sealed class ErrorReply
    {
        public string? Error { get; set; }
    }
}

internal static class ResultsZip
{
    public static async Task Write(string root, string zipPath, Func<System.IO.Compression.ZipArchive, Task>? addMore = null)
    {
        await using var zip = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var archive = new System.IO.Compression.ZipArchive(zip, System.IO.Compression.ZipArchiveMode.Create);
        foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(path);
            if (name.EndsWith(".log", StringComparison.OrdinalIgnoreCase) || name == ".testfuzn")
                continue;

            System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(archive, path, Path.GetRelativePath(root, path).Replace('\\', '/'), System.IO.Compression.CompressionLevel.Fastest);
        }

        if (addMore != null)
            await addMore(archive);
    }
}
