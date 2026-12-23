using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

using System.IO;

namespace WeberIT.Checkup.App.Services.Hardware;

internal sealed class NativeDevices(TextWriter trace)
{
    // SP_DEVICE_INTERFACE_DATA and SP_DEVINFO_DATA have the same native layout.
    [StructLayout(LayoutKind.Sequential)]
    private struct Device
    {
        public int Size;
        public Guid Class;
        public uint FlagsOrDevInst;
        public nint Reserved;
        public Device() => Size = Marshal.SizeOf<Device>();
    }

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern nint SetupDiGetClassDevsW(ref Guid type, nint filter, nint parent, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(nint set, nint device, ref Guid type, uint index, ref Device item);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetailW(nint set, ref Device item,
        [In, Out] byte[]? detail, int size, out int needed, ref Device info);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(nint set);
    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Get_Parent(out uint parent, uint child, uint flags);
    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Get_DevNode_Registry_PropertyW(uint node, uint property, out uint type,
        [Out] byte[] buffer, ref uint length, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
        nint security, FileMode mode, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle file, uint code, byte[] input, int inputSize,
        [Out] byte[] output, int outputSize, out int returned, nint overlapped);

    private void Error(string step, int code) =>
        trace.WriteLine($"  {step} | Win32 {code} (0x{code:X8}) {new Win32Exception(code).Message}");

    private static string Property(uint node, uint key)
    {
        byte[] bytes = new byte[2048];
        uint size = (uint)bytes.Length;
        uint result = CM_Get_DevNode_Registry_PropertyW(node, key, out _, bytes, ref size, 0);
        return result == 0 ? Encoding.Unicode.GetString(bytes, 0, (int)size).TrimEnd('\0') : $"[CM 0x{result:X}]";
    }

    private void Topology(uint node)
    {
        for (int level = 0; level < 5; level++)
        {
            trace.WriteLine($"  PnP {level} | {Property(node, 1)} | Dienst {Property(node, 5)}");
            uint result = CM_Get_Parent(out uint parent, node, 0);
            if (result != 0) { trace.WriteLine($"  Ende PnP | CM 0x{result:X}"); break; }
            node = parent;
        }
    }

    internal bool Scan(string label, Guid type, uint access, Action<SafeFileHandle, string?> probe)
    {
        trace.WriteLine($"\n=== {label} ===");
        var set = SetupDiGetClassDevsW(ref type, 0, 0, 0x12); // PRESENT | DEVICEINTERFACE
        if (set == -1) { Error("SetupDiGetClassDevs", Marshal.GetLastPInvokeError()); return false; }
        bool complete = true;
        try
        {
            for (uint index = 0; ; index++)
            {
                Device item = new(), info = new();
                if (!SetupDiEnumDeviceInterfaces(set, 0, ref type, index, ref item))
                {
                    int error = Marshal.GetLastPInvokeError();
                    if (error != 259) { Error("SetupDiEnumDeviceInterfaces", error); return false; }
                    trace.WriteLine($"{index} Schnittstelle(n) gefunden");
                    return complete;
                }
                trace.WriteLine($"--- {label} #{index} ---");
                SetupDiGetDeviceInterfaceDetailW(set, ref item, null, 0, out int size, ref info);
                int status = Marshal.GetLastPInvokeError();
                if (status != 122 || size is < 6 or > 131072)
                {
                    Error($"Detailgröße {size}", status);
                    complete = false;
                    continue;
                }
                var detail = new byte[size];
                BitConverter.TryWriteBytes(detail, IntPtr.Size == 8 ? 8 : 6);
                if (!SetupDiGetDeviceInterfaceDetailW(set, ref item, detail, size, out _, ref info))
                {
                    Error("SetupDiGetDeviceInterfaceDetail", Marshal.GetLastPInvokeError());
                    complete = false;
                    continue;
                }
                if (trace != TextWriter.Null) Topology(info.FlagsOrDevInst);
                string? controller = null;
                if (CM_Get_Parent(out uint parent, info.FlagsOrDevInst, 0) == 0)
                    controller = Property(parent, 5);
                // The UTF-16 path starts at byte 4 even on x64. Do not print device instance IDs.
                var path = Encoding.Unicode.GetString(detail, 4, size - 4).TrimEnd('\0');
                using var handle = CreateFileW(path, access, FileShare.ReadWrite, 0, FileMode.Open, 0, 0);
                if (handle.IsInvalid)
                {
                    Error("CreateFile", Marshal.GetLastPInvokeError());
                    complete = false;
                    continue;
                }
                trace.WriteLine($"  CreateFile OK | Zugriff 0x{access:X8}");
                probe(handle, controller);
            }
        }
        finally
        {
            if (!SetupDiDestroyDeviceInfoList(set)) Error("SetupDiDestroyDeviceInfoList", Marshal.GetLastPInvokeError());
        }
    }

    internal int? LastError { get; private set; }

    internal byte[]? Query(SafeFileHandle file, string name, uint code, byte[] input, int size, int minimum)
    {
        LastError = null;
        var output = new byte[size];
        trace.Write($"  {name} [0x{code:X8}] ");
        if (!DeviceIoControl(file, code, input, input.Length, output, size, out int returned, 0))
        {
            LastError = Marshal.GetLastPInvokeError();
            Error($"Fehler, {returned} Bytes", LastError.Value);
            return null;
        }
        trace.WriteLine($"OK, {returned} Bytes");
        if (returned < minimum || returned > size)
        {
            trace.WriteLine($"  Ungültige Länge, erwartet {minimum} bis {size}");
            return null;
        }
        return output[..returned];
    }
}
