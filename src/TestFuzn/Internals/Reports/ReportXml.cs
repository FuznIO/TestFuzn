using System.Globalization;
using System.Xml;
using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Reports;

internal static class ReportXml
{
    public const string DurationFormat = @"hh\:mm\:ss\.fff";

    public static void WriteTimes(XmlWriter writer, DateTime start, DateTime end)
    {
        writer.WriteElementString("StartTime", start.ToString("o"));
        writer.WriteElementString("EndTime", end.ToString("o"));
        var duration = start == default || end == default || end < start ? TimeSpan.Zero : end - start;
        writer.WriteElementString("Duration", duration.ToString(DurationFormat));
    }

    public static void WritePhase(XmlWriter writer, string name, DateTime start, DateTime end)
    {
        writer.WriteStartElement(name);
        WriteTimes(writer, start, end);
        writer.WriteEndElement();
    }

    public static void WriteStandardPhases(XmlWriter writer, DateTime initStart, DateTime initEnd,
        DateTime executionStart, DateTime executionEnd, DateTime cleanupStart, DateTime cleanupEnd)
    {
        writer.WriteStartElement("Phases");
        WritePhase(writer, "Init", initStart, initEnd);
        WritePhase(writer, "Execution", executionStart, executionEnd);
        WritePhase(writer, "Cleanup", cleanupStart, cleanupEnd);
        writer.WriteEndElement();
    }

    public static void WriteSimulations(XmlWriter writer, IEnumerable<SimulationState> simulations)
    {
        writer.WriteStartElement("Simulations");
        foreach (var simulation in simulations)
        {
            writer.WriteStartElement("Simulation");
            writer.WriteElementString("Type", simulation.Type);
            WriteNumber(writer, "Count", simulation.Count);
            WriteNumber(writer, "TotalCount", simulation.TotalCount);
            WriteNumber(writer, "Rate", simulation.Rate);
            WriteNumber(writer, "StartRate", simulation.StartRate);
            WriteNumber(writer, "EndRate", simulation.EndRate);
            WriteNumber(writer, "MinRate", simulation.MinRate);
            WriteNumber(writer, "MaxRate", simulation.MaxRate);
            WriteNumber(writer, "StartCount", simulation.StartCount);
            WriteNumber(writer, "EndCount", simulation.EndCount);
            if (simulation.Interval != null)
                writer.WriteElementString("Interval", simulation.Interval.Value.ToString(DurationFormat, CultureInfo.InvariantCulture));
            if (simulation.Duration != null)
                writer.WriteElementString("Duration", simulation.Duration.Value.ToString(DurationFormat, CultureInfo.InvariantCulture));
            writer.WriteEndElement();
        }
        writer.WriteEndElement();
    }

    private static void WriteNumber(XmlWriter writer, string name, int? value)
    {
        if (value != null)
            writer.WriteElementString(name, value.Value.ToString(CultureInfo.InvariantCulture));
    }
}
