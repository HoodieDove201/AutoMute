using System;
using System.Runtime.InteropServices;
using AutoMute.Core;

namespace AutoMute.Services
{
    public class CoreAudioService : IAudioController
    {
        private const int ERender = 0;
        private const int EConsole = 0;
        private const int EMultimedia = 1;
        private const int ClsCtxAll = 23;
        private const int StgmRead = 0;

        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private static readonly PROPERTYKEY PKEY_Device_FriendlyName = new PROPERTYKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 14
        };
        private static readonly PROPERTYKEY PKEY_Device_EnumeratorName = new PROPERTYKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 24
        };
        private static readonly PROPERTYKEY PKEY_AudioEndpoint_FormFactor = new PROPERTYKEY
        {
            fmtid = new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"),
            pid = 0
        };

        private static readonly string[] HeadphoneKeywords = new string[]
        {
            "headphone",
            "headset",
            "earbud",
            "earphone",
            "airpod",
            "buds",
            "bluetooth",
            "hands-free",
            "handsfree",
            "bthhfenum",
            "wh-1000",
            "wf-1000",
            "\u30d8\u30c3\u30c9\u30db\u30f3",
            "\u30d8\u30c3\u30c9\u30bb\u30c3\u30c8",
            "\u30a4\u30e4\u30db\u30f3"
        };

        public bool IsAvailable
        {
            get
            {
                IMMDeviceEnumerator enumerator = null;
                IMMDevice device = null;
                try
                {
                    device = GetDefaultRenderDevice(out enumerator);
                    return device != null;
                }
                catch
                {
                    return false;
                }
                finally
                {
                    ReleaseCom(device);
                    ReleaseCom(enumerator);
                }
            }
        }

        public bool GetMute()
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioEndpointVolume volume = null;
            try
            {
                device = GetDefaultRenderDevice(out enumerator);
                if (device == null) return false;
                volume = ActivateEndpointVolume(device);
                if (volume == null) return false;

                bool muted;
                int hr = volume.GetMute(out muted);
                return hr == 0 && muted;
            }
            catch
            {
                return false;
            }
            finally
            {
                ReleaseCom(volume);
                ReleaseCom(device);
                ReleaseCom(enumerator);
            }
        }

        public void SetMute(bool muted)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioEndpointVolume volume = null;
            try
            {
                device = GetDefaultRenderDevice(out enumerator);
                if (device == null) return;
                volume = ActivateEndpointVolume(device);
                if (volume == null) return;

                Guid ctx = Guid.Empty;
                volume.SetMute(muted, ref ctx);
            }
            catch
            {
            }
            finally
            {
                ReleaseCom(volume);
                ReleaseCom(device);
                ReleaseCom(enumerator);
            }
        }

        public float GetVolume()
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioEndpointVolume volume = null;
            try
            {
                device = GetDefaultRenderDevice(out enumerator);
                if (device == null) return 0f;
                volume = ActivateEndpointVolume(device);
                if (volume == null) return 0f;

                float level;
                int hr = volume.GetMasterVolumeLevelScalar(out level);
                if (hr != 0) return 0f;
                if (level < 0f) return 0f;
                if (level > 1f) return 1f;
                return level;
            }
            catch
            {
                return 0f;
            }
            finally
            {
                ReleaseCom(volume);
                ReleaseCom(device);
                ReleaseCom(enumerator);
            }
        }

        public void SetVolume(float level)
        {
            if (level < 0f) level = 0f;
            if (level > 1f) level = 1f;

            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioEndpointVolume volume = null;
            try
            {
                device = GetDefaultRenderDevice(out enumerator);
                if (device == null) return;
                volume = ActivateEndpointVolume(device);
                if (volume == null) return;

                Guid ctx = Guid.Empty;
                volume.SetMasterVolumeLevelScalar(level, ref ctx);
            }
            catch
            {
            }
            finally
            {
                ReleaseCom(volume);
                ReleaseCom(device);
                ReleaseCom(enumerator);
            }
        }

        public AudioEndpointInfo GetDefaultEndpoint()
        {
            AudioEndpointInfo info = new AudioEndpointInfo();
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IPropertyStore props = null;
            try
            {
                device = GetDefaultRenderDevice(out enumerator);
                if (device == null)
                {
                    info.FriendlyName = "No active audio device";
                    return info;
                }

                string id;
                if (device.GetId(out id) == 0 && !string.IsNullOrEmpty(id))
                {
                    info.Id = id;
                }

                if (device.OpenPropertyStore(StgmRead, out props) == 0 && props != null)
                {
                    string friendly = ReadStringProperty(props, PKEY_Device_FriendlyName);
                    info.FriendlyName = !string.IsNullOrEmpty(friendly) ? friendly : "Default Playback Device";

                    uint formFactor;
                    if (ReadUIntProperty(props, PKEY_AudioEndpoint_FormFactor, out formFactor))
                    {
                        info.FormFactor = (int)formFactor;
                    }

                    string enumeratorName = ReadStringProperty(props, PKEY_Device_EnumeratorName);
                    info.IsHeadphonesOrBluetooth = DetermineIsHeadphones(info.FormFactor, info.FriendlyName, enumeratorName);
                }

                return info;
            }
            catch
            {
                info.FriendlyName = "Unavailable";
                return info;
            }
            finally
            {
                ReleaseCom(props);
                ReleaseCom(device);
                ReleaseCom(enumerator);
            }
        }

        private static bool DetermineIsHeadphones(int formFactor, string friendlyName, string enumeratorName)
        {
            if (formFactor == 3 || formFactor == 5)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(enumeratorName))
            {
                string upperEnum = enumeratorName.ToUpperInvariant();
                if (upperEnum.Contains("BTH") || upperEnum.Contains("BLUETOOTH"))
                {
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(friendlyName))
            {
                string lower = friendlyName.ToLowerInvariant();
                for (int i = 0; i < HeadphoneKeywords.Length; i++)
                {
                    if (lower.Contains(HeadphoneKeywords[i]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static IMMDevice GetDefaultRenderDevice(out IMMDeviceEnumerator enumerator)
        {
            enumerator = new MMDeviceEnumeratorComObject() as IMMDeviceEnumerator;
            if (enumerator == null) return null;

            IMMDevice device;
            int hr = enumerator.GetDefaultAudioEndpoint(ERender, EMultimedia, out device);
            if (hr != 0 || device == null)
            {
                hr = enumerator.GetDefaultAudioEndpoint(ERender, EConsole, out device);
                if (hr != 0) return null;
            }
            return device;
        }

        private static IAudioEndpointVolume ActivateEndpointVolume(IMMDevice device)
        {
            object obj;
            Guid iid = IID_IAudioEndpointVolume;
            int hr = device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out obj);
            if (hr != 0 || obj == null) return null;
            return obj as IAudioEndpointVolume;
        }

        private static string ReadStringProperty(IPropertyStore props, PROPERTYKEY key)
        {
            PROPVARIANT pv = new PROPVARIANT();
            try
            {
                int hr = props.GetValue(ref key, out pv);
                if (hr == 0 && pv.vt == 31 && pv.data1 != IntPtr.Zero)
                {
                    return Marshal.PtrToStringUni(pv.data1) ?? "";
                }
            }
            catch
            {
            }
            finally
            {
                PropVariantClear(ref pv);
            }
            return "";
        }

        private static bool ReadUIntProperty(IPropertyStore props, PROPERTYKEY key, out uint value)
        {
            value = 0;
            PROPVARIANT pv = new PROPVARIANT();
            try
            {
                int hr = props.GetValue(ref key, out pv);
                if (hr == 0 && (pv.vt == 19 || pv.vt == 23 || pv.vt == 3))
                {
                    value = (uint)(pv.data1.ToInt64() & 0xFFFFFFFFL);
                    return true;
                }
            }
            catch
            {
            }
            finally
            {
                PropVariantClear(ref pv);
            }
            return false;
        }

        private static void ReleaseCom(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                try
                {
                    Marshal.ReleaseComObject(obj);
                }
                catch
                {
                }
            }
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        [ComImport]
        [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject
        {
        }

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig]
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);

            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);

            [PreserveSig]
            int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);

            [PreserveSig]
            int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);

            [PreserveSig]
            int GetState(out int pdwState);
        }

        [ComImport]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig]
            int GetCount(out uint cProps);

            [PreserveSig]
            int GetAt(uint iProp, out PROPERTYKEY pkey);

            [PreserveSig]
            int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        }

        [ComImport]
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig]
            int RegisterControlChangeNotify(IntPtr pNotify);

            [PreserveSig]
            int UnregisterControlChangeNotify(IntPtr pNotify);

            [PreserveSig]
            int GetChannelCount(out uint pnChannelCount);

            [PreserveSig]
            int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);

            [PreserveSig]
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);

            [PreserveSig]
            int GetMasterVolumeLevel(out float pfLevelDB);

            [PreserveSig]
            int GetMasterVolumeLevelScalar(out float pfLevel);

            [PreserveSig]
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);

            [PreserveSig]
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);

            [PreserveSig]
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);

            [PreserveSig]
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);

            [PreserveSig]
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);

            [PreserveSig]
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPVARIANT
        {
            public ushort vt;
            public ushort wReserved1;
            public ushort wReserved2;
            public ushort wReserved3;
            public IntPtr data1;
            public IntPtr data2;
        }
    }
}
