using System.Runtime.InteropServices;
using System.Security.Principal;

if (args is ["--self-test"]) return SelfTest.Run();
if (args.Length != 0 || !OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("HardwareProbe benötigt Windows. Optionaler Offline-Test mit --self-test.");
    return 2;
}

using var identity = WindowsIdentity.GetCurrent();
bool admin = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
Console.WriteLine($"HardwareProbe 1 | {RuntimeInformation.OSDescription} | {RuntimeInformation.ProcessArchitecture} | Admin {admin}");
Console.WriteLine("Nur Abfragen. Angaben sind Treiberrohwerte. Null kann auch fehlende Unterstützung bedeuten.");
bool disks = Native.Scan("Datenträger", new Guid("53F56307-B6BF-11D0-94F2-00A0C91EFB8B"), 0, Disk.Read);
bool batteries = Native.Scan("Akku", new Guid("72631E54-78A4-11D0-BCF7-00AA00B7B32A"), 0x80000000, Battery.Read);
Console.WriteLine("=== Diagnose beendet ===");
return disks && batteries ? 0 : 1;
