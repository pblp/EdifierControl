using Microsoft.Win32;
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace EdifierControl
{
    internal static class AppLog
    {
        public const string Version = "1.0.0";
        static readonly object Sync = new object();
        static readonly Regex MacPattern = new Regex(@"\b(?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}\b", RegexOptions.Compiled);

        public static string DirectoryPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EdifierControl", "logs");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string CurrentFilePath
        {
            get { return Path.Combine(DirectoryPath, "edifiercontrol-" + DateTime.Now.ToString("yyyyMMdd") + ".log"); }
        }

        public static void StartSession()
        {
            CleanupOldFiles();
            Write("----");
            Write("EdifierControl " + Version);
            Write("Windows: " + WindowsVersion());
            Write("Language: " + Loc.Language);
            Write("Log file: " + CurrentFilePath);
        }

        public static void Write(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            string[] lines = Sanitize(text).Replace("\r\n", "\n").Split('\n');
            lock (Sync)
            {
                try
                {
                    using (var writer = new StreamWriter(CurrentFilePath, true, new UTF8Encoding(false)))
                    {
                        foreach (string line in lines)
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            writer.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line.TrimEnd());
                        }
                        writer.Flush();
                    }
                }
                catch
                {
                }
            }
        }

        public static void WriteException(string source, Exception ex)
        {
            if (ex == null)
            {
                Write(source);
                return;
            }
            Write(source + ": " + ex.GetType().Name + ": " + ex.Message);
            if (!string.IsNullOrEmpty(ex.StackTrace))
                Write(ex.StackTrace);
            if (ex.InnerException != null)
                WriteException(source + " inner", ex.InnerException);
        }

        public static string BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("EdifierControl " + Version);
            sb.AppendLine("Windows: " + WindowsVersion());
            sb.AppendLine("Language: " + Loc.Language);
            sb.AppendLine("Log file: " + CurrentFilePath);
            sb.AppendLine();
            try { sb.AppendLine(BluetoothHealth.Describe()); }
            catch (Exception ex) { sb.AppendLine(ex.Message); }
            sb.AppendLine();
            try { sb.AppendLine(AudioProfile.StatusLine()); }
            catch (Exception ex) { sb.AppendLine(ex.Message); }
            sb.AppendLine();
            sb.AppendLine(ReadTail(200));
            return Sanitize(sb.ToString());
        }

        static string WindowsVersion()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        string product = Convert.ToString(key.GetValue("ProductName"));
                        string display = Convert.ToString(key.GetValue("DisplayVersion"));
                        string build = Convert.ToString(key.GetValue("CurrentBuild"));
                        string ubr = Convert.ToString(key.GetValue("UBR"));
                        string text = product;
                        if (!string.IsNullOrEmpty(display)) text += " " + display;
                        if (!string.IsNullOrEmpty(build)) text += " build " + build;
                        if (!string.IsNullOrEmpty(ubr)) text += "." + ubr;
                        if (!string.IsNullOrWhiteSpace(text)) return text.Trim();
                    }
                }
            }
            catch
            {
            }
            return Environment.OSVersion.ToString();
        }

        public static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return MacPattern.Replace(text, MaskMac);
        }

        static string MaskMac(Match match)
        {
            string[] parts = match.Value.Split(':', '-');
            if (parts.Length != 6) return "**:**:**:**:**:**";
            return "**:**:**:**:" + parts[4].ToUpperInvariant() + ":" + parts[5].ToUpperInvariant();
        }

        static string ReadTail(int maxLines)
        {
            try
            {
                string path = CurrentFilePath;
                if (!File.Exists(path)) return "";
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                int start = Math.Max(0, lines.Length - maxLines);
                var sb = new StringBuilder();
                for (int i = start; i < lines.Length; i++)
                    sb.AppendLine(lines[i]);
                return sb.ToString().TrimEnd();
            }
            catch
            {
                return "";
            }
        }

        static void CleanupOldFiles()
        {
            try
            {
                DateTime limit = DateTime.Now.Date.AddDays(-7);
                foreach (string file in Directory.GetFiles(DirectoryPath, "edifiercontrol-*.log"))
                {
                    if (File.GetLastWriteTime(file) < limit)
                        File.Delete(file);
                }
            }
            catch
            {
            }
        }
    }
}
