using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using KlinWin.Models;

namespace KlinWin.Services;

public static class SystemInfoService
{
    private const uint ProcessSetQuota = 0x0100;
    private const uint ProcessQueryLimitedInfo = 0x1000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    public static SystemSnapshot CaptureSnapshot()
    {
        int procCount = 0;
        try { procCount = Process.GetProcesses().Length; } catch { }

        double totalRamGb = 0, usedRamGb = 0;
        int ramPct = 0;
        try
        {
            var mem = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (GlobalMemoryStatusEx(ref mem) && mem.ullTotalPhys > 0)
            {
                totalRamGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                double availGb = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                usedRamGb = Math.Max(0, totalRamGb - availGb);
                ramPct = (int)mem.dwMemoryLoad;
            }
        }
        catch { }

        double diskFreeGb = 0;
        try
        {
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            var drive = new DriveInfo(sysRoot);
            if (drive.IsReady) diskFreeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
        }
        catch { }

        return new SystemSnapshot
        {
            ProcessCount = procCount,
            RamUsedPercent = ramPct,
            RamUsedGb = usedRamGb,
            RamTotalGb = totalRamGb,
            DiskFreeGb = diskFreeGb,
            WindowsVersionLabel = GetWindowsVersionLabel()
        };
    }

    public static string GetWindowsVersionLabel()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            string displayVer = key?.GetValue("DisplayVersion")?.ToString() ?? "";
            string buildStr = key?.GetValue("CurrentBuildNumber")?.ToString() ?? "";
            int.TryParse(buildStr, out int build);
            string os = build >= 22000 ? "Windows 11" : "Windows 10";
            string edition = key?.GetValue("EditionID")?.ToString() ?? "";
            string shortEdition = edition.Contains("Pro", StringComparison.OrdinalIgnoreCase) ? "Pro"
                : edition.Contains("Home", StringComparison.OrdinalIgnoreCase) ? "Home"
                : "";
            return $"{os} {shortEdition} {displayVer}".Replace("  ", " ").Trim();
        }
        catch
        {
            return "Windows";
        }
    }

    public static long TrimWorkingSets()
    {
        ulong before = GetAvailRam();
        int selfPid = Environment.ProcessId;
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id <= 4 || proc.Id == selfPid) continue;
                IntPtr h = OpenProcess(ProcessSetQuota | ProcessQueryLimitedInfo, false, proc.Id);
                if (h != IntPtr.Zero)
                {
                    try { EmptyWorkingSet(h); }
                    finally { CloseHandle(h); }
                }
            }
            catch { }
            finally { proc.Dispose(); }
        }
        ulong after = GetAvailRam();
        return after > before ? (long)(after - before) : 0L;
    }

    private static ulong GetAvailRam()
    {
        try
        {
            var mem = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (GlobalMemoryStatusEx(ref mem)) return mem.ullAvailPhys;
        }
        catch { }
        return 0;
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        double kb = bytes / 1024.0;
        if (kb < 1024) return $"{kb:0.#} KB";
        double mb = kb / 1024.0;
        if (mb < 1024) return $"{mb:0.#} MB";
        return $"{mb / 1024.0:0.##} GB";
    }
}
