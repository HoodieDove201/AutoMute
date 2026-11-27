using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AutoMute.Core;
using AutoMute.Services;
using AutoMute.UI;

namespace AutoMute
{
    internal static class Program
    {
        private const string MutexName = @"Local\AutoMute_SingleInstance_Mutex";
        private const string ShowEventName = @"Local\AutoMute_ShowWindow_Event";

        [STAThread]
        private static int Main(string[] args)
        {
            TryEnableDpiAwareness();

            string diagPath = GetArgValue(args, "--diagnostics");
            if (!string.IsNullOrEmpty(diagPath))
            {
                return RunDiagnostics(diagPath);
            }

            string selfTestUiPath = GetArgValue(args, "--self-test-ui");
            if (!string.IsNullOrEmpty(selfTestUiPath))
            {
                return RunUiSelfTest(selfTestUiPath);
            }

            bool startMinimized = HasFlag(args, "--minimized");

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    if (!createdNew)
                    {
                        try { showEvent.Set(); } catch { }
                        return 0;
                    }

                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    Application.ThreadException += OnThreadException;
                    AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

                    using (TrayApplicationContext context = new TrayApplicationContext(startMinimized, showEvent))
                    {
                        Application.Run(context);
                    }
                }
            }
            return 0;
        }

        private static int RunUiSelfTest(string outputPath)
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                AppConfig cfg = ConfigStore.CreateDefaultConfig();
                Loc.SetLanguage("ja");

                using (MainForm form = new MainForm(null, cfg))
                {
                    form.Show();
                    Application.DoEvents();

                    SystemSnapshot snap = new SystemSnapshot();
                    snap.WifiSsid = "Sample-WiFi";
                    snap.MonitorCount = 1;
                    EvaluationResult res = new EvaluationResult();
                    res.Status = EngineStatus.Monitoring;

                    form.UpdateLiveState(snap, res, null, null);
                    Application.DoEvents();

                    Loc.SetLanguage("en");
                    form.ApplyLanguage();
                    Application.DoEvents();

                    Loc.SetLanguage("ja");
                    form.ApplyLanguage();
                    Application.DoEvents();

                    using (RuleEditorForm addForm = new RuleEditorForm(null))
                    {
                        addForm.CreateControl();
                        addForm.PerformLayout();
                    }

                    MuteRule sampleRule = new MuteRule();
                    sampleRule.Name = "Sample Rule";
                    sampleRule.Criteria.Add(new RuleCriterion
                    {
                        TriggerType = TriggerType.WifiSsid,
                        TargetValue = "Office-WiFi"
                    });

                    using (RuleEditorForm editForm = new RuleEditorForm(sampleRule))
                    {
                        editForm.CreateControl();
                        editForm.PerformLayout();
                    }

                    form.AllowClose();
                    form.Close();
                }

                string dir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(outputPath, "UI_SELF_TEST_OK", Encoding.UTF8);
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(outputPath, "UI_SELF_TEST_ERROR: " + ex.ToString(), Encoding.UTF8);
                }
                catch
                {
                }
                return 1;
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            WriteCrashLog(e != null ? e.Exception : null, "UI ThreadException");
            try
            {
                MessageBox.Show(
                    "AutoMute encountered an unexpected error:\n\n" + (e != null && e.Exception != null ? e.Exception.Message : "Unknown error"),
                    "AutoMute Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch
            {
            }
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            WriteCrashLog(e != null ? (e.ExceptionObject as Exception) : null, "UnhandledException");
        }

        private static void WriteCrashLog(Exception ex, string source)
        {
            try
            {
                string dir = Path.GetDirectoryName(ConfigStore.GetDefaultConfigPath());
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string logPath = Path.Combine(dir ?? Path.GetTempPath(), "crash.log");
                string text = string.Format("[{0:O}] {1}: {2}{3}",
                    DateTime.Now,
                    source,
                    ex != null ? ex.ToString() : "(null exception)",
                    Environment.NewLine);
                File.AppendAllText(logPath, text, Encoding.UTF8);
            }
            catch
            {
            }
        }

        private static int RunDiagnostics(string outputPath)
        {
            try
            {
                CoreAudioService audio = new CoreAudioService();
                SystemStateProvider provider = new SystemStateProvider(audio);
                SystemSnapshot snap = provider.CaptureSnapshot();
                List<string> ssids = WifiDetector.GetAvailableSsids();

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("AutoMute Hardware & OS Diagnostics");
                sb.AppendLine(string.Format("Timestamp: {0:O}", snap.Now));
                sb.AppendLine(string.Format("WifiSsid: {0}", string.IsNullOrEmpty(snap.WifiSsid) ? "(none)" : snap.WifiSsid));
                sb.AppendLine(string.Format("KnownOrVisibleSsids: {0}", ssids.Count));
                sb.AppendLine(string.Format("AudioAvailable: {0}", audio.IsAvailable));
                sb.AppendLine(string.Format("AudioEndpointId: {0}", snap.AudioEndpoint.Id));
                sb.AppendLine(string.Format("AudioEndpointName: {0}", snap.AudioEndpoint.FriendlyName));
                sb.AppendLine(string.Format("AudioFormFactor: {0}", snap.AudioEndpoint.FormFactor));
                sb.AppendLine(string.Format("IsHeadphonesOrBluetooth: {0}", snap.AudioEndpoint.IsHeadphonesOrBluetooth));
                if (audio.IsAvailable)
                {
                    sb.AppendLine(string.Format("CurrentMute: {0}", audio.GetMute()));
                    sb.AppendLine(string.Format("CurrentVolumePercent: {0:F1}%", audio.GetVolume() * 100f));
                }
                sb.AppendLine(string.Format("MonitorCount: {0}", snap.MonitorCount));
                sb.AppendLine(string.Format("RunningProcessCount: {0}", snap.RunningProcesses.Count));

                string dir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(outputPath, "DIAGNOSTICS_ERROR: " + ex.ToString(), Encoding.UTF8);
                }
                catch
                {
                }
                return 1;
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

        private static string GetArgValue(string[] args, string flag)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        private static void TryEnableDpiAwareness()
        {
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();
    }
}
