using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("AutoMute Setup")]
[assembly: AssemblyProduct("AutoMute")]
[assembly: AssemblyDescription("AutoMute Windows Installer")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace AutoMute.Installer
{
    public class ExistingInstallInfo
    {
        public bool Found { get; set; }
        public string Version { get; set; }
        public string InstallLocation { get; set; }
        public bool StartupEnabled { get; set; }

        public ExistingInstallInfo()
        {
            Version = "";
            InstallLocation = "";
        }
    }

    public class SetupOptions
    {
        public string InstallDir { get; set; }
        public bool CreateDesktopShortcut { get; set; }
        public bool CreateStartMenuShortcut { get; set; }
        public bool StartWithWindows { get; set; }
        public bool LaunchAfterInstall { get; set; }

        public SetupOptions()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData) && Path.IsPathRooted(localAppData))
            {
                InstallDir = Path.Combine(Path.Combine(localAppData, "Programs"), "AutoMute");
            }
            else
            {
                InstallDir = Path.Combine(Path.GetTempPath(), "AutoMute");
            }
            CreateDesktopShortcut = true;
            CreateStartMenuShortcut = true;
            StartWithWindows = true;
            LaunchAfterInstall = true;
        }
    }

    public class SetupForm : Form
    {
        private const string AppVersion = "1.0.0";
        private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AutoMute";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private readonly ExistingInstallInfo _existing;
        private bool _isJapanese;
        private Font _enUiFont;
        private Font _enBannerFont;
        private Font _jaUiFont;
        private Font _jaBannerFont;

        private Label _bannerTitleLabel;
        private Label _bannerSubLabel;
        private Button _langToggleButton;
        private Label _dirLabel;
        private TextBox _dirTextBox;
        private Button _browseButton;
        private CheckBox _desktopCheckBox;
        private CheckBox _startMenuCheckBox;
        private CheckBox _startupCheckBox;
        private CheckBox _launchCheckBox;
        private ProgressBar _progressBar;
        private Label _statusLabel;
        private Button _installButton;
        private Button _cancelButton;

        [STAThread]
        private static int Main(string[] args)
        {
            TryEnableDpiAwareness();

            ExistingInstallInfo existing = DetectExistingInstall();
            SetupOptions options = new SetupOptions();
            bool silent = false;
            bool customDirProvided = false;
            bool explicitNoAutostart = false;
            bool isJapanese = string.Equals(
                CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                "ja",
                StringComparison.OrdinalIgnoreCase);

            if (existing.Found && !string.IsNullOrWhiteSpace(existing.InstallLocation) && Path.IsPathRooted(existing.InstallLocation))
            {
                options.InstallDir = existing.InstallLocation;
                options.StartWithWindows = existing.StartupEnabled;
            }

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i] ?? "";
                    if (string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase))
                    {
                        silent = true;
                    }
                    else if (arg.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase))
                    {
                        string customDir = arg.Substring(5).Trim().Trim('"');
                        if (!string.IsNullOrEmpty(customDir))
                        {
                            options.InstallDir = customDir;
                            customDirProvided = true;
                        }
                    }
                    else if (string.Equals(arg, "/NOLAUNCH", StringComparison.OrdinalIgnoreCase))
                    {
                        options.LaunchAfterInstall = false;
                    }
                    else if (string.Equals(arg, "/NOAUTOSTART", StringComparison.OrdinalIgnoreCase))
                    {
                        options.StartWithWindows = false;
                        explicitNoAutostart = true;
                    }
                    else if (string.Equals(arg, "/NOSHORTCUTS", StringComparison.OrdinalIgnoreCase))
                    {
                        options.CreateDesktopShortcut = false;
                        options.CreateStartMenuShortcut = false;
                    }
                    else if (string.Equals(arg, "/LANG=ja", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(arg, "/LANG=jp", StringComparison.OrdinalIgnoreCase))
                    {
                        isJapanese = true;
                    }
                    else if (string.Equals(arg, "/LANG=en", StringComparison.OrdinalIgnoreCase))
                    {
                        isJapanese = false;
                    }
                }
            }

            if (existing.Found && !customDirProvided && !string.IsNullOrWhiteSpace(existing.InstallLocation) && Path.IsPathRooted(existing.InstallLocation))
            {
                options.InstallDir = existing.InstallLocation;
            }
            if (explicitNoAutostart)
            {
                options.StartWithWindows = false;
            }

            if (silent)
            {
                try
                {
                    PerformInstall(options, existing, isJapanese, null);
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(options, existing, isJapanese));
            return 0;
        }

        public SetupForm(SetupOptions defaults, ExistingInstallInfo existing, bool isJapanese)
        {
            _existing = existing ?? new ExistingInstallInfo();
            _isJapanese = isJapanese;
            InitializeUi(defaults ?? new SetupOptions());
            ApplyLanguage();
        }

        private string L(string en, string ja)
        {
            return _isJapanese ? ja : en;
        }

        private static string LS(bool isJapanese, string en, string ja)
        {
            return isJapanese ? ja : en;
        }

        private void InitializeUi(SetupOptions defaults)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(545, 428);
            BackColor = Color.FromArgb(248, 250, 252);

            Panel banner = new Panel();
            banner.Dock = DockStyle.Top;
            banner.Height = 88;
            banner.BackColor = Color.FromArgb(15, 23, 42);

            _bannerTitleLabel = new Label();
            _bannerTitleLabel.ForeColor = Color.White;
            _bannerTitleLabel.Location = new Point(22, 16);
            _bannerTitleLabel.AutoSize = true;

            _bannerSubLabel = new Label();
            _bannerSubLabel.ForeColor = Color.FromArgb(203, 213, 225);
            _bannerSubLabel.Location = new Point(22, 52);
            _bannerSubLabel.AutoSize = true;

            _langToggleButton = new Button();
            _langToggleButton.Size = new Size(88, 26);
            _langToggleButton.Location = new Point(545 - 104, 14);
            _langToggleButton.FlatStyle = FlatStyle.Flat;
            _langToggleButton.ForeColor = Color.White;
            _langToggleButton.BackColor = Color.FromArgb(30, 41, 59);
            _langToggleButton.FlatAppearance.BorderColor = Color.FromArgb(100, 116, 139);
            _langToggleButton.Click += delegate
            {
                _isJapanese = !_isJapanese;
                ApplyLanguage();
            };

            banner.Controls.Add(_bannerTitleLabel);
            banner.Controls.Add(_bannerSubLabel);
            banner.Controls.Add(_langToggleButton);
            Controls.Add(banner);

            int left = 22;
            int y = 106;

            _dirLabel = new Label();
            _dirLabel.Location = new Point(left, y);
            _dirLabel.AutoSize = true;
            Controls.Add(_dirLabel);

            _dirTextBox = new TextBox();
            _dirTextBox.Text = defaults.InstallDir;
            _dirTextBox.Location = new Point(left, y + 24);
            _dirTextBox.Width = 402;
            Controls.Add(_dirTextBox);

            _browseButton = new Button();
            _browseButton.Location = new Point(left + 410, y + 23);
            _browseButton.Size = new Size(92, 26);
            _browseButton.Click += OnBrowseClicked;
            Controls.Add(_browseButton);

            y += 66;

            _desktopCheckBox = new CheckBox();
            _desktopCheckBox.Checked = defaults.CreateDesktopShortcut;
            _desktopCheckBox.Location = new Point(left, y);
            _desktopCheckBox.AutoSize = true;
            Controls.Add(_desktopCheckBox);
            y += 28;

            _startMenuCheckBox = new CheckBox();
            _startMenuCheckBox.Checked = defaults.CreateStartMenuShortcut;
            _startMenuCheckBox.Location = new Point(left, y);
            _startMenuCheckBox.AutoSize = true;
            Controls.Add(_startMenuCheckBox);
            y += 28;

            _startupCheckBox = new CheckBox();
            _startupCheckBox.Checked = defaults.StartWithWindows;
            _startupCheckBox.Location = new Point(left, y);
            _startupCheckBox.AutoSize = true;
            Controls.Add(_startupCheckBox);
            y += 28;

            _launchCheckBox = new CheckBox();
            _launchCheckBox.Checked = defaults.LaunchAfterInstall;
            _launchCheckBox.Location = new Point(left, y);
            _launchCheckBox.AutoSize = true;
            Controls.Add(_launchCheckBox);
            y += 38;

            _statusLabel = new Label();
            _statusLabel.ForeColor = Color.FromArgb(71, 85, 105);
            _statusLabel.Location = new Point(left, y);
            _statusLabel.Size = new Size(501, 22);
            Controls.Add(_statusLabel);
            y += 24;

            _progressBar = new ProgressBar();
            _progressBar.Location = new Point(left, y);
            _progressBar.Size = new Size(501, 18);
            _progressBar.Minimum = 0;
            _progressBar.Maximum = 100;
            Controls.Add(_progressBar);
            y += 32;

            _installButton = new Button();
            _installButton.Size = new Size(118, 32);
            _installButton.Location = new Point(288, y);
            _installButton.Click += OnInstallClicked;

            _cancelButton = new Button();
            _cancelButton.Size = new Size(106, 32);
            _cancelButton.Location = new Point(417, y);
            _cancelButton.DialogResult = DialogResult.Cancel;

            Controls.Add(_installButton);
            Controls.Add(_cancelButton);
            AcceptButton = _installButton;
            CancelButton = _cancelButton;
        }

        private void EnsureFonts(bool isJapanese, out Font uiFont, out Font bannerFont)
        {
            string fontName = isJapanese ? "Yu Gothic UI" : "Segoe UI";
            if (isJapanese)
            {
                if (_jaUiFont == null) _jaUiFont = new Font(fontName, 9.5f);
                if (_jaBannerFont == null) _jaBannerFont = new Font(fontName, 14.5f, FontStyle.Bold);
                uiFont = _jaUiFont;
                bannerFont = _jaBannerFont;
            }
            else
            {
                if (_enUiFont == null) _enUiFont = new Font(fontName, 9.5f);
                if (_enBannerFont == null) _enBannerFont = new Font(fontName, 14.5f, FontStyle.Bold);
                uiFont = _enUiFont;
                bannerFont = _enBannerFont;
            }
        }

        private void ApplyLanguage()
        {
            Font uiFont;
            Font bannerFont;
            EnsureFonts(_isJapanese, out uiFont, out bannerFont);

            Font = uiFont;
            _bannerTitleLabel.Font = bannerFont;

            Text = string.Format(L("AutoMute Setup (v{0})", "AutoMute セットアップ (v{0})"), AppVersion);

            string headingText;
            if (_existing.Found)
            {
                if (!string.IsNullOrEmpty(_existing.Version) &&
                    !string.Equals(_existing.Version, AppVersion, StringComparison.OrdinalIgnoreCase))
                {
                    headingText = string.Format(
                        L("Update AutoMute (v{0} -> v{1})", "AutoMute を更新 (v{0} -> v{1})"),
                        _existing.Version,
                        AppVersion);
                }
                else
                {
                    headingText = string.Format(
                        L("Reinstall AutoMute (v{0})", "AutoMute を再インストール (v{0})"),
                        AppVersion);
                }
            }
            else
            {
                headingText = L("Install AutoMute", "AutoMute をインストール");
            }

            _bannerTitleLabel.Text = headingText;
            _bannerSubLabel.Text = L(
                "Automatically mute or cap PC volume using stackable criteria rules.",
                "Wi-Fi・ヘッドホン・時間帯などの複合条件で PC 音量を自動ミュート・制限します。");
            _langToggleButton.Text = _isJapanese ? "English" : "日本語";

            _dirLabel.Text = L("Destination Folder:", "インストール先フォルダー:");
            _browseButton.Text = L("Browse...", "参照...");
            _desktopCheckBox.Text = L("Create Desktop shortcut", "デスクトップにショートカットを作成");
            _startMenuCheckBox.Text = L("Create Start Menu shortcut", "スタートメニューにショートカットを作成");
            _startupCheckBox.Text = L("Start AutoMute automatically when Windows signs in", "Windows サインイン時に AutoMute を自動起動する");
            _launchCheckBox.Text = L("Launch AutoMute when installation finishes", "インストール完了後に AutoMute を起動する");

            if (_existing.Found)
            {
                string ver = string.IsNullOrEmpty(_existing.Version)
                    ? L("previous version", "旧バージョン")
                    : ("v" + _existing.Version);
                _statusLabel.Text = string.Format(
                    L("Existing AutoMute ({0}) detected. Updating will preserve your saved rules.",
                      "既存の AutoMute ({0}) が見つかりました。保存済みルールは保持されます。"),
                    ver);
            }
            else
            {
                _statusLabel.Text = L("Ready to install AutoMute.", "インストールの準備が整いました。");
            }

            _installButton.Text = _existing.Found
                ? L("Update", "更新")
                : L("Install", "インストール");
            _cancelButton.Text = L("Cancel", "キャンセル");
        }

        private void OnBrowseClicked(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = L(
                    "Select folder where AutoMute will be installed:",
                    "AutoMute をインストールするフォルダーを選択してください:");
                dlg.SelectedPath = _dirTextBox.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    string selected = dlg.SelectedPath;
                    if (!selected.EndsWith("AutoMute", StringComparison.OrdinalIgnoreCase))
                    {
                        selected = Path.Combine(selected, "AutoMute");
                    }
                    _dirTextBox.Text = selected;
                }
            }
        }

        private void OnInstallClicked(object sender, EventArgs e)
        {
            string targetDir = (_dirTextBox.Text ?? "").Trim();
            if (string.IsNullOrEmpty(targetDir))
            {
                MessageBox.Show(this,
                    L("Please select a valid destination folder.", "有効なインストール先フォルダーを指定してください。"),
                    L("AutoMute Setup", "AutoMute セットアップ"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetupOptions opts = new SetupOptions();
            opts.InstallDir = targetDir;
            opts.CreateDesktopShortcut = _desktopCheckBox.Checked;
            opts.CreateStartMenuShortcut = _startMenuCheckBox.Checked;
            opts.StartWithWindows = _startupCheckBox.Checked;
            opts.LaunchAfterInstall = _launchCheckBox.Checked;

            _installButton.Enabled = false;
            _browseButton.Enabled = false;
            _dirTextBox.Enabled = false;
            _langToggleButton.Enabled = false;

            try
            {
                PerformInstall(opts, _existing, _isJapanese, delegate(int pct, string msg)
                {
                    _progressBar.Value = pct;
                    _statusLabel.Text = msg;
                    Application.DoEvents();
                });

                string completeMsg = _existing.Found
                    ? string.Format(
                        L("AutoMute v{0} has been updated at:\n{1}\n\nYour existing rules were preserved.",
                          "AutoMute v{0} を次の場所へ更新しました:\n{1}\n\n既存のルール設定は保持されました。"),
                        AppVersion, opts.InstallDir)
                    : string.Format(
                        L("AutoMute v{0} has been installed to:\n{1}",
                          "AutoMute v{0} を次の場所へインストールしました:\n{1}"),
                        AppVersion, opts.InstallDir);

                MessageBox.Show(this,
                    completeMsg,
                    _existing.Found ? L("Update Complete", "更新完了") : L("Installation Complete", "インストール完了"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                _installButton.Enabled = true;
                _browseButton.Enabled = true;
                _dirTextBox.Enabled = true;
                _langToggleButton.Enabled = true;
                _statusLabel.Text = L("Installation failed.", "インストールに失敗しました。");
                MessageBox.Show(this,
                    L("Installation failed:\n", "インストールに失敗しました:\n") + ex.Message,
                    L("AutoMute Setup Error", "AutoMute セットアップエラー"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private delegate void ProgressCallback(int percent, string status);

        private static ExistingInstallInfo DetectExistingInstall()
        {
            ExistingInstallInfo info = new ExistingInstallInfo();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKeyPath, false))
                {
                    if (key != null)
                    {
                        object loc = key.GetValue("InstallLocation");
                        object ver = key.GetValue("DisplayVersion");
                        info.InstallLocation = loc != null ? loc.ToString() : "";
                        info.Version = ver != null ? ver.ToString() : "";
                        if (!string.IsNullOrWhiteSpace(info.InstallLocation) || !string.IsNullOrWhiteSpace(info.Version))
                        {
                            info.Found = true;
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (runKey != null)
                    {
                        object val = runKey.GetValue("AutoMute");
                        info.StartupEnabled = val != null && !string.IsNullOrWhiteSpace(val.ToString());
                    }
                }
            }
            catch
            {
            }

            return info;
        }

        private static void PerformInstall(SetupOptions options, ExistingInstallInfo existing, bool isJapanese, ProgressCallback progress)
        {
            if (progress != null) progress(10, LS(isJapanese, "Stopping any running AutoMute instance...", "実行中の AutoMute を終了しています..."));
            StopRunningProcesses("AutoMute");
            StopRunningProcesses("AutoMuteUninstaller");

            string installDir = Path.GetFullPath(options.InstallDir);
            Directory.CreateDirectory(installDir);

            if (progress != null) progress(35, string.Format(LS(isJapanese, "Writing AutoMute v{0} application files...", "AutoMute v{0} のファイルを展開しています..."), AppVersion));
            string appExePath = Path.Combine(installDir, "AutoMute.exe");
            string uninstallerPath = Path.Combine(installDir, "AutoMuteUninstaller.exe");
            ExtractResourceWithRetry("AutoMute.exe", appExePath);
            ExtractResourceWithRetry("AutoMuteUninstaller.exe", uninstallerPath);

            if (existing != null && existing.Found && !string.IsNullOrWhiteSpace(existing.InstallLocation))
            {
                CleanupPreviousLocationIfMoved(existing.InstallLocation, installDir);
            }

            if (progress != null) progress(65, LS(isJapanese, "Updating shortcuts...", "ショートカットを更新しています..."));
            if (options.CreateDesktopShortcut)
            {
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!string.IsNullOrWhiteSpace(desktopDir) && Path.IsPathRooted(desktopDir))
                {
                    string desktopLink = Path.Combine(desktopDir, "AutoMute.lnk");
                    CreateShortcut(desktopLink, appExePath, installDir, "", "AutoMute - Smart PC Auto-Mute");
                }
            }

            if (options.CreateStartMenuShortcut)
            {
                string programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                if (!string.IsNullOrWhiteSpace(programsDir) && Path.IsPathRooted(programsDir))
                {
                    string startMenuDir = Path.Combine(programsDir, "AutoMute");
                    Directory.CreateDirectory(startMenuDir);
                    CreateShortcut(
                        Path.Combine(startMenuDir, "AutoMute.lnk"),
                        appExePath, installDir, "", "AutoMute - Smart PC Auto-Mute");
                    CreateShortcut(
                        Path.Combine(startMenuDir, "Uninstall AutoMute.lnk"),
                        uninstallerPath, installDir, "", "Uninstall AutoMute");
                }
            }

            if (progress != null) progress(85, LS(isJapanese, "Updating Windows app registration...", "Windows アプリ登録を更新しています..."));
            SetStartupEntry(options.StartWithWindows, appExePath);
            RegisterUninstallEntry(installDir, appExePath, uninstallerPath);

            if (options.LaunchAfterInstall)
            {
                if (progress != null) progress(95, LS(isJapanese, "Launching AutoMute...", "AutoMute を起動しています..."));
                ProcessStartInfo psi = new ProcessStartInfo(appExePath);
                psi.WorkingDirectory = installDir;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }

            if (progress != null) progress(100, LS(isJapanese, "Complete.", "完了しました。"));
        }

        private static void CleanupPreviousLocationIfMoved(string oldDir, string newDir)
        {
            try
            {
                if (!Path.IsPathRooted(oldDir)) return;
                string normOld = Path.GetFullPath(oldDir).TrimEnd('\\', '/');
                string normNew = Path.GetFullPath(newDir).TrimEnd('\\', '/');
                if (string.Equals(normOld, normNew, StringComparison.OrdinalIgnoreCase)) return;
                if (normOld.Length <= 3 || !Directory.Exists(normOld)) return;

                string[] protectedFolders = new string[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Path.GetTempPath()
                };

                for (int i = 0; i < protectedFolders.Length; i++)
                {
                    string p = protectedFolders[i];
                    if (!string.IsNullOrWhiteSpace(p) && Path.IsPathRooted(p))
                    {
                        string normP = Path.GetFullPath(p).TrimEnd('\\', '/');
                        if (string.Equals(normOld, normP, StringComparison.OrdinalIgnoreCase)) return;
                    }
                }

                string oldApp = Path.Combine(normOld, "AutoMute.exe");
                string oldUninst = Path.Combine(normOld, "AutoMuteUninstaller.exe");
                if (File.Exists(oldApp)) File.Delete(oldApp);
                if (File.Exists(oldUninst)) File.Delete(oldUninst);

                if (Directory.GetFileSystemEntries(normOld).Length == 0)
                {
                    Directory.Delete(normOld, false);
                }
            }
            catch
            {
            }
        }

        private static void StopRunningProcesses(string processName)
        {
            Process[] procs = Process.GetProcessesByName(processName);
            for (int i = 0; i < procs.Length; i++)
            {
                Process p = procs[i];
                try
                {
                    if (!p.HasExited)
                    {
                        bool closed = false;
                        try { closed = p.CloseMainWindow(); } catch { }
                        if (!closed || !p.WaitForExit(1000))
                        {
                            p.Kill();
                            p.WaitForExit(2500);
                        }
                    }
                }
                catch
                {
                }
                finally
                {
                    p.Dispose();
                }
            }
            Thread.Sleep(250);
        }

        private static void ExtractResourceWithRetry(string resourceName, string targetPath)
        {
            const int maxAttempts = 6;
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    Assembly asm = Assembly.GetExecutingAssembly();
                    using (Stream stream = asm.GetManifestResourceStream(resourceName))
                    {
                        if (stream == null)
                        {
                            throw new InvalidOperationException("Missing embedded installer payload: " + resourceName);
                        }
                        using (FileStream fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            stream.CopyTo(fs);
                        }
                    }
                    return;
                }
                catch (IOException)
                {
                    if (attempt == maxAttempts) throw;
                    Thread.Sleep(250);
                }
                catch (UnauthorizedAccessException)
                {
                    if (attempt == maxAttempts) throw;
                    Thread.Sleep(250);
                }
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string arguments, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;

            object shell = null;
            object shortcut = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
                if (!string.IsNullOrEmpty(arguments))
                {
                    scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
                }
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
            }
        }

        private static void SetStartupEntry(bool enabled, string appExePath)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (key == null) return;
                if (enabled)
                {
                    key.SetValue("AutoMute", string.Format("\"{0}\" --minimized", appExePath), RegistryValueKind.String);
                }
                else
                {
                    key.DeleteValue("AutoMute", false);
                }
            }
        }

        private static void RegisterUninstallEntry(string installDir, string appExePath, string uninstallerPath)
        {
            long totalBytes = 0;
            if (File.Exists(appExePath)) totalBytes += new FileInfo(appExePath).Length;
            if (File.Exists(uninstallerPath)) totalBytes += new FileInfo(uninstallerPath).Length;
            int estimatedKb = (int)Math.Max(1, totalBytes / 1024);

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
            {
                if (key == null) return;
                key.SetValue("DisplayName", "AutoMute", RegistryValueKind.String);
                key.SetValue("DisplayVersion", AppVersion, RegistryValueKind.String);
                key.SetValue("Publisher", "AutoMute", RegistryValueKind.String);
                key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                key.SetValue("DisplayIcon", appExePath + ",0", RegistryValueKind.String);
                key.SetValue("UninstallString", string.Format("\"{0}\"", uninstallerPath), RegistryValueKind.String);
                key.SetValue("QuietUninstallString", string.Format("\"{0}\" /S", uninstallerPath), RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", estimatedKb, RegistryValueKind.DWord);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                try { if (_enUiFont != null) _enUiFont.Dispose(); } catch { }
                try { if (_enBannerFont != null) _enBannerFont.Dispose(); } catch { }
                try { if (_jaUiFont != null) _jaUiFont.Dispose(); } catch { }
                try { if (_jaBannerFont != null) _jaBannerFont.Dispose(); } catch { }
            }
        }

        private static void TryEnableDpiAwareness()
        {
            try { SetProcessDPIAware(); } catch { }
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();
    }
}
