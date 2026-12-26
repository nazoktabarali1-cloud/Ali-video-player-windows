using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AliPlayer.Models;
using AliPlayer.Services;
using Microsoft.Win32;

namespace AliPlayer;

public partial class MainWindow : Window
{
    private readonly StorageService _storage = new();
    private readonly PlayerService _player;
    private readonly DispatcherTimer _uiTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
    private readonly DispatcherTimer _sleepTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private bool _isSeeking;
    private bool _isLocked;
    private bool _isDrawerOpen;
    private bool _isDualPlay;
    private bool _isFullscreen;
    private bool _isHolding2x;
    private float _rateBefore2x = 1.0f;
    private TimeSpan _sleepRemaining = TimeSpan.Zero;
    private WindowStyle _prevStyle;
    private WindowState _prevState;
    private bool _suppressUiEvents = true;

    public MainWindow()
    {
        InitializeComponent();

        _player = new PlayerService(_storage.Data.Settings);
        PrimaryVideoView.MediaPlayer = _player.PrimaryPlayer;
        SecondaryVideoView.MediaPlayer = _player.SecondaryPlayer;

        ApplySettingsToControls();
        ApplyLanguage(_storage.Data.Settings.Language);
        RefreshLists();

        _uiTimer.Tick += UiTimer_Tick;
        _uiTimer.Start();

        _toastTimer.Tick += (_, _) =>
        {
            ToastBorder.Visibility = Visibility.Collapsed;
            _toastTimer.Stop();
        };

        _sleepTimer.Tick += SleepTimer_Tick;
        _suppressUiEvents = false;
    }

    private void ApplySettingsToControls()
    {
        var s = _storage.Data.Settings;
        TxtSubFont.Text = s.SubtitleFont;
        SldSubSize.Value = s.SubtitleSize;
        SldSubDelay.Value = s.SubtitleDelayMs;
        TxtCacheMs.Text = s.NetworkCachingMs.ToString();
        SldVolume.Value = s.DefaultVolume;
        StatsOverlay.Visibility = s.ShowStatsOverlay ? Visibility.Visible : Visibility.Collapsed;

        foreach (ComboBoxItem item in CmbDecoder.Items)
        {
            if (item.Tag?.ToString() == s.Decoder.ToString())
            {
                CmbDecoder.SelectedItem = item;
                break;
            }
        }
    }

    private void ApplyLanguage(AppLanguage lang)
    {
        bool fa = lang == AppLanguage.FA;
        FlowDirection = fa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        BtnLang.Content = fa ? "EN" : "فا";

        BtnOpenFile.Content = fa ? "باز کردن فایل" : "Open File";
        BtnOpenUrl.Content = fa ? "استریم / لینک" : "Stream URL";
        LblDecoder.Text = fa ? "دیکودر:" : "Decoder:";
        BtnStats.Content = fa ? "آمار" : "Stats";
        BtnDrawer.Content = fa ? "ابزارها" : "Tools";
        BtnLock.Content = _isLocked ? (fa ? "باز کردن قفل" : "Unlock") : (fa ? "قفل" : "Lock");

        TabPlaylist.Header = fa ? "لیست پخش" : "Playlist";
        TabHistory.Header = fa ? "تاریخچه / نشان" : "History / Marks";
        TabSubAudio.Header = fa ? "زیرنویس / صدا" : "Sub / Audio";
        TabSettings.Header = fa ? "بافر / تایمر" : "Buffer / Timer";

        BtnClearPlaylist.Content = fa ? "پاک‌سازی لیست" : "Clear Playlist";
        LblBookmarks.Text = fa ? "نشانه‌گذاری‌ها" : "Bookmarks";
        LblHistory.Text = fa ? "تاریخچه پخش" : "Playback History";
        BtnLoadSub.Content = fa ? "بارگذاری زیرنویس خارجی" : "Load External Subtitle";
        LblSubFont.Text = fa ? "فونت زیرنویس:" : "Subtitle Font:";
        LblSubSize.Text = fa ? "اندازه زیرنویس:" : "Subtitle Size:";
        BtnApplySubSettings.Content = fa ? "اعمال تنظیمات زیرنویس" : "Apply Subtitle Settings";
        BtnResetEq.Content = fa ? "ریست اکولایزر" : "Reset EQ";
        LblCache.Text = fa ? "بافر شبکه (ms):" : "Network Buffer (ms):";
        BtnApplyCache.Content = fa ? "ذخیره و اعمال بافر" : "Save & Apply Buffer";
        LblSleepTitle.Text = fa ? "تایمر خواب (دقیقه)" : "Sleep Timer (min)";
        BtnSleepCancel.Content = fa ? "لغو" : "Cancel";
        BtnOpenSecond.Content = fa ? "انتخاب ویدیوی دوم" : "Select 2nd Video";
        BtnSecondPlayPause.Content = fa ? "پخش / مکث" : "Play / Pause";
        BtnSecondMute.Content = fa ? "بی‌صدا" : "Mute";
        LblSpeed.Text = fa ? "سرعت:" : "Speed:";
        BtnBookmark.Content = fa ? "★ نشان" : "★ Mark";
        UpdatePlayButtonText();
    }

    private void ShowToast(string message)
    {
        TxtToast.Text = message;
        ToastBorder.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        var p = _player.PrimaryPlayer;
        if (p.Length > 0 && !_isSeeking)
        {
            SldSeek.Maximum = p.Length;
            SldSeek.Value = Math.Clamp(p.Time, 0, p.Length);
        }

        TxtCurrentTime.Text = TimeSpan.FromMilliseconds(Math.Max(0, p.Time)).ToString(@"hh\:mm\:ss");
        TxtTotalTime.Text = TimeSpan.FromMilliseconds(Math.Max(0, p.Length)).ToString(@"hh\:mm\:ss");
        UpdatePlayButtonText();

        // A-B Repeat
        if (_player.RepeatA.HasValue && _player.RepeatB.HasValue && _player.RepeatB > _player.RepeatA)
        {
            if (p.Time >= _player.RepeatB.Value)
                p.Time = _player.RepeatA.Value;
        }

        // Stats overlay
        if (StatsOverlay.Visibility == Visibility.Visible)
        {
            var (fps, dropped, decoded, bitrate, res) = _player.GetStats();
            TxtStats.Text = $"FPS: {fps:0.0} | Drop: {dropped} | Dec: {decoded} | {bitrate:0.00} Mbps | {res} | {_storage.Data.Settings.Decoder}";
        }
    }

    private void UpdatePlayButtonText()
    {
        bool fa = _storage.Data.Settings.Language == AppLanguage.FA;
        BtnPlayPause.Content = _player.PrimaryPlayer.IsPlaying
            ? (fa ? "⏸ مکث" : "⏸ Pause")
            : (fa ? "▶ پخش" : "▶ Play");
    }

    private void PlayPath(string path, long seekMs = 0)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        _player.LoadMedia(path, _player.PrimaryPlayer, isSecondary: false, _storage.Data.Settings);
        if (seekMs > 0)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                _player.PrimaryPlayer.Time = seekMs;
            });
        }
        TxtTitle.Text = path.StartsWith("http", StringComparison.OrdinalIgnoreCase) || path.StartsWith("rtsp", StringComparison.OrdinalIgnoreCase)
            ? path
            : Path.GetFileName(path);

        _storage.AddOrUpdateHistory(path, seekMs, _player.PrimaryPlayer.Length);
        RefreshLists();
    }

    private void RefreshLists()
    {
        LstPlaylist.ItemsSource = null;
        LstPlaylist.ItemsSource = _storage.Data.Playlist;

        LstBookmarks.ItemsSource = null;
        LstBookmarks.ItemsSource = _storage.Data.Bookmarks
            .Select(b => $"{b.Timecode}  |  {b.Title}")
            .ToList();

        LstHistory.ItemsSource = null;
        LstHistory.ItemsSource = _storage.Data.History
            .Select(h => $"{h.DisplayTime}  |  {h.Title}")
            .ToList();
    }

    // ---- File / URL / M3U ----
    private void BtnOpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Video/Audio|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.webm;*.ts;*.flv;*.m3u;*.m3u8;*.mp3;*.flac;*.wav|All Files|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            if (dlg.FileName.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase))
                LoadM3UFile(dlg.FileName);
            else
                PlayPath(dlg.FileName);
        }
    }

    private void BtnOpenUrl_Click(object sender, RoutedEventArgs e)
    {
        bool fa = _storage.Data.Settings.Language == AppLanguage.FA;
        var win = new Window
        {
            Title = fa ? "باز کردن استریم / لینک شبکه" : "Open Network Stream",
            Width = 520,
            Height = 155,
            Background = Background,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize
        };

        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock
        {
            Text = "HTTP / HLS (.m3u8) / DASH (.mpd) / RTSP:",
            Foreground = Foreground,
            Margin = new Thickness(0, 0, 0, 6)
        });
        var txt = new TextBox
        {
            Style = (Style)FindResource("GlassTextBox"),
            FlowDirection = FlowDirection.LeftToRight
        };
        var ok = new Button
        {
            Style = (Style)FindResource("AccentButton"),
            Content = fa ? "پخش" : "Play",
            Width = 90,
            Margin = new Thickness(0, 10, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        ok.Click += (_, _) => { win.DialogResult = true; win.Close(); };
        panel.Children.Add(txt);
        panel.Children.Add(ok);
        win.Content = panel;

        if (win.ShowDialog() == true && !string.IsNullOrWhiteSpace(txt.Text))
            PlayPath(txt.Text.Trim());
    }

    private void BtnOpenM3U_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "M3U Playlist|*.m3u;*.m3u8|All Files|*.*" };
        if (dlg.ShowDialog() == true)
            LoadM3UFile(dlg.FileName);
    }

    private void LoadM3UFile(string file)
    {
        var items = _storage.ParseM3U(file);
        if (items.Count == 0) return;

        _storage.Data.Playlist = items;
        _storage.Save();
        RefreshLists();
        DrawerCol.Width = new GridLength(300);
        _isDrawerOpen = true;
        DrawerTabs.SelectedIndex = 0;
        PlayPath(items[0].UrlOrPath);
        ShowToast($"M3U: {items.Count} items");
    }

    // ---- Transport Controls ----
    private void BtnPlayPause_Click(object sender, RoutedEventArgs e) => TogglePlayPause();
    private void TogglePlayPause()
    {
        if (_player.PrimaryPlayer.IsPlaying) _player.PrimaryPlayer.Pause();
        else _player.PrimaryPlayer.Play();
        UpdatePlayButtonText();
    }

    private void BtnStop_Click(object sender, RoutedEventArgs e)
    {
        _player.PrimaryPlayer.Stop();
        UpdatePlayButtonText();
    }

    private void BtnBack10_Click(object sender, RoutedEventArgs e) =>
        _player.PrimaryPlayer.Time = Math.Max(0, _player.PrimaryPlayer.Time - 10000);

    private void BtnFwd10_Click(object sender, RoutedEventArgs e) =>
        _player.PrimaryPlayer.Time = Math.Min(_player.PrimaryPlayer.Length, _player.PrimaryPlayer.Time + 10000);

    private void SldSeek_MouseDown(object sender, MouseButtonEventArgs e) => _isSeeking = true;
    private void SldSeek_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _player.PrimaryPlayer.Time = (long)SldSeek.Value;
        _isSeeking = false;
    }

    private void CmbSpeed_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || _player == null) return;
        if (CmbSpeed.SelectedItem is ComboBoxItem item && float.TryParse(item.Tag?.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rate))
        {
            _player.PrimaryPlayer.SetRate(rate);
            ShowToast($"{rate:0.##}x");
        }
    }

    private void BtnHold2x_Down(object sender, MouseButtonEventArgs e) => StartHold2x();
    private void BtnHold2x_Up(object sender, RoutedEventArgs e) => EndHold2x();

    private void StartHold2x()
    {
        if (_isHolding2x) return;
        _isHolding2x = true;
        _rateBefore2x = _player.PrimaryPlayer.Rate;
        _player.PrimaryPlayer.SetRate(2.0f);
        ShowToast("2.0x ▶▶");
    }

    private void EndHold2x()
    {
        if (!_isHolding2x) return;
        _isHolding2x = false;
        _player.PrimaryPlayer.SetRate(_rateBefore2x > 0 ? _rateBefore2x : 1.0f);
    }

    private void VideoArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && !_isLocked) ToggleFullscreen();
    }

    private void VideoArea_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) { }

    // ---- Volume & Boost ----
    private void SldVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || _player == null) return;
        int vol = (int)SldVolume.Value;
        _player.PrimaryPlayer.Volume = vol;
        TxtVolume.Text = $"{vol}%";
        _storage.Data.Settings.DefaultVolume = vol;
    }

    private void BtnMute_Click(object sender, RoutedEventArgs e)
    {
        _player.PrimaryPlayer.Mute = !_player.PrimaryPlayer.Mute;
        BtnMute.Content = _player.PrimaryPlayer.Mute ? "🔇" : "🔊";
    }

    // ---- A-B Repeat ----
    private void BtnRepeatA_Click(object sender, RoutedEventArgs e)
    {
        _player.RepeatA = _player.PrimaryPlayer.Time;
        ShowToast($"A = {TimeSpan.FromMilliseconds(_player.RepeatA.Value):hh\\:mm\\:ss}");
    }

    private void BtnRepeatB_Click(object sender, RoutedEventArgs e)
    {
        _player.RepeatB = _player.PrimaryPlayer.Time;
        ShowToast($"B = {TimeSpan.FromMilliseconds(_player.RepeatB.Value):hh\\:mm\\:ss}");
    }

    private void BtnRepeatClear_Click(object sender, RoutedEventArgs e)
    {
        _player.RepeatA = null;
        _player.RepeatB = null;
        ShowToast("A-B cleared");
    }

    // ---- Bookmarks, Screenshot, History ----
    private void BtnBookmark_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_player.CurrentPath)) return;
        var b = new BookmarkItem
        {
            MediaPath = _player.CurrentPath,
            Title = Path.GetFileName(_player.CurrentPath),
            PositionMs = _player.PrimaryPlayer.Time
        };
        _storage.Data.Bookmarks.Insert(0, b);
        _storage.Save();
        RefreshLists();
        ShowToast($"★ {b.Timecode}");
    }

    private void BtnScreenshot_Click(object sender, RoutedEventArgs e)
    {
        var path = _player.TakeScreenshot();
        ShowToast($"Saved: {Path.GetFileName(path)}");
    }

    private void LstPlaylist_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (LstPlaylist.SelectedItem is PlaylistItem item)
            PlayPath(item.UrlOrPath);
    }

    private void BtnClearPlaylist_Click(object sender, RoutedEventArgs e)
    {
        _storage.Data.Playlist.Clear();
        _storage.Save();
        RefreshLists();
    }

    private void LstBookmarks_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        int idx = LstBookmarks.SelectedIndex;
        if (idx >= 0 && idx < _storage.Data.Bookmarks.Count)
        {
            var b = _storage.Data.Bookmarks[idx];
            PlayPath(b.MediaPath, b.PositionMs);
        }
    }

    private void LstHistory_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        int idx = LstHistory.SelectedIndex;
        if (idx >= 0 && idx < _storage.Data.History.Count)
        {
            var h = _storage.Data.History[idx];
            PlayPath(h.MediaPath, h.LastPositionMs);
        }
    }

    // ---- Decoder / Dual Play / Drawer / Stats / Lock / Language ----
    private void CmbDecoder_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || _player == null) return;
        if (CmbDecoder.SelectedItem is ComboBoxItem item && Enum.TryParse<DecoderMode>(item.Tag?.ToString(), out var mode))
        {
            _storage.Data.Settings.Decoder = mode;
            _storage.Save();
            _player.Reinitialize(_storage.Data.Settings);
            PrimaryVideoView.MediaPlayer = _player.PrimaryPlayer;
            SecondaryVideoView.MediaPlayer = _player.SecondaryPlayer;
            ShowToast($"Decoder: {mode}");
        }
    }

    private void BtnDualPlay_Click(object sender, RoutedEventArgs e)
    {
        _isDualPlay = !_isDualPlay;
        SecondaryCol.Width = _isDualPlay ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        if (!_isDualPlay) _player.SecondaryPlayer.Stop();
    }

    private void BtnOpenSecond_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Video|*.mp4;*.mkv;*.avi;*.mov;*.webm;*.ts|All Files|*.*" };
        if (dlg.ShowDialog() == true)
            _player.LoadMedia(dlg.FileName, _player.SecondaryPlayer, isSecondary: true, _storage.Data.Settings);
    }

    private void BtnSecondPlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_player.SecondaryPlayer.IsPlaying) _player.SecondaryPlayer.Pause();
        else _player.SecondaryPlayer.Play();
    }

    private void BtnSecondMute_Click(object sender, RoutedEventArgs e) =>
        _player.SecondaryPlayer.Mute = !_player.SecondaryPlayer.Mute;

    private void BtnDrawer_Click(object sender, RoutedEventArgs e)
    {
        _isDrawerOpen = !_isDrawerOpen;
        DrawerCol.Width = _isDrawerOpen ? new GridLength(300) : new GridLength(0);
    }

    private void BtnStats_Click(object sender, RoutedEventArgs e)
    {
        bool show = StatsOverlay.Visibility != Visibility.Visible;
        StatsOverlay.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _storage.Data.Settings.ShowStatsOverlay = show;
        _storage.Save();
    }

    private void BtnLang_Click(object sender, RoutedEventArgs e)
    {
        var next = _storage.Data.Settings.Language == AppLanguage.FA ? AppLanguage.EN : AppLanguage.FA;
        _storage.Data.Settings.Language = next;
        _storage.Save();
        ApplyLanguage(next);
    }

    private void BtnLock_Click(object sender, RoutedEventArgs e)
    {
        _isLocked = !_isLocked;
        BottomBar.IsEnabled = !_isLocked;
        BtnOpenFile.IsEnabled = !_isLocked;
        BtnOpenUrl.IsEnabled = !_isLocked;
        BtnDrawer.IsEnabled = !_isLocked;
        CmbDecoder.IsEnabled = !_isLocked;
        ApplyLanguage(_storage.Data.Settings.Language);
        ShowToast(_isLocked ? "Controls Locked" : "Unlocked");
    }

    private void BtnFullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void ToggleFullscreen()
    {
        _isFullscreen = !_isFullscreen;
        if (_isFullscreen)
        {
            _prevStyle = WindowStyle;
            _prevState = WindowState;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            TopBar.Visibility = Visibility.Collapsed;
        }
        else
        {
            WindowStyle = _prevStyle;
            WindowState = _prevState;
            TopBar.Visibility = Visibility.Visible;
        }
    }

    // ---- Subtitle & Equalizer ----
    private void BtnLoadSub_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Subtitles|*.srt;*.ass;*.ssa;*.vtt;*.sub|All Files|*.*" };
        if (dlg.ShowDialog() == true)
        {
            bool ok = _player.LoadSubtitle(dlg.FileName);
            ShowToast(ok ? "Subtitle Loaded" : "Subtitle Failed");
        }
    }

    private void SldSubDelay_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || _player == null) return;
        long ms = (long)SldSubDelay.Value;
        _player.SetSubtitleDelayMs(ms);
        _storage.Data.Settings.SubtitleDelayMs = ms;
        LblSubDelay.Text = $"Subtitle Delay (ms): {ms}";
    }

    private void BtnApplySubSettings_Click(object sender, RoutedEventArgs e)
    {
        _storage.Data.Settings.SubtitleFont = string.IsNullOrWhiteSpace(TxtSubFont.Text) ? "Tahoma" : TxtSubFont.Text.Trim();
        _storage.Data.Settings.SubtitleSize = (int)SldSubSize.Value;
        _storage.Save();
        _player.Reinitialize(_storage.Data.Settings);
        PrimaryVideoView.MediaPlayer = _player.PrimaryPlayer;
        ShowToast("Subtitle settings applied");
    }

    private void EqSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || _player == null) return;
        float preamp = (float)SldEqPreamp.Value;
        float[] bands =
        {
            (float)SldEq1.Value, (float)SldEq1.Value,
            (float)SldEq2.Value, (float)SldEq2.Value,
            (float)SldEq3.Value, (float)SldEq3.Value,
            (float)SldEq4.Value, (float)SldEq4.Value,
            (float)SldEq5.Value, (float)SldEq5.Value
        };
        _player.ApplyEqualizer(preamp, bands);
    }

    private void BtnResetEq_Click(object sender, RoutedEventArgs e)
    {
        SldEqPreamp.Value = 0;
        SldEq1.Value = 0;
        SldEq2.Value = 0;
        SldEq3.Value = 0;
        SldEq4.Value = 0;
        SldEq5.Value = 0;
    }

    // ---- Buffer & Sleep Timer ----
    private void BtnApplyCache_Click(object sender, RoutedEventArgs e)
    {
        if (int.TryParse(TxtCacheMs.Text, out int ms))
        {
            _storage.Data.Settings.NetworkCachingMs = Math.Clamp(ms, 200, 10000);
            _storage.Save();
            _player.Reinitialize(_storage.Data.Settings);
            PrimaryVideoView.MediaPlayer = _player.PrimaryPlayer;
            ShowToast($"Buffer: {_storage.Data.Settings.NetworkCachingMs} ms");
        }
    }

    private void BtnSleepPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out int min))
        {
            _sleepRemaining = TimeSpan.FromMinutes(min);
            _sleepTimer.Start();
            TxtSleepStatus.Text = _sleepRemaining.ToString(@"hh\:mm\:ss");
            ShowToast($"Sleep: {min}m");
        }
    }

    private void BtnSleepCancel_Click(object sender, RoutedEventArgs e)
    {
        _sleepTimer.Stop();
        _sleepRemaining = TimeSpan.Zero;
        TxtSleepStatus.Text = _storage.Data.Settings.Language == AppLanguage.FA ? "غیرفعال" : "Off";
    }

    private void SleepTimer_Tick(object? sender, EventArgs e)
    {
        _sleepRemaining -= TimeSpan.FromSeconds(1);
        if (_sleepRemaining <= TimeSpan.Zero)
        {
            _sleepTimer.Stop();
            _player.PrimaryPlayer.Pause();
            TxtSleepStatus.Text = "00:00:00";
            ShowToast("Sleep Timer Triggered");
        }
        else
        {
            TxtSleepStatus.Text = _sleepRemaining.ToString(@"hh\:mm\:ss");
        }
    }

    // ---- Drag & Drop + Shortcuts ----
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            var file = files[0];
            if (file.EndsWith(".srt", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".ass", StringComparison.OrdinalIgnoreCase))
                _player.LoadSubtitle(file);
            else if (file.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase))
                LoadM3UFile(file);
            else
                PlayPath(file);
        }
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;
        if (e.Key == Key.L) { BtnLock_Click(sender, e); return; }
        if (_isLocked) return;

        switch (e.Key)
        {
            case Key.Space:
                if (e.IsRepeat) StartHold2x();
                else TogglePlayPause();
                break;
            case Key.Right:
                _player.PrimaryPlayer.Time = Math.Min(_player.PrimaryPlayer.Length, _player.PrimaryPlayer.Time + 5000);
                break;
            case Key.Left:
                _player.PrimaryPlayer.Time = Math.Max(0, _player.PrimaryPlayer.Time - 5000);
                break;
            case Key.F:
                ToggleFullscreen();
                break;
            case Key.M:
                BtnMute_Click(sender, e);
                break;
            case Key.S:
                BtnScreenshot_Click(sender, e);
                break;
            case Key.B:
                BtnBookmark_Click(sender, e);
                break;
            case Key.Escape:
                if (_isFullscreen) ToggleFullscreen();
                break;
        }
    }

    private void Window_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && _isHolding2x)
            EndHold2x();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!string.IsNullOrEmpty(_player.CurrentPath))
            _storage.AddOrUpdateHistory(_player.CurrentPath, _player.PrimaryPlayer.Time, _player.PrimaryPlayer.Length);
        _storage.Save();
        _uiTimer.Stop();
        _sleepTimer.Stop();
        _player.Dispose();
    }
}
