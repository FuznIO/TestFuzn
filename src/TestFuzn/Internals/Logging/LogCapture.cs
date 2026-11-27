using System.Globalization;
using System.Text;

namespace Fuzn.TestFuzn.Internals.Logging;

// The short log of one test, or of the run for lines that belong to no test. It keeps the start and the
// end of the lines while they are written, so a log of any size never needs to be read back. The full log
// stays in TestFuzn_Log.log; the short one goes into the report.
internal class LogCapture
{
    internal const int SmallHeadChars = 2 * 1024;
    internal const int SmallTailChars = 6 * 1024;
    internal const int LargeHeadChars = 8 * 1024;
    internal const int LargeTailChars = 56 * 1024;

    private static readonly AsyncLocal<LogCapture?> _current = new();

    private readonly object _lock = new();
    private readonly List<string> _head = new();
    private readonly Queue<string> _tail = new();
    private int _headChars;
    private int _tailChars;
    private bool _isHeadFull;
    private long _lines;
    private long _warnings;
    private long _errors;

    public LogCapture(string? testName = null)
    {
        TestName = testName;
    }

    public string? TestName { get; }

    // The test whose code is running. It follows the test's code across await and Task.Run.
    public static LogCapture? Current => _current.Value;

    // Set in the test's own async method, so the caller gets its own value back when the method returns.
    public static void SetCurrent(LogCapture? capture)
    {
        _current.Value = capture;
    }

    public long Lines
    {
        get { lock (_lock) return _lines; }
    }

    public void Append(LogLevel level, string record)
    {
        if (record == null)
            return;

        lock (_lock)
        {
            _lines++;
            if (level == LogLevel.Warning)
                _warnings++;
            else if (level >= LogLevel.Error && level != LogLevel.None)
                _errors++;

            if (!_isHeadFull && _headChars + record.Length + 1 <= LargeHeadChars)
            {
                _head.Add(record);
                _headChars += record.Length + 1;
                return;
            }

            _isHeadFull = true;
            if (record.Length >= LargeTailChars)
                record = record.Substring(record.Length - LargeTailChars + 1);

            _tail.Enqueue(record);
            _tailChars += record.Length + 1;
            while (_tailChars > LargeTailChars && _tail.Count > 1)
                _tailChars -= _tail.Dequeue().Length + 1;
        }
    }

    // Large keeps 8 KB from the start and 56 KB from the end: for failed tests, load tests and the run log.
    // Small keeps 2 KB and 6 KB: for passed standard tests. Null when nothing was logged.
    public string? ToText(bool large, string fullLogLocation)
    {
        lock (_lock)
        {
            if (_lines == 0)
                return null;

            var headLimit = large ? LargeHeadChars : SmallHeadChars;
            var tailLimit = large ? LargeTailChars : SmallTailChars;

            var headCount = 0;
            var headChars = 0;
            while (headCount < _head.Count && headChars + _head[headCount].Length + 1 <= headLimit)
            {
                headChars += _head[headCount].Length + 1;
                headCount++;
            }

            var rest = _head.Skip(headCount).Concat(_tail).ToList();
            var tailStart = rest.Count;
            var tailChars = 0;
            while (tailStart > 0 && tailChars + rest[tailStart - 1].Length + 1 <= tailLimit)
            {
                tailChars += rest[tailStart - 1].Length + 1;
                tailStart--;
            }

            // One line longer than the whole tail still shows its end.
            if (tailStart == rest.Count && rest.Count > 0)
            {
                var last = rest[^1];
                rest[^1] = last.Length >= tailLimit ? last.Substring(last.Length - tailLimit + 1) : last;
                tailStart = rest.Count - 1;
            }

            var kept = headCount + (rest.Count - tailStart);
            var cut = _lines - kept;

            var text = new StringBuilder();
            text.Append(string.Format(CultureInfo.InvariantCulture, "{0:N0} lines, {1:N0} warnings, {2:N0} errors. Full log: {3}",
                _lines, _warnings, _errors, fullLogLocation));
            text.Append('\n');
            for (var index = 0; index < headCount; index++)
                text.Append(_head[index]).Append('\n');
            if (cut > 0)
                text.Append(string.Format(CultureInfo.InvariantCulture, "… {0:N0} lines cut …", cut)).Append('\n');
            for (var index = tailStart; index < rest.Count; index++)
                text.Append(rest[index]).Append('\n');

            return text.ToString().TrimEnd('\n');
        }
    }
}
