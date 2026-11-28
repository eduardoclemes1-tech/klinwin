using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;
using KlinWin.Models;

namespace KlinWin.Services;

/// <summary>
/// Gerencia apenas serviços não-essenciais classificados por perfil de uso.
/// NUNCA toca em SmartCard / Token A3 (SCardSvr), Spooler (Impressora), Áudio,
/// Rede, Windows Update, Store ou Windows Defender.
/// </summary>
public static class ServiceTunerService
{
    private static readonly string[] TelemetryTasks =
    {
        @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
        @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
        @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
        @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
        @"\Microsoft\Windows\Autochk\Proxy",
        @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
        @"\Microsoft\Windows\Feedback\Siuf\DmClient"
    };

    public static List<ServiceItem> LoadServices()
    {
        var list = new List<ServiceItem>
        {
            new() { ServiceName = "DiagTrack", DisplayName = "Telemetria e Experiências Conectadas", Description = "Coletor de telemetria em segundo plano", RiskTag = "SEGURO", DefaultStartType = "auto", InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true },
            new() { ServiceName = "dmwappushservice", DisplayName = "Roteamento Push WAP (Telemetria)", Description = "Serviço auxiliar de envio de telemetria", RiskTag = "SEGURO", DefaultStartType = "demand", InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true },
            new() { ServiceName = "RetailDemo", DisplayName = "Serviço de Demonstração de Loja", Description = "Usado apenas em PCs de vitrine", RiskTag = "SEGURO", DefaultStartType = "demand", InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true },
            new() { ServiceName = "Fax", DisplayName = "Serviço de Fax", Description = "Serviço legado de fax", RiskTag = "SEGURO", DefaultStartType = "demand", InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false },
            new() { ServiceName = "RemoteRegistry", DisplayName = "Registro Remoto", Description = "Evita alterações remotas no registro (boa prática de segurança)", RiskTag = "SEGURO", DefaultStartType = "demand", InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true },
            new() { ServiceName = "MapsBroker", DisplayName = "Gerenciador de Mapas Baixados", Description = "Consome processo ocioso para mapas offline", RiskTag = "SEGURO", DefaultStartType = "auto", InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false },
            new() { ServiceName = "WerSvc", DisplayName = "Relatórios de Erro do Windows", Description = "Coleta e envia relatórios quando apps fecham", RiskTag = "SEGURO", DefaultStartType = "demand", InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true },
            new() { ServiceName = "WalletService", DisplayName = "Microsoft Wallet", Description = "Carteira legada descontinuada", RiskTag = "SEGURO", DefaultStartType = "demand", InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false },
            new() { ServiceName = "SysMain", DisplayName = "SysMain (Superfetch)", Description = "Alivia HD mecânico em 100% de uso (opcional; desativado apenas em PC Antigo)", RiskTag = "OPCIONAL", DefaultStartType = "auto", InOfficeProfile = false, InGamerProfile = false, InOldPcProfile = true, InSecurityProfile = false },
            new() { ServiceName = "WSearch", DisplayName = "Windows Search (Indexador)", Description = "Apenas manual/opcional — preservado em Escritório para busca no Outlook e arquivos", RiskTag = "OPCIONAL", DefaultStartType = "auto", InOfficeProfile = false, InGamerProfile = false, InOldPcProfile = false, InSecurityProfile = false }
        };

        foreach (var svc in list)
        {
            RefreshServiceStatus(svc);
        }

        return list;
    }

    public static void RefreshServiceStatus(ServiceItem svc)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{svc.ServiceName}", false);
            if (key == null)
            {
                svc.ExistsOnSystem = false;
                svc.CurrentState = "Não instalado";
                svc.IsDisabled = false;
                return;
            }

            svc.ExistsOnSystem = true;
            int startVal = Convert.ToInt32(key.GetValue("Start") ?? 3);
            svc.IsDisabled = startVal == 4;
            svc.CurrentState = startVal switch
            {
                2 => "Automático",
                3 => "Manual",
                4 => "Desativado",
                _ => "Personalizado"
            };
        }
        catch
        {
            svc.ExistsOnSystem = false;
            svc.CurrentState = "Indisponível";
        }
    }

    public static (bool Ok, string Message) SetServiceDisabled(ServiceItem svc, bool disable)
    {
        if (!svc.ExistsOnSystem) return (false, $"{svc.ServiceName} não existe neste Windows.");

        try
        {
            string startMode = disable ? "disabled" : svc.DefaultStartType;
            RunSc($"config \"{svc.ServiceName}\" start= {startMode}");
            if (disable) RunSc($"stop \"{svc.ServiceName}\"");

            RefreshServiceStatus(svc);
            return (true, disable
                ? $"Serviço {svc.DisplayName} desativado."
                : $"Serviço {svc.DisplayName} restaurado ({svc.CurrentState}).");
        }
        catch (Exception ex)
        {
            App.LogError($"ServiceTunerService.SetServiceDisabled({svc.ServiceName})", ex);
            return (false, $"Falha ao alterar {svc.ServiceName}.");
        }
    }

    public static int SetTelemetryTasksEnabled(bool enable, Action<string>? onLog = null)
    {
        int changed = 0;
        string flag = enable ? "/ENABLE" : "/DISABLE";
        foreach (string task in TelemetryTasks)
        {
            int code = RunProcessExitCode("schtasks.exe", $"/Change /TN \"{task}\" {flag}");
            if (code == 0) changed++;
        }
        onLog?.Invoke(enable
            ? $"  ↺ {changed} tarefas agendadas restauradas."
            : $"  ✓ {changed} tarefas agendadas de telemetria desativadas.");
        return changed;
    }

    public static void RestoreAllServices(List<ServiceItem> services, Action<string>? onLog = null)
    {
        foreach (var svc in services)
        {
            if (svc.ExistsOnSystem && svc.IsDisabled)
            {
                var (_, msg) = SetServiceDisabled(svc, disable: false);
                onLog?.Invoke($"  ↺ {msg}");
            }
        }
        SetTelemetryTasksEnabled(enable: true, onLog);
    }

    private static void RunSc(string args) => RunProcessExitCode("sc.exe", args);

    private static int RunProcessExitCode(string file, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            });
            if (p == null) return -1;
            p.WaitForExit(6000);
            return p.ExitCode;
        }
        catch { return -1; }
    }
}
