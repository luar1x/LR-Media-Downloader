using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LRMediaDownloader
{
    static class Preview
    {
        class PFormat
        {
            public string id, url, proto, ext, vc, ac;
            public bool hasV, hasA;
            public double res, abr, tbr;
            public DateTime availableAt;
            public Dictionary<string, string> headers = new Dictionary<string, string>();
        }

        class Plan
        {
            public string kind;
            public PFormat a, b;
            public bool video;
        }

        class Source
        {
            public Plan video, audio;
            public List<PFormat> formats;
            public double duration;
            public DateTime at;
            public readonly object peakLock = new object();
            public int[] bins;
            public volatile int filled = -1;
            public volatile bool done;
        }

        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        static readonly object L = new object();
        static readonly Dictionary<string, Source> map = new Dictionary<string, Source>();
        static readonly string[] BrowserExt = { "mp4", "m4a", "webm", "mp3", "ogg", "opus", "aac", "m4v" };
        static readonly string[] PlayV = { "avc", "h264", "vp9", "vp09", "av01", "vp8" };
        static readonly string[] PlayA = { "mp4a", "aac", "opus", "mp3", "vorbis", "flac" };

        static bool Direct(PFormat f) { return f.proto == "https" || f.proto == "http"; }
        static bool Readable(PFormat f) { return Direct(f) || f.proto.StartsWith("m3u8"); }
        static bool OkV(PFormat f) { return f.vc.Length == 0 || PlayV.Any(p => f.vc.StartsWith(p)); }
        static bool OkA(PFormat f) { return f.ac.Length == 0 || PlayA.Any(p => f.ac.StartsWith(p)); }
        static bool Browser(PFormat f) { return Direct(f) && Array.IndexOf(BrowserExt, f.ext) >= 0 && (!f.hasV || OkV(f)) && (!f.hasA || OkA(f)); }
        static double ResScore(PFormat f) { return f.res <= 0 ? 2000 : f.res <= 1088 ? 1088 - f.res : 2000 + f.res; }
        static double ConvScore(PFormat f) { return f.res <= 0 ? 2000 : f.res <= 740 ? 740 - f.res : 1000 + f.res; }
        static int CodecRank(PFormat f) { return f.vc.StartsWith("vp9") || f.vc.StartsWith("vp09") ? 0 : f.vc.StartsWith("avc") ? 1 : f.vc.StartsWith("av01") ? 2 : 3; }
        static double AudioScore(PFormat f) { return Math.Abs((f.abr > 0 ? f.abr : f.tbr > 0 ? f.tbr : 128) - 128) - (f.ac.StartsWith("mp4a") ? 20 : 0); }

        public static Dictionary<string, object> Register(Dictionary<string, object> info)
        {
            var list = new List<PFormat>();
            var raw = Json.Arr(info, "formats");
            if (raw.Count == 0 && Json.Str(info, "url") != null) raw.Add(info);
            var top = Json.Dict(info, "http_headers");
            foreach (var o in raw)
            {
                var d = o as Dictionary<string, object>;
                var url = Json.Str(d, "url");
                if (url == null || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                var ext = (Json.Str(d, "ext") ?? "").ToLowerInvariant();
                var note = Json.Str(d, "format_note") ?? "";
                if (ext == "mhtml" || note.IndexOf("storyboard", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                var vc = (Json.Str(d, "vcodec") ?? "").ToLowerInvariant();
                var ac = (Json.Str(d, "acodec") ?? "").ToLowerInvariant();
                var f = new PFormat
                {
                    id = Json.Str(d, "format_id") ?? "",
                    url = url,
                    proto = (Json.Str(d, "protocol") ?? "https").ToLowerInvariant(),
                    ext = ext,
                    vc = vc == "none" ? "" : vc,
                    ac = ac == "none" ? "" : ac,
                    hasV = vc != "none" && Json.Str(d, "resolution") != "audio only",
                    hasA = ac != "none",
                    abr = Json.Num(d, "abr", 0),
                    tbr = Json.Num(d, "tbr", 0),
                };
                double w = Json.Num(d, "width", 0), h = Json.Num(d, "height", 0), av = Json.Num(d, "available_at", 0);
                f.res = w > 0 && h > 0 ? Math.Min(w, h) : h;
                if (av > 0) f.availableAt = Epoch.AddSeconds(av);
                if (!f.hasV && !f.hasA) continue;
                foreach (var src in new[] { top, Json.Dict(d, "http_headers") })
                    if (src != null) foreach (var kv in src) if (kv.Value != null) f.headers[kv.Key] = Convert.ToString(kv.Value, CultureInfo.InvariantCulture);
                list.Add(f);
            }
            if (list.Count == 0) return null;
            var s = new Source { video = PlanVideo(list), audio = PlanAudio(list), formats = list, duration = Json.Num(info, "duration", 0), at = DateTime.UtcNow };
            if (s.video == null && s.audio == null) return null;
            if (s.video == null) s.video = s.audio;
            if (s.audio == null) s.audio = s.video.b != null ? new Plan { kind = "ffmpeg", a = s.video.b } : new Plan { kind = s.video.kind, a = s.video.a, video = false };
            var key = Guid.NewGuid().ToString("N");
            lock (L)
            {
                map[key] = s;
                foreach (var old in map.Where(kv => (DateTime.UtcNow - kv.Value.at).TotalHours > 5).Select(kv => kv.Key).ToList()) map.Remove(old);
                while (map.Count > 40) map.Remove(map.OrderBy(kv => kv.Value.at).First().Key);
            }
            if (s.duration > 0 && s.duration <= 1200) StartPeaks(s);
            return new Dictionary<string, object>
            {
                { "key", key },
                { "video", Describe(s.video) },
                { "audio", Describe(s.audio) },
            };
        }

        static object Describe(Plan p)
        {
            var d = new Dictionary<string, object> { { "kind", p.kind }, { "video", p.video } };
            if (p.kind == "ffmpeg")
                d["mime"] = p.video ? "video/mp4; codecs=\"avc1.640028" + (p.b != null || p.a.hasA ? ", mp4a.40.2" : "") + "\"" : "audio/mp4; codecs=\"mp4a.40.2\"";
            return d;
        }

        static Plan PlanVideo(List<PFormat> l)
        {
            var both = l.Where(f => f.hasV && f.hasA).OrderBy(ResScore).ToList();
            var direct = both.FirstOrDefault(Browser);
            var vDirect = l.Where(f => f.hasV && !f.hasA && Browser(f) && f.res > 0).OrderBy(f => ResScore(f) + CodecRank(f)).FirstOrDefault();
            var aDirect = l.Where(f => f.hasA && !f.hasV && Browser(f)).OrderBy(AudioScore).FirstOrDefault();
            if (vDirect != null && aDirect != null && ResScore(vDirect) < 2000 && (direct == null || vDirect.res > direct.res))
                return new Plan { kind = "dual", a = vDirect, b = aDirect, video = true };
            if (direct != null && ResScore(direct) < 2000) return new Plan { kind = "direct", a = direct, video = true };
            var vOnly = l.Where(f => f.hasV && !f.hasA && Readable(f)).OrderBy(f => ConvScore(f) + (f.vc.StartsWith("avc") ? 0 : 30)).FirstOrDefault();
            var aOnly = l.Where(f => f.hasA && !f.hasV && Readable(f)).OrderBy(AudioScore).FirstOrDefault();
            var readable = both.Where(Readable).OrderBy(ConvScore).FirstOrDefault();
            if (readable != null && (vOnly == null || ConvScore(readable) <= ConvScore(vOnly) + 200)) return new Plan { kind = "ffmpeg", a = readable, video = true };
            if (vOnly != null) return new Plan { kind = "ffmpeg", a = vOnly, b = aOnly, video = true };
            if (direct != null) return new Plan { kind = "direct", a = direct, video = true };
            return null;
        }

        static Plan PlanAudio(List<PFormat> l)
        {
            var aOnly = l.Where(f => f.hasA && !f.hasV).OrderBy(AudioScore).ToList();
            var direct = aOnly.FirstOrDefault(Browser);
            if (direct != null) return new Plan { kind = "direct", a = direct };
            var readable = aOnly.FirstOrDefault(Readable);
            if (readable != null) return new Plan { kind = "ffmpeg", a = readable };
            var both = l.Where(f => f.hasV && f.hasA).OrderBy(f => f.res > 0 ? f.res : 99999).ToList();
            var bd = both.FirstOrDefault(Browser);
            if (bd != null) return new Plan { kind = "direct", a = bd };
            var br = both.FirstOrDefault(Readable);
            if (br != null) return new Plan { kind = "ffmpeg", a = br };
            return null;
        }

        public static Resp Serve(Req q)
        {
            var seg = q.Path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            Source s = null;
            if (seg.Length >= 3) lock (L) map.TryGetValue(seg[1], out s);
            if (s == null) return Resp.Text(404, "Önizleme bulunamadı");
            double t;
            if (!double.TryParse(q.Q("t") ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out t) || t < 0) t = 0;
            if (seg[2] == "peaks") return Peaks(s);
            var p = seg[2] == "audio" ? s.audio : s.video;
            if (p.kind == "dual") return Direct(q, seg.Length > 3 && seg[3] == "a" ? p.b : p.a);
            if (p.kind == "direct") return Direct(q, p.a);
            return Live(q, p, t, seg[2] == "audio");
        }

        static readonly Dictionary<string, LiveSession> lives = new Dictionary<string, LiveSession>();

        static Resp Live(Req q, Plan p, double t, bool audioOnly)
        {
            var id = q.Q("id") ?? "";
            int n;
            int.TryParse(q.Q("n") ?? "0", out n);
            if (id.Length == 0) return Resp.Text(400, "Önizleme akışı belirtilmedi");
            bool stopping = q.Q("stop") == "1";
            if (!stopping && n == 0)
            {
                WaitAvailable(p.a);
                if (p.b != null) WaitAvailable(p.b);
            }
            LiveSession s = null;
            var stale = new List<LiveSession>();
            lock (lives)
            {
                foreach (var kv in lives.ToList())
                    if (stopping ? kv.Key == id : kv.Key != id && (n == 0 || (DateTime.UtcNow - kv.Value.At).TotalMinutes > 5)) { stale.Add(kv.Value); lives.Remove(kv.Key); }
                if (!stopping)
                {
                    if (n > 0) lives.TryGetValue(id, out s);
                    else if (Tools.Ffmpeg != null) lives[id] = s = new LiveSession(FfmpegArgs(p, t, audioOnly));
                    if (s != null) s.At = DateTime.UtcNow;
                }
            }
            foreach (var x in stale) x.Dispose();
            if (stopping) return Resp.Raw("{}");
            if (s == null) return Resp.Text(Tools.Ffmpeg == null ? 503 : 410, "Önizleme akışı kapandı");
            var chunk = s.Next();
            if (chunk == null)
            {
                lock (lives) lives.Remove(id);
                s.Dispose();
                return new Resp { Code = 204, Type = "application/octet-stream" };
            }
            return new Resp { Type = "application/octet-stream", Body = chunk };
        }

        class LiveSession : IDisposable
        {
            readonly FfmpegStream src;
            readonly BlockingCollection<byte[]> queue = new BlockingCollection<byte[]>(32);
            readonly CancellationTokenSource stop = new CancellationTokenSource();
            public DateTime At = DateTime.UtcNow;

            public LiveSession(List<string> args)
            {
                src = new FfmpegStream(args);
                new Thread(Pump) { IsBackground = true, Name = "preview" }.Start();
            }

            void Pump()
            {
                try
                {
                    var buf = new byte[65536];
                    int n;
                    while ((n = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        var c = new byte[n];
                        Buffer.BlockCopy(buf, 0, c, 0, n);
                        queue.Add(c, stop.Token);
                    }
                }
                catch { }
                finally { queue.CompleteAdding(); }
            }

            public byte[] Next()
            {
                byte[] first;
                try { if (!queue.TryTake(out first, 20000, stop.Token)) return queue.IsCompleted ? null : new byte[0]; }
                catch (OperationCanceledException) { return null; }
                var ms = new MemoryStream();
                ms.Write(first, 0, first.Length);
                byte[] more;
                while (ms.Length < (1 << 20) && queue.TryTake(out more)) ms.Write(more, 0, more.Length);
                return ms.ToArray();
            }

            public void Dispose()
            {
                stop.Cancel();
                src.Dispose();
            }
        }

        const int PeakBins = 1600, FetchChunk = 1 << 20;

        static void StartPeaks(Source s)
        {
            lock (s.peakLock)
            {
                if (s.bins != null) return;
                s.bins = new int[PeakBins];
                s.filled = 0;
            }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { ComputePeaks(s); }
                catch (Exception ex) { Log.Write("Peaks: " + ex.Message); }
                finally { s.done = true; }
            });
        }

        static Resp Peaks(Source s)
        {
            StartPeaks(s);
            bool done = s.done;
            int n = Math.Min(s.filled, PeakBins);
            var bins = s.bins;
            int top = 1;
            for (int i = 0; i < n; i++) if (bins[i] > top) top = bins[i];
            var sb = new StringBuilder(48 + n * 4);
            sb.Append("{\"total\":").Append(PeakBins).Append(",\"done\":").Append(done ? "true" : "false").Append(",\"peaks\":[");
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append((int)Math.Round(255 * Math.Pow(bins[i] / (double)top, 0.7)));
            }
            return Resp.Raw(sb.Append("]}").ToString());
        }

        static PFormat PeakFormat(Source s)
        {
            var small = s.formats.Where(f => f.hasA && !f.hasV && Direct(f) && OkA(f)).OrderBy(f => f.abr > 0 ? f.abr : f.tbr > 0 ? f.tbr : 9999).FirstOrDefault();
            if (small != null) return small;
            var p = s.audio;
            return p == null ? null : p.kind == "dual" ? p.b : p.a;
        }

        static void ComputePeaks(Source s)
        {
            var f = PeakFormat(s);
            if (f == null || s.duration <= 0 || Tools.Ffmpeg == null) return;
            bool feed = Direct(f);
            var a = new List<string> { "-hide_banner", "-loglevel", "error" };
            if (feed) { a.Add("-i"); a.Add("pipe:0"); }
            else
            {
                a.Add("-nostdin");
                WaitAvailable(f);
                AddInput(a, f, 0);
            }
            a.AddRange(new[] { "-map", "0:a:0", "-vn", "-ac", "1", "-ar", "8000", "-f", "s16le", "pipe:1" });
            double per = Math.Max(1, s.duration * 8000 / PeakBins);
            var sw = Stopwatch.StartNew();
            using (var job = new ProcJob())
            using (var proc = new Process { StartInfo = Proc.Info(Tools.Ffmpeg, a) })
            {
                proc.StartInfo.RedirectStandardInput = feed;
                proc.ErrorDataReceived += (o, e) => { };
                proc.Start();
                job.Add(proc);
                proc.BeginErrorReadLine();
                if (feed)
                {
                    var input = proc.StandardInput.BaseStream;
                    new Thread(() =>
                    {
                        try { Fetch(f, input); }
                        catch (Exception ex) { Log.Write("Peaks: " + ex.Message); }
                        finally { try { input.Close(); } catch { } }
                    }) { IsBackground = true, Name = "peaks" }.Start();
                }
                var src = proc.StandardOutput.BaseStream;
                var bins = s.bins;
                var buf = new byte[65536];
                int n, carry = -1, max = 0, idx = 0;
                double count = 0;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    int i = 0;
                    if (carry >= 0) { Take((short)(carry | (buf[0] << 8)), ref max, ref count, per, bins, ref idx); carry = -1; i = 1; }
                    for (; i + 1 < n; i += 2) Take((short)(buf[i] | (buf[i + 1] << 8)), ref max, ref count, per, bins, ref idx);
                    if (i < n) carry = buf[i];
                    s.filled = Math.Min(idx, PeakBins);
                    if (sw.Elapsed.TotalSeconds > 240) break;
                }
                if (count > 0 && idx < PeakBins) bins[idx++] = max;
                s.filled = Math.Min(idx, PeakBins);
                job.Kill();
            }
        }

        static void Take(short sample, ref int max, ref double count, double per, int[] bins, ref int idx)
        {
            int v = sample < 0 ? -sample : sample;
            if (v > max) max = v;
            if (++count >= per)
            {
                if (idx < bins.Length) bins[idx] = max;
                idx++;
                max = 0;
                count -= per;
            }
        }

        static void Fetch(PFormat f, Stream dst)
        {
            HttpWebRequest req;
            long total;
            using (var r = Open(f, 0, FetchChunk - 1, out req))
            using (var s = r.GetResponseStream())
            {
                total = (int)r.StatusCode == 206 ? Total(r.Headers["Content-Range"]) : -1;
                s.CopyTo(dst);
                if (total < 0) return;
            }
            long next = FetchChunk;
            bool big = total > 16 << 20;
            int par = big ? 6 : 3;
            long size = big ? 2 << 20 : FetchChunk;
            var pending = new Queue<Task<byte[]>>();
            while (next < total || pending.Count > 0)
            {
                while (pending.Count < par && next < total)
                {
                    long from = next, to = Math.Min(total, next + size) - 1;
                    pending.Enqueue(Task.Run(() => Bytes(f, from, to)));
                    next = to + 1;
                }
                var data = pending.Dequeue().Result;
                dst.Write(data, 0, data.Length);
            }
        }

        static byte[] Bytes(PFormat f, long from, long to)
        {
            HttpWebRequest req;
            using (var r = Open(f, from, to, out req))
            using (var s = r.GetResponseStream())
            {
                if ((int)r.StatusCode >= 300) throw new WebException("HTTP " + (int)r.StatusCode);
                var ms = new MemoryStream((int)(to - from + 1));
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        static long Total(string contentRange)
        {
            long t;
            int i = (contentRange ?? "").LastIndexOf('/');
            return i >= 0 && long.TryParse(contentRange.Substring(i + 1), out t) ? t : -1;
        }

        static bool Waiting(PFormat f) { return f.availableAt != default(DateTime) && DateTime.UtcNow < f.availableAt.AddSeconds(3); }

        static HttpWebResponse Open(PFormat f, long from, long to, out HttpWebRequest req)
        {
            while (true)
            {
                req = (HttpWebRequest)WebRequest.Create(f.url);
                ApplyHeaders(req, f.headers);
                req.Timeout = 20000;
                req.ReadWriteTimeout = 120000;
                req.AllowAutoRedirect = true;
                req.AutomaticDecompression = DecompressionMethods.None;
                req.AddRange(from, to);
                try { return (HttpWebResponse)req.GetResponse(); }
                catch (WebException ex)
                {
                    var resp = ex.Response as HttpWebResponse;
                    if (resp == null) throw;
                    if ((int)resp.StatusCode != 403 || !Waiting(f)) return resp;
                    resp.Dispose();
                    Thread.Sleep(250);
                }
            }
        }

        static void WaitAvailable(PFormat f)
        {
            if (!Waiting(f)) return;
            try
            {
                HttpWebRequest req;
                using (Open(f, 0, 0, out req)) { }
            }
            catch { }
        }
        static void ApplyHeaders(HttpWebRequest req, Dictionary<string, string> headers)
        {
            foreach (var kv in headers)
            {
                var k = kv.Key.ToLowerInvariant();
                try
                {
                    switch (k)
                    {
                        case "user-agent": req.UserAgent = kv.Value; break;
                        case "accept": req.Accept = kv.Value; break;
                        case "referer": req.Referer = kv.Value; break;
                        case "host": case "connection": case "content-length": case "range": case "accept-encoding":
                        case "expect": case "transfer-encoding": case "content-type": case "if-modified-since": case "date":
                            break;
                        default: req.Headers[kv.Key] = kv.Value; break;
                    }
                }
                catch { }
            }
        }

        static Resp Direct(Req q, PFormat f)
        {
            long from = 0, to = -1;
            string range;
            if (q.Headers.TryGetValue("Range", out range) && range.StartsWith("bytes="))
            {
                var r = range.Substring(6).Split(',')[0].Split('-');
                if (!long.TryParse(r[0], out from)) from = 0;
                if (r.Length < 2 || !long.TryParse(r[1], out to)) to = -1;
            }
            long last = from + (from == 0 ? ChunkFirst : Chunk) - 1;
            if (to >= 0 && to < last) last = to;
            HttpWebRequest req;
            HttpWebResponse resp;
            try { resp = Open(f, from, last, out req); }
            catch (WebException ex) { return Resp.Text(502, "Kaynağa bağlanılamadı: " + ex.Message); }
            var type = resp.ContentType;
            if (string.IsNullOrEmpty(type) || type.StartsWith("application/octet") || type.StartsWith("text/"))
                type = (f.hasV ? "video/" : "audio/") + (f.ext == "m4a" || f.ext == "m4v" ? "mp4" : f.ext == "mp3" ? "mpeg" : f.ext == "opus" ? "ogg" : f.ext);
            int code = (int)resp.StatusCode;
            var cr = resp.Headers["Content-Range"];
            Stream body = new NetStream(req, resp);
            long length = resp.ContentLength;
            if (code == 200 && length > 0)
            {
                long total = length;
                if (from >= total) { body.Dispose(); return new Resp { Code = 416, Type = type, Headers = "Content-Range: bytes */" + total }; }
                Skip(body, from);
                if (last > total - 1) last = total - 1;
                length = last - from + 1;
                body = new LimitedStream(body, length);
                code = 206;
                cr = "bytes " + from + "-" + last + "/" + total;
            }
            return new Resp
            {
                Code = code,
                Type = type,
                Stream = body,
                Length = length,
                Headers = "Accept-Ranges: bytes" + (string.IsNullOrEmpty(cr) ? "" : "\r\nContent-Range: " + cr),
            };
        }

        const long ChunkFirst = 1 << 20, Chunk = 3 << 20;

        static void Skip(Stream s, long n)
        {
            var buf = new byte[65536];
            while (n > 0)
            {
                int r = s.Read(buf, 0, (int)Math.Min(buf.Length, n));
                if (r <= 0) break;
                n -= r;
            }
        }

        class LimitedStream : Stream
        {
            readonly Stream src;
            long left;

            public LimitedStream(Stream src, long length) { this.src = src; left = length; }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (left <= 0) return 0;
                int n = src.Read(buffer, offset, (int)Math.Min(count, left));
                left -= Math.Max(0, n);
                return n;
            }

            protected override void Dispose(bool disposing) { if (disposing) src.Dispose(); base.Dispose(disposing); }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }

        static void AddInput(List<string> a, PFormat f, double t)
        {
            if (t > 0) { a.Add("-ss"); a.Add(t.ToString("0.###", CultureInfo.InvariantCulture)); }
            string ua;
            if (f.headers.TryGetValue("User-Agent", out ua)) { a.Add("-user_agent"); a.Add(ua); }
            var other = f.headers.Where(kv => !kv.Key.Equals("User-Agent", StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key + ": " + kv.Value + "\r\n").ToList();
            if (other.Count > 0) { a.Add("-headers"); a.Add(string.Concat(other)); }
            if (Direct(f)) { a.AddRange(new[] { "-reconnect", "1", "-reconnect_streamed", "1", "-reconnect_delay_max", "4" }); }
            a.Add("-i"); a.Add(f.url);
        }

        static List<string> FfmpegArgs(Plan p, double t, bool audioOnly)
        {
            var a = new List<string> { "-hide_banner", "-loglevel", "error", "-nostdin" };
            AddInput(a, p.a, t);
            bool video = p.video && !audioOnly;
            if (p.b != null && !audioOnly)
            {
                AddInput(a, p.b, t);
                a.AddRange(new[] { "-map", "0:v:0", "-map", "1:a:0" });
            }
            else a.AddRange(video ? new[] { "-map", "0:v:0", "-map", "0:a:0?" } : new[] { "-map", "0:a:0" });
            if (video) a.AddRange(new[] { "-vf", "scale=-2:'min(720,ih)'", "-c:v", "libx264", "-preset", "superfast", "-crf", "21", "-tune", "zerolatency", "-profile:v", "high", "-level:v", "4.0", "-pix_fmt", "yuv420p", "-g", "50" });
            else a.Add("-vn");
            a.AddRange(new[] { "-c:a", "aac", "-b:a", "128k", "-ac", "2", "-f", "mp4", "-movflags", video ? "frag_keyframe+empty_moov+default_base_moof" : "empty_moov+default_base_moof", "-frag_duration", "1000000", "pipe:1" });
            return a;
        }

        class NetStream : Stream
        {
            readonly HttpWebRequest req;
            readonly HttpWebResponse resp;
            readonly Stream src;

            public NetStream(HttpWebRequest req, HttpWebResponse resp) { this.req = req; this.resp = resp; src = resp.GetResponseStream(); }

            public override int Read(byte[] buffer, int offset, int count) { return src.Read(buffer, offset, count); }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    try { req.Abort(); } catch { }
                    try { src.Dispose(); } catch { }
                    try { resp.Dispose(); } catch { }
                }
                base.Dispose(disposing);
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }

        class FfmpegStream : Stream
        {
            readonly ProcJob job = new ProcJob();
            readonly Process proc;
            readonly Stream src;
            readonly StringBuilder err = new StringBuilder();
            long total;

            public FfmpegStream(List<string> args)
            {
                proc = new Process { StartInfo = Proc.Info(Tools.Ffmpeg, args) };
                proc.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (err) if (err.Length < 4000) err.AppendLine(e.Data); };
                proc.Start();
                job.Add(proc);
                proc.BeginErrorReadLine();
                src = proc.StandardOutput.BaseStream;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int n = src.Read(buffer, offset, count);
                total += n;
                if (n == 0 && total == 0) lock (err) Log.Write("Preview ffmpeg: " + err.ToString().Trim());
                return n;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    job.Kill();
                    try { proc.Dispose(); } catch { }
                    job.Dispose();
                }
                base.Dispose(disposing);
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
