using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using KlinWin.Models;

namespace KlinWin.Services;

/// <summary>
/// Gerenciador de Inicialização nativo (StartupApproved\Run) — desativa programas
/// pesados no boot sem desinstalar nem apagar chaves do Registro.
/// </summary>
public static class StartupManagerService
{
    private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedSubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public static List<StartupEntry> LoadStartupEntries()
    {
        var entries = new List<StartupEntry>();
        ReadScope(Registry.CurrentUser, "HKCU", entries);
        ReadScope(Registry.LocalMachine, "HKLM", entries);
        return entries
            .OrderByDescending(e => e.IsEnabled)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void ReadScope(RegistryKey root, string scopeLabel, List<StartupEntry> target)
    {
        try
        {
            using var runKey = root.OpenSubKey(RunSubKey, false);
            if (runKey == null) return;
            using var approvedKey = root.OpenSubKey(ApprovedSubKey, false);

            foreach (string valueName in runKey.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(valueName)) continue;
                string cmd = runKey.GetValue(valueName)?.ToString() ?? "";
                if (string.IsNullOrWhiteSpace(cmd)) continue;

                bool isEnabled = true;
                if (approvedKey?.GetValue(valueName) is byte[] raw && raw.Length >= 1)
                {
                    isEnabled = (raw[0] & 0x01) == 0;
                }

                target.Add(new StartupEntry
                {
                    Name = valueName,
                    Command = cmd,
                    ExePath = ExtractExePath(cmd),
                    RegistryScope = scopeLabel,
                    IsEnabled = isEnabled
                });
            }
        }
        catch { }
    }

    public static bool IsProtectedStartupItem(string name, string command, out string reason)
    {
        string combined = $"{name} {command}";

        if (combined.Contains("SecurityHealth", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Windows Defender", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("MSASCui", StringComparison.OrdinalIgnoreCase))
        {
            reason = "Proteção do Windows Defender";
            return true;
        }

        if (combined.Contains("vgtray", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("Riot Vanguard", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains(@"\Riot Vanguard\", StringComparison.OrdinalIgnoreCase))
        {
            reason = "Anti-cheat Riot Vanguard (necessário para Valorant/LoL)";
            return true;
        }

        if (combined.Contains("NVDisplay", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("NvBackend", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("RadeonSoftware", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("AMDRSSrcExt", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("igfxTray", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("RtkAudUService", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("RAVCpl", StringComparison.OrdinalIgnoreCase))
        {
            reason = "Driver essencial de vídeo/áudio";
            return true;
        }

        reason = "";
        return false;
    }

    public static (bool Ok, string Message) SetEntryEnabled(StartupEntry entry, bool enable)
    {
        if (!enable && IsProtectedStartupItem(entry.Name, entry.Command, out string reason))
        {
            return (false, $"Protegido: {entry.Name} ({reason}) não deve ser desativado.");
        }

        RegistryKey root = entry.RegistryScope.Equals("HKLM", StringComparison.OrdinalIgnoreCase)
            ? Registry.LocalMachine
            : Registry.CurrentUser;

        try
        {
            using var approvedKey = root.CreateSubKey(ApprovedSubKey, writable: true);
            if (approvedKey == null) return (false, "Sem permissão para alterar inicialização.");

            byte[] data = new byte[12];
            data[0] = enable ? (byte)0x02 : (byte)0x03;
            if (!enable)
            {
                byte[] ftBytes = BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc());
                Array.Copy(ftBytes, 0, data, 4, 8);
            }

            approvedKey.SetValue(entry.Name, data, RegistryValueKind.Binary);
            entry.IsEnabled = enable;
            return (true, enable
                ? $"Boot: {entry.Name} reativado."
                : $"Boot: {entry.Name} desativado (menos processos ao ligar).");
        }
        catch (Exception ex)
        {
            App.LogError($"StartupManagerService.SetEntryEnabled({entry.Name})", ex);
            return (false, $"Não foi possível alterar {entry.Name}.");
        }
    }

    private static string ExtractExePath(string command)
    {
        string trimmed = command.Trim();
        if (trimmed.StartsWith('"'))
        {
            int endQuote = trimmed.IndexOf('"', 1);
            if (endQuote > 1) return Environment.ExpandEnvironmentVariables(trimmed[1..endQuote]);
        }

        int exeIdx = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIdx > 0) return Environment.ExpandEnvironmentVariables(trimmed[..(exeIdx + 4)].Trim('"'));

        string firstToken = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        string expanded = Environment.ExpandEnvironmentVariables(firstToken.Trim('"'));
        return File.Exists(expanded) ? expanded : "";
    }
}
