using System;
using System.Diagnostics;
using System.Linq;
using KlinWin.Models;

namespace KlinWin.Services;

/// <summary>
/// Coleta diagnóstico somente-leitura de hardware (CPU, GPU, RAM, Discos/Saúde, Bateria)
/// via CIM/WMI para exibir na bancada e incluir no Relatório HTML do cliente.
/// </summary>
public static class HardwareDiagService
{
    public static HardwareSummary CollectSummary()
    {
        string script = @"
            $ErrorActionPreference = 'SilentlyContinue'
            $cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name
            $gpu = (Get-CimInstance Win32_VideoController | Select-Object -ExpandProperty Name) -join ' + '
            $board = Get-CimInstance Win32_BaseBoard | Select-Object -First 1
            $mb = ($board.Manufacturer + ' ' + $board.Product).Trim()
            $rams = Get-CimInstance Win32_PhysicalMemory
            $ramCount = @($rams).Count
            $ramSpeed = ($rams | Select-Object -First 1).Speed
            $ramTotalGb = [math]::Round((($rams | Measure-Object Capacity -Sum).Sum / 1GB), 1)
            $ramStr = ""$ramTotalGb GB ($ramCount pente(s) @ $ramSpeed MHz)""
            $disks = (Get-PhysicalDisk | ForEach-Object { ""$($_.FriendlyName) [$($_.MediaType) • $($_.HealthStatus)]"" }) -join ' | '
            $bat = Get-CimInstance Win32_Battery | Select-Object -First 1
            $batStr = if ($bat) { ""$($bat.EstimatedChargeRemaining)% ($($bat.Status))"" } else { 'Desktop (sem bateria)' }
            Write-Output ""CPU=$cpu""
            Write-Output ""GPU=$gpu""
            Write-Output ""MB=$mb""
            Write-Output ""RAM=$ramStr""
            Write-Output ""DISK=$disks""
            Write-Output ""BAT=$batStr""
        ";

        string raw = RunPowerShell(script);
        string GetVal(string prefix, string fallback)
        {
            var line = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(l => l.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (line == null) return fallback;
            string v = line[prefix.Length..].Trim();
            return string.IsNullOrWhiteSpace(v) ? fallback : v;
        }

        return new HardwareSummary
        {
            CpuName = GetVal("CPU=", "Não identificado"),
            GpuName = GetVal("GPU=", "Não identificado"),
            Motherboard = GetVal("MB=", "Não identificado"),
            RamSpec = GetVal("RAM=", "Não identificado"),
            DiskHealth = GetVal("DISK=", "Não identificado"),
            BatteryInfo = GetVal("BAT=", "Desktop")
        };
    }

    private static string RunPowerShell(string script)
    {
        try
        {
            var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{script.Replace("\"", "\\\"")}\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p == null) return "";
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            return output;
        }
        catch
        {
            return "";
        }
    }
}
