using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace HakimiPet
{
    public class PetSettings
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public bool HasSavedPosition { get; set; }
        public double Scale { get; set; }
        public bool Topmost { get; set; }
        public bool ShowBubble { get; set; }
        public bool AllowPatrol { get; set; }
        public bool HideWhenOffline { get; set; }
        public bool ExitWithAntigravity { get; set; }
        public bool PauseOnFullscreen { get; set; }
        public bool PeekOnWork { get; set; }
        public bool PerchOnWindow { get; set; }
        public bool SoundEnabled { get; set; }
        public bool ShowAffectionAccessory { get; set; }
        public int WaterReminderMinutes { get; set; }
        public bool MusicBeatSync { get; set; }
        public bool DesktopAppSync { get; set; }
        public bool HardwareLoadAlert { get; set; }
        public bool ClipboardErrorRadar { get; set; }
        public bool LockPosition { get; set; }
        public bool SnapToScreenEdge { get; set; }
        public string ActiveSkin { get; set; }
        public bool WeatherEnabled { get; set; }
        public string WeatherCity { get; set; }
        public string LlmBaseUrl { get; set; }
        public string LlmModel { get; set; }
        public string LlmApiKey { get; set; }
        public string StatsDate { get; set; }
        public int TodayTasksDone { get; set; }
        public int TodayCodingOps { get; set; }
        public int TodayCommandOps { get; set; }
        public int TodayErrorsCaught { get; set; }
        public int TodayCompanionMinutes { get; set; }
        public string SavedMemo { get; set; }
        public int Affection { get; set; }
        public int TotalSnacksFed { get; set; }
        public string LastGreetingPeriod { get; set; }

        public PetSettings()
        {
            Left = -1;
            Top = -1;
            HasSavedPosition = false;
            Scale = 1.0;
            Topmost = true;
            ShowBubble = true;
            AllowPatrol = true;
            HideWhenOffline = false;
            ExitWithAntigravity = true;
            PauseOnFullscreen = true;
            PeekOnWork = true;
            PerchOnWindow = true;
            SoundEnabled = true;
            ShowAffectionAccessory = true;
            WaterReminderMinutes = 50;
            MusicBeatSync = true;
            DesktopAppSync = true;
            HardwareLoadAlert = true;
            ClipboardErrorRadar = false;
            LockPosition = false;
            SnapToScreenEdge = true;
            ActiveSkin = "";
            WeatherEnabled = false;
            WeatherCity = "";
            LlmBaseUrl = "https://api.deepseek.com/v1";
            LlmModel = "deepseek-chat";
            LlmApiKey = "";
            StatsDate = DateTime.Now.ToString("yyyy-MM-dd");
            TodayTasksDone = 0;
            TodayCodingOps = 0;
            TodayCommandOps = 0;
            TodayErrorsCaught = 0;
            TodayCompanionMinutes = 0;
            SavedMemo = "";
            Affection = 10;
            TotalSnacksFed = 0;
            LastGreetingPeriod = "";
        }

        private static string GetSettingsPath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(baseDir, "settings.json");
        }

        public static PetSettings Load()
        {
            try
            {
                string path = GetSettingsPath();
                if (!File.Exists(path)) return new PetSettings();
                string json = File.ReadAllText(path, Encoding.UTF8);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                PetSettings loaded = ser.Deserialize<PetSettings>(json);
                if (loaded == null) return new PetSettings();
                if (loaded.Scale < 0.6 || loaded.Scale > 1.6) loaded.Scale = 1.0;
                if (loaded.Affection < 0) loaded.Affection = 10;
                if (loaded.WaterReminderMinutes < 0 || loaded.WaterReminderMinutes > 240) loaded.WaterReminderMinutes = 50;
                if (loaded.ActiveSkin == null) loaded.ActiveSkin = "";
                if (loaded.WeatherCity == null) loaded.WeatherCity = "";
                if (string.IsNullOrEmpty(loaded.LlmBaseUrl)) loaded.LlmBaseUrl = "https://api.deepseek.com/v1";
                if (string.IsNullOrEmpty(loaded.LlmModel)) loaded.LlmModel = "deepseek-chat";
                if (loaded.LlmApiKey == null) loaded.LlmApiKey = "";
                loaded.EnsureTodayStats();
                return loaded;
            }
            catch
            {
                return new PetSettings();
            }
        }

        public void EnsureTodayStats()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (StatsDate != today)
            {
                StatsDate = today;
                TodayTasksDone = 0;
                TodayCodingOps = 0;
                TodayCommandOps = 0;
                TodayErrorsCaught = 0;
                TodayCompanionMinutes = 0;
            }
        }

        public void Save()
        {
            try
            {
                string path = GetSettingsPath();
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(this);
                File.WriteAllText(path, json, Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
