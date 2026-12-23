using Microsoft.Win32.SafeHandles;
using WeberIT.Checkup.App.Services.Hardware;

internal static class Native
{
    private static readonly NativeDevices Devices = new(Console.Out);

    internal static bool Scan(string label, Guid type, uint access, Action<SafeFileHandle> probe) =>
        Devices.Scan(label, type, access, (file, _) => probe(file));

    internal static byte[]? Query(SafeFileHandle file, string name, uint code, byte[] input, int size, int minimum) =>
        Devices.Query(file, name, code, input, size, minimum);
}
