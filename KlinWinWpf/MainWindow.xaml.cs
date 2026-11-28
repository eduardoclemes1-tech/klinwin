using System;
using System.Collections.Generic;
using System.Diagnostics;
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
using Forms = System.Windows.Forms;

namespace KlinWin;

public partial class MainWindow : Window
{
    private static readonly SolidColorBrush PrimaryTextBrush = CreateFrozenBrush(Color.FromRgb(244, 244, 248));
    private static readonly SolidColorBrush SecondaryTextBrush = CreateFrozenBrush(Color.FromRgb(208, 204, 224));
    private static readonly SolidColorBrush MutedTextBrush = CreateFrozenBrush(Color.FromRgb(146, 142, 170));
    private static readonly SolidColorBrush EmeraldBrush = CreateFrozenBrush(Color.FromRgb(52, 211, 153));
    private static readonly SolidColorBrush SkyBrush = CreateFrozenBrush(Color.FromRgb(125, 211, 252));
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
    private List<StartupEntry> _startupEntries = new();
    private List<WingetAppItem> _wingetApps = new();

    private SystemSnapshot _initialSnapshot;
    private HardwareSummary _hardwareSummary = new();
    private string _activeTab = "kit";
    private string _policyFilter = "all";
    private string _lastAppliedProfileLabel = "Personalizado";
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
        _wingetApps = WingetInstallerService.BuildCatalog();

        SourceInitialized += (_, _) => WindowsThemeService.SetAcrylicBlur(this);
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        Closed += (_, _) => SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;

        _metricsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _metricsTimer.Tick += (_, _) => UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
        _metricsTimer.Start();

        UpdateNavStyles();
        UpdatePolicyFilterButtons();
        RenderPoliciesList();
        RenderServicesList();
        RefreshStartupList();
        RenderWingetList();

        AppendLog($"KlinWin v{App.AppVersion} iniciado em {_initialSnapshot.WindowsVersionLabel} (Modo Administrador).");
        AppendLog($"Baseline: {_initialSnapshot.ProcessCount} processos | RAM {_initialSnapshot.RamUsedGb:0.0}/{_initialSnapshot.RamTotalGb:0.0} GB | Disco C: {_initialSnapshot.DiskFreeGb:0.0} GB livres.");

        _ = ScanAppsAsync();
        _ = LoadHardwareSummaryAsync();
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
        UpdatePolicyFilterButtons();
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
        ApplyOfficeBtn.IsEnabled = !busy;
        ApplyGamerBtn.IsEnabled = !busy;
        ApplyOldPcBtn.IsEnabled = !busy;
        ApplySecurityBtn.IsEnabled = !busy;
        RestoreWindowsBtn.IsEnabled = !busy;
        CreateRestorePointBtn.IsEnabled = !busy;
        BackupDriversBtn.IsEnabled = !busy;
        GenerateReportBtn.IsEnabled = !busy;
        PostCleanBtn.IsEnabled = !busy;
        WinSxSCleanBtn.IsEnabled = !busy;
        RepairSystemBtn.IsEnabled = !busy;
        RemoveAppsBtn.IsEnabled = !busy;
        InstallWingetBtn.IsEnabled = !busy;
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
        if (sender is Button btn && btn.Tag is string tab) SwitchTab(tab);
    }

    private void SwitchTab(string tab)
    {
        _activeTab = tab;
        KitTabPanel.Visibility = tab == "kit" ? Visibility.Visible : Visibility.Collapsed;
        AppsTabPanel.Visibility = tab == "apps" ? Visibility.Visible : Visibility.Collapsed;
        PoliciesTabPanel.Visibility = tab == "policies" ? Visibility.Visible : Visibility.Collapsed;
        ServicesTabPanel.Visibility = tab == "services" ? Visibility.Visible : Visibility.Collapsed;
        BootTabPanel.Visibility = tab == "boot" ? Visibility.Visible : Visibility.Collapsed;
        WingetTabPanel.Visibility = tab == "winget" ? Visibility.Visible : Visibility.Collapsed;
        UpdateNavStyles();
    }

    private void UpdateNavStyles()
    {
        var tabs = new[] { TabKitBtn, TabAppsBtn, TabPoliciesBtn, TabServicesBtn, TabBootBtn, TabWingetBtn };
        var activeBg = CreateFrozenBrush(_theme.Accent);

        foreach (var btn in tabs)
        {
            bool active = string.Equals(btn.Tag as string, _activeTab, StringComparison.OrdinalIgnoreCase);
            btn.Background = active ? activeBg : Brushes.Transparent;
            btn.Foreground = active ? PrimaryTextBrush : MutedTextBrush;
        }
    }

    // ==================== ABA 1: 4 PERFIS CLASSIFICADOS ====================

    private void PreviewOfficeProfileBtn_Click(object sender, RoutedEventArgs e) => PreviewProfile("office", "Escritório / Jurídico");
    private void PreviewGamerProfileBtn_Click(object sender, RoutedEventArgs e) => PreviewProfile("gamer", "Gamer / Desempenho");
    private void PreviewOldPcProfileBtn_Click(object sender, RoutedEventArgs e) => PreviewProfile("oldpc", "PC Antigo");
    private void PreviewSecurityProfileBtn_Click(object sender, RoutedEventArgs e) => PreviewProfile("security", "Segurança & Privacidade");

    private void PreviewProfile(string filterTag, string label)
    {
        _policyFilter = filterTag;
        UpdatePolicyFilterButtons();
        RenderPoliciesList();
        SwitchTab("policies");
        AppendLog($"Visualizando políticas classificadas para: {label} (você pode ativar ou desativar item por item).");
    }

    private async void ApplyOfficeProfileBtn_Click(object sender, RoutedEventArgs e)
        => await ApplyClassifiedProfileAsync(ClientProfileKind.OfficeBusiness, "Escritório / Jurídico / Empresas", removeApps: true, runClean: true);

    private async void ApplyGamerProfileBtn_Click(object sender, RoutedEventArgs e)
        => await ApplyClassifiedProfileAsync(ClientProfileKind.GamerPerformance, "Gamer / Desempenho Máximo", removeApps: true, runClean: true);

    private async void ApplyOldPcProfileBtn_Click(object sender, RoutedEventArgs e)
        => await ApplyClassifiedProfileAsync(ClientProfileKind.OldPcLight, "PC Antigo (4–8 GB RAM)", removeApps: true, runClean: true);

    private async void ApplySecurityProfileBtn_Click(object sender, RoutedEventArgs e)
        => await ApplyClassifiedProfileAsync(ClientProfileKind.SecurityHardening, "Segurança & Privacidade", removeApps: false, runClean: false);

    private async Task ApplyClassifiedProfileAsync(ClientProfileKind kind, string label, bool removeApps, bool runClean)
    {
        if (_isBusy) return;

        int polCount = _policies.Count(p => p.MatchesProfile(kind));
        int svcCount = _services.Count(s => s.ExistsOnSystem && s.MatchesProfile(kind));
        string extra = removeApps ? " + remoção de bloat seguro (preservando Relógio/Câmera/Calc/Loja)" : " (sem desinstalar apps)";

        var confirm = System.Windows.MessageBox.Show(
            $"Aplicar o perfil '{label}'?\n\n" +
            $"• {polCount} políticas reversíveis do Windows (gpedit)\n" +
            $"• {svcCount} serviços ociosos seguros{extra}\n\n" +
            $"Garantia: SmartCard/Token A3, Office, Impressora, Rede, Áudio e Windows Update manual permanecem 100% intactos.",
            "Confirmar Perfil — KlinWin",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        _lastAppliedProfileLabel = label;
        SetBusy(true, $"Aplicando perfil {label}...");
        AppendLog($"=== Iniciando perfil: {label} ===");

        try
        {
            await Task.Run(() =>
            {
                foreach (var p in _policies.Where(x => x.MatchesProfile(kind)))
                {
                    var (ok, msg) = GroupPolicyService.SetPolicy(p.Id, apply: true);
                    if (ok) p.IsApplied = true;
                    AppendLog($"  ✓ {msg}");
                }

                foreach (var svc in _services.Where(s => s.ExistsOnSystem && s.MatchesProfile(kind)))
                {
                    var (_, msg) = ServiceTunerService.SetServiceDisabled(svc, disable: true);
                    AppendLog($"  ✓ {msg}");
                }

                ServiceTunerService.SetTelemetryTasksEnabled(enable: false, AppendLog);

                if (removeApps)
                {
                    foreach (var app in _apps) app.SelectedForRemoval = app.IsInstalled && app.RecommendedRemove;
                    AppDebloatService.RemoveSelectedApps(_apps, AppendLog);
                }

                if (runClean)
                {
                    MaintenanceKitService.RunPostMaintenanceClean(AppendLog);
                }
            });

            RenderAppsList();
            RenderPoliciesList();
            RenderServicesList();
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
            AppendLog($"=== Perfil '{label}' concluído com segurança! ===");
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ==================== ABA 2: APPS PADRÃO ====================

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
        AppsSummaryText.Text = $"{installedCount} apps opcionais encontrados • {selectedCount} marcados";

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
                app.IsInstalled ? (app.RecommendedRemove ? "BLOAT SEGURO" : "OPCIONAL") : "NÃO INSTALADO",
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
                AppsSummaryText.Text = $"{installedCount} apps opcionais encontrados • {sel} marcados";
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
        if (count == 0) { AppendLog("Nenhum aplicativo marcado para remoção."); return; }

        SetBusy(true, $"Removendo {count} aplicativos...");
        try
        {
            var (removed, failed) = await Task.Run(() => AppDebloatService.RemoveSelectedApps(_apps, AppendLog));
            RenderAppsList();
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
            AppendLog($"Debloat concluído: {removed} removidos, {failed} falhas.");
        }
        finally { SetBusy(false); }
    }

    // ==================== ABA 3: POLÍTICAS CLASSIFICADAS ====================

    private void PolicyFilterBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag)
        {
            _policyFilter = tag;
            UpdatePolicyFilterButtons();
            RenderPoliciesList();
        }
    }

    private void UpdatePolicyFilterButtons()
    {
        var btns = new[] { FilterAllPolBtn, FilterOfficePolBtn, FilterGamerPolBtn, FilterOldPcPolBtn, FilterSecPolBtn };
        var activeBg = CreateFrozenBrush(_theme.Accent);
        var inactiveBg = CreateFrozenBrush(Color.FromArgb(34, 255, 255, 255));
        foreach (var b in btns)
        {
            bool active = string.Equals(b.Tag as string, _policyFilter, StringComparison.OrdinalIgnoreCase);
            b.Background = active ? activeBg : inactiveBg;
        }
    }

    private void RenderPoliciesList()
    {
        PoliciesListPanel.Children.Clear();
        IEnumerable<PolicyItem> filtered = _policyFilter switch
        {
            "office" => _policies.Where(p => p.InOfficeProfile),
            "gamer" => _policies.Where(p => p.InGamerProfile),
            "oldpc" => _policies.Where(p => p.InOldPcProfile),
            "security" => _policies.Where(p => p.InSecurityProfile),
            _ => _policies
        };

        foreach (var policy in filtered)
        {
            var card = new Border
            {
                Background = CreateFrozenBrush(_theme.CardBg),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(policy.IsApplied ? (byte)85 : (byte)26, 255, 255, 255)),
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

            Brush tagBrush = policy.GroupTag switch
            {
                "UPDATE" => EmeraldBrush,
                "SEGURANÇA" => SkyBrush,
                "PC ANTIGO" or "OPCIONAL" => AmberBrush,
                _ => CreateFrozenBrush(_theme.AccentHover)
            };
            titleRow.Children.Add(CreatePillBadge(policy.GroupTag, tagBrush));

            textStack.Children.Add(titleRow);
            textStack.Children.Add(new TextBlock
            {
                Text = policy.Description,
                Foreground = MutedTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10,
                TextWrapping = TextWrapping.Wrap
            });
            textStack.Children.Add(new TextBlock
            {
                Text = $"Perfis: {policy.ProfileTags}",
                Foreground = SecondaryTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.2,
                Opacity = 0.78,
                Margin = new Thickness(0, 2, 0, 0)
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

    private async void RestorePoliciesBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Restaurando políticas...");
        try
        {
            await Task.Run(() => GroupPolicyService.RestoreAllPolicies(AppendLog));
            _policies = GroupPolicyService.LoadPolicies();
            RenderPoliciesList();
            AppendLog("Todas as políticas foram restauradas para o padrão original do Windows.");
        }
        finally { SetBusy(false); }
    }

    // ==================== ABA 4: SERVIÇOS ====================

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

            var toggle = new CheckBox
            {
                Style = (Style)FindResource("CompactSwitchStyle"),
                IsChecked = svc.IsDisabled,
                IsEnabled = svc.ExistsOnSystem,
                ToolTip = "Ligado = serviço desativado para economizar processos",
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

    private async void DisableTelemetryTasksBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Desativando tarefas de telemetria...");
        try { await Task.Run(() => ServiceTunerService.SetTelemetryTasksEnabled(enable: false, AppendLog)); }
        finally { SetBusy(false); }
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
        finally { SetBusy(false); }
    }

    // ==================== ABA 5: GERENCIADOR DE BOOT ====================

    private void RefreshBootBtn_Click(object sender, RoutedEventArgs e) => RefreshStartupList();

    private void RefreshStartupList()
    {
        _startupEntries = StartupManagerService.LoadStartupEntries();
        StartupListPanel.Children.Clear();
        int activeCount = _startupEntries.Count(x => x.IsEnabled);
        BootSummaryText.Text = $"{_startupEntries.Count} programas no boot • {activeCount} ativos (desative para reduzir processos ao ligar)";

        foreach (var entry in _startupEntries)
        {
            var card = new Border
            {
                Background = CreateFrozenBrush(_theme.CardBg),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 0, 0, 5)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var exeIcon = IconService.GetExeIcon(entry.ExePath);
            if (exeIcon != null)
            {
                var img = new Image { Source = exeIcon, Width = 18, Height = 18, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(img, 0);
                grid.Children.Add(img);
            }
            else
            {
                var glyph = new TextBlock
                {
                    Text = "\uE756",
                    FontFamily = new FontFamily("Segoe MDL2 Assets"),
                    FontSize = 14,
                    Foreground = MutedTextBrush,
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(glyph, 0);
                grid.Children.Add(glyph);
            }

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = entry.Name,
                Foreground = entry.IsEnabled ? PrimaryTextBrush : MutedTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            });
            titleRow.Children.Add(CreatePillBadge(entry.RegistryScope, entry.RegistryScope == "HKLM" ? AmberBrush : SkyBrush));
            textStack.Children.Add(titleRow);
            textStack.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(entry.ExePath) ? entry.Command : entry.ExePath,
                Foreground = MutedTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.8,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(textStack, 1);
            grid.Children.Add(textStack);

            var toggle = new CheckBox
            {
                Style = (Style)FindResource("CompactSwitchStyle"),
                IsChecked = entry.IsEnabled,
                ToolTip = "Desligue para impedir o app de abrir junto com o Windows",
                VerticalAlignment = VerticalAlignment.Center
            };
            toggle.Click += (_, _) =>
            {
                bool wantEnable = toggle.IsChecked == true;
                var (ok, msg) = StartupManagerService.SetEntryEnabled(entry, wantEnable);
                if (!ok) toggle.IsChecked = entry.IsEnabled;
                AppendLog(msg);
                int act = _startupEntries.Count(x => x.IsEnabled);
                BootSummaryText.Text = $"{_startupEntries.Count} programas no boot • {act} ativos (desative para reduzir processos ao ligar)";
            };
            Grid.SetColumn(toggle, 2);
            grid.Children.Add(toggle);

            card.Child = grid;
            StartupListPanel.Children.Add(card);
        }
    }

    private async Task LoadHardwareSummaryAsync()
    {
        var hw = await Task.Run(HardwareDiagService.CollectSummary);
        _hardwareSummary = hw;
        HardwareSummaryText.Text = $"🖥️ {hw.CpuName}  •  {hw.RamSpec}  •  {hw.GpuName}  •  {hw.DiskHealth}";
        HardwareSummaryText.ToolTip =
            $"CPU: {hw.CpuName}\nGPU: {hw.GpuName}\nRAM: {hw.RamSpec}\nPlaca-mãe: {hw.Motherboard}\nDisco: {hw.DiskHealth}\nBateria: {hw.BatteryInfo}";
    }

    private async void BackupDriversBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        using var dlg = new Forms.FolderBrowserDialog
        {
            Description = "Escolha a pasta (ex.: no pendrive) para salvar o backup de drivers do PC",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog() != Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath)) return;

        string dest = System.IO.Path.Combine(dlg.SelectedPath, $"Drivers-{Environment.MachineName}-{DateTime.Now:yyyyMMdd}");
        SetBusy(true, "Exportando drivers instalados via DISM...");
        try
        {
            await Task.Run(() => MaintenanceKitService.ExportInstalledDrivers(dest, AppendLog));
        }
        finally { SetBusy(false); }
    }

    // ==================== ABA 6: ESSENCIAIS (WINGET) ====================

    private void RenderWingetList()
    {
        WingetListPanel.Children.Clear();
        int sel = _wingetApps.Count(x => x.Selected);
        WingetSummaryText.Text = sel > 0
            ? $"{sel} programa(s) marcado(s) para instalar via winget"
            : "Instalador opcional via winget — marque apenas o que o cliente precisa";

        foreach (var app in _wingetApps)
        {
            var card = new Border
            {
                Background = CreateFrozenBrush(_theme.CardBg),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(app.Selected ? (byte)80 : (byte)24, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 0, 0, 5)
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
            titleRow.Children.Add(CreatePillBadge(app.Category.ToUpperInvariant(), SkyBrush));
            textStack.Children.Add(titleRow);
            textStack.Children.Add(new TextBlock
            {
                Text = $"{app.Description}  ({app.PackageId})",
                Foreground = MutedTextBrush,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10
            });
            Grid.SetColumn(textStack, 0);
            grid.Children.Add(textStack);

            var toggle = new CheckBox
            {
                Style = (Style)FindResource("CompactSwitchStyle"),
                IsChecked = app.Selected,
                VerticalAlignment = VerticalAlignment.Center
            };
            toggle.Click += (_, _) =>
            {
                app.Selected = toggle.IsChecked == true;
                RenderWingetList();
            };
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);

            card.Child = grid;
            WingetListPanel.Children.Add(card);
        }
    }

    private void SelectWingetOfficeBtn_Click(object sender, RoutedEventArgs e)
    {
        var officeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Google.Chrome", "7zip.7zip", "Adobe.Acrobat.Reader.64-bit", "AnyDesk.AnyDesk"
        };
        foreach (var app in _wingetApps) app.Selected = officeIds.Contains(app.PackageId);
        RenderWingetList();
    }

    private void SelectWingetGamerBtn_Click(object sender, RoutedEventArgs e)
    {
        var gamerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Brave.Brave", "7zip.7zip", "Microsoft.VCRedist.2015+.x64", "Discord.Discord", "Valve.Steam"
        };
        foreach (var app in _wingetApps) app.Selected = gamerIds.Contains(app.PackageId);
        RenderWingetList();
    }

    private void ClearWingetBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var app in _wingetApps) app.Selected = false;
        RenderWingetList();
    }

    private async void InstallWingetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        int count = _wingetApps.Count(x => x.Selected);
        if (count == 0) { AppendLog("Marque ao menos um programa para instalar via winget."); return; }

        SetBusy(true, $"Instalando {count} programa(s) via winget...");
        try
        {
            var (ok, fail) = await Task.Run(() => WingetInstallerService.InstallSelected(_wingetApps, AppendLog));
            RenderWingetList();
            AppendLog($"Instalação concluída: {ok} prontos, {fail} falhas.");
        }
        finally { SetBusy(false); }
    }

    // ==================== FERRAMENTAS DE BANCADA & RELATÓRIO ====================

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
        finally { SetBusy(false); }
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
        finally { SetBusy(false); }
    }

    private void GenerateReportBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Salvar Relatório de Manutenção (HTML)",
            Filter = "Relatório HTML (*.html)|*.html",
            FileName = $"Relatorio-KlinWin-{DateTime.Now:yyyy-MM-dd-HHmm}.html"
        };
        if (dlg.ShowDialog() != true) return;

        var after = SystemInfoService.CaptureSnapshot();
        MaintenanceKitService.GenerateHtmlReport(
            dlg.FileName,
            _initialSnapshot,
            after,
            _hardwareSummary,
            _lastAppliedProfileLabel,
            _policies.Where(p => p.IsApplied).Select(p => p.Title),
            _services.Where(s => s.IsDisabled).Select(s => $"{s.DisplayName} ({s.ServiceName})"),
            LogTextBox.Text);

        AppendLog($"Relatório técnico gerado: {dlg.FileName}");
        try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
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
            Name = _lastAppliedProfileLabel,
            RemoveAppPatterns = _apps.Where(a => a.SelectedForRemoval).Select(a => a.PackagePattern).ToList(),
            EnabledPolicies = _policies.Where(p => p.IsApplied).Select(p => p.Id).ToList(),
            DisabledServices = _services.Where(s => s.IsDisabled).Select(s => s.ServiceName).ToList(),
            WingetPackageIds = _wingetApps.Where(w => w.Selected).Select(w => w.PackageId).ToList(),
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
        if (preset == null) { AppendLog("Arquivo de preset inválido."); return; }

        _lastAppliedProfileLabel = preset.Name;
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

                if (preset.RemoveAppPatterns.Count > 0)
                {
                    var patSet = new HashSet<string>(preset.RemoveAppPatterns, StringComparer.OrdinalIgnoreCase);
                    foreach (var app in _apps) app.SelectedForRemoval = app.IsInstalled && patSet.Contains(app.PackagePattern);
                    AppDebloatService.RemoveSelectedApps(_apps, AppendLog);
                }

                if (preset.WingetPackageIds != null && preset.WingetPackageIds.Count > 0)
                {
                    var idSet = new HashSet<string>(preset.WingetPackageIds, StringComparer.OrdinalIgnoreCase);
                    foreach (var w in _wingetApps) w.Selected = idSet.Contains(w.PackageId);
                    WingetInstallerService.InstallSelected(_wingetApps, AppendLog);
                }
            });

            RenderAppsList();
            RenderPoliciesList();
            RenderServicesList();
            RenderWingetList();
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
            AppendLog("=== Preset importado aplicado com sucesso! ===");
        }
        finally { SetBusy(false); }
    }

    private async void PostCleanBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Executando limpeza + DNS + RAM...");
        try
        {
            await Task.Run(() => MaintenanceKitService.RunPostMaintenanceClean(AppendLog));
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
        }
        finally { SetBusy(false); }
    }

    private async void WinSxSCleanBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Limpando WinSxS via DISM (aguarde)...");
        try
        {
            await Task.Run(() => MaintenanceKitService.RunWinSxSCleanup(AppendLog));
            UpdateMetricsUi(SystemInfoService.CaptureSnapshot());
        }
        finally { SetBusy(false); }
    }

    private async void RepairSystemBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        SetBusy(true, "Executando DISM + SFC (aguarde)...");
        try { await Task.Run(() => MaintenanceKitService.RunSystemIntegrityRepair(AppendLog)); }
        finally { SetBusy(false); }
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
