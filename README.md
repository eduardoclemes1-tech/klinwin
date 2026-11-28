# KlinWin 🛠️

<div align="center">

![License](https://img.shields.io/badge/license-MIT-green.svg)
![.NET 8](https://img.shields.io/badge/.NET_8-WPF_Native-512BD4?logo=dotnet&logoColor=white)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)
![Reversible](https://img.shields.io/badge/100%25_Opcional_%26_Revers%C3%ADvel-Zero_Quebras-10B981)

**Kit portátil de manutenção, perfis classificados por tipo de cliente, debloat seguro, políticas de grupo (`gpedit`) e instalador `winget` para Windows 10 e Windows 11 — 100% nativo em C# + WPF (.NET 8) com vidro fosco Acrylic real.**

</div>

## ⬇️ Download para Windows (Portátil — ideal para pendrive)

- 👉 **[Baixar KlinWin.exe (1 clique, sem instalar nada)](https://github.com/eduardoclemes1-tech/klinwin/releases/latest/download/KlinWin.exe)**
- 📦 **[Baixar KlinWin-Windows.zip](https://github.com/eduardoclemes1-tech/klinwin/releases/latest/download/KlinWin-Windows.zip)**
- 📋 [Ver todas as versões (Releases)](https://github.com/eduardoclemes1-tech/klinwin/releases)

## ✨ Perfis Classificados (100% opcionais e seguros)

Cada cliente tem uma necessidade — por isso o **KlinWin v1.1.0** classifica todas as otimizações por perfil (com botão **"Ver Itens"** para revisar cada switch antes de aplicar):

- **💼 Escritório / Jurídico / Empresas (Zero Risco):** feito para advogados (Certificado Digital A3 / Token USB / PJe), contadores e Excel/Office. Preserva intactos SmartCard (`SCardSvr`), busca do Outlook (`WSearch`), impressoras (`Spooler`), compartilhamento de rede, drivers e menu original — aplicando apenas Windows Update sob demanda (`AUOptions=2`), bloqueio de apps promocionais, Widgets/Copilot/Bing Off, Sensor de Armazenamento semanal (sem tocar em Downloads), extensões visíveis e bloqueio de AutoRun USB.
- **🎮 Gamer / Desempenho Máximo:** desativa Xbox Game DVR, Apps UWP em segundo plano, impede o Windows Update de sobrescrever drivers de vídeo, limpa entradas pesadas do menu de contexto e reduz serviços ociosos.
- **💻 PC Antigo (4–8 GB RAM / HD):** Modo Visual Leve (sem transparência pesada + menus rápidos), desativa `SysMain`, reduz processos de fundo e limpa temporários.
- **🛡️ Segurança & Privacidade (Hardening):** ativa bloqueio PUA no Windows Defender, fecha brechas legadas (SMBv1 e Assistência Remota), bloqueia AutoRun de pendrives, mostra extensões (previne `.pdf.exe`) e reduz telemetria/Recall.

## 🧰 Os 6 Módulos do KlinWin (`v1.2.0`)

1. **Perfis & Kit Técnico:** 4 perfis prontos + **Diagnóstico de Hardware** (CPU, GPU, RAM, saúde SMART do SSD e bateria) + Ponto de Restauração + **Backup de Drivers em 1 clique (`DISM /Export-Driver`)** + **Relatório de Manutenção HTML (Antes × Depois)** + Exportar/Importar Preset `.json` + Limpeza + **Limpar WinSxS** + **DISM + SFC** + Restaurar Padrão.
2. **Apps Padrão (Debloat Seguro):** remove apenas bloat real com **blindagem nativa fixa** que nunca toca em Relógio, Câmera, Calculadora, Fotos, Microsoft Store, Paint, Bloco de Notas, Captura de Tela e Segurança do Windows.
3. **Políticas (`gpedit` — Pro e Home):** **20 políticas oficiais** filtráveis por perfil, incluindo **Windows Update sob Demanda (`AUOptions=2`)**, **Desativar Edge/Chrome em Segundo Plano (Startup Boost Off)**, **Agrupamento de `svchost.exe`** (reduz 30–70 processos sem perder funções!), Sensor de Armazenamento semanal e Hardening seguro.
4. **Serviços & Tarefas:** apenas serviços realmente ociosos e tarefas de telemetria — nunca toca em SmartCard/Token A3, Impressora, Áudio, Rede, Windows Update ou Defender.
5. **Boot (Gerenciador de Inicialização):** lista programas do boot com ícones reais via `StartupApproved` nativo para desativar sem desinstalar.
6. **Essenciais (`winget`):** instalador pós-formatação 100% opcional (Chrome, Firefox, Brave, 7-Zip, WinRAR, VLC, Adobe Reader, LibreOffice, AnyDesk, Visual C++ Redist, Discord, Steam).

## 📄 Licença

Distribuído sob a licença **MIT**. Veja o arquivo [`LICENSE`](LICENSE) para mais detalhes.
