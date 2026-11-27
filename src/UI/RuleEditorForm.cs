using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using AutoMute.Core;
using AutoMute.Services;

namespace AutoMute.UI
{
    public class RuleEditorForm : Form
    {
        private readonly MuteRule _workingRule;
        private readonly List<RuleCriterion> _criteria;
        private Font _dialogFont;

        private TextBox _nameTextBox;
        private ComboBox _matchModeComboBox;
        private ListBox _criteriaListBox;
        private Button _addCriterionButton;
        private Button _editCriterionButton;
        private Button _removeCriterionButton;
        private Button _addExceptHeadphonesButton;
        private Label _previewLabel;

        private RadioButton _muteRadio;
        private RadioButton _capRadio;
        private NumericUpDown _capPercentNumeric;
        private CheckBox _autoRestoreCheckBox;

        public MuteRule ResultRule
        {
            get { return _workingRule; }
        }

        public RuleEditorForm(MuteRule existingRule)
        {
            if (existingRule != null)
            {
                _workingRule = existingRule.Clone();
                _criteria = _workingRule.GetEffectiveCriteria();
            }
            else
            {
                _workingRule = new MuteRule();
                _criteria = new List<RuleCriterion>();
            }
            _workingRule.Criteria = _criteria;
            InitializeUi();
            LoadRuleIntoControls();
        }

        private void InitializeUi()
        {
            _dialogFont = new Font(Loc.GetUiFontName(), 9.5f);
            Text = string.IsNullOrEmpty(_workingRule.Name) ? Loc.T("RuleAddTitle") : Loc.T("RuleEditTitle");
            Font = _dialogFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(620, 525);
            AutoScaleMode = AutoScaleMode.Dpi;

            int left = 18;
            int width = 584;
            int y = 14;

            Label nameLabel = new Label();
            nameLabel.Text = Loc.T("RuleNamePrompt");
            nameLabel.Location = new Point(left, y);
            nameLabel.AutoSize = true;
            Controls.Add(nameLabel);

            _nameTextBox = new TextBox();
            _nameTextBox.Location = new Point(left, y + 22);
            _nameTextBox.Width = width;
            Controls.Add(_nameTextBox);
            y += 56;

            Label modeLabel = new Label();
            modeLabel.Text = Loc.T("CombineCriteria");
            modeLabel.Location = new Point(left, y + 3);
            modeLabel.AutoSize = true;
            Controls.Add(modeLabel);

            _matchModeComboBox = new ComboBox();
            _matchModeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _matchModeComboBox.Location = new Point(left + 195, y);
            _matchModeComboBox.Width = width - 195;
            _matchModeComboBox.Items.Add(Loc.T("MatchAll"));
            _matchModeComboBox.Items.Add(Loc.T("MatchAny"));
            _matchModeComboBox.SelectedIndexChanged += delegate
            {
                _workingRule.MatchMode = _matchModeComboBox.SelectedIndex == 1 ? RuleMatchMode.Any : RuleMatchMode.All;
                UpdatePreview();
            };
            Controls.Add(_matchModeComboBox);
            y += 36;

            Label stackLabel = new Label();
            stackLabel.Text = Loc.T("CriteriaStack");
            stackLabel.Location = new Point(left, y);
            stackLabel.AutoSize = true;
            Controls.Add(stackLabel);
            y += 22;

            int btnW = 160;
            _criteriaListBox = new ListBox();
            _criteriaListBox.Location = new Point(left, y);
            _criteriaListBox.Size = new Size(width - btnW - 12, 142);
            _criteriaListBox.SelectedIndexChanged += delegate { UpdateCriterionButtons(); };
            _criteriaListBox.DoubleClick += delegate { EditSelectedCriterion(); };
            _criteriaListBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Delete) RemoveSelectedCriterion();
            };
            Controls.Add(_criteriaListBox);

            int btnX = left + width - btnW;
            _addCriterionButton = new Button();
            _addCriterionButton.Text = Loc.T("BtnAddCriterion");
            _addCriterionButton.Location = new Point(btnX, y);
            _addCriterionButton.Size = new Size(btnW, 30);
            _addCriterionButton.Click += delegate { AddNewCriterion(); };

            _editCriterionButton = new Button();
            _editCriterionButton.Text = Loc.T("BtnEdit");
            _editCriterionButton.Location = new Point(btnX, y + 36);
            _editCriterionButton.Size = new Size(btnW, 30);
            _editCriterionButton.Click += delegate { EditSelectedCriterion(); };

            _removeCriterionButton = new Button();
            _removeCriterionButton.Text = Loc.T("BtnRemove");
            _removeCriterionButton.Location = new Point(btnX, y + 72);
            _removeCriterionButton.Size = new Size(btnW, 30);
            _removeCriterionButton.Click += delegate { RemoveSelectedCriterion(); };

            _addExceptHeadphonesButton = new Button();
            _addExceptHeadphonesButton.Text = Loc.T("BtnExceptHp");
            _addExceptHeadphonesButton.Location = new Point(btnX, y + 108);
            _addExceptHeadphonesButton.Size = new Size(btnW, 34);
            _addExceptHeadphonesButton.Click += delegate { AddExceptHeadphonesShortcut(); };

            Controls.Add(_addCriterionButton);
            Controls.Add(_editCriterionButton);
            Controls.Add(_removeCriterionButton);
            Controls.Add(_addExceptHeadphonesButton);
            y += 150;

            Panel previewBox = new Panel();
            previewBox.Location = new Point(left, y);
            previewBox.Size = new Size(width, 48);
            previewBox.BorderStyle = BorderStyle.FixedSingle;
            previewBox.BackColor = Color.FromArgb(248, 250, 252);

            _previewLabel = new Label();
            _previewLabel.Location = new Point(8, 6);
            _previewLabel.Size = new Size(width - 18, 36);
            _previewLabel.ForeColor = Color.FromArgb(51, 65, 85);
            previewBox.Controls.Add(_previewLabel);
            Controls.Add(previewBox);
            y += 58;

            GroupBox actionGroup = new GroupBox();
            actionGroup.Text = Loc.T("ActionGroupTitle");
            actionGroup.Location = new Point(left, y);
            actionGroup.Size = new Size(width, 62);

            _muteRadio = new RadioButton();
            _muteRadio.Text = Loc.T("RadioFullMute");
            _muteRadio.Location = new Point(14, 25);
            _muteRadio.AutoSize = true;
            _muteRadio.CheckedChanged += delegate { _capPercentNumeric.Enabled = _capRadio.Checked; };

            _capRadio = new RadioButton();
            _capRadio.Text = Loc.T("RadioCapVolume");
            _capRadio.Location = new Point(165, 25);
            _capRadio.AutoSize = true;

            _capPercentNumeric = new NumericUpDown();
            _capPercentNumeric.Minimum = 0;
            _capPercentNumeric.Maximum = 100;
            _capPercentNumeric.Value = 15;
            _capPercentNumeric.Location = new Point(285, 23);
            _capPercentNumeric.Width = 65;

            Label percentLabel = new Label();
            percentLabel.Text = "%";
            percentLabel.Location = new Point(356, 27);
            percentLabel.AutoSize = true;

            actionGroup.Controls.Add(_muteRadio);
            actionGroup.Controls.Add(_capRadio);
            actionGroup.Controls.Add(_capPercentNumeric);
            actionGroup.Controls.Add(percentLabel);
            Controls.Add(actionGroup);
            y += 72;

            _autoRestoreCheckBox = new CheckBox();
            _autoRestoreCheckBox.Text = Loc.T("ChkAutoRestore");
            _autoRestoreCheckBox.Location = new Point(left, y);
            _autoRestoreCheckBox.AutoSize = true;
            Controls.Add(_autoRestoreCheckBox);
            y += 36;

            Button okButton = new Button();
            okButton.Text = Loc.T("BtnSaveRule");
            okButton.Width = 112;
            okButton.Height = 32;
            okButton.Location = new Point(left + width - 228, y);
            okButton.Click += OnSaveClicked;

            Button cancelButton = new Button();
            cancelButton.Text = Loc.T("BtnCancel");
            cancelButton.Width = 106;
            cancelButton.Height = 32;
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Location = new Point(left + width - 106, y);

            Controls.Add(okButton);
            Controls.Add(cancelButton);
            AcceptButton = okButton;
            CancelButton = cancelButton;
        }

        private void LoadRuleIntoControls()
        {
            _nameTextBox.Text = _workingRule.Name ?? "";
            _matchModeComboBox.SelectedIndex = _workingRule.MatchMode == RuleMatchMode.Any ? 1 : 0;

            _muteRadio.Checked = _workingRule.ActionType == RuleActionType.Mute;
            _capRadio.Checked = _workingRule.ActionType == RuleActionType.VolumeCap;
            _capPercentNumeric.Value = MuteRule.ClampPercent(_workingRule.VolumeCapPercent);
            _capPercentNumeric.Enabled = _capRadio.Checked;
            _autoRestoreCheckBox.Checked = _workingRule.AutoRestore;

            RefreshCriteriaList(-1);
        }

        private void RefreshCriteriaList(int selectIndex)
        {
            _criteriaListBox.BeginUpdate();
            _criteriaListBox.Items.Clear();
            for (int i = 0; i < _criteria.Count; i++)
            {
                _criteriaListBox.Items.Add(_criteria[i].GetSummary());
            }
            if (_criteria.Count > 0)
            {
                if (selectIndex >= 0 && selectIndex < _criteria.Count)
                {
                    _criteriaListBox.SelectedIndex = selectIndex;
                }
                else
                {
                    _criteriaListBox.SelectedIndex = 0;
                }
            }
            _criteriaListBox.EndUpdate();

            UpdateCriterionButtons();
            UpdatePreview();
        }

        private void UpdateCriterionButtons()
        {
            bool hasSelection = _criteriaListBox.SelectedIndex >= 0 && _criteriaListBox.SelectedIndex < _criteria.Count;
            _editCriterionButton.Enabled = hasSelection;
            _removeCriterionButton.Enabled = hasSelection;

            bool hasExceptHp = false;
            for (int i = 0; i < _criteria.Count; i++)
            {
                if (_criteria[i].TriggerType == TriggerType.HeadphonesConnected && _criteria[i].Negate)
                {
                    hasExceptHp = true;
                    break;
                }
            }
            _addExceptHeadphonesButton.Enabled = !hasExceptHp;
        }

        private void UpdatePreview()
        {
            _workingRule.Criteria = _criteria;
            _previewLabel.Text = Loc.F("TriggersWhenPrefix", _workingRule.GetTriggerSummary());
        }

        private void AddNewCriterion()
        {
            using (CriterionEditorDialog dlg = new CriterionEditorDialog(null))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _criteria.Add(dlg.ResultCriterion);
                    RefreshCriteriaList(_criteria.Count - 1);
                }
            }
        }

        private void EditSelectedCriterion()
        {
            int idx = _criteriaListBox.SelectedIndex;
            if (idx < 0 || idx >= _criteria.Count) return;

            using (CriterionEditorDialog dlg = new CriterionEditorDialog(_criteria[idx]))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _criteria[idx] = dlg.ResultCriterion;
                    RefreshCriteriaList(idx);
                }
            }
        }

        private void RemoveSelectedCriterion()
        {
            int idx = _criteriaListBox.SelectedIndex;
            if (idx < 0 || idx >= _criteria.Count) return;

            _criteria.RemoveAt(idx);
            RefreshCriteriaList(Math.Min(idx, _criteria.Count - 1));
        }

        private void AddExceptHeadphonesShortcut()
        {
            for (int i = 0; i < _criteria.Count; i++)
            {
                if (_criteria[i].TriggerType == TriggerType.HeadphonesConnected && _criteria[i].Negate)
                {
                    return;
                }
            }

            if (_criteria.Count <= 1 && _matchModeComboBox.SelectedIndex != 0)
            {
                _matchModeComboBox.SelectedIndex = 0;
                _workingRule.MatchMode = RuleMatchMode.All;
            }

            RuleCriterion exceptHp = new RuleCriterion();
            exceptHp.TriggerType = TriggerType.HeadphonesConnected;
            exceptHp.Negate = true;
            _criteria.Add(exceptHp);
            RefreshCriteriaList(_criteria.Count - 1);
        }

        private void OnSaveClicked(object sender, EventArgs e)
        {
            if (_criteria.Count == 0)
            {
                MessageBox.Show(this,
                    Loc.T("ValNeedCriterion"),
                    Loc.T("ValidationTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            for (int i = 0; i < _criteria.Count; i++)
            {
                RuleCriterion c = _criteria[i];
                if ((c.TriggerType == TriggerType.WifiSsid || c.TriggerType == TriggerType.RunningApp) &&
                    string.IsNullOrWhiteSpace(c.TargetValue))
                {
                    MessageBox.Show(this,
                        Loc.T("ValNeedTargets"),
                        Loc.T("ValidationTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            _workingRule.MatchMode = _matchModeComboBox.SelectedIndex == 1 ? RuleMatchMode.Any : RuleMatchMode.All;
            _workingRule.Criteria = new List<RuleCriterion>(_criteria);
            _workingRule.ExceptWhenHeadphonesConnected = false;
            _workingRule.ActionType = _muteRadio.Checked ? RuleActionType.Mute : RuleActionType.VolumeCap;
            _workingRule.VolumeCapPercent = (int)_capPercentNumeric.Value;
            _workingRule.AutoRestore = _autoRestoreCheckBox.Checked;

            string name = (_nameTextBox.Text ?? "").Trim();
            if (name.Length == 0)
            {
                name = _workingRule.GetTriggerSummary();
            }
            _workingRule.Name = name;

            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                try { if (_dialogFont != null) _dialogFont.Dispose(); } catch { }
            }
        }

        private class CriterionEditorDialog : Form
        {
            private static readonly TriggerType[] TriggerOrder = new TriggerType[]
            {
                TriggerType.WifiSsid,
                TriggerType.HeadphonesConnected,
                TriggerType.HeadphonesDisconnected,
                TriggerType.Schedule,
                TriggerType.RunningApp,
                TriggerType.ExternalMonitor
            };

            private readonly RuleCriterion _workingCriterion;
            private Font _dialogFont;

            private ComboBox _triggerComboBox;
            private CheckBox _negateCheckBox;

            private Panel _wifiPanel;
            private TextBox _wifiTargetTextBox;
            private Button _pickWifiButton;

            private Panel _appPanel;
            private TextBox _appTargetTextBox;
            private Button _pickAppButton;

            private Panel _schedulePanel;
            private CheckBox[] _dayCheckBoxes;
            private DateTimePicker _startTimePicker;
            private DateTimePicker _endTimePicker;

            private Panel _infoPanel;
            private Label _infoLabel;

            public RuleCriterion ResultCriterion
            {
                get { return _workingCriterion; }
            }

            public CriterionEditorDialog(RuleCriterion existing)
            {
                _workingCriterion = existing != null ? existing.Clone() : new RuleCriterion();
                InitializeUi();
                LoadControls();
            }

            private void InitializeUi()
            {
                _dialogFont = new Font(Loc.GetUiFontName(), 9.5f);
                Text = Loc.T("CritTitle");
                Font = _dialogFont;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                StartPosition = FormStartPosition.CenterParent;
                ClientSize = new Size(540, 325);
                AutoScaleMode = AutoScaleMode.Dpi;

                int left = 18;
                int width = 504;
                int y = 16;

                Label triggerLabel = new Label();
                triggerLabel.Text = Loc.T("CritTypeLabel");
                triggerLabel.Location = new Point(left, y);
                triggerLabel.AutoSize = true;
                Controls.Add(triggerLabel);

                _triggerComboBox = new ComboBox();
                _triggerComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
                _triggerComboBox.Location = new Point(left, y + 22);
                _triggerComboBox.Width = width;
                _triggerComboBox.Items.Add(Loc.T("CritWifi"));
                _triggerComboBox.Items.Add(Loc.T("CritHpConn"));
                _triggerComboBox.Items.Add(Loc.T("CritHpDisc"));
                _triggerComboBox.Items.Add(Loc.T("CritSchedule"));
                _triggerComboBox.Items.Add(Loc.T("CritApp"));
                _triggerComboBox.Items.Add(Loc.T("CritMonitor"));
                _triggerComboBox.SelectedIndexChanged += delegate { UpdatePanels(); };
                Controls.Add(_triggerComboBox);
                y += 58;

                int panelH = 132;
                BuildWifiPanel(left, y, width, panelH);
                BuildAppPanel(left, y, width, panelH);
                BuildSchedulePanel(left, y, width, panelH);
                BuildInfoPanel(left, y, width, panelH);
                y += panelH + 12;

                _negateCheckBox = new CheckBox();
                _negateCheckBox.Text = Loc.T("ChkInvertNot");
                _negateCheckBox.Location = new Point(left, y);
                _negateCheckBox.AutoSize = true;
                Controls.Add(_negateCheckBox);
                y += 36;

                Button okButton = new Button();
                okButton.Text = Loc.T("BtnOk");
                okButton.Width = 96;
                okButton.Height = 30;
                okButton.Location = new Point(left + width - 200, y);
                okButton.Click += OnOkClicked;

                Button cancelButton = new Button();
                cancelButton.Text = Loc.T("BtnCancel");
                cancelButton.Width = 96;
                cancelButton.Height = 30;
                cancelButton.DialogResult = DialogResult.Cancel;
                cancelButton.Location = new Point(left + width - 96, y);

                Controls.Add(okButton);
                Controls.Add(cancelButton);
                AcceptButton = okButton;
                CancelButton = cancelButton;
            }

            private void BuildWifiPanel(int x, int y, int w, int h)
            {
                _wifiPanel = new Panel();
                _wifiPanel.Location = new Point(x, y);
                _wifiPanel.Size = new Size(w, h);
                _wifiPanel.BorderStyle = BorderStyle.FixedSingle;

                Label lbl = new Label();
                lbl.Text = Loc.T("WifiTargetPrompt");
                lbl.Location = new Point(12, 12);
                lbl.AutoSize = true;

                _wifiTargetTextBox = new TextBox();
                _wifiTargetTextBox.Location = new Point(12, 38);
                _wifiTargetTextBox.Width = w - 26;

                _pickWifiButton = new Button();
                _pickWifiButton.Text = Loc.T("BtnPickWifi");
                _pickWifiButton.Location = new Point(12, 78);
                _pickWifiButton.Width = 240;
                _pickWifiButton.Height = 30;
                _pickWifiButton.Click += OnPickWifiClicked;

                _wifiPanel.Controls.Add(lbl);
                _wifiPanel.Controls.Add(_wifiTargetTextBox);
                _wifiPanel.Controls.Add(_pickWifiButton);
                Controls.Add(_wifiPanel);
            }

            private void BuildAppPanel(int x, int y, int w, int h)
            {
                _appPanel = new Panel();
                _appPanel.Location = new Point(x, y);
                _appPanel.Size = new Size(w, h);
                _appPanel.BorderStyle = BorderStyle.FixedSingle;

                Label lbl = new Label();
                lbl.Text = Loc.T("AppTargetPrompt");
                lbl.Location = new Point(12, 12);
                lbl.AutoSize = true;

                _appTargetTextBox = new TextBox();
                _appTargetTextBox.Location = new Point(12, 38);
                _appTargetTextBox.Width = w - 26;

                _pickAppButton = new Button();
                _pickAppButton.Text = Loc.T("BtnPickApp");
                _pickAppButton.Location = new Point(12, 78);
                _pickAppButton.Width = 210;
                _pickAppButton.Height = 30;
                _pickAppButton.Click += OnPickAppClicked;

                _appPanel.Controls.Add(lbl);
                _appPanel.Controls.Add(_appTargetTextBox);
                _appPanel.Controls.Add(_pickAppButton);
                Controls.Add(_appPanel);
            }

            private void BuildSchedulePanel(int x, int y, int w, int h)
            {
                _schedulePanel = new Panel();
                _schedulePanel.Location = new Point(x, y);
                _schedulePanel.Size = new Size(w, h);
                _schedulePanel.BorderStyle = BorderStyle.FixedSingle;

                string[] dayKeys = new string[] { "DaySun", "DayMon", "DayTue", "DayWed", "DayThu", "DayFri", "DaySat" };
                _dayCheckBoxes = new CheckBox[7];
                for (int i = 0; i < 7; i++)
                {
                    CheckBox cb = new CheckBox();
                    cb.Text = Loc.T(dayKeys[i]);
                    cb.Location = new Point(12 + i * 68, 12);
                    cb.AutoSize = true;
                    _dayCheckBoxes[i] = cb;
                    _schedulePanel.Controls.Add(cb);
                }

                Label startLbl = new Label();
                startLbl.Text = Loc.T("LblStart");
                startLbl.Location = new Point(12, 52);
                startLbl.AutoSize = true;

                _startTimePicker = new DateTimePicker();
                _startTimePicker.Format = DateTimePickerFormat.Custom;
                _startTimePicker.CustomFormat = "HH:mm";
                _startTimePicker.ShowUpDown = true;
                _startTimePicker.Width = 78;
                _startTimePicker.Location = new Point(62, 48);

                Label endLbl = new Label();
                endLbl.Text = Loc.T("LblEnd");
                endLbl.Location = new Point(156, 52);
                endLbl.AutoSize = true;

                _endTimePicker = new DateTimePicker();
                _endTimePicker.Format = DateTimePickerFormat.Custom;
                _endTimePicker.CustomFormat = "HH:mm";
                _endTimePicker.ShowUpDown = true;
                _endTimePicker.Width = 78;
                _endTimePicker.Location = new Point(204, 48);

                Button weekdaysBtn = new Button();
                weekdaysBtn.Text = Loc.T("DaysWeekdays");
                weekdaysBtn.Location = new Point(304, 46);
                weekdaysBtn.Size = new Size(86, 26);
                weekdaysBtn.Click += delegate
                {
                    for (int i = 0; i < 7; i++)
                    {
                        _dayCheckBoxes[i].Checked = (i >= 1 && i <= 5);
                    }
                };

                Button allDaysBtn = new Button();
                allDaysBtn.Text = Loc.T("DaysEvery");
                allDaysBtn.Location = new Point(398, 46);
                allDaysBtn.Size = new Size(88, 26);
                allDaysBtn.Click += delegate
                {
                    for (int i = 0; i < 7; i++)
                    {
                        _dayCheckBoxes[i].Checked = true;
                    }
                };

                Label tipLbl = new Label();
                tipLbl.Text = Loc.T("ScheduleTip");
                tipLbl.ForeColor = Color.FromArgb(100, 116, 139);
                tipLbl.Location = new Point(12, 92);
                tipLbl.AutoSize = true;

                _schedulePanel.Controls.Add(startLbl);
                _schedulePanel.Controls.Add(_startTimePicker);
                _schedulePanel.Controls.Add(endLbl);
                _schedulePanel.Controls.Add(_endTimePicker);
                _schedulePanel.Controls.Add(weekdaysBtn);
                _schedulePanel.Controls.Add(allDaysBtn);
                _schedulePanel.Controls.Add(tipLbl);
                Controls.Add(_schedulePanel);
            }

            private void BuildInfoPanel(int x, int y, int w, int h)
            {
                _infoPanel = new Panel();
                _infoPanel.Location = new Point(x, y);
                _infoPanel.Size = new Size(w, h);
                _infoPanel.BorderStyle = BorderStyle.FixedSingle;

                _infoLabel = new Label();
                _infoLabel.Location = new Point(12, 14);
                _infoLabel.Size = new Size(w - 24, h - 28);
                _infoLabel.ForeColor = Color.FromArgb(51, 65, 85);

                _infoPanel.Controls.Add(_infoLabel);
                Controls.Add(_infoPanel);
            }

            private void LoadControls()
            {
                int selectedIndex = 0;
                for (int i = 0; i < TriggerOrder.Length; i++)
                {
                    if (TriggerOrder[i] == _workingCriterion.TriggerType)
                    {
                        selectedIndex = i;
                        break;
                    }
                }
                _triggerComboBox.SelectedIndex = selectedIndex;

                if (_workingCriterion.TriggerType == TriggerType.WifiSsid)
                {
                    _wifiTargetTextBox.Text = _workingCriterion.TargetValue ?? "";
                }
                else if (_workingCriterion.TriggerType == TriggerType.RunningApp)
                {
                    _appTargetTextBox.Text = _workingCriterion.TargetValue ?? "";
                }

                HashSet<int> days = new HashSet<int>(_workingCriterion.ScheduleDays ?? new int[0]);
                for (int i = 0; i < 7; i++)
                {
                    _dayCheckBoxes[i].Checked = days.Contains(i);
                }

                _startTimePicker.Value = ParseTimePickerValue(_workingCriterion.ScheduleStart, new TimeSpan(9, 0, 0));
                _endTimePicker.Value = ParseTimePickerValue(_workingCriterion.ScheduleEnd, new TimeSpan(17, 0, 0));
                _negateCheckBox.Checked = _workingCriterion.Negate;

                UpdatePanels();
            }

            private TriggerType GetSelectedTriggerType()
            {
                int idx = _triggerComboBox.SelectedIndex;
                if (idx < 0 || idx >= TriggerOrder.Length) return TriggerType.WifiSsid;
                return TriggerOrder[idx];
            }

            private void UpdatePanels()
            {
                TriggerType trigger = GetSelectedTriggerType();
                _wifiPanel.Visible = trigger == TriggerType.WifiSsid;
                _appPanel.Visible = trigger == TriggerType.RunningApp;
                _schedulePanel.Visible = trigger == TriggerType.Schedule;
                _infoPanel.Visible = trigger == TriggerType.HeadphonesConnected ||
                    trigger == TriggerType.HeadphonesDisconnected ||
                    trigger == TriggerType.ExternalMonitor;

                if (trigger == TriggerType.HeadphonesDisconnected)
                {
                    _infoLabel.Text = Loc.T("InfoHpDisc");
                    _negateCheckBox.Enabled = false;
                    _negateCheckBox.Checked = false;
                }
                else
                {
                    _negateCheckBox.Enabled = true;
                    if (trigger == TriggerType.HeadphonesConnected)
                    {
                        _infoLabel.Text = Loc.T("InfoHpConn");
                    }
                    else if (trigger == TriggerType.ExternalMonitor)
                    {
                        _infoLabel.Text = Loc.T("InfoMonitor");
                    }
                }
            }

            private static DateTime ParseTimePickerValue(string hhmm, TimeSpan fallback)
            {
                TimeSpan ts;
                if (!TimeSpan.TryParse(hhmm, out ts))
                {
                    ts = fallback;
                }
                return DateTime.Today.Add(ts);
            }

            private void OnPickWifiClicked(object sender, EventArgs e)
            {
                List<string> ssids = WifiDetector.GetAvailableSsids();
                if (ssids.Count == 0)
                {
                    MessageBox.Show(this,
                        Loc.T("NoWifiFoundMsg"),
                        Loc.T("PickWifiTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string picked = PickFromListDialog.ShowPicker(this, Loc.T("PickWifiTitle"), Loc.T("PickWifiPrompt"), ssids);
                if (!string.IsNullOrEmpty(picked))
                {
                    AppendCommaTarget(_wifiTargetTextBox, picked);
                }
            }

            private void OnPickAppClicked(object sender, EventArgs e)
            {
                List<string> procs = SystemStateProvider.GetSortedRunningProcessList();
                string picked = PickFromListDialog.ShowPicker(this, Loc.T("PickAppTitle"), Loc.T("PickAppPrompt"), procs);
                if (!string.IsNullOrEmpty(picked))
                {
                    AppendCommaTarget(_appTargetTextBox, picked);
                }
            }

            private static void AppendCommaTarget(TextBox tb, string value)
            {
                string existing = (tb.Text ?? "").Trim();
                if (existing.Length == 0)
                {
                    tb.Text = value;
                    return;
                }
                string[] parts = existing.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    if (string.Equals(parts[i].Trim(), value, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }
                tb.Text = existing + ", " + value;
            }

            private void OnOkClicked(object sender, EventArgs e)
            {
                TriggerType trigger = GetSelectedTriggerType();

                if (trigger == TriggerType.WifiSsid)
                {
                    string target = (_wifiTargetTextBox.Text ?? "").Trim();
                    if (target.Length == 0)
                    {
                        MessageBox.Show(this, Loc.T("ValWifiEmpty"), Loc.T("ValidationTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    _workingCriterion.TargetValue = target;
                }
                else if (trigger == TriggerType.RunningApp)
                {
                    string target = (_appTargetTextBox.Text ?? "").Trim();
                    if (target.Length == 0)
                    {
                        MessageBox.Show(this, Loc.T("ValAppEmpty"), Loc.T("ValidationTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    _workingCriterion.TargetValue = target;
                }
                else if (trigger == TriggerType.Schedule)
                {
                    List<int> selectedDays = new List<int>();
                    for (int i = 0; i < 7; i++)
                    {
                        if (_dayCheckBoxes[i].Checked) selectedDays.Add(i);
                    }
                    if (selectedDays.Count == 0)
                    {
                        MessageBox.Show(this, Loc.T("ValDaysEmpty"), Loc.T("ValidationTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    _workingCriterion.ScheduleDays = selectedDays.ToArray();
                    _workingCriterion.ScheduleStart = _startTimePicker.Value.ToString("HH:mm");
                    _workingCriterion.ScheduleEnd = _endTimePicker.Value.ToString("HH:mm");
                    _workingCriterion.TargetValue = "";
                }
                else
                {
                    _workingCriterion.TargetValue = "";
                }

                _workingCriterion.TriggerType = trigger;
                _workingCriterion.Negate = trigger != TriggerType.HeadphonesDisconnected && _negateCheckBox.Checked;

                DialogResult = DialogResult.OK;
                Close();
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing)
                {
                    try { if (_dialogFont != null) _dialogFont.Dispose(); } catch { }
                }
            }
        }

        private class PickFromListDialog : Form
        {
            private readonly List<string> _allItems;
            private readonly TextBox _filterBox;
            private readonly ListBox _listBox;
            private readonly Font _dialogFont;

            public string SelectedItemValue
            {
                get { return _listBox.SelectedItem as string; }
            }

            private PickFromListDialog(string title, string prompt, List<string> items)
            {
                _allItems = items ?? new List<string>();
                _dialogFont = new Font(Loc.GetUiFontName(), 9.5f);
                Text = title;
                Font = _dialogFont;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                StartPosition = FormStartPosition.CenterParent;
                ClientSize = new Size(360, 340);

                Label lbl = new Label();
                lbl.Text = prompt;
                lbl.Location = new Point(12, 12);
                lbl.AutoSize = true;

                _filterBox = new TextBox();
                _filterBox.Location = new Point(12, 34);
                _filterBox.Width = 336;
                _filterBox.TextChanged += delegate { ApplyFilter(); };

                _listBox = new ListBox();
                _listBox.Location = new Point(12, 64);
                _listBox.Size = new Size(336, 220);
                _listBox.DoubleClick += delegate
                {
                    if (_listBox.SelectedItem != null)
                    {
                        DialogResult = DialogResult.OK;
                        Close();
                    }
                };

                Button okBtn = new Button();
                okBtn.Text = Loc.T("BtnSelect");
                okBtn.Size = new Size(90, 28);
                okBtn.Location = new Point(162, 296);
                okBtn.Click += delegate
                {
                    if (_listBox.SelectedItem != null)
                    {
                        DialogResult = DialogResult.OK;
                        Close();
                    }
                };

                Button cancelBtn = new Button();
                cancelBtn.Text = Loc.T("BtnCancel");
                cancelBtn.Size = new Size(90, 28);
                cancelBtn.Location = new Point(258, 296);
                cancelBtn.DialogResult = DialogResult.Cancel;

                Controls.Add(lbl);
                Controls.Add(_filterBox);
                Controls.Add(_listBox);
                Controls.Add(okBtn);
                Controls.Add(cancelBtn);
                AcceptButton = okBtn;
                CancelButton = cancelBtn;

                ApplyFilter();
            }

            private void ApplyFilter()
            {
                string filter = (_filterBox.Text ?? "").Trim();
                _listBox.BeginUpdate();
                _listBox.Items.Clear();
                for (int i = 0; i < _allItems.Count; i++)
                {
                    string item = _allItems[i];
                    if (filter.Length == 0 || item.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _listBox.Items.Add(item);
                    }
                }
                if (_listBox.Items.Count > 0)
                {
                    _listBox.SelectedIndex = 0;
                }
                _listBox.EndUpdate();
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing)
                {
                    try { if (_dialogFont != null) _dialogFont.Dispose(); } catch { }
                }
            }

            public static string ShowPicker(IWin32Window owner, string title, string prompt, List<string> items)
            {
                using (PickFromListDialog dlg = new PickFromListDialog(title, prompt, items))
                {
                    if (dlg.ShowDialog(owner) == DialogResult.OK)
                    {
                        return dlg.SelectedItemValue;
                    }
                    return null;
                }
            }
        }
    }
}
