using System;
using System.Drawing;
using System.Windows.Forms;
using AutoMute.Core;
using AutoMute.Services;

namespace AutoMute.UI
{
    public class MainForm : Form
    {
        private readonly TrayApplicationContext _tray;
        private readonly Icon _windowIcon;
        private AppConfig _config;
        private bool _allowClose;
        private bool _suppressEvents;

        private Font _enUiFont;
        private Font _enCardFont;
        private Font _enBadgeFont;
        private Font _enRulesFont;
        private Font _jaUiFont;
        private Font _jaCardFont;
        private Font _jaBadgeFont;
        private Font _jaRulesFont;

        private Label _statusTitleLabel;
        private Label _statusBadgeLabel;
        private Label _wifiValueLabel;
        private Label _audioValueLabel;
        private Label _monitorValueLabel;
        private Button _pauseButton;
        private Button _refreshButton;
        private ContextMenuStrip _pauseMenu;
        private ToolStripMenuItem _pm15;
        private ToolStripMenuItem _pm60;
        private ToolStripMenuItem _pmToday;
        private ToolStripMenuItem _pmIndef;

        private Label _rulesHeadingLabel;
        private ListView _rulesListView;
        private ColumnHeader _colName;
        private ColumnHeader _colCriteria;
        private ColumnHeader _colAction;
        private ColumnHeader _colRestore;

        private Button _addRuleButton;
        private Button _editRuleButton;
        private Button _deleteRuleButton;
        private Button _evaluateNowButton;

        private CheckBox _startWithWindowsCheckBox;
        private CheckBox _showNotificationsCheckBox;
        private CheckBox _startMinimizedCheckBox;
        private Label _languageLabel;
        private ComboBox _languageComboBox;

        private SystemSnapshot _lastSnapshot;
        private EvaluationResult _lastResult;
        private IAudioController _lastAudio;
        private RuleEngine _lastEngine;

        public MainForm(TrayApplicationContext tray, AppConfig config)
        {
            _tray = tray;
            _config = config ?? new AppConfig();
            _windowIcon = IconFactory.CreateTrayIcon(EngineStatus.Monitoring);
            InitializeUi();
            LoadConfigIntoUi();
            ApplyLanguage();
        }

        public void AllowClose()
        {
            _allowClose = true;
        }

        private void InitializeUi()
        {
            BackColor = Color.FromArgb(245, 247, 250);
            MinimumSize = new Size(850, 560);
            Size = new Size(920, 600);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Icon = _windowIcon;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(16);
            root.ColumnCount = 1;
            root.RowCount = 4;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            // 1. Live Status Card
            Panel statusCard = new Panel();
            statusCard.Size = new Size(860, 124);
            statusCard.Dock = DockStyle.Top;
            statusCard.BackColor = Color.White;
            statusCard.BorderStyle = BorderStyle.FixedSingle;
            statusCard.Padding = new Padding(14);

            _statusTitleLabel = new Label();
            _statusTitleLabel.ForeColor = Color.FromArgb(30, 41, 59);
            _statusTitleLabel.Location = new Point(14, 10);
            _statusTitleLabel.AutoSize = true;

            _statusBadgeLabel = new Label();
            _statusBadgeLabel.ForeColor = Color.White;
            _statusBadgeLabel.BackColor = Color.FromArgb(16, 185, 129);
            _statusBadgeLabel.Padding = new Padding(8, 3, 8, 3);
            _statusBadgeLabel.Location = new Point(190, 10);
            _statusBadgeLabel.AutoSize = true;

            _pauseButton = new Button();
            _pauseButton.Width = 112;
            _pauseButton.Height = 28;
            _pauseButton.FlatStyle = FlatStyle.System;
            _pauseButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _pauseButton.Location = new Point(statusCard.Width - 230, 10);
            _pauseButton.Click += OnPauseToggleClicked;

            _refreshButton = new Button();
            _refreshButton.Width = 96;
            _refreshButton.Height = 28;
            _refreshButton.FlatStyle = FlatStyle.System;
            _refreshButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _refreshButton.Location = new Point(statusCard.Width - 110, 10);
            _refreshButton.Click += delegate { _tray.EvaluateNow(); };

            _wifiValueLabel = new Label();
            _wifiValueLabel.ForeColor = Color.FromArgb(51, 65, 85);
            _wifiValueLabel.Location = new Point(14, 44);
            _wifiValueLabel.AutoSize = true;

            _audioValueLabel = new Label();
            _audioValueLabel.ForeColor = Color.FromArgb(51, 65, 85);
            _audioValueLabel.Location = new Point(14, 68);
            _audioValueLabel.AutoSize = true;

            _monitorValueLabel = new Label();
            _monitorValueLabel.ForeColor = Color.FromArgb(51, 65, 85);
            _monitorValueLabel.Location = new Point(14, 92);
            _monitorValueLabel.AutoSize = true;

            statusCard.Controls.Add(_statusTitleLabel);
            statusCard.Controls.Add(_statusBadgeLabel);
            statusCard.Controls.Add(_pauseButton);
            statusCard.Controls.Add(_refreshButton);
            statusCard.Controls.Add(_wifiValueLabel);
            statusCard.Controls.Add(_audioValueLabel);
            statusCard.Controls.Add(_monitorValueLabel);
            root.Controls.Add(statusCard, 0, 0);

            // 2. Rules List Section
            Panel rulesContainer = new Panel();
            rulesContainer.Dock = DockStyle.Fill;
            rulesContainer.Padding = new Padding(0, 12, 0, 8);

            _rulesHeadingLabel = new Label();
            _rulesHeadingLabel.ForeColor = Color.FromArgb(30, 41, 59);
            _rulesHeadingLabel.Dock = DockStyle.Top;
            _rulesHeadingLabel.Height = 26;

            _rulesListView = new ListView();
            _rulesListView.Dock = DockStyle.Fill;
            _rulesListView.View = View.Details;
            _rulesListView.FullRowSelect = true;
            _rulesListView.GridLines = true;
            _rulesListView.CheckBoxes = true;
            _rulesListView.HideSelection = false;
            _rulesListView.MultiSelect = false;
            _rulesListView.BackColor = Color.White;

            _colName = _rulesListView.Columns.Add("", 190);
            _colCriteria = _rulesListView.Columns.Add("", 430);
            _colAction = _rulesListView.Columns.Add("", 105);
            _colRestore = _rulesListView.Columns.Add("", 95);

            _rulesListView.ItemChecked += OnRuleItemChecked;
            _rulesListView.SelectedIndexChanged += delegate { UpdateRuleButtons(); };
            _rulesListView.DoubleClick += delegate { EditSelectedRule(); };
            _rulesListView.KeyDown += OnRulesKeyDown;

            rulesContainer.Controls.Add(_rulesListView);
            rulesContainer.Controls.Add(_rulesHeadingLabel);
            root.Controls.Add(rulesContainer, 0, 1);

            // 3. Action Buttons Row
            FlowLayoutPanel buttonsPanel = new FlowLayoutPanel();
            buttonsPanel.Dock = DockStyle.Top;
            buttonsPanel.AutoSize = true;
            buttonsPanel.Padding = new Padding(0, 0, 0, 10);

            _addRuleButton = new Button();
            _addRuleButton.Width = 122;
            _addRuleButton.Height = 32;
            _addRuleButton.FlatStyle = FlatStyle.System;
            _addRuleButton.Click += delegate { AddNewRule(); };

            _editRuleButton = new Button();
            _editRuleButton.Width = 112;
            _editRuleButton.Height = 32;
            _editRuleButton.FlatStyle = FlatStyle.System;
            _editRuleButton.Click += delegate { EditSelectedRule(); };

            _deleteRuleButton = new Button();
            _deleteRuleButton.Width = 112;
            _deleteRuleButton.Height = 32;
            _deleteRuleButton.FlatStyle = FlatStyle.System;
            _deleteRuleButton.Click += delegate { DeleteSelectedRule(); };

            _evaluateNowButton = new Button();
            _evaluateNowButton.Width = 126;
            _evaluateNowButton.Height = 32;
            _evaluateNowButton.FlatStyle = FlatStyle.System;
            _evaluateNowButton.Click += delegate { _tray.EvaluateNow(); };

            buttonsPanel.Controls.Add(_addRuleButton);
            buttonsPanel.Controls.Add(_editRuleButton);
            buttonsPanel.Controls.Add(_deleteRuleButton);
            buttonsPanel.Controls.Add(_evaluateNowButton);
            root.Controls.Add(buttonsPanel, 0, 2);

            // 4. Settings Footer
            Panel footerCard = new Panel();
            footerCard.Dock = DockStyle.Top;
            footerCard.BackColor = Color.White;
            footerCard.BorderStyle = BorderStyle.FixedSingle;
            footerCard.Height = 48;
            footerCard.Padding = new Padding(12, 9, 12, 9);

            FlowLayoutPanel settingsFlow = new FlowLayoutPanel();
            settingsFlow.Dock = DockStyle.Fill;
            settingsFlow.WrapContents = false;

            _startWithWindowsCheckBox = new CheckBox();
            _startWithWindowsCheckBox.AutoSize = true;
            _startWithWindowsCheckBox.Margin = new Padding(0, 3, 18, 0);
            _startWithWindowsCheckBox.CheckedChanged += OnStartupChanged;

            _showNotificationsCheckBox = new CheckBox();
            _showNotificationsCheckBox.AutoSize = true;
            _showNotificationsCheckBox.Margin = new Padding(0, 3, 18, 0);
            _showNotificationsCheckBox.CheckedChanged += OnGlobalSettingChanged;

            _startMinimizedCheckBox = new CheckBox();
            _startMinimizedCheckBox.AutoSize = true;
            _startMinimizedCheckBox.Margin = new Padding(0, 3, 18, 0);
            _startMinimizedCheckBox.CheckedChanged += OnGlobalSettingChanged;

            _languageLabel = new Label();
            _languageLabel.AutoSize = true;
            _languageLabel.Margin = new Padding(6, 5, 6, 0);

            _languageComboBox = new ComboBox();
            _languageComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _languageComboBox.Width = 135;
            _languageComboBox.Margin = new Padding(0, 1, 0, 0);
            _languageComboBox.SelectedIndexChanged += OnLanguageChanged;

            settingsFlow.Controls.Add(_startWithWindowsCheckBox);
            settingsFlow.Controls.Add(_showNotificationsCheckBox);
            settingsFlow.Controls.Add(_startMinimizedCheckBox);
            settingsFlow.Controls.Add(_languageLabel);
            settingsFlow.Controls.Add(_languageComboBox);
            footerCard.Controls.Add(settingsFlow);
            root.Controls.Add(footerCard, 0, 3);

            _pauseMenu = new ContextMenuStrip();
            _pm15 = new ToolStripMenuItem();
            _pm15.Click += delegate { if (_tray != null) _tray.PauseFor(TimeSpan.FromMinutes(15)); };
            _pm60 = new ToolStripMenuItem();
            _pm60.Click += delegate { if (_tray != null) _tray.PauseFor(TimeSpan.FromHours(1)); };
            _pmToday = new ToolStripMenuItem();
            _pmToday.Click += delegate { if (_tray != null) _tray.PauseForToday(); };
            _pmIndef = new ToolStripMenuItem();
            _pmIndef.Click += delegate { if (_tray != null) _tray.PauseIndefinitely(); };

            _pauseMenu.Items.Add(_pm15);
            _pauseMenu.Items.Add(_pm60);
            _pauseMenu.Items.Add(_pmToday);
            _pauseMenu.Items.Add(_pmIndef);
        }

        private void LoadConfigIntoUi()
        {
            _suppressEvents = true;
            try
            {
                _startWithWindowsCheckBox.Checked = StartupManager.IsStartupEnabled();
                _showNotificationsCheckBox.Checked = _config.ShowNotifications;
                _startMinimizedCheckBox.Checked = _config.StartMinimized;
                PopulateRulesList();
            }
            finally
            {
                _suppressEvents = false;
            }
            UpdateRuleButtons();
        }

        private void EnsureFonts(bool isJapanese, out Font uiFont, out Font cardFont, out Font badgeFont, out Font rulesFont)
        {
            string fontName = isJapanese ? "Yu Gothic UI" : "Segoe UI";
            if (isJapanese)
            {
                if (_jaUiFont == null) _jaUiFont = new Font(fontName, 9.5f);
                if (_jaCardFont == null) _jaCardFont = new Font(fontName, 11f, FontStyle.Bold);
                if (_jaBadgeFont == null) _jaBadgeFont = new Font(fontName, 9f, FontStyle.Bold);
                if (_jaRulesFont == null) _jaRulesFont = new Font(fontName, 10f, FontStyle.Bold);
                uiFont = _jaUiFont;
                cardFont = _jaCardFont;
                badgeFont = _jaBadgeFont;
                rulesFont = _jaRulesFont;
            }
            else
            {
                if (_enUiFont == null) _enUiFont = new Font(fontName, 9.5f);
                if (_enCardFont == null) _enCardFont = new Font(fontName, 11f, FontStyle.Bold);
                if (_enBadgeFont == null) _enBadgeFont = new Font(fontName, 9f, FontStyle.Bold);
                if (_enRulesFont == null) _enRulesFont = new Font(fontName, 10f, FontStyle.Bold);
                uiFont = _enUiFont;
                cardFont = _enCardFont;
                badgeFont = _enBadgeFont;
                rulesFont = _enRulesFont;
            }
        }

        public void ApplyLanguage()
        {
            if (IsDisposed) return;

            _suppressEvents = true;
            try
            {
                Font uiFont;
                Font cardFont;
                Font badgeFont;
                Font rulesFont;
                EnsureFonts(Loc.IsJapanese, out uiFont, out cardFont, out badgeFont, out rulesFont);

                Font = uiFont;
                _statusTitleLabel.Font = cardFont;
                _statusBadgeLabel.Font = badgeFont;
                _rulesHeadingLabel.Font = rulesFont;

                Text = Loc.T("MainTitle");
                _statusTitleLabel.Text = Loc.T("LiveStatusHeading");
                _statusBadgeLabel.Location = new Point(_statusTitleLabel.Right + 12, 10);

                _refreshButton.Text = Loc.T("BtnRefresh");
                _rulesHeadingLabel.Text = Loc.T("RulesHeading");
                _colName.Text = Loc.T("ColRuleName");
                _colCriteria.Text = Loc.T("ColCriteria");
                _colAction.Text = Loc.T("ColAction");
                _colRestore.Text = Loc.T("ColAutoRestore");

                _addRuleButton.Text = Loc.T("BtnAddRule");
                _editRuleButton.Text = Loc.T("BtnEditRule");
                _deleteRuleButton.Text = Loc.T("BtnDeleteRule");
                _evaluateNowButton.Text = Loc.T("BtnEvaluateNow");

                _startWithWindowsCheckBox.Text = Loc.T("ChkStartWindows");
                _showNotificationsCheckBox.Text = Loc.T("ChkShowNotifications");
                _startMinimizedCheckBox.Text = Loc.T("ChkStartMinimized");
                _languageLabel.Text = Loc.T("LblLanguage");

                _pm15.Text = Loc.T("TrayPause15");
                _pm60.Text = Loc.T("TrayPause60");
                _pmToday.Text = Loc.T("TrayPauseToday");
                _pmIndef.Text = Loc.T("TrayPauseIndef");

                _languageComboBox.Items.Clear();
                _languageComboBox.Items.Add(Loc.T("LangAuto"));
                _languageComboBox.Items.Add(Loc.T("LangEn"));
                _languageComboBox.Items.Add(Loc.T("LangJa"));

                string lang = Loc.NormalizeLanguageSetting(_config.Language);
                if (lang == "en") _languageComboBox.SelectedIndex = 1;
                else if (lang == "ja") _languageComboBox.SelectedIndex = 2;
                else _languageComboBox.SelectedIndex = 0;

                if (_lastSnapshot != null && _lastResult != null)
                {
                    UpdateLiveState(_lastSnapshot, _lastResult, _lastAudio, _lastEngine);
                }
                else
                {
                    _statusBadgeLabel.Text = Loc.T("StatusMonitoring");
                    _pauseButton.Text = Loc.T("BtnPauseMenu");
                    _wifiValueLabel.Text = Loc.T("WifiDetecting");
                    _audioValueLabel.Text = Loc.T("AudioDetecting");
                    _monitorValueLabel.Text = Loc.T("DisplaysDetecting");
                }
            }
            finally
            {
                _suppressEvents = false;
            }

            PopulateRulesList();
        }

        private void PopulateRulesList()
        {
            _suppressEvents = true;
            try
            {
                _rulesListView.Items.Clear();
                for (int i = 0; i < _config.Rules.Count; i++)
                {
                    MuteRule r = _config.Rules[i];
                    ListViewItem item = new ListViewItem(string.IsNullOrWhiteSpace(r.Name) ? Loc.T("UnnamedRule") : r.Name);
                    item.Checked = r.Enabled;
                    item.Tag = r;
                    item.SubItems.Add(r.GetTriggerSummary());
                    item.SubItems.Add(r.GetActionSummary());
                    item.SubItems.Add(r.AutoRestore ? Loc.T("Yes") : Loc.T("No"));
                    _rulesListView.Items.Add(item);
                }
            }
            finally
            {
                _suppressEvents = false;
            }
            UpdateRuleButtons();
        }

        public void UpdateLiveState(SystemSnapshot snapshot, EvaluationResult result, IAudioController audio, RuleEngine engine)
        {
            if (snapshot == null || result == null) return;

            _lastSnapshot = snapshot;
            _lastResult = result;
            _lastAudio = audio;
            _lastEngine = engine;

            if (result.Status == EngineStatus.Paused)
            {
                _statusBadgeLabel.Text = engine != null ? engine.GetPauseStatusText() : Loc.T("StatusPaused");
                _statusBadgeLabel.BackColor = Color.FromArgb(217, 119, 6);
                _pauseButton.Text = Loc.T("BtnResume");
            }
            else if (result.Status == EngineStatus.AutoMuted)
            {
                _statusBadgeLabel.Text = Loc.T("StatusAutoMuted");
                _statusBadgeLabel.BackColor = Color.FromArgb(220, 38, 38);
                _pauseButton.Text = Loc.T("BtnPauseMenu");
            }
            else if (result.Status == EngineStatus.AutoCapped)
            {
                _statusBadgeLabel.Text = Loc.T("StatusAutoCapped");
                _statusBadgeLabel.BackColor = Color.FromArgb(220, 38, 38);
                _pauseButton.Text = Loc.T("BtnPauseMenu");
            }
            else
            {
                _statusBadgeLabel.Text = Loc.T("StatusMonitoring");
                _statusBadgeLabel.BackColor = Color.FromArgb(16, 185, 129);
                _pauseButton.Text = Loc.T("BtnPauseMenu");
            }

            _wifiValueLabel.Text = Loc.F("WifiLine",
                string.IsNullOrWhiteSpace(snapshot.WifiSsid) ? Loc.T("NotConnected") : snapshot.WifiSsid);

            AudioEndpointInfo ep = snapshot.AudioEndpoint ?? new AudioEndpointInfo();
            string deviceType = ep.IsHeadphonesOrBluetooth ? Loc.T("DevHeadphones") : Loc.T("DevSpeakers");
            string audioVol = audio != null && audio.IsAvailable
                ? string.Format("{0}%{1}", (int)Math.Round(audio.GetVolume() * 100f), audio.GetMute() ? Loc.T("MutedTag") : "")
                : Loc.T("Unavailable");
            _audioValueLabel.Text = Loc.F("AudioLine", deviceType, ep.FriendlyName, audioVol);

            _monitorValueLabel.Text = Loc.F("MonitorsLine", snapshot.MonitorCount);
        }

        private void OnPauseToggleClicked(object sender, EventArgs e)
        {
            if (_tray == null) return;
            if (_tray.Engine.IsPaused(DateTime.Now))
            {
                _tray.ResumeMonitoring();
            }
            else
            {
                _pauseMenu.Show(_pauseButton, new Point(0, _pauseButton.Height));
            }
        }

        private void OnRuleItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (_suppressEvents) return;
            MuteRule rule = e.Item.Tag as MuteRule;
            if (rule == null) return;
            rule.Enabled = e.Item.Checked;
            _tray.UpdateConfig(_config);
        }

        private void OnRulesKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                DeleteSelectedRule();
            }
            else if (e.KeyCode == Keys.Enter)
            {
                EditSelectedRule();
            }
        }

        private void UpdateRuleButtons()
        {
            bool hasSelection = _rulesListView.SelectedItems.Count > 0;
            _editRuleButton.Enabled = hasSelection;
            _deleteRuleButton.Enabled = hasSelection;
        }

        private void AddNewRule()
        {
            using (RuleEditorForm editor = new RuleEditorForm(null))
            {
                if (editor.ShowDialog(this) == DialogResult.OK)
                {
                    _config.Rules.Add(editor.ResultRule);
                    PopulateRulesList();
                    _tray.UpdateConfig(_config);
                }
            }
        }

        private void EditSelectedRule()
        {
            if (_rulesListView.SelectedItems.Count == 0) return;
            MuteRule existing = _rulesListView.SelectedItems[0].Tag as MuteRule;
            if (existing == null) return;

            using (RuleEditorForm editor = new RuleEditorForm(existing))
            {
                if (editor.ShowDialog(this) == DialogResult.OK)
                {
                    int idx = _config.Rules.IndexOf(existing);
                    if (idx >= 0)
                    {
                        _config.Rules[idx] = editor.ResultRule;
                    }
                    PopulateRulesList();
                    _tray.UpdateConfig(_config);
                }
            }
        }

        private void DeleteSelectedRule()
        {
            if (_rulesListView.SelectedItems.Count == 0) return;
            MuteRule existing = _rulesListView.SelectedItems[0].Tag as MuteRule;
            if (existing == null) return;

            DialogResult confirm = MessageBox.Show(this,
                Loc.F("ConfirmDeleteMsg", string.IsNullOrWhiteSpace(existing.Name) ? existing.GetTriggerSummary() : existing.Name),
                Loc.T("ConfirmDeleteTitle"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            _config.Rules.Remove(existing);
            PopulateRulesList();
            _tray.UpdateConfig(_config);
        }

        private void OnStartupChanged(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            StartupManager.SetStartupEnabled(_startWithWindowsCheckBox.Checked, Application.ExecutablePath);
        }

        private void OnGlobalSettingChanged(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            _config.ShowNotifications = _showNotificationsCheckBox.Checked;
            _config.StartMinimized = _startMinimizedCheckBox.Checked;
            _tray.UpdateConfig(_config);
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            int idx = _languageComboBox.SelectedIndex;
            if (idx == 1) _config.Language = "en";
            else if (idx == 2) _config.Language = "ja";
            else _config.Language = "auto";
            _tray.UpdateConfig(_config);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!IsDisposed && Visible && _startWithWindowsCheckBox != null)
            {
                _suppressEvents = true;
                try
                {
                    _startWithWindowsCheckBox.Checked = StartupManager.IsStartupEnabled();
                }
                finally
                {
                    _suppressEvents = false;
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                try { _windowIcon.Dispose(); } catch { }
                try { if (_pauseMenu != null) _pauseMenu.Dispose(); } catch { }
                try { if (_enUiFont != null) _enUiFont.Dispose(); } catch { }
                try { if (_enCardFont != null) _enCardFont.Dispose(); } catch { }
                try { if (_enBadgeFont != null) _enBadgeFont.Dispose(); } catch { }
                try { if (_enRulesFont != null) _enRulesFont.Dispose(); } catch { }
                try { if (_jaUiFont != null) _jaUiFont.Dispose(); } catch { }
                try { if (_jaCardFont != null) _jaCardFont.Dispose(); } catch { }
                try { if (_jaBadgeFont != null) _jaBadgeFont.Dispose(); } catch { }
                try { if (_jaRulesFont != null) _jaRulesFont.Dispose(); } catch { }
            }
        }
    }
}
