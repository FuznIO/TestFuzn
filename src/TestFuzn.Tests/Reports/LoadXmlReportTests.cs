using System.Globalization;
using System.Xml.Linq;
using Fuzn.TestFuzn.Internals.Utils;

namespace Fuzn.TestFuzn.Tests.Reports;

[TestClass]
[Tags("load")]
public class LoadXmlReportTests : Test
{
    [Test]
    public async Task Verify_the_report_has_the_phases_and_the_simulations_as_data()
    {
        await Scenario("Staged")
            .Step("Call", context => { })
            .Load().Warmup((context, simulations) => simulations.OneTimeLoad(2))
            .Load().Simulations((context, simulations) => simulations
                .Stage("Peak", stage => stage.FixedLoad(4, TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)))
                .Stage("Gap", stage => stage.Pause(TimeSpan.FromMilliseconds(50))));

        var report = Report(nameof(Verify_the_report_has_the_phases_and_the_simulations_as_data));
        var scenario = report.Descendants("Scenario").Single();
        var phases = scenario.Element("Phases")!;

        Assert.IsNull(scenario.Element("Simulations"));
        Assert.IsNull(scenario.Element("Stages"));
        Assert.IsNull(scenario.Element("WarmupStartTime"));

        var warmup = phases.Element("Warmup")!;
        Assert.AreEqual("2", warmup.Element("OkCount")!.Value);
        Assert.AreEqual("0", warmup.Element("FailedCount")!.Value);
        var warmupSimulation = warmup.Element("Simulations")!.Elements("Simulation").Single();
        Assert.AreEqual("OneTimeLoad", warmupSimulation.Element("Type")!.Value);
        Assert.AreEqual("2", warmupSimulation.Element("Count")!.Value);

        var stages = phases.Element("Measurement")!.Element("Stages")!.Elements("Stage").ToList();
        Assert.HasCount(2, stages);

        Assert.AreEqual("Peak", stages[0].Element("Name")!.Value);
        var peak = stages[0].Element("Simulations")!.Elements("Simulation").Single();
        Assert.AreEqual("FixedLoad", peak.Element("Type")!.Value);
        Assert.AreEqual("4", peak.Element("Rate")!.Value);
        Assert.AreEqual("00:00:00.500", peak.Element("Interval")!.Value);
        Assert.AreEqual("00:00:01.000", peak.Element("Duration")!.Value);
        Assert.AreEqual("8", stages[0].Element("Ok")!.Element("Count")!.Value);

        Assert.AreEqual("Gap", stages[1].Element("Name")!.Value);
        var gap = stages[1].Element("Simulations")!.Elements("Simulation").Single();
        Assert.AreEqual("Pause", gap.Element("Type")!.Value);
        Assert.AreEqual("00:00:00.050", gap.Element("Duration")!.Value);
        Assert.AreEqual("0", stages[1].Element("Ok")!.Element("Count")!.Value);

        Assert.IsNotNull(phases.Element("Init"));
        Assert.IsNotNull(phases.Element("Cleanup"));
    }

    [Test]
    public async Task Verify_a_scenario_without_stages_has_one_default_stage()
    {
        await Scenario("Plain")
            .Step("Call", context => { })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(3));

        var report = Report(nameof(Verify_a_scenario_without_stages_has_one_default_stage));
        var scenario = report.Descendants("Scenario").Single();
        var phases = scenario.Element("Phases")!;

        Assert.IsNull(phases.Element("Warmup"));

        var measurement = phases.Element("Measurement")!;
        var stage = measurement.Element("Stages")!.Elements("Stage").Single();
        Assert.IsNull(stage.Element("Name"));
        Assert.AreEqual(measurement.Element("StartTime")!.Value, stage.Element("StartTime")!.Value);
        Assert.AreEqual(measurement.Element("EndTime")!.Value, stage.Element("EndTime")!.Value);
        Assert.AreEqual("3", stage.Element("Ok")!.Element("Count")!.Value);
        Assert.AreEqual(scenario.Element("Ok")!.Element("Count")!.Value, stage.Element("Ok")!.Element("Count")!.Value);
        Assert.AreEqual("OneTimeLoad", stage.Element("Simulations")!.Elements("Simulation").Single().Element("Type")!.Value);
    }

    [Test]
    public async Task Verify_the_test_execution_phase_starts_when_init_ends_and_holds_the_warmup()
    {
        await Scenario("With warmup")
            .Step("Call", context => { })
            .Load().Warmup((context, simulations) => simulations.OneTimeLoad(1))
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(1));

        var report = Report(nameof(Verify_the_test_execution_phase_starts_when_init_ends_and_holds_the_warmup));
        var testPhases = report.Element("Test")!.Element("Phases")!;
        var scenarioPhases = report.Descendants("Scenario").Single().Element("Phases")!;

        Assert.IsNull(report.Element("Test")!.Element("ExecuteStartTime"));
        Assert.IsNull(testPhases.Element("Warmup"));
        Assert.AreEqual(testPhases.Element("Init")!.Element("EndTime")!.Value, testPhases.Element("Execution")!.Element("StartTime")!.Value);
        Assert.IsLessThanOrEqualTo(Time(scenarioPhases.Element("Warmup")!.Element("StartTime")!), Time(testPhases.Element("Execution")!.Element("StartTime")!));
        Assert.IsGreaterThanOrEqualTo(Time(scenarioPhases.Element("Measurement")!.Element("EndTime")!), Time(testPhases.Element("Execution")!.Element("EndTime")!));
    }

    private static XElement Report(string testName)
    {
        var name = FileNameHelper.MakeFilenameSafe($"{typeof(LoadXmlReportTests).FullName}-{testName}");
        var path = Path.Combine(GlobalState.TestsResultsDirectory, "Data", name + ".xml");
        return XDocument.Load(path).Root!;
    }

    private static DateTime Time(XElement element)
    {
        return DateTime.Parse(element.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    }
}
