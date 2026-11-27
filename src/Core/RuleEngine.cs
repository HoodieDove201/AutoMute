using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AutoMute.Core
{
    public class RuleEngine
    {
        private readonly IAudioController _audio;

        private bool _isPausedIndefinitely;
        private bool _isPausedForToday;
        private DateTime? _pausedUntil;

        private bool _stateRuleActive;
        private bool _stateSavedWasMuted;
        private float _stateSavedVolume;
        private bool _stateShouldRestoreOnClear;
        private string _lastActiveSignature;

        private bool _hasPreviousAudioState;
        private bool _prevHeadphonesConnected;
        private string _prevAudioDeviceId;
        private bool _headphoneDisconnectTriggered;
        private bool _hpSavedWasMuted;
        private float _hpSavedVolume;
        private bool _hpShouldRestoreOnReconnect;

        private class EdgeRuleCandidate
        {
            public MuteRule Rule;
            public List<RuleCriterion> GateCriteria;

            public EdgeRuleCandidate(MuteRule rule, List<RuleCriterion> gateCriteria)
            {
                Rule = rule;
                GateCriteria = gateCriteria;
            }
        }

        public RuleEngine(IAudioController audio)
        {
            if (audio == null)
            {
                throw new ArgumentNullException("audio");
            }
            _audio = audio;
            _prevAudioDeviceId = "";
        }

        public bool IsPausedIndefinitely
        {
            get { return _isPausedIndefinitely; }
        }

        public bool IsPausedForToday
        {
            get { return _isPausedForToday; }
        }

        public DateTime? PausedUntil
        {
            get { return _pausedUntil; }
        }

        public void PauseFor(TimeSpan duration, DateTime now)
        {
            _isPausedIndefinitely = false;
            _isPausedForToday = false;
            _pausedUntil = now.Add(duration);
            RestoreActiveAudioOnPause();
        }

        public void PauseForToday(DateTime now)
        {
            _isPausedIndefinitely = false;
            _isPausedForToday = true;
            _pausedUntil = now.Date.AddDays(1);
            RestoreActiveAudioOnPause();
        }

        public void PauseIndefinitely()
        {
            _isPausedIndefinitely = true;
            _isPausedForToday = false;
            _pausedUntil = null;
            RestoreActiveAudioOnPause();
        }

        public void Resume()
        {
            _isPausedIndefinitely = false;
            _isPausedForToday = false;
            _pausedUntil = null;
        }

        public bool IsPaused(DateTime now)
        {
            if (_isPausedIndefinitely)
            {
                return true;
            }
            if (_pausedUntil.HasValue)
            {
                if (now < _pausedUntil.Value)
                {
                    return true;
                }
                _pausedUntil = null;
                _isPausedForToday = false;
            }
            return false;
        }

        public string GetPauseStatusText()
        {
            if (_isPausedIndefinitely)
            {
                return Loc.T("StatusPausedIndef");
            }
            if (_isPausedForToday)
            {
                return Loc.T("StatusPausedToday");
            }
            if (_pausedUntil.HasValue)
            {
                return Loc.F("StatusPausedUntil", _pausedUntil.Value);
            }
            return Loc.T("StatusPaused");
        }

        private void RestoreActiveAudioOnPause()
        {
            if (_stateRuleActive)
            {
                if (_audio.IsAvailable)
                {
                    _audio.SetVolume(_stateSavedVolume);
                    _audio.SetMute(_stateSavedWasMuted);
                }
                _stateRuleActive = false;
                _stateShouldRestoreOnClear = false;
                _lastActiveSignature = null;
            }
            else if (_headphoneDisconnectTriggered)
            {
                if (_audio.IsAvailable)
                {
                    _audio.SetVolume(_hpSavedVolume);
                    _audio.SetMute(_hpSavedWasMuted);
                }
                _headphoneDisconnectTriggered = false;
                _hpShouldRestoreOnReconnect = false;
            }
        }

        public EvaluationResult Evaluate(AppConfig config, SystemSnapshot snapshot)
        {
            EvaluationResult result = new EvaluationResult();
            if (config == null || snapshot == null)
            {
                return result;
            }

            AudioEndpointInfo endpoint = snapshot.AudioEndpoint ?? new AudioEndpointInfo();
            bool isHeadphones = endpoint.IsHeadphonesOrBluetooth;
            string currentDeviceId = endpoint.Id ?? "";

            if (IsPaused(snapshot.Now))
            {
                _prevHeadphonesConnected = isHeadphones;
                _prevAudioDeviceId = currentDeviceId;
                _hasPreviousAudioState = true;
                result.Status = EngineStatus.Paused;
                return result;
            }

            List<MuteRule> enabledRules = new List<MuteRule>();
            if (config.Rules != null)
            {
                for (int i = 0; i < config.Rules.Count; i++)
                {
                    MuteRule r = config.Rules[i];
                    if (r != null && r.Enabled)
                    {
                        enabledRules.Add(r);
                    }
                }
            }

            List<MuteRule> matchedStateRules = new List<MuteRule>();
            List<EdgeRuleCandidate> candidateEdgeRules = new List<EdgeRuleCandidate>();

            for (int i = 0; i < enabledRules.Count; i++)
            {
                MuteRule rule = enabledRules[i];
                List<RuleCriterion> criteria = rule.GetEffectiveCriteria();
                if (criteria.Count == 0)
                {
                    continue;
                }

                bool hasDisconnectEdge = false;
                List<RuleCriterion> stateCriteria = new List<RuleCriterion>();
                for (int j = 0; j < criteria.Count; j++)
                {
                    RuleCriterion c = criteria[j];
                    if (c.TriggerType == TriggerType.HeadphonesDisconnected)
                    {
                        hasDisconnectEdge = true;
                    }
                    else
                    {
                        stateCriteria.Add(c);
                    }
                }

                if (!hasDisconnectEdge)
                {
                    if (MatchesCriterionList(stateCriteria, rule.MatchMode, snapshot, isHeadphones))
                    {
                        matchedStateRules.Add(rule);
                    }
                }
                else if (rule.MatchMode == RuleMatchMode.All)
                {
                    candidateEdgeRules.Add(new EdgeRuleCandidate(rule, stateCriteria));
                }
                else
                {
                    if (stateCriteria.Count > 0 && MatchesCriterionList(stateCriteria, RuleMatchMode.Any, snapshot, isHeadphones))
                    {
                        matchedStateRules.Add(rule);
                    }
                    candidateEdgeRules.Add(new EdgeRuleCandidate(rule, new List<RuleCriterion>()));
                }
            }

            // 1. Evaluate state-based rules
            if (matchedStateRules.Count > 0)
            {
                bool shouldMute = false;
                int lowestCap = 100;
                bool anyAutoRestore = false;

                for (int i = 0; i < matchedStateRules.Count; i++)
                {
                    MuteRule r = matchedStateRules[i];
                    if (r.ActionType == RuleActionType.Mute)
                    {
                        shouldMute = true;
                    }
                    else
                    {
                        int cap = MuteRule.ClampPercent(r.VolumeCapPercent);
                        if (cap < lowestCap) lowestCap = cap;
                    }
                    if (r.AutoRestore)
                    {
                        anyAutoRestore = true;
                    }
                    result.ActiveRuleNames.Add(GetDisplayRuleName(r));
                }

                if (!_stateRuleActive && _audio.IsAvailable)
                {
                    _stateSavedWasMuted = _audio.GetMute();
                    _stateSavedVolume = _audio.GetVolume();
                }

                _stateRuleActive = true;
                _stateShouldRestoreOnClear = anyAutoRestore;

                if (_audio.IsAvailable)
                {
                    if (shouldMute)
                    {
                        if (!_audio.GetMute())
                        {
                            _audio.SetMute(true);
                        }
                    }
                    else
                    {
                        float capScalar = lowestCap / 100.0f;
                        float currentVol = _audio.GetVolume();
                        if (currentVol > capScalar + 0.005f)
                        {
                            _audio.SetVolume(capScalar);
                        }
                    }
                }

                result.Status = shouldMute ? EngineStatus.AutoMuted : EngineStatus.AutoCapped;

                string signature = BuildSignature(matchedStateRules, shouldMute, lowestCap);
                if (!string.Equals(signature, _lastActiveSignature, StringComparison.Ordinal))
                {
                    _lastActiveSignature = signature;
                    result.ShouldNotify = true;
                    string joinedNames = string.Join(", ", result.ActiveRuleNames.ToArray());
                    if (shouldMute)
                    {
                        result.NotificationTitle = Loc.T("NotifMutedTitle");
                        result.NotificationMessage = Loc.F("NotifRuleMatched", joinedNames);
                    }
                    else
                    {
                        result.NotificationTitle = Loc.F("NotifCappedTitle", lowestCap);
                        result.NotificationMessage = Loc.F("NotifRuleMatched", joinedNames);
                    }
                }
            }
            else if (_stateRuleActive)
            {
                bool restored = false;
                if (_stateShouldRestoreOnClear && _audio.IsAvailable)
                {
                    _audio.SetVolume(_stateSavedVolume);
                    _audio.SetMute(_stateSavedWasMuted);
                    restored = true;
                }

                _stateRuleActive = false;
                _stateShouldRestoreOnClear = false;
                _lastActiveSignature = null;

                if (restored)
                {
                    result.ShouldNotify = true;
                    result.NotificationTitle = Loc.T("NotifRestoredTitle");
                    result.NotificationMessage = Loc.T("NotifRestoredBody");
                }
            }

            // 2. Evaluate edge-triggered Headphones / Bluetooth Disconnected rules (including gated stacked criteria)
            if (candidateEdgeRules.Count > 0 && _hasPreviousAudioState)
            {
                bool deviceChanged = !string.Equals(_prevAudioDeviceId, currentDeviceId, StringComparison.OrdinalIgnoreCase);
                if (_prevHeadphonesConnected && !isHeadphones && deviceChanged)
                {
                    List<MuteRule> triggeredEdgeRules = new List<MuteRule>();
                    for (int i = 0; i < candidateEdgeRules.Count; i++)
                    {
                        EdgeRuleCandidate cand = candidateEdgeRules[i];
                        if (cand.GateCriteria.Count == 0 ||
                            MatchesCriterionList(cand.GateCriteria, RuleMatchMode.All, snapshot, isHeadphones))
                        {
                            triggeredEdgeRules.Add(cand.Rule);
                        }
                    }

                    if (triggeredEdgeRules.Count > 0)
                    {
                        bool hpMute = false;
                        int hpLowestCap = 100;
                        bool hpAutoRestore = false;
                        List<string> hpRuleNames = new List<string>();

                        for (int i = 0; i < triggeredEdgeRules.Count; i++)
                        {
                            MuteRule r = triggeredEdgeRules[i];
                            if (r.ActionType == RuleActionType.Mute)
                            {
                                hpMute = true;
                            }
                            else
                            {
                                int cap = MuteRule.ClampPercent(r.VolumeCapPercent);
                                if (cap < hpLowestCap) hpLowestCap = cap;
                            }
                            if (r.AutoRestore) hpAutoRestore = true;
                            hpRuleNames.Add(GetDisplayRuleName(r));
                        }

                        if (_audio.IsAvailable && !_stateRuleActive)
                        {
                            _hpSavedWasMuted = _audio.GetMute();
                            _hpSavedVolume = _audio.GetVolume();
                            _hpShouldRestoreOnReconnect = hpAutoRestore;
                            _headphoneDisconnectTriggered = true;

                            if (hpMute)
                            {
                                if (!_audio.GetMute())
                                {
                                    _audio.SetMute(true);
                                }
                            }
                            else
                            {
                                float capScalar = hpLowestCap / 100.0f;
                                if (_audio.GetVolume() > capScalar + 0.005f)
                                {
                                    _audio.SetVolume(capScalar);
                                }
                            }

                            if (!result.ShouldNotify)
                            {
                                result.ShouldNotify = true;
                                result.NotificationTitle = hpMute
                                    ? Loc.T("NotifSpkMutedTitle")
                                    : Loc.F("NotifSpkCappedTitle", hpLowestCap);
                                result.NotificationMessage = Loc.F("NotifHpDisconnected", string.Join(", ", hpRuleNames.ToArray()));
                            }
                            if (result.Status == EngineStatus.Monitoring)
                            {
                                result.Status = hpMute ? EngineStatus.AutoMuted : EngineStatus.AutoCapped;
                            }
                        }
                        else if (_audio.IsAvailable && _stateRuleActive && result.Status == EngineStatus.AutoCapped && hpMute)
                        {
                            if (!_audio.GetMute())
                            {
                                _audio.SetMute(true);
                            }
                            result.Status = EngineStatus.AutoMuted;
                        }
                    }
                }
                else if (!_prevHeadphonesConnected && isHeadphones && _headphoneDisconnectTriggered)
                {
                    if (_hpShouldRestoreOnReconnect && !_stateRuleActive && _audio.IsAvailable)
                    {
                        _audio.SetVolume(_hpSavedVolume);
                        _audio.SetMute(_hpSavedWasMuted);
                        if (!result.ShouldNotify)
                        {
                            result.ShouldNotify = true;
                            result.NotificationTitle = Loc.T("NotifRestoredTitle");
                            result.NotificationMessage = Loc.T("NotifHpRestoredBody");
                        }
                    }
                    _headphoneDisconnectTriggered = false;
                    _hpShouldRestoreOnReconnect = false;
                }
            }
            else if (candidateEdgeRules.Count == 0)
            {
                _headphoneDisconnectTriggered = false;
                _hpShouldRestoreOnReconnect = false;
            }

            _prevHeadphonesConnected = isHeadphones;
            _prevAudioDeviceId = currentDeviceId;
            _hasPreviousAudioState = true;

            return result;
        }

        public static bool MatchesCriterionList(List<RuleCriterion> criteria, RuleMatchMode mode, SystemSnapshot snapshot, bool isHeadphones)
        {
            if (criteria == null || criteria.Count == 0)
            {
                return false;
            }

            if (mode == RuleMatchMode.All)
            {
                for (int i = 0; i < criteria.Count; i++)
                {
                    if (!MatchesCriterion(criteria[i], snapshot, isHeadphones))
                    {
                        return false;
                    }
                }
                return true;
            }

            for (int i = 0; i < criteria.Count; i++)
            {
                if (MatchesCriterion(criteria[i], snapshot, isHeadphones))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool MatchesCriterion(RuleCriterion criterion, SystemSnapshot snapshot, bool isHeadphones)
        {
            if (criterion == null || snapshot == null)
            {
                return false;
            }

            bool matched = false;
            switch (criterion.TriggerType)
            {
                case TriggerType.WifiSsid:
                    matched = MatchesWifi(criterion.TargetValue, snapshot.WifiSsid);
                    break;
                case TriggerType.Schedule:
                    matched = MatchesSchedule(criterion.ScheduleDays, criterion.ScheduleStart, criterion.ScheduleEnd, snapshot.Now);
                    break;
                case TriggerType.RunningApp:
                    matched = MatchesRunningApp(criterion.TargetValue, snapshot.RunningProcesses);
                    break;
                case TriggerType.ExternalMonitor:
                    matched = snapshot.MonitorCount > 1;
                    break;
                case TriggerType.HeadphonesConnected:
                    matched = isHeadphones;
                    break;
                default:
                    matched = false;
                    break;
            }

            return criterion.Negate ? !matched : matched;
        }

        public static bool MatchesWifi(string targetSsids, string currentSsid)
        {
            if (string.IsNullOrWhiteSpace(targetSsids) || string.IsNullOrWhiteSpace(currentSsid))
            {
                return false;
            }

            string current = currentSsid.Trim();
            string[] tokens = SplitTargets(targetSsids);
            for (int i = 0; i < tokens.Length; i++)
            {
                if (string.Equals(tokens[i], current, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool MatchesRunningApp(string targetApps, HashSet<string> runningProcesses)
        {
            if (string.IsNullOrWhiteSpace(targetApps) || runningProcesses == null || runningProcesses.Count == 0)
            {
                return false;
            }

            string[] tokens = SplitTargets(targetApps);
            for (int i = 0; i < tokens.Length; i++)
            {
                string proc = tokens[i];
                if (proc.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    proc = proc.Substring(0, proc.Length - 4).Trim();
                }
                if (proc.Length > 0 && runningProcesses.Contains(proc))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool MatchesSchedule(int[] scheduleDays, string scheduleStart, string scheduleEnd, DateTime now)
        {
            if (scheduleDays == null || scheduleDays.Length == 0)
            {
                return false;
            }

            TimeSpan start;
            TimeSpan end;
            if (!TryParseTimeOfDay(scheduleStart, out start) || !TryParseTimeOfDay(scheduleEnd, out end))
            {
                return false;
            }

            HashSet<int> enabledDays = new HashSet<int>(scheduleDays);
            int today = (int)now.DayOfWeek;
            int yesterday = (today + 6) % 7;
            TimeSpan currentTime = now.TimeOfDay;

            if (start <= end)
            {
                return enabledDays.Contains(today) && currentTime >= start && currentTime <= end;
            }

            bool matchedTonight = enabledDays.Contains(today) && currentTime >= start;
            bool matchedFromYesterday = enabledDays.Contains(yesterday) && currentTime <= end;
            return matchedTonight || matchedFromYesterday;
        }

        private static bool TryParseTimeOfDay(string text, out TimeSpan result)
        {
            result = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            DateTime parsed;
            if (DateTime.TryParseExact(text.Trim(), new string[] { "H:mm", "HH:mm", "H:mm:ss", "HH:mm:ss" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                result = parsed.TimeOfDay;
                return true;
            }
            return TimeSpan.TryParse(text.Trim(), CultureInfo.InvariantCulture, out result);
        }

        private static string[] SplitTargets(string raw)
        {
            string[] parts = raw.Split(new char[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> cleaned = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (trimmed.Length > 0)
                {
                    cleaned.Add(trimmed);
                }
            }
            return cleaned.ToArray();
        }

        private static string GetDisplayRuleName(MuteRule rule)
        {
            if (!string.IsNullOrWhiteSpace(rule.Name))
            {
                return rule.Name.Trim();
            }
            return rule.GetTriggerSummary();
        }

        private static string BuildSignature(List<MuteRule> rules, bool shouldMute, int lowestCap)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(shouldMute ? "MUTE:" : string.Format("CAP({0}):", lowestCap));
            for (int i = 0; i < rules.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append(rules[i].Id);
            }
            return sb.ToString();
        }
    }
}
