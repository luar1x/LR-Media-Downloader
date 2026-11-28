using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace LRMediaDownloader
{
    public class SettingsData
    {
        public string downloadDir = "";
        public bool subfolders = false;
        public bool playlistFolder = true;
        public string filenameTemplate = "title";
        public string customTemplate = "";
        public int maxConcurrent = 2;

        public bool compatMode = true;
        public bool embedThumbnail = true;
        public bool embedMetadata = true;
        public bool embedChapters = true;
        public bool sponsorBlock = false;

        public string cookiesBrowser = "";
        public string proxy = "";
        public string rateLimit = "";

        public string updateChannel = "stable";
        public bool autoUpdate = true;
        public long lastUpdateCheck = 0;

        public bool clipboardWatch = true;
        public bool notifications = true;
        public bool autoResume = true;
        public bool startWithWindows = false;
    }

    static class Settings
    {
        public static SettingsData D = new SettingsData();
        static readonly object L = new object();
        static string FilePath { get { return Path.Combine(Program.DataDir, "settings.json"); } }

        public static void Load()
        {
            try { if (File.Exists(FilePath)) D = Json.Read<SettingsData>(File.ReadAllText(FilePath, Encoding.UTF8)) ?? new SettingsData(); }
            catch (Exception ex) { Log.Write("Settings: " + ex.Message); D = new SettingsData(); }
            if (string.IsNullOrWhiteSpace(D.downloadDir)) D.downloadDir = DefaultDir();
            D.maxConcurrent = Math.Max(1, Math.Min(5, D.maxConcurrent));
        }

        public static void Save()
        {
            lock (L)
            {
                try { File.WriteAllText(FilePath, Json.Write(D), Encoding.UTF8); } catch (Exception ex) { Log.Write("Settings save: " + ex.Message); }
            }
            ApplyAutostart();
        }

        public static void ApplyAutostart()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (k == null) return;
                    if (D.startWithWindows) k.SetValue(Program.AppId, "\"" + Program.ExePath + "\" --background");
                    else if (k.GetValue(Program.AppId) != null) k.DeleteValue(Program.AppId, false);
                }
            }
            catch { }
        }

        public static string DefaultDir()
        {
            string dl = null;
            try
            {
                IntPtr p;
                var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
                if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out p) == 0)
                {
                    dl = Marshal.PtrToStringUni(p);
                    Marshal.FreeCoTaskMem(p);
                }
            }
            catch { }
            if (string.IsNullOrEmpty(dl)) dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            return Path.Combine(dl, Program.Name);
        }

        [DllImport("shell32")]
        static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
    }
}
