using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace LRMediaDownloader
{
    static class Program
    {
        public const string Name = "LR Media Downloader";
        public const string AppId = "LRMediaDownloader";
        public const string Version = "1.0.0";
        public static string DataDir;
        public static string LocalDir;
        public static string ExePath;
        public static Action<string> ShowUi = h => { };
        public static Func<string, string> PickFolder = s => null;
        public static Func<string> ReadClipboard = () => null;
        public static readonly ManualResetEvent Ready = new ManualResetEvent(false);
        static Mutex mutex;

        static string PipeName { get { return AppId + "." + Process.GetCurrentProcess().SessionId + "." + Environment.UserName; } }

        [STAThread]
        static int Main(string[] args)
        {
            ExePath = Application.ExecutablePath;
            DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);
            LocalDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(LocalDir);
            try { Win32.SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch { }

            bool background = Array.IndexOf(args, "--background") >= 0;
            bool noUi = Array.IndexOf(args, "--no-ui") >= 0;
            string webRoot = null;
            int wi = Array.IndexOf(args, "--webroot");
            if (wi >= 0 && wi + 1 < args.Length) webRoot = args[wi + 1];
            string hash = null;
            foreach (var a in args)
                if (a.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || a.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    hash = "#/video/u/" + Uri.EscapeDataString(a);

            bool created;
            mutex = new Mutex(true, "Local\\" + AppId + "_SingleInstance", out created);
            if (!created)
            {
                try
                {
                    using (var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                    {
                        pipe.Connect(5000);
                        var body = Encoding.UTF8.GetBytes(hash ?? "");
                        pipe.Write(body, 0, body.Length);
                    }
                }
                catch { }
                return 0;
            }

            Log.Init();
            Log.Write(Name + " " + Version + " başlatıldı");
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("Unhandled: " + e.ExceptionObject);
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)12288; } catch { }
            ServicePointManager.DefaultConnectionLimit = 16;
            ThreadPool.SetMinThreads(32, 32);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Settings.Load();
            AppHost.WebRoot = webRoot;
            var tray = new TrayApp();
            ShowUi = h => tray.ShowUi(h);
            PickFolder = tray.PickFolder;
            ReadClipboard = tray.ReadClipboard;
            if (!background && !noUi) tray.ShowUi(hash);

            Tools.Init();
            Downloads.Instance.Load();
            Ready.Set();
            new Thread(Listen) { IsBackground = true, Name = "instance" }.Start();
            Downloads.Instance.Start();
            if (background && Downloads.Instance.QueuedCount > 0) tray.Balloon(Name, Downloads.Instance.QueuedCount + " indirme arka planda devam ediyor.", null);

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    try { File.Delete(Path.Combine(DataDir, "port.txt")); } catch { }
                    Settings.ApplyAutostart();
                    Tools.ReadVersions();
                    Tools.CleanOld();
                    if (!Tools.Ready || Tools.Deno == null) Tools.SetupAsync(false);
                    else if (Tools.Legacy) Tools.UpdateAsync();
                    else Tools.MaybeAutoUpdate();
                    Thumbs.Cleanup();
                    Thumbs.TrimCached();
                }
                catch (Exception ex) { Log.Write("Startup tools: " + ex); }
            });
            Application.Run(tray);

            Downloads.Instance.Shutdown();
            Log.Write("Kapatıldı");
            return 0;
        }

        static void Listen()
        {
            while (true)
            {
                try
                {
                    using (var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1))
                    {
                        pipe.WaitForConnection();
                        var ms = new MemoryStream();
                        var buf = new byte[4096];
                        int n;
                        while (ms.Length < 65536 && (n = pipe.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                        var hash = Encoding.UTF8.GetString(ms.ToArray()).Trim();
                        ShowUi(hash.StartsWith("#/") ? hash : null);
                    }
                }
                catch (Exception ex) { Log.Write("Tek kopya: " + ex.Message); Thread.Sleep(1000); }
            }
        }
    }

    class ClipListener : NativeWindow, IDisposable
    {
        public event Action Changed;

        public ClipListener()
        {
            CreateHandle(new CreateParams { Parent = (IntPtr)(-3) });
            try { AddClipboardFormatListener(Handle); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x031D)
            {
                var h = Changed;
                if (h != null) try { h(); } catch (Exception ex) { Log.Write("Clipboard: " + ex.Message); }
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            try { RemoveClipboardFormatListener(Handle); } catch { }
            DestroyHandle();
        }

        [DllImport("user32", SetLastError = true)]
        static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32", SetLastError = true)]
        static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
    }

    class TrayApp : ApplicationContext
    {
        readonly NotifyIcon icon;
        readonly Control invoker;
        readonly ClipListener clip;
        readonly System.Windows.Forms.Timer hourly;
        MainWindow window;
        TrayMenu menu;
        Action balloonAction;

        public TrayApp()
        {
            invoker = new Control();
            invoker.CreateControl();

            icon = new NotifyIcon
            {
                Icon = AppIcon.Get(SystemInformation.SmallIconSize.Width),
                Text = Program.Name,
                Visible = true,
            };
            icon.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ShowMenu(); };
            icon.DoubleClick += (s, e) => ShowUi(null);
            icon.BalloonTipClicked += (s, e) => { var a = balloonAction; balloonAction = null; if (a != null) try { a(); } catch { } };
            icon.BalloonTipClosed += (s, e) => { balloonAction = null; };

            Downloads.Instance.Finished += j =>
            {
                if (!Settings.D.notifications) return;
                var title = string.IsNullOrEmpty(j.title) ? j.url : j.title;
                if (j.status == "completed")
                    Balloon("İndirme tamamlandı", title, () => Downloads.Instance.Action(j.id, "folder"));
                else if (j.status == "failed")
                    Balloon("İndirme başarısız", title + "\n" + (string.IsNullOrEmpty(j.hint) ? j.error : j.hint), () => ShowUi("#/downloads"));
            };

            clip = new ClipListener();
            clip.Changed += OnClipboard;

            hourly = new System.Windows.Forms.Timer { Interval = 3600 * 1000 };
            hourly.Tick += (s, e) => { try { Tools.MaybeAutoUpdate(); } catch { } };
            hourly.Start();
        }

        void OnClipboard()
        {
            if (!Settings.D.clipboardWatch) return;
            string text = null;
            for (int i = 0; i < 3 && text == null; i++)
            {
                try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); else return; }
                catch { Thread.Sleep(40); }
            }
            ClipWatch.Offer(text);
        }

        public string ReadClipboard()
        {
            string r = null;
            Action a = () => { try { if (Clipboard.ContainsText()) r = Clipboard.GetText(); } catch { } };
            if (invoker.InvokeRequired) invoker.Invoke(a); else a();
            return r;
        }

        public string PickFolder(string initial)
        {
            string r = null;
            Action a = () =>
            {
                IntPtr owner = window != null && !window.IsDisposed && window.Visible ? window.Handle : IntPtr.Zero;
                r = FolderPicker.Pick(owner, initial);
            };
            if (invoker.InvokeRequired) invoker.Invoke(a); else a();
            return r;
        }

        void ShowMenu()
        {
            if (menu == null || menu.IsDisposed) menu = new TrayMenu(ShowUi, () => Downloads.Instance.PauseAll(), Quit);
            menu.ShowAt(Cursor.Position);
        }

        public void Balloon(string title, string text, Action onClick)
        {
            if (text != null && text.Length > 240) text = text.Substring(0, 237) + "…";
            Action a = () =>
            {
                try
                {
                    balloonAction = onClick;
                    icon.ShowBalloonTip(5000, title, string.IsNullOrEmpty(text) ? " " : text, ToolTipIcon.Info);
                }
                catch { }
            };
            if (invoker.InvokeRequired) invoker.BeginInvoke(a); else a();
        }

        public void ShowUi(string hash)
        {
            Action a = () =>
            {
                if (window == null || window.IsDisposed)
                {
                    window = new MainWindow();
                    window.Failed += msg => invoker.BeginInvoke((Action)(() =>
                    {
                        if (window != null) { window.CloseForReal(); window = null; }
                        var r = MessageBox.Show("Uygulama penceresi açılamadı: " + msg + ".\n\nLR Media Downloader, Windows'un Microsoft Edge WebView2 bileşenini kullanır. Bileşeni Microsoft'un sitesinden kurmak ister misin?",
                            Program.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                        if (r == DialogResult.Yes) try { Process.Start("https://go.microsoft.com/fwlink/p/?LinkId=2124703"); } catch { }
                    }));
                    window.Hidden += () => Balloon(Program.Name, "İndirmeler arka planda devam ediyor. Paneli tepsi simgesinden açabilirsin.", () => ShowUi(null));
                }
                window.ShowWindow();
                window.Navigate(hash);
            };
            if (invoker.InvokeRequired) invoker.BeginInvoke(a); else a();
        }

        void Quit()
        {
            int n = Downloads.Instance.ActiveCount;
            if (n > 0)
            {
                var r = MessageBox.Show(n + " indirme devam ediyor. Uygulamayı tekrar açınca " + (Settings.D.autoResume ? "kaldıkları yerden devam ederler." : "duraklatılmış olarak beklerler.") + "\n\nÇıkılsın mı?",
                    Program.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
            }
            if (window != null && !window.IsDisposed) window.CloseForReal();
            hourly.Stop();
            clip.Dispose();
            icon.Visible = false;
            icon.Dispose();
            ExitThread();
        }
    }
}
