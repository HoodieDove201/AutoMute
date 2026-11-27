using System;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using AutoMute.Core;
using AutoMute.Services;

namespace AutoMute.UI
{
    public class TrayApplicationContext : ApplicationContext
    {
        private readonly ConfigStore _configStore;
        private readonly IAudioController _audio;
        private readonly ISystemStateProvider _stateProvider;
        private readonly RuleEngine _engine;
        private readonly EventWaitHandle _showWindowEvent;
        private readonly ManualResetEvent _exitSignal;
        private readonly Thread _ipcThread;

        private readonly Control _marshalControl;
        private readonly ContextMenuStrip _trayMenu;
        private readonly Font _boldMenuFont;
        private readonly NotifyIcon _notifyIcon;
        private readonly System.Windows.Forms.Timer _pollTimer;

        private readonly ToolStripMenuItem _openMenuItem;
        private readonly ToolStripMenuItem _statusMenuItem;
        private readonly ToolStripMenuItem _pause15MenuItem;
        private readonly ToolStripMenuItem _pause60MenuItem;
        private readonly ToolStripMenuItem _pauseIndefMenuItem;
        private readonly ToolStripMenuItem _resumeMenuItem;
        private readonly ToolStripMenuItem _exitMenuItem;

        private readonly Icon _monitoringIcon;
        private readonly Icon _mutedIcon;
        private readonly Icon _cappedIcon;
        private readonly Icon _pausedIcon;

        private AppConfig _config;
        private MainForm _mainForm;
        private SystemSnapshot _lastSnapshot;
        private EvaluationResult _lastResult;
        private bool _disposed;

        public TrayApplicationContext(bool startMinimized, EventWaitHandle showWindowEvent)
        {
            _configStore = new ConfigStore();
            _config = _configStore.Load();
            Loc.SetLanguage(_config.Language);

            _audio = new CoreAudioService();
            _stateProvider = new SystemStateProvider(_audio);
            _engine = new RuleEngine(_audio);
            _showWindowEvent = showWindowEvent;
            _exitSignal = new ManualResetEvent(false);

            _marshalControl = new Control();
            IntPtr handle = _marshalControl.Handle;
            if (handle == IntPtr.Zero)
            {
            }

            _monitoringIcon = IconFactory.CreateTrayIcon(EngineStatus.Monitoring);
            _mutedIcon = IconFactory.CreateTrayIcon(EngineStatus.AutoMuted);
            _cappedIcon = IconFactory.CreateTrayIcon(EngineStatus.AutoCapped);
            _pausedIcon = IconFactory.CreateTrayIcon(EngineStatus.Paused);

            _trayMenu = new ContextMenuStrip();
            _openMenuItem = new ToolStripMenuItem();
            _boldMenuFont = new Font(_openMenuItem.Font, FontStyle.Bold);
            _openMenuItem.Font = _boldMenuFont;
            _openMenuItem.Click += delegate { ShowMainWindow(); };

            _statusMenuItem = new ToolStripMenuItem();
            _statusMenuItem.Enabled = false;

            _pause15MenuItem = new ToolStripMenuItem();
            _pause15MenuItem.Click += delegate { PauseFor(TimeSpan.FromMinutes(15)); };

            _pause60MenuItem = new ToolStripMenuItem();
            _pause60MenuItem.Click += delegate { PauseFor(TimeSpan.FromHours(1)); };

            _pauseIndefMenuItem = new ToolStripMenuItem();
            _pauseIndefMenuItem.Click += delegate { PauseIndefinitely(); };

            _resumeMenuItem = new ToolStripMenuItem();
            _resumeMenuItem.Click += delegate { ResumeMonitoring(); };

            _exitMenuItem = new ToolStripMenuItem();
            _exitMenuItem.Click += delegate { ExitApplication(); };

            _trayMenu.Items.Add(_openMenuItem);
            _trayMenu.Items.Add(_statusMenuItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_pause15MenuItem);
            _trayMenu.Items.Add(_pause60MenuItem);
            _trayMenu.Items.Add(_pauseIndefMenuItem);
            _trayMenu.Items.Add(_resumeMenuItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_exitMenuItem);

            _notifyIcon = new NotifyIcon();
            _notifyIcon.Icon = _monitoringIcon;
            _notifyIcon.ContextMenuStrip = _trayMenu;
            _notifyIcon.Visible = true;
            _notifyIcon.DoubleClick += delegate { ShowMainWindow(); };

            ApplyLocalizedMenuTexts();

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = _config.PollIntervalMs;
            _pollTimer.Tick += delegate { EvaluateNow(); };

            NetworkChange.NetworkAddressChanged += OnSystemEventChanged;
            SystemEvents.DisplaySettingsChanged += OnSystemEventChanged;

            if (_showWindowEvent != null)
            {
                _ipcThread = new Thread(WaitForShowSignal);
                _ipcThread.IsBackground = true;
                _ipcThread.Start();
            }

            EvaluateNow();
            _pollTimer.Start();

            if (!startMinimized && !_config.StartMinimized)
            {
                ShowMainWindow();
            }
        }

        public AppConfig CurrentConfig
        {
            get { return _config; }
        }

        public RuleEngine Engine
        {
            get { return _engine; }
        }

        public void UpdateConfig(AppConfig newConfig)
        {
            _config = ConfigStore.Normalize(newConfig ?? new AppConfig());
            Loc.SetLanguage(_config.Language);
            _configStore.Save(_config);
            _pollTimer.Interval = _config.PollIntervalMs;

            ApplyLocalizedMenuTexts();
            if (_mainForm != null && !_mainForm.IsDisposed)
            {
                _mainForm.ApplyLanguage();
            }

            EvaluateNow();
        }

        public void PauseFor(TimeSpan duration)
        {
            _engine.PauseFor(duration, DateTime.Now);
            EvaluateNow();
        }

        public void PauseIndefinitely()
        {
            _engine.PauseIndefinitely();
            EvaluateNow();
        }

        public void ResumeMonitoring()
        {
            _engine.Resume();
            EvaluateNow();
        }

        public void EvaluateNow()
        {
            if (_disposed) return;

            SystemSnapshot snapshot = _stateProvider.CaptureSnapshot();
            EvaluationResult result = _engine.Evaluate(_config, snapshot);

            _lastSnapshot = snapshot;
            _lastResult = result;

            UpdateTrayUi(result);

            if (result.ShouldNotify && _config.ShowNotifications && !string.IsNullOrEmpty(result.NotificationMessage))
            {
                _notifyIcon.ShowBalloonTip(3500, result.NotificationTitle, result.NotificationMessage, ToolTipIcon.Info);
            }

            if (_mainForm != null && !_mainForm.IsDisposed && _mainForm.Visible)
            {
                _mainForm.UpdateLiveState(snapshot, result, _audio, _engine);
            }
        }

        public void ShowMainWindow()
        {
            if (_disposed) return;

            if (_mainForm == null || _mainForm.IsDisposed)
            {
                _mainForm = new MainForm(this, _config);
            }

            if (_lastSnapshot == null)
            {
                EvaluateNow();
            }
            else
            {
                _mainForm.UpdateLiveState(_lastSnapshot, _lastResult, _audio, _engine);
            }

            if (!_mainForm.Visible)
            {
                _mainForm.Show();
            }
            if (_mainForm.WindowState == FormWindowState.Minimized)
            {
                _mainForm.WindowState = FormWindowState.Normal;
            }
            _mainForm.Activate();
        }

        private void ApplyLocalizedMenuTexts()
        {
            _openMenuItem.Text = Loc.T("TrayOpenSettings");
            _pause15MenuItem.Text = Loc.T("TrayPause15");
            _pause60MenuItem.Text = Loc.T("TrayPause60");
            _pauseIndefMenuItem.Text = Loc.T("TrayPauseIndef");
            _resumeMenuItem.Text = Loc.T("TrayResume");
            _exitMenuItem.Text = Loc.T("TrayExit");

            if (_lastResult != null)
            {
                UpdateTrayUi(_lastResult);
            }
            else
            {
                _statusMenuItem.Text = Loc.T("TrayStatusInit");
                _notifyIcon.Text = TruncateForNotifyIcon(Loc.F("TrayTooltipPrefix", Loc.T("StatusMonitoring")));
            }
        }

        private void UpdateTrayUi(EvaluationResult result)
        {
            bool paused = result.Status == EngineStatus.Paused;
            _resumeMenuItem.Enabled = paused;
            _pause15MenuItem.Enabled = !paused;
            _pause60MenuItem.Enabled = !paused;
            _pauseIndefMenuItem.Enabled = !paused;

            string statusText;
            if (result.Status == EngineStatus.Paused)
            {
                _notifyIcon.Icon = _pausedIcon;
                if (_engine.IsPausedIndefinitely)
                {
                    statusText = Loc.T("StatusPausedIndef");
                }
                else if (_engine.PausedUntil.HasValue)
                {
                    statusText = Loc.F("StatusPausedUntil", _engine.PausedUntil.Value);
                }
                else
                {
                    statusText = Loc.T("StatusPaused");
                }
            }
            else if (result.Status == EngineStatus.AutoMuted)
            {
                _notifyIcon.Icon = _mutedIcon;
                statusText = result.ActiveRuleNames.Count > 0
                    ? Loc.F("StatusAutoMutedWith", string.Join(", ", result.ActiveRuleNames.ToArray()))
                    : Loc.T("StatusAutoMuted");
            }
            else if (result.Status == EngineStatus.AutoCapped)
            {
                _notifyIcon.Icon = _cappedIcon;
                statusText = result.ActiveRuleNames.Count > 0
                    ? Loc.F("StatusAutoCappedWith", string.Join(", ", result.ActiveRuleNames.ToArray()))
                    : Loc.T("StatusAutoCapped");
            }
            else
            {
                _notifyIcon.Icon = _monitoringIcon;
                statusText = Loc.T("StatusMonitoring");
            }

            _statusMenuItem.Text = Loc.F("TrayStatusPrefix", statusText);
            _notifyIcon.Text = TruncateForNotifyIcon(Loc.F("TrayTooltipPrefix", statusText));
        }

        private static string TruncateForNotifyIcon(string text)
        {
            if (string.IsNullOrEmpty(text)) return "AutoMute";
            if (text.Length <= 63) return text;
            return text.Substring(0, 60) + "...";
        }

        private void OnSystemEventChanged(object sender, EventArgs e)
        {
            TriggerAsyncEvaluate();
        }

        private void TriggerAsyncEvaluate()
        {
            if (_disposed) return;
            try
            {
                if (_marshalControl != null && !_marshalControl.IsDisposed && _marshalControl.IsHandleCreated)
                {
                    _marshalControl.BeginInvoke(new MethodInvoker(EvaluateNow));
                }
            }
            catch
            {
            }
        }

        private void WaitForShowSignal()
        {
            WaitHandle[] handles = new WaitHandle[] { _showWindowEvent, _exitSignal };
            while (!_disposed)
            {
                try
                {
                    int index = WaitHandle.WaitAny(handles);
                    if (index == 0 && !_disposed)
                    {
                        if (_marshalControl != null && !_marshalControl.IsDisposed && _marshalControl.IsHandleCreated)
                        {
                            _marshalControl.BeginInvoke(new MethodInvoker(ShowMainWindow));
                        }
                    }
                    else
                    {
                        break;
                    }
                }
                catch
                {
                    break;
                }
            }
        }

        private void ExitApplication()
        {
            DisposeResources();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeResources();
            }
            base.Dispose(disposing);
        }

        private void DisposeResources()
        {
            if (_disposed) return;
            _disposed = true;

            try { NetworkChange.NetworkAddressChanged -= OnSystemEventChanged; } catch { }
            try { SystemEvents.DisplaySettingsChanged -= OnSystemEventChanged; } catch { }

            try { _exitSignal.Set(); } catch { }
            try { _pollTimer.Stop(); _pollTimer.Dispose(); } catch { }
            try
            {
                if (_mainForm != null && !_mainForm.IsDisposed)
                {
                    _mainForm.AllowClose();
                    _mainForm.Close();
                    _mainForm.Dispose();
                }
            }
            catch { }

            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            catch { }

            try { _monitoringIcon.Dispose(); } catch { }
            try { _mutedIcon.Dispose(); } catch { }
            try { _cappedIcon.Dispose(); } catch { }
            try { _pausedIcon.Dispose(); } catch { }
            try { _trayMenu.Dispose(); } catch { }
            try { _boldMenuFont.Dispose(); } catch { }
            try { _marshalControl.Dispose(); } catch { }
            try { _exitSignal.Dispose(); } catch { }
        }
    }
}
