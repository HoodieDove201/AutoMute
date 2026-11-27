using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using AutoMute.Core;

namespace AutoMute.Services
{
    public class SystemStateProvider : ISystemStateProvider
    {
        private readonly IAudioController _audio;

        public SystemStateProvider(IAudioController audio)
        {
            _audio = audio;
        }

        public SystemSnapshot CaptureSnapshot()
        {
            SystemSnapshot snapshot = new SystemSnapshot();
            snapshot.Now = DateTime.Now;
            snapshot.WifiSsid = WifiDetector.GetConnectedSsid();
            snapshot.AudioEndpoint = _audio != null ? _audio.GetDefaultEndpoint() : new AudioEndpointInfo();
            snapshot.RunningProcesses = GetRunningProcessNames();
            try
            {
                snapshot.MonitorCount = Screen.AllScreens.Length;
            }
            catch
            {
                snapshot.MonitorCount = 1;
            }
            return snapshot;
        }

        public static HashSet<string> GetRunningProcessNames()
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Process[] processes = null;
            try
            {
                processes = Process.GetProcesses();
                for (int i = 0; i < processes.Length; i++)
                {
                    Process p = processes[i];
                    if (p == null) continue;
                    try
                    {
                        string name = p.ProcessName;
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            names.Add(name.Trim());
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
            }
            catch
            {
            }
            return names;
        }

        public static List<string> GetSortedRunningProcessList()
        {
            List<string> list = new List<string>(GetRunningProcessNames());
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }
    }
}
