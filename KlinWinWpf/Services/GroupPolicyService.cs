using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;
using KlinWin.Models;

namespace KlinWin.Services;

/// <summary>
/// Aplica políticas oficiais do Windows (mesmas chaves do gpedit.msc) funcionando tanto
/// no Windows 10/11 Pro quanto no Home, 100% reversíveis e sem quebrar o sistema.
/// </summary>
public static class GroupPolicyService
{
    public static List<PolicyItem> LoadPolicies()
    {
        return new List<PolicyItem>
        {
            new()
            {
                Id = "update_manual_only",
                Title = "Windows Update sob Demanda (Sem download/reinício surpresa)",
                Description = "Política AUOptions=2 + Sem reinício automático + Sem P2P. Só atualiza quando você clicar em Configurações.",
                GroupTag = "UPDATE",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", 0) == 2
            },
            new()
            {
                Id = "disable_background_apps",
                Title = "Desativar Apps em Segundo Plano (Política Global)",
                Description = "Impede aplicativos UWP/Store de ficarem rodando escondidos consumindo RAM e CPU.",
                GroupTag = "PROCESSOS",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 0) == 2
            },
            new()
            {
                Id = "disable_widgets",
                Title = "Desativar Widgets & Feed de Notícias (WebView2)",
                Description = "Política Dsh\\AllowNewsAndInterests=0 — elimina processos extras do Edge WebView2 em segundo plano.",
                GroupTag = "WIN 11",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 1) == 0
            },
            new()
            {
                Id = "disable_copilot",
                Title = "Desativar Windows Copilot",
                Description = "Desabilita o painel e processos do Copilot via Política de Grupo oficial.",
                GroupTag = "WIN 11",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 0) == 1
            },
            new()
            {
                Id = "disable_bing_search",
                Title = "Desativar Busca Web / Bing no Menu Iniciar",
                Description = "Deixa a pesquisa do Menu Iniciar instantânea e 100% local sem carregar resultados web.",
                GroupTag = "INICIAR",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 0) == 1
            },
            new()
            {
                Id = "block_consumer_apps",
                Title = "Bloquear Apps Promocionais Silenciosos (ConsumerFeatures)",
                Description = "Impede o Windows 11 de instalar sozinho jogos e apps patrocinados após formatar.",
                GroupTag = "LIMPEZA",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 0) == 1
            },
            new()
            {
                Id = "reduce_telemetry",
                Title = "Reduzir Telemetria, Diagnósticos e ID de Anúncios",
                Description = "Define coleta mínima segura (AllowTelemetry=0) e desativa solicitações de feedback.",
                GroupTag = "PRIVACIDADE",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 3) == 0
            },
            new()
            {
                Id = "disable_recall_activity",
                Title = "Desativar Recall / Captura de Atividade IA",
                Description = "Desativa análise de telas por IA (Recall) e histórico de linha do tempo em segundo plano.",
                GroupTag = "WIN 11",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 0) == 1
            },
            new()
            {
                Id = "disable_gamedvr",
                Title = "Desativar Gravação Oculta Xbox Game DVR",
                Description = "Remove o buffer de captura em segundo plano que derruba FPS em PCs antigos.",
                GroupTag = "DESEMPENHO",
                InBalancedPreset = true,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 1) == 0
            },
            new()
            {
                Id = "classic_context_menu",
                Title = "Restaurar Menu de Contexto Clássico no Windows 11",
                Description = "Mostra todas as opções direto no clique direito sem precisar clicar em 'Mostrar mais opções'.",
                GroupTag = "OPCIONAL",
                InBalancedPreset = false,
                InOldPcPreset = false,
                IsApplied = KeyExists(Registry.CurrentUser, @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32")
            },
            new()
            {
                Id = "disable_hibernation",
                Title = "Desativar Hibernação (Liberar 4–12 GB no SSD)",
                Description = "Remove o arquivo oculto hiberfil.sys via powercfg /h off (ideal para desktops).",
                GroupTag = "ESPAÇO",
                InBalancedPreset = false,
                InOldPcPreset = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", 1) == 0
            }
        };
    }

    public static (bool Ok, string Message) SetPolicy(string id, bool apply)
    {
        try
        {
            switch (id)
            {
                case "update_manual_only":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", 0);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", 2);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0);
                        return (true, "Windows Update configurado sob demanda (AUOptions=2, sem reinício surpresa).");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode");
                        return (true, "Windows Update restaurado para o comportamento padrão.");
                    }

                case "disable_background_apps":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1);
                        return (true, "Apps em segundo plano desativados globalmente.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground");
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 0);
                        return (true, "Apps em segundo plano restaurados.");
                    }

                case "disable_widgets":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 0);
                        return (true, "Widgets e feed de notícias desativados.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests");
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 1);
                        return (true, "Widgets restaurados.");
                    }

                case "disable_copilot":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1);
                        SetDword(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1);
                        return (true, "Windows Copilot desativado via política.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot");
                        DeleteValue(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot");
                        return (true, "Windows Copilot restaurado.");
                    }

                case "disable_bing_search":
                    if (apply)
                    {
                        SetDword(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0);
                        return (true, "Busca Bing no Menu Iniciar desativada.");
                    }
                    else
                    {
                        DeleteValue(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions");
                        DeleteValue(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled");
                        return (true, "Busca Web no Menu Iniciar restaurada.");
                    }

                case "block_consumer_apps":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableSoftLanding", 1);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0);
                        return (true, "Instalação silenciosa de apps promocionais bloqueada.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableSoftLanding");
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 1);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 1);
                        return (true, "Política de conteúdo promocional restaurada.");
                    }

                case "reduce_telemetry":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0);
                        return (true, "Telemetria reduzida ao nível mínimo seguro.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications");
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 1);
                        return (true, "Telemetria restaurada para o padrão.");
                    }

                case "disable_recall_activity":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1);
                        SetDword(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0);
                        return (true, "Recall e histórico de atividades desativados.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis");
                        DeleteValue(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities");
                        return (true, "Recall e histórico restaurados.");
                    }

                case "disable_gamedvr":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0);
                        SetDword(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 0);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0);
                        return (true, "Xbox Game DVR desativado.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR");
                        SetDword(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 1);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1);
                        return (true, "Xbox Game DVR restaurado.");
                    }

                case "classic_context_menu":
                    const string clsid = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
                    if (apply)
                    {
                        using var k = Registry.CurrentUser.CreateSubKey(clsid + @"\InprocServer32", true);
                        k?.SetValue("", "", RegistryValueKind.String);
                        return (true, "Menu de contexto clássico ativado (reinicie o Explorer para ver).");
                    }
                    else
                    {
                        Registry.CurrentUser.DeleteSubKeyTree(clsid, throwOnMissingSubKey: false);
                        return (true, "Menu de contexto padrão do Win 11 restaurado.");
                    }

                case "disable_hibernation":
                    RunHidden("powercfg.exe", apply ? "/h off" : "/h on");
                    return (true, apply ? "Hibernação desativada (espaço liberado no disco)." : "Hibernação reativada.");

                default:
                    return (false, "Política desconhecida.");
            }
        }
        catch (Exception ex)
        {
            App.LogError($"GroupPolicyService.SetPolicy({id})", ex);
            return (false, $"Erro ao alterar política: {ex.Message}");
        }
    }

    public static void RestoreAllPolicies(Action<string>? onLog = null)
    {
        foreach (var p in LoadPolicies())
        {
            if (p.IsApplied)
            {
                var (_, msg) = SetPolicy(p.Id, apply: false);
                onLog?.Invoke($"  ↺ {msg}");
            }
        }
    }

    private static int GetDword(RegistryKey root, string path, string name, int fallback)
    {
        try
        {
            using var k = root.OpenSubKey(path, false);
            object? val = k?.GetValue(name);
            return val != null ? Convert.ToInt32(val) : fallback;
        }
        catch { return fallback; }
    }

    private static bool KeyExists(RegistryKey root, string path)
    {
        try { using var k = root.OpenSubKey(path, false); return k != null; }
        catch { return false; }
    }

    private static void SetDword(RegistryKey root, string path, string name, int value)
    {
        using var k = root.CreateSubKey(path, true);
        k?.SetValue(name, value, RegistryValueKind.DWord);
    }

    private static void DeleteValue(RegistryKey root, string path, string name)
    {
        try
        {
            using var k = root.OpenSubKey(path, true);
            k?.DeleteValue(name, false);
        }
        catch { }
    }

    private static void RunHidden(string file, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(file, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        });
        p?.WaitForExit(5000);
    }
}
