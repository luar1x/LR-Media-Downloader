using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LRMediaDownloader
{
    static class Json
    {
        [ThreadStatic] static JavaScriptSerializer ser;

        static JavaScriptSerializer Ser()
        {
            if (ser == null) ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };
            return ser;
        }

        public static void Esc(StringBuilder sb, string s)
        {
            if (s == null) { sb.Append("null"); return; }
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '<': sb.Append("\\u003c"); break;
                    case '>': sb.Append("\\u003e"); break;
                    case '&': sb.Append("\\u0026"); break;
                    case '\'': sb.Append("\\u0027"); break;
                    default:
                        if (c < 32 || c == (char)0x2028 || c == (char)0x2029) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public static void Num(StringBuilder sb, double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) sb.Append('0');
            else sb.Append(v.ToString("R", CultureInfo.InvariantCulture));
        }

        public static string Write(object o) { return Ser().Serialize(o); }

        public static T Read<T>(string s) { return Ser().Deserialize<T>(s); }

        public static Dictionary<string, object> Obj(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return new Dictionary<string, object>();
            var d = Ser().DeserializeObject(s) as Dictionary<string, object>;
            return d ?? new Dictionary<string, object>();
        }

        public static string Str(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null)
            {
                var s = Convert.ToString(v, CultureInfo.InvariantCulture);
                return s.Length == 0 ? null : s;
            }
            return null;
        }

        public static double Num(Dictionary<string, object> d, string k, double def)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null && !(v is string && ((string)v).Length == 0))
            {
                try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { }
            }
            return def;
        }

        public static object NumOrNull(Dictionary<string, object> d, string k)
        {
            double v = Num(d, k, double.NaN);
            return double.IsNaN(v) ? null : (object)v;
        }

        public static bool Bool(Dictionary<string, object> d, string k, bool def)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v is bool) return (bool)v;
            return def;
        }

        public static List<object> Arr(Dictionary<string, object> d, string k)
        {
            var l = new List<object>();
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null && !(v is string))
            {
                var e = v as IEnumerable;
                if (e != null) foreach (var x in e) l.Add(x);
            }
            return l;
        }

        public static Dictionary<string, object> Dict(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v)) return v as Dictionary<string, object>;
            return null;
        }

        public static Dictionary<string, object> Ok() { var d = new Dictionary<string, object>(); d["ok"] = true; return d; }
    }

    static class Log
    {
        static readonly object L = new object();
        static string path;

        public static void Init()
        {
            path = Path.Combine(Program.DataDir, "log.txt");
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > 2000000)
                    File.Delete(path);
            }
            catch { }
        }

        public static void Write(string msg)
        {
            if (path == null) return;
            lock (L)
            {
                try { File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine, Encoding.UTF8); }
                catch { }
            }
        }
    }

    static class Changes
    {
        static readonly object L = new object();
        static long n;

        public static long Count { get { lock (L) return n; } }

        public static void Signal() { lock (L) { n++; Monitor.PulseAll(L); } }

        public static void Wait(long seen, int ms) { lock (L) { if (n == seen) Monitor.Wait(L, ms); } }
    }

    static class Time
    {
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static long Unix() { return (long)(DateTime.UtcNow - Epoch).TotalSeconds; }
    }

    static class Fmt
    {
        static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public static string Bytes(double b)
        {
            if (b <= 0) return "0 B";
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (b >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
            return b.ToString(i == 0 ? "0" : b < 10 ? "0.0" : "0", Tr) + " " + u[i];
        }

        public static string Eta(double sec)
        {
            if (sec <= 0 || double.IsNaN(sec)) return "";
            long s = (long)sec;
            if (s < 60) return s + " sn";
            if (s < 3600) return (s / 60) + " dk " + (s % 60).ToString("00") + " sn";
            return (s / 3600) + " sa " + ((s % 3600) / 60).ToString("00") + " dk";
        }

        public static string SafeName(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Liste";
            var bad = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (var c in s.Trim()) sb.Append(Array.IndexOf(bad, c) >= 0 || c < 32 ? '_' : c);
            var r = sb.ToString().Trim().TrimEnd('.', ' ');
            if (r.Length > 120) r = r.Substring(0, 120).TrimEnd('.', ' ');
            return r.Length == 0 ? "Liste" : r;
        }
    }

    class ProcJob : IDisposable
    {
        IntPtr h;

        public ProcJob()
        {
            h = CreateJobObject(IntPtr.Zero, null);
            if (h == IntPtr.Zero) return;
            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = 0x2000;
            int len = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr p = Marshal.AllocHGlobal(len);
            try
            {
                Marshal.StructureToPtr(info, p, false);
                SetInformationJobObject(h, 9, p, (uint)len);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        public void Add(Process p)
        {
            try { if (h != IntPtr.Zero) AssignProcessToJobObject(h, p.Handle); } catch { }
        }

        public void Kill()
        {
            try { if (h != IntPtr.Zero) TerminateJobObject(h, 1); } catch { }
        }

        public void Dispose()
        {
            if (h != IntPtr.Zero) { CloseHandle(h); h = IntPtr.Zero; }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateJobObject(IntPtr attrs, string name);
        [DllImport("kernel32")]
        static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint len);
        [DllImport("kernel32")]
        static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32")]
        static extern bool TerminateJobObject(IntPtr job, uint exitCode);
        [DllImport("kernel32")]
        static extern bool CloseHandle(IntPtr h);
    }

    static class Proc
    {
        static readonly char[] Special = { ' ', '\t', '"', '\n', '\r' };

        public static string Quote(string a)
        {
            if (a == null) return "\"\"";
            if (a.Length > 0 && a.IndexOfAny(Special) < 0) return a;
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in a)
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); bs = 0; continue; }
                sb.Append('\\', bs); bs = 0;
                sb.Append(c);
            }
            sb.Append('\\', bs * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static string Join(IEnumerable<string> args) { return string.Join(" ", args.Select(Quote)); }

        public static ProcessStartInfo Info(string exe, IEnumerable<string> args)
        {
            var psi = new ProcessStartInfo(exe, Join(args))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = new UTF8Encoding(false),
                StandardErrorEncoding = new UTF8Encoding(false),
                WorkingDirectory = Tools.Dir,
            };
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            psi.EnvironmentVariables["PATH"] = Tools.Dir + ";" + Tools.FfmpegDir + ";" + path;
            return psi;
        }

        public static int Run(string exe, IEnumerable<string> args, int timeoutMs, out string stdout, out string stderr)
        {
            var so = new StringBuilder();
            var se = new StringBuilder();
            using (var job = new ProcJob())
            using (var p = new Process { StartInfo = Info(exe, args) })
            {
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (so) so.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (se) se.AppendLine(e.Data); };
                p.Start();
                job.Add(p);
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    job.Kill();
                    try { p.WaitForExit(3000); } catch { }
                    lock (so) stdout = so.ToString();
                    lock (se) stderr = se.ToString();
                    return -1;
                }
                p.WaitForExit();
                lock (so) stdout = so.ToString();
                lock (se) stderr = se.ToString();
                return p.ExitCode;
            }
        }
    }

    static class Hints
    {
        public static string LastError(string stderr)
        {
            if (string.IsNullOrEmpty(stderr)) return null;
            string last = null;
            foreach (var raw in stderr.Split('\n'))
            {
                var l = raw.Trim();
                if (l.StartsWith("ERROR:")) last = Clean(l.Substring(6));
            }
            return last;
        }

        public static string Clean(string e)
        {
            e = (e ?? "").Trim();
            if (e.StartsWith("["))
            {
                int b = e.IndexOf("] ");
                if (b > 0)
                {
                    var rest = e.Substring(b + 2);
                    int c = rest.IndexOf(": ");
                    e = c > 0 && c < 40 && rest.IndexOf(' ') > c ? rest.Substring(c + 2) : rest;
                }
            }
            return e;
        }

        public static bool IsCookieError(string err)
        {
            var e = (err ?? "").ToLowerInvariant();
            return e.Contains("cookie") && (e.Contains("could not copy") || e.Contains("database") || e.Contains("decrypt") || e.Contains("dpapi") || e.Contains("could not find") || e.Contains("permission") || e.Contains("locked"));
        }

        public static string For(string err)
        {
            if (string.IsNullOrEmpty(err)) return "";
            var e = err.ToLowerInvariant();
            if (e.Contains("not a bot") || e.Contains("sign in to confirm"))
                return "Site bot doğrulaması istiyor. Ayarlar → Çerezler bölümünden giriş yaptığın tarayıcıyı seç ve tekrar dene.";
            if (e.Contains("dpapi") || e.Contains("cookie database") || e.Contains("could not copy") || e.Contains("failed to decrypt"))
                return "Tarayıcı çerezleri okunamadı. Tarayıcıyı tamamen kapatıp tekrar dene ya da Ayarlar'dan Firefox'u seç.";
            if (e.Contains("ip address") && e.Contains("blocked"))
                return "Site bu ağdan gelen istekleri engelliyor. Bir süre sonra tekrar dene ya da Ayarlar'daki proxy alanından başka bir bağlantı kullan.";
            if (e.Contains("no video could be found") || e.Contains("no video formats found") || e.Contains("there's no video"))
                return "Bu gönderide indirilebilir bir video bulunamadı. Gönderi yalnızca resim ya da metin içeriyor olabilir.";
            if (e.Contains("unsupported url"))
                return "Bu bağlantı desteklenmiyor. Videonun kendi sayfasının bağlantısını ya da doğrudan medya bağlantısını dene.";
            if (e.Contains("drm"))
                return "Bu içerik DRM ile korunuyor, indirilemez.";
            if (e.Contains("private") || e.Contains("login") || e.Contains("log in") || e.Contains("logged") || e.Contains("authentication") || e.Contains("cookies") || e.Contains("members-only") || e.Contains("age-restricted") || e.Contains("confirm your age") || e.Contains("inappropriate"))
                return "Bu içerik giriş gerektiriyor olabilir. Ayarlar → Çerezler bölümünden siteye giriş yaptığın tarayıcıyı seç.";
            if (e.Contains("requested format is not available") || e.Contains("format is not available"))
                return "Seçilen kalite bu içerik için yok. Başka bir kalite seç ya da \"En iyi\" seçeneğini kullan.";
            if (e.Contains("429") || e.Contains("too many requests") || e.Contains("rate-limit") || e.Contains("rate limit"))
                return "Site çok fazla istek aldığı için geçici olarak engelledi. Biraz bekleyip tekrar dene ya da çerez kullan.";
            if (e.Contains("403") || e.Contains("forbidden"))
                return "Site erişimi reddetti. Ayarlar'dan indirme motorunu güncellemeyi ya da çerez kullanmayı dene.";
            if (e.Contains("not available in your country") || e.Contains("geo") || e.Contains("blocked it in your country"))
                return "Bu içerik bölgende kullanılamıyor. Ayarlar'daki proxy alanından başka bir bölge deneyebilirsin.";
            if (e.Contains("unavailable") || e.Contains("removed") || e.Contains("does not exist") || e.Contains("404") || e.Contains("not found"))
                return "İçerik kaldırılmış ya da artık erişilemiyor olabilir.";
            if (e.Contains("premieres in") || e.Contains("live event will begin") || e.Contains("is_upcoming"))
                return "Yayın henüz başlamadı. Başladıktan sonra tekrar dene.";
            if (e.Contains("ffmpeg") || e.Contains("ffprobe"))
                return "ffmpeg ile ilgili bir sorun oluştu. Ayarlar → İndirme motoru bölümünden araçları yeniden kurmayı dene.";
            if (e.Contains("no space left") || e.Contains("disk full") || e.Contains("errno 28"))
                return "Diskte yeterli boş alan yok.";
            if (e.Contains("timed out") || e.Contains("getaddrinfo") || e.Contains("unable to connect") || e.Contains("connection") || e.Contains("network"))
                return "Bağlantı hatası. İnternet bağlantını kontrol edip tekrar dene.";
            if (e.Contains("javascript") || e.Contains("js runtime") || e.Contains("n challenge") || e.Contains("signature"))
                return "Site korumasını çözmek için motor güncellemesi gerekebilir. Ayarlar → İndirme motoru → Şimdi güncelle.";
            return "";
        }
    }
}
