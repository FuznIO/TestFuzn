using Fuzn.TestFuzn.Internals.Terminal;

namespace Fuzn.TestFuzn.Runner;

internal class TestSelectionMenu
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    private readonly ILiveViewHost _liveViewHost;

    internal TestSelectionMenu(ILiveViewHost liveViewHost)
    {
        if (liveViewHost == null)
            throw new ArgumentNullException(nameof(liveViewHost), "Live view host cannot be null.");

        _liveViewHost = liveViewHost;
    }

    public async Task<DiscoveredTest?> SelectTest(IReadOnlyList<DiscoveredTest> tests, CancellationToken cancellationToken)
    {
        if (tests == null)
            throw new ArgumentNullException(nameof(tests), "Tests cannot be null.");
        foreach (var test in tests)
        {
            if (test == null)
                throw new ArgumentNullException(nameof(tests), "Tests cannot contain null.");
        }

        var testNames = new string[tests.Count];
        for (var index = 0; index < tests.Count; index++)
            testNames[index] = tests[index].Name;

        var state = new TestSelectionMenuState(testNames);
        var selected = await RunMenu(
            state.HandleKey,
            (width, height) => state.VisibleRowCount = TestSelectionMenuLayout.MeasureListRowCount(width, height),
            (width, height, colorMode) => TestSelectionMenuLayout.Render(state, width, height, colorMode),
            cancellationToken);
        if (!selected)
            return null;

        var highlightedTest = state.HighlightedTest;
        if (highlightedTest == null)
            throw new InvalidOperationException("The menu reported a selection without a highlighted test.");

        return tests[highlightedTest.Value];
    }

    public async Task<RunMode?> SelectMode(string testName, RunMode mode, CancellationToken cancellationToken)
    {
        if (testName == null)
            throw new ArgumentNullException(nameof(testName), "Test name cannot be null.");

        var state = new ModeSelectionMenuState(RunMode.All, mode);
        var selected = await RunMenu(
            state.HandleKey,
            (width, height) => { },
            (width, height, colorMode) => ModeSelectionMenuLayout.Render(state, testName, width, height, colorMode),
            cancellationToken);

        return selected ? state.Mode : null;
    }

    private async Task<bool> RunMenu(Func<ConsoleKeyInfo, TestSelectionMenuOutcome> handleKey, Action<int, int> fit,
        Func<int, int, ColorMode, IReadOnlyList<RenderedLine>> render, CancellationToken cancellationToken)
    {
        var capabilities = _liveViewHost.DetectCapabilities();
        if (!capabilities.SupportsLiveView)
            throw new InvalidOperationException("The test menu needs a terminal that supports the live view.");

        var terminalReader = _liveViewHost.CreateTerminalReader();
        if (terminalReader == null)
            throw new InvalidOperationException("The live view host returned no terminal reader.");

        var terminalWriter = _liveViewHost.CreateTerminalWriter();
        if (terminalWriter == null)
            throw new InvalidOperationException("The live view host returned no terminal writer.");

        if (cancellationToken.IsCancellationRequested)
            return false;

        var frame = new FrameBuffer();
        var renderer = new FrameRenderer(terminalWriter);

        terminalWriter.Write(AnsiCodes.EnterAlternateScreen + AnsiCodes.HideCursor + AnsiCodes.DisableAutoWrap);
        Exception? menuFailure = null;
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var width = terminalWriter.WindowWidth;
                var height = terminalWriter.WindowHeight;
                fit(width, height);

                while (terminalReader.TryReadKey(out var key))
                {
                    var outcome = handleKey(key);
                    if (outcome == TestSelectionMenuOutcome.Quit)
                        return false;

                    if (outcome == TestSelectionMenuOutcome.TestSelected)
                        return true;
                }

                frame.Clear();
                frame.AddLines(render(width, height, capabilities.ColorMode));
                renderer.Render(frame, width, height);

                await _liveViewHost.Delay(PollInterval, cancellationToken);
            }

            return false;
        }
        catch (Exception exception)
        {
            menuFailure = exception;
            throw;
        }
        finally
        {
            try
            {
                terminalWriter.Write(AnsiCodes.Reset + AnsiCodes.EnableAutoWrap + AnsiCodes.ShowCursor + AnsiCodes.ExitAlternateScreen);
            }
            catch (Exception) when (menuFailure != null)
            {
            }
        }
    }
}
