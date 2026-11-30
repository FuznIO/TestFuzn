using Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

namespace Fuzn.TestFuzn.Internals.Results.Load;

// The planned load of an interval, from the simulations alone. The simulations run one after another on
// the clock, so the plan does not depend on how long the iterations take. A part of the plan that sets
// no value (a rate load has no planned users, a user load no planned rate) makes the interval null.
internal static class LoadTarget
{
    private readonly record struct Piece(double Seconds, double? From, double? To);

    // The planned iterations started per second, on average over the interval.
    public static double? PerSecond(IReadOnlyList<ILoadConfiguration>? simulations, double fromSeconds, double toSeconds)
    {
        return Average(simulations, fromSeconds, toSeconds, s => s is FixedLoadConfiguration or GradualLoadIncreaseConfiguration, RatePiece);
    }

    // The planned iterations running at the same time, on average over the interval.
    public static double? Users(IReadOnlyList<ILoadConfiguration>? simulations, double fromSeconds, double toSeconds)
    {
        return Average(simulations, fromSeconds, toSeconds, s => s is FixedConcurrentLoadConfiguration or GradualConcurrentLoadIncreaseConfiguration, UsersPiece);
    }

    private static double? Average(IReadOnlyList<ILoadConfiguration>? simulations, double fromSeconds, double toSeconds,
        Func<ILoadConfiguration, bool> sets, Func<ILoadConfiguration, Piece> pieceOf)
    {
        if (simulations == null || toSeconds <= fromSeconds || !simulations.Any(s => !s.IsWarmup && sets(s)))
            return null;

        var planned = 0.0;
        var start = 0.0;
        foreach (var simulation in simulations.Where(s => !s.IsWarmup))
        {
            var piece = pieceOf(simulation);
            var end = start + piece.Seconds;
            var overlapFrom = Math.Max(start, fromSeconds);
            var overlapTo = Math.Min(end, toSeconds);
            var touches = piece.Seconds == 0
                ? start >= fromSeconds && start < toSeconds
                : overlapTo > overlapFrom;
            if (touches)
            {
                if (piece.From == null || piece.To == null)
                    return null;
                if (piece.Seconds > 0)
                    planned += Area(piece.From.Value, piece.To.Value, piece.Seconds, overlapFrom - start, overlapTo - start);
            }
            start = end;
        }

        return Math.Round(planned / (toSeconds - fromSeconds), 1);
    }

    // The area under a straight line from `from` to `to` over `seconds`, between a and b.
    private static double Area(double from, double to, double seconds, double a, double b)
    {
        var slope = (to - from) / seconds;
        return from * (b - a) + slope * (b * b - a * a) / 2;
    }

    private static Piece RatePiece(ILoadConfiguration simulation) => simulation switch
    {
        FixedLoadConfiguration f => new(f.Duration.TotalSeconds, f.Rate / f.Interval.TotalSeconds, f.Rate / f.Interval.TotalSeconds),
        GradualLoadIncreaseConfiguration g => new(g.Duration.TotalSeconds, g.StartRate, g.EndRate),
        _ => Unset(simulation)
    };

    private static Piece UsersPiece(ILoadConfiguration simulation) => simulation switch
    {
        FixedConcurrentLoadConfiguration c when c.Duration > TimeSpan.Zero => new(c.Duration.TotalSeconds, c.FixedCount, c.FixedCount),
        GradualConcurrentLoadIncreaseConfiguration c => new(c.Duration.TotalSeconds, c.StartCount, c.EndCount),
        _ => Unset(simulation)
    };

    // How long a simulation lasts when it sets no value of its own; a pause plans 0 of both.
    private static Piece Unset(ILoadConfiguration simulation) => simulation switch
    {
        PauseLoadConfiguration p => new(p.Duration.TotalSeconds, 0, 0),
        FixedLoadConfiguration f => new(f.Duration.TotalSeconds, null, null),
        GradualLoadIncreaseConfiguration g => new(g.Duration.TotalSeconds, null, null),
        FixedConcurrentLoadConfiguration c when c.Duration > TimeSpan.Zero => new(c.Duration.TotalSeconds, null, null),
        FixedConcurrentLoadConfiguration => new(double.PositiveInfinity, null, null),
        GradualConcurrentLoadIncreaseConfiguration c => new(c.Duration.TotalSeconds, null, null),
        RandomLoadPerSecondConfiguration r => new(r.Duration.TotalSeconds, null, null),
        _ => new(0, null, null)
    };
}
