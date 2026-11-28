using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LRMediaDownloader
{
    public class JobOpts
    {
        public string mode = "video";
        public string quality = "best";
        public bool fmtHasVideo, fmtHasAudio;
        public string container = "mp4";
        public string audioFormat = "mp3";
        public string audioQuality = "0";
        public string subs = "off";
        public string subLangs = "";
        public bool autoSubs;
        public string start = "", end = "";
        public bool embedThumbnail = true, embedMetadata = true, embedChapters = true, sponsorBlock;
        public bool impersonate;
        public bool noCookies;
    }

    public class Job
    {
        public string id, url, src, title = "", site = "", uploader = "", thumb, playlist, label = "", mode = "video";
        public List<string> thumbUrls = new List<string>();
        public int index;
        public double duration;
        public JobOpts o = new JobOpts();
        public string status = "queued";
        public string stage = "";
        public double percent = -1;
        public long downloaded, total, size;
        public bool totalApprox;
        public double speed, eta;
        public int stream, streams;
        public string file = "", dir = "", temp = "";
        public string error = "", hint = "";
        public long createdAt, startedAt, finishedAt;

        [ScriptIgnore] public List<string> log = new List<string>();
        [ScriptIgnore] internal ProcJob pj;
        [ScriptIgnore] public string stopAs;
        [ScriptIgnore] public Dictionary<string, long> doneBytes = new Dictionary<string, long>();
        [ScriptIgnore] public long approx;
        [ScriptIgnore] public string lastError;
        [ScriptIgnore] public bool running;
        [ScriptIgnore] public long rv;

        internal void Ui(StringBuilder sb)
        {
            sb.Append("{\"id\":"); Json.Esc(sb, id);
            S(sb, "url", url); S(sb, "title", title); S(sb, "site", site); S(sb, "thumb", thumb); S(sb, "playlist", playlist);
            S(sb, "label", label); S(sb, "mode", mode); S(sb, "status", status); S(sb, "stage", stage); S(sb, "file", file);
            S(sb, "dir", dir); S(sb, "error", error); S(sb, "hint", hint);
            N(sb, "index", index); N(sb, "duration", duration); N(sb, "percent", percent); N(sb, "downloaded", downloaded);
            N(sb, "total", total); N(sb, "size", size); N(sb, "speed", speed); N(sb, "eta", eta);
            N(sb, "createdAt", createdAt); N(sb, "finishedAt", finishedAt);
            sb.Append(",\"totalApprox\":").Append(totalApprox ? "true" : "false").Append('}');
        }

        static void S(StringBuilder sb, string k, string v) { sb.Append(",\"").Append(k).Append("\":"); Json.Esc(sb, v); }
        static void N(StringBuilder sb, string k, double v) { sb.Append(",\"").Append(k).Append("\":"); Json.Num(sb, v); }
    }

    class Downloads
    {
        public static readonly Downloads Instance = new Downloads();
        readonly object L = new object();
        List<Job> jobs = new List<Job>();
        volatile bool dirty;
        long rev = DateTime.UtcNow.Ticks / 10000, setRev;
        volatile bool stopping;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        public event Action<Job> Finished;

        string FilePath { get { return Path.Combine(Program.DataDir, "downloads.json"); } }
        static bool Active(Job j) { return j.status == "downloading" || j.status == "processing"; }

        public int ActiveCount { get { lock (L) return jobs.Count(Active); } }
        public int QueuedCount { get { lock (L) return jobs.Count(j => j.status == "queued"); } }
        public void Kick() { wake.Set(); }

        void Touch(Job j, bool persist)
        {
            j.rv = ++rev;
            if (persist) dirty = true;
            Changes.Signal();
        }

        void TouchSet()
        {
            setRev = ++rev;
            dirty = true;
            Changes.Signal();
        }

        public void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    jobs = Json.Read<List<Job>>(File.ReadAllText(FilePath, Encoding.UTF8)) ?? new List<Job>();
            }
            catch (Exception ex) { Log.Write("Downloads load: " + ex.Message); jobs = new List<Job>(); }
            foreach (var j in jobs)
            {
                if (j.status == "completed") ResolveFile(j);
                if (j.o == null) j.o = new JobOpts();
                if (j.thumbUrls == null) j.thumbUrls = new List<string>();
                j.log = new List<string>();
                j.doneBytes = new Dictionary<string, long>();
                if (j.thumbUrls.Count > 0) j.thumb = Thumbs.Register(j.thumbUrls);
                if (Active(j) || j.status == "queued")
                {
                    j.status = Settings.D.autoResume ? "queued" : "paused";
                    j.stage = "";
                }
                j.speed = 0; j.eta = 0;
                j.rv = rev;
            }
            setRev = rev;
        }

        readonly object saveLock = new object();

        void Save()
        {
            lock (saveLock)
            {
                string text;
                lock (L) { text = Json.Write(jobs); dirty = false; }
                try
                {
                    var tmp = FilePath + ".tmp";
                    File.WriteAllText(tmp, text, Encoding.UTF8);
                    if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
                }
                catch (Exception ex)
                {
                    Log.Write("Downloads save: " + ex.Message);
                    try { File.WriteAllText(FilePath, text, Encoding.UTF8); } catch { dirty = true; }
                }
            }
        }

        void SaveNow() { try { Save(); } catch (Exception ex) { Log.Write("SaveNow: " + ex.Message); } }

        static void ResolveFile(Job j)
        {
            try
            {
                if (string.IsNullOrEmpty(j.file) || File.Exists(j.file) || j.file.IndexOf('�') < 0) return;
                var dir = Path.GetDirectoryName(j.file);
                if (!Directory.Exists(dir)) return;
                var name = Path.GetFileName(j.file);
                var rx = new System.Text.RegularExpressions.Regex("^" + string.Join(".{1,2}", name.Split('�').Select(System.Text.RegularExpressions.Regex.Escape)) + "$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var hit = Directory.GetFiles(dir).FirstOrDefault(f => rx.IsMatch(Path.GetFileName(f)));
                if (hit != null) { j.file = hit; j.size = new FileInfo(hit).Length; }
            }
            catch { }
        }

        public void Start()
        {
            new Thread(() =>
            {
                var saved = DateTime.UtcNow;
                while (!stopping)
                {
                    try
                    {
                        Schedule();
                        if (dirty && (DateTime.UtcNow - saved).TotalSeconds >= 2) { Save(); saved = DateTime.UtcNow; }
                    }
                    catch (Exception ex) { Log.Write("Schedule: " + ex); }
                    wake.WaitOne(1000);
                }
            }) { IsBackground = true, Name = "downloads" }.Start();
        }

        void Schedule()
        {
            lock (L)
            {
                var waiting = jobs.Where(j => j.status == "queued" && !j.running).OrderBy(j => j.createdAt).ToList();
                if (waiting.Count == 0) return;
                if (!Tools.Ready || Tools.Busy)
                {
                    string msg = Tools.Busy ? "İndirme motoru kuruluyor" : "İndirme motoru bekleniyor";
                    foreach (var j in waiting) if (j.stage != msg) { j.stage = msg; Touch(j, false); }
                    return;
                }
                int running = jobs.Count(j => j.running);
                foreach (var j in waiting)
                {
                    if (running >= Settings.D.maxConcurrent) { if (j.stage != "") { j.stage = ""; Touch(j, false); } continue; }
                    Launch(j);
                    running++;
                }
            }
        }

        void Launch(Job j)
        {
            j.running = true;
            j.status = "downloading";
            j.stage = "Hazırlanıyor";
            j.percent = -1;
            j.speed = j.eta = 0;
            j.error = j.hint = "";
            j.lastError = null;
            j.stopAs = null;
            j.doneBytes = new Dictionary<string, long>();
            j.stream = 0; j.streams = 0; j.approx = 0;
            if (j.startedAt == 0) j.startedAt = Time.Unix();
            Touch(j, false);
            new Thread(() => Run(j)) { IsBackground = true, Name = "dl " + j.id }.Start();
        }

        void Run(Job j)
        {
            int code = -1;
            try
            {
                var args = BuildArgs(j);
                AddLog(j, "yt-dlp " + string.Join(" ", args.Where(a => !a.StartsWith("download:LRP") && !a.StartsWith("postprocess:LRPP"))));
                using (var pj = new ProcJob())
                using (var p = new Process { StartInfo = Proc.Info(Tools.YtDlp, args) })
                {
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) OnLine(j, e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) OnLine(j, e.Data); };
                    p.Start();
                    pj.Add(p);
                    lock (L)
                    {
                        j.pj = pj;
                        if (j.stopAs != null) pj.Kill();
                    }
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();
                    code = p.ExitCode;
                    lock (L) j.pj = null;
                }
            }
            catch (Exception ex)
            {
                j.lastError = ex.Message;
                Log.Write("Download " + j.id + ": " + ex);
            }
            Finish(j, code);
        }

        void Finish(Job j, int code)
        {
            bool notify = false;
            string cleanup = null;
            lock (L)
            {
                j.running = false;
                j.speed = 0; j.eta = 0;
                var how = j.stopAs;
                j.stopAs = null;
                if (how == "paused") { j.status = "paused"; j.stage = ""; }
                else if (how == "queued") { j.status = "queued"; j.stage = ""; }
                else if (how == "canceled" || how == "removed")
                {
                    j.status = "canceled"; j.stage = ""; j.percent = -1; j.downloaded = j.total = 0;
                    cleanup = j.temp;
                }
                else if (code == 0)
                {
                    j.status = "completed";
                    j.stage = "";
                    j.percent = 100;
                    j.finishedAt = Time.Unix();
                    if (!string.IsNullOrEmpty(j.file) && File.Exists(j.file)) j.size = new FileInfo(j.file).Length;
                    else j.size = j.total;
                    if (j.o.subs == "embed") DeleteSubtitleFiles(j);
                    cleanup = j.temp;
                    notify = true;
                }
                else if (!j.o.noCookies && YtArgs.CookiesOn && Hints.IsCookieError(j.lastError))
                {
                    YtArgs.CookiesFailed(j.lastError);
                    j.o.noCookies = true;
                    j.status = "queued";
                    j.stage = "Tarayıcı çerezleri okunamadı, çerezsiz yeniden deneniyor";
                    AddLog(j, "Tarayıcı çerezleri okunamadı; çerezsiz yeniden deneniyor.");
                }
                else
                {
                    j.status = "failed";
                    j.stage = "";
                    j.finishedAt = Time.Unix();
                    j.error = j.lastError ?? ("İndirme tamamlanamadı (çıkış kodu " + code + ").");
                    j.hint = Hints.For(j.error);
                    notify = true;
                    Log.Write("Download failed " + j.id + " " + j.url + ": " + j.error);
                }
                Touch(j, true);
            }
            Kick();
            if (cleanup != null) DeleteTemp(cleanup);
            if (!stopping) SaveNow();
            if (notify && !stopping)
            {
                var f = Finished;
                if (f != null) try { f(j); } catch (Exception ex) { Log.Write("Finished event: " + ex.Message); }
            }
        }

        static void DeleteSubtitleFiles(Job j)
        {
            try
            {
                if (string.IsNullOrEmpty(j.file) || !File.Exists(j.file)) return;
                var dir = Path.GetDirectoryName(j.file);
                var stem = Path.GetFileNameWithoutExtension(j.file) + ".";
                var since = DateTime.UtcNow.AddSeconds(-(Time.Unix() - j.startedAt) - 60);
                foreach (var f in Directory.GetFiles(dir))
                {
                    var name = Path.GetFileName(f);
                    var ext = Path.GetExtension(f).ToLowerInvariant();
                    if (!name.StartsWith(stem, StringComparison.OrdinalIgnoreCase) || f.Equals(j.file, StringComparison.OrdinalIgnoreCase)) continue;
                    if (Array.IndexOf(new[] { ".vtt", ".srt", ".ass", ".ssa", ".ttml", ".srv1", ".srv2", ".srv3", ".json3", ".lrc" }, ext) < 0) continue;
                    if (File.GetLastWriteTimeUtc(f) < since) continue;
                    File.Delete(f);
                }
            }
            catch (Exception ex) { Log.Write("Subtitle cleanup: " + ex.Message); }
        }

        static void DeleteTemp(string temp)
        {
            if (string.IsNullOrEmpty(temp)) return;
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            try
            {
                var parent = Path.GetDirectoryName(temp);
                if (Path.GetFileName(parent) == ".lr-temp" && Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
                    Directory.Delete(parent);
            }
            catch { }
        }

        static string Template()
        {
            switch (Settings.D.filenameTemplate)
            {
                case "title_id": return "%(title).150B [%(id)s].%(ext)s";
                case "uploader_title": return "%(uploader,channel,uploader_id|Bilinmeyen).60B - %(title).150B.%(ext)s";
                case "custom":
                    var t = (Settings.D.customTemplate ?? "").Trim();
                    if (t.Length > 0)
                    {
                        if (!t.Contains("%(ext)")) t += ".%(ext)s";
                        return t;
                    }
                    break;
            }
            return "%(title).180B.%(ext)s";
        }

        static List<string> BuildArgs(Job j)
        {
            var o = j.o;
            var a = YtArgs.Common(!o.noCookies);
            if (o.impersonate) a.AddRange(YtArgs.Impersonate());
            a.AddRange(new[] { "--newline", "--progress", "--progress-delta", "0.5", "--no-simulate", "--no-mtime", "--retries", "10", "--fragment-retries", "10", "--concurrent-fragments", "4" });
            var rate = (Settings.D.rateLimit ?? "").Trim();
            if (rate.Length > 0) { a.Add("--limit-rate"); a.Add(rate); }

            Directory.CreateDirectory(j.dir);
            Directory.CreateDirectory(j.temp);
            try { File.SetAttributes(Path.GetDirectoryName(j.temp), FileAttributes.Directory | FileAttributes.Hidden); } catch { }
            a.Add("-P"); a.Add("home:" + j.dir);
            a.Add("-P"); a.Add("temp:" + j.temp);
            a.Add("-o"); a.Add(Template());

            bool byIndex = j.index > 0 && !string.IsNullOrEmpty(j.src);
            if (byIndex) { a.Add("--yes-playlist"); a.Add("--playlist-items"); a.Add(j.index.ToString(CultureInfo.InvariantCulture)); }
            else a.Add("--no-playlist");

            bool fmt = o.quality != null && o.quality.StartsWith("fmt:");
            if (o.mode == "audio")
            {
                a.Add("-f"); a.Add(fmt ? o.quality.Substring(4) : "ba/b");
                a.Add("-x");
                if (o.audioFormat != "original") { a.Add("--audio-format"); a.Add(o.audioFormat); }
                if (o.audioFormat == "mp3" || o.audioFormat == "m4a" || o.audioFormat == "opus")
                {
                    a.Add("--audio-quality");
                    a.Add(string.IsNullOrEmpty(o.audioQuality) || o.audioQuality == "0" ? "0" : o.audioQuality + "K");
                }
                if (o.embedThumbnail && o.audioFormat != "wav") { a.Add("--embed-thumbnail"); a.Add("--convert-thumbnails"); a.Add("jpg"); }
            }
            else
            {
                if (fmt)
                {
                    var id = o.quality.Substring(4);
                    a.Add("-f"); a.Add(o.fmtHasVideo && !o.fmtHasAudio ? id + "+ba/" + id : id);
                }
                else
                {
                    a.Add("-f"); a.Add("bv+ba/b");
                    int res;
                    var sort = new List<string> { int.TryParse(o.quality, out res) && res > 0 ? "res:" + res : "res", "fps" };
                    if (o.container == "mp4" && Settings.D.compatMode) { sort.Add("vcodec:h264"); sort.Add("acodec:aac"); }
                    else if (o.container == "webm") { sort.Add("vcodec:vp9"); sort.Add("acodec:opus"); }
                    a.Add("-S"); a.Add(string.Join(",", sort));
                }
                if (o.container == "mp4" || o.container == "mkv")
                {
                    a.Add("--merge-output-format"); a.Add(o.container);
                    a.Add("--remux-video"); a.Add(o.container);
                }
                else if (o.container == "webm")
                {
                    a.Add("--merge-output-format"); a.Add("webm/mkv");
                    a.Add("--remux-video"); a.Add("webm>webm/mkv");
                }
                if (o.subs != "off" && !string.IsNullOrWhiteSpace(o.subLangs))
                {
                    a.Add("--write-subs");
                    if (o.autoSubs) a.Add("--write-auto-subs");
                    a.Add("--sub-langs"); a.Add(o.subLangs);
                    if (o.subs == "embed") a.Add("--embed-subs");
                    else { a.Add("--convert-subs"); a.Add("srt"); }
                }
                if (o.embedChapters) a.Add("--embed-chapters");
                if (o.sponsorBlock) { a.Add("--sponsorblock-remove"); a.Add("sponsor,selfpromo,interaction"); }
                if (o.embedThumbnail && (o.container == "mp4" || o.container == "mkv")) { a.Add("--embed-thumbnail"); a.Add("--convert-thumbnails"); a.Add("jpg"); }
            }
            if (o.embedMetadata) a.Add("--embed-metadata");

            var st = (o.start ?? "").Trim();
            var en = (o.end ?? "").Trim();
            if (st.Length > 0 || en.Length > 0)
            {
                a.Add("--download-sections"); a.Add("*" + (st.Length > 0 ? st : "0") + "-" + (en.Length > 0 ? en : "inf"));
                a.Add("--force-keyframes-at-cuts");
            }

            a.Add("--progress-template");
            a.Add("download:LRP %(progress.status)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s|%(progress.fragment_index)s|%(progress.fragment_count)s|%(info.format_id)s|%(info.vcodec)s");
            a.Add("--progress-template");
            a.Add("postprocess:LRPP %(progress.status)s|%(progress.postprocessor)s");
            a.Add("--print"); a.Add("video:LRT %(extractor_key)s|%(duration)s|%(thumbnail)s|%(title)s");
            a.Add("--print"); a.Add("before_dl:LRI %(format_id)s|%(filesize,filesize_approx)s");
            a.Add("--print"); a.Add("after_move:LRF %(filepath)s");
            a.Add("--");
            a.Add(byIndex ? j.src : j.url);
            return a;
        }

        static long L64(string s) { double d; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? (long)d : 0; }
        static double Dbl(string s) { double d; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; }

        void AddLog(Job j, string line)
        {
            lock (L)
            {
                j.log.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + line);
                if (j.log.Count > 150) j.log.RemoveRange(0, j.log.Count - 150);
            }
        }

        void OnLine(Job j, string line)
        {
            if (line.StartsWith("LRP ")) { Progress(j, line.Substring(4)); return; }
            if (line.StartsWith("LRPP ")) { PostProcess(j, line.Substring(5)); return; }
            if (line.StartsWith("LRI "))
            {
                var f = line.Substring(4).Split('|');
                lock (L)
                {
                    j.streams = f[0].Split('+').Length;
                    j.approx = f.Length > 1 ? L64(f[1]) : 0;
                    j.doneBytes.Clear();
                    Touch(j, false);
                }
                return;
            }
            if (line.StartsWith("LRT "))
            {
                var f = line.Substring(4).Split(new[] { '|' }, 4);
                lock (L)
                {
                    if (f.Length > 0 && f[0] != "NA" && string.IsNullOrEmpty(j.site)) j.site = f[0];
                    if (f.Length > 1 && j.duration <= 0) j.duration = Dbl(f[1]);
                    if (f.Length > 2 && f[2] != "NA" && f[2].StartsWith("http") && j.thumbUrls.Count == 0)
                    {
                        j.thumbUrls = new List<string> { f[2] };
                        j.thumb = Thumbs.Register(j.thumbUrls);
                        Thumbs.Prefetch(j.thumb);
                    }
                    if (f.Length > 3 && f[3] != "NA" && (string.IsNullOrEmpty(j.title) || j.title == j.url)) j.title = f[3];
                    Touch(j, true);
                }
                return;
            }
            if (line.StartsWith("LRF "))
            {
                lock (L) { j.file = line.Substring(4).Trim(); Touch(j, true); }
                AddLog(j, "Dosya: " + j.file);
                return;
            }
            AddLog(j, line);
            if (line.StartsWith("ERROR:")) lock (L) j.lastError = Hints.Clean(line.Substring(6));
        }

        void Progress(Job j, string s)
        {
            var f = s.Split('|');
            if (f.Length < 10) return;
            string status = f[0], fmt = f[8], vcodec = f[9];
            long dl = L64(f[1]), tot = L64(f[2]), est = L64(f[3]);
            double spd = Dbl(f[4]), eta = Dbl(f[5]), fi = Dbl(f[6]), fc = Dbl(f[7]);
            lock (L)
            {
                if (j.stopAs != null) return;
                j.status = "downloading";
                long t = tot > 0 ? tot : est;
                bool approx = tot <= 0;
                long curDl = 0, curTot = 0;
                if (status == "finished") j.doneBytes[fmt] = Math.Max(dl, t);
                else { curDl = dl; curTot = t; }
                long sumDone = 0;
                foreach (var kv in j.doneBytes) if (kv.Key != fmt || status == "finished") sumDone += kv.Value;
                int n = Math.Max(1, j.streams);
                int done = j.doneBytes.Count - (status != "finished" && j.doneBytes.ContainsKey(fmt) ? 1 : 0);
                j.stream = Math.Min(n, done + (status == "finished" ? 0 : 1));
                j.downloaded = sumDone + curDl;
                long known = sumDone + curTot;
                double pct;
                if (n > 1 && j.approx > 0)
                {
                    j.total = Math.Max(j.approx, known);
                    j.totalApprox = true;
                    pct = j.total > 0 ? (double)j.downloaded / j.total : -1;
                }
                else if (n > 1)
                {
                    j.total = known;
                    j.totalApprox = true;
                    double cur = status == "finished" ? 0 : curTot > 0 ? (double)curDl / curTot : 0;
                    pct = (done + cur) / n;
                }
                else
                {
                    j.total = known;
                    j.totalApprox = approx;
                    pct = status == "finished" ? 1 : curTot > 0 ? (double)curDl / curTot : (fc > 0 ? fi / fc : -1);
                }
                j.percent = pct < 0 ? -1 : Math.Min(100, Math.Max(0, pct * 100));
                j.speed = spd;
                j.eta = eta;
                if (n > 1) j.stage = (vcodec == "none" ? "Ses akışı indiriliyor" : "Video akışı indiriliyor") + " (" + j.stream + "/" + n + ")";
                else j.stage = "İndiriliyor";
                Touch(j, false);
            }
        }

        static readonly Dictionary<string, string> PpNames = new Dictionary<string, string>
        {
            { "Merger", "Görüntü ve ses birleştiriliyor" },
            { "FFmpegMerger", "Görüntü ve ses birleştiriliyor" },
            { "FFmpegExtractAudio", "Ses dönüştürülüyor" },
            { "ExtractAudio", "Ses dönüştürülüyor" },
            { "FFmpegVideoRemuxer", "Dosya biçimi değiştiriliyor" },
            { "VideoRemuxer", "Dosya biçimi değiştiriliyor" },
            { "FFmpegVideoConvertor", "Video dönüştürülüyor" },
            { "VideoConvertor", "Video dönüştürülüyor" },
            { "EmbedThumbnail", "Kapak resmi ekleniyor" },
            { "FFmpegThumbnailsConvertor", "Kapak resmi hazırlanıyor" },
            { "ThumbnailsConvertor", "Kapak resmi hazırlanıyor" },
            { "FFmpegMetadata", "Bilgiler yazılıyor" },
            { "Metadata", "Bilgiler yazılıyor" },
            { "FFmpegEmbedSubtitle", "Altyazılar ekleniyor" },
            { "EmbedSubtitle", "Altyazılar ekleniyor" },
            { "FFmpegSubtitlesConvertor", "Altyazılar dönüştürülüyor" },
            { "SubtitlesConvertor", "Altyazılar dönüştürülüyor" },
            { "SponsorBlock", "Sponsorlu bölümler bulunuyor" },
            { "ModifyChapters", "Bölümler düzenleniyor" },
            { "MoveFiles", "Dosya taşınıyor" },
            { "MoveFilesAfterDownload", "Dosya taşınıyor" },
        };

        void PostProcess(Job j, string s)
        {
            var f = s.Split('|');
            if (f.Length < 2 || f[0] != "started") return;
            string name;
            if (!PpNames.TryGetValue(f[1], out name))
                name = f[1].StartsWith("Fixup") || f[1].StartsWith("FFmpegFixup") ? "Dosya onarılıyor" : "İşleniyor";
            lock (L)
            {
                if (j.stopAs != null) return;
                j.status = "processing";
                j.stage = name;
                j.speed = 0; j.eta = 0;
                Touch(j, false);
            }
        }

        public string Snapshot(long since)
        {
            lock (L)
            {
                if (since == rev) return null;
                bool full = since <= 0 || since > rev;
                var sb = new StringBuilder(1024);
                sb.Append("{\"rev\":").Append(rev);
                if (full || setRev > since)
                {
                    sb.Append(",\"ids\":[");
                    bool first = true;
                    foreach (var j in jobs.OrderByDescending(x => x.createdAt))
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Json.Esc(sb, j.id);
                    }
                    sb.Append(']');
                }
                sb.Append(",\"jobs\":[");
                bool any = false;
                foreach (var j in jobs)
                {
                    if (!full && j.rv <= since) continue;
                    if (any) sb.Append(',');
                    any = true;
                    j.Ui(sb);
                }
                return sb.Append("]}").ToString();
            }
        }

        public List<Job> ActiveJobs()
        {
            lock (L) return jobs.Where(j => Active(j) || j.status == "queued").OrderBy(j => Active(j) ? 0 : 1).ThenBy(j => j.createdAt).ToList();
        }

        public string LogOf(string id)
        {
            lock (L)
            {
                var j = jobs.FirstOrDefault(x => x.id == id);
                return j == null ? null : string.Join("\n", j.log);
            }
        }

        public List<Job> Create(List<Dictionary<string, object>> items, JobOpts o, string playlist)
        {
            var created = new List<Job>();
            string root = Settings.D.downloadDir;
            if (string.IsNullOrWhiteSpace(root)) root = Settings.D.downloadDir = Settings.DefaultDir();
            string dir = root;
            if (Settings.D.subfolders) dir = Path.Combine(dir, o.mode == "audio" ? "Ses" : "Video");
            if (!string.IsNullOrWhiteSpace(playlist) && Settings.D.playlistFolder) dir = Path.Combine(dir, Fmt.SafeName(playlist));
            long now = Time.Unix();
            lock (L)
            {
                int i = 0;
                foreach (var it in items)
                {
                    var url = Json.Str(it, "url");
                    var src = Json.Str(it, "src");
                    int index = (int)Json.Num(it, "index", 0);
                    if (string.IsNullOrEmpty(url) && string.IsNullOrEmpty(src)) continue;
                    var j = new Job
                    {
                        id = Guid.NewGuid().ToString("N").Substring(0, 12),
                        url = url ?? src,
                        src = string.IsNullOrEmpty(url) ? src : null,
                        index = string.IsNullOrEmpty(url) ? index : 0,
                        title = Json.Str(it, "title") ?? "",
                        site = Json.Str(it, "site") ?? "",
                        uploader = Json.Str(it, "uploader") ?? "",
                        duration = Json.Num(it, "duration", 0),
                        playlist = string.IsNullOrWhiteSpace(playlist) ? null : playlist,
                        mode = o.mode,
                        o = Clone(o),
                        label = Json.Str(it, "label") ?? "",
                        createdAt = now * 1000 + i++,
                        dir = dir,
                    };
                    j.temp = Path.Combine(root, ".lr-temp", j.id);
                    var tk = Json.Str(it, "thumb");
                    if (tk != null) { j.thumbUrls = Thumbs.Urls(tk); if (j.thumbUrls.Count > 0) j.thumb = tk; }
                    jobs.Add(j);
                    created.Add(j);
                    Thumbs.Prefetch(j.thumb);
                }
                TouchSet();
                foreach (var j in created) j.rv = rev;
            }
            Kick();
            SaveNow();
            return created;
        }

        static JobOpts Clone(JobOpts o) { return Json.Read<JobOpts>(Json.Write(o)); }

        public string Action(string id, string action)
        {
            string cleanup = null, open = null, folder = null;
            lock (L)
            {
                var j = jobs.FirstOrDefault(x => x.id == id);
                if (j == null) return "İndirme bulunamadı";
                switch (action)
                {
                    case "pause":
                        if (j.running) { j.stopAs = "paused"; if (j.pj != null) j.pj.Kill(); j.stage = "Duraklatılıyor"; }
                        else if (j.status == "queued") { j.status = "paused"; j.stage = ""; }
                        break;
                    case "resume":
                        if (j.status == "paused") { j.status = "queued"; j.stage = ""; }
                        break;
                    case "cancel":
                        if (j.running) { j.stopAs = "canceled"; if (j.pj != null) j.pj.Kill(); j.stage = "İptal ediliyor"; }
                        else if (j.status == "queued" || j.status == "paused")
                        {
                            j.status = "canceled"; j.stage = ""; j.percent = -1; j.downloaded = j.total = 0;
                            cleanup = j.temp;
                        }
                        break;
                    case "retry":
                        if (!j.running && (j.status == "failed" || j.status == "canceled" || j.status == "completed"))
                        {
                            j.status = "queued"; j.stage = ""; j.error = j.hint = ""; j.percent = -1;
                            j.downloaded = j.total = 0; j.file = ""; j.size = 0; j.finishedAt = 0;
                        }
                        break;
                    case "remove":
                        if (j.running) { j.stopAs = "removed"; if (j.pj != null) j.pj.Kill(); }
                        else if (j.status != "completed") cleanup = j.temp;
                        jobs.Remove(j);
                        break;
                    case "open":
                        ResolveFile(j);
                        if (string.IsNullOrEmpty(j.file) || !File.Exists(j.file)) return "Dosya bulunamadı. Taşınmış ya da silinmiş olabilir.";
                        open = j.file;
                        break;
                    case "folder":
                        ResolveFile(j);
                        if (!string.IsNullOrEmpty(j.file) && File.Exists(j.file)) open = "/select," + j.file;
                        else if (Directory.Exists(j.dir)) folder = j.dir;
                        else return "Klasör bulunamadı";
                        break;
                    default:
                        return "Bilinmeyen işlem";
                }
                if (action == "remove") TouchSet(); else Touch(j, true);
            }
            if (action == "resume" || action == "retry") Kick();
            if (cleanup != null) DeleteTemp(cleanup);
            if (action != "open" && action != "folder") SaveNow();
            try
            {
                if (open != null && open.StartsWith("/select,")) Process.Start("explorer.exe", "/select,\"" + open.Substring(8) + "\"");
                else if (open != null) Process.Start(new ProcessStartInfo(open) { UseShellExecute = true });
                else if (folder != null) Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch (Exception ex) { return "Açılamadı: " + ex.Message; }
            return null;
        }

        public void Bulk(string action)
        {
            List<string> ids;
            lock (L)
            {
                switch (action)
                {
                    case "pause": ids = jobs.Where(j => j.running || j.status == "queued").Select(j => j.id).ToList(); break;
                    case "resume": ids = jobs.Where(j => j.status == "paused").Select(j => j.id).ToList(); break;
                    case "cancel": ids = jobs.Where(j => j.running || j.status == "queued" || j.status == "paused").Select(j => j.id).ToList(); break;
                    case "retry": ids = jobs.Where(j => j.status == "failed").Select(j => j.id).ToList(); break;
                    case "clear": ids = jobs.Where(j => !j.running && (j.status == "completed" || j.status == "canceled" || j.status == "failed")).Select(j => j.id).ToList(); action = "remove"; break;
                    default: return;
                }
            }
            foreach (var id in ids) Action(id, action);
        }

        public void PauseAll() { Bulk("pause"); }

        public void Shutdown()
        {
            stopping = true;
            List<Job> running;
            lock (L)
            {
                running = jobs.Where(j => j.running).ToList();
                foreach (var j in running)
                {
                    j.stopAs = Settings.D.autoResume ? "queued" : "paused";
                    if (j.pj != null) j.pj.Kill();
                }
            }
            var until = DateTime.UtcNow.AddSeconds(4);
            while (DateTime.UtcNow < until && running.Any(j => j.running)) Thread.Sleep(50);
            Save();
        }
    }
}
