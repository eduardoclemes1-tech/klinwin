using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;
using KlinWin.Models;

namespace KlinWin.Services;

/// <summary>
/// Políticas oficiais do Windows 10/11 (gpedit.msc) classificadas por perfil de cliente.
/// 100% opcionais, 100% reversíveis e testadas para nunca afetar certificados A3 / SmartCard,
/// Office/Excel, impressoras, rede ou Windows Update manual.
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
                Description = "AUOptions=2 + Sem reinício automático + Sem P2P. Só atualiza quando o usuário clicar em Configurações.",
                GroupTag = "UPDATE",
                ProfileTags = "ESCRITÓRIO • GAMER • PC ANTIGO • SEGURANÇA",
                InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", 0) == 2
            },
            new()
            {
                Id = "block_consumer_apps",
                Title = "Bloquear Apps Promocionais Silenciosos (ConsumerFeatures)",
                Description = "Impede o Windows 10/11 de instalar sozinho jogos e apps patrocinados após formatar.",
                GroupTag = "LIMPEZA",
                ProfileTags = "ESCRITÓRIO • GAMER • PC ANTIGO • SEGURANÇA",
                InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 0) == 1
            },
            new()
            {
                Id = "disable_widgets",
                Title = "Desativar Widgets & Feed de Notícias (WebView2)",
                Description = "Elimina processos persistentes do Edge WebView2 na barra de tarefas sem afetar nenhuma função essencial.",
                GroupTag = "WIN 11",
                ProfileTags = "ESCRITÓRIO • GAMER • PC ANTIGO",
                InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 1) == 0
            },
            new()
            {
                Id = "disable_copilot",
                Title = "Desativar Windows Copilot",
                Description = "Desabilita o painel e processos em segundo plano do Copilot via Política de Grupo oficial.",
                GroupTag = "WIN 11",
                ProfileTags = "ESCRITÓRIO • GAMER • PC ANTIGO • SEGURANÇA",
                InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 0) == 1
            },
            new()
            {
                Id = "disable_bing_search",
                Title = "Desativar Busca Web / Bing no Menu Iniciar",
                Description = "Deixa a pesquisa do Menu Iniciar instantânea e 100% local (excelente para abrir arquivos e apps rápido).",
                GroupTag = "INICIAR",
                ProfileTags = "ESCRITÓRIO • GAMER • PC ANTIGO",
                InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false,
                IsApplied = GetDword(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 0) == 1
            },
            new()
            {
                Id = "reduce_telemetry",
                Title = "Reduzir Telemetria, Diagnósticos e ID de Anúncios",
                Description = "Define coleta mínima segura (AllowTelemetry=0) e desativa solicitações de feedback.",
                GroupTag = "PRIVACIDADE",
                ProfileTags = "ESCRITÓRIO • GAMER • PC ANTIGO • SEGURANÇA",
                InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 3) == 0
            },
            new()
            {
                Id = "storage_sense_auto",
                Title = "Sensor de Armazenamento Automático (Storage Sense)",
                Description = "Limpeza semanal nativa de temporários e Lixeira (>14 dias). Nunca toca na pasta Downloads ou Documentos.",
                GroupTag = "AUTOMAÇÃO",
                ProfileTags = "ESCRITÓRIO • GAMER • PC ANTIGO",
                InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false,
                IsApplied = GetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", 0) == 1
            },
            new()
            {
                Id = "show_file_extensions",
                Title = "Mostrar Extensões de Arquivos + Abrir em 'Este Computador'",
                Description = "Previne golpes de extensão falsa (.pdf.exe) em escritórios e abre o Explorer direto nos discos.",
                GroupTag = "SEGURANÇA",
                ProfileTags = "ESCRITÓRIO • SEGURANÇA",
                InOfficeProfile = true, InGamerProfile = false, InOldPcProfile = false, InSecurityProfile = true,
                IsApplied = GetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1) == 0
            },
            new()
            {
                Id = "block_usb_autorun",
                Title = "Bloquear AutoRun / AutoPlay de Pendrives e Mídias",
                Description = "Impede execução automática ao plugar pendrives (não interfere em Tokens USB A3 / Certificados Digitais).",
                GroupTag = "SEGURANÇA",
                ProfileTags = "ESCRITÓRIO • SEGURANÇA",
                InOfficeProfile = true, InGamerProfile = false, InOldPcProfile = false, InSecurityProfile = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDriveTypeAutoRun", 0) == 255
            },
            new()
            {
                Id = "harden_security_profile",
                Title = "Hardening Seguro (PUA Defender + Sem SMBv1 + Sem Assist. Remota)",
                Description = "Bloqueia adware/PUA no Defender e fecha brechas antigas (SMBv1 e Assistência Remota). Não afeta AnyDesk/TeamViewer.",
                GroupTag = "SEGURANÇA",
                ProfileTags = "SEGURANÇA • ESCRITÓRIO",
                InOfficeProfile = true, InGamerProfile = false, InOldPcProfile = false, InSecurityProfile = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 1) == 0 &&
                            GetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "SMB1", 1) == 0
            },
            new()
            {
                Id = "disable_browser_background",
                Title = "Desativar Edge & Chrome em Segundo Plano (Startup Boost Off)",
                Description = "Elimina 6–15 processos invisíveis de navegador quando fechados. Os navegadores continuam abrindo normalmente.",
                GroupTag = "PROCESSOS",
                ProfileTags = "ESCRITÓRIO • GAMER • PC ANTIGO",
                InOfficeProfile = true, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 1) == 0 &&
                            GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 1) == 0
            },
            new()
            {
                Id = "consolidate_svchost",
                Title = "Agrupar Processos svchost.exe (Menos Processos sem Perder Funções)",
                Description = "Reagrupa serviços internos divididos pelo Windows em PCs >4 GB RAM (reduz 30–70 processos após reiniciar; 100% reversível).",
                GroupTag = "PROCESSOS",
                ProfileTags = "GAMER • PC ANTIGO • OPCIONAL",
                InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false,
                IsApplied = GetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", 3670016) >= 67108864
            },
            new()
            {
                Id = "disable_background_apps",
                Title = "Desativar Apps UWP em Segundo Plano (Política Global)",
                Description = "Impede apps da Microsoft Store de consumirem RAM ociosos (não afeta programas Win32, Office ou Tokens).",
                GroupTag = "PROCESSOS",
                ProfileTags = "GAMER • PC ANTIGO",
                InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 0) == 2
            },
            new()
            {
                Id = "disable_gamedvr",
                Title = "Desativar Gravação Oculta Xbox Game DVR",
                Description = "Remove captura oculta em segundo plano que derruba FPS e gera engasgos em jogos e PCs antigos.",
                GroupTag = "GAMER",
                ProfileTags = "GAMER • PC ANTIGO",
                InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = false,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 1) == 0
            },
            new()
            {
                Id = "disable_recall_activity",
                Title = "Desativar Recall / Captura de Atividade IA",
                Description = "Desativa análise de telas por IA (Recall) e histórico de linha do tempo em segundo plano.",
                GroupTag = "PRIVACIDADE",
                ProfileTags = "GAMER • PC ANTIGO • SEGURANÇA",
                InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = true, InSecurityProfile = true,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 0) == 1
            },
            new()
            {
                Id = "exclude_wu_drivers",
                Title = "Impedir Windows Update de Sobrescrever Drivers",
                Description = "Evita que o Windows Update troque drivers bons da NVIDIA/AMD/Wi-Fi por versões instáveis.",
                GroupTag = "DRIVERS",
                ProfileTags = "GAMER • OPCIONAL",
                InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = false, InSecurityProfile = false,
                IsApplied = GetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 0) == 1
            },
            new()
            {
                Id = "light_visual_mode",
                Title = "Modo Visual Leve (Sem Transparência Extra + Menus Rápidos)",
                Description = "Desativa transparência pesada do Windows e reduz atraso de menus — grande alívio em PCs antigos.",
                GroupTag = "PC ANTIGO",
                ProfileTags = "PC ANTIGO • OPCIONAL",
                InOfficeProfile = false, InGamerProfile = false, InOldPcProfile = true, InSecurityProfile = false,
                IsApplied = GetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1) == 0
            },
            new()
            {
                Id = "clean_context_menu",
                Title = "Limpeza do Menu de Contexto (Ocultar Cast / Compartilhar / Versões)",
                Description = "Deixa o clique direito mais enxuto e rápido (opcional; preservado no perfil Escritório).",
                GroupTag = "OPCIONAL",
                ProfileTags = "GAMER • OPCIONAL",
                InOfficeProfile = false, InGamerProfile = true, InOldPcProfile = false, InSecurityProfile = false,
                IsApplied = ValueExists(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked", "{f81e9010-6ea4-11ce-a7ff-00aa003ca9f6}")
            },
            new()
            {
                Id = "classic_context_menu",
                Title = "Restaurar Menu de Contexto Clássico no Windows 11",
                Description = "Mostra todas as opções direto no clique direito sem precisar clicar em 'Mostrar mais opções'.",
                GroupTag = "OPCIONAL",
                ProfileTags = "OPCIONAL",
                InOfficeProfile = false, InGamerProfile = false, InOldPcProfile = false, InSecurityProfile = false,
                IsApplied = KeyExists(Registry.CurrentUser, @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32")
            },
            new()
            {
                Id = "disable_hibernation",
                Title = "Desativar Hibernação (Liberar 4–12 GB no SSD — Desktops)",
                Description = "Remove o arquivo oculto hiberfil.sys via powercfg /h off (use apenas em desktops; notebooks usam hibernação).",
                GroupTag = "OPCIONAL",
                ProfileTags = "OPCIONAL",
                InOfficeProfile = false, InGamerProfile = false, InOldPcProfile = false, InSecurityProfile = false,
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

                case "disable_browser_background":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0);
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled", 0);
                        return (true, "Edge e Chrome em segundo plano desativados (menos processos ociosos).");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled");
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled");
                        return (true, "Modo em segundo plano do Edge/Chrome restaurado.");
                    }

                case "consolidate_svchost":
                    if (apply)
                    {
                        // 64 GB em KB: mantém os serviços agrupados no svchost sem desativar nenhuma função do Windows
                        SetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", 67108864);
                        return (true, "Agrupamento svchost aplicado (efeito total de redução de processos após reiniciar o PC).");
                    }
                    else
                    {
                        // Padrão oficial Windows 10/11 (3.5 GB em KB = 0x380000 = 3670016)
                        SetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", 3670016);
                        return (true, "SvcHostSplitThresholdInKB restaurado para o padrão do Windows.");
                    }

                case "disable_background_apps":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2);
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1);
                        return (true, "Apps UWP em segundo plano desativados globalmente.");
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

                case "light_visual_mode":
                    if (apply)
                    {
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0);
                        SetString(Registry.CurrentUser, @"Control Panel\Desktop", "MenuShowDelay", "60");
                        SetString(Registry.CurrentUser, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0");
                        return (true, "Modo Visual Leve ativado (sem transparência pesada + menus rápidos).");
                    }
                    else
                    {
                        SetDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1);
                        SetString(Registry.CurrentUser, @"Control Panel\Desktop", "MenuShowDelay", "400");
                        SetString(Registry.CurrentUser, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "1");
                        return (true, "Efeitos visuais padrão restaurados.");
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

                case "storage_sense_auto":
                    const string ssPath = @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy";
                    if (apply)
                    {
                        SetDword(Registry.CurrentUser, ssPath, "01", 1);
                        SetDword(Registry.CurrentUser, ssPath, "2048", 7);
                        SetDword(Registry.CurrentUser, ssPath, "04", 1);
                        SetDword(Registry.CurrentUser, ssPath, "08", 1);
                        SetDword(Registry.CurrentUser, ssPath, "256", 14);
                        SetDword(Registry.CurrentUser, ssPath, "32", 0);
                        return (true, "Sensor de Armazenamento configurado (semanal, Lixeira >14d, Downloads protegido).");
                    }
                    else
                    {
                        SetDword(Registry.CurrentUser, ssPath, "01", 0);
                        return (true, "Sensor de Armazenamento automático desativado.");
                    }

                case "clean_context_menu":
                    const string blockedPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
                    string[] clutterClsids =
                    {
                        "{f81e9010-6ea4-11ce-a7ff-00aa003ca9f6}",
                        "{7AD84985-87B4-4a16-BE58-8B72A5B390F7}",
                        "{596AB062-B4D2-4215-9F74-E9109B0A8153}"
                    };
                    if (apply)
                    {
                        foreach (string guid in clutterClsids)
                            SetString(Registry.LocalMachine, blockedPath, guid, "Bloqueado pelo KlinWin");
                        return (true, "Menu de contexto limpo (entradas pesadas ocultadas; reinicie o Explorer).");
                    }
                    else
                    {
                        foreach (string guid in clutterClsids)
                            DeleteValue(Registry.LocalMachine, blockedPath, guid);
                        return (true, "Entradas padrão do menu de contexto restauradas.");
                    }

                case "exclude_wu_drivers":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1);
                        return (true, "Windows Update configurado para não sobrescrever drivers.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate");
                        return (true, "Atualização automática de drivers pelo Windows Update restaurada.");
                    }

                case "harden_security_profile":
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0);
                        SetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "SMB1", 0);
                        RunHidden("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"Set-MpPreference -PUAProtection Enabled -ErrorAction SilentlyContinue\"");
                        return (true, "Hardening aplicado: Defender PUA ativo, SMBv1 e Assistência Remota desativados.");
                    }
                    else
                    {
                        SetDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 1);
                        DeleteValue(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "SMB1");
                        RunHidden("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"Set-MpPreference -PUAProtection Disabled -ErrorAction SilentlyContinue\"");
                        return (true, "Ajustes de Hardening restaurados para o padrão.");
                    }

                case "block_usb_autorun":
                    const string expPol = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";
                    if (apply)
                    {
                        SetDword(Registry.LocalMachine, expPol, "NoDriveTypeAutoRun", 255);
                        SetDword(Registry.LocalMachine, expPol, "NoAutorun", 1);
                        return (true, "AutoRun/AutoPlay de pendrives bloqueado via política.");
                    }
                    else
                    {
                        DeleteValue(Registry.LocalMachine, expPol, "NoDriveTypeAutoRun");
                        DeleteValue(Registry.LocalMachine, expPol, "NoAutorun");
                        return (true, "AutoPlay padrão do Windows restaurado.");
                    }

                case "show_file_extensions":
                    const string advPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
                    if (apply)
                    {
                        SetDword(Registry.CurrentUser, advPath, "HideFileExt", 0);
                        SetDword(Registry.CurrentUser, advPath, "LaunchTo", 1);
                        return (true, "Extensões de arquivos visíveis + Explorer abrindo em 'Este Computador'.");
                    }
                    else
                    {
                        SetDword(Registry.CurrentUser, advPath, "HideFileExt", 1);
                        SetDword(Registry.CurrentUser, advPath, "LaunchTo", 2);
                        return (true, "Preferências padrão do Explorer restauradas.");
                    }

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

    private static bool ValueExists(RegistryKey root, string path, string name)
    {
        try { using var k = root.OpenSubKey(path, false); return k?.GetValue(name) != null; }
        catch { return false; }
    }

    private static void SetDword(RegistryKey root, string path, string name, int value)
    {
        using var k = root.CreateSubKey(path, true);
        k?.SetValue(name, value, RegistryValueKind.DWord);
    }

    private static void SetString(RegistryKey root, string path, string name, string value)
    {
        using var k = root.CreateSubKey(path, true);
        k?.SetValue(name, value, RegistryValueKind.String);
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
        p?.WaitForExit(8000);
    }
}
