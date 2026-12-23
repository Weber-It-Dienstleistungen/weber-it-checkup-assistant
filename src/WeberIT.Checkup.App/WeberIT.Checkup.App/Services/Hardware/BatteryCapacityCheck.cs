using System.IO;
using System.Xml;
using System.Xml.Linq;
using WeberIT.Checkup.App.Models;

namespace WeberIT.Checkup.App.Services.Hardware;

internal static class BatteryCapacityCheck
{
    internal static void Verify(List<BatteryHealth> batteries)
    {
        foreach (var battery in batteries)
        {
            if (battery.Design is not > 0 || battery.Full is not > 0) continue;
            if (battery.Full > 1.2 * battery.Design)
                battery.CapacityLimitation = "Unplausible Kapazitätsangaben.";
            else if (battery.Design == battery.Full)
                battery.CapacityLimitation = "Identische Treiberwerte ohne bestätigte Auslegungskapazität.";
        }
        if (batteries.Count != 1 || batteries[0].Relative || batteries[0].Design is not > 0 || batteries[0].Design != batteries[0].Full)
            return;

        var file = Path.Combine(Path.GetTempPath(), $"checkup-{Guid.NewGuid():N}.xml");
        try
        {
            if (HealthProbe.Run("powercfg.exe", "/batteryreport", "/output", file, "/xml") is null) return;
            using var reader = XmlReader.Create(file, new XmlReaderSettings
                { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 16000000 });
            CheckHistory(batteries[0], XDocument.Load(reader));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException) { }
        finally
        {
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static void CheckHistory(BatteryHealth battery, XDocument report)
    {
        static uint? Read(XElement row, string name)
        {
            var text = row.Attributes().FirstOrDefault(a => a.Name.LocalName == name)?.Value
                ?? row.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value;
            return uint.TryParse(text, out var n) && n is > 0 and < uint.MaxValue ? n : null;
        }
        var installed = report.Descendants().Where(e => e.Name.LocalName == "Battery").ToList();
        if (installed.Count != 1 || Read(installed[0], "DesignCapacity") != battery.Design
            || Read(installed[0], "FullChargeCapacity") != battery.Full) return;
        var rows = report.Descendants().Where(e => e.Ancestors().Any(a =>
            a.Name.LocalName is "CapacityHistory" or "BatteryCapacityHistory" or "History"))
            .Select(e => (Design: Read(e, "DesignCapacity"), Full: Read(e, "FullChargeCapacity")))
            .Where(r => r.Design.HasValue && r.Full.HasValue).ToList();
        if (rows.Any(r => r.Design != battery.Design))
            battery.CapacityLimitation = "Veränderliche Auslegungskapazität im Windows-Akkuverlauf.";
        else if (rows.Count >= 2 && rows.Any(r => r.Full != r.Design))
            battery.CapacityLimitation = null;
    }
}
