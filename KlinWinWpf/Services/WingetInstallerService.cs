using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using KlinWin.Models;

namespace KlinWin.Services;

/// <summary>
/// Instalador pós-formatação 100% opcional via Windows Package Manager (winget).
/// Instala apenas os pacotes que o técnico marcar explicitamente.
/// </summary>
public static class WingetInstallerService
{
    public static List<WingetAppItem> BuildCatalog()
    {
        return new List<WingetAppItem>
        {
            new() { PackageId = "Google.Chrome", DisplayName = "Google Chrome", Category = "Navegador", Description = "Navegador web mais usado por clientes" },
            new() { PackageId = "Mozilla.Firefox", DisplayName = "Mozilla Firefox", Category = "Navegador", Description = "Navegador leve com foco em privacidade" },
            new() { PackageId = "Brave.Brave", DisplayName = "Brave Browser", Category = "Navegador", Description = "Navegador rápido com bloqueador de anúncios nativo" },
            new() { PackageId = "7zip.7zip", DisplayName = "7-Zip", Category = "Utilitário", Description = "Compactador leve e gratuito (ZIP, RAR, 7z)" },
            new() { PackageId = "RARLab.WinRAR", DisplayName = "WinRAR", Category = "Utilitário", Description = "Compactador clássico muito pedido por clientes" },
            new() { PackageId = "VideoLAN.VLC", DisplayName = "VLC Media Player", Category = "Mídia", Description = "Reproduz praticamente qualquer formato de vídeo/áudio" },
            new() { PackageId = "Adobe.Acrobat.Reader.64-bit", DisplayName = "Adobe Acrobat Reader", Category = "Escritório", Description = "Leitor de PDF padrão (excelente para advogados/empresas)" },
            new() { PackageId = "TheDocumentFoundation.LibreOffice", DisplayName = "LibreOffice", Category = "Escritório", Description = "Suíte Office gratuita compatível com Word/Excel" },
            new() { PackageId = "AnyDesk.AnyDesk", DisplayName = "AnyDesk", Category = "Suporte", Description = "Acesso remoto rápido para atendimento técnico" },
            new() { PackageId = "Microsoft.VCRedist.2015+.x64", DisplayName = "Visual C++ 2015–2022 (x64)", Category = "Runtime", Description = "Dependência essencial para jogos e softwares Windows" },
            new() { PackageId = "Discord.Discord", DisplayName = "Discord", Category = "Gamer", Description = "Comunicação por voz e chat para jogos" },
            new() { PackageId = "Valve.Steam", DisplayName = "Steam", Category = "Gamer", Description = "Plataforma principal de jogos para PC" }
        };
    }

    public static (int Installed, int Failed) InstallSelected(List<WingetAppItem> items, Action<string>? onLog = null)
    {
        int ok = 0;
        int fail = 0;

        foreach (var app in items.Where(x => x.Selected))
        {
            onLog?.Invoke($"Instalando {app.DisplayName} ({app.PackageId}) via winget...");
            try
            {
                var psi = new ProcessStartInfo("winget.exe",
                    $"install --id {app.PackageId} -e --silent --accept-package-agreements --accept-source-agreements")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                if (p == null) { fail++; continue; }
                p.WaitForExit(300000);

                // 0 = instalado, -1978335189 (0x8A15002B) = já estava instalado atualizado
                if (p.ExitCode == 0 || p.ExitCode == -1978335189)
                {
                    ok++;
                    app.Selected = false;
                    onLog?.Invoke($"  ✓ {app.DisplayName} pronto.");
                }
                else
                {
                    fail++;
                    onLog?.Invoke($"  ! {app.DisplayName} retornou código {p.ExitCode}.");
                }
            }
            catch (Exception ex)
            {
                fail++;
                onLog?.Invoke($"  ! Erro ao chamar winget para {app.DisplayName}: {ex.Message}");
            }
        }

        return (ok, fail);
    }
}
