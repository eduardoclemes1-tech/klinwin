using System;
using System.Collections.Generic;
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

    /// <summary>
    /// Lista blindada de processos que NUNCA sofrem EmptyWorkingSet:
    /// compositor de vídeo (dwm), shell, drivers de GPU, áudio, overlays e anti-cheats/jogos.
    /// Evita tela preta, travamento do DWM ou conflito com Vanguard/EAC/BattlEye.
    /// </summary>
    private static readonly HashSet<string> ProtectedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "dwm", "explorer", "csrss", "wininit", "winlogon", "services", "lsass", "smss",
        "svchost", "sihost", "fontdrvhost", "audiodg", "conhost", "RuntimeBroker",
        "ShellExperienceHost", "StartMenuExperienceHost", "TextInputHost", "ctfmon",
        "SearchHost", "SearchApp", "ApplicationFrameHost", "SystemSettings",
        "GameBar", "GameBarPresenceWriter", "WidgetService", "Widgets",
        "Taskmgr", "System", "Idle", "Registry", "Memory Compression",
        "SecurityHealthService", "SecurityHealthSystray", "MsMpEng", "NisSrv",

        // Drivers de GPU (NVIDIA / AMD / Intel)
        "NVDisplay.Container", "nvcontainer", "NVIDIA Web Helper", "NVIDIA Share", "nvsphelper64",
        "RadeonSoftware", "AMDRSServ", "AMDRSSrcExt", "atiesrxx", "atieclxx", "cncmd",
        "igfxEM", "igfxHK", "igfxTray", "IntelGraphicsSoftware",

        // Overlays e periféricos
        "Discord", "DiscordPTB", "DiscordCanary", "obs64", "obs32", "MedalEncoder",
        "Overwolf", "OverwolfBrowser", "RTSS", "MSIAfterburner",
        "SteelSeriesGG", "RazerCentral", "lghub_agent", "iCUE",

        // Anti-cheats de kernel, launchers e jogos
        "vgc", "vgtray", "RiotClientServices", "RiotClientUx", "RiotClientCrashHandler",
        "VALORANT", "VALORANT-Win64-Shipping", "LeagueClient", "LeagueClientUx", "League of Legends",
        "EasyAntiCheat", "EasyAntiCheat_EOS", "BEService", "BEDaisy",
        "FortniteClient-Win64-Shipping", "FortniteClient-Win64-Shipping_EAC_EOS", "FortniteLauncher",
        "EpicGamesLauncher", "EpicWebHelper", "steam", "steamwebhelper", "steamservice",
        "cs2", "GTA5", "dota2", "Overwatch", "RocketLeague", "RobloxPlayerBeta",
        "javaw", "eldenring", "Cyberpunk2077", "r5apex", "RainbowSix", "TslGame"
    };

    private static readonly string[] ProtectedPrefixes =
    {
        "VALORANT", "Fortnite", "Riot", "Epic", "EasyAntiCheat", "BattlEye",
        "NVIDIA", "nvcontainer", "NVDisplay", "nvsphelper",
        "AMDRS", "Radeon", "igfx", "IntelGraphics", "Discord"
    };

    private static readonly HashSet<string> KnownGameProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "VALORANT", "VALORANT-Win64-Shipping", "League of Legends",
        "FortniteClient-Win64-Shipping", "FortniteClient-Win64-Shipping_EAC_EOS",
        "cs2", "GTA5", "r5apex", "RocketLeague", "eldenring", "Cyberpunk2077",
        "Overwatch", "dota2", "RainbowSix", "TslGame", "RobloxPlayerBeta", "javaw"
    };

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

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

    public static bool IsProtectedProcess(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return true;
        if (ProtectedProcesses.Contains(processName)) return true;
        foreach (string prefix in ProtectedPrefixes)
        {
            if (processName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsAnyGameRunning()
    {
        try
        {
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    string name = p.ProcessName;
                    if (KnownGameProcesses.Contains(name) ||
                        name.StartsWith("VALORANT", StringComparison.OrdinalIgnoreCase) ||
                        name.StartsWith("Fortnite", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
        catch { }
        return false;
    }

    private static uint GetForegroundPid()
    {
        try
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return 0;
            GetWindowThreadProcessId(fg, out uint pid);
            return pid;
        }
        catch { return 0; }
    }

    public static long TrimWorkingSets()
    {
        ulong before = GetAvailRam();
        int selfPid = Environment.ProcessId;
        uint foregroundPid = GetForegroundPid();

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id <= 4 || proc.Id == selfPid || (uint)proc.Id == foregroundPid) continue;
                if (proc.SessionId == 0) continue;
                if (IsProtectedProcess(proc.ProcessName)) continue;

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
