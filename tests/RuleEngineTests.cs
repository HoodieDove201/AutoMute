using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AutoMute.Core;

namespace AutoMute.Tests
{
    internal class MockAudioController : IAudioController
    {
        public bool IsAvailable { get; set; }
        public bool Muted { get; set; }
        public float Volume { get; set; }
        public AudioEndpointInfo Endpoint { get; set; }
        public int SetMuteCalls { get; private set; }
        public int SetVolumeCalls { get; private set; }

        public MockAudioController()
        {
            IsAvailable = true;
            Muted = false;
            Volume = 0.65f;
            Endpoint = new AudioEndpointInfo
            {
                Id = "speakers-1",
                FriendlyName = "Realtek Speakers",
                FormFactor = 1,
                IsHeadphonesOrBluetooth = false
            };
        }

        public bool GetMute()
        {
            return Muted;
        }

        public void SetMute(bool muted)
        {
            Muted = muted;
            SetMuteCalls++;
        }

        public float GetVolume()
        {
            return Volume;
        }

        public void SetVolume(float level)
        {
            Volume = level;
            SetVolumeCalls++;
        }

        public AudioEndpointInfo GetDefaultEndpoint()
        {
            return Endpoint;
        }
    }

    internal static class RuleEngineTests
    {
        private delegate void TestAction();

        private static int Main()
        {
            Loc.SetLanguage("en");
            List<KeyValuePair<string, TestAction>> tests = new List<KeyValuePair<string, TestAction>>
            {
                new KeyValuePair<string, TestAction>("TestWifiMatchMutesAndAutoRestores", TestWifiMatchMutesAndAutoRestores),
                new KeyValuePair<string, TestAction>("TestWifiExceptionWhenHeadphonesConnected", TestWifiExceptionWhenHeadphonesConnected),
                new KeyValuePair<string, TestAction>("TestScheduleDaytimeAndOvernight", TestScheduleDaytimeAndOvernight),
                new KeyValuePair<string, TestAction>("TestRunningAppCaseInsensitiveAndExeStrip", TestRunningAppCaseInsensitiveAndExeStrip),
                new KeyValuePair<string, TestAction>("TestExternalMonitorTrigger", TestExternalMonitorTrigger),
                new KeyValuePair<string, TestAction>("TestHeadphonesDisconnectEdgeTriggerNoRefight", TestHeadphonesDisconnectEdgeTriggerNoRefight),
                new KeyValuePair<string, TestAction>("TestVolumeCapDoesNotRaiseLowerVolume", TestVolumeCapDoesNotRaiseLowerVolume),
                new KeyValuePair<string, TestAction>("TestPauseSnoozeSuppressesRulesAndResumes", TestPauseSnoozeSuppressesRulesAndResumes),
                new KeyValuePair<string, TestAction>("TestAutoRestoreDisabledKeepsMuted", TestAutoRestoreDisabledKeepsMuted),
                new KeyValuePair<string, TestAction>("TestConfigStoreJsonRoundTrip", TestConfigStoreJsonRoundTrip),
                new KeyValuePair<string, TestAction>("TestStackedAllCriteriaAndMode", TestStackedAllCriteriaAndMode),
                new KeyValuePair<string, TestAction>("TestStackedAnyCriteriaOrMode", TestStackedAnyCriteriaOrMode),
                new KeyValuePair<string, TestAction>("TestNegatedWifiCriterion", TestNegatedWifiCriterion),
                new KeyValuePair<string, TestAction>("TestStackedHeadphonesDisconnectGatedByWifi", TestStackedHeadphonesDisconnectGatedByWifi),
                new KeyValuePair<string, TestAction>("TestStackedMixedOrWithHeadphonesDisconnect", TestStackedMixedOrWithHeadphonesDisconnect),
                new KeyValuePair<string, TestAction>("TestLegacyV1ConfigAutoMigration", TestLegacyV1ConfigAutoMigration),
                new KeyValuePair<string, TestAction>("TestDefaultConfigStartsEmpty", TestDefaultConfigStartsEmpty),
                new KeyValuePair<string, TestAction>("TestNewMuteRuleStartsWithEmptyCriteria", TestNewMuteRuleStartsWithEmptyCriteria),
                new KeyValuePair<string, TestAction>("TestJapaneseAndEnglishLocalization", TestJapaneseAndEnglishLocalization),
                new KeyValuePair<string, TestAction>("TestConfigStoreLanguagePersistence", TestConfigStoreLanguagePersistence),
                new KeyValuePair<string, TestAction>("TestPauseRestoresPreviousVolumeAndMuteAndReappliesOnResume", TestPauseRestoresPreviousVolumeAndMuteAndReappliesOnResume),
                new KeyValuePair<string, TestAction>("TestPauseForTodayExpiresAtMidnight", TestPauseForTodayExpiresAtMidnight)
            };

            int passed = 0;
            for (int i = 0; i < tests.Count; i++)
            {
                KeyValuePair<string, TestAction> test = tests[i];
                try
                {
                    test.Value();
                    Console.WriteLine("[PASS] " + test.Key);
                    passed++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[FAIL] " + test.Key + ": " + ex.Message);
                }
            }

            Console.WriteLine(string.Format("Results: {0}/{1} passed.", passed, tests.Count));
            return passed == tests.Count ? 0 : 1;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }

        private static void AssertNear(float actual, float expected, string message)
        {
            if (Math.Abs(actual - expected) > 0.01f)
            {
                throw new Exception(string.Format("{0} (expected {1}, actual {2})", message, expected, actual));
            }
        }

        private static AudioEndpointInfo MakeSpeakers()
        {
            return new AudioEndpointInfo
            {
                Id = "spk-1",
                FriendlyName = "Speakers",
                FormFactor = 1,
                IsHeadphonesOrBluetooth = false
            };
        }

        private static AudioEndpointInfo MakeHeadphones()
        {
            return new AudioEndpointInfo
            {
                Id = "hp-1",
                FriendlyName = "WH-1000XM5 Headphones",
                FormFactor = 3,
                IsHeadphonesOrBluetooth = true
            };
        }

        private static void TestWifiMatchMutesAndAutoRestores()
        {
            MockAudioController audio = new MockAudioController();
            audio.Muted = false;
            audio.Volume = 0.65f;
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Campus Wi-Fi",
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "School-WiFi, Library-Guest",
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            });

            SystemSnapshot snap = new SystemSnapshot();
            snap.WifiSsid = "school-wifi";
            snap.AudioEndpoint = MakeSpeakers();

            EvaluationResult r1 = engine.Evaluate(cfg, snap);
            Assert(r1.Status == EngineStatus.AutoMuted, "Expected AutoMuted status");
            Assert(audio.Muted, "Expected PC to be muted on matching Wi-Fi");
            Assert(r1.ShouldNotify, "Expected notification on transition to muted");

            EvaluationResult r2 = engine.Evaluate(cfg, snap);
            Assert(!r2.ShouldNotify, "Should not notify repeatedly on steady state");

            snap.WifiSsid = "Home-5G";
            EvaluationResult r3 = engine.Evaluate(cfg, snap);
            Assert(r3.Status == EngineStatus.Monitoring, "Expected Monitoring status after leaving Wi-Fi");
            Assert(!audio.Muted, "Expected mute to be restored to false");
            AssertNear(audio.Volume, 0.65f, "Expected volume to restore to 65%");
        }

        private static void TestWifiExceptionWhenHeadphonesConnected()
        {
            MockAudioController audio = new MockAudioController();
            audio.Muted = false;
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Library Except Headphones",
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Library-WiFi",
                ExceptWhenHeadphonesConnected = true,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            });

            SystemSnapshot snap = new SystemSnapshot();
            snap.WifiSsid = "Library-WiFi";
            snap.AudioEndpoint = MakeHeadphones();

            EvaluationResult r1 = engine.Evaluate(cfg, snap);
            Assert(r1.Status == EngineStatus.Monitoring, "Should stay Monitoring when headphones connected");
            Assert(!audio.Muted, "Should NOT mute when headphones are connected");

            snap.AudioEndpoint = MakeSpeakers();
            EvaluationResult r2 = engine.Evaluate(cfg, snap);
            Assert(r2.Status == EngineStatus.AutoMuted, "Should mute once headphones are removed");
            Assert(audio.Muted, "Expected muted when switched to speakers");
        }

        private static void TestScheduleDaytimeAndOvernight()
        {
            MockAudioController audio = new MockAudioController();
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            MuteRule daytime = new MuteRule
            {
                Name = "Work Hours",
                TriggerType = TriggerType.Schedule,
                ScheduleDays = new int[] { (int)DayOfWeek.Monday, (int)DayOfWeek.Tuesday },
                ScheduleStart = "09:00",
                ScheduleEnd = "17:00",
                ActionType = RuleActionType.Mute
            };

            MuteRule overnight = new MuteRule
            {
                Name = "Night Quiet",
                TriggerType = TriggerType.Schedule,
                ScheduleDays = new int[] { (int)DayOfWeek.Friday },
                ScheduleStart = "23:00",
                ScheduleEnd = "07:00",
                ActionType = RuleActionType.Mute
            };

            cfg.Rules.Add(daytime);
            cfg.Rules.Add(overnight);

            SystemSnapshot snap = new SystemSnapshot { Now = new DateTime(2026, 11, 23, 10, 30, 0) };
            Assert(snap.Now.DayOfWeek == DayOfWeek.Monday, "Test date must be Monday");
            EvaluationResult rMon = engine.Evaluate(cfg, snap);
            Assert(rMon.Status == EngineStatus.AutoMuted && audio.Muted, "Expected Monday 10:30 muted");

            snap.Now = new DateTime(2026, 11, 25, 10, 30, 0);
            EvaluationResult rWed = engine.Evaluate(cfg, snap);
            Assert(rWed.Status == EngineStatus.Monitoring && !audio.Muted, "Expected Wednesday 10:30 unmuted");

            snap.Now = new DateTime(2026, 11, 27, 23, 30, 0);
            Assert(snap.Now.DayOfWeek == DayOfWeek.Friday, "Test date must be Friday");
            EvaluationResult rFriNight = engine.Evaluate(cfg, snap);
            Assert(rFriNight.Status == EngineStatus.AutoMuted && audio.Muted, "Expected Friday 23:30 muted");

            snap.Now = new DateTime(2026, 11, 28, 2, 15, 0);
            EvaluationResult rSatEarly = engine.Evaluate(cfg, snap);
            Assert(rSatEarly.Status == EngineStatus.AutoMuted && audio.Muted, "Expected Saturday 02:15 still muted from Friday window");

            snap.Now = new DateTime(2026, 11, 28, 7, 30, 0);
            EvaluationResult rSatMorning = engine.Evaluate(cfg, snap);
            Assert(rSatMorning.Status == EngineStatus.Monitoring && !audio.Muted, "Expected Saturday 07:30 restored");
        }

        private static void TestRunningAppCaseInsensitiveAndExeStrip()
        {
            MockAudioController audio = new MockAudioController();
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Presentation Mode",
                TriggerType = TriggerType.RunningApp,
                TargetValue = "POWERPNT.EXE, zoom",
                ActionType = RuleActionType.Mute
            });

            SystemSnapshot snap = new SystemSnapshot();
            snap.RunningProcesses.Add("powerpnt");

            EvaluationResult r1 = engine.Evaluate(cfg, snap);
            Assert(r1.Status == EngineStatus.AutoMuted && audio.Muted, "Expected match ignoring .exe suffix and case");

            snap.RunningProcesses.Clear();
            EvaluationResult r2 = engine.Evaluate(cfg, snap);
            Assert(r2.Status == EngineStatus.Monitoring && !audio.Muted, "Expected restore when app closes");
        }

        private static void TestExternalMonitorTrigger()
        {
            MockAudioController audio = new MockAudioController();
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Projector Mute",
                TriggerType = TriggerType.ExternalMonitor,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            });

            SystemSnapshot snap = new SystemSnapshot { MonitorCount = 1 };
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.Monitoring && !audio.Muted, "Single monitor should not mute");

            snap.MonitorCount = 2;
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.AutoMuted && audio.Muted, "Dual monitor should mute");

            snap.MonitorCount = 1;
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.Monitoring && !audio.Muted, "Removing external monitor should restore");
        }

        private static void TestHeadphonesDisconnectEdgeTriggerNoRefight()
        {
            MockAudioController audio = new MockAudioController();
            audio.Muted = false;
            audio.Volume = 0.50f;
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Unplug Safety",
                TriggerType = TriggerType.HeadphonesDisconnected,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            });

            SystemSnapshot snap = new SystemSnapshot();
            snap.AudioEndpoint = MakeHeadphones();
            engine.Evaluate(cfg, snap);
            Assert(!audio.Muted, "Initial poll with headphones should not mute");

            snap.AudioEndpoint = MakeSpeakers();
            EvaluationResult rDisconnect = engine.Evaluate(cfg, snap);
            Assert(audio.Muted, "Speakers should auto-mute on headphone unplug");
            Assert(rDisconnect.ShouldNotify, "Should notify on headphone unplug");

            audio.Muted = false;
            engine.Evaluate(cfg, snap);
            Assert(!audio.Muted, "Should NOT fight user after manual speaker unmute");

            snap.AudioEndpoint = MakeHeadphones();
            engine.Evaluate(cfg, snap);

            snap.AudioEndpoint = MakeSpeakers();
            engine.Evaluate(cfg, snap);
            Assert(audio.Muted, "Second unplug should mute again");
        }

        private static void TestVolumeCapDoesNotRaiseLowerVolume()
        {
            MockAudioController audio = new MockAudioController();
            audio.Volume = 0.70f;
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Cap 30%",
                TriggerType = TriggerType.ExternalMonitor,
                ActionType = RuleActionType.VolumeCap,
                VolumeCapPercent = 30
            });
            cfg.Rules.Add(new MuteRule
            {
                Name = "Cap 15%",
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Cafe",
                ActionType = RuleActionType.VolumeCap,
                VolumeCapPercent = 15
            });

            SystemSnapshot snap = new SystemSnapshot { MonitorCount = 2, WifiSsid = "Cafe" };
            EvaluationResult r1 = engine.Evaluate(cfg, snap);
            Assert(r1.Status == EngineStatus.AutoCapped, "Expected AutoCapped");
            AssertNear(audio.Volume, 0.15f, "Lowest cap (15%) must win");

            audio.Volume = 0.10f;
            int prevCalls = audio.SetVolumeCalls;
            engine.Evaluate(cfg, snap);
            Assert(audio.SetVolumeCalls == prevCalls, "VolumeCap must not raise volume above current 10%");
            AssertNear(audio.Volume, 0.10f, "Volume should remain 10%");

            cfg.Rules.Add(new MuteRule
            {
                Name = "Hard Mute",
                TriggerType = TriggerType.ExternalMonitor,
                ActionType = RuleActionType.Mute
            });
            EvaluationResult r2 = engine.Evaluate(cfg, snap);
            Assert(r2.Status == EngineStatus.AutoMuted && audio.Muted, "Mute must take priority over VolumeCap");
        }

        private static void TestPauseSnoozeSuppressesRulesAndResumes()
        {
            MockAudioController audio = new MockAudioController();
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Office Wi-Fi",
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Office",
                ActionType = RuleActionType.Mute
            });

            DateTime t0 = new DateTime(2026, 11, 27, 12, 0, 0);
            engine.PauseFor(TimeSpan.FromMinutes(15), t0);

            SystemSnapshot snap = new SystemSnapshot { WifiSsid = "Office", Now = t0.AddMinutes(5) };
            EvaluationResult rPaused = engine.Evaluate(cfg, snap);
            Assert(rPaused.Status == EngineStatus.Paused && !audio.Muted, "Rules must be suppressed during pause");

            snap.Now = t0.AddMinutes(16);
            EvaluationResult rResumed = engine.Evaluate(cfg, snap);
            Assert(rResumed.Status == EngineStatus.AutoMuted && audio.Muted, "Rules must resume once snooze expires");
        }

        private static void TestAutoRestoreDisabledKeepsMuted()
        {
            MockAudioController audio = new MockAudioController();
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Sticky Mute",
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Exam-Net",
                ActionType = RuleActionType.Mute,
                AutoRestore = false
            });

            SystemSnapshot snap = new SystemSnapshot { WifiSsid = "Exam-Net" };
            engine.Evaluate(cfg, snap);
            Assert(audio.Muted, "Expected muted");

            snap.WifiSsid = "Home";
            engine.Evaluate(cfg, snap);
            Assert(audio.Muted, "Expected to remain muted when AutoRestore is false");
        }

        private static void TestConfigStoreJsonRoundTrip()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "automute_test_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ConfigStore store = new ConfigStore(tempFile);
                AppConfig cfg = new AppConfig
                {
                    ShowNotifications = false,
                    StartMinimized = true,
                    PollIntervalMs = 3500
                };
                MuteRule rule = new MuteRule
                {
                    Name = "Test Stacked Rule",
                    Enabled = true,
                    MatchMode = RuleMatchMode.Any,
                    ActionType = RuleActionType.VolumeCap,
                    VolumeCapPercent = 12,
                    AutoRestore = false
                };
                rule.Criteria.Add(new RuleCriterion
                {
                    TriggerType = TriggerType.Schedule,
                    ScheduleDays = new int[] { 1, 3, 5 },
                    ScheduleStart = "22:30",
                    ScheduleEnd = "06:45",
                    Negate = false
                });
                rule.Criteria.Add(new RuleCriterion
                {
                    TriggerType = TriggerType.HeadphonesConnected,
                    Negate = true
                });
                cfg.Rules.Add(rule);

                store.Save(cfg);
                AppConfig reloaded = store.Load();

                Assert(!reloaded.ShowNotifications, "ShowNotifications mismatch");
                Assert(reloaded.StartMinimized, "StartMinimized mismatch");
                Assert(reloaded.PollIntervalMs == 3500, "PollIntervalMs mismatch");
                Assert(reloaded.Rules.Count == 1, "Rules count mismatch");
                MuteRule rr = reloaded.Rules[0];
                Assert(rr.Name == "Test Stacked Rule", "Rule name mismatch");
                Assert(rr.MatchMode == RuleMatchMode.Any, "MatchMode mismatch");
                Assert(rr.Criteria != null && rr.Criteria.Count == 2, "Criteria count mismatch");
                Assert(rr.Criteria[0].TriggerType == TriggerType.Schedule, "Criterion 0 type mismatch");
                Assert(rr.Criteria[0].ScheduleStart == "22:30" && rr.Criteria[0].ScheduleEnd == "06:45", "Criterion 0 schedule mismatch");
                Assert(rr.Criteria[1].TriggerType == TriggerType.HeadphonesConnected && rr.Criteria[1].Negate, "Criterion 1 NOT Headphones mismatch");
                Assert(rr.ActionType == RuleActionType.VolumeCap && rr.VolumeCapPercent == 12, "Action mismatch");
                Assert(!rr.AutoRestore, "AutoRestore mismatch");
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        private static void TestStackedAllCriteriaAndMode()
        {
            MockAudioController audio = new MockAudioController { Muted = false, Volume = 0.80f };
            RuleEngine engine = new RuleEngine(audio);

            MuteRule rule = new MuteRule
            {
                Name = "Campus Work Hours (No Headphones)",
                MatchMode = RuleMatchMode.All,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            };
            rule.Criteria.Add(new RuleCriterion
            {
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Campus"
            });
            rule.Criteria.Add(new RuleCriterion
            {
                TriggerType = TriggerType.Schedule,
                ScheduleDays = new int[] { (int)DayOfWeek.Friday },
                ScheduleStart = "09:00",
                ScheduleEnd = "17:00"
            });
            rule.Criteria.Add(new RuleCriterion
            {
                TriggerType = TriggerType.HeadphonesConnected,
                Negate = true
            });

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(rule);

            // Wrong Wi-Fi
            SystemSnapshot snap = new SystemSnapshot
            {
                WifiSsid = "Home",
                AudioEndpoint = MakeSpeakers(),
                Now = new DateTime(2026, 11, 27, 11, 0, 0)
            };
            Assert(!engine.Evaluate(cfg, snap).Status.Equals(EngineStatus.AutoMuted) && !audio.Muted, "Wrong Wi-Fi must not match ALL");

            // Right Wi-Fi, wrong time
            snap.WifiSsid = "Campus";
            snap.Now = new DateTime(2026, 11, 27, 19, 0, 0);
            Assert(!audio.Muted, "Outside schedule must not match ALL");

            // Right Wi-Fi + right time, but headphones connected (fails NOT Headphones)
            snap.Now = new DateTime(2026, 11, 27, 11, 0, 0);
            snap.AudioEndpoint = MakeHeadphones();
            Assert(!audio.Muted, "Headphones connected must suppress rule");

            // All 3 criteria met -> mutes!
            snap.AudioEndpoint = MakeSpeakers();
            EvaluationResult rMatch = engine.Evaluate(cfg, snap);
            Assert(rMatch.Status == EngineStatus.AutoMuted && audio.Muted, "All 3 stacked criteria satisfied -> must mute");

            // Plug headphones back in -> restores
            snap.AudioEndpoint = MakeHeadphones();
            EvaluationResult rRestore = engine.Evaluate(cfg, snap);
            Assert(rRestore.Status == EngineStatus.Monitoring && !audio.Muted, "Restored when headphones plugged back in");
            AssertNear(audio.Volume, 0.80f, "Volume restored to 80%");
        }

        private static void TestStackedAnyCriteriaOrMode()
        {
            MockAudioController audio = new MockAudioController { Muted = false };
            RuleEngine engine = new RuleEngine(audio);

            MuteRule rule = new MuteRule
            {
                Name = "Library or Projector",
                MatchMode = RuleMatchMode.Any,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            };
            rule.Criteria.Add(new RuleCriterion { TriggerType = TriggerType.WifiSsid, TargetValue = "Library" });
            rule.Criteria.Add(new RuleCriterion { TriggerType = TriggerType.ExternalMonitor });

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(rule);

            SystemSnapshot snap = new SystemSnapshot { WifiSsid = "Home", MonitorCount = 1 };
            Assert(!audio.Muted, "Neither condition matched");

            // Only Wi-Fi matches
            snap.WifiSsid = "Library";
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.AutoMuted && audio.Muted, "Expected match on Wi-Fi in ANY mode");

            // Reset
            snap.WifiSsid = "Home";
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.Monitoring && !audio.Muted, "Expected unmuted when neither matches");

            // Only External Monitor matches
            snap.MonitorCount = 2;
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.AutoMuted && audio.Muted, "Expected match on ExternalMonitor in ANY mode");

            snap.MonitorCount = 1;
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.Monitoring && !audio.Muted, "Expected unmuted when monitor disconnected");
        }

        private static void TestNegatedWifiCriterion()
        {
            MockAudioController audio = new MockAudioController { Muted = false };
            RuleEngine engine = new RuleEngine(audio);

            MuteRule rule = new MuteRule
            {
                Name = "Away From Home Without Headphones",
                MatchMode = RuleMatchMode.All,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            };
            rule.Criteria.Add(new RuleCriterion
            {
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Home-5G",
                Negate = true
            });
            rule.Criteria.Add(new RuleCriterion
            {
                TriggerType = TriggerType.HeadphonesConnected,
                Negate = true
            });

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(rule);

            SystemSnapshot snap = new SystemSnapshot { WifiSsid = "Home-5G", AudioEndpoint = MakeSpeakers() };
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.Monitoring && !audio.Muted, "At Home-5G -> NOT Home-5G is false");

            snap.WifiSsid = "Cafe-Free";
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.AutoMuted && audio.Muted, "Away from Home-5G on speakers -> must mute");

            snap.AudioEndpoint = MakeHeadphones();
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.Monitoring && !audio.Muted, "Away from Home-5G with headphones -> must unmute");
        }

        private static void TestStackedHeadphonesDisconnectGatedByWifi()
        {
            MockAudioController audio = new MockAudioController { Muted = false, Volume = 0.60f };
            RuleEngine engine = new RuleEngine(audio);

            MuteRule rule = new MuteRule
            {
                Name = "Unplug Mute Only on Campus",
                MatchMode = RuleMatchMode.All,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            };
            rule.Criteria.Add(new RuleCriterion { TriggerType = TriggerType.HeadphonesDisconnected });
            rule.Criteria.Add(new RuleCriterion { TriggerType = TriggerType.WifiSsid, TargetValue = "Campus" });

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(rule);

            // At Home with headphones -> unplug -> must NOT mute because gate Wi-Fi != Campus
            SystemSnapshot snap = new SystemSnapshot { WifiSsid = "Home", AudioEndpoint = MakeHeadphones() };
            engine.Evaluate(cfg, snap);
            snap.AudioEndpoint = MakeSpeakers();
            engine.Evaluate(cfg, snap);
            Assert(!audio.Muted, "Unplugging at Home must NOT trigger Campus-gated unplug rule");

            // Reconnect headphones and move to Campus
            snap.WifiSsid = "Campus";
            snap.AudioEndpoint = MakeHeadphones();
            engine.Evaluate(cfg, snap);
            Assert(!audio.Muted, "Headphones connected on Campus must not mute");

            // Unplug on Campus -> must mute ONCE!
            snap.AudioEndpoint = MakeSpeakers();
            EvaluationResult rTrigger = engine.Evaluate(cfg, snap);
            Assert(rTrigger.Status == EngineStatus.AutoMuted && audio.Muted, "Unplugging on Campus must mute speakers");

            // User manually unmutes speakers -> must not refight
            audio.Muted = false;
            engine.Evaluate(cfg, snap);
            Assert(!audio.Muted, "Must not fight manual unmute");
        }

        private static void TestStackedMixedOrWithHeadphonesDisconnect()
        {
            MockAudioController audio = new MockAudioController { Muted = false };
            RuleEngine engine = new RuleEngine(audio);

            MuteRule rule = new MuteRule
            {
                Name = "Projector OR Unplug",
                MatchMode = RuleMatchMode.Any,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            };
            rule.Criteria.Add(new RuleCriterion { TriggerType = TriggerType.ExternalMonitor });
            rule.Criteria.Add(new RuleCriterion { TriggerType = TriggerType.HeadphonesDisconnected });

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(rule);

            // Test unplug edge with MonitorCount == 1
            SystemSnapshot snap = new SystemSnapshot { MonitorCount = 1, AudioEndpoint = MakeHeadphones() };
            engine.Evaluate(cfg, snap);
            snap.AudioEndpoint = MakeSpeakers();
            engine.Evaluate(cfg, snap);
            Assert(audio.Muted, "Expected unplug in OR mode to mute speakers");

            // Manual unmute still respected
            audio.Muted = false;
            engine.Evaluate(cfg, snap);
            Assert(!audio.Muted, "Should not refight manual unmute in OR mode");

            // Plugging external monitor activates state part of OR rule and restores when unplugged
            snap.MonitorCount = 2;
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.AutoMuted && audio.Muted, "Expected monitor state match in OR mode");

            snap.MonitorCount = 1;
            Assert(engine.Evaluate(cfg, snap).Status == EngineStatus.Monitoring && !audio.Muted, "Expected restore when monitor disconnected");
        }

        private static void TestLegacyV1ConfigAutoMigration()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "automute_v1_mig_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                string legacyJson =
                    "{\n" +
                    "  \"PollIntervalMs\": 2000,\n" +
                    "  \"Rules\": [\n" +
                    "    {\n" +
                    "      \"ActionType\": 0,\n" +
                    "      \"AutoRestore\": true,\n" +
                    "      \"Enabled\": true,\n" +
                    "      \"ExceptWhenHeadphonesConnected\": true,\n" +
                    "      \"Id\": \"legacy1\",\n" +
                    "      \"Name\": \"Legacy Campus Rule\",\n" +
                    "      \"ScheduleDays\": [1,2,3,4,5],\n" +
                    "      \"ScheduleEnd\": \"17:00\",\n" +
                    "      \"ScheduleStart\": \"09:00\",\n" +
                    "      \"TargetValue\": \"Campus-WiFi\",\n" +
                    "      \"TriggerType\": 0,\n" +
                    "      \"VolumeCapPercent\": 15\n" +
                    "    }\n" +
                    "  ],\n" +
                    "  \"ShowNotifications\": true,\n" +
                    "  \"StartMinimized\": false\n" +
                    "}";
                File.WriteAllText(tempFile, legacyJson, Encoding.UTF8);

                ConfigStore store = new ConfigStore(tempFile);
                AppConfig migrated = store.Load();

                Assert(migrated.Rules.Count == 1, "Expected 1 migrated rule");
                MuteRule r = migrated.Rules[0];
                Assert(r.MatchMode == RuleMatchMode.All, "Expected MatchMode.All");
                Assert(!r.ExceptWhenHeadphonesConnected, "Legacy flag should be cleared after migration");
                Assert(r.Criteria != null && r.Criteria.Count == 2, "Expected 2 migrated criteria");
                Assert(r.Criteria[0].TriggerType == TriggerType.WifiSsid && r.Criteria[0].TargetValue == "Campus-WiFi", "Primary criterion mismatch");
                Assert(r.Criteria[1].TriggerType == TriggerType.HeadphonesConnected && r.Criteria[1].Negate, "Exception criterion mismatch");

                MockAudioController audio = new MockAudioController { Muted = false };
                RuleEngine engine = new RuleEngine(audio);
                SystemSnapshot snap = new SystemSnapshot { WifiSsid = "Campus-WiFi", AudioEndpoint = MakeHeadphones() };
                Assert(!audio.Muted, "Migrated rule should stay unmuted with headphones");

                snap.AudioEndpoint = MakeSpeakers();
                Assert(engine.Evaluate(migrated, snap).Status == EngineStatus.AutoMuted && audio.Muted, "Migrated rule should mute on speakers");
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        private static void TestDefaultConfigStartsEmpty()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "automute_default_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ConfigStore store = new ConfigStore(tempFile);
                AppConfig defaults = store.Load();

                Assert(defaults.Rules != null && defaults.Rules.Count == 0, "Expected 0 default rules when config file does not exist");
                Assert(defaults.ShowNotifications, "Expected ShowNotifications true by default");
                Assert(!defaults.StartMinimized, "Expected StartMinimized false by default");
                Assert(defaults.Language == "auto", "Expected Language 'auto' by default");
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        private static void TestNewMuteRuleStartsWithEmptyCriteria()
        {
            MuteRule fresh = new MuteRule();
            Assert(fresh.Criteria != null && fresh.Criteria.Count == 0, "New MuteRule should start with empty Criteria list");
        }

        private static void TestJapaneseAndEnglishLocalization()
        {
            try
            {
                Loc.SetLanguage("ja");
                Assert(Loc.IsJapanese, "Expected IsJapanese == true");
                Assert(Loc.GetUiFontName() == "Yu Gothic UI", "Expected Yu Gothic UI font for Japanese");

                MuteRule rule = new MuteRule
                {
                    Name = "学校ルール",
                    MatchMode = RuleMatchMode.All,
                    ActionType = RuleActionType.Mute
                };
                rule.Criteria.Add(new RuleCriterion
                {
                    TriggerType = TriggerType.Schedule,
                    ScheduleDays = new int[] { 1, 2, 3, 4, 5 },
                    ScheduleStart = "09:00",
                    ScheduleEnd = "17:00"
                });
                rule.Criteria.Add(new RuleCriterion
                {
                    TriggerType = TriggerType.HeadphonesConnected,
                    Negate = true
                });

                string summary = rule.GetTriggerSummary();
                Assert(summary.Contains("すべて一致: "), "Expected Japanese ALL prefix, got: " + summary);
                Assert(summary.Contains(" かつ "), "Expected Japanese AND operator, got: " + summary);
                Assert(summary.Contains("平日"), "Expected Japanese Weekdays label, got: " + summary);
                Assert(summary.Contains("ヘッドホン / Bluetooth 未接続 (除外)"), "Expected Japanese NOT Headphones summary, got: " + summary);
                Assert(rule.GetActionSummary() == "ミュート", "Expected Japanese Mute label");

                MockAudioController audio = new MockAudioController { Muted = false };
                RuleEngine engine = new RuleEngine(audio);
                AppConfig cfg = new AppConfig();
                cfg.Rules.Add(rule);

                SystemSnapshot snap = new SystemSnapshot
                {
                    AudioEndpoint = MakeSpeakers(),
                    Now = new DateTime(2026, 11, 27, 11, 0, 0)
                };
                EvaluationResult res = engine.Evaluate(cfg, snap);
                Assert(res.NotificationTitle == "PCを自動ミュートしました", "Expected Japanese notification title, got: " + res.NotificationTitle);

                Loc.SetLanguage("en");
                Assert(!Loc.IsJapanese, "Expected IsJapanese == false after switching back to English");
                Assert(rule.GetActionSummary() == "Mute", "Expected English Mute label");
                Assert(rule.GetTriggerSummary().Contains("ALL: "), "Expected English ALL prefix");
            }
            finally
            {
                Loc.SetLanguage("en");
            }
        }

        private static void TestConfigStoreLanguagePersistence()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "automute_lang_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ConfigStore store = new ConfigStore(tempFile);
                AppConfig cfg = new AppConfig();
                cfg.Language = "ja";
                store.Save(cfg);

                AppConfig reloaded = store.Load();
                Assert(reloaded.Language == "ja", "Expected saved Language 'ja'");

                reloaded.Language = "invalid_lang";
                store.Save(reloaded);
                AppConfig normalized = store.Load();
                Assert(normalized.Language == "auto", "Expected invalid language normalized to 'auto'");
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        private static void TestPauseRestoresPreviousVolumeAndMuteAndReappliesOnResume()
        {
            // 1. State Mute rule restores previous volume & unmute when paused
            MockAudioController audio = new MockAudioController { Muted = false, Volume = 0.65f };
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Office Wi-Fi",
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Office",
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            });

            DateTime t0 = new DateTime(2026, 11, 27, 10, 0, 0);
            SystemSnapshot snap = new SystemSnapshot { WifiSsid = "Office", AudioEndpoint = MakeSpeakers(), Now = t0 };
            EvaluationResult r1 = engine.Evaluate(cfg, snap);
            Assert(r1.Status == EngineStatus.AutoMuted && audio.Muted, "Expected muted when rule matches");

            engine.PauseFor(TimeSpan.FromMinutes(15), t0);
            Assert(!audio.Muted, "Pausing must immediately unmute PC");
            AssertNear(audio.Volume, 0.65f, "Pausing must restore previous 65% volume");

            snap.Now = t0.AddMinutes(5);
            EvaluationResult rPaused = engine.Evaluate(cfg, snap);
            Assert(rPaused.Status == EngineStatus.Paused && !audio.Muted, "Must remain unmuted during pause");

            // When pause expires while still on Office Wi-Fi, rule re-mutes
            snap.Now = t0.AddMinutes(16);
            EvaluationResult rExpired = engine.Evaluate(cfg, snap);
            Assert(rExpired.Status == EngineStatus.AutoMuted && audio.Muted, "Must re-mute once pause expires");

            // Leaving Wi-Fi restores again
            snap.WifiSsid = "Home";
            EvaluationResult rLeft = engine.Evaluate(cfg, snap);
            Assert(rLeft.Status == EngineStatus.Monitoring && !audio.Muted, "Must restore when leaving Wi-Fi");

            // 2. VolumeCap rule restores previous 80% volume on PauseIndefinitely
            audio.Volume = 0.80f;
            audio.Muted = false;
            AppConfig capCfg = new AppConfig();
            capCfg.Rules.Add(new MuteRule
            {
                Name = "Cap 15%",
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Cafe",
                ActionType = RuleActionType.VolumeCap,
                VolumeCapPercent = 15,
                AutoRestore = false
            });
            snap.WifiSsid = "Cafe";
            engine.Evaluate(capCfg, snap);
            AssertNear(audio.Volume, 0.15f, "Expected capped at 15%");

            engine.PauseIndefinitely();
            Assert(engine.GetPauseStatusText() == Loc.T("StatusPausedIndef"), "Expected indefinite pause status text");
            AssertNear(audio.Volume, 0.80f, "PauseIndefinitely must restore original 80% volume");
            engine.Resume();

            // 3. HeadphonesDisconnected edge trigger restores speakers on PauseFor
            audio.Volume = 0.55f;
            audio.Muted = false;
            AppConfig hpCfg = new AppConfig();
            hpCfg.Rules.Add(new MuteRule
            {
                Name = "Unplug Mute",
                TriggerType = TriggerType.HeadphonesDisconnected,
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            });
            snap.AudioEndpoint = MakeHeadphones();
            engine.Evaluate(hpCfg, snap);
            snap.AudioEndpoint = MakeSpeakers();
            engine.Evaluate(hpCfg, snap);
            Assert(audio.Muted, "Expected speakers muted on headphone disconnect");

            engine.PauseFor(TimeSpan.FromMinutes(15), snap.Now);
            Assert(!audio.Muted, "Pausing after headphone disconnect mute must restore speakers");
            AssertNear(audio.Volume, 0.55f, "Expected speakers volume restored to 55%");
        }

        private static void TestPauseForTodayExpiresAtMidnight()
        {
            MockAudioController audio = new MockAudioController { Muted = false, Volume = 0.72f };
            RuleEngine engine = new RuleEngine(audio);

            AppConfig cfg = new AppConfig();
            cfg.Rules.Add(new MuteRule
            {
                Name = "Campus",
                TriggerType = TriggerType.WifiSsid,
                TargetValue = "Campus",
                ActionType = RuleActionType.Mute,
                AutoRestore = true
            });

            DateTime afternoon = new DateTime(2026, 11, 27, 16, 23, 0);
            SystemSnapshot snap = new SystemSnapshot { WifiSsid = "Campus", Now = afternoon };
            engine.Evaluate(cfg, snap);
            Assert(audio.Muted, "Expected muted before PauseForToday");

            engine.PauseForToday(afternoon);
            Assert(engine.IsPausedForToday, "Expected IsPausedForToday == true");
            Assert(engine.GetPauseStatusText() == Loc.T("StatusPausedToday"), "Expected pause-for-today status text");
            Assert(engine.PausedUntil.HasValue && engine.PausedUntil.Value == new DateTime(2026, 11, 28, 0, 0, 0),
                "Expected PausedUntil == midnight next day");
            Assert(!audio.Muted, "PauseForToday must immediately restore unmute");
            AssertNear(audio.Volume, 0.72f, "PauseForToday must restore previous 72% volume");

            // Still paused at 23:59:59
            snap.Now = new DateTime(2026, 11, 27, 23, 59, 59);
            EvaluationResult rLate = engine.Evaluate(cfg, snap);
            Assert(rLate.Status == EngineStatus.Paused && !audio.Muted && engine.IsPausedForToday,
                "Expected still paused at 23:59:59");

            // Expires cleanly at 00:00:00 next day
            snap.Now = new DateTime(2026, 11, 28, 0, 0, 0);
            EvaluationResult rMidnight = engine.Evaluate(cfg, snap);
            Assert(!engine.IsPausedForToday, "IsPausedForToday must clear at midnight");
            Assert(rMidnight.Status == EngineStatus.AutoMuted && audio.Muted,
                "Expected monitoring to resume and re-mute at midnight");
        }
    }
}
