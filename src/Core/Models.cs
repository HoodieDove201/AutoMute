using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace AutoMute.Core
{
    public enum TriggerType
    {
        WifiSsid = 0,
        HeadphonesDisconnected = 1,
        Schedule = 2,
        RunningApp = 3,
        ExternalMonitor = 4,
        HeadphonesConnected = 5
    }

    public enum RuleMatchMode
    {
        All = 0,
        Any = 1
    }

    public enum RuleActionType
    {
        Mute = 0,
        VolumeCap = 1
    }

    public enum EngineStatus
    {
        Monitoring = 0,
        AutoMuted = 1,
        AutoCapped = 2,
        Paused = 3
    }

    [DataContract]
    public class RuleCriterion
    {
        [DataMember]
        public string Id { get; set; }

        [DataMember]
        public TriggerType TriggerType { get; set; }

        [DataMember]
        public bool Negate { get; set; }

        [DataMember]
        public string TargetValue { get; set; }

        [DataMember]
        public int[] ScheduleDays { get; set; }

        [DataMember]
        public string ScheduleStart { get; set; }

        [DataMember]
        public string ScheduleEnd { get; set; }

        public RuleCriterion()
        {
            Id = Guid.NewGuid().ToString("N");
            TriggerType = TriggerType.WifiSsid;
            Negate = false;
            TargetValue = "";
            ScheduleDays = new int[] { 0, 1, 2, 3, 4, 5, 6 };
            ScheduleStart = "09:00";
            ScheduleEnd = "17:00";
        }

        public RuleCriterion Clone()
        {
            RuleCriterion copy = new RuleCriterion();
            copy.Id = Id;
            copy.TriggerType = TriggerType;
            copy.Negate = Negate;
            copy.TargetValue = TargetValue;
            copy.ScheduleDays = ScheduleDays != null ? (int[])ScheduleDays.Clone() : new int[0];
            copy.ScheduleStart = ScheduleStart;
            copy.ScheduleEnd = ScheduleEnd;
            return copy;
        }

        public string GetSummary()
        {
            if (TriggerType == TriggerType.HeadphonesConnected)
            {
                return Negate ? Loc.T("SumHpConnectedNot") : Loc.T("SumHpConnected");
            }

            string baseText;
            switch (TriggerType)
            {
                case TriggerType.WifiSsid:
                    baseText = Loc.F("SumWifi", string.IsNullOrEmpty(TargetValue) ? Loc.T("NoneParen") : TargetValue);
                    break;
                case TriggerType.HeadphonesDisconnected:
                    baseText = Loc.T("SumHpDisconnected");
                    break;
                case TriggerType.Schedule:
                    baseText = Loc.F("SumSchedule",
                        string.IsNullOrEmpty(ScheduleStart) ? "00:00" : ScheduleStart,
                        string.IsNullOrEmpty(ScheduleEnd) ? "23:59" : ScheduleEnd,
                        MuteRule.FormatDays(ScheduleDays));
                    break;
                case TriggerType.RunningApp:
                    baseText = Loc.F("SumApp", string.IsNullOrEmpty(TargetValue) ? Loc.T("NoneParen") : TargetValue);
                    break;
                case TriggerType.ExternalMonitor:
                    baseText = Loc.T("SumMonitor");
                    break;
                default:
                    baseText = TriggerType.ToString();
                    break;
            }

            if (Negate && TriggerType != TriggerType.HeadphonesDisconnected)
            {
                return Loc.T("NotPrefix") + baseText;
            }
            return baseText;
        }
    }

    [DataContract]
    public class MuteRule
    {
        [DataMember]
        public string Id { get; set; }

        [DataMember]
        public string Name { get; set; }

        [DataMember]
        public bool Enabled { get; set; }

        [DataMember]
        public RuleMatchMode MatchMode { get; set; }

        [DataMember]
        public List<RuleCriterion> Criteria { get; set; }

        // Legacy v1.0 properties retained for seamless backward deserialization
        [DataMember]
        public TriggerType TriggerType { get; set; }

        [DataMember]
        public string TargetValue { get; set; }

        [DataMember]
        public int[] ScheduleDays { get; set; }

        [DataMember]
        public string ScheduleStart { get; set; }

        [DataMember]
        public string ScheduleEnd { get; set; }

        [DataMember]
        public bool ExceptWhenHeadphonesConnected { get; set; }

        [DataMember]
        public RuleActionType ActionType { get; set; }

        [DataMember]
        public int VolumeCapPercent { get; set; }

        [DataMember]
        public bool AutoRestore { get; set; }

        public MuteRule()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "";
            Enabled = true;
            MatchMode = RuleMatchMode.All;
            Criteria = new List<RuleCriterion>();
            TriggerType = TriggerType.WifiSsid;
            TargetValue = "";
            ScheduleDays = new int[] { 0, 1, 2, 3, 4, 5, 6 };
            ScheduleStart = "09:00";
            ScheduleEnd = "17:00";
            ExceptWhenHeadphonesConnected = false;
            ActionType = RuleActionType.Mute;
            VolumeCapPercent = 15;
            AutoRestore = true;
        }

        public MuteRule Clone()
        {
            MuteRule copy = new MuteRule();
            copy.Id = Id;
            copy.Name = Name;
            copy.Enabled = Enabled;
            copy.MatchMode = MatchMode;
            copy.Criteria = new List<RuleCriterion>();

            List<RuleCriterion> sourceCriteria = GetEffectiveCriteria();
            for (int i = 0; i < sourceCriteria.Count; i++)
            {
                copy.Criteria.Add(sourceCriteria[i].Clone());
            }

            copy.TriggerType = TriggerType;
            copy.TargetValue = TargetValue;
            copy.ScheduleDays = ScheduleDays != null ? (int[])ScheduleDays.Clone() : new int[0];
            copy.ScheduleStart = ScheduleStart;
            copy.ScheduleEnd = ScheduleEnd;
            copy.ExceptWhenHeadphonesConnected = false;
            copy.ActionType = ActionType;
            copy.VolumeCapPercent = VolumeCapPercent;
            copy.AutoRestore = AutoRestore;
            return copy;
        }

        public List<RuleCriterion> GetEffectiveCriteria()
        {
            if (Criteria != null && Criteria.Count > 0)
            {
                List<RuleCriterion> valid = new List<RuleCriterion>();
                for (int i = 0; i < Criteria.Count; i++)
                {
                    if (Criteria[i] != null)
                    {
                        valid.Add(Criteria[i]);
                    }
                }
                if (valid.Count > 0)
                {
                    return valid;
                }
            }

            List<RuleCriterion> synthesized = new List<RuleCriterion>();
            RuleCriterion primary = new RuleCriterion();
            primary.TriggerType = TriggerType;
            primary.TargetValue = TargetValue ?? "";
            primary.ScheduleDays = ScheduleDays != null ? (int[])ScheduleDays.Clone() : new int[] { 0, 1, 2, 3, 4, 5, 6 };
            primary.ScheduleStart = string.IsNullOrEmpty(ScheduleStart) ? "09:00" : ScheduleStart;
            primary.ScheduleEnd = string.IsNullOrEmpty(ScheduleEnd) ? "17:00" : ScheduleEnd;
            synthesized.Add(primary);

            if (ExceptWhenHeadphonesConnected && TriggerType != TriggerType.HeadphonesDisconnected)
            {
                RuleCriterion exceptionCriterion = new RuleCriterion();
                exceptionCriterion.TriggerType = TriggerType.HeadphonesConnected;
                exceptionCriterion.Negate = true;
                synthesized.Add(exceptionCriterion);
            }

            return synthesized;
        }

        public string GetTriggerSummary()
        {
            List<RuleCriterion> list = GetEffectiveCriteria();
            if (list.Count == 0)
            {
                return Loc.T("NoCriteria");
            }
            if (list.Count == 1)
            {
                return list[0].GetSummary();
            }

            string[] parts = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                parts[i] = list[i].GetSummary();
            }

            string prefix = MatchMode == RuleMatchMode.All ? Loc.T("AllPrefix") : Loc.T("AnyPrefix");
            string op = MatchMode == RuleMatchMode.All ? Loc.T("AndOp") : Loc.T("OrOp");
            return prefix + string.Join(op, parts);
        }

        public string GetActionSummary()
        {
            if (ActionType == RuleActionType.Mute)
            {
                return Loc.T("ActMute");
            }
            return Loc.F("ActCapFmt", ClampPercent(VolumeCapPercent));
        }

        public static int ClampPercent(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }

        public static string FormatDays(int[] days)
        {
            if (days == null || days.Length == 0) return Loc.T("DaysNone");
            if (days.Length == 7) return Loc.T("DaysEvery");

            HashSet<int> set = new HashSet<int>(days);
            if (set.Count == 5 &&
                set.Contains(1) && set.Contains(2) && set.Contains(3) &&
                set.Contains(4) && set.Contains(5))
            {
                return Loc.T("DaysWeekdays");
            }
            if (set.Count == 2 && set.Contains(0) && set.Contains(6))
            {
                return Loc.T("DaysWeekends");
            }

            string[] dayKeys = new string[] { "DaySun", "DayMon", "DayTue", "DayWed", "DayThu", "DayFri", "DaySat" };
            List<string> parts = new List<string>();
            for (int i = 0; i < 7; i++)
            {
                if (set.Contains(i))
                {
                    parts.Add(Loc.T(dayKeys[i]));
                }
            }
            return string.Join(", ", parts.ToArray());
        }
    }

    [DataContract]
    public class AppConfig
    {
        [DataMember]
        public List<MuteRule> Rules { get; set; }

        [DataMember]
        public bool ShowNotifications { get; set; }

        [DataMember]
        public bool StartMinimized { get; set; }

        [DataMember]
        public int PollIntervalMs { get; set; }

        [DataMember]
        public string Language { get; set; }

        public AppConfig()
        {
            Rules = new List<MuteRule>();
            ShowNotifications = true;
            StartMinimized = false;
            PollIntervalMs = 2000;
            Language = "auto";
        }
    }

    public class AudioEndpointInfo
    {
        public string Id { get; set; }
        public string FriendlyName { get; set; }
        public int FormFactor { get; set; }
        public bool IsHeadphonesOrBluetooth { get; set; }

        public AudioEndpointInfo()
        {
            Id = "";
            FriendlyName = "Unavailable";
            FormFactor = -1;
            IsHeadphonesOrBluetooth = false;
        }
    }

    public class SystemSnapshot
    {
        public string WifiSsid { get; set; }
        public AudioEndpointInfo AudioEndpoint { get; set; }
        public HashSet<string> RunningProcesses { get; set; }
        public int MonitorCount { get; set; }
        public DateTime Now { get; set; }

        public SystemSnapshot()
        {
            WifiSsid = "";
            AudioEndpoint = new AudioEndpointInfo();
            RunningProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MonitorCount = 1;
            Now = DateTime.Now;
        }
    }

    public class EvaluationResult
    {
        public EngineStatus Status { get; set; }
        public List<string> ActiveRuleNames { get; set; }
        public string NotificationTitle { get; set; }
        public string NotificationMessage { get; set; }
        public bool ShouldNotify { get; set; }

        public EvaluationResult()
        {
            Status = EngineStatus.Monitoring;
            ActiveRuleNames = new List<string>();
            NotificationTitle = "";
            NotificationMessage = "";
            ShouldNotify = false;
        }
    }
}
