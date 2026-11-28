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

    private static readonly string[] ProtectedTempKeywords =
    {
        "vanguard", "riot", "epic", "fortnite", "easyanticheat", "battleye",
        "nvidia", "amd", "vulkan", "d3d", "directx"
    };

    public static (long FreedBytes, int DeletedFiles) RunPostMaintenanceClean(Action<string>? onLog = null)
    {
        long freed = 0;
        int deleted = 0;
        DateTime cutoffUtc = DateTime.UtcNow.AddHours(-24);
        bool gameRunning = SystemInfoService.IsAnyGameRunning();

        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var targets = new (string Path, bool Guard24h, bool ProtectNames, bool SkipIfGameRunning)[]
        {
            (Path.GetTempPath(), true, true, false),
            (Path.Combine(winDir, "Temp"), true, true, false),
            (Path.Combine(localApp, "CrashDumps"), false, false, false),
            (Path.Combine(localApp, "Microsoft", "Windows", "WER", "ReportArchive"), false, false, false),
            (Path.Combine(localApp, "D3DSCache"), true, false, true)
        };

        foreach (var target in targets)
        {
            if (!Directory.Exists(target.Path)) continue;
            if (target.SkipIfGameRunning && gameRunning)
            {
                onLog?.Invoke($"  • Pulando {target.Path} (jogo aberto no momento).");
                continue;
            }
            onLog?.Invoke($"Limpando {target.Path}...");
            var (b, c) = CleanFolderSafe(target.Path, deleteRoot: false, target.Guard24h, cutoffUtc, target.ProtectNames);
            freed += b;
            deleted += c;
        }

        SHEmptyRecycleBin(IntPtr.Zero, null, SherbNoConfirmation | SherbNoProgressUi | SherbNoSound);
        RunCommand("ipconfig.exe", "/flushdns", 5000);
        long ramFreed = SystemInfoService.TrimWorkingSets();

        onLog?.Invoke($"  ✓ Limpeza concluída: {SystemInfoService.FormatBytes(freed)} ({deleted} arquivos) + DNS limpo + {SystemInfoService.FormatBytes(ramFreed)} RAM aliviados (Prefetch e processos de vídeo/jogos preservados).");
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

    public static void RunWinSxSCleanup(Action<string>? onLog = null)
    {
        onLog?.Invoke("Iniciando limpeza segura do repositório WinSxS (DISM /StartComponentCleanup)...");
        var (code, _, _) = RunCommand("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", 600000);
        onLog?.Invoke(code == 0
            ? "  ✓ WinSxS limpo com sucesso (atualizações substituídas removidas)."
            : $"  ! DISM StartComponentCleanup finalizado com código {code}.");
    }

    public static (bool Ok, string Message) ExportInstalledDrivers(string destinationFolder, Action<string>? onLog = null)
    {
        try
        {
            Directory.CreateDirectory(destinationFolder);
            onLog?.Invoke($"Exportando drivers instalados para: {destinationFolder} (pode levar 1–2 minutos)...");
            var (code, _, _) = RunCommand("dism.exe", $"/Online /Export-Driver /Destination:\"{destinationFolder}\"", 300000);
            if (code == 0)
            {
                int infCount = Directory.EnumerateFiles(destinationFolder, "*.inf", SearchOption.AllDirectories).Count();
                string msg = $"  ✓ Backup de drivers concluído ({infCount} pacotes .inf salvos em {destinationFolder}).";
                onLog?.Invoke(msg);
                return (true, msg);
            }
            string err = $"  ! DISM Export-Driver finalizou com código {code}.";
            onLog?.Invoke(err);
            return (false, err);
        }
        catch (Exception ex)
        {
            App.LogError("MaintenanceKitService.ExportInstalledDrivers", ex);
            return (false, "Erro ao exportar drivers.");
        }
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

    public static void GenerateHtmlReport(
        string filePath,
        SystemSnapshot before,
        SystemSnapshot after,
        HardwareSummary hardware,
        string activeProfileLabel,
        System.Collections.Generic.IEnumerable<string> appliedPolicies,
        System.Collections.Generic.IEnumerable<string> disabledServices,
        string consoleLog)
    {
        string Esc(string s) => System.Net.WebUtility.HtmlEncode(s ?? "");
        int procDiff = after.ProcessCount - before.ProcessCount;
        string procDelta = procDiff < 0 ? $"({procDiff} processos)" : "";

        string policiesHtml = string.Join("", appliedPolicies.Select(p => $"<li>{Esc(p)}</li>"));
        if (string.IsNullOrEmpty(policiesHtml)) policiesHtml = "<li>Nenhuma política aplicada</li>";

        string servicesHtml = string.Join("", disabledServices.Select(s => $"<li>{Esc(s)}</li>"));
        if (string.IsNullOrEmpty(servicesHtml)) servicesHtml = "<li>Nenhum serviço alterado</li>";

        string html = $@"<!DOCTYPE html>
<html lang=""pt-BR"">
<head>
<meta charset=""utf-8"">
<title>Relatório de Manutenção — KlinWin</title>
<style>
  body {{ font-family: 'Segoe UI', sans-serif; background: #0f1018; color: #f4f4f8; margin: 0; padding: 32px; }}
  .wrap {{ max-width: 840px; margin: 0 auto; background: #181726; border: 1px solid #2e2c44; padding: 28px 32px; }}
  h1 {{ margin: 0 0 4px; font-size: 22px; }}
  .sub {{ color: #a8a4be; font-size: 13px; margin-bottom: 20px; }}
  .grid {{ display: grid; grid-template-columns: repeat(3, 1fr); gap: 12px; margin-bottom: 18px; }}
  .card {{ background: #12111d; border: 1px solid #2a283d; padding: 14px; }}
  .lbl {{ color: #9e9ab6; font-size: 11px; text-transform: uppercase; }}
  .val {{ font-size: 17px; font-weight: 600; margin-top: 4px; color: #6ee7b7; }}
  .hw {{ background: #12111d; border: 1px solid #2a283d; padding: 12px 16px; font-size: 12.5px; line-height: 1.7; color: #dcd8ee; }}
  h2 {{ font-size: 14px; color: #c4b5fd; border-bottom: 1px solid #2a283d; padding-bottom: 6px; margin-top: 22px; }}
  ul {{ margin: 8px 0 0; padding-left: 20px; line-height: 1.6; font-size: 13px; color: #dcd8ee; }}
  pre {{ background: #0c0b14; border: 1px solid #252338; padding: 12px; font-size: 11.5px; color: #c8c4de; overflow-x: auto; white-space: pre-wrap; }}
  .foot {{ margin-top: 22px; font-size: 11.5px; color: #8e8aa6; text-align: right; }}
</style>
</head>
<body>
  <div class=""wrap"">
    <h1>Relatório de Manutenção Técnica — KlinWin v{App.AppVersion}</h1>
    <div class=""sub"">{Esc(after.WindowsVersionLabel)} • Perfil: <strong>{Esc(activeProfileLabel)}</strong> • Data: {DateTime.Now:dd/MM/yyyy HH:mm}</div>

    <div class=""grid"">
      <div class=""card""><div class=""lbl"">Processos Ativos</div><div class=""val"">{before.ProcessCount} → {after.ProcessCount} {procDelta}</div></div>
      <div class=""card""><div class=""lbl"">Memória RAM</div><div class=""val"">{before.RamUsedGb:0.0} GB → {after.RamUsedGb:0.0} GB</div></div>
      <div class=""card""><div class=""lbl"">Disco C:\ Livre</div><div class=""val"">{after.DiskFreeGb:0.0} GB</div></div>
    </div>

    <h2>Diagnóstico de Hardware</h2>
    <div class=""hw"">
      <strong>CPU:</strong> {Esc(hardware.CpuName)}<br/>
      <strong>GPU:</strong> {Esc(hardware.GpuName)}<br/>
      <strong>Memória:</strong> {Esc(hardware.RamSpec)}<br/>
      <strong>Placa-mãe:</strong> {Esc(hardware.Motherboard)}<br/>
      <strong>Armazenamento / Saúde:</strong> {Esc(hardware.DiskHealth)}<br/>
      <strong>Bateria:</strong> {Esc(hardware.BatteryInfo)}
    </div>

    <h2>Políticas Oficiais Ativas (100% Reversíveis)</h2>
    <ul>{policiesHtml}</ul>

    <h2>Serviços Ociosos Desativados</h2>
    <ul>{servicesHtml}</ul>

    <h2>Registro Técnico de Execução</h2>
    <pre>{Esc(consoleLog)}</pre>

    <div class=""foot"">Gerado pelo KlinWin • Integridade original do Windows preservada (Relógio, Câmera, Calculadora, Loja, Certificados/Tokens e Windows Update sob demanda intactos).</div>
  </div>
</body>
</html>";

        File.WriteAllText(filePath, html, new System.Text.UTF8Encoding(false));
    }

    public static TechnicianPreset? ImportPreset(string filePath)
    {
        if (!File.Exists(filePath)) return null;
        string json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<TechnicianPreset>(json, JsonOpts);
    }

    private static bool HasProtectedTempKeyword(string name)
    {
        foreach (string kw in ProtectedTempKeywords)
        {
            if (name.Contains(kw, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static (long Freed, int Deleted) CleanFolderSafe(string dir, bool deleteRoot, bool guard24h, DateTime cutoffUtc, bool protectNames)
    {
        long freed = 0;
        int deleted = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(dir))
            {
                try
                {
                    if (protectNames && HasProtectedTempKeyword(Path.GetFileName(file))) continue;
                    var fi = new FileInfo(file);
                    if (guard24h && fi.LastWriteTimeUtc > cutoffUtc) continue;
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
                    if (protectNames && HasProtectedTempKeyword(di.Name)) continue;
                    var res = CleanFolderSafe(sub, deleteRoot: true, guard24h, cutoffUtc, protectNames);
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
