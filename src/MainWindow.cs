using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace EdifierControl
{
    internal sealed class MainWindow : Window
    {
        readonly AppSettings _settings;
        readonly HeadphoneSession _session = new HeadphoneSession();
        readonly DispatcherTimer _watchdog = new DispatcherTimer();
        readonly DispatcherTimer _meter = new DispatcherTimer();
        readonly Forms.NotifyIcon _tray = new Forms.NotifyIcon();

        TextBlock _status;
        TextBlock _battery;
        TextBlock _firmware;
        TextBlock _audioStatus;
        TextBlock _health;
        TextBlock _micInfo;
        TextBlock _log;
        TextBlock _footer;
        TextBlock _logHint;
        TextBlock _langLabel;
        TextBox _macBox;
        TextBox _nameBox;
        Slider _ambient;
        Slider _micVolume;
        ProgressBar _micPeak;
        CheckBox _lockAudio;
        CheckBox _autoConnect;
        CheckBox _startWindows;
        CheckBox _trayMin;
        RadioButton _games;
        RadioButton _music;
        ComboBox _langBox;
        Button _logToggle;
        StackPanel _logPanel;
        bool _uiBusy;
        bool _logVisible;

        public MainWindow()
        {
            _settings = AppSettings.Load();
            AppLog.StartSession();
            Title = Loc.T("Title");
            Width = 760;
            Height = 860;
            MinWidth = 680;
            MinHeight = 700;
            Background = new SolidColorBrush(Color.FromRgb(24, 26, 32));
            Foreground = Brushes.WhiteSmoke;
            FontFamily = UiFont();
            FontSize = 13;
            Content = BuildUi();
            SetupTray();
            ApplyLanguage();

            _session.StateChanged += () => Dispatcher.BeginInvoke(new Action(RefreshDeviceUi));
            _session.Log += text => Dispatcher.BeginInvoke(new Action(() => AppendLog(text)));
            _session.Disconnected += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                _status.Text = Loc.T("StatusLost");
                AppendLog(Loc.T("ChannelClosed"));
            }));

            _watchdog.Interval = TimeSpan.FromSeconds(8);
            _watchdog.Tick += (s, e) => WatchdogTick();
            _watchdog.Start();

            _meter.Interval = TimeSpan.FromMilliseconds(250);
            _meter.Tick += (s, e) => UpdateMicMeter();
            _meter.Start();

            Loaded += (s, e) => OnLoaded();
            Closing += OnClosing;
        }

        UIElement BuildUi()
        {
            var root = new DockPanel { Margin = new Thickness(14) };
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            DockPanel.SetDock(top, Dock.Top);
            var langRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _langLabel = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                Foreground = Brushes.LightGray
            };
            _langBox = new ComboBox { Width = 150, Height = 26 };
            _langBox.Items.Add("English");
            _langBox.Items.Add("简体中文");
            _langBox.Items.Add("Русский");
            _langBox.SelectedIndex = LanguageIndex(_settings.Language);
            _langBox.SelectionChanged += (s, e) => ChangeLanguage();
            langRow.Children.Add(_langLabel);
            langRow.Children.Add(_langBox);
            DockPanel.SetDock(langRow, Dock.Right);
            top.Children.Add(langRow);
            root.Children.Add(top);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var stack = new StackPanel();
            scroll.Content = stack;
            root.Children.Add(scroll);

            stack.Children.Add(Header("HeaderConnect"));
            var connectRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            _macBox = Field(_settings.Mac, 180);
            connectRow.Children.Add(_macBox);
            connectRow.Children.Add(Btn("Find", FindDevices));
            connectRow.Children.Add(Btn("Connect", ConnectNow));
            connectRow.Children.Add(Btn("DisconnectChannel", () => _session.Disconnect()));
            connectRow.Children.Add(Btn("RefreshStatus", () => { if (_session.IsConnected) _session.Refresh(); }));
            stack.Children.Add(connectRow);
            _status = Line(Loc.T("StatusIdle"));
            _battery = Line(Loc.F("Battery", Loc.T("Dash")));
            _firmware = Line(Loc.F("FirmwareLine", Loc.T("Dash"), Loc.T("Dash"), Loc.T("Dash"), Loc.T("Dash")));
            stack.Children.Add(_status);
            stack.Children.Add(_battery);
            stack.Children.Add(_firmware);

            stack.Children.Add(Header("HeaderProfile"));
            var profileRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            _games = Radio("Games", _settings.Profile != "music");
            _music = Radio("Music", _settings.Profile == "music");
            _games.Checked += (s, e) => ApplyProfile("games");
            _music.Checked += (s, e) => ApplyProfile("music");
            profileRow.Children.Add(_games);
            profileRow.Children.Add(_music);
            profileRow.Children.Add(Btn("ApplyProfile", () => ApplyProfile(_music.IsChecked == true ? "music" : "games")));
            stack.Children.Add(profileRow);
            _lockAudio = Check("LockAudio", _settings.LockAudio);
            _lockAudio.Checked += (s, e) => SaveUiSettings();
            _lockAudio.Unchecked += (s, e) => SaveUiSettings();
            stack.Children.Add(_lockAudio);
            stack.Children.Add(Btn("SetupDiscord", SetupDiscord));
            _audioStatus = Line(AudioProfile.StatusLine());
            _micInfo = Line(Loc.T("MicIdle"));
            stack.Children.Add(_audioStatus);
            stack.Children.Add(_micInfo);
            _micVolume = MakeSlider(0, 100, 1, false);
            _micVolume.ValueChanged += (s, e) =>
            {
                if (_uiBusy) return;
                AudioEndpoint mic = AudioProfile.FindRealtekMic();
                if (mic != null) WindowsAudio.SetMicVolume(mic.Id, (float)(_micVolume.Value / 100.0));
            };
            stack.Children.Add(Label("MicVolume"));
            stack.Children.Add(_micVolume);
            _micPeak = new ProgressBar { Height = 12, Minimum = 0, Maximum = 100, Margin = new Thickness(0, 0, 0, 8) };
            stack.Children.Add(_micPeak);

            stack.Children.Add(Header("HeaderAnc"));
            var ancRow = new WrapPanel();
            ancRow.Children.Add(Btn("AncOff", () => SendIfConnected(() => _session.SetAnc(EdifierProtocol.AncOff))));
            ancRow.Children.Add(Btn("AncMedium", () => SendIfConnected(() => _session.SetAnc(EdifierProtocol.AncMedium))));
            ancRow.Children.Add(Btn("AncStrong", () => SendIfConnected(() => _session.SetAnc(EdifierProtocol.AncStrong))));
            ancRow.Children.Add(Btn("AncAmbient", () => SendIfConnected(() => _session.SetAnc(EdifierProtocol.AncAmbient))));
            ancRow.Children.Add(Btn("AncWind", () => SendIfConnected(() => _session.SetAnc(EdifierProtocol.AncWind))));
            stack.Children.Add(ancRow);
            stack.Children.Add(Label("AmbientLevel"));
            _ambient = MakeSlider(-3, 3, 1, true);
            _ambient.ValueChanged += (s, e) =>
            {
                if (_uiBusy || !_session.IsConnected) return;
                _session.SetAmbient((int)_ambient.Value);
            };
            stack.Children.Add(_ambient);

            stack.Children.Add(Header("HeaderMode"));
            var modeRow = new WrapPanel();
            modeRow.Children.Add(Btn("Games", () => SendIfConnected(() => _session.SetAudioMode(EdifierProtocol.ModeGame))));
            modeRow.Children.Add(Btn("Music", () => SendIfConnected(() => _session.SetAudioMode(EdifierProtocol.ModeMusic))));
            modeRow.Children.Add(Btn("Spatial", () => SendIfConnected(() => _session.SetAudioMode(EdifierProtocol.ModeSpatial))));
            stack.Children.Add(modeRow);

            stack.Children.Add(Header("HeaderEq"));
            var eqRow = new WrapPanel();
            eqRow.Children.Add(BtnText("EDIFIER", () => SendIfConnected(() => _session.SetEq(EdifierProtocol.EqEdifier))));
            eqRow.Children.Add(BtnText("Dynamic", () => SendIfConnected(() => _session.SetEq(EdifierProtocol.EqDynamic))));
            eqRow.Children.Add(BtnText("Vocal", () => SendIfConnected(() => _session.SetEq(EdifierProtocol.EqVocal))));
            eqRow.Children.Add(BtnText("Bass Boost", () => SendIfConnected(() => _session.SetEq(EdifierProtocol.EqBass))));
            eqRow.Children.Add(BtnText("Treble", () => SendIfConnected(() => _session.SetEq(EdifierProtocol.EqTreble))));
            eqRow.Children.Add(BtnText("Custom", () => SendIfConnected(() => _session.SetEq(EdifierProtocol.EqCustom))));
            stack.Children.Add(eqRow);

            stack.Children.Add(Header("HeaderName"));
            var nameRow = new WrapPanel();
            _nameBox = Field("", 220);
            nameRow.Children.Add(_nameBox);
            nameRow.Children.Add(Btn("WriteName", SaveName));
            stack.Children.Add(nameRow);
            var mediaRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            mediaRow.Children.Add(Btn("Prev", () => Media(NativeMethods.VK_MEDIA_PREV_TRACK)));
            mediaRow.Children.Add(Btn("PlayPause", () => Media(NativeMethods.VK_MEDIA_PLAY_PAUSE)));
            mediaRow.Children.Add(Btn("Next", () => Media(NativeMethods.VK_MEDIA_NEXT_TRACK)));
            mediaRow.Children.Add(Btn("Quieter", () => Media(NativeMethods.VK_VOLUME_DOWN)));
            mediaRow.Children.Add(Btn("Louder", () => Media(NativeMethods.VK_VOLUME_UP)));
            stack.Children.Add(mediaRow);

            stack.Children.Add(Header("HeaderPower"));
            var pwr = new WrapPanel();
            pwr.Children.Add(Btn("PowerOff", () => ConfirmSend(Loc.T("ConfirmPowerOff"), () => _session.PowerOff())));
            pwr.Children.Add(Btn("DisconnectBt", () => ConfirmSend(Loc.T("ConfirmDisconnect"), () => _session.DisconnectDevice())));
            pwr.Children.Add(Btn("Pairing", () => ConfirmSend(Loc.T("ConfirmPairing"), () => _session.Repair())));
            pwr.Children.Add(Btn("FactoryReset", () => ConfirmSend(Loc.T("ConfirmReset"), () => _session.FactoryReset())));
            stack.Children.Add(pwr);

            stack.Children.Add(Header("HeaderBluetooth"));
            _health = Line(BluetoothHealth.Describe());
            _health.TextWrapping = TextWrapping.Wrap;
            stack.Children.Add(_health);
            var btRow = new WrapPanel();
            btRow.Children.Add(Btn("RefreshInfo", () => _health.Text = BluetoothHealth.Describe()));
            btRow.Children.Add(Btn("OpenDriverPage", OpenDriverPage));
            btRow.Children.Add(Btn("DisablePowerSave", DisablePowerSave));
            stack.Children.Add(btRow);

            stack.Children.Add(Header("HeaderApp"));
            _autoConnect = Check("AutoConnect", _settings.AutoConnect);
            _startWindows = Check("StartWindows", _settings.StartWithWindows);
            _trayMin = Check("TrayMin", _settings.MinimizeToTray);
            _autoConnect.Checked += (s, e) => SaveUiSettings();
            _autoConnect.Unchecked += (s, e) => SaveUiSettings();
            _startWindows.Checked += (s, e) => SaveUiSettings();
            _startWindows.Unchecked += (s, e) => SaveUiSettings();
            _trayMin.Checked += (s, e) => SaveUiSettings();
            _trayMin.Unchecked += (s, e) => SaveUiSettings();
            stack.Children.Add(_autoConnect);
            stack.Children.Add(_startWindows);
            stack.Children.Add(_trayMin);
            var fileRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            fileRow.Children.Add(Btn("SaveDeviceProfile", SaveDeviceProfile));
            fileRow.Children.Add(Btn("RestoreDeviceProfile", RestoreDeviceProfile));
            stack.Children.Add(fileRow);

            var logRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            _logToggle = Btn("ShowLog", ToggleLog);
            logRow.Children.Add(_logToggle);
            logRow.Children.Add(Btn("OpenLogFolder", OpenLogFolder));
            logRow.Children.Add(Btn("CopyReport", CopyReport));
            logRow.Children.Add(Btn("SaveLog", SaveLogAs));
            stack.Children.Add(logRow);
            _logHint = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 8)
            };
            stack.Children.Add(_logHint);
            _logPanel = new StackPanel { Visibility = Visibility.Collapsed };
            _log = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightGray, MinHeight = 80 };
            _logPanel.Children.Add(_log);
            stack.Children.Add(_logPanel);
            _footer = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 10, 0, 0)
            };
            stack.Children.Add(_footer);
            return root;
        }

        void OnLoaded()
        {
            RefreshHealthAndAudio();
            AppLog.Write(BluetoothHealth.Describe());
            AppLog.Write(AudioProfile.StatusLine());
            if (_settings.LockAudio)
                ApplyAudioLock();
            if (_settings.AutoConnect)
                ConnectNow();
        }

        void ChangeLanguage()
        {
            if (_uiBusy || _langBox == null) return;
            string language = Loc.English;
            if (_langBox.SelectedIndex == 1) language = Loc.Chinese;
            else if (_langBox.SelectedIndex == 2) language = Loc.Russian;
            _settings.Language = language;
            Loc.SetLanguage(language);
            _settings.Save();
            AppLog.Write("Language: " + language);
            ApplyLanguage();
        }

        void ApplyLanguage()
        {
            Title = Loc.T("Title");
            FontFamily = UiFont();
            _langLabel.Text = Loc.T("Language");
            ApplyTaggedText(this);
            _footer.Text = Loc.T("Footer");
            _logHint.Text = Loc.F("LogHint", AppLog.DirectoryPath);
            _logToggle.Content = Loc.T(_logVisible ? "HideLog" : "ShowLog");
            SetupTray();
            RefreshDeviceUi();
            RefreshHealthAndAudio();
            _health.Text = BluetoothHealth.Describe();
        }

        void ApplyTaggedText(DependencyObject node)
        {
            var element = node as FrameworkElement;
            if (element != null && element.Tag is string)
            {
                string key = (string)element.Tag;
                var button = element as Button;
                if (button != null) button.Content = Loc.T(key);
                var header = element as TextBlock;
                if (header != null) header.Text = Loc.T(key);
                var check = element as CheckBox;
                if (check != null) check.Content = Loc.T(key);
                var radio = element as RadioButton;
                if (radio != null) radio.Content = Loc.T(key);
            }
            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
                ApplyTaggedText(VisualTreeHelper.GetChild(node, i));
        }

        void ToggleLog()
        {
            _logVisible = !_logVisible;
            _logPanel.Visibility = _logVisible ? Visibility.Visible : Visibility.Collapsed;
            _logToggle.Content = Loc.T(_logVisible ? "HideLog" : "ShowLog");
        }

        void ConnectNow()
        {
            string mac = (_macBox.Text ?? "").Trim();
            if (mac.Length == 0)
            {
                FindDevices();
                mac = (_macBox.Text ?? "").Trim();
            }
            if (mac.Length == 0)
            {
                AppendLog(Loc.T("BadMac"));
                return;
            }
            _settings.Mac = mac;
            _settings.Save();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    _session.Connect(mac);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _status.Text = Loc.T("StatusConnected");
                        ApplyProfile(_settings.Profile);
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _status.Text = Loc.T("StatusFailed");
                        AppendLog(ex.Message);
                    }));
                }
            });
        }

        void FindDevices()
        {
            try
            {
                var devices = BluetoothControl.ListPaired();
                int matched = 0;
                foreach (var d in devices)
                {
                    bool edifier = !string.IsNullOrEmpty(d.Name) &&
                        (d.Name.IndexOf("W820NB", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         d.Name.IndexOf("EDIFIER", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!edifier) continue;
                    matched++;
                    AppendLog(Loc.F("FoundDevice", d.Name, d.Connected ? "  " + Loc.T("PairedConnected") : ""));
                    if (d.Name.IndexOf("W820NB", StringComparison.OrdinalIgnoreCase) >= 0)
                        _macBox.Text = d.Address;
                }
                AppendLog(Loc.F("FoundDevices", devices.Count, matched));
            }
            catch (Exception ex)
            {
                AppendLog(ex.Message);
            }
        }

        void ApplyProfile(string profile)
        {
            if (_uiBusy) return;
            _settings.Profile = profile == "music" ? "music" : "games";
            _settings.Save();
            ApplyAudioLock();
            if (_session.IsConnected)
            {
                _session.SetAudioMode(_settings.Profile == "music" ? EdifierProtocol.ModeMusic : EdifierProtocol.ModeGame);
            }
            AppendLog(_settings.Profile == "music" ? Loc.T("ProfileMusic") : Loc.T("ProfileGames"));
        }

        void ApplyAudioLock()
        {
            if (_lockAudio != null && _lockAudio.IsChecked != true) return;
            try
            {
                AudioApplyResult result = AudioProfile.ApplyListenOnly(_macBox.Text.Trim(), true);
                _audioStatus.Text = AudioProfile.StatusLine();
                AppendLog(result.Summary);
                RefreshMicUi();
            }
            catch (Exception ex)
            {
                AppendLog(Loc.F("WindowsAudio", ex.Message));
            }
        }

        void SetupDiscord()
        {
            ApplyAudioLock();
            AppendLog(DiscordSetup.UseStandardAudio());
            if (MessageBox.Show(this, Loc.T("RestartDiscord"), Loc.T("Discord"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                AppendLog(DiscordSetup.RestartDiscord());
        }

        void WatchdogTick()
        {
            RefreshHealthAndAudio();
            if (_lockAudio.IsChecked == true)
            {
                string output = WindowsAudio.GetDefaultName(false);
                string input = WindowsAudio.GetDefaultName(true);
                bool stereoOk = !string.IsNullOrEmpty(output) && output.IndexOf("Stereo", StringComparison.OrdinalIgnoreCase) >= 0;
                bool micOk = !string.IsNullOrEmpty(input) && input.IndexOf("Realtek", StringComparison.OrdinalIgnoreCase) >= 0;
                bool handsFreeVisible = false;
                foreach (AudioEndpoint ep in WindowsAudio.ListEndpoints(false, false))
                {
                    if (!string.IsNullOrEmpty(ep.SearchText) && ep.SearchText.IndexOf("Hands-Free", StringComparison.OrdinalIgnoreCase) >= 0)
                        handsFreeVisible = true;
                }
                if (!stereoOk || !micOk || handsFreeVisible)
                    ApplyAudioLock();
            }
            if (_autoConnect.IsChecked == true && !_session.IsConnected)
            {
                foreach (var d in SafePaired())
                {
                    if (d.Connected && d.Name != null && d.Name.IndexOf("W820NB", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ConnectNow();
                        break;
                    }
                }
            }
        }

        System.Collections.Generic.List<PairedDevice> SafePaired()
        {
            try { return BluetoothControl.ListPaired(); }
            catch { return new System.Collections.Generic.List<PairedDevice>(); }
        }

        void RefreshDeviceUi()
        {
            _uiBusy = true;
            try
            {
                HeadphoneState st = _session.State;
                _status.Text = _session.IsConnected ? Loc.T("StatusConnected") : Loc.T("StatusIdle");
                string battery = st.Battery >= 0 ? st.Battery + "%" : Loc.T("Dash");
                if (!string.IsNullOrEmpty(st.Track))
                    battery += "   " + st.Artist + " — " + st.Track;
                _battery.Text = Loc.F("Battery", battery);
                _firmware.Text = Loc.F("FirmwareLine",
                    string.IsNullOrEmpty(st.Firmware) ? Loc.T("Dash") : st.Firmware,
                    st.Anc == 0xFF ? Loc.T("Dash") : EdifierProtocol.AncName(st.Anc),
                    st.AudioMode == 0xFF ? Loc.T("Dash") : EdifierProtocol.AudioModeName(st.AudioMode),
                    st.Eq == 0xFF ? Loc.T("Dash") : EdifierProtocol.EqName(st.Eq));
                if (!string.IsNullOrEmpty(st.Name) && _nameBox.Text != st.Name)
                    _nameBox.Text = st.Name;
                if (st.Anc == EdifierProtocol.AncAmbient)
                    _ambient.Value = st.AmbientLevel;
            }
            finally
            {
                _uiBusy = false;
            }
        }

        void RefreshHealthAndAudio()
        {
            _audioStatus.Text = AudioProfile.StatusLine();
            RefreshMicUi();
        }

        void RefreshMicUi()
        {
            AudioEndpoint mic = AudioProfile.FindRealtekMic();
            if (mic == null)
            {
                _micInfo.Text = Loc.T("MicMissing");
                return;
            }
            float volume = WindowsAudio.GetMicVolume(mic.Id);
            _uiBusy = true;
            if (volume >= 0) _micVolume.Value = volume * 100.0;
            _uiBusy = false;
            _micInfo.Text = Loc.F("MicInfo", mic.Name, volume < 0 ? Loc.T("Unknown") : ((int)Math.Round(volume * 100)) + "%");
        }

        void UpdateMicMeter()
        {
            AudioEndpoint mic = AudioProfile.FindRealtekMic();
            if (mic == null) return;
            _micPeak.Value = WindowsAudio.GetMicPeak(mic.Id) * 100.0;
        }

        void SaveName()
        {
            string name = (_nameBox.Text ?? "").Trim();
            if (name.Length == 0) return;
            if (System.Text.Encoding.UTF8.GetByteCount(name) > 24)
            {
                MessageBox.Show(this, Loc.T("NameTooLong"), Loc.T("NameTitle"));
                return;
            }
            SendIfConnected(() => _session.SetName(name));
        }

        void SaveDeviceProfile()
        {
            HeadphoneState st = _session.State;
            string path = Path.Combine(Path.GetDirectoryName(AppSettings.FilePath), "device-profile.txt");
            File.WriteAllText(path,
                "Anc=" + st.Anc + Environment.NewLine +
                "Ambient=" + st.AmbientLevel + Environment.NewLine +
                "AudioMode=" + st.AudioMode + Environment.NewLine +
                "Eq=" + st.Eq + Environment.NewLine +
                "Name=" + st.Name + Environment.NewLine);
            AppendLog(Loc.T("DeviceSaved"));
        }

        void RestoreDeviceProfile()
        {
            string path = Path.Combine(Path.GetDirectoryName(AppSettings.FilePath), "device-profile.txt");
            if (!File.Exists(path) || !_session.IsConnected) return;
            foreach (string line in File.ReadAllLines(path))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq);
                string value = line.Substring(eq + 1);
                byte b;
                int n;
                if (key == "Anc" && byte.TryParse(value, out b) && b != 0xFF) _session.SetAnc(b);
                if (key == "Ambient" && int.TryParse(value, out n)) _session.SetAmbient(n);
                if (key == "AudioMode" && byte.TryParse(value, out b) && b != 0xFF) _session.SetAudioMode(b);
                if (key == "Eq" && byte.TryParse(value, out b) && b != 0xFF) _session.SetEq(b);
                if (key == "Name" && !string.IsNullOrWhiteSpace(value)) _session.SetName(value);
            }
            AppendLog(Loc.T("DeviceRestored"));
        }

        void SaveUiSettings()
        {
            _settings.Mac = (_macBox.Text ?? "").Trim();
            _settings.LockAudio = _lockAudio.IsChecked == true;
            _settings.AutoConnect = _autoConnect.IsChecked == true;
            _settings.StartWithWindows = _startWindows.IsChecked == true;
            _settings.MinimizeToTray = _trayMin.IsChecked == true;
            _settings.Language = Loc.Language;
            _settings.Save();
            SetStartup(_settings.StartWithWindows);
        }

        static void SetStartup(bool enable)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key == null) return;
                if (enable)
                    key.SetValue("EdifierControl", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\"");
                else if (key.GetValue("EdifierControl") != null)
                    key.DeleteValue("EdifierControl");
            }
        }

        void SetupTray()
        {
            _tray.Text = Loc.T("Title");
            _tray.Visible = true;
            _tray.Icon = System.Drawing.SystemIcons.Application;
            var menu = new Forms.ContextMenu();
            menu.MenuItems.Add(Loc.T("TrayOpen"), (s, e) => ShowFromTray());
            menu.MenuItems.Add(Loc.T("Games"), (s, e) => Dispatcher.BeginInvoke(new Action(() => { _games.IsChecked = true; })));
            menu.MenuItems.Add(Loc.T("Music"), (s, e) => Dispatcher.BeginInvoke(new Action(() => { _music.IsChecked = true; })));
            menu.MenuItems.Add(Loc.T("TrayExit"), (s, e) => { _tray.Visible = false; Application.Current.Shutdown(); });
            _tray.ContextMenu = menu;
            _tray.DoubleClick -= TrayDoubleClick;
            _tray.DoubleClick += TrayDoubleClick;
        }

        void TrayDoubleClick(object sender, EventArgs e)
        {
            ShowFromTray();
        }

        void ShowFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_trayMin != null && _trayMin.IsChecked == true)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            _tray.Visible = false;
            _session.Dispose();
        }

        void SendIfConnected(Action action)
        {
            if (!_session.IsConnected)
            {
                AppendLog(Loc.T("ConnectFirst"));
                return;
            }
            action();
        }

        void ConfirmSend(string text, Action action)
        {
            if (MessageBox.Show(this, text, Loc.T("ConfirmTitle"), MessageBoxButton.OKCancel, MessageBoxImage.Warning) == MessageBoxResult.OK)
                SendIfConnected(action);
        }

        static void Media(byte vk)
        {
            NativeMethods.keybd_event(vk, 0, 0, UIntPtr.Zero);
            NativeMethods.keybd_event(vk, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        void OpenDriverPage()
        {
            Process.Start(BluetoothHealth.DriverPageUrl());
        }

        void DisablePowerSave()
        {
            AppendLog(BluetoothHealth.DisablePowerSaving());
            _health.Text = BluetoothHealth.Describe();
        }

        void OpenLogFolder()
        {
            Process.Start("explorer.exe", AppLog.DirectoryPath);
        }

        void CopyReport()
        {
            Clipboard.SetText(AppLog.BuildReport());
            AppendLog(Loc.T("ReportCopied"));
        }

        void SaveLogAs()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = Path.GetFileName(AppLog.CurrentFilePath),
                Filter = "Log (*.log)|*.log|Text (*.txt)|*.txt",
                DefaultExt = ".log"
            };
            if (dialog.ShowDialog(this) != true) return;
            File.Copy(AppLog.CurrentFilePath, dialog.FileName, true);
            AppendLog(Loc.T("LogSaved"));
        }

        void AppendLog(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            AppLog.Write(text);
            _log.Text = DateTime.Now.ToString("HH:mm:ss") + "  " + AppLog.Sanitize(text) + Environment.NewLine + _log.Text;
        }

        static FontFamily UiFont()
        {
            return Loc.Language == Loc.Chinese
                ? new FontFamily("Microsoft YaHei UI")
                : new FontFamily("Segoe UI");
        }

        static int LanguageIndex(string language)
        {
            language = Loc.Normalize(language);
            if (language == Loc.Chinese) return 1;
            if (language == Loc.Russian) return 2;
            return 0;
        }

        static Slider MakeSlider(double min, double max, double tick, bool snap)
        {
            return new Slider
            {
                Minimum = min,
                Maximum = max,
                TickFrequency = tick,
                IsSnapToTickEnabled = snap,
                IsMoveToPointEnabled = true,
                Style = UiChrome.SliderStyle(),
                Margin = new Thickness(0, 4, 0, 8),
                HorizontalAlignment = HorizontalAlignment.Left
            };
        }

        static TextBlock Header(string key)
        {
            return new TextBlock
            {
                Tag = key,
                Text = Loc.T(key),
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 12, 0, 6),
                Foreground = Brushes.White
            };
        }

        static TextBlock Line(string text)
        {
            return new TextBlock { Text = text, Margin = new Thickness(0, 0, 0, 4), TextWrapping = TextWrapping.Wrap };
        }

        static TextBlock Label(string key)
        {
            return new TextBlock
            {
                Tag = key,
                Text = Loc.T(key),
                Margin = new Thickness(0, 6, 0, 2),
                Foreground = Brushes.LightGray
            };
        }

        static Button Btn(string key, Action click)
        {
            var b = BtnText(Loc.T(key), click);
            b.Tag = key;
            return b;
        }

        static Button BtnText(string text, Action click)
        {
            var b = new Button
            {
                Content = text,
                Margin = new Thickness(0, 0, 8, 8),
                Padding = new Thickness(10, 4, 10, 4),
                Background = new SolidColorBrush(Color.FromRgb(48, 54, 68)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(80, 90, 110))
            };
            b.Click += (s, e) => click();
            return b;
        }

        static TextBox Field(string text, double width)
        {
            return new TextBox
            {
                Text = text,
                Width = width,
                Margin = new Thickness(0, 0, 8, 8),
                Padding = new Thickness(6, 4, 6, 4)
            };
        }

        static CheckBox Check(string key, bool value)
        {
            return new CheckBox
            {
                Tag = key,
                Content = Loc.T(key),
                IsChecked = value,
                Foreground = Brushes.WhiteSmoke,
                Margin = new Thickness(0, 0, 0, 6)
            };
        }

        static RadioButton Radio(string key, bool value)
        {
            return new RadioButton
            {
                Tag = key,
                Content = Loc.T(key),
                IsChecked = value,
                Foreground = Brushes.WhiteSmoke,
                Margin = new Thickness(0, 0, 16, 8),
                GroupName = "profile"
            };
        }
    }
}
