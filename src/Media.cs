using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace LRMediaDownloader
{
    static class Media
    {
        class Cached
        {
            public DateTime At;
            public Dictionary<string, object> Result;
        }

        static readonly Dictionary<string, Cached> results = new Dictionary<string, Cached>();

        static string CacheKey(string url, bool playlist)
        {
            return url + "\n" + playlist + "\n" + Settings.D.cookiesBrowser + "\n" + Settings.D.proxy + "\n" + Tools.YtDlp + "\n" + YtArgs.CookieFailure;
        }

        public static Dictionary<string, object> Analyze(string url, bool playlist, out string err, out string hint)
        {
            err = hint = null;
            var key = CacheKey(url, playlist);
            Cached c;
            lock (results)
            {
                foreach (var k in results.Where(kv => (DateTime.UtcNow - kv.Value.At).TotalMinutes > 20).Select(kv => kv.Key).ToList()) results.Remove(k);
                if (results.TryGetValue(key, out c)) return new Dictionary<string, object>(c.Result);
            }
            var r = Run(url, playlist, out err, out hint);
            if (r != null)
                lock (results)
                {
                    results[key] = new Cached { At = DateTime.UtcNow, Result = new Dictionary<string, object>(r) };
                    while (results.Count > 20) results.Remove(results.OrderBy(kv => kv.Value.At).First().Key);
                }
            ThreadPool.QueueUserWorkItem(_ => Spare.Warm(true));
            return r;
        }

        static Dictionary<string, object> Run(string url, bool playlist, out string err, out string hint)
        {
            bool cookies = YtArgs.CookiesOn;
            string cookieErr = cookies ? YtArgs.CookieFailure : null;
            if (cookieErr != null) cookies = false;
            var r = Analyze(url, playlist, false, cookies, out err, out hint);
            if (r == null && cookies && Hints.IsCookieError(err))
            {
                cookies = false;
                cookieErr = err;
                YtArgs.CookiesFailed(err);
                r = Analyze(url, playlist, false, false, out err, out hint);
            }
            if (r == null && err != null)
            {
                var e = err.ToLowerInvariant();
                if (e.Contains("403") || e.Contains("forbidden") || e.Contains("cloudflare") || e.Contains("unsupported url") || e.Contains("captcha") || e.Contains("blocked"))
                {
                    string err2, hint2;
                    var r2 = Analyze(url, playlist, true, cookies, out err2, out hint2);
                    if (r2 != null) { r2["impersonate"] = true; err = hint = null; r = r2; }
                }
            }
            if (r != null && cookieErr != null)
            {
                r["noCookies"] = true;
                var name = BrowserName();
                bool missing = cookieErr.IndexOf("could not find", StringComparison.OrdinalIgnoreCase) >= 0;
                r["cookieWarning"] = missing
                    ? name + " çerezleri bulunamadı (bu bilgisayarda " + name + " profili yok), bu yüzden çerezsiz devam edildi. Giriş gerektiren içerikler için Ayarlar'dan kullandığın tarayıcıyı seç."
                    : name + " çerezleri okunamadı (tarayıcı açıkken kilitli olabilir), bu yüzden çerezsiz devam edildi. Giriş gerektiren içerikler için tarayıcıyı kapatıp tekrar dene" + (name == "Firefox" ? "." : " ya da Ayarlar'dan Firefox'u seç.");
            }
            return r;
        }

        static string BrowserName()
        {
            var b = (Settings.D.cookiesBrowser ?? "").Trim();
            if (b == "edge") return "Edge";
            return b.Length == 0 ? "Tarayıcı" : char.ToUpperInvariant(b[0]) + b.Substring(1);
        }

        static Dictionary<string, object> Analyze(string url, bool playlist, bool impersonate, bool cookies, out string err, out string hint)
        {
            err = hint = null;
            if (!Tools.Ready) { err = "İndirme motoru henüz hazır değil."; return null; }
            var a = YtArgs.Common(cookies);
            if (impersonate) a.AddRange(YtArgs.Impersonate());
            a.Add("-J");
            a.Add("--flat-playlist");
            a.Add(playlist ? "--yes-playlist" : "--no-playlist");
            string so, se;
            int code;
            if (!Spare.TryRun(a, url, 240000, out code, out so, out se))
            {
                a.Add("--");
                a.Add(url);
                code = Proc.Run(Tools.YtDlp, a, 240000, out so, out se);
            }
            if (code == -1) { err = "Bağlantı 4 dakika içinde okunamadı (zaman aşımı)."; hint = "Bağlantıyı ve internetini kontrol edip tekrar dene."; return null; }

            Dictionary<string, object> j = null;
            var line = LastJsonLine(so);
            if (line != null) { try { j = Json.Obj(line); } catch (Exception ex) { Log.Write("Analyze JSON: " + ex.Message); } }
            if (j == null || j.Count == 0)
            {
                err = Hints.LastError(se) ?? "Bu bağlantıdan bilgi alınamadı.";
                hint = Hints.For(err);
                Log.Write("Analyze failed (" + code + "): " + url + " → " + err);
                return null;
            }
            try { return Slim(j, url); }
            catch (Exception ex) { Log.Write("Analyze slim: " + ex); err = "Yanıt işlenemedi: " + ex.Message; return null; }
        }

        static string LastJsonLine(string so)
        {
            if (string.IsNullOrEmpty(so)) return null;
            int end = so.Length;
            while (end > 0)
            {
                int start = so.LastIndexOf('\n', end - 1) + 1;
                int a = start;
                while (a < end && char.IsWhiteSpace(so[a])) a++;
                if (a < end && so[a] == '{') return so.Substring(a, end - a).TrimEnd();
                end = start - 1;
            }
            return null;
        }

        static Dictionary<string, object> Slim(Dictionary<string, object> j, string src)
        {
            var type = Json.Str(j, "_type") ?? "video";
            var r = new Dictionary<string, object>();
            r["site"] = Json.Str(j, "extractor_key") ?? Json.Str(j, "extractor") ?? Json.Str(j, "ie_key") ?? "";
            r["title"] = Json.Str(j, "title") ?? Json.Str(j, "fulltitle") ?? Json.Str(j, "id") ?? "";
            r["url"] = Json.Str(j, "webpage_url") ?? Json.Str(j, "original_url") ?? src;
            r["uploader"] = Json.Str(j, "uploader") ?? Json.Str(j, "channel") ?? Json.Str(j, "uploader_id") ?? "";
            r["playlistHint"] = src.Contains("list=") && type != "playlist";

            if (type == "playlist" || type == "multi_video")
            {
                r["type"] = "playlist";
                bool multi = type == "multi_video";
                var entries = new List<object>();
                int i = 0;
                foreach (var o in Json.Arr(j, "entries"))
                {
                    i++;
                    var e = o as Dictionary<string, object>;
                    if (e == null) continue;
                    var ie = Json.Str(e, "ie_key") ?? "";
                    var et = Json.Str(e, "_type") ?? "";
                    bool isList = et == "playlist" || ie.EndsWith("Tab") || ie.Contains("Playlist") || ie.Contains("Channel") || ie.Contains("Album") || ie.EndsWith("User");
                    var eu = Json.Str(e, "url") ?? Json.Str(e, "webpage_url");
                    if (multi || e.ContainsKey("formats")) eu = Json.Str(e, "webpage_url");
                    if (eu != null && !eu.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        eu = ie == "Youtube" && Json.Str(e, "id") != null ? "https://www.youtube.com/watch?v=" + Json.Str(e, "id") : null;
                    if (eu != null && (multi || string.Equals(eu, (string)r["url"], StringComparison.OrdinalIgnoreCase))) eu = null;
                    int idx = (int)Json.Num(e, "playlist_index", i);
                    entries.Add(new Dictionary<string, object>
                    {
                        { "index", idx },
                        { "id", Json.Str(e, "id") ?? "" },
                        { "title", Json.Str(e, "title") ?? Json.Str(e, "id") ?? ("Öğe " + idx) },
                        { "url", eu },
                        { "duration", Json.NumOrNull(e, "duration") },
                        { "uploader", Json.Str(e, "uploader") ?? Json.Str(e, "channel") ?? "" },
                        { "thumb", Thumbs.Register(Thumbs.Candidates(e)) },
                        { "kind", isList ? "list" : "media" },
                        { "live", Json.Str(e, "live_status") == "is_live" },
                    });
                }
                r["entries"] = entries;
                r["count"] = (int)Json.Num(j, "playlist_count", entries.Count);
                var th = Thumbs.Candidates(j);
                if (th.Count == 0)
                    foreach (var o in entries)
                    {
                        var k = (string)((Dictionary<string, object>)o)["thumb"];
                        if (k != null) { th = Thumbs.Urls(k); break; }
                    }
                r["thumb"] = Thumbs.Register(th);
                return r;
            }

            r["type"] = "video";
            r["thumb"] = Thumbs.Register(Thumbs.Candidates(j));
            r["duration"] = Json.NumOrNull(j, "duration");
            r["views"] = Json.NumOrNull(j, "view_count");
            r["date"] = Json.Str(j, "upload_date") ?? Json.Str(j, "release_date") ?? "";
            r["timestamp"] = Json.NumOrNull(j, "timestamp");
            r["live"] = Json.Bool(j, "is_live", false) || Json.Str(j, "live_status") == "is_live";
            r["chapters"] = Json.Arr(j, "chapters").Count;

            var formats = new List<object>();
            foreach (var o in Json.Arr(j, "formats"))
            {
                var f = SlimFormat(o as Dictionary<string, object>);
                if (f != null) formats.Add(f);
            }
            if (formats.Count == 0 && Json.Str(j, "format_id") != null)
            {
                var f = SlimFormat(j);
                if (f != null) formats.Add(f);
            }
            r["formats"] = formats;
            try { r["preview"] = Preview.Register(j); } catch (Exception ex) { Log.Write("Preview register: " + ex.Message); }
            r["subs"] = SubList(Json.Dict(j, "subtitles"));
            r["autoSubs"] = SubList(Json.Dict(j, "automatic_captions"));
            return r;
        }

        static Dictionary<string, object> SlimFormat(Dictionary<string, object> f)
        {
            if (f == null) return null;
            var ext = Json.Str(f, "ext") ?? "";
            var note = Json.Str(f, "format_note") ?? "";
            if (ext == "mhtml" || note.IndexOf("storyboard", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            var vc = Json.Str(f, "vcodec");
            var ac = Json.Str(f, "acodec");
            bool hasV = vc != "none" && Json.Str(f, "resolution") != "audio only" && !(vc == null && Json.Str(f, "video_ext") == "none");
            bool hasA = ac != "none" && !(ac == null && Json.Str(f, "audio_ext") == "none");
            if (!hasV && !hasA) return null;
            double w = Json.Num(f, "width", 0), h = Json.Num(f, "height", 0);
            double res = w > 0 && h > 0 ? Math.Min(w, h) : h;
            object size = Json.NumOrNull(f, "filesize");
            bool approx = size == null;
            if (size == null) size = Json.NumOrNull(f, "filesize_approx");
            return new Dictionary<string, object>
            {
                { "id", Json.Str(f, "format_id") ?? "" },
                { "ext", ext },
                { "w", w }, { "h", h }, { "res", res },
                { "fps", Json.NumOrNull(f, "fps") },
                { "vc", hasV ? (vc ?? "") : "" },
                { "ac", hasA ? (ac ?? "") : "" },
                { "abr", Json.NumOrNull(f, "abr") },
                { "vbr", Json.NumOrNull(f, "vbr") },
                { "tbr", Json.NumOrNull(f, "tbr") },
                { "size", size },
                { "approx", approx },
                { "note", note },
                { "proto", Json.Str(f, "protocol") ?? "" },
                { "dr", Json.Str(f, "dynamic_range") ?? "" },
                { "lang", Json.Str(f, "language") ?? "" },
                { "hasV", hasV },
                { "hasA", hasA },
            };
        }

        static List<object> SubList(Dictionary<string, object> d)
        {
            var l = new List<object>();
            if (d == null) return l;
            foreach (var kv in d)
            {
                if (kv.Key == "live_chat" || kv.Key == "rechat" || kv.Key == "danmaku") continue;
                string name = kv.Key;
                var arr = kv.Value as System.Collections.IEnumerable;
                if (arr != null)
                    foreach (var x in arr)
                    {
                        var n = Json.Str(x as Dictionary<string, object>, "name");
                        if (n != null) { name = n; break; }
                    }
                l.Add(new object[] { kv.Key, name });
            }
            return l;
        }

        static object sitesCache;
        static string sitesVersion;

        public static object Sites()
        {
            if (sitesCache != null && sitesVersion == Tools.YtDlpVersion) return sitesCache;
            if (Tools.YtDlp == null) return new Dictionary<string, object> { { "error", "İndirme motoru henüz hazır değil." } };
            var cache = Path.Combine(Program.LocalDir, "cache", "extractors-" + Fmt.SafeName(Tools.YtDlpVersion) + ".txt");
            string text = null;
            try { if (File.Exists(cache)) text = File.ReadAllText(cache, Encoding.UTF8); } catch { }
            if (text == null)
            {
                string so, se;
                if (Proc.Run(Tools.YtDlp, new[] { "--ignore-config", "--list-extractors" }, 90000, out so, out se) != 0 || so.Trim().Length == 0)
                    return new Dictionary<string, object> { { "error", Hints.LastError(se) ?? "Site listesi alınamadı." } };
                text = so;
                try { Directory.CreateDirectory(Path.GetDirectoryName(cache)); File.WriteAllText(cache, text, Encoding.UTF8); } catch { }
            }
            var names = new List<object>();
            foreach (var raw in text.Split('\n'))
            {
                var l = raw.Trim();
                if (l.Length == 0) continue;
                bool broken = l.Contains("(CURRENTLY BROKEN)");
                if (broken) l = l.Replace("(CURRENTLY BROKEN)", "").Trim();
                names.Add(new object[] { l, broken });
            }
            sitesVersion = Tools.YtDlpVersion;
            sitesCache = new Dictionary<string, object> { { "version", Tools.YtDlpVersion }, { "names", names } };
            return sitesCache;
        }
    }

    static class Thumbs
    {
        static readonly object L = new object();
        static readonly Dictionary<string, List<string>> map = new Dictionary<string, List<string>>();
        static readonly Dictionary<string, DateTime> failed = new Dictionary<string, DateTime>();
        static string Dir { get { return Path.Combine(Program.LocalDir, "cache", "thumbs"); } }

        public static string Register(List<string> urls)
        {
            if (urls == null || urls.Count == 0) return null;
            var key = Key(urls[0]);
            lock (L) map[key] = urls;
            return key;
        }

        static readonly SHA1 Sha = SHA1.Create();

        static string Key(string url)
        {
            byte[] h;
            lock (Sha) h = Sha.ComputeHash(Encoding.UTF8.GetBytes(url));
            var c = new char[20];
            for (int i = 0; i < 10; i++)
            {
                c[i * 2] = "0123456789abcdef"[h[i] >> 4];
                c[i * 2 + 1] = "0123456789abcdef"[h[i] & 15];
            }
            return new string(c);
        }

        public static List<string> Urls(string key)
        {
            List<string> l;
            lock (L) return key != null && map.TryGetValue(key, out l) ? new List<string>(l) : new List<string>();
        }

        static bool ValidKey(string key)
        {
            return key != null && key.Length == 20 && key.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));
        }

        public static string FileFor(string key)
        {
            if (!ValidKey(key)) return null;
            var f = Path.Combine(Dir, key);
            return File.Exists(f) ? f : null;
        }

        static readonly Dictionary<string, object> keyLocks = new Dictionary<string, object>();

        public static byte[] Get(string key, out string type)
        {
            type = null;
            if (!ValidKey(key)) return null;
            object kl;
            lock (L) if (!keyLocks.TryGetValue(key, out kl)) keyLocks[key] = kl = new object();
            lock (kl) return Load(key, out type);
        }

        static byte[] Load(string key, out string type)
        {
            type = null;
            var f = Path.Combine(Dir, key);
            try
            {
                if (File.Exists(f))
                {
                    var b = File.ReadAllBytes(f);
                    if (NeedsTrim(key)) b = TrimFile(f, b);
                    type = Sniff(b);
                    return b;
                }
            }
            catch { }
            List<string> urls;
            lock (L)
            {
                DateTime t;
                if (failed.TryGetValue(key, out t) && (DateTime.UtcNow - t).TotalMinutes < 10) return null;
                if (!map.TryGetValue(key, out urls)) return null;
                urls = new List<string>(urls);
            }
            foreach (var u in urls)
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(u);
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36";
                    req.Timeout = 12000;
                    req.ReadWriteTimeout = 12000;
                    req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var s = resp.GetResponseStream())
                    {
                        var ms = new MemoryStream();
                        var buf = new byte[16384];
                        int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            ms.Write(buf, 0, n);
                            if (ms.Length > 6 * 1024 * 1024) throw new Exception("too large");
                        }
                        var b = ms.ToArray();
                        if (Sniff(b) == null) continue;
                        b = Prepare(b);
                        type = Sniff(b);
                        EnsureDir();
                        File.WriteAllBytes(f, b);
                        lock (L) trimmed.Add(key);
                        return b;
                    }
                }
                catch { }
            }
            lock (L) failed[key] = DateTime.UtcNow;
            return null;
        }

        public static void Prefetch(string key)
        {
            if (key == null || FileFor(key) != null) return;
            ThreadPool.QueueUserWorkItem(_ => { string t; Get(key, out t); });
        }

        const string TrimmedMark = ".trimmed-1";
        static readonly HashSet<string> trimmed = new HashSet<string>();
        static volatile bool allTrimmed;

        static bool NeedsTrim(string key)
        {
            if (allTrimmed) return false;
            if (File.Exists(Path.Combine(Dir, TrimmedMark))) { allTrimmed = true; return false; }
            lock (L) return trimmed.Add(key);
        }

        static byte[] TrimFile(string f, byte[] b)
        {
            var nb = Prepare(b);
            if (ReferenceEquals(nb, b)) return b;
            var tmp = f + ".new";
            try { File.WriteAllBytes(tmp, nb); File.Copy(tmp, f, true); }
            catch { }
            finally { try { File.Delete(tmp); } catch { } }
            return nb;
        }

        static void EnsureDir()
        {
            if (Directory.Exists(Dir)) return;
            Directory.CreateDirectory(Dir);
            try { File.WriteAllText(Path.Combine(Dir, TrimmedMark), ""); } catch { }
        }

        static byte[] Prepare(byte[] b)
        {
            Bitmap bmp = null;
            bool converted = false;
            try
            {
                using (var ms = new MemoryStream(b))
                using (var img = Image.FromStream(ms))
                    bmp = new Bitmap(img);
            }
            catch { bmp = DecodeWithFfmpeg(b); converted = bmp != null; }
            if (bmp == null) return b;
            try
            {
                using (bmp)
                {
                    var r = Cover.Find(bmp);
                    if (r.IsEmpty && !converted) return b;
                    if (r.IsEmpty) r = new Rectangle(0, 0, bmp.Width, bmp.Height);
                    using (var part = bmp.Clone(r, PixelFormat.Format24bppRgb))
                        return Jpeg(part, 92);
                }
            }
            catch (Exception ex) { Log.Write("Thumbnail trim: " + ex.Message); return b; }
        }

        static Bitmap DecodeWithFfmpeg(byte[] b)
        {
            if (Tools.Ffmpeg == null) return null;
            EnsureDir();
            var tmp = Path.Combine(Dir, ".decode-" + Guid.NewGuid().ToString("N"));
            try
            {
                File.WriteAllBytes(tmp, b);
                var a = new List<string> { "-hide_banner", "-loglevel", "error", "-nostdin", "-i", tmp, "-frames:v", "1", "-f", "image2pipe", "-c:v", "png", "pipe:1" };
                using (var job = new ProcJob())
                using (var proc = new Process { StartInfo = Proc.Info(Tools.Ffmpeg, a) })
                using (new Timer(_ => job.Kill(), null, 15000, Timeout.Infinite))
                {
                    proc.ErrorDataReceived += (o, e) => { };
                    proc.Start();
                    job.Add(proc);
                    proc.BeginErrorReadLine();
                    var ms = new MemoryStream();
                    proc.StandardOutput.BaseStream.CopyTo(ms);
                    proc.WaitForExit(2000);
                    if (ms.Length < 16) return null;
                    ms.Position = 0;
                    using (var img = Image.FromStream(ms)) return new Bitmap(img);
                }
            }
            catch { return null; }
            finally { try { File.Delete(tmp); } catch { } }
        }

        static ImageCodecInfo jpegEncoder;

        static byte[] Jpeg(Bitmap bmp, long quality)
        {
            var enc = jpegEncoder ?? (jpegEncoder = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid));
            using (var ps = new EncoderParameters(1))
            using (var ms = new MemoryStream())
            {
                ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                bmp.Save(ms, enc, ps);
                return ms.ToArray();
            }
        }

        public static void TrimCached()
        {
            try
            {
                if (!Directory.Exists(Dir)) { EnsureDir(); return; }
                var mark = Path.Combine(Dir, TrimmedMark);
                if (File.Exists(mark) || Tools.Ffmpeg == null) return;
                int n = 0;
                foreach (var f in Directory.GetFiles(Dir))
                {
                    if (!ValidKey(Path.GetFileName(f)) || !NeedsTrim(Path.GetFileName(f))) continue;
                    try
                    {
                        var b = File.ReadAllBytes(f);
                        if (!ReferenceEquals(TrimFile(f, b), b)) n++;
                    }
                    catch { }
                }
                File.WriteAllText(mark, "");
                allTrimmed = true;
                Log.Write("Thumbnails trimmed / converted: " + n);
            }
            catch (Exception ex) { Log.Write("Thumbnail trim: " + ex.Message); }
        }

        static string Sniff(byte[] b)
        {
            if (b == null || b.Length < 12) return null;
            if (b[0] == 0xFF && b[1] == 0xD8) return "image/jpeg";
            if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
            if (b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return "image/webp";
            if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F') return "image/gif";
            if (b[4] == 'f' && b[5] == 't' && b[6] == 'y' && b[7] == 'p') return "image/avif";
            return null;
        }

        public static List<string> Candidates(Dictionary<string, object> d)
        {
            var all = new List<string>();
            var main = Json.Str(d, "thumbnail");
            if (main != null) all.Add(main);
            var list = Json.Arr(d, "thumbnails");
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var t = list[i] as Dictionary<string, object>;
                var u = Json.Str(t, "url");
                if (u == null || all.Contains(u)) continue;
                double w = Json.Num(t, "width", 0);
                if (w > 0 && w < 120) continue;
                all.Add(u);
            }
            all = all.Where(u => u.StartsWith("http", StringComparison.OrdinalIgnoreCase)).ToList();
            Func<string, bool> raster = u =>
            {
                var p = u.Split('?')[0].ToLowerInvariant();
                return p.EndsWith(".jpg") || p.EndsWith(".jpeg") || p.EndsWith(".png");
            };
            var ordered = all.Where(raster).Concat(all.Where(u => !raster(u))).Take(6).ToList();
            return ordered;
        }

        public static void Cleanup()
        {
            try
            {
                if (!Directory.Exists(Dir)) return;
                foreach (var f in Directory.GetFiles(Dir))
                {
                    if (Path.GetFileName(f) == TrimmedMark) continue;
                    if ((DateTime.UtcNow - File.GetLastAccessTimeUtc(f)).TotalDays > 45 && (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalDays > 45)
                        File.Delete(f);
                }
            }
            catch { }
        }
    }

    static class Spare
    {
        static readonly object L = new object();
        static Process proc;
        static ProcJob job;
        static NamedPipeServerStream pipe;
        static IAsyncResult connected;
        static StringBuilder so, se;
        static string key;
        static DateTime wanted = DateTime.MinValue;
        static Timer timer;

        static string Key(List<string> a) { return Tools.YtDlp + "\n" + Proc.Join(a); }

        public static void Warm(bool onlyIfWanted)
        {
            try
            {
                if (!Tools.Ready || Tools.Busy || Tools.Updating) return;
                var a = YtArgs.Common(true);
                a.AddRange(new[] { "-J", "--flat-playlist", "--no-playlist" });
                var k = Key(a);
                lock (L)
                {
                    if (!onlyIfWanted) wanted = DateTime.UtcNow;
                    else if ((DateTime.UtcNow - wanted).TotalMinutes > 3) return;
                    if (proc != null && key == k && !proc.HasExited) return;
                    Stop();
                    var name = "lrbatch-" + Guid.NewGuid().ToString("N");
                    var server = new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    var wait = server.BeginWaitForConnection(null, null);
                    a.Add("--batch-file");
                    a.Add(@"\\.\pipe\" + name);
                    var p = new Process { StartInfo = Proc.Info(Tools.YtDlp, a) };
                    var o = new StringBuilder();
                    var e = new StringBuilder();
                    p.OutputDataReceived += (s, ev) => { if (ev.Data != null) lock (o) o.AppendLine(ev.Data); };
                    p.ErrorDataReceived += (s, ev) => { if (ev.Data != null) lock (e) e.AppendLine(ev.Data); };
                    var j = new ProcJob();
                    try
                    {
                        p.Start();
                        j.Add(p);
                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();
                    }
                    catch { j.Dispose(); server.Dispose(); throw; }
                    proc = p; job = j; pipe = server; connected = wait; so = o; se = e; key = k;
                    if (timer == null) timer = new Timer(_ => Expire(), null, 30000, 30000);
                }
            }
            catch (Exception ex) { Log.Write("Spare: " + ex.Message); }
        }

        static void Expire() { lock (L) if (proc != null && (DateTime.UtcNow - wanted).TotalMinutes > 3) Stop(); }

        public static void Kill() { lock (L) Stop(); }

        static void Stop()
        {
            if (proc == null) return;
            try { job.Kill(); } catch { }
            try { proc.Dispose(); } catch { }
            try { job.Dispose(); } catch { }
            try { pipe.Dispose(); } catch { }
            proc = null; job = null; pipe = null; connected = null; so = se = null; key = null;
        }

        public static bool TryRun(List<string> a, string url, int timeoutMs, out int code, out string stdout, out string stderr)
        {
            code = 0;
            stdout = stderr = null;
            Process p;
            ProcJob j;
            NamedPipeServerStream server;
            IAsyncResult wait;
            StringBuilder o, e;
            lock (L)
            {
                if (proc == null || key != Key(a)) return false;
                if (proc.HasExited) { Stop(); return false; }
                p = proc; j = job; server = pipe; wait = connected; o = so; e = se;
                proc = null; job = null; pipe = null; connected = null; so = se = null; key = null;
                wanted = DateTime.UtcNow;
            }
            using (j)
            using (p)
            using (server)
            {
                try
                {
                    var until = DateTime.UtcNow.AddSeconds(20);
                    while (!wait.AsyncWaitHandle.WaitOne(100))
                        if (p.HasExited || DateTime.UtcNow > until) { j.Kill(); return false; }
                    server.EndWaitForConnection(wait);
                    var b = new UTF8Encoding(false).GetBytes(url + "\n");
                    server.Write(b, 0, b.Length);
                    server.Flush();
                    server.Dispose();
                }
                catch { j.Kill(); return false; }
                if (!p.WaitForExit(timeoutMs))
                {
                    j.Kill();
                    try { p.WaitForExit(3000); } catch { }
                    code = -1;
                }
                else
                {
                    p.WaitForExit();
                    code = p.ExitCode;
                }
                lock (o) stdout = o.ToString();
                lock (e) stderr = e.ToString();
                return true;
            }
        }
    }

    static class ClipWatch
    {
        public static string Url;
        public static string Dismissed;
        static readonly char[] Space = { ' ', '\n', '\r', '\t' };

        public static void Offer(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var t = text.Trim();
            if (t.Length > 2048 || t.IndexOfAny(Space) >= 0) return;
            if (!(t.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || t.StartsWith("https://", StringComparison.OrdinalIgnoreCase))) return;
            Uri u;
            if (!Uri.TryCreate(t, UriKind.Absolute, out u)) return;
            if (u.IsLoopback || u.Host.EndsWith(".local")) return;
            if (t == Url) return;
            Url = t;
            Changes.Signal();
        }

        public static object Status()
        {
            if (!Settings.D.clipboardWatch || Url == null || Url == Dismissed) return null;
            return new Dictionary<string, object> { { "url", Url } };
        }
    }
}
