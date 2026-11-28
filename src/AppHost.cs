using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LRMediaDownloader
{
    class Req
    {
        public string Method, Path, Query;
        public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public byte[] Body = new byte[0];
        public Dictionary<string, object> JsonBody { get { return Json.Obj(Encoding.UTF8.GetString(Body)); } }

        public string Q(string key)
        {
            if (string.IsNullOrEmpty(Query)) return null;
            foreach (var part in Query.Split('&'))
            {
                var kv = part.Split(new[] { '=' }, 2);
                if (Uri.UnescapeDataString(kv[0]) == key) return kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : "";
            }
            return null;
        }
    }

    class Resp
    {
        public int Code = 200;
        public string Type = "application/json; charset=utf-8";
        public byte[] Body = new byte[0];
        public Stream Stream;
        public long Length = -1;
        public string Headers;
        public bool Cache;

        public static Resp J(object o) { return J(200, o); }
        public static Resp J(int code, object o) { return new Resp { Code = code, Body = Encoding.UTF8.GetBytes(Json.Write(o)) }; }
        public static Resp Raw(string json) { return new Resp { Body = Encoding.UTF8.GetBytes(json) }; }
        public static Resp Text(int code, string msg) { return new Resp { Code = code, Type = "text/plain; charset=utf-8", Body = Encoding.UTF8.GetBytes(msg) }; }
        public static Resp Error(int code, string msg) { return J(code, new Dictionary<string, object> { { "error", msg } }); }
        public static Resp Error(int code, string msg, string hint) { return J(code, new Dictionary<string, object> { { "error", msg }, { "hint", hint ?? "" } }); }

        public string HeaderText()
        {
            var sb = new StringBuilder(160);
            sb.Append("Content-Type: ").Append(Type);
            long len = Stream != null ? Length : Body.Length;
            if (len >= 0) sb.Append("\r\nContent-Length: ").Append(len);
            sb.Append(Cache ? "\r\nCache-Control: max-age=86400" : "\r\nCache-Control: no-store");
            if (!string.IsNullOrEmpty(Headers)) sb.Append("\r\n").Append(Headers);
            return sb.ToString();
        }

        public static string Reason(int code)
        {
            switch (code)
            {
                case 200: return "OK";
                case 204: return "No Content";
                case 206: return "Partial Content";
                case 410: return "Gone";
                case 400: return "Bad Request";
                case 404: return "Not Found";
                case 409: return "Conflict";
                case 416: return "Range Not Satisfiable";
                default: return code >= 500 ? "Internal Server Error" : "Status";
            }
        }
    }

    static class AppHost
    {
        public const string Origin = "https://lrmedia.example";
        public static string WebRoot;

        public static Req Parse(string method, string uri, string range, byte[] body)
        {
            var path = uri.Substring(Origin.Length);
            int h = path.IndexOf('#');
            if (h >= 0) path = path.Substring(0, h);
            int qi = path.IndexOf('?');
            var q = new Req
            {
                Method = (method ?? "GET").ToUpperInvariant(),
                Path = Uri.UnescapeDataString(qi >= 0 ? path.Substring(0, qi) : path),
                Query = qi >= 0 ? path.Substring(qi + 1) : "",
                Body = body ?? new byte[0],
            };
            if (q.Path.Length == 0) q.Path = "/";
            if (!string.IsNullOrEmpty(range)) q.Headers["Range"] = range;
            return q;
        }

        public static Resp Handle(Req q)
        {
            Program.Ready.WaitOne();
            try
            {
                var p = q.Path;
                if (p.StartsWith("/api/")) return Api.Handle(q);
                if (q.Method != "GET") return Resp.Error(404, "not found");
                if (p.StartsWith("/preview/")) return Preview.Serve(q);
                if (p.StartsWith("/thumb/"))
                {
                    string type;
                    var b = Thumbs.Get(p.Substring(7), out type);
                    return b == null ? Resp.Error(404, "no thumbnail") : new Resp { Type = type, Body = b, Cache = true };
                }
                return Static(p == "/" ? "index.html" : p.TrimStart('/'));
            }
            catch (Exception ex)
            {
                Log.Write("Route " + q.Path + ": " + ex);
                return Resp.Error(500, ex.Message);
            }
        }

        static readonly Dictionary<string, string> Mime = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".html", "text/html; charset=utf-8" },
            { ".css", "text/css; charset=utf-8" },
            { ".js", "text/javascript; charset=utf-8" },
            { ".png", "image/png" },
            { ".svg", "image/svg+xml" },
            { ".ico", "image/x-icon" },
            { ".woff2", "font/woff2" },
        };

        static readonly Dictionary<string, byte[]> embedded = new Dictionary<string, byte[]>();

        static Resp Static(string rel)
        {
            string type;
            if (rel.Contains("..") || rel.Contains("\\") || rel.Contains(":") || !Mime.TryGetValue(Path.GetExtension(rel), out type))
                return Resp.Error(404, "not found");
            byte[] data = null;
            if (WebRoot != null)
            {
                var f = Path.Combine(WebRoot, rel.Replace('/', '\\'));
                if (File.Exists(f)) data = File.ReadAllBytes(f);
            }
            if (data == null)
            {
                lock (embedded)
                {
                    if (!embedded.TryGetValue(rel, out data))
                    {
                        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("web/" + rel))
                        {
                            if (s != null)
                            {
                                data = new byte[s.Length];
                                int off = 0, n;
                                while (off < data.Length && (n = s.Read(data, off, data.Length - off)) > 0) off += n;
                            }
                        }
                        embedded[rel] = data;
                    }
                }
                if (data == null) return Resp.Error(404, "not found");
            }
            return new Resp { Type = type, Body = data, Cache = WebRoot == null && (type.StartsWith("image/") || type.StartsWith("font/")) };
        }
    }

    static class Api
    {
        public static Resp Handle(Req q)
        {
            var seg = q.Path.Substring(5).Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (seg.Length == 0) return Resp.Error(404, "not found");
            string m = q.Method;

            switch (seg[0])
            {
                case "status":
                    return Resp.J(Status());

                case "poll":
                    if (m == "GET") return Poll(q);
                    break;

                case "tools":
                    if (m == "POST" && seg.Length == 2)
                    {
                        if (seg[1] == "setup") Tools.SetupAsync(false);
                        else if (seg[1] == "reinstall")
                        {
                            if (Downloads.Instance.ActiveCount > 0) return Resp.Error(409, "Önce çalışan indirmeleri duraklat.");
                            Tools.SetupAsync(true);
                        }
                        else if (seg[1] == "update") Tools.UpdateAsync();
                        else break;
                        return Resp.J(Status());
                    }
                    break;

                case "analyze":
                    if (m == "POST") return Analyze(q.JsonBody);
                    break;

                case "warm":
                    if (m == "POST") { System.Threading.ThreadPool.QueueUserWorkItem(_ => Spare.Warm(false)); return Resp.J(Json.Ok()); }
                    break;

                case "downloads":
                    if (seg.Length == 1 && m == "GET")
                    {
                        long since;
                        long.TryParse(q.Q("since") ?? "", out since);
                        var json = Downloads.Instance.Snapshot(since);
                        return json == null ? Resp.Raw("{\"same\":true}") : Resp.Raw(json);
                    }
                    if (seg.Length == 1 && m == "POST") return Create(q.JsonBody);
                    if (seg.Length == 3 && seg[1] == "bulk" && m == "POST") { Downloads.Instance.Bulk(seg[2]); return Resp.J(Json.Ok()); }
                    if (seg.Length == 3 && seg[2] == "log" && m == "GET")
                    {
                        var log = Downloads.Instance.LogOf(seg[1]);
                        return log == null ? Resp.Error(404, "İndirme bulunamadı") : Resp.J(new Dictionary<string, object> { { "log", log } });
                    }
                    if (seg.Length == 3 && m == "POST")
                    {
                        var err = Downloads.Instance.Action(seg[1], seg[2]);
                        return err == null ? Resp.J(Json.Ok()) : Resp.Error(400, err);
                    }
                    break;

                case "settings":
                    if (m == "GET") return Resp.J(Settings.D);
                    if (m == "POST") return SaveSettings(q.JsonBody);
                    break;

                case "pick-folder":
                    if (m == "POST")
                    {
                        var path = Program.PickFolder(Json.Str(q.JsonBody, "initial") ?? Settings.D.downloadDir);
                        return Resp.J(new Dictionary<string, object> { { "path", path } });
                    }
                    break;

                case "open-folder":
                    if (m == "POST")
                    {
                        try
                        {
                            Directory.CreateDirectory(Settings.D.downloadDir);
                            Process.Start("explorer.exe", "\"" + Settings.D.downloadDir + "\"");
                        }
                        catch (Exception ex) { return Resp.Error(400, ex.Message); }
                        return Resp.J(Json.Ok());
                    }
                    break;

                case "open-url":
                    if (m == "POST")
                    {
                        Uri u;
                        var url = Json.Str(q.JsonBody, "url");
                        if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https"))
                            return Resp.Error(400, "Geçersiz bağlantı");
                        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch (Exception ex) { return Resp.Error(400, ex.Message); }
                        return Resp.J(Json.Ok());
                    }
                    break;

                case "clipboard":
                    if (m == "GET") return Resp.J(new Dictionary<string, object> { { "text", Program.ReadClipboard() ?? "" } });
                    if (m == "POST") { ClipWatch.Dismissed = ClipWatch.Url; return Resp.J(Json.Ok()); }
                    break;

                case "sites":
                    if (m == "GET") return Resp.J(Media.Sites());
                    break;

                case "open-data":
                    if (m == "POST") { try { Process.Start("explorer.exe", "\"" + Program.DataDir + "\""); } catch { } return Resp.J(Json.Ok()); }
                    break;
            }
            return Resp.Error(404, "not found");
        }

        static object Status()
        {
            return new Dictionary<string, object>
            {
                { "version", Program.Version },
                { "tools", Tools.Status() },
                { "downloadDir", Settings.D.downloadDir },
                { "clip", ClipWatch.Status() },
            };
        }

        static Resp Poll(Req q)
        {
            long rev;
            long.TryParse(q.Q("rev") ?? "", out rev);
            var st = q.Q("st") ?? "";
            var until = DateTime.UtcNow.AddSeconds(25);
            string jobs, status, hash;
            while (true)
            {
                long seen = Changes.Count;
                jobs = Downloads.Instance.Snapshot(rev);
                status = Json.Write(Status());
                hash = Hash(status);
                if (jobs != null || hash != st || DateTime.UtcNow >= until) break;
                Changes.Wait(seen, Tools.Busy || Tools.Updating ? 400 : 1000);
            }
            var sb = new StringBuilder(256 + (jobs == null ? 0 : jobs.Length) + status.Length);
            sb.Append("{\"st\":\"").Append(hash).Append('"');
            if (hash != st) sb.Append(",\"status\":").Append(status);
            if (jobs != null) sb.Append(",\"jobs\":").Append(jobs);
            return Resp.Raw(sb.Append('}').ToString());
        }

        static string Hash(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
            return h.ToString("x16");
        }

        static bool IsWebUrl(string s)
        {
            Uri u;
            return s != null && Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https");
        }

        static Resp Analyze(Dictionary<string, object> b)
        {
            var url = (Json.Str(b, "url") ?? "").Trim();
            var query = (Json.Str(b, "query") ?? "").Trim();
            bool playlist = Json.Bool(b, "playlist", false);
            if (url.Length == 0 && query.Length > 0)
            {
                if (query.Length > 200) query = query.Substring(0, 200);
                url = "ytsearch15:" + query;
                playlist = false;
            }
            else if (!IsWebUrl(url)) return Resp.Error(400, "Geçerli bir bağlantı gir (http:// veya https:// ile başlamalı).");
            if (!Tools.Ready) return Resp.Error(409, Tools.Busy ? "İndirme motoru kuruluyor, biraz bekle." : "İndirme motoru kurulu değil.");
            string err, hint;
            var r = Media.Analyze(url, playlist, out err, out hint);
            if (r == null) return Resp.Error(400, err, hint);
            if (query.Length > 0) { r["title"] = query; r["search"] = true; }
            return Resp.J(r);
        }

        static readonly Regex FmtId = new Regex(@"^[^\s/+,\[\]()?*]{1,80}$");
        static readonly Regex TimeRx = new Regex(@"^\d{1,3}(:\d{1,2}){0,2}(\.\d{1,3})?$");
        static readonly Regex LangRx = new Regex(@"^[A-Za-z0-9_\-,.*]{1,200}$");

        static Resp Create(Dictionary<string, object> b)
        {
            var od = Json.Dict(b, "opts") ?? new Dictionary<string, object>();
            JobOpts o;
            try { o = new JavaScriptSerializer().ConvertToType<JobOpts>(od); }
            catch (Exception ex) { return Resp.Error(400, "Seçenekler okunamadı: " + ex.Message); }
            if (o.mode != "audio") o.mode = "video";
            if (Array.IndexOf(new[] { "mp4", "mkv", "webm", "original" }, o.container) < 0) o.container = "mp4";
            if (Array.IndexOf(new[] { "mp3", "m4a", "opus", "flac", "wav", "original" }, o.audioFormat) < 0) o.audioFormat = "mp3";
            if (Array.IndexOf(new[] { "0", "320", "256", "192", "160", "128", "96" }, o.audioQuality) < 0) o.audioQuality = "0";
            if (Array.IndexOf(new[] { "off", "embed", "file" }, o.subs) < 0) o.subs = "off";
            int res;
            if (string.IsNullOrEmpty(o.quality)) o.quality = "best";
            if (o.quality.StartsWith("fmt:")) { if (!FmtId.IsMatch(o.quality.Substring(4))) return Resp.Error(400, "Geçersiz format"); }
            else if (o.quality != "best" && !(int.TryParse(o.quality, out res) && res > 0 && res < 10000)) o.quality = "best";
            o.start = (o.start ?? "").Trim(); o.end = (o.end ?? "").Trim();
            if ((o.start.Length > 0 && !TimeRx.IsMatch(o.start)) || (o.end.Length > 0 && !TimeRx.IsMatch(o.end)))
                return Resp.Error(400, "Bölüm zamanını dk:sn biçiminde gir (ör. 1:30).");
            o.subLangs = (o.subLangs ?? "").Trim();
            if (o.subLangs.Length > 0 && !LangRx.IsMatch(o.subLangs)) return Resp.Error(400, "Geçersiz altyazı dili");

            var items = new List<Dictionary<string, object>>();
            foreach (var x in Json.Arr(b, "items"))
            {
                var d = x as Dictionary<string, object>;
                if (d == null) continue;
                var url = Json.Str(d, "url");
                var src = Json.Str(d, "src");
                if (url != null && !IsWebUrl(url)) continue;
                if (url == null && (src == null || (!IsWebUrl(src) && !src.StartsWith("ytsearch")) || Json.Num(d, "index", 0) <= 0)) continue;
                items.Add(d);
            }
            if (items.Count == 0) return Resp.Error(400, "İndirilecek geçerli bir bağlantı yok.");
            if (items.Count > 5000) return Resp.Error(400, "Tek seferde en fazla 5000 öğe eklenebilir.");
            var jobs = Downloads.Instance.Create(items, o, Json.Str(b, "playlist"));
            return Resp.J(new Dictionary<string, object> { { "created", jobs.Count } });
        }

        static Resp SaveSettings(Dictionary<string, object> b)
        {
            var d = Settings.D;
            var prevDir = d.downloadDir;
            foreach (var f in typeof(SettingsData).GetFields())
            {
                if (f.Name == "lastUpdateCheck" || !b.ContainsKey(f.Name)) continue;
                var v = b[f.Name];
                try
                {
                    if (f.FieldType == typeof(bool) && v is bool) f.SetValue(d, v);
                    else if (f.FieldType == typeof(int)) f.SetValue(d, Convert.ToInt32(v));
                    else if (f.FieldType == typeof(string)) f.SetValue(d, v == null ? "" : Convert.ToString(v).Trim());
                }
                catch { return Resp.Error(400, "Geçersiz değer: " + f.Name); }
            }
            d.maxConcurrent = Math.Max(1, Math.Min(5, d.maxConcurrent));
            Downloads.Instance.Kick();
            if (d.updateChannel != "nightly") d.updateChannel = "stable";
            if (Array.IndexOf(new[] { "title", "title_id", "uploader_title", "custom" }, d.filenameTemplate) < 0) d.filenameTemplate = "title";
            if (d.cookiesBrowser != "" && Array.IndexOf(new[] { "firefox", "chrome", "edge", "brave", "opera", "vivaldi", "chromium", "whale" }, d.cookiesBrowser) < 0) d.cookiesBrowser = "";
            if (d.rateLimit != "" && !Regex.IsMatch(d.rateLimit, @"^\d+(\.\d+)?[KkMmGg]?$")) return Resp.Error(400, "Hız sınırını 500K veya 5M gibi yaz.");
            if (b.ContainsKey("downloadDir"))
            {
                try
                {
                    if (!Path.IsPathRooted(d.downloadDir)) throw new Exception("Tam bir klasör yolu gir.");
                    d.downloadDir = Path.GetFullPath(d.downloadDir);
                    Directory.CreateDirectory(d.downloadDir);
                }
                catch (Exception ex) { d.downloadDir = prevDir; Settings.Save(); return Resp.Error(400, "Klasör kullanılamıyor: " + ex.Message); }
            }
            Settings.Save();
            Spare.Kill();
            return Resp.J(d);
        }
    }
}
