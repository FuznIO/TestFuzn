using System.Globalization;
using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

namespace Fuzn.TestFuzn.Tests.ExecutionType.Load.Simulations;

[TestClass]
[Tags("unit")]
public class SimulationDataTests : Test
{
    [Test]
    public async Task Verify_each_simulation_describes_itself_with_the_names_of_its_parameters()
    {
        await Scenario()
            .Step("Each type keeps its own values and nothing else", context =>
            {
                var oneTime = new OneTimeLoadConfiguration(10).Describe();
                Assert.AreEqual(SimulationState.OneTimeLoad, oneTime.Type);
                Assert.AreEqual(10, oneTime.Count);
                Assert.IsNull(oneTime.Duration);

                var fixedLoad = new FixedLoadConfiguration(40, TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(3)).Describe();
                Assert.AreEqual(SimulationState.FixedLoad, fixedLoad.Type);
                Assert.AreEqual(40, fixedLoad.Rate);
                Assert.AreEqual(TimeSpan.FromMilliseconds(500), fixedLoad.Interval);
                Assert.AreEqual(TimeSpan.FromSeconds(3), fixedLoad.Duration);

                var gradual = new GradualLoadConfiguration(5, 30, TimeSpan.FromSeconds(8)).Describe();
                Assert.AreEqual(SimulationState.GradualLoad, gradual.Type);
                Assert.AreEqual(5, gradual.StartRate);
                Assert.AreEqual(30, gradual.EndRate);

                var random = new RandomLoadConfiguration(10, 40, TimeSpan.FromSeconds(6)).Describe();
                Assert.AreEqual(SimulationState.RandomLoad, random.Type);
                Assert.AreEqual(10, random.MinRate);
                Assert.AreEqual(40, random.MaxRate);

                var fixedConcurrent = new FixedConcurrentLoadConfiguration(8, TimeSpan.FromSeconds(6)).Describe();
                Assert.AreEqual(SimulationState.FixedConcurrentLoad, fixedConcurrent.Type);
                Assert.AreEqual(8, fixedConcurrent.Count);
                Assert.IsNull(fixedConcurrent.TotalCount);

                var gradualConcurrent = new GradualConcurrentLoadConfiguration(8, 1, TimeSpan.FromSeconds(5)).Describe();
                Assert.AreEqual(SimulationState.GradualConcurrentLoad, gradualConcurrent.Type);
                Assert.AreEqual(8, gradualConcurrent.StartCount);
                Assert.AreEqual(1, gradualConcurrent.EndCount);

                var pause = new PauseLoadConfiguration(TimeSpan.FromSeconds(2)) { Stage = "Gap" }.Describe();
                Assert.AreEqual(SimulationState.Pause, pause.Type);
                Assert.AreEqual(TimeSpan.FromSeconds(2), pause.Duration);
                Assert.AreEqual("Gap", pause.Stage);
            });
    }

    [Test]
    public async Task Verify_the_text_of_a_simulation_does_not_depend_on_the_culture()
    {
        await Scenario()
            .Step("Half a second shows as 500ms on every machine", context =>
            {
                var previous = CultureInfo.CurrentCulture;
                try
                {
                    CultureInfo.CurrentCulture = new CultureInfo("nb-NO");
                    var text = new FixedLoadConfiguration(40, TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(3)).Describe().ToText();
                    Assert.AreEqual("Fixed Load - Rate: 40, Interval: 500ms, Duration: 3s", text);
                }
                finally
                {
                    CultureInfo.CurrentCulture = previous;
                }
            });
    }
}
