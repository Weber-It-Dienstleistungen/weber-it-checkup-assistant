using System.Buffers.Binary;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using WeberIT.Checkup.App.Models;

namespace WeberIT.Checkup.App.Services.Storage;

internal static class DriveHealthReader
{
    internal static void Read(List<PhysicalDriveInformation> disks)
    {
        if (disks.Count == 0) return;
        Query(@"root\Microsoft\Windows\Storage", "MSFT_StorageReliabilityCounter", row =>
        {
            if (!int.TryParse(row["DeviceId"]?.ToString(), out var number)) return;
            var matches = disks.Where(d => d.DiskNumber == number && !d.IsVirtual).ToList();
            if (matches.Count != 1) return;
            var disk = matches[0];

            ulong? Get(string name) => ulong.TryParse(row.Properties.Cast<PropertyData>()
                .FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value?.ToString(),
                out var value) && value != ulong.MaxValue ? value : null;
            Apply(disk, new Counters(number, null, false, Get("Temperature"), Get("Wear"),
                Get("PowerOnHours"), Get("ReadErrorsUncorrected"), Get("WriteErrorsUncorrected")),
                "Windows Storage");
        });

        PhysicalDriveInformation? Match(ManagementObject row)
        {
            if (row["InstanceName"] is not string instance) return null;
            var matches = disks.Where(d => !d.IsVirtual && !string.IsNullOrWhiteSpace(d.PnpId)
                && (instance.Equals(d.PnpId, StringComparison.OrdinalIgnoreCase)
                    || instance.StartsWith(d.PnpId + "_", StringComparison.OrdinalIgnoreCase))).ToList();
            return matches.Count == 1 ? matches[0] : null;
        }
        Query(@"root\WMI", "MSStorageDriver_FailurePredictStatus", row =>
        {
            if (Match(row)?.Health is { } health && row["PredictFailure"] is bool prediction)
            {
                health.PredictFailure = prediction;
                AddSource(health, "SMART");
            }
        });
        Query(@"root\WMI", "MSStorageDriver_FailurePredictData", row =>
        {
            var disk = Match(row);
            if (disk?.BusType is StorageBusType.Ata or StorageBusType.Sata
                && row["VendorSpecific"] is byte[] data)
            {
                disk.Health!.SmartRaw = SmartAttributes(data);
                if (disk.Health.SmartRaw is not null) AddSource(disk.Health, "ATA-Attribute");
            }
        });
        foreach (var disk in disks.Where(d => d.BusType == StorageBusType.Nvme && !d.IsVirtual))
        {
            if (disk.DiskNumber is not int number || number < 0 ||
                !string.Equals(disk.DeviceId, $@"\\.\PhysicalDrive{number}", StringComparison.OrdinalIgnoreCase))
                continue;
            ReadNvme(disk.DeviceId, disk.Health!);
        }

        if (disks.Any(d => !d.IsVirtual && d.DiskNumber >= 0 && d.Health is { } h
            && (h.TemperatureC is null || h.PowerOnHours is null || h.ReadErrors is null
                || h.WriteErrors is null || (d.MediaType != StorageMediaType.Hdd && h.WearPercent is null)))
            && HealthProbe.Run(@"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile", "-NonInteractive",
                "-Command", CounterQuery) is string json)
            MergeCounters(disks, json);
    }

    private const string CounterQuery = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
        $rows = @(Get-PhysicalDisk | ForEach-Object {
            $disk = $_
            if ($disk.DeviceId -match '^[0-9]+$') {
                try {
                    $disk | Get-StorageReliabilityCounter | ForEach-Object {
                        [pscustomobject]@{
                            Number = [int]$disk.DeviceId
                            Serial = [string]$disk.SerialNumber
                            Ssd = ($disk.MediaType -eq 'SSD' -or $disk.BusType -eq 'NVMe')
                            Temperature = $_.Temperature
                            Wear = $_.Wear
                            Hours = $_.PowerOnHours
                            Reads = $_.ReadErrorsUncorrected
                            Writes = $_.WriteErrorsUncorrected
                        }
                    }
                } catch { }
            }
        })
        ConvertTo-Json -InputObject $rows -Compress
        """;

    private sealed record Counters(int? Number, string? Serial, bool Ssd, ulong? Temperature,
        ulong? Wear, ulong? Hours, ulong? Reads, ulong? Writes);

    internal static void MergeCounters(List<PhysicalDriveInformation> disks, string json)
    {
        List<Counters?>? rows;
        try { rows = System.Text.Json.JsonSerializer.Deserialize<List<Counters?>>(json); }
        catch (System.Text.Json.JsonException) { return; }
        if (rows is null) return;
        foreach (var group in rows.OfType<Counters>().Where(c => c.Number is >= 0).GroupBy(c => c.Number))
        {
            if (group.Count() != 1) continue;
            var row = group.First();
            var matches = disks.Where(d => !d.IsVirtual && d.DiskNumber == row.Number).ToList();
            if (matches.Count != 1) continue;
            var disk = matches[0];
            if (!string.IsNullOrWhiteSpace(row.Serial) && !string.IsNullOrWhiteSpace(disk.SerialNumber)
                && !row.Serial.Trim().Equals(disk.SerialNumber.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;
            Apply(disk, row, "Windows Storage (PowerShell)");
        }
    }

    private static void Apply(PhysicalDriveInformation disk, Counters row, string source)
    {
        if (disk.Health is not { } h) return;
        var before = (h.TemperatureC, h.WearPercent, h.PowerOnHours, h.ReadErrors, h.WriteErrors);
        if (row.Temperature is > 0 and < 200 and ulong temp) h.TemperatureC ??= (int)temp;
        if ((disk.MediaType == StorageMediaType.Ssd || disk.BusType == StorageBusType.Nvme
            || (row.Ssd && disk.MediaType is StorageMediaType.Unknown or StorageMediaType.Unspecified)) && row.Wear is <= 100 and ulong wear)
            h.WearPercent ??= (int)wear;
        if (row.Hours is < uint.MaxValue and not ushort.MaxValue) h.PowerOnHours ??= row.Hours;
        if (row.Reads is < ulong.MaxValue) h.ReadErrors ??= row.Reads;
        if (row.Writes is < ulong.MaxValue) h.WriteErrors ??= row.Writes;
        if (before != (h.TemperatureC, h.WearPercent, h.PowerOnHours, h.ReadErrors, h.WriteErrors))
            AddSource(h, source);
    }

    private static void Query(string scope, string type, Action<ManagementObject> read)
    {
        try
        {
            using var query = new ManagementObjectSearcher(scope, $"SELECT * FROM {type}");
            query.Options.Timeout = TimeSpan.FromSeconds(4);
            using var rows = query.Get();
            foreach (ManagementObject row in rows)
            using (row)
            {
                try { read(row); }
                catch (ManagementException) { /* Einzelne Treibereigenschaft nicht verfügbar. */ }
            }
        }
        catch (Exception ex) when (ex is ManagementException or COMException or UnauthorizedAccessException
            or ArgumentException or PlatformNotSupportedException or System.Security.SecurityException) { /* Optionale Quelle fehlt. */ }
    }

    private static void AddSource(DriveHealth health, string source) =>
        health.Source = health.Source is null ? source : health.Source + " / " + source;

    // Die Bedeutung dieser ATA-Rohbytes ist herstellerspezifisch. Keine pauschale Sektorzahl.
    internal static string? SmartAttributes(byte[] data)
    {
        if (data.Length != 512 || data.Sum(b => b) % 256 != 0
            || BinaryPrimitives.ReadUInt16LittleEndian(data) is 0 or 65535) return null;
        var values = new List<string>();
        for (int i = 2; i < 362; i += 12)
        {
            if (data[i] is not (5 or 197 or 198)) continue;
            values.Add($"{data[i]:X2}={Convert.ToHexString(data.AsSpan(i+5, 6))}");
        }
        return values.Count == 0 ? null : "ATA-Rohbytes (herstellerspezifisch): " + string.Join(", ", values);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, FileShare share,
        IntPtr security, FileMode mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize,
        [Out] byte[] output, int outputSize, out int returned, IntPtr overlapped);

    private static void ReadNvme(string device, DriveHealth health)
    {
        using var handle = CreateFile(device, 0, FileShare.ReadWrite, IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero);
        if (handle.IsInvalid) return;
        // STORAGE_PROPERTY_QUERY + STORAGE_PROTOCOL_SPECIFIC_DATA + SMART/Health Log (02h).
        var request = new byte[8 + 40 + 512];
        void Put(int index, int value) => BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(index), value);
        Put(8, 3);  // ProtocolTypeNvme
        Put(12, 2); // NVMeDataTypeLogPage
        Put(16, 2);
        Put(24, 40);
        Put(28, 512);
        // Geräteabfrage, dann Controller-Abfrage bei fehlendem Health-Log.
        foreach (var property in new[] { 50, 49 })
        {
            Put(0, property);
            var response = new byte[request.Length];
            if (DeviceIoControl(handle, 0x002D1400, request, request.Length, response, response.Length,
                out var bytes, IntPtr.Zero) && bytes >= 48 && bytes <= response.Length)
                DecodeNvme(response.AsSpan(0, bytes), health);
            if (health.CriticalWarning.HasValue) break;
        }
    }

    internal static void DecodeNvme(ReadOnlySpan<byte> response, DriveHealth health)
    {
        if (response.Length < 560 || BinaryPrimitives.ReadUInt32LittleEndian(response) != 48
            || BinaryPrimitives.ReadUInt32LittleEndian(response[4..]) != 48
            || BinaryPrimitives.ReadUInt32LittleEndian(response[8..]) != 3
            || BinaryPrimitives.ReadUInt32LittleEndian(response[12..]) != 2) return;
        int offset = BinaryPrimitives.ReadInt32LittleEndian(response[24..]);
        int length = BinaryPrimitives.ReadInt32LittleEndian(response[28..]);
        if (offset < 40 || offset > response.Length - 520 || length < 512 || length > response.Length - 8 - offset)
            return;
        var log = response.Slice(8 + offset, 512);
        if (log.IndexOfAnyExcept((byte)0) < 0 || log.IndexOfAnyExcept((byte)255) < 0) return;
        health.CriticalWarning = log[0];
        var kelvin = BinaryPrimitives.ReadUInt16LittleEndian(log[1..]);
        if (kelvin is >= 233 and <= 473) health.TemperatureC = kelvin - 273;
        health.WearPercent = log[5];
        health.PowerOnHours = Counter(log[128..]) ?? health.PowerOnHours;
        health.PowerCycles = Counter(log[112..]);
        health.MediaErrors = Counter(log[160..]);
        var written = Counter(log[48..]);
        health.WrittenUnits = written is > 0 ? written : null;
        AddSource(health, "NVMe SMART");
    }

    private static ulong? Counter(ReadOnlySpan<byte> field) =>
        BinaryPrimitives.ReadUInt64LittleEndian(field[8..]) == 0
            ? BinaryPrimitives.ReadUInt64LittleEndian(field) : null;
}
