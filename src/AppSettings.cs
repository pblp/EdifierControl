using System;
using System.IO;
using System.Text;

namespace EdifierControl
{
    internal sealed class AppSettings
    {
        public string Mac = "";
        public string Profile = "games";
        public bool AutoConnect = true;
        public bool LockAudio = true;
        public bool StartWithWindows = false;
        public bool MinimizeToTray = true;
        public string Language = Loc.English;

        public static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EdifierControl");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "settings.ini");
            }
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            string path = FilePath;
            if (!File.Exists(path))
            {
                Loc.SetLanguage(s.Language);
                return s;
            }
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();
                if (key == "Mac") s.Mac = value;
                else if (key == "Profile") s.Profile = value;
                else if (key == "AutoConnect") s.AutoConnect = value == "1";
                else if (key == "LockAudio") s.LockAudio = value == "1";
                else if (key == "StartWithWindows") s.StartWithWindows = value == "1";
                else if (key == "MinimizeToTray") s.MinimizeToTray = value == "1";
                else if (key == "Language") s.Language = Loc.Normalize(value);
            }
            Loc.SetLanguage(s.Language);
            return s;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Mac=" + Mac);
            sb.AppendLine("Profile=" + Profile);
            sb.AppendLine("AutoConnect=" + (AutoConnect ? "1" : "0"));
            sb.AppendLine("LockAudio=" + (LockAudio ? "1" : "0"));
            sb.AppendLine("StartWithWindows=" + (StartWithWindows ? "1" : "0"));
            sb.AppendLine("MinimizeToTray=" + (MinimizeToTray ? "1" : "0"));
            sb.AppendLine("Language=" + Loc.Normalize(Language));
            File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
        }
    }
}
