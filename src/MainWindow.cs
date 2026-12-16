using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace PerformansKontrol
{
    public sealed class MainWindow : Window
    {
        private const double WindowWidth = 540;

        private readonly PowerService _powerService;
        private readonly TelemetryService _telemetryService;
        private readonly bool _startInTray;
        private string _pendingAction;
        private bool _allowExit;
        private PowerSnapshot _snapshot;
        private Color _activeAccent = Color.FromRgb(45, 212, 191);

        // Popover
        private Popup _infoPopup;
        private Border _popupCard;
        private TextBlock _popTitle;
        private TextBlock _popTag;
        private TextBlock _popDesc;
        private TextBlock _popThermal;
        private TextBlock _popScenario;
        private bool _popupPinned;
        private BoostModeInfo _popupCurrentMode;
        private DispatcherTimer _popupShowTimer;
        private DispatcherTimer _popupHideTimer;
        private UIElement _pendingAnchor;
        private UIElement _activePopupAnchor;
        private BoostModeInfo _pendingMode;

        // Tray
        private Forms.NotifyIcon _trayIcon;
        private Forms.ContextMenuStrip _trayMenu;
        private Forms.ToolStripMenuItem _trayAllModesMenu;
        private System.Drawing.Icon _currentTrayIcon;
        private DispatcherTimer _telemetryTimer;

        // Header & Tabs
        private Border _adminPill;
        private TextBlock _adminPillText;
        private Border _tabControlBtn;
        private TextBlock _tabControlText;
        private Border _tabSettingsBtn;
        private TextBlock _tabSettingsText;
        private Grid _pageControl;
        private StackPanel _pageSettings;

        // Hero Card
        private Border _heroCard;
        private Ellipse _heroDot;
        private TextBlock _lblHeroModeName;
        private TextBlock _lblHeroThermal;
        private TextBlock _lblHeroMeta;
        private TextBlock _lblHeroCpu;
        private TextBlock _lblHeroMaxTag;

        // Presets & Scope
        private readonly List<PresetTile> _presetTiles = new List<PresetTile>();
        private bool _syncAcDc = true;
        private bool _targetAcWhenSplit = true;
        private CheckBadge _chkSyncAcDc;
        private StackPanel _splitTargetPanel;
        private MiniTogglePill _pillTargetAc;
        private MiniTogglePill _pillTargetDc;

        // Mode Rows
        private readonly List<ModeRowControl> _modeRows = new List<ModeRowControl>();

        // Settings Controls
        private TextBlock _lblSetMaxProcVal;
        private TextBlock _lblSetVisVal;
        private TextBlock _lblSetAutoVal;
        private TextBlock _lblSetPlanVal;
        private ActionPillButton _btnSetMax100;
        private ActionPillButton _btnEnsureVisible;
        private ActionPillButton _btnAutoStart;
        private ActionPillButton _btnOpenPowerCfg;
        private CheckBadge _chkMinimizeToTray;
        private bool _minimizeToTray = true;

        // Footer status
        private TextBlock _lblStatus;

        public MainWindow(bool startInTray, string pendingAction)
        {
            _startInTray = startInTray;
            _pendingAction = pendingAction;
            _powerService = new PowerService();
            _telemetryService = new TelemetryService();

            ConfigureWindow();
            BuildPopup();
            BuildLayout();
            InitializeTray();
            SwitchTab(true);
            RefreshAllState();
            StartTimers();
        }

        private void ConfigureWindow()
        {
            Title = "Dizgin";
            Width = WindowWidth;
            MinWidth = WindowWidth;
            MaxWidth = WindowWidth;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.Brush(Theme.BgRoot);
            Foreground = Theme.Brush(Theme.TextPrimary);
            FontFamily = Theme.UiFont;
            UseLayoutRounding = true;
            SnapsToDevicePixels = false;

            // Ideal + Auto removes jagged grid-snapped pixel edges on dark surfaces
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Auto);

            if (_startInTray)
            {
                ShowInTaskbar = false;
            }

            SourceInitialized += delegate { Theme.ApplyWindows11Frame(this); };
            Loaded += delegate
            {
                if (!string.IsNullOrEmpty(_pendingAction))
                {
                    string action = _pendingAction;
                    _pendingAction = null;
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ExecutePendingAction(action);
                    }));
                }
            };
            Deactivated += delegate { ClosePopupNow(); };
            LocationChanged += delegate { ClosePopupNow(); };
            PreviewMouseDown += delegate
            {
                if (_infoPopup != null && _infoPopup.IsOpen && !IsMouseOverPopupOrAnchor())
                {
                    ClosePopupNow();
                }
            };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    ClosePopupNow();
                }
            };
            Closing += OnWindowClosing;
            Closed += delegate { CleanupResources(); };
        }

        public void ForceCloseForExit()
        {
            _allowExit = true;
            Close();
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            ClosePopupNow();
            if (!_allowExit && _minimizeToTray)
            {
                e.Cancel = true;
                HideToTray(true);
            }
        }

        private void CleanupResources()
        {
            if (_telemetryTimer != null) _telemetryTimer.Stop();
            if (_popupShowTimer != null) _popupShowTimer.Stop();
            if (_popupHideTimer != null) _popupHideTimer.Stop();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            if (_currentTrayIcon != null)
            {
                _currentTrayIcon.Dispose();
                _currentTrayIcon = null;
            }
            _telemetryService.Dispose();
        }

        private void BuildPopup()
        {
            _infoPopup = new Popup();
            _infoPopup.AllowsTransparency = true;
            _infoPopup.Placement = PlacementMode.Right;
            _infoPopup.HorizontalOffset = 8;
            _infoPopup.VerticalOffset = -12;
            _infoPopup.StaysOpen = true;
            _infoPopup.Closed += delegate
            {
                _popupPinned = false;
                _activePopupAnchor = null;
            };

            _popupCard = new Border();
            _popupCard.Width = 328;
            _popupCard.Background = Theme.Brush(Theme.BgPopover);
            _popupCard.BorderBrush = Theme.Brush(Theme.BorderStrong);
            _popupCard.BorderThickness = new Thickness(1);
            _popupCard.CornerRadius = new CornerRadius(10);
            _popupCard.Padding = new Thickness(15, 13, 15, 13);
            _popupCard.Margin = new Thickness(6);
            TextOptions.SetTextFormattingMode(_popupCard, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(_popupCard, TextRenderingMode.Auto);
            _popupCard.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 14,
                ShadowDepth = 3,
                Opacity = 0.45
            };

            StackPanel sp = new StackPanel();
            _popTitle = new TextBlock
            {
                FontFamily = Theme.DisplayFont,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextPrimary)
            };
            _popTag = new TextBlock
            {
                FontFamily = Theme.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 8)
            };
            _popDesc = new TextBlock
            {
                FontFamily = Theme.UiFont,
                FontSize = 12.5,
                Foreground = Theme.Brush(Theme.TextPrimary),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18
            };
            _popThermal = new TextBlock
            {
                FontFamily = Theme.UiFont,
                FontSize = 12,
                Foreground = Theme.Brush(Theme.TextSecondary),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 4)
            };
            _popScenario = new TextBlock
            {
                FontFamily = Theme.UiFont,
                FontSize = 12,
                Foreground = Theme.Brush(Theme.TextSecondary),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 17
            };

            sp.Children.Add(_popTitle);
            sp.Children.Add(_popTag);
            sp.Children.Add(_popDesc);
            sp.Children.Add(_popThermal);
            sp.Children.Add(_popScenario);
            _popupCard.Child = sp;
            _infoPopup.Child = _popupCard;

            _popupCard.MouseEnter += delegate { _popupHideTimer.Stop(); };
            _popupCard.MouseLeave += delegate
            {
                if (!_popupPinned) _popupHideTimer.Start();
            };

            _popupShowTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _popupShowTimer.Tick += delegate
            {
                _popupShowTimer.Stop();
                if (_pendingMode != null && _pendingAnchor != null && IsVisible)
                {
                    ShowPopupForMode(_pendingMode, _pendingAnchor, false);
                }
            };

            _popupHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            _popupHideTimer.Tick += delegate
            {
                _popupHideTimer.Stop();
                if (!_popupPinned && !IsMouseOverPopupOrAnchor())
                {
                    _infoPopup.IsOpen = false;
                }
            };
        }

        private bool IsMouseOverPopupOrAnchor()
        {
            if (_popupCard != null && _popupCard.IsMouseOver) return true;
            if (_activePopupAnchor != null && _activePopupAnchor.IsMouseOver) return true;
            return false;
        }

        private void ShowPopupForMode(BoostModeInfo mode, UIElement anchor, bool pin)
        {
            bool anchorChanged = (_infoPopup.IsOpen && _infoPopup.PlacementTarget != anchor);
            _popupCurrentMode = mode;
            _activePopupAnchor = anchor;
            _popupPinned = pin;

            _popTitle.Text = mode.Name;
            _popTag.Text = mode.ShortTag;
            _popTag.Foreground = Theme.Brush(mode.AccentColor);
            _popDesc.Text = mode.TechnicalDescription;
            _popThermal.Text = "Isı / Hız: " + mode.ThermalNote;
            _popScenario.Text = "Örnek Kullanım: " + mode.ExampleScenarios;
            _popupCard.BorderBrush = Theme.Brush(Theme.Blend(Theme.BorderStrong, mode.AccentColor, 0.45));

            if (anchorChanged)
            {
                _infoPopup.IsOpen = false;
            }
            _infoPopup.PlacementTarget = anchor;
            _infoPopup.StaysOpen = true;
            _infoPopup.IsOpen = true;
        }

        private void ClosePopupNow()
        {
            if (_popupShowTimer != null) _popupShowTimer.Stop();
            if (_popupHideTimer != null) _popupHideTimer.Stop();
            _popupPinned = false;
            _activePopupAnchor = null;
            if (_infoPopup != null && _infoPopup.IsOpen)
            {
                _infoPopup.IsOpen = false;
            }
        }

        private void BuildLayout()
        {
            Grid root = new Grid();
            root.Margin = new Thickness(18, 14, 18, 14);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Header
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Content
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Status

            // --- 0. Header ---
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleStack = new StackPanel { Orientation = Orientation.Vertical };
            StackPanel brandRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Image brandLogo = new Image
            {
                Source = IconFactory.LoadHeaderLogoSource(),
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(brandLogo, BitmapScalingMode.HighQuality);

            TextBlock lblTitle = new TextBlock
            {
                Text = "Dizgin",
                FontFamily = Theme.DisplayFont,
                FontSize = 18.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            };
            brandRow.Children.Add(brandLogo);
            brandRow.Children.Add(lblTitle);

            _adminPillText = new TextBlock
            {
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            _adminPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 5, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Cursor = Cursors.Hand,
                Child = _adminPillText
            };
            _adminPill.MouseLeftButtonUp += delegate { OnAdminPillClick(); };

            titleStack.Children.Add(brandRow);
            titleStack.Children.Add(_adminPill);
            Grid.SetColumn(titleStack, 0);

            // Segmented Tabs
            Border tabShell = new Border
            {
                Background = Theme.Brush(Theme.BgSurfaceSubtle),
                BorderBrush = Theme.Brush(Theme.BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(3),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel tabRow = new StackPanel { Orientation = Orientation.Horizontal };

            _tabControlText = new TextBlock { Text = "Kontrol", FontSize = 12.5, FontWeight = FontWeights.SemiBold };
            _tabControlBtn = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(15, 5, 15, 6),
                Cursor = Cursors.Hand,
                Child = _tabControlText
            };
            _tabControlBtn.MouseLeftButtonUp += delegate { SwitchTab(true); };

            _tabSettingsText = new TextBlock { Text = "Ayarlar", FontSize = 12.5, FontWeight = FontWeights.SemiBold };
            _tabSettingsBtn = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(15, 5, 15, 6),
                Margin = new Thickness(3, 0, 0, 0),
                Cursor = Cursors.Hand,
                Child = _tabSettingsText
            };
            _tabSettingsBtn.MouseLeftButtonUp += delegate { SwitchTab(false); };

            tabRow.Children.Add(_tabControlBtn);
            tabRow.Children.Add(_tabSettingsBtn);
            tabShell.Child = tabRow;
            Grid.SetColumn(tabShell, 1);

            header.Children.Add(titleStack);
            header.Children.Add(tabShell);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // --- 1. Pages Host ---
            Grid pagesHost = new Grid();
            BuildControlPage();
            BuildSettingsPage();
            pagesHost.Children.Add(_pageControl);
            pagesHost.Children.Add(_pageSettings);
            Grid.SetRow(pagesHost, 1);
            root.Children.Add(pagesHost);

            // --- 2. Quiet Status Line ---
            _lblStatus = new TextBlock
            {
                Text = "Hazır",
                FontSize = 12,
                Foreground = Theme.Brush(Theme.TextMuted),
                Margin = new Thickness(2, 10, 2, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetRow(_lblStatus, 2);
            root.Children.Add(_lblStatus);

            Content = root;
        }

        private void BuildControlPage()
        {
            _pageControl = new Grid();
            _pageControl.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Hero
            _pageControl.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Presets
            _pageControl.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Scope header
            _pageControl.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3: 7 Modes

            // 0. Hero Summary Card
            _heroCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(15, 13, 15, 13),
                Margin = new Thickness(0, 0, 0, 14)
            };

            Grid heroGrid = new Grid();
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel modeTitleRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _heroDot = new Ellipse
            {
                Width = 9,
                Height = 9,
                Margin = new Thickness(0, 1, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _lblHeroModeName = new TextBlock
            {
                Text = "Devre Dışı",
                FontFamily = Theme.DisplayFont,
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextPrimary)
            };
            modeTitleRow.Children.Add(_heroDot);
            modeTitleRow.Children.Add(_lblHeroModeName);
            Grid.SetRow(modeTitleRow, 0);
            Grid.SetColumn(modeTitleRow, 0);

            _lblHeroCpu = new TextBlock
            {
                Text = "%0.0  •  0.00 GHz",
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0)
            };
            Grid.SetRow(_lblHeroCpu, 0);
            Grid.SetColumn(_lblHeroCpu, 1);

            _lblHeroThermal = new TextBlock
            {
                Text = "",
                FontSize = 12,
                Foreground = Theme.Brush(Theme.TextSecondary),
                Margin = new Thickness(18, 5, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetRow(_lblHeroThermal, 1);
            Grid.SetColumn(_lblHeroThermal, 0);
            Grid.SetColumnSpan(_lblHeroThermal, 2);

            _lblHeroMeta = new TextBlock
            {
                Text = "Dengeli  •  Prizde",
                FontSize = 11.5,
                Foreground = Theme.Brush(Theme.TextMuted),
                Margin = new Thickness(18, 4, 0, 0)
            };
            Grid.SetRow(_lblHeroMeta, 2);
            Grid.SetColumn(_lblHeroMeta, 0);

            _lblHeroMaxTag = new TextBlock
            {
                Text = "Maks. İşlemci: %100",
                FontSize = 11.5,
                Foreground = Theme.Brush(Theme.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(14, 4, 0, 0)
            };
            Grid.SetRow(_lblHeroMaxTag, 2);
            Grid.SetColumn(_lblHeroMaxTag, 1);

            heroGrid.Children.Add(modeTitleRow);
            heroGrid.Children.Add(_lblHeroCpu);
            heroGrid.Children.Add(_lblHeroThermal);
            heroGrid.Children.Add(_lblHeroMeta);
            heroGrid.Children.Add(_lblHeroMaxTag);
            _heroCard.Child = heroGrid;
            Grid.SetRow(_heroCard, 0);
            _pageControl.Children.Add(_heroCard);

            // 1. Quick Presets
            StackPanel presetsWrap = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            presetsWrap.Children.Add(new TextBlock
            {
                Text = "HIZLI PROFİLLER",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextMuted),
                Margin = new Thickness(2, 0, 0, 6)
            });

            Grid presetGrid = new Grid();
            IList<PresetProfile> presets = BoostCatalog.Presets;
            for (int i = 0; i < presets.Count; i++)
            {
                presetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                PresetProfile p = presets[i];
                PresetTile tile = new PresetTile(p);
                tile.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == presets.Count - 1 ? 0 : 4, 0);
                tile.Clicked += delegate { ApplyPreset(p); };
                _presetTiles.Add(tile);
                Grid.SetColumn(tile, i);
                presetGrid.Children.Add(tile);
            }
            presetsWrap.Children.Add(presetGrid);
            Grid.SetRow(presetsWrap, 1);
            _pageControl.Children.Add(presetsWrap);

            // 2. Scope Header
            Grid scopeBar = new Grid { Margin = new Thickness(2, 0, 0, 7) };
            scopeBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scopeBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock lblModesHdr = new TextBlock
            {
                Text = "BOOST MODU",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lblModesHdr, 0);

            StackPanel scopeRight = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _chkSyncAcDc = new CheckBadge("Priz & Pil Birlikte", true);
            _chkSyncAcDc.Toggled += delegate(object s, bool isChecked)
            {
                _syncAcDc = isChecked;
                _splitTargetPanel.Visibility = isChecked ? Visibility.Collapsed : Visibility.Visible;
            };

            _splitTargetPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(8, 0, 0, 0)
            };
            _pillTargetAc = new MiniTogglePill("Priz", true);
            _pillTargetDc = new MiniTogglePill("Pil", false);
            _pillTargetAc.Margin = new Thickness(0, 0, 4, 0);
            _pillTargetAc.Clicked += delegate
            {
                _targetAcWhenSplit = true;
                UpdateSplitTargetPills();
            };
            _pillTargetDc.Clicked += delegate
            {
                _targetAcWhenSplit = false;
                UpdateSplitTargetPills();
            };
            _splitTargetPanel.Children.Add(_pillTargetAc);
            _splitTargetPanel.Children.Add(_pillTargetDc);

            scopeRight.Children.Add(_chkSyncAcDc);
            scopeRight.Children.Add(_splitTargetPanel);
            Grid.SetColumn(scopeRight, 1);

            scopeBar.Children.Add(lblModesHdr);
            scopeBar.Children.Add(scopeRight);
            Grid.SetRow(scopeBar, 2);
            _pageControl.Children.Add(scopeBar);

            // 3. 7 Mode Rows (All visible without scroll)
            StackPanel modesStack = new StackPanel();
            IList<BoostModeInfo> modes = BoostCatalog.Modes;
            for (int i = 0; i < modes.Count; i++)
            {
                BoostModeInfo mode = modes[i];
                ModeRowControl row = new ModeRowControl(mode);
                row.Margin = new Thickness(0, 0, 0, i == modes.Count - 1 ? 0 : 5);
                row.RowClicked += delegate { ApplyBoostSelection(mode.Index); };
                row.InfoHovered += delegate(object s, UIElement anchor)
                {
                    _popupHideTimer.Stop();
                    _pendingMode = mode;
                    _pendingAnchor = anchor;
                    _popupShowTimer.Stop();
                    _popupShowTimer.Start();
                };
                row.InfoUnhovered += delegate
                {
                    _popupShowTimer.Stop();
                    if (!_popupPinned) _popupHideTimer.Start();
                };
                row.InfoClicked += delegate(object s, UIElement anchor)
                {
                    _popupShowTimer.Stop();
                    _popupHideTimer.Stop();
                    if (_infoPopup.IsOpen && _popupPinned && _popupCurrentMode == mode)
                    {
                        ClosePopupNow();
                    }
                    else
                    {
                        ShowPopupForMode(mode, anchor, true);
                    }
                };
                _modeRows.Add(row);
                modesStack.Children.Add(row);
            }
            Grid.SetRow(modesStack, 3);
            _pageControl.Children.Add(modesStack);
        }

        private void BuildSettingsPage()
        {
            _pageSettings = new StackPanel();

            _pageSettings.Children.Add(new TextBlock
            {
                Text = "SİSTEM VE KURULUM AYARLARI",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextMuted),
                Margin = new Thickness(2, 0, 0, 8)
            });

            _btnSetMax100 = new ActionPillButton("%100 Yap", BtnSetMax100_Click);
            _pageSettings.Children.Add(CreateSettingCard(
                "En Yüksek İşlemci Durumu",
                "Eski %99 ayarı yerine gerçek Boost kontrolü için %100 önerilir.",
                out _lblSetMaxProcVal,
                _btnSetMax100));

            _btnEnsureVisible = new ActionPillButton("Görünür Yap", BtnEnsureVisible_Click);
            _pageSettings.Children.Add(CreateSettingCard(
                "Denetim Masası Görünürlüğü",
                "Güç Seçenekleri menüsünde ayarı görünür tutar (Attributes = 2).",
                out _lblSetVisVal,
                _btnEnsureVisible));

            _btnAutoStart = new ActionPillButton("Kur", BtnAutoStart_Click);
            _pageSettings.Children.Add(CreateSettingCard(
                "UAC'siz Otomatik Başlangıç",
                "Windows açılışında yetki sormadan sistem tepsisinde başlar.",
                out _lblSetAutoVal,
                _btnAutoStart));

            _btnOpenPowerCfg = new ActionPillButton("Aç", delegate
            {
                try { PowerService.OpenControlPanelPowerOptions(); }
                catch (Exception ex) { SetStatus("Açılamadı: " + ex.Message, true); }
            });
            _pageSettings.Children.Add(CreateSettingCard(
                "Windows Güç Seçenekleri",
                "Klasik Denetim Masası güç ayarları penceresini açar.",
                out _lblSetPlanVal,
                _btnOpenPowerCfg));

            // Minimize to tray toggle card
            Border trayCard = new Border
            {
                Background = Theme.Brush(Theme.BgSurface),
                BorderBrush = Theme.Brush(Theme.BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 2, 0, 10)
            };
            _chkMinimizeToTray = new CheckBadge("Pencere kapatıldığında (X) sistem tepsisinde çalışmaya devam et", true);
            _chkMinimizeToTray.Toggled += delegate(object s, bool val) { _minimizeToTray = val; };
            trayCard.Child = _chkMinimizeToTray;
            _pageSettings.Children.Add(trayCard);

            // About & Developer card
            Border aboutCard = new Border
            {
                Background = Theme.Brush(Theme.BgSurfaceSubtle),
                BorderBrush = Theme.Brush(Theme.BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 12, 14, 12)
            };

            StackPanel aboutStack = new StackPanel();
            Grid aboutTop = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            aboutTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            aboutTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel appMeta = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            appMeta.Children.Add(new TextBlock
            {
                Text = "Dizgin",
                FontFamily = Theme.DisplayFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextPrimary)
            });
            appMeta.Children.Add(new Border
            {
                Background = Theme.Brush(Theme.BgSurface),
                BorderBrush = Theme.Brush(Theme.BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "v1.0.0",
                    FontSize = 11,
                    Foreground = Theme.Brush(Theme.TextMuted)
                }
            });
            Grid.SetColumn(appMeta, 0);

            TextBlock devLink = new TextBlock
            {
                Text = "Geliştirici: Eren Teknoloji",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Color.FromRgb(0, 180, 216)),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = "https://linktr.ee/erennkun"
            };
            devLink.MouseEnter += delegate
            {
                devLink.Foreground = Theme.Brush(Color.FromRgb(56, 206, 238));
                devLink.TextDecorations = TextDecorations.Underline;
            };
            devLink.MouseLeave += delegate
            {
                devLink.Foreground = Theme.Brush(Color.FromRgb(0, 180, 216));
                devLink.TextDecorations = null;
            };
            devLink.MouseLeftButtonUp += delegate { OpenDeveloperLink(); };
            Grid.SetColumn(devLink, 1);

            aboutTop.Children.Add(appMeta);
            aboutTop.Children.Add(devLink);

            aboutStack.Children.Add(aboutTop);
            aboutStack.Children.Add(new TextBlock
            {
                Text = "İşlemci Turbo Boost davranışını Windows'un resmi powercfg.exe altyapısıyla güvenli şekilde yönetir. Çekirdek sürücüsü yüklemez ve voltaja müdahale etmez.",
                FontSize = 11.5,
                Foreground = Theme.Brush(Theme.TextSecondary),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 16.5
            });
            aboutStack.Children.Add(new TextBlock
            {
                Text = "Tepsi simgesini sabitlemek için: Ayarlar > Kişiselleştirme > Görev Çubuğu > Diğer sistem tepsisi simgeleri.",
                FontSize = 11,
                Foreground = Theme.Brush(Theme.TextMuted),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            });

            aboutCard.Child = aboutStack;
            _pageSettings.Children.Add(aboutCard);
        }

        private Border CreateSettingCard(string title, string desc, out TextBlock statusVal, ActionPillButton actionBtn)
        {
            Border card = new Border
            {
                Background = Theme.Brush(Theme.BgSurface),
                BorderBrush = Theme.Brush(Theme.BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 7)
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            left.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextPrimary)
            });
            statusVal = new TextBlock
            {
                Text = "—",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextSecondary),
                Margin = new Thickness(0, 2, 0, 2)
            };
            left.Children.Add(statusVal);
            left.Children.Add(new TextBlock
            {
                Text = desc,
                FontSize = 11.5,
                Foreground = Theme.Brush(Theme.TextMuted),
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetColumn(left, 0);

            actionBtn.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(actionBtn, 1);

            g.Children.Add(left);
            g.Children.Add(actionBtn);
            card.Child = g;
            return card;
        }

        private void SwitchTab(bool showControl)
        {
            ClosePopupNow();
            _pageControl.Visibility = showControl ? Visibility.Visible : Visibility.Collapsed;
            _pageSettings.Visibility = showControl ? Visibility.Collapsed : Visibility.Visible;
            UpdateTabVisuals();
        }

        private void UpdateTabVisuals()
        {
            bool isCtrl = (_pageControl.Visibility == Visibility.Visible);

            _tabControlBtn.Background = isCtrl
                ? Theme.Brush(Theme.Blend(Theme.BgSurface, _activeAccent, 0.16))
                : Brushes.Transparent;
            _tabControlBtn.BorderBrush = isCtrl
                ? Theme.Brush(Theme.Blend(Theme.BorderStrong, _activeAccent, 0.55))
                : Brushes.Transparent;
            _tabControlText.Foreground = isCtrl
                ? Theme.Brush(Theme.TextPrimary)
                : Theme.Brush(Theme.TextSecondary);

            _tabSettingsBtn.Background = !isCtrl
                ? Theme.Brush(Theme.Blend(Theme.BgSurface, _activeAccent, 0.16))
                : Brushes.Transparent;
            _tabSettingsBtn.BorderBrush = !isCtrl
                ? Theme.Brush(Theme.Blend(Theme.BorderStrong, _activeAccent, 0.55))
                : Brushes.Transparent;
            _tabSettingsText.Foreground = !isCtrl
                ? Theme.Brush(Theme.TextPrimary)
                : Theme.Brush(Theme.TextSecondary);
        }

        private void UpdateSplitTargetPills()
        {
            _pillTargetAc.SetSelected(_targetAcWhenSplit, _activeAccent);
            _pillTargetDc.SetSelected(!_targetAcWhenSplit, _activeAccent);
        }

        private void InitializeTray()
        {
            _trayMenu = new Forms.ContextMenuStrip();

            Forms.ToolStripMenuItem itemShow = new Forms.ToolStripMenuItem("Pencereyi Göster");
            itemShow.Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            itemShow.Click += delegate { Dispatcher.BeginInvoke(new Action(ShowFromTray)); };
            _trayMenu.Items.Add(itemShow);
            _trayMenu.Items.Add(new Forms.ToolStripSeparator());

            IList<PresetProfile> presets = BoostCatalog.Presets;
            for (int i = 0; i < presets.Count; i++)
            {
                PresetProfile p = presets[i];
                Forms.ToolStripMenuItem presetItem = new Forms.ToolStripMenuItem(p.Title + " (" + p.ShortHint + ")");
                presetItem.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { ApplyPreset(p); })); };
                _trayMenu.Items.Add(presetItem);
            }

            _trayAllModesMenu = new Forms.ToolStripMenuItem("Tüm Boost Modları");
            IList<BoostModeInfo> modes = BoostCatalog.Modes;
            for (int i = 0; i < modes.Count; i++)
            {
                BoostModeInfo mode = modes[i];
                Forms.ToolStripMenuItem modeItem = new Forms.ToolStripMenuItem(mode.Name + " — " + mode.ShortTag);
                modeItem.Tag = mode.Index;
                modeItem.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { ApplyBoostFromTray(mode.Index); })); };
                _trayAllModesMenu.DropDownItems.Add(modeItem);
            }
            _trayMenu.Items.Add(_trayAllModesMenu);

            _trayMenu.Items.Add(new Forms.ToolStripSeparator());
            Forms.ToolStripMenuItem itemExit = new Forms.ToolStripMenuItem("Çıkış");
            itemExit.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _allowExit = true;
                    Close();
                }));
            };
            _trayMenu.Items.Add(itemExit);

            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object sender, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (IsVisible && WindowState != WindowState.Minimized)
                        {
                            HideToTray(false);
                        }
                        else
                        {
                            ShowFromTray();
                        }
                    }));
                }
            };
        }

        private void StartTimers()
        {
            _telemetryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            _telemetryTimer.Tick += delegate { UpdateTelemetryUi(); };
            _telemetryTimer.Start();
            UpdateTelemetryUi();
        }

        private void UpdateTelemetryUi()
        {
            CpuTelemetry t = _telemetryService.Sample();
            string cpuText = string.Format(
                CultureInfo.InvariantCulture,
                "%{0:0.0}  •  {1:0.00} GHz",
                t.CpuUsagePercent,
                t.CurrentGhz);

            if (IsVisible)
            {
                _lblHeroCpu.Text = cpuText;
            }

            if (_trayIcon != null && _snapshot != null)
            {
                BoostModeInfo eff = BoostCatalog.GetByIndex(_snapshot.EffectiveBoostIndex);
                string powerSource = _snapshot.IsOnAcPower ? "Priz" : "Pil";
                string tip = string.Format(
                    CultureInfo.InvariantCulture,
                    "Dizgin\n{0}: {1}\nCPU: {2}",
                    powerSource,
                    eff.Name,
                    cpuText);
                if (tip.Length > 63)
                {
                    tip = tip.Substring(0, 63);
                }
                _trayIcon.Text = tip;
            }
        }

        private void RefreshAllState()
        {
            _snapshot = _powerService.GetCurrentSnapshot();
            BoostModeInfo effectiveMode = BoostCatalog.GetByIndex(_snapshot.EffectiveBoostIndex);
            _activeAccent = effectiveMode.AccentColor;

            if (!string.IsNullOrEmpty(_snapshot.ErrorMessage))
            {
                SetStatus("Uyarı: " + _snapshot.ErrorMessage, true);
            }

            if (_snapshot.IsAdmin)
            {
                _adminPillText.Text = "Yönetici Aktif";
                _adminPillText.Foreground = Theme.Brush(Theme.StatusOk);
                _adminPill.Background = Theme.Brush(Theme.Blend(Theme.BgSurface, Theme.StatusOk, 0.14));
                _adminPill.BorderBrush = Theme.Brush(Theme.Blend(Theme.BorderStrong, Theme.StatusOk, 0.45));
            }
            else
            {
                _adminPillText.Text = "Salt Okunur • Yetki Ver";
                _adminPillText.Foreground = Theme.Brush(Theme.StatusWarn);
                _adminPill.Background = Theme.Brush(Theme.Blend(Theme.BgSurface, Theme.StatusWarn, 0.14));
                _adminPill.BorderBrush = Theme.Brush(Theme.Blend(Theme.BorderStrong, Theme.StatusWarn, 0.5));
            }

            _heroCard.Background = Theme.Brush(Theme.Blend(Theme.BgSurface, _activeAccent, 0.08));
            _heroCard.BorderBrush = Theme.Brush(Theme.Blend(Theme.BorderSubtle, _activeAccent, 0.45));
            _heroDot.Fill = Theme.Brush(_activeAccent);
            _lblHeroCpu.Foreground = Theme.Brush(_activeAccent);

            BoostModeInfo acMode = BoostCatalog.GetByIndex(_snapshot.AcBoostIndex);
            BoostModeInfo dcMode = BoostCatalog.GetByIndex(_snapshot.DcBoostIndex);
            _lblHeroModeName.Text = (_snapshot.AcBoostIndex == _snapshot.DcBoostIndex)
                ? acMode.Name
                : string.Format("{0} (Priz) / {1} (Pil)", acMode.Name, dcMode.Name);
            _lblHeroThermal.Text = effectiveMode.ThermalNote;

            string pwrTxt = _snapshot.IsOnAcPower
                ? "Prizde"
                : (_snapshot.BatteryPercent >= 0 ? string.Format("Pilde %{0}", _snapshot.BatteryPercent) : "Pilde");
            _lblHeroMeta.Text = string.Format("{0}  •  {1}", _snapshot.SchemeName ?? "Güç Planı", pwrTxt);

            if (_snapshot.AcMaxProcPct >= 0)
            {
                _lblHeroMaxTag.Text = (_snapshot.AcMaxProcPct == _snapshot.DcMaxProcPct)
                    ? string.Format("Maks. İşlemci: %{0}", _snapshot.AcMaxProcPct)
                    : string.Format("Maks: %{0} / %{1}", _snapshot.AcMaxProcPct, _snapshot.DcMaxProcPct);
                bool throttled = (_snapshot.AcMaxProcPct < 100 || _snapshot.DcMaxProcPct < 100);
                _lblHeroMaxTag.Foreground = Theme.Brush(throttled ? Theme.StatusWarn : Theme.TextMuted);
            }

            for (int i = 0; i < _presetTiles.Count; i++)
            {
                _presetTiles[i].UpdateState(_snapshot.EffectiveBoostIndex, _snapshot.AcBoostIndex, _snapshot.DcBoostIndex);
            }

            for (int i = 0; i < _modeRows.Count; i++)
            {
                _modeRows[i].UpdateState(_snapshot.AcBoostIndex, _snapshot.DcBoostIndex);
            }

            UpdateSplitTargetPills();
            _chkSyncAcDc.SetAccent(_activeAccent);
            _chkMinimizeToTray.SetAccent(_activeAccent);

            if (_snapshot.AcMaxProcPct >= 0)
            {
                bool throttled = (_snapshot.AcMaxProcPct < 100 || _snapshot.DcMaxProcPct < 100);
                _lblSetMaxProcVal.Text = string.Format("Priz: %{0}  •  Pil: %{1}", _snapshot.AcMaxProcPct, _snapshot.DcMaxProcPct);
                _lblSetMaxProcVal.Foreground = Theme.Brush(throttled ? Theme.StatusWarn : Theme.StatusOk);
                _btnSetMax100.UpdateVisual(throttled ? "%100 Yap" : "Tamam", throttled, Theme.StatusWarn);
            }

            bool visibleInCpl = (_snapshot.AttributesValue == 2);
            _lblSetVisVal.Text = visibleInCpl ? "Görünür (Attributes = 2)" : "Gizli (" + _snapshot.AttributesValue + ")";
            _lblSetVisVal.Foreground = Theme.Brush(visibleInCpl ? Theme.StatusOk : Theme.StatusWarn);
            _btnEnsureVisible.UpdateVisual(visibleInCpl ? "Görünür" : "Görünür Yap", !visibleInCpl, Theme.StatusWarn);

            bool autoInstalled = TaskSchedulerService.IsAutoStartInstalled();
            _lblSetAutoVal.Text = autoInstalled ? "Kurulu (UAC'siz başlangıç aktif)" : "Kurulu değil";
            _lblSetAutoVal.Foreground = Theme.Brush(autoInstalled ? Theme.StatusOk : Theme.TextSecondary);
            _btnAutoStart.UpdateVisual(autoInstalled ? "Kaldır" : "Kur", !autoInstalled, _activeAccent);

            _lblSetPlanVal.Text = string.Format("Aktif Plan: {0}", _snapshot.SchemeName ?? "Bilinmiyor");
            _btnOpenPowerCfg.UpdateVisual("Aç", false, _activeAccent);

            UpdateTabVisuals();

            if (_trayAllModesMenu != null)
            {
                for (int i = 0; i < _trayAllModesMenu.DropDownItems.Count; i++)
                {
                    Forms.ToolStripMenuItem item = _trayAllModesMenu.DropDownItems[i] as Forms.ToolStripMenuItem;
                    if (item != null && item.Tag is int)
                    {
                        item.Checked = ((int)item.Tag == _snapshot.EffectiveBoostIndex);
                    }
                }
            }

            UpdateIcons(effectiveMode);
        }

        private void UpdateIcons(BoostModeInfo effectiveMode)
        {
            if (Icon == null)
            {
                Icon = IconFactory.CreateAppWindowIcon(64);
            }

            System.Drawing.Icon newTray = IconFactory.CreateModeTrayIcon(effectiveMode, 32);
            System.Drawing.Icon oldTray = _currentTrayIcon;
            _currentTrayIcon = newTray;
            if (_trayIcon != null)
            {
                _trayIcon.Icon = _currentTrayIcon;
            }
            if (oldTray != null) oldTray.Dispose();
        }

        private bool EnsureAdminOrPrompt(string actionDesc, string pendingAction)
        {
            if (PowerService.IsAdministrator()) return true;

            MessageBoxResult res = MessageBox.Show(
                this,
                actionDesc + " için Yönetici (Administrator) izni gerekiyor.\n\nUygulama yönetici yetkisiyle yeniden başlatılsın mı?",
                "Yönetici İzni Gerekli",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (res == MessageBoxResult.Yes)
            {
                string args = "--wait-restart";
                if (!string.IsNullOrEmpty(pendingAction))
                {
                    args += " --action=" + pendingAction;
                }
                string err;
                if (PowerService.RestartAsAdministrator(args, out err))
                {
                    ForceCloseForExit();
                }
                else if (!string.IsNullOrEmpty(err))
                {
                    SetStatus(err, true);
                }
            }
            return false;
        }

        private void ExecutePendingAction(string action)
        {
            if (string.IsNullOrEmpty(action) || !PowerService.IsAdministrator())
            {
                return;
            }

            if (string.Equals(action, "install-autostart", StringComparison.OrdinalIgnoreCase))
            {
                SwitchTab(false);
                RunInstallAutoStart();
            }
            else if (string.Equals(action, "uninstall-autostart", StringComparison.OrdinalIgnoreCase))
            {
                SwitchTab(false);
                RunUninstallAutoStart();
            }
            else if (string.Equals(action, "set-max-100", StringComparison.OrdinalIgnoreCase))
            {
                SwitchTab(false);
                BtnSetMax100_Click(this, new RoutedEventArgs());
            }
            else if (string.Equals(action, "ensure-visible", StringComparison.OrdinalIgnoreCase))
            {
                SwitchTab(false);
                BtnEnsureVisible_Click(this, new RoutedEventArgs());
            }
            else if (action.StartsWith("preset:", StringComparison.OrdinalIgnoreCase))
            {
                string id = action.Substring("preset:".Length);
                IList<PresetProfile> presets = BoostCatalog.Presets;
                for (int i = 0; i < presets.Count; i++)
                {
                    if (string.Equals(presets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        ApplyPreset(presets[i]);
                        break;
                    }
                }
            }
            else if (action.StartsWith("boost:", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = action.Split(':');
                int idx;
                if (parts.Length >= 3 && int.TryParse(parts[1], out idx))
                {
                    if (string.Equals(parts[2], "ac", StringComparison.OrdinalIgnoreCase))
                    {
                        _syncAcDc = false;
                        _targetAcWhenSplit = true;
                    }
                    else if (string.Equals(parts[2], "dc", StringComparison.OrdinalIgnoreCase))
                    {
                        _syncAcDc = false;
                        _targetAcWhenSplit = false;
                    }
                    else
                    {
                        _syncAcDc = true;
                    }
                    ApplyBoostSelection(idx);
                }
            }
        }

        private void ApplyBoostSelection(int boostIndex)
        {
            ClosePopupNow();
            string scopeCode = _syncAcDc ? "sync" : (_targetAcWhenSplit ? "ac" : "dc");
            if (!EnsureAdminOrPrompt("İşlemci Boost modunu değiştirmek", "boost:" + boostIndex + ":" + scopeCode)) return;

            int? ac = null;
            int? dc = null;
            if (_syncAcDc)
            {
                ac = boostIndex;
                dc = boostIndex;
            }
            else if (_targetAcWhenSplit)
            {
                ac = boostIndex;
            }
            else
            {
                dc = boostIndex;
            }

            string err;
            if (_powerService.SetBoostMode(ac, dc, out err))
            {
                BoostModeInfo mode = BoostCatalog.GetByIndex(boostIndex);
                string scope = _syncAcDc ? "Priz + Pil" : (_targetAcWhenSplit ? "Priz" : "Pil");
                SetStatus(string.Format("Uygulandı: {0} ({1})", mode.Name, scope), false);
            }
            else
            {
                SetStatus("Hata: " + err, true);
            }
            RefreshAllState();
        }

        private void ApplyBoostFromTray(int boostIndex)
        {
            if (!PowerService.IsAdministrator())
            {
                ShowFromTray();
                EnsureAdminOrPrompt("Sistem tepsisinden mod değiştirmek", "boost:" + boostIndex + ":sync");
                return;
            }

            string err;
            if (_powerService.SetBoostMode(boostIndex, boostIndex, out err))
            {
                BoostModeInfo mode = BoostCatalog.GetByIndex(boostIndex);
                SetStatus(string.Format("Tepsiden uygulandı: {0}", mode.Name), false);
                ShowTrayBalloon("Mod Değiştirildi", mode.Name + " (" + mode.ShortTag + ") aktif edildi.");
            }
            else
            {
                ShowTrayBalloon("Hata", err ?? "Mod değiştirilemedi.");
            }
            RefreshAllState();
        }

        private void ApplyPreset(PresetProfile preset)
        {
            ClosePopupNow();
            if (!PowerService.IsAdministrator())
            {
                if (!IsVisible) ShowFromTray();
                EnsureAdminOrPrompt(preset.Title + " profilini uygulamak", "preset:" + preset.Id);
                return;
            }

            string err;
            if (!_powerService.SetBoostMode(preset.BoostIndex, preset.BoostIndex, out err))
            {
                SetStatus("Profil uygulanamadı: " + err, true);
                RefreshAllState();
                return;
            }

            if (!_powerService.SetMaxProcessorState(preset.MaxProcessorPct, preset.MaxProcessorPct, out err))
            {
                SetStatus("Boost değişti, Maks. İşlemci güncellenemedi: " + err, true);
            }
            else
            {
                SetStatus(string.Format("Profil aktif: {0} ({1})", preset.Title, preset.ShortHint), false);
                if (!IsVisible)
                {
                    ShowTrayBalloon(preset.Title, preset.ShortHint + " aktif edildi.");
                }
            }
            RefreshAllState();
        }

        private void OnAdminPillClick()
        {
            if (_snapshot != null && _snapshot.IsAdmin)
            {
                SetStatus("Uygulama Yönetici yetkisiyle çalışıyor.", false);
                return;
            }
            string err;
            if (PowerService.RestartAsAdministrator("--wait-restart", out err))
            {
                ForceCloseForExit();
            }
            else if (!string.IsNullOrEmpty(err))
            {
                SetStatus(err, true);
            }
        }

        private void BtnSetMax100_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureAdminOrPrompt("En yüksek işlemci durumunu %100 yapmak", "set-max-100")) return;
            string err;
            if (_powerService.SetMaxProcessorState(100, 100, out err))
            {
                SetStatus("Maks. işlemci durumu Priz ve Pil için %100 yapıldı.", false);
            }
            else
            {
                SetStatus("Ayarlanamadı: " + err, true);
            }
            RefreshAllState();
        }

        private void BtnEnsureVisible_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureAdminOrPrompt("Güç Seçenekleri menüsünde görünür yapmak", "ensure-visible")) return;
            string err;
            if (_powerService.EnsureVisibleInControlPanel(out err))
            {
                SetStatus("Kayıt defteri güncellendi (Attributes = 2).", false);
            }
            else
            {
                SetStatus("Görünür yapılamadı: " + err, true);
            }
            RefreshAllState();
        }

        private void BtnAutoStart_Click(object sender, RoutedEventArgs e)
        {
            bool installed = TaskSchedulerService.IsAutoStartInstalled();
            string desc = installed ? "UAC'siz başlangıcı kaldırmak" : "UAC'siz başlangıcı kurmak";
            string action = installed ? "uninstall-autostart" : "install-autostart";
            if (!EnsureAdminOrPrompt(desc, action)) return;

            if (installed)
            {
                RunUninstallAutoStart();
            }
            else
            {
                RunInstallAutoStart();
            }
        }

        private void RunInstallAutoStart()
        {
            string err;
            if (TaskSchedulerService.InstallAutoStart(out err))
            {
                SetStatus("UAC'siz başlangıç kuruldu.", false);
                RefreshAllState();
                MessageBox.Show(
                    this,
                    "Başlangıç görevi kuruldu.\n\n" +
                    "Simgeyi her zaman Wi-Fi simgesinin yanında görmek için:\n" +
                    "Ayarlar > Kişiselleştirme > Görev Çubuğu > Diğer sistem tepsisi simgeleri\n" +
                    "kısmından 'Dizgin' simgesini Açık yapabilirsiniz.",
                    "Kurulum Tamamlandı",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                SetStatus("Kurulamadı: " + err, true);
                RefreshAllState();
                MessageBox.Show(this, "Başlangıç görevi kurulamadı:\n\n" + err, "Kurulum Hatası", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RunUninstallAutoStart()
        {
            string err;
            if (TaskSchedulerService.UninstallAutoStart(out err))
            {
                SetStatus("Başlangıç görevi ve masaüstü kısayolu kaldırıldı.", false);
            }
            else
            {
                SetStatus("Kaldırılamadı: " + err, true);
                MessageBox.Show(this, "Başlangıç görevi kaldırılamadı:\n\n" + err, "Kaldırma Hatası", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            RefreshAllState();
        }

        private void OpenDeveloperLink()
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://linktr.ee/erennkun")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                SetStatus("Bağlantı açılamadı: " + ex.Message, true);
            }
        }

        private void SetStatus(string message, bool isError)
        {
            if (_lblStatus == null) return;
            string time = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            _lblStatus.Text = string.Format("[{0}] {1}", time, message);
            _lblStatus.Foreground = Theme.Brush(isError ? Theme.StatusErr : Theme.TextSecondary);
        }

        private void ShowTrayBalloon(string title, string text)
        {
            if (_trayIcon != null && _trayIcon.Visible)
            {
                _trayIcon.ShowBalloonTip(2000, title, text, Forms.ToolTipIcon.Info);
            }
        }

        private void HideToTray(bool showHint)
        {
            ClosePopupNow();
            Hide();
            ShowInTaskbar = false;
            if (showHint)
            {
                ShowTrayBalloon("Sistem Tepsisinde Çalışıyor", "Sağ alttaki simgeden tek tıkla açabilirsiniz.");
            }
        }

        public void ShowFromTray()
        {
            ShowInTaskbar = true;
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Width = WindowWidth;
            SizeToContent = SizeToContent.Height;
            if (!IsVisible)
            {
                Show();
            }
            Activate();
            RefreshAllState();
        }
    }

    internal sealed class PresetTile : Border
    {
        private readonly PresetProfile _preset;
        private readonly Ellipse _dot;
        private readonly TextBlock _title;
        private readonly TextBlock _hint;
        private bool _active;
        private bool _hover;

        public event EventHandler Clicked;

        public PresetTile(PresetProfile preset)
        {
            _preset = preset;
            CornerRadius = new CornerRadius(8);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(11, 9, 11, 9);
            Cursor = Cursors.Hand;
            ToolTip = preset.TooltipDetail;

            StackPanel sp = new StackPanel();
            StackPanel top = new StackPanel { Orientation = Orientation.Horizontal };

            _dot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Margin = new Thickness(0, 1, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _title = new TextBlock
            {
                Text = preset.Title,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextPrimary)
            };
            top.Children.Add(_dot);
            top.Children.Add(_title);

            _hint = new TextBlock
            {
                Text = preset.ShortHint,
                FontSize = 11.5,
                Margin = new Thickness(14, 2, 0, 0)
            };

            sp.Children.Add(top);
            sp.Children.Add(_hint);
            Child = sp;

            MouseEnter += delegate { _hover = true; ApplyVisual(); };
            MouseLeave += delegate { _hover = false; ApplyVisual(); };
            MouseLeftButtonUp += delegate { if (Clicked != null) Clicked(this, EventArgs.Empty); };
        }

        public void UpdateState(int effectiveIndex, int acIndex, int dcIndex)
        {
            _active = (acIndex == dcIndex && acIndex == _preset.BoostIndex) || (effectiveIndex == _preset.BoostIndex);
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            if (_active)
            {
                Background = Theme.Brush(Theme.Blend(Theme.BgSurface, _preset.AccentColor, _hover ? 0.18 : 0.12));
                BorderBrush = Theme.Brush(Theme.Blend(Theme.BorderStrong, _preset.AccentColor, 0.65));
                _dot.Fill = Theme.Brush(_preset.AccentColor);
                _hint.Foreground = Theme.Brush(Theme.Blend(Theme.TextSecondary, _preset.AccentColor, 0.4));
            }
            else
            {
                Background = Theme.Brush(_hover ? Theme.BgSurfaceHover : Theme.BgSurface);
                BorderBrush = Theme.Brush(Theme.BorderSubtle);
                _dot.Fill = Theme.Brush(Theme.TextMuted);
                _hint.Foreground = Theme.Brush(Theme.TextMuted);
            }
        }
    }

    internal sealed class ModeRowControl : Border
    {
        private readonly BoostModeInfo _mode;
        private readonly Ellipse _radioOuter;
        private readonly Ellipse _radioInner;
        private readonly TextBlock _lblName;
        private readonly TextBlock _lblTag;
        private readonly Border _activeBadge;
        private readonly TextBlock _activeBadgeText;
        private readonly Border _infoBtn;
        private readonly TextBlock _infoText;
        private bool _acActive;
        private bool _dcActive;
        private bool _hoverRow;
        private bool _hoverInfo;

        public event EventHandler RowClicked;
        public event EventHandler<UIElement> InfoHovered;
        public event EventHandler InfoUnhovered;
        public event EventHandler<UIElement> InfoClicked;

        public ModeRowControl(BoostModeInfo mode)
        {
            _mode = mode;
            Height = 43;
            CornerRadius = new CornerRadius(8);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(13, 0, 11, 0);
            Cursor = Cursors.Hand;

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Radio
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Name + Tag
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Active pill
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // (?)

            Grid radioHost = new Grid { Width = 15, Height = 15, Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center };
            _radioOuter = new Ellipse { Width = 15, Height = 15, StrokeThickness = 1.5 };
            _radioInner = new Ellipse { Width = 7, Height = 7, Visibility = Visibility.Collapsed };
            radioHost.Children.Add(_radioOuter);
            radioHost.Children.Add(_radioInner);
            Grid.SetColumn(radioHost, 0);

            StackPanel nameStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _lblName = new TextBlock
            {
                Text = mode.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.TextPrimary)
            };
            _lblTag = new TextBlock
            {
                Text = "  •  " + mode.ShortTag,
                FontSize = 12,
                Foreground = Theme.Brush(Theme.TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            };
            nameStack.Children.Add(_lblName);
            nameStack.Children.Add(_lblTag);
            Grid.SetColumn(nameStack, 1);

            _activeBadgeText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            _activeBadge = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 2, 8, 3),
                Margin = new Thickness(6, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                Child = _activeBadgeText
            };
            Grid.SetColumn(_activeBadge, 2);

            _infoText = new TextBlock
            {
                Text = "?",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _infoBtn = new Border
            {
                Width = 23,
                Height = 23,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Child = _infoText
            };
            Grid.SetColumn(_infoBtn, 3);

            g.Children.Add(radioHost);
            g.Children.Add(nameStack);
            g.Children.Add(_activeBadge);
            g.Children.Add(_infoBtn);
            Child = g;

            MouseEnter += delegate { _hoverRow = true; ApplyVisual(); };
            MouseLeave += delegate { _hoverRow = false; ApplyVisual(); };
            MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (_hoverInfo) return;
                if (RowClicked != null) RowClicked(this, EventArgs.Empty);
            };

            _infoBtn.MouseEnter += delegate
            {
                _hoverInfo = true;
                ApplyVisual();
                if (InfoHovered != null) InfoHovered(this, _infoBtn);
            };
            _infoBtn.MouseLeave += delegate
            {
                _hoverInfo = false;
                ApplyVisual();
                if (InfoUnhovered != null) InfoUnhovered(this, EventArgs.Empty);
            };
            _infoBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (InfoClicked != null) InfoClicked(this, _infoBtn);
            };
        }

        public void UpdateState(int acIndex, int dcIndex)
        {
            _acActive = (_mode.Index == acIndex);
            _dcActive = (_mode.Index == dcIndex);
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            bool active = _acActive || _dcActive;
            if (active)
            {
                Background = Theme.Brush(Theme.Blend(Theme.BgSurface, _mode.AccentColor, _hoverRow ? 0.16 : 0.11));
                BorderBrush = Theme.Brush(Theme.Blend(Theme.BorderStrong, _mode.AccentColor, 0.65));
                _radioOuter.Stroke = Theme.Brush(_mode.AccentColor);
                _radioInner.Fill = Theme.Brush(_mode.AccentColor);
                _radioInner.Visibility = Visibility.Visible;

                _activeBadgeText.Text = (_acActive && _dcActive) ? "Aktif" : (_acActive ? "Priz" : "Pil");
                _activeBadgeText.Foreground = Theme.Brush(_mode.AccentColor);
                _activeBadge.Background = Theme.Brush(Theme.Blend(Theme.BgRoot, _mode.AccentColor, 0.22));
                _activeBadge.Visibility = Visibility.Visible;
            }
            else
            {
                Background = Theme.Brush(_hoverRow ? Theme.BgSurfaceHover : Theme.BgSurface);
                BorderBrush = Theme.Brush(Theme.BorderSubtle);
                _radioOuter.Stroke = Theme.Brush(Theme.TextMuted);
                _radioInner.Visibility = Visibility.Collapsed;
                _activeBadge.Visibility = Visibility.Collapsed;
            }

            _infoBtn.Background = Theme.Brush(_hoverInfo ? Theme.Blend(Theme.BgSurfaceHover, _mode.AccentColor, 0.25) : Theme.BgSurfaceSubtle);
            _infoBtn.BorderBrush = Theme.Brush(_hoverInfo ? _mode.AccentColor : Theme.BorderStrong);
            _infoText.Foreground = Theme.Brush(_hoverInfo ? Theme.TextPrimary : Theme.TextSecondary);
        }
    }

    internal sealed class CheckBadge : StackPanel
    {
        private readonly Border _box;
        private readonly TextBlock _tick;
        private bool _checked;
        private Color _accent = Color.FromRgb(45, 212, 191);

        public event EventHandler<bool> Toggled;

        public CheckBadge(string labelText, bool initialChecked)
        {
            _checked = initialChecked;
            Orientation = Orientation.Horizontal;
            Cursor = Cursors.Hand;

            _tick = new TextBlock
            {
                Text = "✓",
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Brush(Theme.BgRoot),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _box = new Border
            {
                Width = 17,
                Height = 17,
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _tick
            };
            TextBlock lbl = new TextBlock
            {
                Text = labelText,
                FontSize = 12,
                Foreground = Theme.Brush(Theme.TextSecondary),
                VerticalAlignment = VerticalAlignment.Center
            };

            Children.Add(_box);
            Children.Add(lbl);
            ApplyVisual();

            MouseLeftButtonUp += delegate
            {
                _checked = !_checked;
                ApplyVisual();
                if (Toggled != null) Toggled(this, _checked);
            };
        }

        public void SetAccent(Color accent)
        {
            _accent = accent;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            _box.Background = Theme.Brush(_checked ? _accent : Theme.BgSurfaceSubtle);
            _box.BorderBrush = Theme.Brush(_checked ? _accent : Theme.BorderStrong);
            _tick.Visibility = _checked ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    internal sealed class MiniTogglePill : Border
    {
        private readonly TextBlock _txt;
        private bool _selected;
        private Color _accent = Color.FromRgb(45, 212, 191);

        public event EventHandler Clicked;

        public MiniTogglePill(string text, bool selected)
        {
            _selected = selected;
            CornerRadius = new CornerRadius(6);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(10, 3, 10, 3);
            Cursor = Cursors.Hand;

            _txt = new TextBlock { Text = text, FontSize = 11.5, FontWeight = FontWeights.SemiBold };
            Child = _txt;
            ApplyVisual();

            MouseLeftButtonUp += delegate { if (Clicked != null) Clicked(this, EventArgs.Empty); };
        }

        public void SetSelected(bool selected, Color accent)
        {
            _selected = selected;
            _accent = accent;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            Background = Theme.Brush(_selected ? Theme.Blend(Theme.BgSurface, _accent, 0.18) : Theme.BgSurface);
            BorderBrush = Theme.Brush(_selected ? Theme.Blend(Theme.BorderStrong, _accent, 0.55) : Theme.BorderSubtle);
            _txt.Foreground = Theme.Brush(_selected ? Theme.TextPrimary : Theme.TextMuted);
        }
    }

    internal sealed class ActionPillButton : Border
    {
        private readonly TextBlock _txt;
        private bool _hover;
        private bool _highlight;
        private Color _accent = Theme.BorderStrong;

        public event RoutedEventHandler Click;

        public ActionPillButton(string text, RoutedEventHandler onClick)
        {
            if (onClick != null) Click += onClick;
            CornerRadius = new CornerRadius(6);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(13, 6, 13, 6);
            MinWidth = 88;
            Cursor = Cursors.Hand;

            _txt = new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Child = _txt;
            ApplyVisual();

            MouseEnter += delegate { _hover = true; ApplyVisual(); };
            MouseLeave += delegate { _hover = false; ApplyVisual(); };
            MouseLeftButtonUp += delegate { if (Click != null) Click(this, new RoutedEventArgs()); };
        }

        public void UpdateVisual(string text, bool highlight, Color accent)
        {
            _txt.Text = text;
            _highlight = highlight;
            _accent = accent;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            if (_highlight)
            {
                Background = Theme.Brush(Theme.Blend(Theme.BgSurface, _accent, _hover ? 0.24 : 0.15));
                BorderBrush = Theme.Brush(Theme.Blend(Theme.BorderStrong, _accent, 0.6));
                _txt.Foreground = Theme.Brush(Theme.TextPrimary);
            }
            else
            {
                Background = Theme.Brush(_hover ? Theme.BgSurfaceHover : Theme.BgSurfaceSubtle);
                BorderBrush = Theme.Brush(Theme.BorderStrong);
                _txt.Foreground = Theme.Brush(Theme.TextSecondary);
            }
        }
    }
}
