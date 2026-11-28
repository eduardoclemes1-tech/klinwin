# KlinWin 🛠️

<div align="center">

![License](https://img.shields.io/badge/license-MIT-green.svg)
![.NET 8](https://img.shields.io/badge/.NET_8-WPF_Native-512BD4?logo=dotnet&logoColor=white)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)
![Reversible](https://img.shields.io/badge/100%25_Original-Zero_Quebras-10B981)

**Kit portátil de manutenção, debloat seguro e políticas de grupo (`gpedit`) para Windows 10 e Windows 11, desenvolvido em C# + WPF (.NET 8) com vidro fosco Acrylic real — feito para técnicos deixarem o Windows leve, limpo e estável sem perder a originalidade.**

</div>

## ⬇️ Download para Windows (Portátil — ideal para pendrive)

- 👉 **[Baixar KlinWin.exe (1 clique, sem instalar nada)](https://github.com/eduardoclemes1-tech/klinwin/releases/latest/download/KlinWin.exe)**
- 📦 **[Baixar KlinWin-Windows.zip](https://github.com/eduardoclemes1-tech/klinwin/releases/latest/download/KlinWin-Windows.zip)**
- 📋 [Ver todas as versões (Releases)](https://github.com/eduardoclemes1-tech/klinwin/releases)

## ✨ O que o KlinWin faz (sem quebrar o Windows)

- **📦 1. Debloat Seguro de Apps Padrão (AppX):**
  - Escaneia em tempo real quais apps pré-instalados existem no PC (Clipchamp, Notícias/Bing, Clima, Solitaire, Copilot, Widgets, Cortana, Hub de Feedback, Office Hub, Teams pessoal, etc.) e remove de forma limpa (usuário atual + provisionado).
  - **Blindagem Nativa:** **Relógio, Câmera, Calculadora, Fotos, Microsoft Store, Paint, Bloco de Notas, Captura de Tela e Segurança do Windows** nunca são listados nem removidos por acidente.
- **🛡️ 2. Políticas de Grupo (`gpedit`) em 1 clique — funciona até no Windows 11 Home:**
  - **Windows Update sob Demanda (`AUOptions = 2` + `NoAutoRebootWithLoggedOnUsers = 1`):** mantém o Windows Update 100% funcionando quando o usuário clicar para atualizar, mas **impede downloads em segundo plano e reinicializações surpresas**.
  - Desativa **Apps em Segundo Plano**, **Widgets/WebView2**, **Copilot**, **Busca Web/Bing no Menu Iniciar**, **Apps Promocionais silenciosos (`ConsumerFeatures`)**, **Telemetria excessiva**, **Recall/IA**, **P2P do Update (`Delivery Optimization`)** e **Xbox Game DVR**.
  - Extras opcionais: **Menu de Contexto Clássico do Win 11** e **Desativar Hibernação** (libera 4–12 GB no SSD).
- **⚙️ 3. Serviços & Processos em Segundo Plano (Cirúrgico):**
  - Gerencia apenas serviços realmente ociosos (`DiagTrack`, `dmwappushservice`, `MapsBroker`, `WerSvc`, `RetailDemo`, `Fax`, `RemoteRegistry`, `WalletService`, `SysMain` opcional) e tarefas agendadas de telemetria — **nunca mexe em Áudio, Rede, Impressora, Windows Update ou Defender**.
- **🧰 4. Kit Técnico (Agilidade + Segurança no Cliente):**
  - **Indicadores Antes × Depois ao vivo:** contagem de processos ativos, uso de RAM e espaço livre em `C:\`.
  - **Ponto de Restauração em 1 clique** + botão **"Restaurar padrão do Windows"**.
  - **Perfis prontos (Padrão Técnico / PC Antigo)** + **Exportar e Importar Preset (`.json`)** para aplicar exatamente o mesmo padrão em todos os PCs atendidos.
  - **Limpeza pós-manutenção** + reparo nativo **DISM + SFC** + **Reiniciar Explorer** + **Auto-Update** pelo GitHub Releases.

<details>
<summary>🛠️ Para desenvolvedores (compilar localmente com .NET 8)</summary>

```powershell
git clone https://github.com/eduardoclemes1-tech/klinwin.git
cd klinwin
dotnet build KlinWinWpf/KlinWin.csproj
```

Para gerar `dist\KlinWin.exe`, execute `build_windows.bat`.

</details>

## 📄 Licença

Distribuído sob a licença **MIT**. Veja o arquivo [`LICENSE`](LICENSE) para mais detalhes.
