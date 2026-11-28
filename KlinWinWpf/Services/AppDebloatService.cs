using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using KlinWin.Models;

namespace KlinWin.Services;

/// <summary>
/// Catálogo curado de debloat seguro (AppX) para Windows 10/11.
/// BLINDAGEM NATIVA: nunca lista nem remove Relógio (WindowsAlarms), Câmera (WindowsCamera),
/// Calculadora (WindowsCalculator), Fotos (Windows.Photos), Microsoft Store, Paint,
/// Bloco de Notas, Captura de Tela (ScreenSketch) ou Segurança do Windows.
/// </summary>
public static class AppDebloatService
{
    private static readonly HashSet<string> ProtectedPackages = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft.WindowsCalculator",
        "Microsoft.WindowsCamera",
        "Microsoft.WindowsAlarms",
        "Microsoft.Windows.Photos",
        "Microsoft.WindowsStore",
        "Microsoft.Paint",
        "Microsoft.WindowsNotepad",
        "Microsoft.ScreenSketch",
        "Microsoft.SecHealthUI",
        "Microsoft.DesktopAppInstaller",
        "Microsoft.StorePurchaseApp",
        "Microsoft.WindowsSoundRecorder"
    };

    public static List<BloatAppItem> BuildCatalog()
    {
        return new List<BloatAppItem>
        {
            new() { PackagePattern = "Clipchamp.Clipchamp", DisplayName = "Clipchamp (Editor de Vídeo)", Category = "Mídia", Description = "Editor pré-instalado pesado que vem no Win 11", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.BingNews", DisplayName = "Microsoft Notícias (Bing News)", Category = "Bing", Description = "Feed de notícias em segundo plano", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.BingWeather", DisplayName = "Clima (Bing Weather)", Category = "Bing", Description = "App de clima sincronizando em segundo plano", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.BingSearch", DisplayName = "Microsoft Bing Search", Category = "Bing", Description = "Integração de busca Bing", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.MicrosoftSolitaireCollection", DisplayName = "Microsoft Solitaire Collection", Category = "Jogos", Description = "Paciência com anúncios pré-instalada", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.Copilot", DisplayName = "Microsoft Copilot", Category = "IA", Description = "Assistente Copilot pré-instalado no Win 11", RecommendedRemove = true },
            new() { PackagePattern = "MicrosoftWindows.Client.WebExperience", DisplayName = "Widgets (WebExperience)", Category = "Segundo Plano", Description = "Pacote que mantém processos do Edge WebView2 abertos", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.549981C3F5F10", DisplayName = "Cortana", Category = "Legado", Description = "Assistente descontinuada no Win 10/11", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.WindowsFeedbackHub", DisplayName = "Hub de Feedback", Category = "Telemetria", Description = "Envio de diagnósticos e feedback", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.GetHelp", DisplayName = "Obter Ajuda (Get Help)", Category = "Suporte", Description = "Assistente de suporte da Microsoft", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.Getstarted", DisplayName = "Dicas do Windows (Tips)", Category = "Dicas", Description = "Tutoriais e sugestões iniciais", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.MicrosoftOfficeHub", DisplayName = "Microsoft 365 / Office Hub", Category = "Promocional", Description = "Atalho promocional do Office 365 (não remove o Office instalado)", RecommendedRemove = true },
            new() { PackagePattern = "MicrosoftTeams", DisplayName = "Microsoft Teams (Chat Pessoal)", Category = "Comunicação", Description = "Chat pessoal nativo do Win 11", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.SkypeApp", DisplayName = "Skype", Category = "Comunicação", Description = "Cliente Skype da Microsoft Store", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.People", DisplayName = "Pessoas (People)", Category = "Legado", Description = "Integração antiga de contatos", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.WindowsMaps", DisplayName = "Mapas do Windows", Category = "Extras", Description = "App de mapas raramente usado em desktop", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.ZuneMusic", DisplayName = "Groove / Media Player Legado", Category = "Mídia", Description = "Player antigo de música (opcional)", RecommendedRemove = false },
            new() { PackagePattern = "Microsoft.ZuneVideo", DisplayName = "Filmes e TV", Category = "Mídia", Description = "Loja de filmes da Microsoft", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.PowerAutomateDesktop", DisplayName = "Power Automate Desktop", Category = "Extras", Description = "Ferramenta corporativa pré-instalada no Win 11", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.Windows.DevHome", DisplayName = "Dev Home", Category = "Extras", Description = "Painel de desenvolvedor pré-instalado", RecommendedRemove = true },
            new() { PackagePattern = "Microsoft.YourPhone", DisplayName = "Vincular ao Celular (Phone Link)", Category = "Opcional", Description = "Mantém sincronização constante com celular", RecommendedRemove = false },
            new() { PackagePattern = "Microsoft.OutlookForWindows", DisplayName = "Outlook (Novo)", Category = "Opcional", Description = "Cliente de e-mail web pré-instalado no Win 11", RecommendedRemove = false },
            new() { PackagePattern = "Microsoft.QuickAssist", DisplayName = "Assistência Rápida", Category = "Opcional", Description = "Acesso remoto nativo do Windows", RecommendedRemove = false }
        };
    }

    public static void ScanInstalledApps(List<BloatAppItem> catalog)
    {
        string output = RunPowerShell("Get-AppxPackage -AllUsers | Select-Object -ExpandProperty Name");
        var installedNames = new HashSet<string>(
            output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);

        foreach (var item in catalog)
        {
            bool found = installedNames.Any(n =>
                n.Equals(item.PackagePattern, StringComparison.OrdinalIgnoreCase) ||
                n.Contains(item.PackagePattern, StringComparison.OrdinalIgnoreCase));

            item.IsInstalled = found;
            item.SelectedForRemoval = found && item.RecommendedRemove;
        }
    }

    public static (int RemovedCount, int FailedCount) RemoveSelectedApps(
        List<BloatAppItem> selected,
        Action<string>? onLog = null)
    {
        int removed = 0;
        int failed = 0;

        foreach (var app in selected.Where(a => a.SelectedForRemoval && a.IsInstalled))
        {
            // Segurança absoluta: jamais remove pacote da lista blindada
            if (ProtectedPackages.Any(p => app.PackagePattern.Contains(p, StringComparison.OrdinalIgnoreCase)))
            {
                onLog?.Invoke($"[BLOQUEADO] {app.DisplayName} está na lista de proteção nativa.");
                continue;
            }

            onLog?.Invoke($"Removendo {app.DisplayName} ({app.PackagePattern})...");
            string safePattern = app.PackagePattern.Replace("'", "");
            string script = $@"
                $ErrorActionPreference = 'SilentlyContinue'
                $pkgs = Get-AppxPackage -AllUsers | Where-Object {{ $_.Name -like '*{safePattern}*' }}
                foreach ($p in $pkgs) {{
                    Remove-AppxPackage -Package $p.PackageFullName -AllUsers -ErrorAction SilentlyContinue
                    Remove-AppxPackage -Package $p.PackageFullName -ErrorAction SilentlyContinue
                }}
                $prov = Get-AppxProvisionedPackage -Online | Where-Object {{ $_.DisplayName -like '*{safePattern}*' }}
                foreach ($pr in $prov) {{
                    Remove-AppxProvisionedPackage -Online -PackageName $pr.PackageName -ErrorAction SilentlyContinue | Out-Null
                }}
                Write-Output 'DONE'
            ";

            string res = RunPowerShell(script);
            if (res.Contains("DONE", StringComparison.OrdinalIgnoreCase))
            {
                app.IsInstalled = false;
                app.SelectedForRemoval = false;
                removed++;
                onLog?.Invoke($"  ✓ {app.DisplayName} removido com sucesso.");
            }
            else
            {
                failed++;
                onLog?.Invoke($"  ! Não foi possível remover {app.DisplayName}.");
            }
        }

        return (removed, failed);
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
            p.WaitForExit(30000);
            return output;
        }
        catch
        {
            return "";
        }
    }
}
