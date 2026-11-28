using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace LRMediaDownloader
{
    static class Tools
    {
        const string RepoStable = "yt-dlp/yt-dlp";
        const string RepoNightly = "yt-dlp/yt-dlp-nightly-builds";
        const string UrlFfmpeg = "https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl-shared.zip";
        const string UrlDeno = "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip";

        public static string Dir, FfmpegDir, YtDlpDir;
        public static string YtDlp, Ffmpeg, Deno;
        public static string YtDlpVersion = "", FfmpegVersion = "", DenoVersion = "";
        public static bool YtDlpOwned;

        static readonly object L = new object();
        public static volatile bool Busy;
        public static volatile bool Updating;
        public static string Step = "", Error = "", UpdateMsg = "";
        public static long Done, Total;

        public static bool Ready { get { return YtDlp != null && Ffmpeg != null; } }
        public static bool Unpacked { get { return YtDlp != null && YtDlp.StartsWith(YtDlpDir + "\\", StringComparison.OrdinalIgnoreCase); } }
        public static bool Legacy { get { return YtDlpOwned && !Unpacked; } }

        public static void Init()
        {
            Dir = Path.Combine(Program.LocalDir, "tools");
            FfmpegDir = Path.Combine(Dir, "ffmpeg");
            YtDlpDir = Path.Combine(Dir, "yt-dlp");
            Directory.CreateDirectory(FfmpegDir);
            Locate();
        }

        static string OnPath(string exe)
        {
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    var t = d.Trim().Trim('"');
                    if (t.Length == 0) continue;
                    var f = Path.Combine(t, exe);
                    if (File.Exists(f)) return f;
                }
                catch { }
            }
            return null;
        }

        static string First(params string[] paths)
        {
            foreach (var p in paths) if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
            return null;
        }

        static string Installed()
        {
            try
            {
                var cur = Path.Combine(YtDlpDir, "current.txt");
                if (!File.Exists(cur)) return null;
                var name = File.ReadAllText(cur).Trim();
                var exe = Path.Combine(YtDlpDir, name, "yt-dlp.exe");
                return name.Length > 0 && File.Exists(exe) ? exe : null;
            }
            catch { return null; }
        }

        public static void Locate()
        {
            var exeDir = Path.GetDirectoryName(Program.ExePath);
            YtDlp = First(Installed(), Path.Combine(Dir, "yt-dlp.exe"), Path.Combine(exeDir, "yt-dlp.exe")) ?? OnPath("yt-dlp.exe");
            YtDlpOwned = YtDlp != null && YtDlp.StartsWith(Dir + "\\", StringComparison.OrdinalIgnoreCase);
            Ffmpeg = First(Path.Combine(FfmpegDir, "ffmpeg.exe"), Path.Combine(exeDir, "ffmpeg.exe")) ?? OnPath("ffmpeg.exe");
            Deno = First(Path.Combine(Dir, "deno.exe"), Path.Combine(exeDir, "deno.exe")) ?? OnPath("deno.exe");
        }

        static string CacheFile { get { return Path.Combine(Dir, "versions.txt"); } }

        public static void ReadVersions()
        {
            var old = new Dictionary<string, string>();
            try
            {
                if (File.Exists(CacheFile))
                    foreach (var line in File.ReadAllLines(CacheFile, Encoding.UTF8))
                    {
                        int t = line.LastIndexOf('\t');
                        if (t > 0) old[line.Substring(0, t)] = line.Substring(t + 1);
                    }
            }
            catch { }
            var now = new Dictionary<string, string>();
            string yv = null;
            if (Unpacked)
                try { var f = Path.Combine(Path.GetDirectoryName(YtDlp), ".version"); if (File.Exists(f)) yv = File.ReadAllText(f).Trim(); } catch { }
            YtDlpVersion = yv ?? Version(YtDlp, new[] { "--version" }, so => so.Trim(), old, now);
            FfmpegVersion = Version(Ffmpeg, new[] { "-hide_banner", "-version" }, ParseFfmpeg, old, now);
            DenoVersion = Version(Deno, new[] { "--version" }, so => { var p = so.Split('\n')[0].Split(' '); return p.Length > 1 ? p[1].Trim() : ""; }, old, now);
            if (now.Count != old.Count || now.Any(kv => { string v; return !old.TryGetValue(kv.Key, out v) || v != kv.Value; }))
                try { File.WriteAllLines(CacheFile, now.Select(kv => kv.Key + "\t" + kv.Value), Encoding.UTF8); } catch { }
        }

        static string Version(string exe, string[] args, Func<string, string> parse, Dictionary<string, string> old, Dictionary<string, string> now)
        {
            if (exe == null) return "";
            string key, v;
            try { var fi = new FileInfo(exe); key = exe + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks; }
            catch { return ""; }
            if (!old.TryGetValue(key, out v))
            {
                v = "";
                try
                {
                    string so, se;
                    if (Proc.Run(exe, args, 60000, out so, out se) == 0) v = parse(so);
                }
                catch (Exception ex) { Log.Write("Version " + Path.GetFileName(exe) + ": " + ex.Message); }
            }
            if (v.Length > 0) now[key] = v;
            return v;
        }

        static string ParseFfmpeg(string so)
        {
            var parts = so.Split('\n')[0].Split(' ');
            var v = parts.Length > 2 ? parts[2].Trim() : "";
            var m = Regex.Match(v, @"^(N-\d+)-g[0-9a-f]+-(\d{4})(\d{2})(\d{2})");
            if (m.Success) return m.Groups[1].Value + " (" + m.Groups[2].Value + "-" + m.Groups[3].Value + "-" + m.Groups[4].Value + ")";
            return v.Length > 32 ? v.Substring(0, 32) : v;
        }

        public static object Status()
        {
            return new Dictionary<string, object>
            {
                { "ready", Ready },
                { "busy", Busy },
                { "updating", Updating },
                { "step", Step },
                { "error", Error },
                { "done", Done },
                { "total", Total },
                { "updateMsg", Updating && Total > 0 ? UpdateMsg + " · %" + Done * 100 / Total : UpdateMsg },
                { "ytdlp", Tool(YtDlp, YtDlpVersion) },
                { "ffmpeg", Tool(Ffmpeg, FfmpegVersion) },
                { "deno", Tool(Deno, DenoVersion) },
            };
        }

        static object Tool(string path, string version)
        {
            return new Dictionary<string, object> { { "ready", path != null }, { "path", path ?? "" }, { "version", version ?? "" } };
        }

        public static void SetupAsync(bool force)
        {
            lock (L)
            {
                if (Busy || Updating) return;
                Busy = true;
            }
            new Thread(() => Setup(force)) { IsBackground = true, Name = "setup" }.Start();
        }

        static void Setup(bool force)
        {
            try
            {
                Error = "";
                if (force || YtDlp == null || Legacy)
                {
                    Step = "yt-dlp indiriliyor";
                    InstallYtDlp();
                }
                if (force || Ffmpeg == null)
                {
                    Step = "ffmpeg indiriliyor";
                    var zip = Path.Combine(Dir, "ffmpeg.zip.download");
                    Fetch(UrlFfmpeg, zip);
                    Step = "ffmpeg kuruluyor";
                    Total = Done = 0;
                    using (var z = ZipFile.OpenRead(zip))
                    {
                        foreach (var e in z.Entries)
                        {
                            var name = e.Name.ToLowerInvariant();
                            if (!e.FullName.Replace('\\', '/').Contains("/bin/")) continue;
                            if (!(name.EndsWith(".exe") || name.EndsWith(".dll")) || name == "ffplay.exe") continue;
                            var dst = Path.Combine(FfmpegDir, e.Name);
                            var part = dst + ".download";
                            e.ExtractToFile(part, true);
                            Replace(part, dst);
                        }
                    }
                    TryDelete(zip);
                }
                if (force || Deno == null)
                {
                    Step = "Deno indiriliyor";
                    var zip = Path.Combine(Dir, "deno.zip.download");
                    Fetch(UrlDeno, zip);
                    Step = "Deno kuruluyor";
                    Total = Done = 0;
                    using (var z = ZipFile.OpenRead(zip))
                    {
                        var e = z.Entries.FirstOrDefault(x => x.Name.Equals("deno.exe", StringComparison.OrdinalIgnoreCase));
                        if (e == null) throw new Exception("Deno arşivi beklenen dosyayı içermiyor");
                        var part = Path.Combine(Dir, "deno.exe.download");
                        e.ExtractToFile(part, true);
                        Replace(part, Path.Combine(Dir, "deno.exe"));
                    }
                    TryDelete(zip);
                }
                Step = "Sürümler denetleniyor";
                Locate();
                ReadVersions();
                Settings.D.lastUpdateCheck = Time.Unix();
                Settings.Save();
                Log.Write("Araçlar hazır: yt-dlp " + YtDlpVersion + ", ffmpeg " + FfmpegVersion + ", deno " + DenoVersion);
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                Log.Write("Setup: " + ex);
                Locate();
            }
            finally
            {
                Step = "";
                Total = Done = 0;
                Busy = false;
                Changes.Signal();
            }
        }

        static string Repo { get { return Settings.D.updateChannel == "nightly" ? RepoNightly : RepoStable; } }

        static string LatestTag(string repo)
        {
            var req = (HttpWebRequest)WebRequest.Create("https://github.com/" + repo + "/releases/latest");
            req.Method = "HEAD";
            req.AllowAutoRedirect = false;
            req.UserAgent = "LR-Media-Downloader/" + Program.Version;
            req.Timeout = 15000;
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                var loc = resp.Headers["Location"] ?? "";
                int i = loc.LastIndexOf("/tag/", StringComparison.Ordinal);
                if (i < 0) throw new Exception("Son sürüm okunamadı");
                return Uri.UnescapeDataString(loc.Substring(i + 5)).Trim();
            }
        }

        static void InstallYtDlp()
        {
            var repo = Repo;
            string tag = null;
            try { tag = LatestTag(repo); } catch (Exception ex) { Log.Write("yt-dlp latest: " + ex.Message); }
            Directory.CreateDirectory(YtDlpDir);
            var zip = Path.Combine(YtDlpDir, "yt-dlp.zip.download");
            var tmp = Path.Combine(YtDlpDir, "_new");
            Fetch("https://github.com/" + repo + "/releases/" + (tag != null ? "download/" + tag : "latest/download") + "/yt-dlp_win.zip", zip);
            DeleteDir(tmp);
            ZipFile.ExtractToDirectory(zip, tmp);
            TryDelete(zip);
            var exe = Directory.GetFiles(tmp, "yt-dlp.exe", SearchOption.AllDirectories).OrderBy(f => f.Length).FirstOrDefault();
            if (exe == null) throw new Exception("yt-dlp arşivi beklenen dosyayı içermiyor");
            string so, se;
            if (Proc.Run(exe, new[] { "--version" }, 60000, out so, out se) != 0 || so.Trim().Length == 0)
                throw new Exception("İndirilen yt-dlp çalışmadı: " + (Hints.LastError(se) ?? se.Trim()));
            var ver = so.Trim();
            var name = Fmt.SafeName(ver);
            var dst = Path.Combine(YtDlpDir, name);
            if (Directory.Exists(dst)) DeleteDir(dst);
            if (Directory.Exists(dst)) { name += "-" + DateTime.UtcNow.Ticks; dst = Path.Combine(YtDlpDir, name); }
            for (int i = 0; ; i++)
            {
                try { Directory.Move(Path.GetDirectoryName(exe), dst); break; }
                catch (IOException) { if (i >= 10) throw; Thread.Sleep(300); }
                catch (UnauthorizedAccessException) { if (i >= 10) throw; Thread.Sleep(300); }
            }
            DeleteDir(tmp);
            File.WriteAllText(Path.Combine(dst, ".version"), ver);
            File.WriteAllText(Path.Combine(YtDlpDir, "current.txt"), name);
            Spare.Kill();
            YtDlp = Path.Combine(dst, "yt-dlp.exe");
            YtDlpVersion = ver;
            YtDlpOwned = true;
            CleanOld();
        }

        public static void CleanOld()
        {
            try
            {
                foreach (var f in Directory.GetFiles(Dir, "*.old")) TryDelete(f);
                foreach (var f in Directory.GetFiles(FfmpegDir, "*.old")) TryDelete(f);
                if (!Unpacked) return;
                TryDelete(Path.Combine(Dir, "yt-dlp.exe"));
                var keep = Path.GetDirectoryName(YtDlp);
                foreach (var d in Directory.GetDirectories(YtDlpDir))
                    if (!d.Equals(keep, StringComparison.OrdinalIgnoreCase)) DeleteDir(d);
            }
            catch { }
        }

        static void Replace(string tmp, string dst)
        {
            if (File.Exists(dst))
            {
                var old = dst + ".old";
                TryDelete(old);
                try { File.Delete(dst); } catch { File.Move(dst, old); }
            }
            File.Move(tmp, dst);
        }

        static void TryDelete(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }

        static void DeleteDir(string d) { try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch { } }

        static void Fetch(string url, string dest)
        {
            Done = 0; Total = 0;
            TryDelete(dest);
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "LR-Media-Downloader/" + Program.Version;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 60000;
            req.AllowAutoRedirect = true;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var f = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
            {
                Total = resp.ContentLength > 0 ? resp.ContentLength : 0;
                var buf = new byte[1 << 16];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    f.Write(buf, 0, n);
                    Done += n;
                }
            }
            if (Total > 0 && new FileInfo(dest).Length != Total) throw new Exception("İndirme yarım kaldı: " + Path.GetFileName(url));
        }

        public static void UpdateAsync()
        {
            lock (L)
            {
                if (Busy || Updating) return;
                Updating = true;
            }
            new Thread(() =>
            {
                try { Update(); }
                catch (Exception ex) { UpdateMsg = "Güncelleme başarısız: " + ex.Message; Log.Write("Update: " + ex); }
                finally { Total = Done = 0; Updating = false; Changes.Signal(); }
            }) { IsBackground = true, Name = "update" }.Start();
        }

        static void Update()
        {
            if (YtDlp == null) { UpdateMsg = "yt-dlp kurulu değil."; return; }
            if (!YtDlpOwned) { UpdateMsg = "yt-dlp başka bir konumdan kullanılıyor (" + YtDlp + "). Onu kendi yöntemiyle güncelle."; return; }
            UpdateMsg = "Güncelleme denetleniyor…";
            string tag = null;
            try { tag = LatestTag(Repo); } catch (Exception ex) { Log.Write("yt-dlp latest: " + ex.Message); }
            if (tag != null && tag == YtDlpVersion && Unpacked) UpdateMsg = "yt-dlp güncel (" + YtDlpVersion + ")";
            else
            {
                var before = YtDlpVersion;
                UpdateMsg = "yt-dlp " + (tag ?? "") + " indiriliyor";
                InstallYtDlp();
                UpdateMsg = YtDlpVersion != before ? "yt-dlp güncellendi: " + YtDlpVersion : "yt-dlp güncel (" + YtDlpVersion + ")";
                ReadVersions();
            }
            Settings.D.lastUpdateCheck = Time.Unix();
            Settings.Save();
            Log.Write("Update: " + UpdateMsg);
        }

        public static void MaybeAutoUpdate()
        {
            if (!Settings.D.autoUpdate || !YtDlpOwned || Busy || Updating) return;
            if (Time.Unix() - Settings.D.lastUpdateCheck < 24 * 3600) return;
            if (Downloads.Instance.ActiveCount > 0) return;
            UpdateAsync();
        }
    }

    static class YtArgs
    {
        static readonly string[] Browsers = { "firefox", "chrome", "edge", "brave", "opera", "vivaldi", "chromium", "whale" };
        static readonly object L = new object();
        static string failBrowser, failErr;
        static DateTime failAt;

        static string Browser
        {
            get
            {
                var b = (Settings.D.cookiesBrowser ?? "").Trim().ToLowerInvariant();
                return Array.IndexOf(Browsers, b) >= 0 ? b : "";
            }
        }

        public static bool CookiesOn { get { return Browser.Length > 0; } }

        public static string CookieFailure
        {
            get
            {
                lock (L)
                {
                    if (failErr == null || failBrowser != Browser) return null;
                    bool missing = failErr.IndexOf("could not find", StringComparison.OrdinalIgnoreCase) >= 0;
                    return (DateTime.UtcNow - failAt).TotalMinutes < (missing ? 10 : 1) ? failErr : null;
                }
            }
        }

        public static void CookiesFailed(string err)
        {
            lock (L) { failBrowser = Browser; failErr = err ?? ""; failAt = DateTime.UtcNow; }
        }

        public static List<string> Common(bool cookies = true)
        {
            var a = new List<string> { "--ignore-config", "--encoding", "utf-8", "--cache-dir", Path.Combine(Program.LocalDir, "cache", "yt-dlp") };
            if (Tools.Ffmpeg != null) { a.Add("--ffmpeg-location"); a.Add(Path.GetDirectoryName(Tools.Ffmpeg)); }
            if (Tools.Deno != null) { a.Add("--js-runtimes"); a.Add("deno:" + Tools.Deno); }
            var b = Browser;
            if (cookies && b.Length > 0 && CookieFailure == null) { a.Add("--cookies-from-browser"); a.Add(b); }
            var proxy = (Settings.D.proxy ?? "").Trim();
            if (proxy.Length > 0) { a.Add("--proxy"); a.Add(proxy); }
            return a;
        }

        public static string[] Impersonate()
        {
            return new[] { "--impersonate", "chrome", "--extractor-args", "generic:impersonate" };
        }
    }
}
