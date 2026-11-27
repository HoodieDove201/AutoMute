using System;
using System.Collections.Generic;
using System.Globalization;

namespace AutoMute.Core
{
    public static class Loc
    {
        private static string _currentSetting;
        private static bool _isJapanese;

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Ja = new Dictionary<string, string>(StringComparer.Ordinal);

        static Loc()
        {
            InitStrings();
            SetLanguage("auto");
        }

        public static string CurrentSetting
        {
            get { return _currentSetting; }
        }

        public static bool IsJapanese
        {
            get { return _isJapanese; }
        }

        public static string NormalizeLanguageSetting(string setting)
        {
            if (string.IsNullOrWhiteSpace(setting))
            {
                return "auto";
            }
            string lower = setting.Trim().ToLowerInvariant();
            if (lower == "ja" || lower == "jp")
            {
                return "ja";
            }
            if (lower == "en")
            {
                return "en";
            }
            return "auto";
        }

        public static void SetLanguage(string setting)
        {
            string norm = NormalizeLanguageSetting(setting);
            _currentSetting = norm;
            if (norm == "ja")
            {
                _isJapanese = true;
            }
            else if (norm == "en")
            {
                _isJapanese = false;
            }
            else
            {
                _isJapanese = string.Equals(
                    CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                    "ja",
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        public static string GetUiFontName()
        {
            return _isJapanese ? "Yu Gothic UI" : "Segoe UI";
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            Dictionary<string, string> dict = _isJapanese ? Ja : En;
            string val;
            if (dict.TryGetValue(key, out val))
            {
                return val;
            }
            if (En.TryGetValue(key, out val))
            {
                return val;
            }
            return key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }

        private static void Add(string key, string en, string ja)
        {
            En[key] = en;
            Ja[key] = ja;
        }

        private static void InitStrings()
        {
            // Models & summaries
            Add("NoneParen", "(none)", "(未指定)");
            Add("SumWifi", "Wi-Fi: {0}", "Wi-Fi: {0}");
            Add("SumHpConnected", "Headphones / Bluetooth connected", "ヘッドホン / Bluetooth 接続中");
            Add("SumHpConnectedNot", "NOT Headphones / Bluetooth connected", "ヘッドホン / Bluetooth 未接続 (除外)");
            Add("SumHpDisconnected", "Headphones / Bluetooth disconnected (on unplug)", "ヘッドホン / Bluetooth 切断時 (抜き取り時)");
            Add("SumSchedule", "Schedule: {0} - {1} ({2})", "スケジュール: {0} - {1} ({2})");
            Add("SumApp", "App: {0}", "アプリ実行中: {0}");
            Add("SumMonitor", "External monitor connected", "外部モニター接続中");
            Add("NotPrefix", "NOT ", "NOT ");
            Add("NoCriteria", "(No criteria)", "(条件なし)");
            Add("AllPrefix", "ALL: ", "すべて一致: ");
            Add("AnyPrefix", "ANY: ", "いずれか一致: ");
            Add("AndOp", " AND ", " かつ ");
            Add("OrOp", " OR ", " または ");
            Add("ActMute", "Mute", "ミュート");
            Add("ActCapFmt", "Cap at {0}%", "音量上限 {0}%");
            Add("DaysNone", "No days", "曜日未設定");
            Add("DaysEvery", "Every day", "毎日");
            Add("DaysWeekdays", "Weekdays", "平日");
            Add("DaysWeekends", "Weekends", "週末");
            Add("DaySun", "Sun", "日");
            Add("DayMon", "Mon", "月");
            Add("DayTue", "Tue", "火");
            Add("DayWed", "Wed", "水");
            Add("DayThu", "Thu", "木");
            Add("DayFri", "Fri", "金");
            Add("DaySat", "Sat", "土");

            // RuleEngine notifications
            Add("NotifMutedTitle", "PC Auto-Muted", "PCを自動ミュートしました");
            Add("NotifCappedTitle", "Volume Capped at {0}%", "音量を {0}% に制限しました");
            Add("NotifRuleMatched", "Rule matched: {0}", "一致したルール: {0}");
            Add("NotifRestoredTitle", "Audio Restored", "音量を復元しました");
            Add("NotifRestoredBody", "AutoMute conditions cleared; previous volume restored.", "条件が解除されたため、元の音量に戻しました。");
            Add("NotifSpkMutedTitle", "Speakers Auto-Muted", "スピーカーを自動ミュートしました");
            Add("NotifSpkCappedTitle", "Speakers Capped at {0}%", "スピーカー音量を {0}% に制限しました");
            Add("NotifHpDisconnected", "Headphones / Bluetooth disconnected ({0}).", "ヘッドホン / Bluetooth が切断されました ({0})。");
            Add("NotifHpRestoredBody", "Headphones reconnected; previous volume restored.", "ヘッドホンが再接続されたため、元の音量に戻しました。");

            // Tray menu & status
            Add("TrayOpenSettings", "Open AutoMute Settings", "AutoMute 設定を開く");
            Add("TrayStatusInit", "Status: Initializing...", "状態: 初期化中...");
            Add("TrayPause15", "Pause for 15 minutes", "15分間一時停止");
            Add("TrayPause60", "Pause for 1 hour", "1時間一時停止");
            Add("TrayPauseToday", "Pause for today", "今日は一時停止");
            Add("TrayPauseIndef", "Pause indefinitely", "無期限で一時停止");
            Add("TrayResume", "Resume monitoring", "監視を再開");
            Add("TrayExit", "Exit AutoMute", "AutoMute を終了");
            Add("TrayStatusPrefix", "Status: {0}", "状態: {0}");
            Add("TrayTooltipPrefix", "AutoMute - {0}", "AutoMute - {0}");
            Add("StatusPausedIndef", "Paused indefinitely", "無期限一時停止中");
            Add("StatusPausedToday", "Paused today (until 00:00)", "本日停止中 (00:00まで)");
            Add("StatusPausedUntil", "Paused until {0:HH:mm}", "{0:HH:mm} まで一時停止");
            Add("StatusPaused", "Paused", "一時停止中");
            Add("StatusAutoMutedWith", "Auto-Muted ({0})", "自動ミュート ({0})");
            Add("StatusAutoMuted", "Auto-Muted", "自動ミュート中");
            Add("StatusAutoCappedWith", "Volume Capped ({0})", "音量制限 ({0})");
            Add("StatusAutoCapped", "Volume Capped", "音量制限中");
            Add("StatusMonitoring", "Monitoring", "監視中");

            // MainForm
            Add("MainTitle", "AutoMute v1.0 - Smart Volume & Mute Rules", "AutoMute v1.0 - スマート音量・自動ミュートルール");
            Add("LiveStatusHeading", "Live System Status", "現在のシステム状態");
            Add("BtnPauseMenu", "Pause \u25BE", "一時停止 \u25BE");
            Add("BtnResume", "Resume", "再開");
            Add("BtnRefresh", "Refresh", "更新");
            Add("WifiDetecting", "Wi-Fi: Detecting...", "Wi-Fi: 検出中...");
            Add("AudioDetecting", "Audio Output: Detecting...", "オーディオ出力: 検出中...");
            Add("DisplaysDetecting", "Displays: Detecting...", "ディスプレイ: 検出中...");
            Add("RulesHeading", "Auto-Mute Rules (checked rules are active)", "自動ミュートルール (チェックしたルールが有効)");
            Add("ColRuleName", "Rule Name", "ルール名");
            Add("ColCriteria", "Criteria", "適用条件");
            Add("ColAction", "Action", "動作");
            Add("ColAutoRestore", "Auto-Restore", "自動復元");
            Add("BtnAddRule", "Add Rule...", "ルール追加...");
            Add("BtnEditRule", "Edit Rule...", "編集...");
            Add("BtnDeleteRule", "Delete Rule", "削除");
            Add("BtnEvaluateNow", "Evaluate Now", "今すぐ判定");
            Add("ChkStartWindows", "Start with Windows", "Windows 起動時に実行");
            Add("ChkShowNotifications", "Show tray notifications", "トレイ通知を表示");
            Add("ChkStartMinimized", "Start minimized to tray", "トレイに最小化して起動");
            Add("LblLanguage", "Language:", "言語:");
            Add("LangAuto", "Auto (Windows)", "自動 (Windows)");
            Add("LangEn", "English", "English");
            Add("LangJa", "日本語", "日本語");
            Add("UnnamedRule", "(Unnamed Rule)", "(名称未設定ルール)");
            Add("Yes", "Yes", "はい");
            Add("No", "No", "いいえ");
            Add("WifiLine", "Wi-Fi SSID: {0}", "Wi-Fi SSID: {0}");
            Add("NotConnected", "(Not connected)", "(未接続)");
            Add("DevHeadphones", "Headphones / Bluetooth", "ヘッドホン / Bluetooth");
            Add("DevSpeakers", "Speakers / Line", "スピーカー / ライン");
            Add("MutedTag", ", Muted", ", ミュート中");
            Add("Unavailable", "Unavailable", "利用不可");
            Add("AudioLine", "Audio Output: [{0}] {1} ({2})", "オーディオ出力: [{0}] {1} ({2})");
            Add("MonitorsLine", "Displays: {0} connected", "ディスプレイ: {0} 台接続中");
            Add("ConfirmDeleteMsg", "Delete rule \"{0}\"?", "ルール「{0}」を削除しますか？");
            Add("ConfirmDeleteTitle", "Confirm Delete", "削除の確認");

            // RuleEditorForm & CriterionEditorDialog & PickFromListDialog
            Add("RuleAddTitle", "Add AutoMute Rule", "AutoMute ルールの追加");
            Add("RuleEditTitle", "Edit AutoMute Rule", "AutoMute ルールの編集");
            Add("RuleNamePrompt", "Rule Name (optional - auto-generated if left blank):", "ルール名 (空欄の場合は条件から自動生成):");
            Add("CombineCriteria", "Combine Stacked Criteria:", "複数条件の判定方法:");
            Add("MatchAll", "Match ALL criteria (AND)", "すべての条件に一致 (AND)");
            Add("MatchAny", "Match ANY criterion (OR)", "いずれかの条件に一致 (OR)");
            Add("CriteriaStack", "Criteria Stack (add one or more conditions):", "条件リスト (1つ以上の条件を追加):");
            Add("BtnAddCriterion", "Add Criterion...", "条件を追加...");
            Add("BtnEdit", "Edit...", "編集...");
            Add("BtnRemove", "Remove", "削除");
            Add("BtnExceptHp", "+ Except Headphones", "+ ヘッドホン除外");
            Add("TriggersWhenPrefix", "Triggers when: {0}", "発動条件: {0}");
            Add("ActionGroupTitle", "Action When Triggered", "条件一致時の動作");
            Add("RadioFullMute", "Full Mute", "完全ミュート");
            Add("RadioCapVolume", "Cap volume at:", "音量上限:");
            Add("ChkAutoRestore", "Auto-restore previous volume when condition clears", "条件が解除されたら元の音量を自動で復元する");
            Add("BtnSaveRule", "Save Rule", "保存");
            Add("BtnCancel", "Cancel", "キャンセル");
            Add("BtnOk", "OK", "OK");
            Add("BtnSelect", "Select", "選択");
            Add("ValidationTitle", "Validation", "入力エラー");
            Add("ValNeedCriterion", "Please add at least one criterion to this rule.", "少なくとも1つの条件を追加してください。");
            Add("ValNeedTargets", "All Wi-Fi and Running App criteria must have a non-empty target value.", "Wi-Fi および実行中アプリの条件には対象名を入力してください。");
            Add("CritTitle", "Configure Criterion", "条件の設定");
            Add("CritTypeLabel", "Criterion Type:", "条件の種類:");
            Add("CritWifi", "Wi-Fi Network Connected (SSID)", "Wi-Fi ネットワーク接続時 (SSID)");
            Add("CritHpConn", "Headphones / Bluetooth Connected", "ヘッドホン / Bluetooth 接続中");
            Add("CritHpDisc", "Headphones / Bluetooth Disconnected (On Unplug)", "ヘッドホン / Bluetooth 切断時 (抜き取り時)");
            Add("CritSchedule", "Time / Schedule Window (Quiet Hours)", "時間帯・曜日スケジュール (おやすみ時間)");
            Add("CritApp", "Specific App Running", "指定アプリの実行中");
            Add("CritMonitor", "External Monitor / Projector Connected", "外部モニター / プロジェクター接続中");
            Add("ChkInvertNot", "Invert condition (NOT) - true when this condition does NOT hold", "条件を反転 (NOT) - この条件を満たさない場合に一致");
            Add("WifiTargetPrompt", "Wi-Fi Network Name (SSID) - separate multiple with commas:", "Wi-Fi ネットワーク名 (SSID) - カンマ区切りで複数指定可:");
            Add("BtnPickWifi", "Pick Current / Known Wi-Fi...", "接続中 / 保存済み Wi-Fi を選択...");
            Add("AppTargetPrompt", "Process name(s) without path (e.g., zoom, teams, powerpnt):", "プロセス名 (拡張子・パス不要 例: zoom, teams, powerpnt):");
            Add("BtnPickApp", "Pick Running App...", "実行中アプリから選択...");
            Add("LblStart", "Start:", "開始:");
            Add("LblEnd", "End:", "終了:");
            Add("ScheduleTip", "Overnight windows like 23:00 to 07:00 are supported automatically.", "23:00〜07:00 のような日付をまたぐ時間帯にも対応しています。");
            Add("InfoHpDisc", "One-shot event: triggers once when wired headphones or Bluetooth audio unplug and switch to speakers.\n\nStack with other criteria in ALL mode (e.g. Wi-Fi) to gate when unplug-muting applies.", "単発イベント: 有線ヘッドホンや Bluetooth オーディオが切断されてスピーカーに切り替わった瞬間に1回だけ発動します。\n\nALL モードで Wi-Fi 条件などと組み合わせると、特定の場所でのみ有効にできます。");
            Add("InfoHpConn", "True while wired headphones or Bluetooth audio are active.\n\nTip: Check 'Invert condition (NOT)' below to exclude headphones (mute only on speakers).", "有線ヘッドホンまたは Bluetooth オーディオが使用中のあいだ一致します。\n\nヒント: 下の「条件を反転 (NOT)」をオンにすると、ヘッドホン接続時を除外できます。");
            Add("InfoMonitor", "True whenever two or more displays are connected (for example, an external monitor, TV, or classroom projector).", "外部モニターやプロジェクターなど、2台以上のディスプレイが接続されているときに一致します。");
            Add("NoWifiFoundMsg", "No Wi-Fi networks or saved profiles were detected right now. You can still type the SSID manually.", "現在検出できる Wi-Fi または保存済みプロファイルがありません。SSID を直接入力できます。");
            Add("PickWifiTitle", "Pick Wi-Fi SSID", "Wi-Fi SSID の選択");
            Add("PickWifiPrompt", "Select a current or saved Wi-Fi network:", "接続中または保存済みの Wi-Fi を選択してください:");
            Add("PickAppTitle", "Pick Running App", "実行中アプリの選択");
            Add("PickAppPrompt", "Select a running application process:", "実行中のプロセスを選択してください:");
            Add("ValWifiEmpty", "Please enter or pick at least one Wi-Fi SSID.", "Wi-Fi SSID を1つ以上入力または選択してください。");
            Add("ValAppEmpty", "Please enter or pick at least one running process name.", "プロセス名を1つ以上入力または選択してください。");
            Add("ValDaysEmpty", "Please select at least one day of the week.", "少なくとも1つの曜日を選択してください。");
        }
    }
}
