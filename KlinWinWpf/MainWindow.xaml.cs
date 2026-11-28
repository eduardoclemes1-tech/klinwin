using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using KlinWin.Models;
using KlinWin.Services;

namespace KlinWin;

public partial class MainWindow : Window
{
    private static readonly SolidColorBrush PrimaryTextBrush = CreateFrozenBrush(Color.FromRgb(244, 244, 248));
    private static readonly SolidColorBrush SecondaryTextBrush = CreateFrozenBrush(Color.FromRgb(208, 204, 224));
    private static readonly SolidColorBrush MutedTextBrush = CreateFrozenBrush(Color.FromRgb(146, 142, 170));
    private static readonly SolidColorBrush EmeraldBrush = CreateFrozenBrush(Color.FromRgb(52, 211, 153));
    private static readonly SolidColorBrush AmberBrush = CreateFrozenBrush(Color.FromRgb(251, 191, 36));
    private static readonly SolidColorBrush BadgeBgBrush = CreateFrozenBrush(Color.FromArgb(34, 255, 255, 255));

    private static SolidColorBrush CreateFrozenBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private FluentThemePalette _theme;
    private readonly DispatcherTimer _metricsTimer;

    private List<BloatAppItem> _apps = new();
    private List<PolicyItem> _policies = new();
    private List<ServiceItem> _services = new();

    private SystemSnapshot _initialSnapshot;
    private string _activeTab = "kit";
    private bool _isBusy;
    private UpdateInfo? _pendingUpdate;

    public MainWindow()
    {
        InitializeComponent();

        Icon = WindowsThemeService.CreateWindowIconSource();
        VersionText.Text = $"v{App.AppVersion}";

        _theme = WindowsThemeService.BuildPalette(WindowsThemeService.GetWindowsAccentColor());
        ApplyTheme();

        _initialSnapshot = SystemInfoService.CaptureSnapshot();
        OsVersionText.Text = _initialSnapshot.WindowsVersionLabel;
        UpdateMetricsUi(_initialSnapshot);

        _apps = AppDebloatService.BuildCatalog();
        _policies = GroupPolicyService.LoadPolicies();
        _services = ServiceTunerService.LoadServices();

        SourceInitialized += (_, _) => WindowsThemeService.SetAcrylicBlur(this);
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        Closed += (_, _) => SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;

        _metricsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _metricsTimer.Tick += (_, _) => UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
        _metricsTimer.Start();

        UpdateNavStyles();
        RenderPoliciesList();
        RenderServicesList();

        AppendLog($"KlinWin v{App.AppVersion} iniciado em {_initialSnapshot.WindowsVersionLabel} (Modo Administrador).");
        AppendLog($"Baseline: {_initialSnapshot.ProcessCount} processos ativos | RAM {_initialSnapshot.RamUsedGb:0.0}/{_initialSnapshot.RamTotalGb:0.0} GB.");

        _ = ScanAppsAsync();
        _ = CheckUpdatesAsync();
    }

    private void OnSystemPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
        {
            Dispatcher.Invoke(() =>
            {
                _theme = WindowsThemeService.BuildPalette(WindowsThemeService.GetWindowsAccentColor());
                ApplyTheme();
            });
        }
    }

    private void ApplyTheme()
    {
        var accentBrush = CreateFrozenBrush(_theme.Accent);
        var headerBrush = CreateFrozenBrush(_theme.HeaderBand);
        var bodyBrush = CreateFrozenBrush(_theme.BodyBand);
        var borderBrush = CreateFrozenBrush(_theme.PanelBorder);

        System.Windows.Application.Current.Resources["AccentBrush"] = accentBrush;

        RootBorder.BorderBrush = borderBrush;
        HeaderBand.Background = headerBrush;
        BodyBand.Background = bodyBrush;
        FooterBand.Background = headerBrush;

        UpdateNavStyles();
    }

    private void UpdateMetricsUi(SystemSnapshot snap)
    {
        int procDiff = snap.ProcessCount - _initialSnapshot.ProcessCount;
        if (procDiff < 0)
        {
            ProcessesMetricText.Text = $"{_initialSnapshot.ProcessCount} → {snap.ProcessCount} ({procDiff})";
            ProcessesMetricText.Foreground = EmeraldBrush;
        }
        else
        {
            ProcessesMetricText.Text = $"{snap.ProcessCount}";
            ProcessesMetricText.Foreground = PrimaryTextBrush;
        }

        RamMetricText.Text = $"{snap.RamUsedGb:0.0}/{snap.RamTotalGb:0.0} GB ({snap.RamUsedPercent}%)";
        DiskMetricText.Text = $"{snap.DiskFreeGb:0.0} GB";
    }

    private void AppendLog(string message)
    {
        Dispatcher.BeginInvoke(() =>
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
            if (LogTextBox.Text.Length > 0) LogTextBox.AppendText(Environment.NewLine);
            LogTextBox.AppendText(line);
            LogTextBox.ScrollToEnd();
            StatusText.Text = message;
        });
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _isBusy = busy;
        BusyBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ApplyBalancedPresetBtn.IsEnabled = !busy;
        ApplyOldPcPresetBtn.IsEnabled = !busy;
        RestoreWindowsBtn.IsEnabled = !busy;
        CreateRestorePointBtn.IsEnabled = !busy;
        PostCleanBtn.IsEnabled = !busy;
        RepairSystemBtn.IsEnabled = !busy;
        RemoveAppsBtn.IsEnabled = !busy;
        if (!string.IsNullOrEmpty(status)) StatusText.Text = status;
    }

    // ==================== NAVEGAÇÃO & JANELA ====================

    private void HeaderBand_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            try { DragMove(); } catch { }
        }
    }

    private void MinimizeBtn_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void NavTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tab)
        {
            _activeTab = tab;
            KitTabPanel.Visibility = tab == "kit" ? Visibility.Visible : Visibility.Collapsed;
            AppsTabPanel.Visibility = tab == "apps" ? Visibility.Visible : Visibility.Collapsed;
            PoliciesTabPanel.Visibility = tab == "policies" ? Visibility.Visible : Visibility.Collapsed;
            ServicesTabPanel.Visibility = tab == "services" ? Visibility.Visible : Visibility.Collapsed;
            UpdateNavStyles();
        }
    }

    private void UpdateNavStyles()
    {
        var tabs = new[] { TabKitBtn, TabAppsBtn, TabPoliciesBtn, TabServicesBtn };
        var activeBg = CreateFrozenBrush(_theme.Accent);

        foreach (var btn in tabs)
        {
            bool active = string.Equals(btn.Tag as string, _activeTab, StringComparison.OrdinalIgnoreCase);
            btn.Background = active ? activeBg : Brushes.Transparent;
            btn.Foreground = active ? PrimaryTextBrush : MutedTextBrush;
        }
    }

    // ==================== ABA 2: APPS PADRÃO (DEBLOAT SEGURO) ====================

    private async Task ScanAppsAsync()
    {
        AppsSummaryText.Text = "Escaneando apps pré-instalados...";
        await Task.Run(() => AppDebloatService.ScanInstalledApps(_apps));
        RenderAppsList();
    }

    private void RenderAppsList()
    {
        AppsListPanel.Children.Clear();
        int installedCount = _apps.Count(a => a.IsInstalled);
        int selectedCount = _apps.Count(a => a.IsInstalled && a.SelectedForRemoval);
        AppsSummaryText.Text = $"{installedCount} apps de bloat encontrados • {selectedCount} marcados para remover";

        var ordered = _apps.OrderByDescending(a => a.IsInstalled).ThenByDescending(a => a.RecommendedRemove).ThenBy(a => a.DisplayName);
        foreach (var app in ordered)
        {
            var card = new Border
            {
                Background = CreateFrozenBrush(_theme.CardBg),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(app.IsInstalled ? (byte)32 : (byte)14, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 0, 0, 5),
                Opacity = app.IsInstalled ? 1.0 : 0.45
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = app.DisplayName,
                Foreground = PrimaryTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            });
            titleRow.Children.Add(CreatePillBadge(app.Category.ToUpperInvariant(), SecondaryTextBrush));
            titleRow.Children.Add(CreatePillBadge(
                app.IsInstalled ? (app.RecommendedRemove ? "RECOMENDADO" : "OPCIONAL") : "NÃO INSTALADO",
                app.IsInstalled ? (app.RecommendedRemove ? AmberBrush : MutedTextBrush) : EmeraldBrush));

            textStack.Children.Add(titleRow);
            textStack.Children.Add(new TextBlock
            {
                Text = $"{app.Description}  ({app.PackagePattern})",
                Foreground = MutedTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10
            });
            Grid.SetColumn(textStack, 0);
            grid.Children.Add(textStack);

            var toggle = new CheckBox
            {
                Style = (Style)FindResource("CompactSwitchStyle"),
                IsChecked = app.SelectedForRemoval,
                IsEnabled = app.IsInstalled,
                VerticalAlignment = VerticalAlignment.Center
            };
            toggle.Click += (_, _) =>
            {
                app.SelectedForRemoval = toggle.IsChecked == true;
                int sel = _apps.Count(a => a.IsInstalled && a.SelectedForRemoval);
                AppsSummaryText.Text = $"{installedCount} apps de bloat encontrados • {sel} marcados para remover";
            };
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);

            card.Child = grid;
            AppsListPanel.Children.Add(card);
        }
    }

    private void SelectSafeBloatBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var app in _apps) app.SelectedForRemoval = app.IsInstalled && app.RecommendedRemove;
        RenderAppsList();
    }

    private void DeselectAllAppsBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var app in _apps) app.SelectedForRemoval = false;
        RenderAppsList();
    }

    private async void RescanAppsBtn_Click(object sender, RoutedEventArgs e) => await ScanAppsAsync();

    private async void RemoveAppsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        int count = _apps.Count(a => a.IsInstalled && a.SelectedForRemoval);
        if (count == 0)
        {
            AppendLog("Nenhum aplicativo marcado para remoção.");
            return;
        }

        SetBusy(true, $"Removendo {count} aplicativos...");
        try
        {
            var (removed, failed) = await Task.Run(() => AppDebloatService.RemoveSelectedApps(_apps, AppendLog));
            RenderAppsList();
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
            AppendLog($"Debloat concluído: {removed} removidos, {failed} falhas.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ==================== ABA 3: POLÍTICAS DE GRUPO (GPEDIT) ====================

    private void RenderPoliciesList()
    {
        PoliciesListPanel.Children.Clear();
        foreach (var policy in _policies)
        {
            var card = new Border
            {
                Background = CreateFrozenBrush(_theme.CardBg),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(policy.IsApplied ? (byte)80 : (byte)26, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(11, 8, 11, 8),
                Margin = new Thickness(0, 0, 0, 5)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = policy.Title,
                Foreground = PrimaryTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            });
            titleRow.Children.Add(CreatePillBadge(policy.GroupTag, policy.Id == "update_manual_only" ? EmeraldBrush : CreateFrozenBrush(_theme.AccentHover)));

            textStack.Children.Add(titleRow);
            textStack.Children.Add(new TextBlock
            {
                Text = policy.Description,
                Foreground = MutedTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10,
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetColumn(textStack, 0);
            grid.Children.Add(textStack);

            var toggle = new CheckBox
            {
                Style = (Style)FindResource("CompactSwitchStyle"),
                IsChecked = policy.IsApplied,
                VerticalAlignment = VerticalAlignment.Center
            };
            toggle.Click += (_, _) =>
            {
                bool apply = toggle.IsChecked == true;
                var (ok, msg) = GroupPolicyService.SetPolicy(policy.Id, apply);
                if (!ok) toggle.IsChecked = policy.IsApplied;
                else policy.IsApplied = apply;
                AppendLog(msg);
            };
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);

            card.Child = grid;
            PoliciesListPanel.Children.Add(card);
        }
    }

    private async void ApplyRecommendedPoliciesBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Aplicando políticas recomendadas...");
        try
        {
            await Task.Run(() =>
            {
                foreach (var p in _policies.Where(x => x.InBalancedPreset))
                {
                    var (ok, msg) = GroupPolicyService.SetPolicy(p.Id, apply: true);
                    if (ok) p.IsApplied = true;
                    AppendLog($"  ✓ {msg}");
                }
            });
            RenderPoliciesList();
            AppendLog("Todas as políticas recomendadas (incluindo Windows Update sob demanda) foram aplicadas!");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void RestorePoliciesBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Restaurando políticas...");
        try
        {
            await Task.Run(() => GroupPolicyService.RestoreAllPolicies(AppendLog));
            _policies = GroupPolicyService.LoadPolicies();
            RenderPoliciesList();
            AppendLog("Políticas restauradas para o padrão original do Windows.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ==================== ABA 4: SERVIÇOS & TAREFAS ====================

    private void RenderServicesList()
    {
        ServicesListPanel.Children.Clear();
        foreach (var svc in _services)
        {
            var card = new Border
            {
                Background = CreateFrozenBrush(_theme.CardBg),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 0, 0, 5),
                Opacity = svc.ExistsOnSystem ? 1.0 : 0.45
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = svc.DisplayName,
                Foreground = PrimaryTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            });
            titleRow.Children.Add(CreatePillBadge(svc.RiskTag, svc.RiskTag == "SEGURO" ? EmeraldBrush : AmberBrush));
            titleRow.Children.Add(CreatePillBadge(svc.CurrentState.ToUpperInvariant(), SecondaryTextBrush));

            textStack.Children.Add(titleRow);
            textStack.Children.Add(new TextBlock
            {
                Text = $"{svc.Description}  ({svc.ServiceName})",
                Foreground = MutedTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10
            });
            Grid.SetColumn(textStack, 0);
            grid.Children.Add(textStack);

            // Switch LIGADO = serviço DESATIVADO (otimizado)
            var toggle = new CheckBox
            {
                Style = (Style)FindResource("CompactSwitchStyle"),
                IsChecked = svc.IsDisabled,
                IsEnabled = svc.ExistsOnSystem,
                ToolTip = "Ativado = serviço desabilitado para economizar recursos",
                VerticalAlignment = VerticalAlignment.Center
            };
            toggle.Click += (_, _) =>
            {
                bool wantDisable = toggle.IsChecked == true;
                var (ok, msg) = ServiceTunerService.SetServiceDisabled(svc, wantDisable);
                if (!ok) toggle.IsChecked = svc.IsDisabled;
                AppendLog(msg);
                RenderServicesList();
                UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
            };
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);

            card.Child = grid;
            ServicesListPanel.Children.Add(card);
        }
    }

    private async void DisableSafeServicesBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Desativando serviços ociosos seguros...");
        try
        {
            await Task.Run(() =>
            {
                foreach (var svc in _services.Where(s => s.ExistsOnSystem && s.DisableInBalanced))
                {
                    var (_, msg) = ServiceTunerService.SetServiceDisabled(svc, disable: true);
                    AppendLog($"  ✓ {msg}");
                }
            });
            RenderServicesList();
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void DisableTelemetryTasksBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Desativando tarefas de telemetria...");
        try
        {
            await Task.Run(() => ServiceTunerService.SetTelemetryTasksEnabled(enable: false, AppendLog));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void RestoreServicesBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Restaurando serviços...");
        try
        {
            await Task.Run(() => ServiceTunerService.RestoreAllServices(_services, AppendLog));
            RenderServicesList();
            AppendLog("Serviços e tarefas restaurados ao padrão do Windows.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ==================== ABA 1: KIT TÉCNICO & PRESETS ====================

    private async void ApplyBalancedPresetBtn_Click(object sender, RoutedEventArgs e)
        => await ApplyBuiltInPresetAsync(oldPcMode: false);

    private async void ApplyOldPcPresetBtn_Click(object sender, RoutedEventArgs e)
        => await ApplyBuiltInPresetAsync(oldPcMode: true);

    private async Task ApplyBuiltInPresetAsync(bool oldPcMode)
    {
        if (_isBusy) return;
        string label = oldPcMode ? "PC Antigo (Máxima Leveza)" : "Padrão Técnico (Equilibrado)";
        SetBusy(true, $"Aplicando perfil {label}...");
        AppendLog($"=== Iniciando perfil: {label} ===");

        try
        {
            await Task.Run(() =>
            {
                // 1. Políticas
                foreach (var p in _policies)
                {
                    bool shouldApply = oldPcMode ? p.InOldPcPreset : p.InBalancedPreset;
                    if (shouldApply)
                    {
                        var (ok, msg) = GroupPolicyService.SetPolicy(p.Id, apply: true);
                        if (ok) p.IsApplied = true;
                        AppendLog($"  ✓ {msg}");
                    }
                }

                // 2. Serviços seguros
                foreach (var svc in _services.Where(s => s.ExistsOnSystem && (oldPcMode ? s.DisableInOldPc : s.DisableInBalanced)))
                {
                    var (_, msg) = ServiceTunerService.SetServiceDisabled(svc, disable: true);
                    AppendLog($"  ✓ {msg}");
                }

                // 3. Tarefas de telemetria
                ServiceTunerService.SetTelemetryTasksEnabled(enable: false, AppendLog);

                // 4. Debloat seguro
                foreach (var app in _apps) app.SelectedForRemoval = app.IsInstalled && app.RecommendedRemove;
                AppDebloatService.RemoveSelectedApps(_apps, AppendLog);

                // 5. Limpeza pós-manutenção
                MaintenanceKitService.RunPostMaintenanceClean(AppendLog);
            });

            RenderAppsList();
            RenderPoliciesList();
            RenderServicesList();
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
            AppendLog($"=== Perfil {label} concluído! (Recomendado reiniciar o Explorer ou o PC) ===");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void RestoreWindowsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Restaurando padrão original do Windows...");
        AppendLog("=== Restaurando todas as políticas e serviços ===");
        try
        {
            await Task.Run(() =>
            {
                GroupPolicyService.RestoreAllPolicies(AppendLog);
                ServiceTunerService.RestoreAllServices(_services, AppendLog);
            });
            _policies = GroupPolicyService.LoadPolicies();
            RenderPoliciesList();
            RenderServicesList();
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
            AppendLog("Sistema restaurado para o padrão original do Windows.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void CreateRestorePointBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Criando Ponto de Restauração...");
        AppendLog("Criando Ponto de Restauração nativo do Windows...");
        try
        {
            var (_, msg) = await Task.Run(() => MaintenanceKitService.CreateRestorePoint($"KlinWin {DateTime.Now:dd-MM-yyyy HH-mm}"));
            AppendLog(msg);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ExportPresetBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Salvar Preset Técnico do KlinWin",
            Filter = "Preset KlinWin (*.json)|*.json",
            FileName = "meu-padrao-klinwin.json"
        };
        if (dlg.ShowDialog() != true) return;

        var preset = new TechnicianPreset
        {
            Name = "Meu Padrão Técnico",
            RemoveAppPatterns = _apps.Where(a => a.SelectedForRemoval).Select(a => a.PackagePattern).ToList(),
            EnabledPolicies = _policies.Where(p => p.IsApplied).Select(p => p.Id).ToList(),
            DisabledServices = _services.Where(s => s.IsDisabled).Select(s => s.ServiceName).ToList(),
            DisableTelemetryTasks = true
        };
        MaintenanceKitService.ExportPreset(dlg.FileName, preset);
        AppendLog($"Preset salvo em: {dlg.FileName}");
    }

    private async void ImportPresetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        var dlg = new OpenFileDialog
        {
            Title = "Importar e Aplicar Preset Técnico",
            Filter = "Preset KlinWin (*.json)|*.json"
        };
        if (dlg.ShowDialog() != true) return;

        var preset = MaintenanceKitService.ImportPreset(dlg.FileName);
        if (preset == null)
        {
            AppendLog("Arquivo de preset inválido.");
            return;
        }

        SetBusy(true, $"Aplicando preset '{preset.Name}'...");
        AppendLog($"=== Aplicando preset importado: {preset.Name} ===");
        try
        {
            await Task.Run(() =>
            {
                foreach (string polId in preset.EnabledPolicies)
                {
                    var (ok, msg) = GroupPolicyService.SetPolicy(polId, apply: true);
                    var found = _policies.FirstOrDefault(p => p.Id == polId);
                    if (ok && found != null) found.IsApplied = true;
                    AppendLog($"  ✓ {msg}");
                }

                foreach (string svcName in preset.DisabledServices)
                {
                    var svc = _services.FirstOrDefault(s => s.ServiceName.Equals(svcName, StringComparison.OrdinalIgnoreCase));
                    if (svc != null && svc.ExistsOnSystem)
                    {
                        var (_, msg) = ServiceTunerService.SetServiceDisabled(svc, disable: true);
                        AppendLog($"  ✓ {msg}");
                    }
                }

                if (preset.DisableTelemetryTasks)
                    ServiceTunerService.SetTelemetryTasksEnabled(enable: false, AppendLog);

                var patSet = new HashSet<string>(preset.RemoveAppPatterns, StringComparer.OrdinalIgnoreCase);
                foreach (var app in _apps) app.SelectedForRemoval = app.IsInstalled && patSet.Contains(app.PackagePattern);
                AppDebloatService.RemoveSelectedApps(_apps, AppendLog);
            });

            RenderAppsList();
            RenderPoliciesList();
            RenderServicesList();
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
            AppendLog("=== Preset importado aplicado com sucesso! ===");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void PostCleanBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Executando limpeza pós-manutenção...");
        try
        {
            await Task.Run(() => MaintenanceKitService.RunPostMaintenanceClean(AppendLog));
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void RepairSystemBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Executando DISM + SFC (aguarde)...");
        try
        {
            await Task.Run(() => MaintenanceKitService.RunSystemIntegrityRepair(AppendLog));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void RestartExplorerBtn_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("Reiniciando Windows Explorer para aplicar ajustes visuais...");
        MaintenanceKitService.RestartExplorer();
        AppendLog("  ✓ Explorer reiniciado.");
    }

    // ==================== AUTO-UPDATE & HELPERS ====================

    private async Task CheckUpdatesAsync()
    {
        var info = await UpdateService.CheckForUpdateAsync();
        if (info != null)
        {
            _pendingUpdate = info;
            UpdateBannerText.Text = $"Nova versão KlinWin v{info.Version} disponível!";
            UpdateBanner.Visibility = Visibility.Visible;
        }
    }

    private async void UpdateNowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate == null) return;
        UpdateNowBtn.IsEnabled = false;
        UpdateBannerText.Text = "Baixando atualização...";
        try
        {
            bool applied = await UpdateService.DownloadAndApplyAsync(
                _pendingUpdate,
                pct => Dispatcher.BeginInvoke(() => UpdateBannerText.Text = $"Baixando v{_pendingUpdate.Version}... {pct}%"));
            if (applied) Close();
        }
        catch
        {
            UpdateBannerText.Text = "Falha ao baixar atualização.";
            UpdateNowBtn.IsEnabled = true;
        }
    }

    private static Border CreatePillBadge(string text, Brush fg)
    {
        return new Border
        {
            Background = BadgeBgBrush,
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(5, 1, 5, 1),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                Foreground = fg,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 8.5,
                FontWeight = FontWeights.SemiBold
            }
        };
    }
}
