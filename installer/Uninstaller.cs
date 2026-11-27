using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("AutoMute Uninstaller")]
[assembly: AssemblyProduct("AutoMute")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace AutoMute.Uninstaller
{
    internal static class UninstallerProgram
    {
        private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AutoMute";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "AutoMute";

        [STAThread]
        private static int Main(string[] args)
        {
            bool silent = HasFlag(args, "/S") || HasFlag(args, "--silent");
            bool deleteConfig = HasFlag(args, "/DELETECONFIG");
            bool isJapanese = string.Equals(
                CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                "ja",
                StringComparison.OrdinalIgnoreCase);

            if (HasFlag(args, "/LANG=ja") || HasFlag(args, "/LANG=jp")) isJapanese = true;
            else if (HasFlag(args, "/LANG=en")) isJapanese = false;

            if (!silent)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                DialogResult confirm = MessageBox.Show(
                    isJapanese
                        ? "このコンピューターから AutoMute をアンインストールしますか？"
                        : "Are you sure you want to uninstall AutoMute from this computer?",
                    isJapanese ? "AutoMute アンインストーラー" : "AutoMute Uninstaller",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes)
                {
                    return 0;
                }

                string configDir = GetConfigDirectory();
                if (!string.IsNullOrEmpty(configDir) && Directory.Exists(configDir))
                {
                    DialogResult rmConfig = MessageBox.Show(
                        isJapanese
                            ? "保存されている AutoMute のルールと設定も削除しますか？"
                            : "Do you also want to delete your saved AutoMute rules and settings?",
                        isJapanese ? "AutoMute アンインストーラー" : "AutoMute Uninstaller",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2);
                    deleteConfig = (rmConfig == DialogResult.Yes);
                }
            }

            try
            {
                string registeredInstallDir = ReadRegisteredInstallLocation();
                string currentExeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";

                StopRunningAutoMute();
                RemoveStartupEntry();
                RemoveShortcuts();
                RemoveUninstallRegistryEntry();

                if (deleteConfig)
                {
                    string configDir = GetConfigDirectory();
                    if (!string.IsNullOrEmpty(configDir))
                    {
                        TryDeleteDirectory(configDir);
                    }
                }

                string targetInstallDir = !string.IsNullOrEmpty(registeredInstallDir)
                    ? registeredInstallDir
                    : currentExeDir;

                if (!string.IsNullOrEmpty(targetInstallDir) && Directory.Exists(targetInstallDir))
                {
                    TryDeleteFile(Path.Combine(targetInstallDir, "AutoMute.exe"));

                    if (IsSafeInstallDirectory(targetInstallDir, registeredInstallDir))
                    {
                        ScheduleSelfDirectoryCleanup(targetInstallDir);
                    }
                }

                if (!silent)
                {
                    MessageBox.Show(
                        isJapanese
                            ? "AutoMute のアンインストールが完了しました。"
                            : "AutoMute has been uninstalled successfully.",
                        isJapanese ? "AutoMute アンインストーラー" : "AutoMute Uninstaller",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (!silent)
                {
                    MessageBox.Show(
                        (isJapanese ? "アンインストール中にエラーが発生しました:\n" : "Uninstall encountered an error:\n") + ex.Message,
                        isJapanese ? "AutoMute アンインストーラー" : "AutoMute Uninstaller",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                return 1;
            }
        }

        private static string GetConfigDirectory()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(appData) || !Path.IsPathRooted(appData))
            {
                return "";
            }
            return Path.Combine(appData, AppName);
        }

        private static string ReadRegisteredInstallLocation()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKeyPath, false))
                {
                    if (key == null) return "";
                    object val = key.GetValue("InstallLocation");
                    return val != null ? val.ToString() : "";
                }
            }
            catch
            {
                return "";
            }
        }

        private static void StopRunningAutoMute()
        {
            Process[] procs = Process.GetProcessesByName(AppName);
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
                            p.WaitForExit(2000);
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

        private static void RemoveStartupEntry()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(AppName, false);
                    }
                }
            }
            catch
            {
            }
        }

        private static void RemoveShortcuts()
        {
            string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!string.IsNullOrWhiteSpace(desktopDir) && Path.IsPathRooted(desktopDir))
            {
                TryDeleteFile(Path.Combine(desktopDir, "AutoMute.lnk"));
            }

            string programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            if (!string.IsNullOrWhiteSpace(programsDir) && Path.IsPathRooted(programsDir))
            {
                TryDeleteDirectory(Path.Combine(programsDir, AppName));
            }
        }

        private static bool IsSafeInstallDirectory(string targetDir, string registeredInstallDir)
        {
            string normTarget = NormalizePath(targetDir);
            if (string.IsNullOrEmpty(normTarget) || !Path.IsPathRooted(normTarget) || normTarget.Length <= 3)
            {
                return false;
            }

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
                string p = NormalizePath(protectedFolders[i]);
                if (!string.IsNullOrEmpty(p) && string.Equals(normTarget, p, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            if (!string.IsNullOrEmpty(registeredInstallDir) &&
                string.Equals(normTarget, NormalizePath(registeredInstallDir), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (normTarget.EndsWith("\\" + AppName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return File.Exists(Path.Combine(normTarget, "AutoMuteUninstaller.exe"));
        }

        private static void RemoveUninstallRegistryEntry()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, false);
            }
            catch
            {
            }
        }

        private static void ScheduleSelfDirectoryCleanup(string installDir)
        {
            try
            {
                string trimmed = NormalizePath(installDir);
                string cmdArgs = string.Format(
                    "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{0}\" || (ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{0}\")",
                    trimmed);
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmdArgs);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.WorkingDirectory = Path.GetTempPath();
                Process.Start(psi);
            }
            catch
            {
            }
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            try
            {
                return Path.GetFullPath(path).TrimEnd('\\', '/');
            }
            catch
            {
                return path.TrimEnd('\\', '/');
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
            }
        }

        private static bool HasFlag(string[] args, string flag)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
