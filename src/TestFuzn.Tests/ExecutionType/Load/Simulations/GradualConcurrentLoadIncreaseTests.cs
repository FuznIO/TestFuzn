using System.Diagnostics;
using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;
using Fuzn.TestFuzn.Internals.Results.Load;

namespace Fuzn.TestFuzn.Tests.ExecutionType.Load.Simulations;

[TestClass]
[Tags("integration", "load")]
public class GradualConcurrentLoadIncreaseTests : Test
{
    [Test]
    public async Task Raises_the_count_running_at_the_same_time()
    {
        var running = 0;
        var mostRunning = 0;
        var mostRunningEarly = 0;
        var count = 0;
        var stopwatch = Stopwatch.StartNew();

        await Scenario()
            .Step("Work", async context =>
            {
                Interlocked.Increment(ref count);
                var now = Interlocked.Increment(ref running);
                Track(now, ref mostRunning);
                if (stopwatch.Elapsed < TimeSpan.FromMilliseconds(500))
                    Track(now, ref mostRunningEarly);
                await Task.Delay(TimeSpan.FromMilliseconds(100));
                Interlocked.Decrement(ref running);
            })
            .Load().BeforeScenarioOnce(context =>
            {
                stopwatch.Restart();
                return 0;
            })
            .Load().Simulations((context, simulations) => simulations.GradualConcurrentLoadIncrease(2, 20, TimeSpan.FromSeconds(2)));

        Assert.IsLessThan(11, mostRunningEarly);
        Assert.IsGreaterThan(15, mostRunning);
        Assert.IsLessThan(21, mostRunning);
        Assert.IsGreaterThan(120, count);
        Assert.IsLessThan(260, count);
    }

    [Test]
    public async Task Lowers_the_count_and_keeps_the_users_of_the_simulation_before()
    {
        var running = 0;
        var mostRunning = 0;
        var count = 0;

        await Scenario()
            .Step("Work", async context =>
            {
                Interlocked.Increment(ref count);
                Track(Interlocked.Increment(ref running), ref mostRunning);
                await Task.Delay(TimeSpan.FromMilliseconds(100));
                Interlocked.Decrement(ref running);
            })
            .Load().Simulations((context, simulations) =>
            {
                simulations.FixedConcurrentLoad(10, TimeSpan.FromSeconds(1));
                simulations.GradualConcurrentLoadIncrease(10, 0, TimeSpan.FromSeconds(1));
            });

        Assert.AreEqual(10, mostRunning);
        Assert.IsGreaterThan(110, count);
        Assert.IsLessThan(175, count);
    }

    [Test]
    public async Task Verify_count_split_and_invalid_values()
    {
        await Scenario()
            .Step("The count changes evenly from the start count to the end count", context =>
            {
                var up = new GradualConcurrentLoadIncreaseConfiguration(0, 100, TimeSpan.FromSeconds(10));
                Assert.AreEqual(0, up.CountAt(TimeSpan.Zero));
                Assert.AreEqual(25, up.CountAt(TimeSpan.FromSeconds(2.5)));
                Assert.AreEqual(50, up.CountAt(TimeSpan.FromSeconds(5)));
                Assert.AreEqual(100, up.CountAt(TimeSpan.FromSeconds(10)));
                Assert.AreEqual(100, up.CountAt(TimeSpan.FromSeconds(11)));

                var down = new GradualConcurrentLoadIncreaseConfiguration(40, 10, TimeSpan.FromSeconds(6));
                Assert.AreEqual(40, down.CountAt(TimeSpan.Zero));
                Assert.AreEqual(25, down.CountAt(TimeSpan.FromSeconds(3)));
                Assert.AreEqual(10, down.CountAt(TimeSpan.FromSeconds(6)));
            })
            .Step("Workers split both counts and keep the duration", context =>
            {
                var part = (GradualConcurrentLoadIncreaseConfiguration) new GradualConcurrentLoadIncreaseConfiguration(5, 21, TimeSpan.FromMinutes(1)).Split(0, 2, 0);
                Assert.AreEqual(3, part.StartCount);
                Assert.AreEqual(11, part.EndCount);
                Assert.AreEqual(TimeSpan.FromMinutes(1), part.Duration);
            })
            .Step("Invalid values throw", context =>
            {
                var second = TimeSpan.FromSeconds(1);
                Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GradualConcurrentLoadIncreaseConfiguration(-1, 5, second));
                Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GradualConcurrentLoadIncreaseConfiguration(5, -1, second));
                Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GradualConcurrentLoadIncreaseConfiguration(1, 5, TimeSpan.Zero));
            })
            .Step("It sets no rate, and the simulations after it keep their place in time", context =>
            {
                var simulations = new List<ILoadConfiguration>
                {
                    new GradualConcurrentLoadIncreaseConfiguration(1, 10, TimeSpan.FromSeconds(10)),
                    new FixedLoadConfiguration(50, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10))
                };
                Assert.IsNull(LoadTarget.PerSecond(simulations, 0, 5));
                Assert.AreEqual(50.0, LoadTarget.PerSecond(simulations, 12, 15));
            });
    }

    private static void Track(int now, ref int most)
    {
        var seen = Volatile.Read(ref most);
        while (now > seen)
        {
            var previous = Interlocked.CompareExchange(ref most, now, seen);
            if (previous == seen)
                return;
            seen = previous;
        }
    }
}
