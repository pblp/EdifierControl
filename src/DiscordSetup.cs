using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace EdifierControl
{
    internal static class DiscordSetup
    {
        public static string SettingsPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "discord", "settings.json"); }
        }

        public static string ReadSubsystem()
        {
            string path = SettingsPath;
            if (!File.Exists(path)) return "";
            string json = File.ReadAllText(path, Encoding.UTF8);
            Match m = Regex.Match(json, "\"audioSubsystem\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : "";
        }

        public static string UseStandardAudio()
        {
            string path = SettingsPath;
            if (!File.Exists(path))
                return Loc.T("DiscordMissing");
            string json = File.ReadAllText(path, Encoding.UTF8);
            string current = ReadSubsystem();
            if (string.Equals(current, "standard", StringComparison.OrdinalIgnoreCase))
                return Loc.T("DiscordAlready");

            if (Regex.IsMatch(json, "\"audioSubsystem\"\\s*:\\s*\"[^\"]+\""))
                json = Regex.Replace(json, "\"audioSubsystem\"\\s*:\\s*\"[^\"]+\"", "\"audioSubsystem\": \"standard\"");
            else
                json = json.TrimEnd().TrimEnd('}') + ",\r\n  \"audioSubsystem\": \"standard\"\r\n}\r\n";

            File.WriteAllText(path, json, new UTF8Encoding(false));
            return Loc.T("DiscordWritten");
        }

        public static string RestartDiscord()
        {
            foreach (Process p in Process.GetProcessesByName("Discord"))
            {
                try { p.CloseMainWindow(); } catch { }
            }
            System.Threading.Thread.Sleep(1500);
            foreach (Process p in Process.GetProcessesByName("Discord"))
            {
                try { p.Kill(); } catch { }
            }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string update = Path.Combine(local, "Discord", "Update.exe");
            if (File.Exists(update))
            {
                Process.Start(update, "--processStart Discord.exe");
                return Loc.T("DiscordRestarted");
            }
            return Loc.T("DiscordUpdateMissing");
        }
    }
}
