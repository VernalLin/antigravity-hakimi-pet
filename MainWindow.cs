using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace HakimiPet
{
    public class MainWindow : Window
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;

        private readonly HakimiSpriteControl _pet;
        private readonly Border _bubbleBorder;
        private readonly TextBlock _bubbleText;
        private readonly Border _badgeBorder;
        private readonly TextBlock _statusBadge;
        private readonly ScaleTransform _rootScale;
        private readonly DispatcherTimer _animTimer;
        private readonly AntigravitySyncEngine _syncEngine;
        private readonly DesktopMonitor _desktopMonitor;
        private readonly PetSettings _settings;
        private readonly Random _rng = new Random();

        private Forms.NotifyIcon _trayIcon;
        private SyncSnapshot _latestSnapshot = new SyncSnapshot();
        private int _lastCompletionSerial;
        private int _lastWaitingSerial;
        private int _lastErrorSerial;
        private int _lastSessionCodingOps;
        private int _lastSessionCommandOps;
        private DateTime _lastWaitingRemindUtc = DateTime.MinValue;
        private DateTime _lastCompanionMinuteUtc = DateTime.UtcNow;

        // Floating companion panels (Stats Dashboard + AI Chat Bar) & Screen-Edge Dock
        private DashboardCardWindow _dashboardCard;
        private ChatBarWindow _chatWindow;
        private readonly LlmChatClient _llmClient = new LlmChatClient();
        private PeekEdge _screenDockedEdge = PeekEdge.None;

        // Long-press drag, throw & bounded drop physics
        private bool _mouseDownPending;
        private DateTime _mouseDownUtc;
        private System.Windows.Point _mouseDownPetPt;
        private bool _isDragging;
        private bool _isAirborne;
        private double _landingTargetY;
        private System.Windows.Point _dragStartOffset;
        private double _lastScreenX;
        private double _lastScreenY;
        private double _velX;
        private double _velY;
        private double _shakeEnergy;

        // Timers & speech throttling
        private DateTime _lastTickUtc = DateTime.UtcNow;
        private DateTime _bubbleHideUtc = DateTime.UtcNow.AddSeconds(5);
        private DateTime _lastAutoToolSpeechUtc = DateTime.MinValue;
        private DateTime _manualOverrideUntilUtc = DateTime.MinValue;
        private PetMood _manualMood = PetMood.Idle;
        private DateTime _lastClickUtc = DateTime.MinValue;
        private int _rapidClickCount;
        private DateTime _wokeFromSleepUntilUtc = DateTime.MinValue;

        // Head-rub stroke & wake gesture
        private double _lastHoverX = -1;
        private double _rubAccum;
        private DateTime _lastRubTriggerUtc = DateTime.MinValue;

        // Satiety (hunger/fullness: 0..100, decays over time)
        private double _satiety = 0.0;

        // Autonomous patrol & tease-chase mode
        private bool _chaseMouseMode = false;
        private bool _isPatrolling = false;
        private double _patrolTargetX;
        private double _patrolIdleClock;
        private double _nextPatrolSeconds = 18.0;

        // Fullscreen game auto-hide, AGY lifecycle sync & time-of-day care
        private double _slowCheckClock;
        private bool _hiddenForFullscreen = false;
        private bool _hasSeenAntigravityAlive = false;
        private DateTime _agyOfflineSinceUtc = DateTime.MinValue;
        private DateTime _sessionStartUtc = DateTime.UtcNow;
        private DateTime _nextStretchReminderUtc = DateTime.UtcNow.AddMinutes(50);

        private enum WorkAccompanyMode
        {
            StayAndWork,
            PeekBorder,
            WanderBriefly
        }

        // AGY window border peeking & random accompany state
        private bool _inPeekSession = false;
        private bool _returningFromPeek = false;
        private double _prePeekLeft = -1;
        private double _prePeekTop = -1;
        private DateTime _demoPeekUntilUtc = DateTime.MinValue;
        private IntPtr _trackedAgyHwnd = IntPtr.Zero;
        private DateTime _lastAgyEnumUtc = DateTime.MinValue;
        private bool _hasAgyRect = false;
        private Rect _cachedAgyRect;
        private bool _wasWorkingTurn = false;
        private WorkAccompanyMode _currentTurnMode = WorkAccompanyMode.StayAndWork;
        private bool _peekDismissedThisTurn = false;
        private DateTime _peekSuppressedUntilUtc = DateTime.MinValue;
        private DateTime _workTurnStartUtc = DateTime.MinValue;
        private bool _midTurnPeekChecked = false;
        private double _peekAnchorRatio = 0.72;
        private int _peekEdgeRoll = 0;

        // Perch on AGY or ANY window title bar, Focus click-through mode, Pomodoro timer
        private bool _isPerchingOnAgy = false;
        private IntPtr _perchCustomHwnd = IntPtr.Zero;
        private double _perchAnchorRatio = 0.78;
        private bool _focusPassThrough = false;
        private bool _pomodoroActive = false;
        private DateTime _pomodoroEndUtc = DateTime.MinValue;

        // Desktop-wide sync state (audio beat, active app scene, hardware load, clipboard error radar)
        private bool _isMusicGrooving = false;
        private bool _wasInGamingScene = false;
        private DateTime _lastHardwareAlertUtc = DateTime.MinValue;
        private DateTime _lastVideoTeaseUtc = DateTime.MinValue;
        private DateTime _lastCreativeCheerUtc = DateTime.MinValue;
        private DateTime _lastLateNightCareUtc = DateTime.MinValue;
        private string _lastClipboardHash = "";
        private DateTime _lastClipboardAlertUtc = DateTime.MinValue;

        // Context menu items
        private MenuItem _miSyncInfo;
        private MenuItem _miAffectionInfo;
        private MenuItem _miChaseMode;
        private MenuItem _miAllowPatrol;
        private MenuItem _miPeekOnWork;
        private MenuItem _miPerchOnWindow;
        private MenuItem _miPerchNow;
        private MenuItem _miPerchActiveNow;
        private MenuItem _miMusicBeatSync;
        private MenuItem _miDesktopAppSync;
        private MenuItem _miHardwareAlert;
        private MenuItem _miClipboardRadar;
        private MenuItem _miPomodoro;
        private MenuItem _miFocusMode;
        private MenuItem _miSoundEnabled;
        private MenuItem _miShowAccessory;
        private MenuItem _miTopmost;
        private MenuItem _miShowBubble;
        private MenuItem _miFullscreenHide;
        private MenuItem _miExitWithAgy;
        private MenuItem _miLockPos;
        private MenuItem _miSnapEdge;
        private MenuItem _miWeatherEnabled;
        private MenuItem _miSkinsMenu;
        private Forms.ToolStripMenuItem _trayFocusItem;
        private Forms.ToolStripMenuItem _trayLockItem;
        private Forms.ToolStripMenuItem _traySoundItem;
        private Forms.ToolStripMenuItem _trayPomodoroItem;
        private int _lastCpuPct;
        private int _lastRamPct;

        public MainWindow(string lsAddress, string csrfToken, string conversationId)
        {
            _settings = PetSettings.Load();
            SoundFx.Enabled = _settings.SoundEnabled;
            _nextStretchReminderUtc = (_settings.WaterReminderMinutes > 0)
                ? DateTime.UtcNow.AddMinutes(_settings.WaterReminderMinutes)
                : DateTime.MaxValue;

            Title = "哈基米猫娘桌宠 (Antigravity Sync)";
            Width = 280 * _settings.Scale;
            Height = 320 * _settings.Scale;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = _settings.Topmost;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            AllowDrop = true;
            DragOver += OnWindowDragOver;
            Drop += OnWindowDrop;

            Grid rootGrid = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            _rootScale = new ScaleTransform(_settings.Scale, _settings.Scale, 0, 0);
            rootGrid.LayoutTransform = _rootScale;
            Content = rootGrid;

            Rect wa = SystemParameters.WorkArea;
            double groundY = GetGroundTop(wa);
            if (_settings.HasSavedPosition)
            {
                Left = Math.Max(wa.Left - 20, Math.Min(wa.Right - Width + 20, _settings.Left));
                Top = Math.Max(wa.Top, Math.Min(groundY, _settings.Top));
            }
            else
            {
                Left = wa.Right - Width - 16;
                Top = groundY;
            }

            Canvas layout = new Canvas { Width = 280, Height = 320, Background = Brushes.Transparent };
            rootGrid.Children.Add(layout);

            // Clean speech bubble (no expensive blur Effect)
            _bubbleBorder = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(11, 6, 11, 6),
                MaxWidth = 258,
                Background = new SolidColorBrush(Color.FromArgb(236, 32, 28, 62)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(220, 176, 158, 255)),
                BorderThickness = new Thickness(1.5)
            };
            _bubbleText = new TextBlock
            {
                Text = GetTimeGreeting(),
                Foreground = new SolidColorBrush(Color.FromRgb(246, 246, 255)),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center
            };
            _bubbleBorder.Child = _bubbleText;
            _bubbleBorder.Visibility = _settings.ShowBubble ? Visibility.Visible : Visibility.Collapsed;
            Canvas.SetLeft(_bubbleBorder, 12);
            Canvas.SetTop(_bubbleBorder, 6);
            layout.Children.Add(_bubbleBorder);

            _pet = new HakimiSpriteControl();
            if (!string.IsNullOrEmpty(_settings.ActiveSkin))
            {
                _pet.ReloadSkin(_settings.ActiveSkin);
            }
            Canvas.SetLeft(_pet, 20);
            Canvas.SetTop(_pet, 52);
            layout.Children.Add(_pet);

            _badgeBorder = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 2, 9, 2),
                Background = new SolidColorBrush(Color.FromArgb(196, 28, 26, 56)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(165, 162, 152, 255)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            _statusBadge = new TextBlock
            {
                Text = "● 同步中",
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromRgb(190, 218, 255))
            };
            _badgeBorder.Child = _statusBadge;
            _badgeBorder.MouseLeftButtonUp += delegate { FocusAntigravityWindow(); };
            Canvas.SetLeft(_badgeBorder, 98);
            Canvas.SetTop(_badgeBorder, 294);
            layout.Children.Add(_badgeBorder);

            _pet.MouseLeftButtonDown += OnPetMouseDown;
            _pet.MouseMove += OnPetMouseMove;
            _pet.MouseLeftButtonUp += OnPetMouseUp;
            _pet.MouseEnter += OnPetMouseEnter;
            _pet.MouseLeave += OnPetMouseLeave;
            _pet.MouseWheel += OnPetMouseWheel;

            BuildContextMenu();
            UpdateAffectionMenuText();
            _pet.SetAffectionVisual(GetAffectionLevel(), _settings.ShowAffectionAccessory);
            InitTrayIcon();
            if (_settings.WeatherEnabled) RefreshWeather(false, true);

            _desktopMonitor = new DesktopMonitor();
            _syncEngine = new AntigravitySyncEngine(lsAddress, csrfToken, conversationId);
            _syncEngine.SnapshotUpdated += OnSnapshotUpdated;

            _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _animTimer.Tick += OnAnimationTick;
            _animTimer.Start();

            Closed += OnWindowClosed;
        }

        private double GetGroundTop(Rect workArea)
        {
            return workArea.Bottom - Height - 2;
        }

        private string GetTimeGreeting()
        {
            int h = DateTime.Now.Hour;
            string period = h < 6 ? "late" : (h < 11 ? "morning" : (h < 14 ? "noon" : (h < 19 ? "afternoon" : (h < 23 ? "evening" : "late"))));
            _settings.LastGreetingPeriod = period;
            if (period == "morning") return "早安喵~ 今天也要元气满满少出 Bug！";
            if (period == "noon") return "中午好喵~ 记得按时吃饭补充能量哦！";
            if (period == "afternoon") return "下午好喵~ 来摸摸头或者滚轮喂块小鱼饼干吧！";
            if (period == "evening") return "晚上好喵~ 本喵陪你一起高效收工！";
            return "夜深啦喵…忙完这阵记得早点休息哦~";
        }

        private static void ApplyDarkStarryMenuTheme(ContextMenu menu)
        {
            try
            {
                string xaml =
                    "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                    "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                    "<Style TargetType='ContextMenu'>" +
                    "  <Setter Property='OverridesDefaultStyle' Value='True'/>" +
                    "  <Setter Property='SnapsToDevicePixels' Value='True'/>" +
                    "  <Setter Property='FontFamily' Value='Microsoft YaHei UI'/>" +
                    "  <Setter Property='FontSize' Value='12.5'/>" +
                    "  <Setter Property='Foreground' Value='#F4F3FF'/>" +
                    "  <Setter Property='Template'>" +
                    "    <Setter.Value>" +
                    "      <ControlTemplate TargetType='ContextMenu'>" +
                    "        <Border Background='#F2221E42' BorderBrush='#B8A6FF' BorderThickness='1.3' CornerRadius='12' Padding='5,6'>" +
                    "          <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>" +
                    "        </Border>" +
                    "      </ControlTemplate>" +
                    "    </Setter.Value>" +
                    "  </Setter>" +
                    "</Style>" +
                    "<Style TargetType='Separator'>" +
                    "  <Setter Property='Height' Value='1'/>" +
                    "  <Setter Property='Margin' Value='8,4'/>" +
                    "  <Setter Property='Template'>" +
                    "    <Setter.Value>" +
                    "      <ControlTemplate TargetType='Separator'>" +
                    "        <Border Height='1' Background='#403872'/>" +
                    "      </ControlTemplate>" +
                    "    </Setter.Value>" +
                    "  </Setter>" +
                    "</Style>" +
                    "<Style TargetType='MenuItem'>" +
                    "  <Setter Property='OverridesDefaultStyle' Value='True'/>" +
                    "  <Setter Property='Foreground' Value='#F4F3FF'/>" +
                    "  <Setter Property='Padding' Value='8,5'/>" +
                    "  <Setter Property='Template'>" +
                    "    <Setter.Value>" +
                    "      <ControlTemplate TargetType='MenuItem'>" +
                    "        <Border x:Name='Bd' Background='Transparent' CornerRadius='7' Padding='8,5' Margin='1,1'>" +
                    "          <Grid>" +
                    "            <Grid.ColumnDefinitions>" +
                    "              <ColumnDefinition Width='18'/>" +
                    "              <ColumnDefinition Width='*'/>" +
                    "              <ColumnDefinition Width='16'/>" +
                    "            </Grid.ColumnDefinitions>" +
                    "            <TextBlock x:Name='Chk' Grid.Column='0' Text='✓' Foreground='#C6A8FF' FontWeight='Bold' VerticalAlignment='Center' Visibility='Collapsed'/>" +
                    "            <ContentPresenter Grid.Column='1' ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/>" +
                    "            <TextBlock x:Name='Arr' Grid.Column='2' Text='›' Foreground='#B0A8DD' FontSize='14' HorizontalAlignment='Right' VerticalAlignment='Center' Visibility='Collapsed'/>" +
                    "            <Popup x:Name='PART_Popup' Placement='Right' HorizontalOffset='2' IsOpen='{TemplateBinding IsSubmenuOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>" +
                    "              <Border Background='#F2221E42' BorderBrush='#B8A6FF' BorderThickness='1.3' CornerRadius='12' Padding='5,6'>" +
                    "                <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>" +
                    "              </Border>" +
                    "            </Popup>" +
                    "          </Grid>" +
                    "        </Border>" +
                    "        <ControlTemplate.Triggers>" +
                    "          <Trigger Property='IsChecked' Value='True'><Setter TargetName='Chk' Property='Visibility' Value='Visible'/></Trigger>" +
                    "          <Trigger Property='HasItems' Value='True'><Setter TargetName='Arr' Property='Visibility' Value='Visible'/></Trigger>" +
                    "          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Bd' Property='Background' Value='#4A3E84'/></Trigger>" +
                    "          <Trigger Property='IsEnabled' Value='False'><Setter Property='Foreground' Value='#9E97C8'/></Trigger>" +
                    "        </ControlTemplate.Triggers>" +
                    "      </ControlTemplate>" +
                    "    </Setter.Value>" +
                    "  </Setter>" +
                    "</Style>" +
                    "</ResourceDictionary>";
                ResourceDictionary rd = (ResourceDictionary)XamlReader.Parse(xaml);
                menu.Resources.MergedDictionaries.Add(rd);
            }
            catch { }
        }

        private void BuildContextMenu()
        {
            ContextMenu menu = new ContextMenu();
            ApplyDarkStarryMenuTheme(menu);

            // 1. Compact 2-line live status header
            _miAffectionInfo = new MenuItem { Header = "", IsEnabled = false };
            menu.Items.Add(_miAffectionInfo);

            _miSyncInfo = new MenuItem { Header = "同步: 初始化中... | CPU 0% | 内存 0%", IsEnabled = false };
            menu.Items.Add(_miSyncInfo);

            menu.Items.Add(new Separator());

            // 2. Top-level 1-click quick actions (most frequently used!)
            MenuItem miQuickChat = new MenuItem { Header = "和哈基米聊天 (AI / 离线陪聊)" };
            miQuickChat.Click += delegate { ToggleChatWindow(); };
            menu.Items.Add(miQuickChat);

            MenuItem miQuickCard = new MenuItem { Header = "今日战绩与天气卡片" };
            miQuickCard.Click += delegate { ToggleDashboardCard(); };
            menu.Items.Add(miQuickCard);

            MenuItem miQuickDance = new MenuItem { Header = "来一段真实热舞！(28帧丝滑动画)" };
            miQuickDance.Click += delegate
            {
                WakeIfSleeping();
                StopPatrol();
                if (_isPerchingOnAgy) ExitPerch();
                if (_screenDockedEdge != PeekEdge.None) UndockFromScreenEdge();
                _pet.TriggerDanceShow(8.5);
                SoundFx.Play(PetSoundKind.LevelUp);
                ChangeAffection(2, false, true);
                ShowSpeech("♪ 哈基米猫猫热舞时间！动次打次动次打次~ (♥+2)", 5.5);
            };
            menu.Items.Add(miQuickDance);

            _miPerchActiveNow = new MenuItem { Header = "趴在当前活跃窗口顶部 (任意应用)", IsCheckable = true, IsChecked = false };
            _miPerchActiveNow.Click += delegate { TogglePerchOnActiveWindow(); };
            menu.Items.Add(_miPerchActiveNow);

            _miLockPos = new MenuItem { Header = "锁定位置 (防误拖/不乱跑)", IsCheckable = true, IsChecked = _settings.LockPosition };
            _miLockPos.Click += delegate { SetLockPosition(_miLockPos.IsChecked); };
            menu.Items.Add(_miLockPos);

            _miFocusMode = new MenuItem { Header = "专注防误触模式 (半透明+鼠标穿透)", IsCheckable = true, IsChecked = false };
            _miFocusMode.Click += delegate { SetFocusPassThrough(_miFocusMode.IsChecked); };
            menu.Items.Add(_miFocusMode);

            _miPomodoro = new MenuItem { Header = "开始 25 分钟番茄钟" };
            _miPomodoro.Click += delegate { TogglePomodoro(); };
            menu.Items.Add(_miPomodoro);

            menu.Items.Add(new Separator());

            // 3. Group 1: Play & Performances
            MenuItem miPlay = new MenuItem { Header = "互动与表演" };

            MenuItem miPet = new MenuItem { Header = "摸摸头 (顺毛)" };
            miPet.Click += delegate { DoHeadPat(false); };
            miPlay.Items.Add(miPet);

            MenuItem miFeed = new MenuItem { Header = "投喂小鱼饼干 (滚轮)" };
            miFeed.Click += delegate { DoFeedSnack(); };
            miPlay.Items.Add(miFeed);

            MenuItem miSpin = new MenuItem { Header = "开心转圈跳 (双击)" };
            miSpin.Click += delegate { DoSpinJump(); };
            miPlay.Items.Add(miSpin);

            MenuItem miWalk = new MenuItem { Header = "出来散步巡逻" };
            miWalk.Click += delegate { StartPatrolWalkNow(); };
            miPlay.Items.Add(miWalk);

            _miChaseMode = new MenuItem { Header = "逗猫模式 (追鼠标)", IsCheckable = true, IsChecked = false };
            _miChaseMode.Click += delegate
            {
                _chaseMouseMode = _miChaseMode.IsChecked;
                if (!_chaseMouseMode) _pet.SetWalking(false, 1);
                ShowSpeech(_chaseMouseMode ? "喵呜！逗猫棒在哪里？本喵来抓啦！" : "呼~ 不追啦，歇会儿喵~", 3.2);
            };
            miPlay.Items.Add(_miChaseMode);

            MenuItem miHiss = new MenuItem { Header = "戳一下惹她哈气 (-2好感)" };
            miHiss.Click += delegate
            {
                ChangeAffection(-2, false, true);
                TriggerHiss("哈——！别戳本喵啦！！ (💔-2)", 4.0);
            };
            miPlay.Items.Add(miHiss);

            miPlay.Items.Add(new Separator());

            MenuItem miDemo = new MenuItem { Header = "动作预览" };
            AddDemoItem(miDemo, "从 AGY 边框探头偷瞄", delegate
            {
                _peekAnchorRatio = 0.24 + _rng.NextDouble() * 0.54;
                _peekEdgeRoll = _rng.Next(100);
                _peekDismissedThisTurn = false;
                _demoPeekUntilUtc = DateTime.UtcNow.AddSeconds(7.5);
                ShowSpeech("嘘…偷偷从边框后面探头看主人喵~", 4.0);
            });
            AddDemoItem(miDemo, "狂敲发光水晶键盘", delegate { _manualMood = PetMood.Coding; _manualOverrideUntilUtc = DateTime.UtcNow.AddSeconds(6.0); ShowSpeech("啪嗒啪嗒！全速敲代码中喵~", 4.5); });
            AddDemoItem(miDemo, "蜷起来打盹吐睡泡", delegate { _manualMood = PetMood.Sleepy; _manualOverrideUntilUtc = DateTime.UtcNow.AddSeconds(8.0); ShowSpeech("呼呼…先眯一会儿，摸我就醒哦 Zzz", 4.5); });
            AddDemoItem(miDemo, "掏放大镜找 Bug", delegate { _manualMood = PetMood.Searching; _manualOverrideUntilUtc = DateTime.UtcNow.AddSeconds(5.0); ShowSpeech("让我用四角星放大镜瞧瞧喵~", 4.5); });
            AddDemoItem(miDemo, "害羞捂脸", delegate { _pet.TriggerShyPoke(); ShowSpeech("唔姆…别一直盯着本喵看啦…", 3.0); });
            AddDemoItem(miDemo, "伸懒腰打哈欠", delegate { _pet.TriggerStretchWake(); ShowSpeech("哈啊——伸个大懒腰喵~", 3.0); });
            AddDemoItem(miDemo, "CPU 飙高冒汗扇风", delegate { _pet.TriggerOverloadAlert(); ShowSpeech("哇呀主机好烫！CPU 在疯狂轰鸣喵！", 4.0); });
            AddDemoItem(miDemo, "拿手柄陪玩游戏", delegate { _pet.TriggerGamingCheer(); ShowSpeech("手柄就位！带本喵一起上分喵~", 4.0); });
            AddDemoItem(miDemo, "抱小纸条收便签", delegate { _pet.TriggerHoldNote(); ShowSpeech("把文件或文字直接拖到本喵身上就能收好哦~", 4.0); });
            AddDemoItem(miDemo, "等你确认/审批强提醒", delegate { _manualMood = PetMood.WaitingConfirm; _manualOverrideUntilUtc = DateTime.UtcNow.AddSeconds(5.0); _pet.TriggerWaitingTap(); SoundFx.Play(PetSoundKind.Reminder); ShowSpeech("主人！Antigravity 正在等你确认/回复呢，点本喵立刻切回去喵~", 5.0); });
            miPlay.Items.Add(miDemo);

            menu.Items.Add(miPlay);

            // 4. Group 2: Unified AGY + System-Wide Sync & Sensing
            MenuItem miSync = new MenuItem { Header = "联动与感知" };

            MenuItem miFocusAgy = new MenuItem { Header = "切回 Antigravity 窗口" };
            miFocusAgy.Click += delegate { FocusAntigravityWindow(); };
            miSync.Items.Add(miFocusAgy);

            _miPerchNow = new MenuItem { Header = "趴在 AGY 窗口顶部", IsCheckable = true, IsChecked = false };
            _miPerchNow.Click += delegate { TogglePerchOnAgy(); };
            miSync.Items.Add(_miPerchNow);

            _miPeekOnWork = new MenuItem { Header = "干活时随机从 AGY 边框探头", IsCheckable = true, IsChecked = _settings.PeekOnWork };
            _miPeekOnWork.Click += delegate
            {
                _settings.PeekOnWork = _miPeekOnWork.IsChecked;
                if (!_settings.PeekOnWork) ExitPeekImmediate();
                _settings.Save();
            };
            miSync.Items.Add(_miPeekOnWork);

            _miPerchOnWindow = new MenuItem { Header = "待机时允许偶尔趴在 AGY 顶部", IsCheckable = true, IsChecked = _settings.PerchOnWindow };
            _miPerchOnWindow.Click += delegate
            {
                _settings.PerchOnWindow = _miPerchOnWindow.IsChecked;
                if (!_settings.PerchOnWindow) ExitPerch();
                _settings.Save();
            };
            miSync.Items.Add(_miPerchOnWindow);

            miSync.Items.Add(new Separator());

            _miMusicBeatSync = new MenuItem { Header = "听歌节拍热舞 (系统音频同步)", IsCheckable = true, IsChecked = _settings.MusicBeatSync };
            _miMusicBeatSync.Click += delegate
            {
                _settings.MusicBeatSync = _miMusicBeatSync.IsChecked;
                if (!_settings.MusicBeatSync) { _isMusicGrooving = false; _pet.SetMusicBeat(false, 0f); UpdateStatusBadge(_latestSnapshot); }
                _settings.Save();
            };
            miSync.Items.Add(_miMusicBeatSync);

            _miDesktopAppSync = new MenuItem { Header = "全应用感知 (游戏/视频/创作/护肝)", IsCheckable = true, IsChecked = _settings.DesktopAppSync };
            _miDesktopAppSync.Click += delegate
            {
                _settings.DesktopAppSync = _miDesktopAppSync.IsChecked;
                _settings.Save();
            };
            miSync.Items.Add(_miDesktopAppSync);

            _miHardwareAlert = new MenuItem { Header = "CPU / 内存高负载感应", IsCheckable = true, IsChecked = _settings.HardwareLoadAlert };
            _miHardwareAlert.Click += delegate
            {
                _settings.HardwareLoadAlert = _miHardwareAlert.IsChecked;
                _settings.Save();
            };
            miSync.Items.Add(_miHardwareAlert);

            _miClipboardRadar = new MenuItem { Header = "剪贴板报错雷达 (仅本地检测)", IsCheckable = true, IsChecked = _settings.ClipboardErrorRadar };
            _miClipboardRadar.Click += delegate
            {
                _settings.ClipboardErrorRadar = _miClipboardRadar.IsChecked;
                _settings.Save();
                ShowSpeech(_settings.ClipboardErrorRadar
                    ? "报错雷达已开启（仅本地检测，不联网不落盘）喵~"
                    : "剪贴板报错雷达已关闭喵~", 3.2);
            };
            miSync.Items.Add(_miClipboardRadar);

            _miWeatherEnabled = new MenuItem { Header = "本地天气播报 (免 API Key)", IsCheckable = true, IsChecked = _settings.WeatherEnabled };
            _miWeatherEnabled.Click += delegate
            {
                _settings.WeatherEnabled = _miWeatherEnabled.IsChecked;
                _settings.Save();
                if (_settings.WeatherEnabled)
                {
                    ShowSpeech("正在帮你查当地天气喵…", 2.8);
                    RefreshWeather(true, true);
                }
                else
                {
                    ShowSpeech("已关闭本地天气拉取喵~", 2.5);
                }
            };
            miSync.Items.Add(_miWeatherEnabled);

            miSync.Items.Add(new Separator());

            _miExitWithAgy = new MenuItem { Header = "随 Antigravity 关闭自动退出", IsCheckable = true, IsChecked = _settings.ExitWithAntigravity };
            _miExitWithAgy.Click += delegate
            {
                _settings.ExitWithAntigravity = _miExitWithAgy.IsChecked;
                _settings.Save();
            };
            miSync.Items.Add(_miExitWithAgy);

            menu.Items.Add(miSync);

            // 5. Group 3: Utility Helpers
            MenuItem miTools = new MenuItem { Header = "实用小助手" };

            MenuItem miPomoPick = new MenuItem { Header = "番茄钟定时" };
            AddDemoItem(miPomoPick, "15 分钟短冲刺", delegate { StartPomodoroMinutes(15); });
            AddDemoItem(miPomoPick, "25 分钟标准番茄钟", delegate { StartPomodoroMinutes(25); });
            AddDemoItem(miPomoPick, "45 分钟深度专注", delegate { StartPomodoroMinutes(45); });
            AddDemoItem(miPomoPick, "取消当前番茄钟", delegate { CancelPomodoro(); });
            miTools.Items.Add(miPomoPick);

            MenuItem miWater = new MenuItem { Header = "喝水/伸懒腰提醒间隔" };
            AddDemoItem(miWater, "关闭提醒", delegate { SetWaterReminderMinutes(0); });
            AddDemoItem(miWater, "每 30 分钟", delegate { SetWaterReminderMinutes(30); });
            AddDemoItem(miWater, "每 50 分钟 (默认)", delegate { SetWaterReminderMinutes(50); });
            AddDemoItem(miWater, "每 60 分钟", delegate { SetWaterReminderMinutes(60); });
            miTools.Items.Add(miWater);

            miTools.Items.Add(new Separator());

            MenuItem miMemo = new MenuItem { Header = "查看/复制随身小便签" };
            miMemo.Click += delegate
            {
                if (string.IsNullOrEmpty(_settings.SavedMemo))
                {
                    ShowSpeech("随身小便签还是空的~ 把文字或网址直接拖到本喵身上就行！", 3.8);
                }
                else
                {
                    try { Clipboard.SetText(_settings.SavedMemo); } catch { }
                    _pet.TriggerHoldNote();
                    string preview = _settings.SavedMemo.Length > 34 ? (_settings.SavedMemo.Substring(0, 34) + "…") : _settings.SavedMemo;
                    ShowSpeech("已复制小便签：「" + preview + "」", 4.5);
                }
            };
            miTools.Items.Add(miMemo);

            MenuItem miClearMemo = new MenuItem { Header = "清空随身小便签" };
            miClearMemo.Click += delegate
            {
                _settings.SavedMemo = "";
                _settings.Save();
                ShowSpeech("小便签已经清空啦喵~", 2.5);
            };
            miTools.Items.Add(miClearMemo);

            menu.Items.Add(miTools);

            // 6. Group 4: Appearance & Preferences
            MenuItem miPrefs = new MenuItem { Header = "外观与偏好" };

            MenuItem miScale = new MenuItem { Header = "桌宠大小" };
            AddDemoItem(miScale, "小 (80%)", delegate { SetPetScale(0.8); });
            AddDemoItem(miScale, "中 (100%)", delegate { SetPetScale(1.0); });
            AddDemoItem(miScale, "大 (125%)", delegate { SetPetScale(1.25); });
            miPrefs.Items.Add(miScale);

            _miSoundEnabled = new MenuItem { Header = "开启轻音效", IsCheckable = true, IsChecked = _settings.SoundEnabled };
            _miSoundEnabled.Click += delegate
            {
                SetSoundEnabled(_miSoundEnabled.IsChecked);
            };
            miPrefs.Items.Add(_miSoundEnabled);

            _miShowAccessory = new MenuItem { Header = "显示好感度专属光效/挂件", IsCheckable = true, IsChecked = _settings.ShowAffectionAccessory };
            _miShowAccessory.Click += delegate
            {
                _settings.ShowAffectionAccessory = _miShowAccessory.IsChecked;
                _pet.SetAffectionVisual(GetAffectionLevel(), _settings.ShowAffectionAccessory);
                _settings.Save();
            };
            miPrefs.Items.Add(_miShowAccessory);

            _miTopmost = new MenuItem { Header = "始终置顶", IsCheckable = true, IsChecked = _settings.Topmost };
            _miTopmost.Click += delegate
            {
                _settings.Topmost = _miTopmost.IsChecked;
                Topmost = _settings.Topmost;
                _settings.Save();
            };
            miPrefs.Items.Add(_miTopmost);

            _miShowBubble = new MenuItem { Header = "显示状态气泡", IsCheckable = true, IsChecked = _settings.ShowBubble };
            _miShowBubble.Click += delegate
            {
                _settings.ShowBubble = _miShowBubble.IsChecked;
                if (!_settings.ShowBubble) _bubbleBorder.Visibility = Visibility.Collapsed;
                else ShowSpeech(_latestSnapshot.StatusMessage, 4.0);
                _settings.Save();
            };
            miPrefs.Items.Add(_miShowBubble);

            _miAllowPatrol = new MenuItem { Header = "允许待机时桌面散步", IsCheckable = true, IsChecked = _settings.AllowPatrol };
            _miAllowPatrol.Click += delegate
            {
                _settings.AllowPatrol = _miAllowPatrol.IsChecked;
                if (!_settings.AllowPatrol) StopPatrol();
                _settings.Save();
            };
            miPrefs.Items.Add(_miAllowPatrol);

            _miFullscreenHide = new MenuItem { Header = "全屏游戏/视频时自动避让", IsCheckable = true, IsChecked = _settings.PauseOnFullscreen };
            _miFullscreenHide.Click += delegate
            {
                _settings.PauseOnFullscreen = _miFullscreenHide.IsChecked;
                _settings.Save();
            };
            miPrefs.Items.Add(_miFullscreenHide);

            _miSnapEdge = new MenuItem { Header = "拖近屏幕左右边缘自动磁吸探头", IsCheckable = true, IsChecked = _settings.SnapToScreenEdge };
            _miSnapEdge.Click += delegate
            {
                _settings.SnapToScreenEdge = _miSnapEdge.IsChecked;
                if (!_settings.SnapToScreenEdge && _screenDockedEdge != PeekEdge.None) UndockFromScreenEdge();
                _settings.Save();
            };
            miPrefs.Items.Add(_miSnapEdge);

            _miSkinsMenu = new MenuItem { Header = "切换皮肤包 (skins/)" };
            _miSkinsMenu.SubmenuOpened += delegate { PopulateSkinsSubmenu(); };
            PopulateSkinsSubmenu();
            miPrefs.Items.Add(_miSkinsMenu);

            miPrefs.Items.Add(new Separator());

            MenuItem miDockRight = new MenuItem { Header = "贴靠屏幕右边缘探头" };
            miDockRight.Click += delegate { DockToScreenEdge(PeekEdge.Left); };
            miPrefs.Items.Add(miDockRight);

            MenuItem miResetPos = new MenuItem { Header = "回到屏幕右下角" };
            miResetPos.Click += delegate
            {
                ExitPeekImmediate();
                ExitPerch();
                UndockFromScreenEdge();
                StopPatrol();
                _isAirborne = false;
                Rect wa = SystemParameters.WorkArea;
                Left = wa.Right - Width - 16;
                Top = GetGroundTop(wa);
                SaveCurrentPosition();
                ShowSpeech("回到右下角老位置啦喵~", 2.8);
            };
            miPrefs.Items.Add(miResetPos);

            menu.Items.Add(miPrefs);

            menu.Items.Add(new Separator());

            MenuItem miExit = new MenuItem { Header = "退出哈基米桌宠" };
            miExit.Click += delegate { Close(); };
            menu.Items.Add(miExit);

            ContextMenu = menu;
        }

        private void SetSoundEnabled(bool enabled)
        {
            _settings.SoundEnabled = enabled;
            SoundFx.Enabled = enabled;
            if (_miSoundEnabled != null) _miSoundEnabled.IsChecked = enabled;
            if (_traySoundItem != null) _traySoundItem.Checked = enabled;
            _settings.Save();
            if (enabled) SoundFx.Play(PetSoundKind.Pat);
        }

        private void SetLockPosition(bool locked)
        {
            _settings.LockPosition = locked;
            if (_miLockPos != null) _miLockPos.IsChecked = locked;
            if (_trayLockItem != null) _trayLockItem.Checked = locked;
            if (locked)
            {
                StopPatrol();
                _chaseMouseMode = false;
                if (_miChaseMode != null) _miChaseMode.IsChecked = false;
            }
            _settings.Save();
            ShowSpeech(locked ? "已锁定位置！不会被误拖也不会乱跑，摸头和右键照常可用喵~" : "位置已解锁，本喵又能自由溜达啦~", 3.2);
        }

        private void DockToScreenEdge(PeekEdge edge)
        {
            if (edge != PeekEdge.Left && edge != PeekEdge.Right) return;
            ExitPeekImmediate();
            ExitPerch();
            StopPatrol();
            _isAirborne = false;
            _screenDockedEdge = edge;
            Rect wa = SystemParameters.WorkArea;
            double scale = _settings.Scale;
            if (edge == PeekEdge.Left)
            {
                // Grips right edge of screen, peeking leftward
                Left = wa.Right - 251.5 * scale;
            }
            else
            {
                // Grips left edge of screen, peeking rightward
                Left = wa.Left - 28.0 * scale;
            }
            Top = Math.Max(wa.Top + 10, Math.Min(wa.Bottom - Height - 10, Top));
            _badgeBorder.Visibility = Visibility.Collapsed;
            _pet.SetPeekMode(edge, true);
            SoundFx.Play(PetSoundKind.Peek);
            ShowSpeech("磁吸贴边成功！不挡视线啦，长按可以把本喵拎回来喵~", 3.4);
        }

        private void UndockFromScreenEdge()
        {
            if (_screenDockedEdge == PeekEdge.None) return;
            _screenDockedEdge = PeekEdge.None;
            _pet.SetPeekMode(PeekEdge.None, false);
            _badgeBorder.Visibility = Visibility.Visible;
            Canvas.SetTop(_bubbleBorder, 6.0);
        }

        private void PopulateSkinsSubmenu()
        {
            if (_miSkinsMenu == null) return;
            _miSkinsMenu.Items.Clear();

            MenuItem miDef = new MenuItem { Header = "内置默认 (哈基米)", IsCheckable = true, IsChecked = string.IsNullOrEmpty(_settings.ActiveSkin) };
            miDef.Click += delegate
            {
                _settings.ActiveSkin = "";
                _settings.Save();
                _pet.ReloadSkin("");
                ShowSpeech("已切回原版哈基米皮肤喵~", 2.8);
            };
            _miSkinsMenu.Items.Add(miDef);

            string[] skins = HakimiSpriteControl.ListAvailableSkins();
            for (int i = 0; i < skins.Length; i++)
            {
                string skinName = skins[i];
                MenuItem mi = new MenuItem
                {
                    Header = skinName,
                    IsCheckable = true,
                    IsChecked = string.Equals(_settings.ActiveSkin, skinName, StringComparison.OrdinalIgnoreCase)
                };
                mi.Click += delegate
                {
                    _settings.ActiveSkin = skinName;
                    _settings.Save();
                    _pet.ReloadSkin(skinName);
                    ShowSpeech("换装皮肤「" + skinName + "」成功喵~", 3.0);
                };
                _miSkinsMenu.Items.Add(mi);
            }

            _miSkinsMenu.Items.Add(new Separator());
            MenuItem miOpenSkins = new MenuItem { Header = "打开 skins 文件夹 (放入自定义 PNG/雪碧图)" };
            miOpenSkins.Click += delegate
            {
                try
                {
                    string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "skins");
                    Directory.CreateDirectory(dir);
                    Process.Start("explorer.exe", dir);
                    ShowSpeech("在 skins\\新建文件夹 里放入同名 PNG 即可热加载换装喵~", 4.0);
                }
                catch { }
            };
            _miSkinsMenu.Items.Add(miOpenSkins);
        }

        private void ToggleDashboardCard()
        {
            if (_dashboardCard == null)
            {
                _dashboardCard = new DashboardCardWindow(delegate
                {
                    if (!_settings.WeatherEnabled)
                    {
                        _settings.WeatherEnabled = true;
                        if (_miWeatherEnabled != null) _miWeatherEnabled.IsChecked = true;
                        _settings.Save();
                    }
                    RefreshWeather(true, true);
                });
            }
            if (_dashboardCard.IsVisible)
            {
                _dashboardCard.Hide();
                return;
            }
            _settings.EnsureTodayStats();
            int lv = GetAffectionLevel();
            _dashboardCard.UpdateData(_settings, lv, GetAffectionTitle(lv), _satiety, _lastCpuPct, _lastRamPct, WeatherClient.Cached);
            PositionCompanionWindow(_dashboardCard, 290, 260);
            _dashboardCard.Show();
            _dashboardCard.Activate();
            if (_settings.WeatherEnabled && WeatherClient.Cached == null) RefreshWeather(false, false);
        }

        private void ToggleChatWindow()
        {
            if (_chatWindow == null)
            {
                _chatWindow = new ChatBarWindow(
                    _settings,
                    _llmClient,
                    delegate { return GetAffectionLevel(); },
                    delegate(string msg, bool isReply)
                    {
                        if (!isReply)
                        {
                            _manualMood = PetMood.Thinking;
                            _manualOverrideUntilUtc = DateTime.UtcNow.AddSeconds(12.0);
                            ShowSpeech(msg, 5.0);
                        }
                        else
                        {
                            _manualOverrideUntilUtc = DateTime.MinValue;
                            _pet.TriggerHeadPat(true);
                            SoundFx.Play(PetSoundKind.Pat);
                            ChangeAffection(1, false, true);
                            ShowSpeech(msg, 6.5);
                        }
                    });
            }
            if (_chatWindow.IsVisible)
            {
                _chatWindow.Hide();
                return;
            }
            PositionCompanionWindow(_chatWindow, 316, 260);
            _chatWindow.Show();
            _chatWindow.Activate();
            _chatWindow.FocusInput();
        }

        private void PositionCompanionWindow(Window panel, double estW, double estH)
        {
            Rect wa = SystemParameters.WorkArea;
            double x = Left - estW - 10;
            if (x < wa.Left + 8) x = Left + Width + 10;
            if (x + estW > wa.Right - 8) x = wa.Right - estW - 12;
            double y = Top;
            if (y + estH > wa.Bottom - 8) y = wa.Bottom - estH - 12;
            if (y < wa.Top + 8) y = wa.Top + 10;
            panel.Left = x;
            panel.Top = y;
        }

        private void RefreshWeather(bool force, bool announce)
        {
            WeatherClient.FetchAsync(_settings.WeatherCity, force, delegate(WeatherInfo info)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_dashboardCard != null && _dashboardCard.IsVisible)
                    {
                        int lv = GetAffectionLevel();
                        _dashboardCard.UpdateData(_settings, lv, GetAffectionTitle(lv), _satiety, _lastCpuPct, _lastRamPct, info);
                    }
                    if (announce && info != null)
                    {
                        ShowSpeech(string.Format("☀ {0} {1} {2}°C，{3}", info.City, info.Desc, info.TempC, info.Tip), 5.0);
                    }
                }));
            });
        }

        private static void AddDemoItem(MenuItem parent, string title, Action onClick)
        {
            MenuItem mi = new MenuItem { Header = title };
            mi.Click += delegate { onClick(); };
            parent.Items.Add(mi);
        }

        private void InitTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon
            {
                Text = "哈基米猫娘桌宠 (Antigravity 同步)",
                Icon = LoadTrayIcon(),
                Visible = true
            };

            Forms.ContextMenuStrip cms = new Forms.ContextMenuStrip();
            cms.Items.Add("显示并回到右下角", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    StopPatrol();
                    _hiddenForFullscreen = false;
                    Show();
                    Rect wa = SystemParameters.WorkArea;
                    Left = wa.Right - Width - 16;
                    Top = GetGroundTop(wa);
                    SaveCurrentPosition();
                    Activate();
                }));
            });
            cms.Items.Add("投喂小鱼饼干", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { Show(); DoFeedSnack(); }));
            });
            cms.Items.Add("和哈基米聊天 (AI)", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { Show(); ToggleChatWindow(); }));
            });
            cms.Items.Add("今日战绩与天气卡片", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { Show(); ToggleDashboardCard(); }));
            });
            cms.Items.Add("切回 Antigravity", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { FocusAntigravityWindow(); }));
            });
            _trayLockItem = new Forms.ToolStripMenuItem("锁定位置 (防误拖)");
            _trayLockItem.Checked = _settings.LockPosition;
            _trayLockItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { SetLockPosition(!_settings.LockPosition); }));
            };
            cms.Items.Add(_trayLockItem);
            _trayPomodoroItem = new Forms.ToolStripMenuItem("开始 25 分钟番茄钟");
            _trayPomodoroItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { TogglePomodoro(); }));
            };
            cms.Items.Add(_trayPomodoroItem);
            _traySoundItem = new Forms.ToolStripMenuItem("开启轻音效");
            _traySoundItem.Checked = _settings.SoundEnabled;
            _traySoundItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { SetSoundEnabled(!_settings.SoundEnabled); }));
            };
            cms.Items.Add(_traySoundItem);
            _trayFocusItem = new Forms.ToolStripMenuItem("专注防误触模式 (鼠标穿透)");
            _trayFocusItem.CheckOnClick = false;
            _trayFocusItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { SetFocusPassThrough(!_focusPassThrough); }));
            };
            cms.Items.Add(_trayFocusItem);
            cms.Items.Add("退出", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate { Close(); }));
            });
            _trayIcon.ContextMenuStrip = cms;
            _trayIcon.DoubleClick += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _hiddenForFullscreen = false;
                    Show();
                    DoSpinJump();
                }));
            };
        }

        private static System.Drawing.Icon LoadTrayIcon()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("hakimi.ico"))
                {
                    if (s != null) return new System.Drawing.Icon(s);
                }
            }
            catch { }
            try
            {
                return System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName);
            }
            catch
            {
                return System.Drawing.SystemIcons.Application;
            }
        }

        private void SetPetScale(double scale)
        {
            _settings.Scale = scale;
            _rootScale.ScaleX = scale;
            _rootScale.ScaleY = scale;
            Width = 280 * scale;
            Height = 320 * scale;
            Rect wa = SystemParameters.WorkArea;
            Top = Math.Min(Top, GetGroundTop(wa));
            Left = Math.Max(wa.Left, Math.Min(wa.Right - Width, Left));
            _settings.Save();
            ShowSpeech(string.Format("变身 {0}% 大小喵~", (int)(scale * 100)), 2.5);
        }

        private void SaveCurrentPosition()
        {
            _settings.Left = Left;
            _settings.Top = Top;
            _settings.HasSavedPosition = true;
            _settings.Save();
        }

        private int GetAffectionLevel()
        {
            int a = _settings.Affection;
            if (a >= 120) return 4;
            if (a >= 60) return 3;
            if (a >= 25) return 2;
            return 1;
        }

        private static string GetAffectionTitle(int level)
        {
            switch (level)
            {
                case 4: return "灵魂共鸣猫娘";
                case 3: return "贴心粘人精";
                case 2: return "熟悉搭档";
                default: return "戒备小猫";
            }
        }

        private void ChangeAffection(int delta, bool fed, bool announceLevelChange)
        {
            int oldLv = GetAffectionLevel();
            _settings.Affection = Math.Max(0, Math.Min(200, _settings.Affection + delta));
            if (fed) _settings.TotalSnacksFed++;
            int newLv = GetAffectionLevel();
            UpdateAffectionMenuText();
            _settings.Save();

            if (announceLevelChange && newLv != oldLv)
            {
                _pet.SetAffectionVisual(newLv, _settings.ShowAffectionAccessory);
                if (newLv > oldLv)
                {
                    SoundFx.Play(PetSoundKind.LevelUp);
                    _pet.TriggerSpinJump();
                    ShowSpeech(string.Format("好感度升到 Lv.{0}「{1}」啦！解锁更多亲密互动与专属光效喵~", newLv, GetAffectionTitle(newLv)), 4.8);
                }
                else
                {
                    ShowSpeech(string.Format("呜…好感度降回 Lv.{0}「{1}」了…要温柔对本喵嘛…", newLv, GetAffectionTitle(newLv)), 4.5);
                }
            }
            else
            {
                _pet.SetAffectionVisual(newLv, _settings.ShowAffectionAccessory);
            }
        }

        private void UpdateAffectionMenuText()
        {
            if (_miAffectionInfo == null) return;
            int level = GetAffectionLevel();
            int satPct = (int)Math.Round(_satiety);
            _miAffectionInfo.Header = string.Format(
                "♥ Lv.{0} {1} (好感:{2} | 饱腹:{3}% | 投喂:{4})",
                level, GetAffectionTitle(level), _settings.Affection, satPct, _settings.TotalSnacksFed);
        }

        private bool WakeIfSleeping()
        {
            PetMood cur = (DateTime.UtcNow < _manualOverrideUntilUtc) ? _manualMood : _latestSnapshot.Mood;
            if (cur == PetMood.Sleepy && DateTime.UtcNow > _wokeFromSleepUntilUtc)
            {
                _manualOverrideUntilUtc = DateTime.MinValue;
                _wokeFromSleepUntilUtc = DateTime.UtcNow.AddSeconds(90.0);
                _pet.TriggerStretchWake();
                ShowSpeech("唔姆…揉揉眼睛，本喵睡醒啦！有什么吩咐喵？", 3.8);
                return true;
            }
            return false;
        }

        private void DoHeadPat(bool gentleRub)
        {
            if (WakeIfSleeping()) return;
            StopPatrol();

            int lv = GetAffectionLevel();
            int oldLv = lv;
            int gain = gentleRub ? 1 : 2;
            ChangeAffection(gain, false, true);
            bool leveled = (GetAffectionLevel() != oldLv);
            if (!leveled) SoundFx.Play(PetSoundKind.Pat);

            if (lv == 1)
            {
                _pet.TriggerShyPoke();
                if (!leveled)
                {
                    string[] l1 = new string[]
                    {
                        "哼…别随便摸本喵头啦… (♥+" + gain + ")",
                        "虽然还不算熟…但毛发给你顺一下也行… (♥+" + gain + ")"
                    };
                    ShowSpeech(l1[_rng.Next(l1.Length)], 3.0);
                }
            }
            else if (lv == 2)
            {
                _pet.TriggerHeadPat(gentleRub);
                if (!leveled)
                {
                    string[] l2 = new string[]
                    {
                        "呼噜呼噜~ 摸耳朵好舒服喵~ (♥+" + gain + ")",
                        "能量充满！随时帮搭档干活喵！ (♥+" + gain + ")"
                    };
                    ShowSpeech(l2[_rng.Next(l2.Length)], 3.0);
                }
            }
            else
            {
                _pet.TriggerHeadPat(gentleRub);
                if (lv == 4 && !gentleRub && _rng.Next(100) < 30)
                {
                    _pet.TriggerSpinJump();
                }
                if (!leveled)
                {
                    string[] l34 = new string[]
                    {
                        "蹭蹭主人手心~ 呆毛都开心翘起来啦！(♥+" + gain + ")",
                        "最喜欢贴着主人了喵~ 永远不分开！(♥+" + gain + ")",
                        "呼噜呼噜~ 主人摸得本喵快融化啦~(♥+" + gain + ")"
                    };
                    ShowSpeech(l34[_rng.Next(l34.Length)], 3.2);
                }
            }
        }

        private void DoFeedSnack()
        {
            WakeIfSleeping();
            StopPatrol();

            if (_satiety >= 92.0)
            {
                _pet.TriggerFullRefuse();
                int oldLv = GetAffectionLevel();
                ChangeAffection(-1, false, true);
                if (GetAffectionLevel() == oldLv)
                {
                    string[] fullLines = new string[]
                    {
                        "嗝~ 都说吃撑啦还要硬塞… (💔-1)",
                        "小肚皮要炸开啦！真的吃不下嘛~ (💔-1)"
                    };
                    ShowSpeech(fullLines[_rng.Next(fullLines.Length)], 3.4);
                }
                return;
            }

            _satiety = Math.Min(100.0, _satiety + 28.0);
            _pet.TriggerEatSnack();
            SoundFx.Play(PetSoundKind.Eat);
            int prevLv = GetAffectionLevel();
            ChangeAffection(4, true, true);
            if (GetAffectionLevel() == prevLv)
            {
                if (prevLv == 4 && _rng.Next(100) < 40)
                {
                    ShowSpeech(string.Format("主人亲手喂的星星鱼干最甜啦~ 爱你喵！(♥+4 | 饱腹 {0}%)", (int)Math.Round(_satiety)), 3.6);
                }
                else
                {
                    string[] lines = new string[]
                    {
                        "啊呜！小鱼饼干香香脆脆真好吃喵！！ (♥+4)",
                        "嚼嚼嚼~ 腮帮子塞得满满的，幸福喵~ (♥+4)",
                        string.Format("吃饱干活更有劲啦！(♥+4 | 饱腹 {0}%)", (int)Math.Round(_satiety))
                    };
                    ShowSpeech(lines[_rng.Next(lines.Length)], 3.4);
                }
            }
        }

        private void DoSpinJump()
        {
            WakeIfSleeping();
            StopPatrol();
            _pet.TriggerSpinJump();
            SoundFx.Play(PetSoundKind.Jump);
            int oldLv = GetAffectionLevel();
            ChangeAffection(2, false, true);
            if (GetAffectionLevel() == oldLv)
            {
                string[] lines = new string[]
                {
                    "嘿咻！哈基米华丽 360° 转圈圈~ (♥+2)",
                    "芜湖！反重力起飞成功喵！！ (♥+2)",
                    "哒哒！满分落地~ (♥+2)"
                };
                ShowSpeech(lines[_rng.Next(lines.Length)], 3.0);
            }
        }

        private void TriggerHiss(string msg, double seconds)
        {
            StopPatrol();
            _manualMood = PetMood.Hissing;
            _manualOverrideUntilUtc = DateTime.UtcNow.AddSeconds(seconds);
            _pet.TriggerHissBurst();
            SoundFx.Play(PetSoundKind.Hiss);
            ShowSpeech(msg, seconds);
        }

        private void FocusAntigravityWindow()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("Antigravity");
                for (int i = 0; i < procs.Length; i++)
                {
                    IntPtr h = procs[i].MainWindowHandle;
                    if (h != IntPtr.Zero)
                    {
                        ShowWindow(h, 9); // SW_RESTORE
                        SetForegroundWindow(h);
                        ShowSpeech("已帮主人切回 Antigravity 窗口喵~", 2.5);
                        break;
                    }
                }
                for (int i = 0; i < procs.Length; i++) procs[i].Dispose();
            }
            catch { }
        }

        private void StartPatrolWalkNow()
        {
            if (_isAirborne) return;
            Rect wa = SystemParameters.WorkArea;
            double minX = wa.Left + 20;
            double maxX = Math.Max(minX + 40, wa.Right - Width - 20);
            double span = 180 + _rng.Next(0, 260);
            bool goLeft = (Left > (minX + maxX) * 0.5) ? (_rng.Next(100) < 75) : (_rng.Next(100) < 25);
            double target = goLeft ? (Left - span) : (Left + span);
            _patrolTargetX = Math.Max(minX, Math.Min(maxX, target));
            if (Math.Abs(_patrolTargetX - Left) < 40) return;

            _isPatrolling = true;
            _pet.SetWalking(true, _patrolTargetX - Left);
        }

        private void StopPatrol()
        {
            if (_isPatrolling)
            {
                _isPatrolling = false;
                _pet.SetWalking(false, 1);
            }
            _patrolIdleClock = 0;
        }

        private void OnPetMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount >= 2)
            {
                _mouseDownPending = false;
                if (!_inPeekSession) DoSpinJump();
                else _pet.TriggerPeekSpotted();
                e.Handled = true;
                return;
            }

            // Do NOT enter drag immediately! Wait for long-press so clicks/double-clicks/peeking never conflict.
            _mouseDownPending = true;
            _mouseDownUtc = DateTime.UtcNow;
            _dragStartOffset = e.GetPosition(this);
            _mouseDownPetPt = e.GetPosition(_pet);
            _velX = 0;
            _velY = 0;
            _shakeEnergy = 0;
            _pet.CaptureMouse();
            e.Handled = true;
        }

        private void BeginLongPressDrag()
        {
            _mouseDownPending = false;
            if (_settings.LockPosition)
            {
                ShowSpeech("当前已锁定位置防误拖啦，右键菜单可随时解锁喵~", 2.8);
                return;
            }
            StopPatrol();
            if (_isPerchingOnAgy) ExitPerch();
            bool pulledFromDock = (_screenDockedEdge != PeekEdge.None);
            if (pulledFromDock) UndockFromScreenEdge();
            bool pulledFromPeek = (_inPeekSession || _pet.IsPeeking);
            if (pulledFromPeek)
            {
                _peekDismissedThisTurn = true;
                _currentTurnMode = WorkAccompanyMode.StayAndWork;
                _peekSuppressedUntilUtc = DateTime.UtcNow.AddSeconds(35.0);
                ExitPeekImmediate();
            }
            _isAirborne = false;
            _isDragging = true;
            _lastScreenX = Left;
            _lastScreenY = Top;
            _pet.SetDragging(true, 0);
            ShowSpeech(pulledFromPeek ? "好嘛好嘛，那本喵乖乖待在这儿陪你~" : "诶？被长按拎起来啦喵！", 2.4);
        }

        private bool TryGetCursorDip(out double dipX, out double dipY)
        {
            dipX = 0; dipY = 0;
            POINT pt;
            if (!GetCursorPos(out pt)) return false;
            double sx = 1.0, sy = 1.0;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                Matrix m = src.CompositionTarget.TransformFromDevice;
                sx = m.M11; sy = m.M22;
            }
            dipX = pt.X * sx;
            dipY = pt.Y * sy;
            return true;
        }

        private void OnPetMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging)
            {
                double cx, cy;
                if (TryGetCursorDip(out cx, out cy))
                {
                    double newLeft = cx - _dragStartOffset.X;
                    double newTop = cy - _dragStartOffset.Y;
                    double dx = newLeft - _lastScreenX;
                    double dy = newTop - _lastScreenY;
                    _velX = _velX * 0.55 + dx * 26.0;
                    _velY = _velY * 0.55 + dy * 26.0;
                    _lastScreenX = newLeft;
                    _lastScreenY = newTop;
                    Left = newLeft;
                    Top = newTop;
                    _pet.SetDragging(true, dx);

                    _shakeEnergy = _shakeEnergy * 0.92 + Math.Abs(dx);
                    if (Math.Abs(dx) > 6.5)
                    {
                        ShowSpeech(_shakeEnergy > 145 ? "哇啊要转晕了啦！！轻点晃喵！！" : "放本喵下来啦喵！！", 2.0);
                    }
                }
                return;
            }

            if (_mouseDownPending)
            {
                // Still waiting for long-press threshold; ignore small click jitters
                return;
            }

            // Gentle stroke over head wakes sleeping cat or rubs her head!
            System.Windows.Point local = e.GetPosition(_pet);
            if (!_inPeekSession && local.Y >= 15 && local.Y <= 105 && local.X >= 45 && local.X <= 195)
            {
                if (_lastHoverX >= 0)
                {
                    _rubAccum += Math.Abs(local.X - _lastHoverX);
                    if (_rubAccum > 130 && (DateTime.UtcNow - _lastRubTriggerUtc).TotalSeconds > 1.8)
                    {
                        _rubAccum = 0;
                        _lastRubTriggerUtc = DateTime.UtcNow;
                        DoHeadPat(true);
                    }
                }
                _lastHoverX = local.X;
            }
            else
            {
                _lastHoverX = -1;
                _rubAccum = 0;
            }
        }

        private void OnPetMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_pet.IsMouseCaptured) _pet.ReleaseMouseCapture();

            if (_mouseDownPending && !_isDragging)
            {
                _mouseDownPending = false;
                HandleZoneClick(_mouseDownPetPt);
                return;
            }

            if (!_isDragging) return;
            _isDragging = false;
            _pet.SetDragging(false, 0);

            Rect wa = SystemParameters.WorkArea;
            double maxGroundY = GetGroundTop(wa);

            // Magnetic screen-edge docking when dragged close to left/right edge of screen!
            if (_settings.SnapToScreenEdge)
            {
                double scale = _settings.Scale;
                double bodyCenterX = Left + Width * 0.5;
                if (Left <= wa.Left - 24 * scale || bodyCenterX <= wa.Left + 52 * scale)
                {
                    _shakeEnergy = 0;
                    DockToScreenEdge(PeekEdge.Right);
                    return;
                }
                if (Left + Width >= wa.Right + 24 * scale || bodyCenterX >= wa.Right - 52 * scale)
                {
                    _shakeEnergy = 0;
                    DockToScreenEdge(PeekEdge.Left);
                    return;
                }
            }

            // Settle gently within a small range below release point (NOT all the way to screen bottom!)
            double speed = Math.Sqrt(_velX * _velX + _velY * _velY);
            double dropRange = (speed > 240.0) ? Math.Min(90.0, 32.0 + speed * 0.055) : 22.0;
            _landingTargetY = Math.Max(wa.Top, Math.Min(maxGroundY, Top + dropRange));

            _isAirborne = true;
            _velX = Math.Max(-950, Math.Min(950, _velX * 0.72));
            _velY = Math.Max(-450, Math.Min(450, _velY * 0.45));
            _pet.SetAirborne(true, _velX);

            if (_shakeEnergy > 155)
            {
                _pet.TriggerDizzy();
                int oldLv = GetAffectionLevel();
                ChangeAffection(-4, false, true);
                if (GetAffectionLevel() == oldLv)
                {
                    ShowSpeech("晕乎乎…坏主人别这么甩本喵啦… (💔-4)", 3.2);
                }
            }
            _shakeEnergy = 0;
        }

        private void HandleZoneClick(System.Windows.Point localPt)
        {
            int lv = GetAffectionLevel();

            if (_inPeekSession && _pet.IsPeeking)
            {
                if (_latestSnapshot.Mood == PetMood.Happy)
                {
                    FocusAntigravityWindow();
                    _pet.TriggerSpinJump();
                    return;
                }
                if (lv >= 3)
                {
                    _pet.TriggerShyPoke();
                    ChangeAffection(1, false, true);
                    ShowSpeech("被主人抓住偷看啦~ 那本喵就光明正大陪着你！(♥+1)", 3.2);
                }
                else
                {
                    _pet.TriggerPeekSpotted();
                    string[] peekLines = new string[]
                    {
                        "哇被发现啦！>///< 本喵只是在偷偷监工！",
                        "嘘…别戳啦，马上就好喵~",
                        "偷偷探头看主人有没有摸鱼喵~"
                    };
                    ShowSpeech(peekLines[_rng.Next(peekLines.Length)], 3.0);
                }
                return;
            }

            // Clicking waiting-confirm or happy cat jumps straight to Antigravity!
            if (_latestSnapshot.Mood == PetMood.WaitingConfirm)
            {
                FocusAntigravityWindow();
                _pet.TriggerWaitingTap();
                return;
            }
            if (_latestSnapshot.Mood == PetMood.Happy)
            {
                FocusAntigravityWindow();
                _pet.TriggerSpinJump();
                return;
            }

            if (WakeIfSleeping()) return;

            DateTime now = DateTime.UtcNow;
            if ((now - _lastClickUtc).TotalSeconds < 1.15) _rapidClickCount++;
            else _rapidClickCount = 1;
            _lastClickUtc = now;

            int hissLimit = (lv == 1) ? 3 : 5;
            if (_rapidClickCount >= hissLimit)
            {
                _rapidClickCount = 0;
                if (lv >= 4)
                {
                    _pet.TriggerShyPoke();
                    ShowSpeech("好啦好啦别戳了，本喵举白旗投降~", 3.2);
                }
                else
                {
                    int penalty = (lv == 1) ? -5 : -4;
                    int oldLv = lv;
                    ChangeAffection(penalty, false, true);
                    string hissMsg = (lv == 1)
                        ? "哈——！跟你不熟别乱戳！！ (💔-5)"
                        : "哈——！戳太快了超雄警告！！ (💔-4)";
                    TriggerHiss(GetAffectionLevel() == oldLv ? hissMsg : "哈——！", 3.8);
                }
                return;
            }

            // Pose-aware hit zones (sitting/lying poses sit lower in the 240x240 frame)
            string pose = _pet.CurrentPoseCategory;
            double headBottom = (pose == "lying") ? 135 : (pose == "sitting" ? 112 : 98);
            double bodyBottom = (pose == "lying") ? 195 : (pose == "sitting" ? 182 : 168);

            if (localPt.Y < headBottom)
            {
                DoHeadPat(false);
            }
            else if (localPt.Y < bodyBottom)
            {
                _pet.TriggerShyPoke();
                ChangeAffection(1, false, true);
                string[] lines = new string[]
                {
                    "唔姆…别戳脸蛋啦，本喵会害羞的喵… (♥+1)",
                    "脸都红成苹果啦 >///< (♥+1)",
                    "泡泡袖软乎乎的，只给摸一下哦~ (♥+1)"
                };
                ShowSpeech(lines[_rng.Next(lines.Length)], 3.0);
            }
            else
            {
                if (lv >= 3)
                {
                    _pet.TriggerShyPoke();
                    ChangeAffection(1, false, true);
                    ShowSpeech("讨厌啦~ 尾巴只准主人碰一下下哦 (♥+1)", 3.0);
                }
                else
                {
                    _pet.TriggerTailStartle();
                    int oldLv = lv;
                    ChangeAffection(-2, false, true);
                    if (GetAffectionLevel() == oldLv)
                    {
                        string[] lines = new string[]
                        {
                            "哇呀！！不许偷袭本喵尾巴喵！！ (💔-2)",
                            "喵呜！尾巴毛都吓得炸起来啦！！ (💔-2)"
                        };
                        ShowSpeech(lines[_rng.Next(lines.Length)], 3.0);
                    }
                }
            }
        }

        private void OnPetMouseWheel(object sender, MouseWheelEventArgs e)
        {
            DoFeedSnack();
            e.Handled = true;
        }

        private void OnPetMouseEnter(object sender, MouseEventArgs e)
        {
            _lastHoverX = -1;
            _rubAccum = 0;
            if (_settings.ShowBubble && !string.IsNullOrEmpty(_latestSnapshot.StatusMessage) && DateTime.UtcNow > _bubbleHideUtc)
            {
                ShowSpeech(_latestSnapshot.StatusMessage, 2.8);
            }
        }

        private void OnPetMouseLeave(object sender, MouseEventArgs e)
        {
            _lastHoverX = -1;
            _rubAccum = 0;
        }

        private void OnSnapshotUpdated(SyncSnapshot snap)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                bool agyAlive = snap.AntigravityRunning || snap.LanguageServerRunning;
                if (agyAlive)
                {
                    _hasSeenAntigravityAlive = true;
                    _agyOfflineSinceUtc = DateTime.MinValue;
                }
                else if (_settings.ExitWithAntigravity && _hasSeenAntigravityAlive)
                {
                    if (_agyOfflineSinceUtc == DateTime.MinValue)
                    {
                        _agyOfflineSinceUtc = DateTime.UtcNow;
                        ShowSpeech("Antigravity 关闭啦，本喵也一起收工拜拜~", 2.5);
                    }
                    else if ((DateTime.UtcNow - _agyOfflineSinceUtc).TotalSeconds >= 2.2)
                    {
                        Close();
                        return;
                    }
                }

                PetMood prevMood = _latestSnapshot.Mood;
                _latestSnapshot = snap;

                if (snap.Mood != PetMood.Idle) StopPatrol();

                DateTime now = DateTime.UtcNow;
                _settings.EnsureTodayStats();
                if (snap.SessionCodingOps > _lastSessionCodingOps)
                {
                    _settings.TodayCodingOps += (snap.SessionCodingOps - _lastSessionCodingOps);
                    _lastSessionCodingOps = snap.SessionCodingOps;
                }
                if (snap.SessionCommandOps > _lastSessionCommandOps)
                {
                    _settings.TodayCommandOps += (snap.SessionCommandOps - _lastSessionCommandOps);
                    _lastSessionCommandOps = snap.SessionCommandOps;
                }

                if (now > _manualOverrideUntilUtc)
                {
                    // Waiting-for-user / approval alert!
                    if (snap.WaitingSerial != _lastWaitingSerial)
                    {
                        _lastWaitingSerial = snap.WaitingSerial;
                        _lastWaitingRemindUtc = now;
                        SoundFx.Play(PetSoundKind.Reminder);
                        _pet.TriggerWaitingTap();
                        ShowSpeech("主人！Antigravity 正在等你确认/回复呢，点本喵立刻切回去喵~", 7.0);
                    }
                    // Completion event with task title + affection bonus + chime!
                    else if (snap.CompletionSerial != _lastCompletionSerial)
                    {
                        _lastCompletionSerial = snap.CompletionSerial;
                        _settings.TodayTasksDone++;
                        int oldLv = GetAffectionLevel();
                        ChangeAffection(1, false, true);
                        if (GetAffectionLevel() == oldLv)
                        {
                            SoundFx.Play(PetSoundKind.Done);
                            if (snap.IsLongTurnCompletion) _pet.TriggerSpinJump();
                            string suffix = (oldLv >= 3) ? "辛苦啦主人~ 点本喵查看 (♥+1)" : "点本喵查看~ (♥+1)";
                            string prefix = snap.IsLongTurnCompletion ? "长任务圆满完工！" : "";
                            string doneMsg = string.IsNullOrEmpty(snap.TaskTitle)
                                ? (prefix + "搞定啦！" + suffix)
                                : string.Format("{0}「{1}」搞定啦！{2}", prefix, snap.TaskTitle, suffix);
                            ShowSpeech(doneMsg, snap.IsLongTurnCompletion ? 7.5 : 6.5);
                        }
                    }
                    else if (snap.ErrorSerial != _lastErrorSerial)
                    {
                        _lastErrorSerial = snap.ErrorSerial;
                        _settings.TodayErrorsCaught++;
                        _settings.Save();
                        ShowSpeech(snap.StatusMessage, 5.0);
                    }
                    else if (snap.Mood != prevMood)
                    {
                        // Throttle routine tool-switching chatter (min 8s gap) so she isn't spammy!
                        bool isWorkSwitch = (snap.Mood == PetMood.Thinking || snap.Mood == PetMood.Coding || snap.Mood == PetMood.RunningCommand || snap.Mood == PetMood.Searching);
                        if (!isWorkSwitch || (now - _lastAutoToolSpeechUtc).TotalSeconds >= 8.0)
                        {
                            if (isWorkSwitch) _lastAutoToolSpeechUtc = now;
                            ShowSpeech(snap.StatusMessage, 3.8);
                        }
                    }
                }

                UpdateStatusBadge(snap);
                UpdateSyncHeaderText();
            }));
        }

        private void UpdateSyncHeaderText()
        {
            if (_miSyncInfo == null) return;
            _miSyncInfo.Header = string.Format(
                "AGY:{0} | CPU {1}% | 内存 {2}%",
                _latestSnapshot.AntigravityRunning ? "在线" : "离线",
                _lastCpuPct,
                _lastRamPct);
        }

        private void OnAnimationTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double dt = (now - _lastTickUtc).TotalSeconds;
            if (dt > 0.1) dt = 0.016;
            _lastTickUtc = now;

            // Slow 1.2s checks: satiety digestion, fullscreen game auto-hide, sitting reminder
            _slowCheckClock += dt;
            if (_slowCheckClock >= 1.2)
            {
                _slowCheckClock = 0;
                if (_satiety > 0)
                {
                    _satiety = Math.Max(0, _satiety - 0.65); // digests ~32% per minute
                    UpdateAffectionMenuText();
                }
                CheckFullscreenGame();
                SampleDesktopWideSync(now);
                // Track daily companion minutes & refresh DashboardCard if open
                if ((now - _lastCompanionMinuteUtc).TotalSeconds >= 60.0)
                {
                    _lastCompanionMinuteUtc = now;
                    _settings.EnsureTodayStats();
                    _settings.TodayCompanionMinutes++;
                    _settings.Save();
                }
                if (_latestSnapshot.Mood == PetMood.WaitingConfirm && (now - _lastWaitingRemindUtc).TotalSeconds >= 25.0)
                {
                    _lastWaitingRemindUtc = now;
                    SoundFx.Play(PetSoundKind.Reminder);
                    _pet.TriggerWaitingTap();
                    ShowSpeech("还在等你点确认呢主人~ 点我切回 Antigravity 喵！", 5.0);
                }
                if (_dashboardCard != null && _dashboardCard.IsVisible)
                {
                    int lv = GetAffectionLevel();
                    _dashboardCard.UpdateData(_settings, lv, GetAffectionTitle(lv), _satiety, _lastCpuPct, _lastRamPct, WeatherClient.Cached);
                }
                if (_pomodoroActive)
                {
                    if (now >= _pomodoroEndUtc)
                    {
                        _pomodoroActive = false;
                        if (_miPomodoro != null) _miPomodoro.Header = "开始 25 分钟番茄钟";
                        if (_trayPomodoroItem != null) _trayPomodoroItem.Text = "开始 25 分钟番茄钟";
                        SoundFx.Play(PetSoundKind.Reminder);
                        _pet.TriggerSpinJump();
                        ShowSpeech("叮咚！25 分钟番茄钟结束啦，休息 5 分钟喝口水喵~", 6.5);
                    }
                    UpdateStatusBadge(_latestSnapshot);
                }
                if (_settings.WaterReminderMinutes > 0 && now >= _nextStretchReminderUtc && Visibility == Visibility.Visible && !_isDragging)
                {
                    _nextStretchReminderUtc = now.AddMinutes(_settings.WaterReminderMinutes);
                    SoundFx.Play(PetSoundKind.Reminder);
                    _pet.TriggerStretchWake();
                    ShowSpeech("陪主人忙好久啦~ 起来伸个懒腰喝口水吧喵！", 5.5);
                }
            }

            if (Visibility != Visibility.Visible) return;

            // Check long-press threshold for dragging (260ms normal, 340ms when peeking so clicks never detach her!)
            if (_mouseDownPending && !_isDragging)
            {
                if (Mouse.LeftButton == MouseButtonState.Released)
                {
                    _mouseDownPending = false;
                }
                else
                {
                    double holdMs = (now - _mouseDownUtc).TotalMilliseconds;
                    double thresholdMs = _inPeekSession ? 340.0 : 260.0;
                    if (holdMs >= thresholdMs)
                    {
                        BeginLongPressDrag();
                    }
                }
            }

            Rect wa = SystemParameters.WorkArea;
            double groundTop = GetGroundTop(wa);

            // Gentle bounded drop physics: settles near the release position instead of plunging to screen bottom
            if (_isAirborne && !_isDragging)
            {
                _velY += 1650.0 * dt;
                _velX *= Math.Pow(0.18, dt);
                Left += _velX * dt;
                Top += _velY * dt;

                double minX = wa.Left;
                double maxX = wa.Right - Width;
                if (Left < minX) { Left = minX; _velX = Math.Abs(_velX) * 0.5; }
                else if (Left > maxX) { Left = maxX; _velX = -Math.Abs(_velX) * 0.5; }
                if (Top < wa.Top) { Top = wa.Top; _velY = Math.Abs(_velY) * 0.35; }

                double floorY = Math.Min(groundTop, _landingTargetY);
                _pet.SetAirborne(true, _velX);

                if (Top >= floorY)
                {
                    Top = floorY;
                    if (Math.Abs(_velY) > 220.0)
                    {
                        _velY = -Math.Abs(_velY) * 0.28;
                        _velX *= 0.55;
                    }
                    else
                    {
                        _velX = 0;
                        _velY = 0;
                        _isAirborne = false;
                        _pet.SetAirborne(false, 0);
                        SaveCurrentPosition();
                    }
                }
            }

            PetMood effectiveMood = (now < _manualOverrideUntilUtc) ? _manualMood : _latestSnapshot.Mood;
            if (effectiveMood == PetMood.Sleepy && now < _wokeFromSleepUntilUtc)
            {
                effectiveMood = PetMood.Idle;
            }

            // Real-time 60Hz system audio beat groove when AGY is idle!
            if (_settings.MusicBeatSync && effectiveMood == PetMood.Idle && !_inPeekSession && !_isPerchingOnAgy && !_isDragging && !_isAirborne)
            {
                bool musicNow;
                float peak = _desktopMonitor.SampleAudioPeak(out musicNow);
                _pet.SetMusicBeat(musicNow, peak);
                if (musicNow != _isMusicGrooving)
                {
                    _isMusicGrooving = musicNow;
                    UpdateStatusBadge(_latestSnapshot);
                }
            }
            else if (_isMusicGrooving)
            {
                _isMusicGrooving = false;
                _pet.SetMusicBeat(false, 0f);
                UpdateStatusBadge(_latestSnapshot);
            }

            // Peek sneakily from behind Antigravity window border while working!
            UpdateAgyBorderPeek(now, effectiveMood, wa);
            UpdateAgyWindowPerch(now, effectiveMood, wa);

            // Tease / chase-cursor mode OR autonomous patrol walk (paused while peeking or perching)
            double curDipX, curDipY;
            bool gotCursor = TryGetCursorDip(out curDipX, out curDipY);

            if (!_isDragging && !_isAirborne && !_inPeekSession && !_returningFromPeek && !_isPerchingOnAgy && _screenDockedEdge == PeekEdge.None && !_settings.LockPosition && _chaseMouseMode && gotCursor && effectiveMood != PetMood.Offline)
            {
                StopPatrol();
                double targetX = Math.Max(wa.Left + 10, Math.Min(wa.Right - Width - 10, curDipX - Width * 0.5));
                double diff = targetX - Left;
                if (Math.Abs(diff) > 36)
                {
                    double step = 175.0 * _pet.WalkStrideSpeedFactor * dt;
                    Left += (diff > 0 ? Math.Min(step, diff) : Math.Max(-step, diff));
                    _pet.SetWalking(true, diff);
                }
                else
                {
                    _pet.SetWalking(false, 1);
                }
            }
            else if (!_isDragging && !_isAirborne && !_inPeekSession && !_returningFromPeek && !_isPerchingOnAgy && _screenDockedEdge == PeekEdge.None && !_settings.LockPosition && _settings.AllowPatrol && effectiveMood == PetMood.Idle && !_pet.IsPerformingAction)
            {
                if (_isPatrolling)
                {
                    double diff = _patrolTargetX - Left;
                    double step = 88.0 * _pet.WalkStrideSpeedFactor * dt;
                    if (Math.Abs(diff) <= step)
                    {
                        Left = _patrolTargetX;
                        StopPatrol();
                        SaveCurrentPosition();
                        _nextPatrolSeconds = 18.0 + _rng.NextDouble() * 20.0;
                        if (_rng.Next(2) == 0) _pet.TriggerCuriousLook();
                    }
                    else
                    {
                        Left += (diff > 0 ? step : -step);
                        _pet.SetWalking(true, diff);
                    }
                }
                else
                {
                    _patrolIdleClock += dt;
                    if (_patrolIdleClock >= _nextPatrolSeconds)
                    {
                        _patrolIdleClock = 0;
                        _nextPatrolSeconds = 20.0 + _rng.NextDouble() * 22.0;
                        StartPatrolWalkNow();
                    }
                }
            }
            else if (_isPatrolling)
            {
                StopPatrol();
            }

            // Subtle non-mirrored lean toward mouse cursor when idle
            if (!_isDragging && !_isAirborne && !_isPatrolling && !_chaseMouseMode && gotCursor && effectiveMood == PetMood.Idle)
            {
                double cx = Left + Width * 0.5;
                _pet.SetLeanDirection((curDipX - cx) / 360.0);
            }

            _pet.SetMood(effectiveMood);
            _pet.Tick(dt);

            if (_settings.ShowBubble && _bubbleBorder.Visibility == Visibility.Visible && now > _bubbleHideUtc)
            {
                double fade = _bubbleBorder.Opacity - dt * 1.8;
                if (fade <= 0)
                {
                    _bubbleBorder.Opacity = 0;
                    _bubbleBorder.Visibility = Visibility.Collapsed;
                }
                else
                {
                    _bubbleBorder.Opacity = fade;
                }
            }
        }

        private void UpdateAgyBorderPeek(DateTime now, PetMood mood, Rect wa)
        {
            if (_isDragging || _isAirborne || _chaseMouseMode || _settings.LockPosition || _screenDockedEdge != PeekEdge.None) return;

            bool isWorkingMood = (mood == PetMood.Thinking || mood == PetMood.Coding || mood == PetMood.RunningCommand || mood == PetMood.Searching || mood == PetMood.Worried);
            bool demoActive = now < _demoPeekUntilUtc;

            // Detect new working turn -> randomly roll accompany behavior based on affection level!
            if (isWorkingMood && !_wasWorkingTurn)
            {
                _wasWorkingTurn = true;
                _peekDismissedThisTurn = false;
                _midTurnPeekChecked = false;
                _workTurnStartUtc = now;

                if (_settings.PeekOnWork && now >= _peekSuppressedUntilUtc)
                {
                    int lv = GetAffectionLevel();
                    int peekChance = (lv == 1) ? 20 : ((lv == 2) ? 40 : ((lv == 3) ? 50 : 55));
                    int roll = _rng.Next(100);
                    if (roll < peekChance)
                    {
                        _currentTurnMode = WorkAccompanyMode.PeekBorder;
                        _peekAnchorRatio = 0.24 + _rng.NextDouble() * 0.54;
                        _peekEdgeRoll = _rng.Next(100);
                    }
                    else if (roll < peekChance + 15)
                    {
                        _currentTurnMode = WorkAccompanyMode.WanderBriefly;
                        StartPatrolWalkNow();
                        _currentTurnMode = WorkAccompanyMode.StayAndWork;
                    }
                    else
                    {
                        _currentTurnMode = WorkAccompanyMode.StayAndWork;
                    }
                }
                else
                {
                    _currentTurnMode = WorkAccompanyMode.StayAndWork;
                }
            }
            else if (!isWorkingMood && mood != PetMood.Happy)
            {
                _wasWorkingTurn = false;
                _peekDismissedThisTurn = false;
                _currentTurnMode = WorkAccompanyMode.StayAndWork;
            }

            // Long-task surprise: if staying put > 18s on a long task, 30% chance to sneak a mid-turn peek
            if (isWorkingMood && _currentTurnMode == WorkAccompanyMode.StayAndWork && !_midTurnPeekChecked &&
                !_peekDismissedThisTurn && _settings.PeekOnWork && now >= _peekSuppressedUntilUtc &&
                (now - _workTurnStartUtc).TotalSeconds >= 18.0)
            {
                _midTurnPeekChecked = true;
                if (_rng.Next(100) < 30)
                {
                    _currentTurnMode = WorkAccompanyMode.PeekBorder;
                    _peekAnchorRatio = 0.24 + _rng.NextDouble() * 0.54;
                    _peekEdgeRoll = _rng.Next(100);
                }
            }

            bool keepForCelebrate = (_inPeekSession && mood == PetMood.Happy);
            bool autoPeekAllowed = _settings.PeekOnWork && !_peekDismissedThisTurn && now >= _peekSuppressedUntilUtc &&
                                   ((isWorkingMood && _currentTurnMode == WorkAccompanyMode.PeekBorder) || keepForCelebrate);
            bool wantPeek = demoActive || autoPeekAllowed;

            if (wantPeek)
            {
                // Real-time 60Hz border tracking (fast DWM query on cached HWND, re-enumerates every 500ms)
                Rect r;
                _hasAgyRect = TryGetAntigravityWindowRect(out r);
                if (_hasAgyRect) _cachedAgyRect = r;

                if (!_hasAgyRect && !demoActive)
                {
                    if (_inPeekSession) BeginExitPeek();
                    return;
                }

                if (!_inPeekSession)
                {
                    StopPatrol();
                    if (_isPerchingOnAgy) ExitPerch();
                    _prePeekLeft = Left;
                    _prePeekTop = Top;
                    _inPeekSession = true;
                    _returningFromPeek = false;
                    _badgeBorder.Visibility = Visibility.Collapsed;
                    SoundFx.Play(PetSoundKind.Peek);
                }

                double scale = _settings.Scale;
                PeekEdge edge;
                double targetLeft;
                double targetTop;

                if (_hasAgyRect)
                {
                    Rect agy = _cachedAgyRect;
                    bool canTop = (agy.Top - wa.Top >= 95 * scale);
                    bool canRight = (wa.Right - agy.Right >= 90 * scale);
                    bool canLeft = (agy.Left - wa.Left >= 90 * scale);

                    // Pick available edge with mild randomness so it doesn't always stick to the exact same spot
                    if (canTop && (!canRight && !canLeft || _peekEdgeRoll < 65))
                    {
                        edge = PeekEdge.Top;
                        double minAnchorLeft = agy.Left - 24.0 * scale;
                        double maxAnchorLeft = Math.Max(minAnchorLeft, agy.Right - Width + 24.0 * scale);
                        double desiredLeft = agy.Left + agy.Width * _peekAnchorRatio - 140.0 * scale;
                        targetLeft = Math.Max(wa.Left, Math.Min(wa.Right - Width, Math.Max(minAnchorLeft, Math.Min(maxAnchorLeft, desiredLeft))));
                        targetTop = agy.Top - 283.5 * scale;
                    }
                    else if (canRight && (!canLeft || _peekEdgeRoll < 85))
                    {
                        edge = PeekEdge.Right;
                        targetLeft = agy.Right - 28.0 * scale;
                        double ratioY = 0.16 + (_peekAnchorRatio - 0.24) * 0.65;
                        double minY = agy.Top - 42.0 * scale;
                        double maxY = Math.Max(minY, agy.Bottom - 265.0 * scale);
                        double desiredY = agy.Top + agy.Height * ratioY - 120.0 * scale;
                        targetTop = Math.Max(wa.Top - 45.0 * scale, Math.Min(wa.Bottom - Height + 20.0 * scale, Math.Max(minY, Math.Min(maxY, desiredY))));
                    }
                    else if (canLeft)
                    {
                        edge = PeekEdge.Left;
                        targetLeft = agy.Left - 251.5 * scale;
                        double ratioY = 0.16 + (_peekAnchorRatio - 0.24) * 0.65;
                        double minY = agy.Top - 42.0 * scale;
                        double maxY = Math.Max(minY, agy.Bottom - 265.0 * scale);
                        double desiredY = agy.Top + agy.Height * ratioY - 120.0 * scale;
                        targetTop = Math.Max(wa.Top - 45.0 * scale, Math.Min(wa.Bottom - Height + 20.0 * scale, Math.Max(minY, Math.Min(maxY, desiredY))));
                    }
                    else
                    {
                        // AGY is maximized: sneakily peek inward from the right edge of the screen!
                        edge = PeekEdge.Left;
                        targetLeft = wa.Right - 251.5 * scale;
                        double ratioY = 0.22 + (_peekAnchorRatio - 0.24) * 0.70;
                        targetTop = Math.Max(wa.Top + 40, Math.Min(wa.Bottom - Height - 20, wa.Top + wa.Height * ratioY));
                    }
                }
                else
                {
                    edge = PeekEdge.Left;
                    targetLeft = wa.Right - 251.5 * scale;
                    targetTop = wa.Top + wa.Height * 0.30;
                }

                Left = targetLeft;
                Top = targetTop;
                _pet.SetPeekMode(edge, true);

                double bubbleY = (Top < wa.Top) ? Math.Min(90.0, (wa.Top - Top) / scale + 6.0) : 6.0;
                Canvas.SetTop(_bubbleBorder, bubbleY);

                // Lv.1/Lv.2 duck shyly when cursor approaches; Lv.3/Lv.4 trust the user and stay peeking!
                double cxDip, cyDip;
                if (GetAffectionLevel() <= 2 && !_mouseDownPending && TryGetCursorDip(out cxDip, out cyDip))
                {
                    double headX = Left + 140.0 * scale;
                    double headY = Top + 140.0 * scale;
                    double distToHead = Math.Sqrt(Math.Pow(cxDip - headX, 2) + Math.Pow(cyDip - headY, 2));
                    _pet.SetPeekCursorNear(distToHead < 115.0 * scale);
                }
                else
                {
                    _pet.SetPeekCursorNear(false);
                }
            }
            else if (_inPeekSession)
            {
                BeginExitPeek();
            }
            else if (_returningFromPeek && !_pet.IsPeeking)
            {
                _returningFromPeek = false;
                _badgeBorder.Visibility = Visibility.Visible;
                Canvas.SetTop(_bubbleBorder, 6.0);
                double restoreX = (_prePeekLeft >= 0) ? _prePeekLeft : (wa.Right - Width - 16);
                double restoreY = (_prePeekTop >= 0) ? _prePeekTop : GetGroundTop(wa);
                Left = Math.Max(wa.Left, Math.Min(wa.Right - Width, restoreX));
                Top = Math.Max(wa.Top, Math.Min(GetGroundTop(wa), restoreY));
            }
        }

        private void BeginExitPeek()
        {
            _inPeekSession = false;
            _returningFromPeek = true;
            _pet.SetPeekMode(_pet.ActivePeekEdge, false);
        }

        private void ExitPeekImmediate()
        {
            _demoPeekUntilUtc = DateTime.MinValue;
            _inPeekSession = false;
            _returningFromPeek = false;
            _pet.SetPeekMode(PeekEdge.None, false);
            _badgeBorder.Visibility = Visibility.Visible;
            Canvas.SetTop(_bubbleBorder, 6.0);
        }

        private void TogglePerchOnAgy()
        {
            if (_isPerchingOnAgy && _perchCustomHwnd == IntPtr.Zero)
            {
                ExitPerch();
                Rect wa = SystemParameters.WorkArea;
                Left = wa.Right - Width - 16;
                Top = GetGroundTop(wa);
                ShowSpeech("跳下来啦喵~", 2.4);
                return;
            }
            Rect agy;
            if (!TryGetAntigravityWindowRect(out agy))
            {
                if (_miPerchNow != null) _miPerchNow.IsChecked = false;
                ShowSpeech("没找到展开的 Antigravity 窗口喵~", 2.8);
                return;
            }
            ExitPeekImmediate();
            StopPatrol();
            _isAirborne = false;
            _perchCustomHwnd = IntPtr.Zero;
            _isPerchingOnAgy = true;
            _perchAnchorRatio = 0.62 + _rng.NextDouble() * 0.16;
            _pet.SetPerching(true);
            if (_miPerchNow != null) _miPerchNow.IsChecked = true;
            if (_miPerchActiveNow != null) _miPerchActiveNow.IsChecked = false;
            SoundFx.Play(PetSoundKind.Jump);
            ShowSpeech("嘿咻！坐到 AGY 窗口顶上晃腿陪你干活喵~", 3.4);
        }

        private void TogglePerchOnActiveWindow()
        {
            if (_isPerchingOnAgy && _perchCustomHwnd != IntPtr.Zero)
            {
                ExitPerch();
                Rect wa = SystemParameters.WorkArea;
                Left = wa.Right - Width - 16;
                Top = GetGroundTop(wa);
                ShowSpeech("从窗口顶上跳下来啦喵~", 2.4);
                return;
            }
            IntPtr target = _desktopMonitor.LastExternalHwnd;
            Rect winRect;
            if (target == IntPtr.Zero || !TryGetWindowRectDip(target, out winRect))
            {
                if (_miPerchActiveNow != null) _miPerchActiveNow.IsChecked = false;
                ShowSpeech("先点一下你想让本喵趴上去的窗口，再点这里喵~", 3.4);
                return;
            }
            ExitPeekImmediate();
            StopPatrol();
            _isAirborne = false;
            _perchCustomHwnd = target;
            _isPerchingOnAgy = true;
            _perchAnchorRatio = 0.62 + _rng.NextDouble() * 0.16;
            _pet.SetPerching(true);
            if (_miPerchActiveNow != null) _miPerchActiveNow.IsChecked = true;
            if (_miPerchNow != null) _miPerchNow.IsChecked = false;
            SoundFx.Play(PetSoundKind.Jump);
            string app = string.IsNullOrEmpty(_desktopMonitor.LastExternalApp) ? "当前窗口" : _desktopMonitor.LastExternalApp;
            ShowSpeech("嘿咻！坐到「" + app + "」顶上陪你啦喵~", 3.4);
        }

        private void ExitPerch()
        {
            if (!_isPerchingOnAgy) return;
            _isPerchingOnAgy = false;
            _perchCustomHwnd = IntPtr.Zero;
            _pet.SetPerching(false);
            if (_miPerchNow != null) _miPerchNow.IsChecked = false;
            if (_miPerchActiveNow != null) _miPerchActiveNow.IsChecked = false;
            Canvas.SetTop(_bubbleBorder, 6.0);
        }

        private void UpdateAgyWindowPerch(DateTime now, PetMood mood, Rect wa)
        {
            if (!_isPerchingOnAgy) return;
            if (_isDragging || _isAirborne || _inPeekSession || _chaseMouseMode)
            {
                ExitPerch();
                return;
            }
            // Real-time 60Hz tracking on either AGY or ANY chosen active desktop window!
            Rect r;
            bool ok = (_perchCustomHwnd != IntPtr.Zero)
                ? TryGetWindowRectDip(_perchCustomHwnd, out r)
                : TryGetAntigravityWindowRect(out r);
            if (!ok)
            {
                ExitPerch();
                return;
            }
            double scale = _settings.Scale;
            Rect targetRect = r;
            // Stay safely within window top border and avoid blocking top-right close/minimize buttons (~145px)
            double minLeft = targetRect.Left + 20.0 * scale - 40.0 * scale;
            double maxLeft = Math.Max(minLeft, targetRect.Right - 145.0 - 180.0 * scale);
            double desiredLeft = targetRect.Left + targetRect.Width * _perchAnchorRatio - 140.0 * scale;
            Left = Math.Max(wa.Left, Math.Min(wa.Right - Width, Math.Max(minLeft, Math.Min(maxLeft, desiredLeft))));

            // Sitting hips/skirt in perch.png are at y=241.5 in window DIPs; ears top is at y=68.9 DIPs.
            double exactSeatTop = targetRect.Top - 241.5 * scale;
            double minVisibleTop = wa.Top - 64.0 * scale;
            Top = Math.Max(minVisibleTop, Math.Min(wa.Bottom - Height, exactSeatTop));

            double bubbleY = (Top < wa.Top) ? Math.Min(80.0, (wa.Top - Top) / scale + 6.0) : 6.0;
            Canvas.SetTop(_bubbleBorder, bubbleY);
        }

        private bool TryGetWindowRectDip(IntPtr h, out Rect dipRect)
        {
            dipRect = Rect.Empty;
            if (h == IntPtr.Zero) return false;
            try
            {
                if (!IsWindowVisible(h) || IsIconic(h)) return false;
                RECT r;
                int hr = DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT)));
                if (hr != 0 && !GetWindowRect(h, out r)) return false;
                if ((r.Right - r.Left) < 260 || (r.Bottom - r.Top) < 160) return false;

                double scaleX = 1.0, scaleY = 1.0;
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    Matrix m = src.CompositionTarget.TransformFromDevice;
                    scaleX = m.M11;
                    scaleY = m.M22;
                }
                dipRect = new Rect(
                    r.Left * scaleX,
                    r.Top * scaleY,
                    (r.Right - r.Left) * scaleX,
                    (r.Bottom - r.Top) * scaleY);
                return true;
            }
            catch { return false; }
        }

        private void SampleDesktopWideSync(DateTime now)
        {
            DesktopContextSnapshot dctx = _desktopMonitor.SampleSlowContext();
            _lastCpuPct = dctx.CpuPercent;
            _lastRamPct = dctx.RamPercent;
            UpdateSyncHeaderText();

            bool agyIdle = (_latestSnapshot.Mood == PetMood.Idle || _latestSnapshot.Mood == PetMood.Sleepy || _latestSnapshot.Mood == PetMood.Offline);

            // 1. CPU / RAM High Load Alert
            if (_settings.HardwareLoadAlert && Visibility == Visibility.Visible && !_isDragging &&
                (dctx.IsCpuHigh || dctx.IsRamHigh) && (now - _lastHardwareAlertUtc).TotalSeconds > 50.0)
            {
                _lastHardwareAlertUtc = now;
                _pet.TriggerOverloadAlert();
                SoundFx.Play(PetSoundKind.Reminder);
                if (dctx.IsCpuHigh)
                {
                    ShowSpeech(string.Format("主机在全力轰鸣！CPU 冲到 {0}% 啦，本喵给你扇风降温喵！", dctx.CpuPercent), 4.8);
                }
                else
                {
                    ShowSpeech(string.Format("内存已经占用 {0}% 啦，要不要关掉几个不用的标签页喵？", dctx.RamPercent), 4.8);
                }
            }

            // 2. Active Window App Context (Gaming return / Video teasing / Creative cheering / Late-night care)
            if (_settings.DesktopAppSync)
            {
                if (dctx.Scene == DesktopScene.Gaming)
                {
                    _wasInGamingScene = true;
                }
                else if (_wasInGamingScene && Visibility == Visibility.Visible && !_hiddenForFullscreen)
                {
                    _wasInGamingScene = false;
                    _pet.TriggerGamingCheer();
                    SoundFx.Play(PetSoundKind.Jump);
                    ShowSpeech("刚打完游戏回来啦！这把战绩怎么样，顺利撤离/上分没喵？", 5.0);
                }
                else if (agyIdle && Visibility == Visibility.Visible && !_isDragging)
                {
                    if (dctx.Scene == DesktopScene.VideoBrowsing && (now - _lastVideoTeaseUtc).TotalSeconds > 110.0)
                    {
                        _lastVideoTeaseUtc = now;
                        _pet.TriggerCuriousLook();
                        ShowSpeech("抓到主人摸鱼看视频啦~ 本喵也凑过来一起看喵！", 4.0);
                    }
                    else if (dctx.Scene == DesktopScene.Creative && (now - _lastCreativeCheerUtc).TotalSeconds > 140.0)
                    {
                        _lastCreativeCheerUtc = now;
                        ShowSpeech("创作模式启动！本喵乖乖在旁边给大师加油喵~", 3.8);
                    }
                }

                // Late-night health care (00:00 - 05:00)
                int hour = DateTime.Now.Hour;
                if (hour >= 0 && hour < 5 && Visibility == Visibility.Visible && (now - _lastLateNightCareUtc).TotalMinutes >= 45.0)
                {
                    _lastLateNightCareUtc = now;
                    ShowSpeech("已经深夜啦喵…忙完这阵早点去睡觉护肝哦~", 5.0);
                }
            }

            // 3. Optional Local-Only Clipboard Error Radar (OFF by default)
            if (_settings.ClipboardErrorRadar && Visibility == Visibility.Visible && (now - _lastClipboardAlertUtc).TotalSeconds > 15.0)
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        string txt = Clipboard.GetText();
                        if (!string.IsNullOrEmpty(txt) && txt.Length <= 8000)
                        {
                            string sig = txt.Length + ":" + (txt.Length > 48 ? txt.Substring(0, 48) : txt);
                            if (sig != _lastClipboardHash)
                            {
                                _lastClipboardHash = sig;
                                bool looksLikeError =
                                    txt.IndexOf("Traceback (most recent call last)", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    txt.IndexOf("Exception:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    txt.IndexOf("Unhandled", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    txt.IndexOf("TypeError:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    txt.IndexOf("SyntaxError:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    txt.IndexOf("NullReferenceException", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    txt.IndexOf("fatal:", StringComparison.OrdinalIgnoreCase) >= 0;
                                if (looksLikeError)
                                {
                                    _lastClipboardAlertUtc = now;
                                    _pet.TriggerOverloadAlert();
                                    SoundFx.Play(PetSoundKind.Peek);
                                    ShowSpeech("嗅到报错日志的味道！点本喵切回 Antigravity 一起修 Bug 喵~", 5.2);
                                }
                            }
                        }
                    }
                }
                catch { }
            }
        }

        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText))
            {
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void OnWindowDrop(object sender, DragEventArgs e)
        {
            try
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null && files.Length > 0)
                    {
                        string path = files[0];
                        FileInfo fi = new FileInfo(path);
                        if (fi.Exists)
                        {
                            try { Clipboard.SetText(path); } catch { }
                            string ext = (fi.Extension ?? "").ToLowerInvariant();
                            double kb = Math.Round(fi.Length / 1024.0, 1);
                            _pet.TriggerHoldNote();
                            SoundFx.Play(PetSoundKind.Eat);
                            ChangeAffection(1, false, true);

                            if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                            {
                                try
                                {
                                    using (System.Drawing.Image img = System.Drawing.Image.FromFile(path))
                                    {
                                        ShowSpeech(string.Format("收到图片「{0}」({1}×{2}, {3}KB)！路径已复制喵~", fi.Name, img.Width, img.Height, kb), 4.8);
                                        return;
                                    }
                                }
                                catch { }
                            }
                            else if ((ext == ".cs" || ext == ".py" || ext == ".js" || ext == ".ts" || ext == ".json" || ext == ".md" || ext == ".txt" || ext == ".html" || ext == ".css") && fi.Length < 2097152)
                            {
                                try
                                {
                                    int lines = File.ReadAllLines(path).Length;
                                    ShowSpeech(string.Format("收到「{0}」({1}行, {2}KB)！路径已复制喵~", fi.Name, lines, kb), 4.8);
                                    return;
                                }
                                catch { }
                            }
                            ShowSpeech(string.Format("收到文件「{0}」({1}KB)！路径已帮你复制到剪贴板喵~", fi.Name, kb), 4.5);
                        }
                    }
                }
                else if (e.Data.GetDataPresent(DataFormats.UnicodeText))
                {
                    string txt = e.Data.GetData(DataFormats.UnicodeText) as string;
                    if (!string.IsNullOrEmpty(txt))
                    {
                        txt = txt.Trim();
                        if (txt.Length > 1000) txt = txt.Substring(0, 1000);
                        _settings.SavedMemo = txt;
                        _settings.Save();
                        _pet.TriggerHoldNote();
                        SoundFx.Play(PetSoundKind.Pat);
                        ChangeAffection(1, false, true);
                        ShowSpeech("小纸条收好啦！右键「全桌面联动 → 查看/复制随身小便签」随时取用喵~", 4.6);
                    }
                }
            }
            catch { }
        }

        private void SetFocusPassThrough(bool enabled)
        {
            _focusPassThrough = enabled;
            if (_miFocusMode != null) _miFocusMode.IsChecked = enabled;
            if (_trayFocusItem != null) _trayFocusItem.Checked = enabled;
            Opacity = enabled ? 0.48 : 1.0;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                    if (enabled) exStyle |= WS_EX_TRANSPARENT;
                    else exStyle &= ~WS_EX_TRANSPARENT;
                    SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
                }
            }
            catch { }
            if (enabled)
            {
                ShowSpeech("已开启专注防误触模式（半透明+穿透），右键托盘图标可关闭喵~", 4.2);
            }
            else
            {
                ShowSpeech("专注模式关闭，本喵回来陪你玩啦！", 2.8);
            }
        }

        private void TogglePomodoro()
        {
            if (_pomodoroActive) CancelPomodoro();
            else StartPomodoroMinutes(25);
        }

        private void StartPomodoroMinutes(int minutes)
        {
            _pomodoroActive = true;
            _pomodoroEndUtc = DateTime.UtcNow.AddMinutes(minutes);
            if (_miPomodoro != null) _miPomodoro.Header = "取消当前番茄钟";
            if (_trayPomodoroItem != null) _trayPomodoroItem.Text = "取消当前番茄钟";
            SoundFx.Play(PetSoundKind.Pat);
            UpdateStatusBadge(_latestSnapshot);
            ShowSpeech(string.Format("{0} 分钟番茄钟启动！一起专注冲刺喵~", minutes), 3.4);
        }

        private void CancelPomodoro()
        {
            if (!_pomodoroActive)
            {
                ShowSpeech("当前没有进行中的番茄钟喵~", 2.2);
                return;
            }
            _pomodoroActive = false;
            if (_miPomodoro != null) _miPomodoro.Header = "开始 25 分钟番茄钟";
            if (_trayPomodoroItem != null) _trayPomodoroItem.Text = "开始 25 分钟番茄钟";
            UpdateStatusBadge(_latestSnapshot);
            ShowSpeech("番茄钟已取消喵~", 2.4);
        }

        private void SetWaterReminderMinutes(int minutes)
        {
            _settings.WaterReminderMinutes = minutes;
            _settings.Save();
            _nextStretchReminderUtc = (minutes > 0) ? DateTime.UtcNow.AddMinutes(minutes) : DateTime.MaxValue;
            ShowSpeech(minutes > 0
                ? string.Format("好哒！每 {0} 分钟提醒主人喝水伸懒腰喵~", minutes)
                : "已关闭喝水/伸懒腰定时提醒喵~", 3.0);
        }

        private bool TryGetAntigravityWindowRect(out Rect dipRect)
        {
            dipRect = Rect.Empty;
            try
            {
                DateTime now = DateTime.UtcNow;
                RECT bestRect = new RECT();
                bool gotRect = false;

                // Fast path: 60Hz direct DWM query on cached HWND without EnumWindows overhead!
                if (_trackedAgyHwnd != IntPtr.Zero && (now - _lastAgyEnumUtc).TotalMilliseconds < 500)
                {
                    if (IsWindowVisible(_trackedAgyHwnd) && !IsIconic(_trackedAgyHwnd))
                    {
                        int hr = DwmGetWindowAttribute(_trackedAgyHwnd, 9, out bestRect, Marshal.SizeOf(typeof(RECT)));
                        if (hr == 0 || GetWindowRect(_trackedAgyHwnd, out bestRect))
                        {
                            if ((bestRect.Right - bestRect.Left) >= 300 && (bestRect.Bottom - bestRect.Top) >= 200)
                            {
                                gotRect = true;
                            }
                        }
                    }
                }

                if (!gotRect)
                {
                    _lastAgyEnumUtc = now;
                    Process[] procs = Process.GetProcessesByName("Antigravity");
                    System.Collections.Generic.HashSet<uint> agyPids = new System.Collections.Generic.HashSet<uint>();
                    for (int i = 0; i < procs.Length; i++)
                    {
                        agyPids.Add((uint)procs[i].Id);
                        procs[i].Dispose();
                    }
                    if (agyPids.Count == 0)
                    {
                        _trackedAgyHwnd = IntPtr.Zero;
                        return false;
                    }

                    IntPtr fgHwnd = GetForegroundWindow();
                    IntPtr bestHwnd = IntPtr.Zero;
                    long bestScore = -1;

                    EnumWindows(delegate(IntPtr h, IntPtr l)
                    {
                        if (!IsWindowVisible(h) || IsIconic(h)) return true;
                        uint pid;
                        GetWindowThreadProcessId(h, out pid);
                        if (!agyPids.Contains(pid)) return true;

                        RECT r;
                        int hr = DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(RECT)));
                        if (hr != 0 && !GetWindowRect(h, out r)) return true;
                        long w = r.Right - r.Left;
                        long ht = r.Bottom - r.Top;
                        if (w < 300 || ht < 200) return true;

                        long score = w * ht + (h == fgHwnd ? 100000000L : 0L);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestHwnd = h;
                            bestRect = r;
                        }
                        return true;
                    }, IntPtr.Zero);

                    _trackedAgyHwnd = bestHwnd;
                    if (bestHwnd == IntPtr.Zero) return false;
                }

                double scaleX = 1.0, scaleY = 1.0;
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    Matrix m = src.CompositionTarget.TransformFromDevice;
                    scaleX = m.M11;
                    scaleY = m.M22;
                }
                dipRect = new Rect(
                    bestRect.Left * scaleX,
                    bestRect.Top * scaleY,
                    (bestRect.Right - bestRect.Left) * scaleX,
                    (bestRect.Bottom - bestRect.Top) * scaleY);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void CheckFullscreenGame()
        {
            if (!_settings.PauseOnFullscreen)
            {
                if (_hiddenForFullscreen)
                {
                    _hiddenForFullscreen = false;
                    Show();
                }
                return;
            }

            bool fsApp = IsOtherFullscreenAppActive();
            if (fsApp && !_hiddenForFullscreen && Visibility == Visibility.Visible)
            {
                _hiddenForFullscreen = true;
                Hide();
            }
            else if (!fsApp && _hiddenForFullscreen)
            {
                _hiddenForFullscreen = false;
                bool agyAlive = _latestSnapshot.AntigravityRunning || _latestSnapshot.LanguageServerRunning;
                if (!_settings.HideWhenOffline || agyAlive)
                {
                    Show();
                }
            }
        }

        private bool IsOtherFullscreenAppActive()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;

                StringBuilder cls = new StringBuilder(64);
                GetClassName(fg, cls, 64);
                string cn = cls.ToString();
                if (cn == "Progman" || cn == "WorkerW" || cn == "Shell_TrayWnd") return false;

                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == (uint)Process.GetCurrentProcess().Id) return false;

                RECT r;
                if (!GetWindowRect(fg, out r)) return false;

                Forms.Screen scr = Forms.Screen.FromHandle(fg);
                System.Drawing.Rectangle b = scr.Bounds;
                bool coversScreen = (r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom);
                if (!coversScreen) return false;

                using (Process p = Process.GetProcessById((int)pid))
                {
                    string pn = p.ProcessName ?? "";
                    if (pn.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        pn.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void UpdateStatusBadge(SyncSnapshot snap)
        {
            string label;
            Color color;
            switch (snap.Mood)
            {
                case PetMood.Coding:
                    label = "● 敲代码中";
                    color = Color.FromRgb(125, 205, 255);
                    break;
                case PetMood.RunningCommand:
                    label = "● 跑命令中";
                    color = Color.FromRgb(108, 240, 200);
                    break;
                case PetMood.Searching:
                    label = "● 查资料中";
                    color = Color.FromRgb(155, 215, 255);
                    break;
                case PetMood.Thinking:
                    label = "● 思考中";
                    color = Color.FromRgb(208, 165, 255);
                    break;
                case PetMood.Worried:
                    label = "● 排查小报错";
                    color = Color.FromRgb(255, 206, 120);
                    break;
                case PetMood.Hissing:
                    label = "● 哈气警告";
                    color = Color.FromRgb(255, 118, 138);
                    break;
                case PetMood.Happy:
                    label = "● 已完成(点我查看)";
                    color = Color.FromRgb(255, 165, 210);
                    break;
                case PetMood.WaitingConfirm:
                    label = "🔔 等你确认(点我)";
                    color = Color.FromRgb(255, 216, 108);
                    break;
                case PetMood.Sleepy:
                    label = "● 打盹中";
                    color = Color.FromRgb(175, 185, 235);
                    break;
                case PetMood.Offline:
                    label = "○ 已离线";
                    color = Color.FromRgb(150, 155, 180);
                    break;
                default:
                    if (_pomodoroActive)
                    {
                        TimeSpan rem = _pomodoroEndUtc - DateTime.UtcNow;
                        if (rem.TotalSeconds < 0) rem = TimeSpan.Zero;
                        label = string.Format("● 番茄 {0:D2}:{1:D2}", (int)rem.TotalMinutes, rem.Seconds);
                        color = Color.FromRgb(255, 168, 132);
                    }
                    else if (_isMusicGrooving)
                    {
                        label = "♪ 听歌蹦迪中";
                        color = Color.FromRgb(236, 178, 255);
                    }
                    else
                    {
                        label = "● 在线待机";
                        color = Color.FromRgb(155, 232, 185);
                    }
                    break;
            }
            _statusBadge.Text = label;
            _statusBadge.Foreground = new SolidColorBrush(color);
        }

        private void ShowSpeech(string text, double durationSeconds)
        {
            if (!_settings.ShowBubble || string.IsNullOrEmpty(text)) return;
            _bubbleText.Text = text;
            _bubbleBorder.Visibility = Visibility.Visible;
            _bubbleBorder.Opacity = 1.0;
            _bubbleHideUtc = DateTime.UtcNow.AddSeconds(durationSeconds);
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            SaveCurrentPosition();
            if (_animTimer != null) _animTimer.Stop();
            if (_syncEngine != null) _syncEngine.Dispose();
            if (_desktopMonitor != null) _desktopMonitor.Dispose();
            if (_dashboardCard != null) { try { _dashboardCard.Close(); } catch { } }
            if (_chatWindow != null) { try { _chatWindow.Close(); } catch { } }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
        }
    }
}
