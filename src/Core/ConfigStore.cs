using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace AutoMute.Core
{
    public class ConfigStore
    {
        private readonly string _configPath;

        public string ConfigPath
        {
            get { return _configPath; }
        }

        public ConfigStore()
            : this(GetDefaultConfigPath())
        {
        }

        public ConfigStore(string configPath)
        {
            if (string.IsNullOrEmpty(configPath))
            {
                throw new ArgumentException("Config path cannot be empty.", "configPath");
            }
            _configPath = configPath;
        }

        public static string GetDefaultConfigPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(appData) || !Path.IsPathRooted(appData))
            {
                appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            }
            if (string.IsNullOrWhiteSpace(appData) || !Path.IsPathRooted(appData))
            {
                appData = Path.GetTempPath();
            }
            return Path.Combine(Path.Combine(appData, "AutoMute"), "config.json");
        }

        public static AppConfig CreateDefaultConfig()
        {
            return new AppConfig();
        }

        public AppConfig Load()
        {
            try
            {
                if (!File.Exists(_configPath))
                {
                    return Normalize(CreateDefaultConfig());
                }

                byte[] bytes = File.ReadAllBytes(_configPath);
                if (bytes.Length == 0)
                {
                    return Normalize(CreateDefaultConfig());
                }

                int offset = 0;
                if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                {
                    offset = 3;
                }

                using (MemoryStream ms = new MemoryStream(bytes, offset, bytes.Length - offset))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
                    AppConfig loaded = serializer.ReadObject(ms) as AppConfig;
                    return Normalize(loaded ?? new AppConfig());
                }
            }
            catch
            {
                return Normalize(new AppConfig());
            }
        }

        public void Save(AppConfig config)
        {
            AppConfig normalized = Normalize(config ?? new AppConfig());
            string dir = Path.GetDirectoryName(_configPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmpPath = _configPath + ".tmp";
            using (MemoryStream ms = new MemoryStream())
            {
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, true, true, "  "))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
                    serializer.WriteObject(writer, normalized);
                    writer.Flush();
                }

                File.WriteAllBytes(tmpPath, ms.ToArray());
            }

            File.Copy(tmpPath, _configPath, true);
            try
            {
                File.Delete(tmpPath);
            }
            catch
            {
            }
        }

        public static AppConfig Normalize(AppConfig config)
        {
            if (config.Rules == null)
            {
                config.Rules = new List<MuteRule>();
            }
            config.Language = Loc.NormalizeLanguageSetting(config.Language);
            if (config.PollIntervalMs < 500)
            {
                config.PollIntervalMs = 500;
            }
            else if (config.PollIntervalMs > 60000)
            {
                config.PollIntervalMs = 60000;
            }

            for (int i = 0; i < config.Rules.Count; i++)
            {
                MuteRule r = config.Rules[i];
                if (r == null) continue;
                if (string.IsNullOrEmpty(r.Id))
                {
                    r.Id = Guid.NewGuid().ToString("N");
                }
                if (r.Name == null)
                {
                    r.Name = "";
                }
                if (r.TargetValue == null)
                {
                    r.TargetValue = "";
                }
                if (r.ScheduleDays == null)
                {
                    r.ScheduleDays = new int[] { 0, 1, 2, 3, 4, 5, 6 };
                }
                if (string.IsNullOrEmpty(r.ScheduleStart))
                {
                    r.ScheduleStart = "09:00";
                }
                if (string.IsNullOrEmpty(r.ScheduleEnd))
                {
                    r.ScheduleEnd = "17:00";
                }
                r.VolumeCapPercent = MuteRule.ClampPercent(r.VolumeCapPercent);

                // Migrate legacy v1.0 single-trigger rule fields into Criteria list
                if (r.Criteria == null || r.Criteria.Count == 0)
                {
                    r.Criteria = r.GetEffectiveCriteria();
                    r.ExceptWhenHeadphonesConnected = false;
                }
                else
                {
                    List<RuleCriterion> cleaned = new List<RuleCriterion>();
                    for (int j = 0; j < r.Criteria.Count; j++)
                    {
                        if (r.Criteria[j] != null)
                        {
                            cleaned.Add(r.Criteria[j]);
                        }
                    }
                    r.Criteria = cleaned.Count > 0 ? cleaned : r.GetEffectiveCriteria();
                }

                for (int j = 0; j < r.Criteria.Count; j++)
                {
                    NormalizeCriterion(r.Criteria[j]);
                }
            }

            return config;
        }

        private static void NormalizeCriterion(RuleCriterion c)
        {
            if (c == null) return;
            if (string.IsNullOrEmpty(c.Id))
            {
                c.Id = Guid.NewGuid().ToString("N");
            }
            if (c.TargetValue == null)
            {
                c.TargetValue = "";
            }
            if (c.ScheduleDays == null)
            {
                c.ScheduleDays = new int[] { 0, 1, 2, 3, 4, 5, 6 };
            }
            if (string.IsNullOrEmpty(c.ScheduleStart))
            {
                c.ScheduleStart = "09:00";
            }
            if (string.IsNullOrEmpty(c.ScheduleEnd))
            {
                c.ScheduleEnd = "17:00";
            }
            if (c.TriggerType == TriggerType.HeadphonesDisconnected)
            {
                c.Negate = false;
            }
        }
    }
}
