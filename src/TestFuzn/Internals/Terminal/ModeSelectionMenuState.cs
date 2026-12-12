namespace Fuzn.TestFuzn.Internals.Terminal;

internal sealed class ModeSelectionMenuState
{
    private readonly IReadOnlyList<RunMode> _modes;
    private int _position;

    public ModeSelectionMenuState(IReadOnlyList<RunMode> modes, RunMode mode)
    {
        if (modes == null || modes.Count == 0)
            throw new ArgumentException("Modes cannot be null or empty.", nameof(modes));

        _modes = modes;
        _position = 0;
        for (var index = 0; index < modes.Count; index++)
        {
            if (modes[index] == mode)
                _position = index;
        }
    }

    public IReadOnlyList<RunMode> Modes => _modes;

    public int Position => _position;

    public RunMode Mode => _modes[_position];

    public TestSelectionMenuOutcome HandleKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.UpArrow:
                _position = Math.Max(_position - 1, 0);
                break;
            case ConsoleKey.DownArrow:
                _position = Math.Min(_position + 1, _modes.Count - 1);
                break;
            case ConsoleKey.Home:
            case ConsoleKey.PageUp:
                _position = 0;
                break;
            case ConsoleKey.End:
            case ConsoleKey.PageDown:
                _position = _modes.Count - 1;
                break;
            case ConsoleKey.Enter:
                return TestSelectionMenuOutcome.TestSelected;
            case ConsoleKey.Escape:
                return TestSelectionMenuOutcome.Quit;
        }

        return TestSelectionMenuOutcome.Open;
    }
}
