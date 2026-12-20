using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Focus.Desktop.Services;

internal static class AvatarPlayer
{
    internal static async Task RunAsync(DesktopSettings settings, Guid session, Action<string> report,
        Task connected, CancellationToken ct)
    {
        var path = Path.GetFullPath(settings.AvatarExecutable);
        var directory = Path.GetDirectoryName(path)!;
        if (!File.Exists(path) || !Directory.Exists(Path.Combine(directory, "FocusAvatar_Data")))
            throw new FileNotFoundException("The Windows Avatar Player folder is incomplete.");

        using var owner = Process.GetCurrentProcess();
        foreach (var existing in Process.GetProcessesByName("FocusAvatar"))
        {
            using (existing)
            {
                if (!existing.HasExited && existing.SessionId == owner.SessionId)
                    throw new IOException("An Avatar Player is already running on this desktop.");
            }
        }

        using var job = AvatarJob.Create();
        var info = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = directory };
        info.ArgumentList.Add("-focus-session");
        info.ArgumentList.Add(session.ToString("D"));
        info.ArgumentList.Add("-focus-dashboard");
        info.ArgumentList.Add(settings.Dashboard.AbsoluteUri);
        info.ArgumentList.Add("-focus-desktop");
        ct.ThrowIfCancellationRequested();
        using var process = Process.Start(info) ?? throw new IOException("Could not launch the Avatar Player.");
        try
        {
            job.Attach(process.SafeHandle);
            report("Запущен · подключается");
            var exit = process.WaitForExitAsync(ct);
            if (await Task.WhenAny(connected, exit).WaitAsync(TimeSpan.FromSeconds(15), ct) == connected)
                report("Подключён к сессии");
            await exit;
            report(process.ExitCode == 0 ? "Закрыт пользователем" : "Avatar завершился с ошибкой");
        }
        finally
        {
            if (!process.HasExited)
            {
                try
                {
                    if (process.CloseMainWindow())
                    {
                        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                        await process.WaitForExitAsync(timeout.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    Trace.TraceWarning("Avatar graceful exit timed out.");
                }
                finally
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                        await process.WaitForExitAsync(timeout.Token);
                    }
                }
            }
        }
    }

    private sealed class AvatarJob(SafeFileHandle handle) : IDisposable
    {
        internal static AvatarJob Create()
        {
            var handle = CreateJobObject(IntPtr.Zero, null);
            if (handle.IsInvalid)
                throw new Win32Exception();
            var limits = new ExtendedLimitInformation
            {
                BasicLimitInformation = new BasicLimitInformation { LimitFlags = 0x2000 }
            };
            if (SetInformationJobObject(handle, 9, ref limits, (uint)Marshal.SizeOf<ExtendedLimitInformation>()))
                return new AvatarJob(handle);

            var error = Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new Win32Exception(error);
        }

        internal void Attach(SafeProcessHandle process)
        {
            if (!AssignProcessToJobObject(handle, process))
                throw new Win32Exception();
        }

        public void Dispose() => handle.Dispose();

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimitInformation
        {
            internal long PerProcessUserTimeLimit;
            internal long PerJobUserTimeLimit;
            internal uint LimitFlags;
            internal UIntPtr MinimumWorkingSetSize;
            internal UIntPtr MaximumWorkingSetSize;
            internal uint ActiveProcessLimit;
            internal UIntPtr Affinity;
            internal uint PriorityClass;
            internal uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimitInformation
        {
            internal BasicLimitInformation BasicLimitInformation;
            internal ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            internal ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
            internal UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(SafeFileHandle job, int informationClass, ref ExtendedLimitInformation info, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);
    }
}
