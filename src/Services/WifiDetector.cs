using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AutoMute.Services
{
    public static class WifiDetector
    {
        private const int WlanInterfaceStateConnected = 1;
        private const int WlanIntfOpcodeCurrentConnection = 7;

        public static string GetConnectedSsid()
        {
            string ssid = GetConnectedSsidViaWlanApi();
            if (!string.IsNullOrEmpty(ssid))
            {
                return ssid;
            }
            return GetConnectedSsidViaNetsh();
        }

        public static List<string> GetAvailableSsids()
        {
            HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string current = GetConnectedSsid();
            if (!string.IsNullOrEmpty(current))
            {
                unique.Add(current);
            }

            AddAvailableSsidsViaWlanApi(unique);
            AddProfileSsidsViaNetsh(unique);

            List<string> sorted = new List<string>(unique);
            sorted.Sort(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(current))
            {
                sorted.RemoveAll(delegate(string s)
                {
                    return string.Equals(s, current, StringComparison.OrdinalIgnoreCase);
                });
                sorted.Insert(0, current);
            }
            return sorted;
        }

        private static string GetConnectedSsidViaWlanApi()
        {
            IntPtr clientHandle = IntPtr.Zero;
            IntPtr listPtr = IntPtr.Zero;
            try
            {
                uint negotiatedVersion;
                if (WlanOpenHandle(2, IntPtr.Zero, out negotiatedVersion, out clientHandle) != 0)
                {
                    return "";
                }

                if (WlanEnumInterfaces(clientHandle, IntPtr.Zero, out listPtr) != 0 || listPtr == IntPtr.Zero)
                {
                    return "";
                }

                int count = Marshal.ReadInt32(listPtr, 0);
                int itemSize = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));

                for (int i = 0; i < count; i++)
                {
                    IntPtr itemPtr = new IntPtr(listPtr.ToInt64() + 8L + (long)i * itemSize);
                    WLAN_INTERFACE_INFO info = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(itemPtr, typeof(WLAN_INTERFACE_INFO));
                    if (info.isState != WlanInterfaceStateConnected)
                    {
                        continue;
                    }

                    IntPtr connPtr = IntPtr.Zero;
                    try
                    {
                        uint dataSize;
                        int opcodeValueType;
                        Guid guid = info.InterfaceGuid;
                        int rc = WlanQueryInterface(clientHandle, ref guid, WlanIntfOpcodeCurrentConnection,
                            IntPtr.Zero, out dataSize, out connPtr, out opcodeValueType);
                        if (rc == 0 && connPtr != IntPtr.Zero && dataSize >= (uint)Marshal.SizeOf(typeof(WLAN_CONNECTION_ATTRIBUTES_HEAD)))
                        {
                            WLAN_CONNECTION_ATTRIBUTES_HEAD attrs = (WLAN_CONNECTION_ATTRIBUTES_HEAD)Marshal.PtrToStructure(
                                connPtr, typeof(WLAN_CONNECTION_ATTRIBUTES_HEAD));
                            string ssid = DecodeSsid(attrs.dot11Ssid);
                            if (!string.IsNullOrEmpty(ssid))
                            {
                                return ssid;
                            }
                        }
                    }
                    finally
                    {
                        if (connPtr != IntPtr.Zero)
                        {
                            WlanFreeMemory(connPtr);
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (listPtr != IntPtr.Zero)
                {
                    WlanFreeMemory(listPtr);
                }
                if (clientHandle != IntPtr.Zero)
                {
                    WlanCloseHandle(clientHandle, IntPtr.Zero);
                }
            }
            return "";
        }

        private static void AddAvailableSsidsViaWlanApi(HashSet<string> results)
        {
            IntPtr clientHandle = IntPtr.Zero;
            IntPtr listPtr = IntPtr.Zero;
            try
            {
                uint negotiatedVersion;
                if (WlanOpenHandle(2, IntPtr.Zero, out negotiatedVersion, out clientHandle) != 0)
                {
                    return;
                }

                if (WlanEnumInterfaces(clientHandle, IntPtr.Zero, out listPtr) != 0 || listPtr == IntPtr.Zero)
                {
                    return;
                }

                int ifaceCount = Marshal.ReadInt32(listPtr, 0);
                int ifaceSize = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));

                for (int i = 0; i < ifaceCount; i++)
                {
                    IntPtr ifacePtr = new IntPtr(listPtr.ToInt64() + 8L + (long)i * ifaceSize);
                    WLAN_INTERFACE_INFO info = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(ifacePtr, typeof(WLAN_INTERFACE_INFO));

                    IntPtr netListPtr = IntPtr.Zero;
                    try
                    {
                        Guid guid = info.InterfaceGuid;
                        if (WlanGetAvailableNetworkList(clientHandle, ref guid, 0, IntPtr.Zero, out netListPtr) == 0 && netListPtr != IntPtr.Zero)
                        {
                            int netCount = Marshal.ReadInt32(netListPtr, 0);
                            int netSize = Marshal.SizeOf(typeof(WLAN_AVAILABLE_NETWORK));
                            for (int j = 0; j < netCount; j++)
                            {
                                IntPtr netPtr = new IntPtr(netListPtr.ToInt64() + 8L + (long)j * netSize);
                                WLAN_AVAILABLE_NETWORK net = (WLAN_AVAILABLE_NETWORK)Marshal.PtrToStructure(netPtr, typeof(WLAN_AVAILABLE_NETWORK));
                                string ssid = DecodeSsid(net.dot11Ssid);
                                if (!string.IsNullOrWhiteSpace(ssid))
                                {
                                    results.Add(ssid.Trim());
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (netListPtr != IntPtr.Zero)
                        {
                            WlanFreeMemory(netListPtr);
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (listPtr != IntPtr.Zero)
                {
                    WlanFreeMemory(listPtr);
                }
                if (clientHandle != IntPtr.Zero)
                {
                    WlanCloseHandle(clientHandle, IntPtr.Zero);
                }
            }
        }

        private static string GetConnectedSsidViaNetsh()
        {
            try
            {
                string output = RunNetsh("wlan show interfaces");
                if (string.IsNullOrEmpty(output)) return "";

                string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;

                    string key = line.Substring(0, colon).Trim();
                    if (string.Equals(key, "SSID", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = line.Substring(colon + 1).Trim();
                        if (!string.IsNullOrEmpty(val))
                        {
                            return val;
                        }
                    }
                }
            }
            catch
            {
            }
            return "";
        }

        private static void AddProfileSsidsViaNetsh(HashSet<string> results)
        {
            try
            {
                string output = RunNetsh("wlan show profiles");
                if (string.IsNullOrEmpty(output)) return;

                string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;

                    string left = line.Substring(0, colon).Trim();
                    string right = line.Substring(colon + 1).Trim();
                    if (right.Length == 0) continue;

                    if (left.IndexOf("Profile", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        left.IndexOf("\u30d7\u30ed\u30d5\u30a1\u30a4\u30eb", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        results.Add(right);
                    }
                }
            }
            catch
            {
            }
        }

        private static string RunNetsh(string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo("netsh.exe", args);
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;

            using (Process proc = Process.Start(psi))
            {
                if (proc == null) return "";
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(1500);
                return output ?? "";
            }
        }

        private static string DecodeSsid(DOT11_SSID ssid)
        {
            if (ssid.uSSIDLength == 0 || ssid.ucSSID == null) return "";
            int len = (int)Math.Min(ssid.uSSIDLength, (uint)ssid.ucSSID.Length);
            if (len <= 0) return "";
            return Encoding.UTF8.GetString(ssid.ucSSID, 0, len).Trim('\0');
        }

        [DllImport("wlanapi.dll")]
        private static extern int WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

        [DllImport("wlanapi.dll")]
        private static extern int WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

        [DllImport("wlanapi.dll")]
        private static extern void WlanFreeMemory(IntPtr pMemory);

        [DllImport("wlanapi.dll")]
        private static extern int WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

        [DllImport("wlanapi.dll")]
        private static extern int WlanQueryInterface(
            IntPtr hClientHandle,
            ref Guid pInterfaceGuid,
            int OpCode,
            IntPtr pReserved,
            out uint pdwDataSize,
            out IntPtr ppData,
            out int pWlanOpcodeValueType);

        [DllImport("wlanapi.dll")]
        private static extern int WlanGetAvailableNetworkList(
            IntPtr hClientHandle,
            ref Guid pInterfaceGuid,
            uint dwFlags,
            IntPtr pReserved,
            out IntPtr ppAvailableNetworkList);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WLAN_INTERFACE_INFO
        {
            public Guid InterfaceGuid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strInterfaceDescription;
            public int isState;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DOT11_SSID
        {
            public uint uSSIDLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] ucSSID;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WLAN_CONNECTION_ATTRIBUTES_HEAD
        {
            public int isState;
            public int wlanConnectionMode;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strProfileName;
            public DOT11_SSID dot11Ssid;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WLAN_AVAILABLE_NETWORK
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strProfileName;
            public DOT11_SSID dot11Ssid;
            public int dot11BssType;
            public uint uNumberOfBssids;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bNetworkConnectable;
            public uint wlanNotConnectableReason;
            public uint uNumberOfPhyTypes;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public uint[] dot11PhyTypes;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bMorePhyTypes;
            public uint wlanSignalQuality;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bSecurityEnabled;
            public int dot11DefaultAuthAlgorithm;
            public int dot11DefaultCipherAlgorithm;
            public uint dwFlags;
            public uint dwReserved;
        }
    }
}
