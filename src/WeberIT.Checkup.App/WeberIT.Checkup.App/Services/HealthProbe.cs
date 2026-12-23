using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace WeberIT.Checkup.App.Services;

internal static class HealthProbe
{
    // Ausschließlich lokale Windows-Werkzeuge mit festen Argumenten.
    internal static string? Run(string relativePath, params string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, relativePath))
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
                RedirectStandardError = true, WorkingDirectory = Environment.SystemDirectory
            };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            using var process = Process.Start(start);
            if (process is null) return null;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
                var errors = process.StandardError.ReadToEndAsync(timeout.Token);
                process.WaitForExitAsync(timeout.Token).GetAwaiter().GetResult();
                errors.GetAwaiter().GetResult();
                var text = output.GetAwaiter().GetResult();
                return process.ExitCode == 0 ? text : null;
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                process.WaitForExit(1000);
                return null;
            }
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception
            or InvalidOperationException or UnauthorizedAccessException or NotSupportedException
            or System.Security.SecurityException or AggregateException) { return null; }
    }
}
