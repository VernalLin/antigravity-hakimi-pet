using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HakimiPet
{
    /// <summary>
    /// 深紫星空「今日战绩 & 硬件 & 天气」迷你仪表盘卡片。
    /// </summary>
    public class DashboardCardWindow : Window
    {
        private readonly TextBlock _titleText;
        private readonly TextBlock _affectionVal;
        private readonly Border _affectionBar;
        private readonly TextBlock _satietyVal;
        private readonly Border _satietyBar;
        private readonly TextBlock _statsGridText;
        private readonly TextBlock _cpuVal;
        private readonly Border _cpuBar;
        private readonly TextBlock _ramVal;
        private readonly Border _ramBar;
        private readonly TextBlock _weatherText;
        private readonly Action _onRefreshWeather;

        public DashboardCardWindow(Action onRefreshWeather)
        {
            _onRefreshWeather = onRefreshWeather;
            Width = 286;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;

            Border card = new Border
            {
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(14, 12, 14, 12),
                Background = new SolidColorBrush(Color.FromArgb(244, 30, 26, 58)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(225, 184, 166, 255)),
                BorderThickness = new Thickness(1.5)
            };

            StackPanel root = new StackPanel();
            card.Child = root;
            Content = card;

            // Header bar (draggable)
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _titleText = new TextBlock
            {
                Text = "✦ 哈基米今日战绩看板",
                Foreground = new SolidColorBrush(Color.FromRgb(236, 226, 255)),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_titleText, 0);
            header.Children.Add(_titleText);

            Button btnClose = MakeMiniButton("✕");
            btnClose.Click += delegate { Hide(); };
            Grid.SetColumn(btnClose, 1);
            header.Children.Add(btnClose);
            header.MouseLeftButtonDown += delegate { try { DragMove(); } catch { } };
            root.Children.Add(header);

            // Affection + Satiety progress bars
            root.Children.Add(BuildMeterRow("好感度", Color.FromRgb(255, 138, 198), out _affectionVal, out _affectionBar));
            root.Children.Add(BuildMeterRow("饱腹度", Color.FromRgb(255, 206, 125), out _satietyVal, out _satietyBar));

            // Today AGY stats box
            Border statsBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 8, 0, 8),
                Background = new SolidColorBrush(Color.FromArgb(140, 44, 38, 82))
            };
            _statsGridText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(224, 224, 250)),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                LineHeight = 19,
                TextWrapping = TextWrapping.Wrap
            };
            statsBox.Child = _statsGridText;
            root.Children.Add(statsBox);

            // CPU / RAM meters
            root.Children.Add(BuildMeterRow("CPU", Color.FromRgb(124, 212, 255), out _cpuVal, out _cpuBar));
            root.Children.Add(BuildMeterRow("内存", Color.FromRgb(166, 154, 255), out _ramVal, out _ramBar));

            // Weather bar
            Border weatherBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 8, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(130, 38, 42, 78)),
                Cursor = Cursors.Hand
            };
            _weatherText = new TextBlock
            {
                Text = "☀ 天气播报未开启（右键「联动与感知」可启用）",
                Foreground = new SolidColorBrush(Color.FromRgb(198, 222, 255)),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap
            };
            weatherBox.Child = _weatherText;
            weatherBox.MouseLeftButtonUp += delegate { if (_onRefreshWeather != null) _onRefreshWeather(); };
            root.Children.Add(weatherBox);

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) Hide();
            };
        }

        public void UpdateData(PetSettings s, int level, string title, double satiety, int cpu, int ram, WeatherInfo weather)
        {
            _titleText.Text = string.Format("✦ Lv.{0} {1}", level, title);
            _affectionVal.Text = string.Format("{0} / 200", s.Affection);
            _affectionBar.Width = Math.Max(4, Math.Min(164, 164.0 * s.Affection / 200.0));

            int sat = (int)Math.Round(satiety);
            _satietyVal.Text = sat + "%";
            _satietyBar.Width = Math.Max(4, Math.Min(164, 164.0 * sat / 100.0));

            _statsGridText.Text = string.Format(
                "📅 今日战绩 ({0})\n" +
                "• 完成任务：{1} 轮   • 累计投喂：{2} 次\n" +
                "• 敲代码：{3} 次     • 跑命令：{4} 次\n" +
                "• 拦截报错：{5} 次   • 陪伴时长：{6} 分钟",
                s.StatsDate,
                s.TodayTasksDone,
                s.TotalSnacksFed,
                s.TodayCodingOps,
                s.TodayCommandOps,
                s.TodayErrorsCaught,
                s.TodayCompanionMinutes);

            _cpuVal.Text = cpu + "%";
            _cpuBar.Width = Math.Max(4, Math.Min(164, 164.0 * cpu / 100.0));
            _ramVal.Text = ram + "%";
            _ramBar.Width = Math.Max(4, Math.Min(164, 164.0 * ram / 100.0));

            if (!s.WeatherEnabled)
            {
                _weatherText.Text = "☀ 天气未开启（点击或在「联动与感知」启用）";
            }
            else if (weather == null)
            {
                _weatherText.Text = "☀ 正在获取当地天气…（点击重试）";
            }
            else
            {
                _weatherText.Text = string.Format("☀ {0}：{1} {2}°C · {3}", weather.City, weather.Desc, weather.TempC, weather.Tip);
            }
        }

        private static Grid BuildMeterRow(string label, Color fillColor, out TextBlock valText, out Border barFill)
        {
            Grid g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(164) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock lbl = new TextBlock
            {
                Text = label,
                Foreground = new SolidColorBrush(Color.FromRgb(192, 186, 228)),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lbl, 0);
            g.Children.Add(lbl);

            Border track = new Border
            {
                Width = 164,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Color.FromArgb(160, 52, 46, 94)),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            barFill = new Border
            {
                Width = 20,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(fillColor),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            track.Child = barFill;
            Grid.SetColumn(track, 1);
            g.Children.Add(track);

            valText = new TextBlock
            {
                Text = "0%",
                Foreground = new SolidColorBrush(Color.FromRgb(236, 236, 255)),
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(valText, 2);
            g.Children.Add(valText);
            return g;
        }

        internal static Button MakeMiniButton(string text)
        {
            return new Button
            {
                Content = text,
                Width = 24,
                Height = 22,
                Background = new SolidColorBrush(Color.FromArgb(120, 66, 56, 118)),
                Foreground = new SolidColorBrush(Color.FromRgb(235, 232, 255)),
                BorderThickness = new Thickness(0),
                FontSize = 11,
                Cursor = Cursors.Hand
            };
        }
    }

    /// <summary>
    /// 轻量级 AI 闲聊浮窗（兼容 Gemini / DeepSeek / OpenAI / 本地 Ollama，内置 API 配置折叠面板）。
    /// </summary>
    public class ChatBarWindow : Window
    {
        private readonly PetSettings _settings;
        private readonly LlmChatClient _client;
        private readonly Func<int> _getAffectionLevel;
        private readonly Action<string, bool> _onPetStatus;

        private readonly ScrollViewer _scroll;
        private readonly StackPanel _messagesPanel;
        private readonly TextBox _inputBox;
        private readonly Button _sendBtn;
        private readonly Border _configPanel;
        private readonly TextBox _urlBox;
        private readonly TextBox _modelBox;
        private readonly PasswordBox _keyBox;

        public ChatBarWindow(PetSettings settings, LlmChatClient client, Func<int> getAffectionLevel, Action<string, bool> onPetStatus)
        {
            _settings = settings;
            _client = client;
            _getAffectionLevel = getAffectionLevel;
            _onPetStatus = onPetStatus;

            Width = 310;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;

            Border card = new Border
            {
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(12, 10, 12, 10),
                Background = new SolidColorBrush(Color.FromArgb(244, 28, 24, 56)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(230, 184, 166, 255)),
                BorderThickness = new Thickness(1.5)
            };

            StackPanel root = new StackPanel();
            card.Child = root;
            Content = card;

            // Header
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock title = new TextBlock
            {
                Text = "💬 和哈基米聊天",
                Foreground = new SolidColorBrush(Color.FromRgb(236, 226, 255)),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(title, 0);
            header.Children.Add(title);

            Button btnCfg = DashboardCardWindow.MakeMiniButton("⚙");
            btnCfg.ToolTip = "配置 Gemini / DeepSeek / OpenAI API（仅存本地）";
            btnCfg.Margin = new Thickness(0, 0, 4, 0);
            btnCfg.Click += delegate
            {
                _configPanel.Visibility = (_configPanel.Visibility == Visibility.Visible) ? Visibility.Collapsed : Visibility.Visible;
            };
            Grid.SetColumn(btnCfg, 1);
            header.Children.Add(btnCfg);

            Button btnClose = DashboardCardWindow.MakeMiniButton("✕");
            btnClose.Click += delegate { Hide(); };
            Grid.SetColumn(btnClose, 2);
            header.Children.Add(btnClose);
            header.MouseLeftButtonDown += delegate { try { DragMove(); } catch { } };
            root.Children.Add(header);

            // Collapsible local API Config panel
            _configPanel = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 0, 6),
                Background = new SolidColorBrush(Color.FromArgb(165, 42, 36, 78)),
                Visibility = Visibility.Collapsed
            };
            StackPanel cfgStack = new StackPanel();
            cfgStack.Children.Add(MakeLabel("Base URL（支持 DeepSeek / OpenAI / Gemini / Ollama）："));
            _urlBox = MakeDarkInput(_settings.LlmBaseUrl);
            cfgStack.Children.Add(_urlBox);
            cfgStack.Children.Add(MakeLabel("Model 名称（如 deepseek-chat / gemini-2.5-flash）："));
            _modelBox = MakeDarkInput(_settings.LlmModel);
            cfgStack.Children.Add(_modelBox);
            cfgStack.Children.Add(MakeLabel("API Key（仅存本地 settings.json，留空为离线陪聊）："));
            _keyBox = new PasswordBox
            {
                Password = _settings.LlmApiKey ?? "",
                Background = new SolidColorBrush(Color.FromRgb(24, 21, 46)),
                Foreground = new SolidColorBrush(Color.FromRgb(240, 240, 255)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(126, 114, 194)),
                Padding = new Thickness(6, 3, 6, 3),
                Margin = new Thickness(0, 2, 0, 6)
            };
            cfgStack.Children.Add(_keyBox);

            StackPanel cfgBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button btnGeminiPreset = new Button
            {
                Content = "填 Gemini",
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 4, 0),
                Background = new SolidColorBrush(Color.FromRgb(64, 58, 116)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontSize = 11
            };
            btnGeminiPreset.Click += delegate
            {
                _urlBox.Text = "https://generativelanguage.googleapis.com";
                _modelBox.Text = "gemini-2.5-flash";
            };
            Button btnDsPreset = new Button
            {
                Content = "填 DeepSeek",
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 4, 0),
                Background = new SolidColorBrush(Color.FromRgb(64, 58, 116)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontSize = 11
            };
            btnDsPreset.Click += delegate
            {
                _urlBox.Text = "https://api.deepseek.com/v1";
                _modelBox.Text = "deepseek-chat";
            };
            Button btnSaveCfg = new Button
            {
                Content = "保存",
                Padding = new Thickness(10, 2, 10, 2),
                Background = new SolidColorBrush(Color.FromRgb(126, 98, 224)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontSize = 11
            };
            btnSaveCfg.Click += delegate
            {
                _settings.LlmBaseUrl = _urlBox.Text.Trim();
                _settings.LlmModel = _modelBox.Text.Trim();
                _settings.LlmApiKey = _keyBox.Password.Trim();
                _settings.Save();
                _configPanel.Visibility = Visibility.Collapsed;
                AppendMessage("哈基米", string.IsNullOrEmpty(_settings.LlmApiKey)
                    ? "已切回离线陪聊模式喵~"
                    : "API 配置已存到本地啦！现在可以和我自由聊天喵~", false);
            };
            cfgBtns.Children.Add(btnGeminiPreset);
            cfgBtns.Children.Add(btnDsPreset);
            cfgBtns.Children.Add(btnSaveCfg);
            cfgStack.Children.Add(cfgBtns);
            _configPanel.Child = cfgStack;
            root.Children.Add(_configPanel);

            // Messages area
            _messagesPanel = new StackPanel();
            _scroll = new ScrollViewer
            {
                MaxHeight = 170,
                MinHeight = 68,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 0, 0, 8),
                Content = _messagesPanel
            };
            root.Children.Add(_scroll);
            AppendMessage("哈基米", "主人找我聊天呀？直接打字回车就行喵~（右上角 ⚙ 可填自己的 API Key）", false);

            // Input row
            Grid inputRow = new Grid();
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _inputBox = MakeDarkInput("");
            _inputBox.Margin = new Thickness(0, 0, 6, 0);
            _inputBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { SendCurrent(); e.Handled = true; }
                else if (e.Key == Key.Escape) { Hide(); e.Handled = true; }
            };
            Grid.SetColumn(_inputBox, 0);
            inputRow.Children.Add(_inputBox);

            _sendBtn = new Button
            {
                Content = "发送",
                Padding = new Thickness(12, 4, 12, 4),
                Background = new SolidColorBrush(Color.FromRgb(132, 102, 232)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 12,
                Cursor = Cursors.Hand
            };
            _sendBtn.Click += delegate { SendCurrent(); };
            Grid.SetColumn(_sendBtn, 1);
            inputRow.Children.Add(_sendBtn);
            root.Children.Add(inputRow);
        }

        public void FocusInput()
        {
            _inputBox.Focus();
        }

        private void SendCurrent()
        {
            string txt = _inputBox.Text.Trim();
            if (string.IsNullOrEmpty(txt)) return;
            _inputBox.Text = "";
            _sendBtn.IsEnabled = false;
            AppendMessage("我", txt, true);
            if (_onPetStatus != null) _onPetStatus("正在认真想怎么回你喵…", false);

            int lv = (_getAffectionLevel != null) ? _getAffectionLevel() : 2;
            _client.SendAsync(_settings, lv, txt, delegate(string reply, bool ok)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _sendBtn.IsEnabled = true;
                    AppendMessage("哈基米", reply, false);
                    if (_onPetStatus != null) _onPetStatus(reply, true);
                }));
            });
        }

        private void AppendMessage(string speaker, string text, bool isUser)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(isUser ? 34 : 0, 2, isUser ? 0 : 24, 3),
                Background = new SolidColorBrush(isUser ? Color.FromArgb(190, 96, 74, 178) : Color.FromArgb(165, 44, 40, 82))
            };
            TextBlock tb = new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(Color.FromRgb(244, 244, 255)),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap
            };
            b.Child = tb;
            _messagesPanel.Children.Add(b);
            while (_messagesPanel.Children.Count > 24) _messagesPanel.Children.RemoveAt(0);
            _scroll.ScrollToEnd();
        }

        private static TextBlock MakeLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(Color.FromRgb(198, 192, 232)),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 10.5,
                Margin = new Thickness(0, 2, 0, 1)
            };
        }

        private static TextBox MakeDarkInput(string initial)
        {
            return new TextBox
            {
                Text = initial ?? "",
                Background = new SolidColorBrush(Color.FromRgb(24, 21, 46)),
                Foreground = new SolidColorBrush(Color.FromRgb(242, 242, 255)),
                CaretBrush = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(126, 114, 194)),
                Padding = new Thickness(6, 4, 6, 4),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 12
            };
        }
    }
}
