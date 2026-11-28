using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using KlinWin.Models;

namespace KlinWin.Services;

/// <summary>
/// Kit técnico: Ponto de Restauração do Windows, limpeza rápida pós-manutenção,
/// reparo nativo DISM + SFC, reinício seguro do Explorer e Exportar/Importar Presets (.json).
/// </summary>
public static class MaintenanceKitService
{
    private const uint SherbNoConfirmation = 0x00000001;
    private const uint SherbNoProgressUi = 0x00000002;
    private const uint SherbNoSound = 0x00000004;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static (bool Ok, string Message) CreateRestorePoint(string description = "KlinWin Pre-Otimizacao")
    {
        try
        {
            string safeDesc = description.Replace("'", "");
            string script = $@"
                $ErrorActionPreference = 'Stop'
                Enable-ComputerRestore -Drive 'C:\' -ErrorAction SilentlyContinue
                # Remove trava de 24h entre pontos de restauração durante manutenção
                $srKey = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore'
                Set-ItemProperty -Path $srKey -Name 'SystemRestorePointCreationFrequency' -Value 0 -Type DWord -ErrorAction SilentlyContinue
                Checkpoint-Computer -Description '{safeDesc}' -RestorePointType 'MODIFY_SETTINGS'
                Write-Output 'RESTORE_OK'
            ";
            var (code, stdout, stderr) = RunCommand("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{script.Replace("\"", "\\\"")}\"", 90000);
            if (stdout.Contains("RESTORE_OK", StringComparison.OrdinalIgnoreCase))
                return (true, $"Ponto de Restauração '{description}' criado com sucesso!");

            string err = string.IsNullOrWhiteSpace(stderr) ? "Proteção do sistema indisponível." : stderr.Split('\n').First().Trim();
            return (false, $"Não foi possível criar Ponto de Restauração: {err}");
        }
        catch (Exception ex)
        {
            App.LogError("MaintenanceKitService.CreateRestorePoint", ex);
            return (false, "Erro ao criar Ponto de Restauração.");
        }
    }

    public static (long FreedBytes, int DeletedFiles) RunPostMaintenanceClean(Action<string>? onLog = null)
    {
        long freed = 0;
        int deleted = 0;

        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var targets = new[]
        {
            Path.GetTempPath(),
            Path.Combine(winDir, "Temp"),
            Path.Combine(winDir, "Prefetch"),
            Path.Combine(localApp, "CrashDumps"),
            Path.Combine(localApp, "Microsoft", "Windows", "WER", "ReportArchive"),
            Path.Combine(localApp, "D3DSCache")
        };

        foreach (string dir in targets)
        {
            if (!Directory.Exists(dir)) continue;
            onLog?.Invoke($"Limpando {dir}...");
            var (b, c) = CleanFolderSafe(dir, deleteRoot: false);
            freed += b;
            deleted += c;
        }

        SHEmptyRecycleBin(IntPtr.Zero, null, SherbNoConfirmation | SherbNoProgressUi | SherbNoSound);
        RunCommand("ipconfig.exe", "/flushdns", 5000);
        long ramFreed = SystemInfoService.TrimWorkingSets();

        onLog?.Invoke($"  ✓ Limpeza concluída: {SystemInfoService.FormatBytes(freed)} ({deleted} arquivos) + DNS limpo + {SystemInfoService.FormatBytes(ramFreed)} RAM aliviados.");
        return (freed, deleted);
    }

    public static void RunSystemIntegrityRepair(Action<string>? onLog = null)
    {
        onLog?.Invoke("Iniciando DISM /Online /Cleanup-Image /RestoreHealth (pode levar alguns minutos)...");
        var (dismCode, _, _) = RunCommand("dism.exe", "/Online /Cleanup-Image /RestoreHealth", 600000);
        onLog?.Invoke(dismCode == 0 ? "  ✓ DISM concluído sem erros." : $"  ! DISM finalizado com código {dismCode}.");

        onLog?.Invoke("Iniciando SFC /scannow...");
        var (sfcCode, _, _) = RunCommand("sfc.exe", "/scannow", 600000);
        onLog?.Invoke(sfcCode == 0 ? "  ✓ SFC /scannow concluído com sucesso." : $"  ! SFC finalizado com código {sfcCode}.");
    }

    public static void RestartExplorer()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("explorer"))
            {
                try { p.Kill(); } catch { }
                finally { p.Dispose(); }
            }
            System.Threading.Thread.Sleep(400);
            Process.Start("explorer.exe");
        }
        catch { }
    }

    public static void ExportPreset(string filePath, TechnicianPreset preset)
    {
        File.WriteAllText(filePath, JsonSerializer.Serialize(preset, JsonOpts));
    }

    public static TechnicianPreset? ImportPreset(string filePath)
    {
        if (!File.Exists(filePath)) return null;
        string json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<TechnicianPreset>(json, JsonOpts);
    }

    private static (long Freed, int Deleted) CleanFolderSafe(string dir, bool deleteRoot)
    {
        long freed = 0;
        int deleted = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(dir))
            {
                try
                {
                    var fi = new FileInfo(file);
                    long len = fi.Length;
                    if (fi.IsReadOnly) fi.IsReadOnly = false;
                    fi.Delete();
                    freed += len;
                    deleted++;
                }
                catch { }
            }

            foreach (string sub in Directory.EnumerateDirectories(dir))
            {
                try
                {
                    var di = new DirectoryInfo(sub);
                    if (di.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                    var res = CleanFolderSafe(sub, deleteRoot: true);
                    freed += res.Freed;
                    deleted += res.Deleted;
                }
                catch { }
            }

            if (deleteRoot)
            {
                try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir, false); }
                catch { }
            }
        }
        catch { }
        return (freed, deleted);
    }

    private static (int Code, string StdOut, string StdErr) RunCommand(string file, string args, int timeoutMs)
    {
        using var p = Process.Start(new ProcessStartInfo(file, args)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        });
        if (p == null) return (-1, "", "");
        string stdout = p.StandardOutput.ReadToEnd();
        string stderr = p.StandardError.ReadToEnd();
        p.WaitForExit(timeoutMs);
        return (p.ExitCode, stdout, stderr);
    }
}
