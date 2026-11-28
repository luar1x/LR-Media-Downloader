using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LRMediaDownloader
{
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [ComImport, Guid("4E8A3389-C9D8-4BD2-B6B5-124FEE6CC14D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IWv2EnvironmentCompletedHandler { [PreserveSig] int Invoke(int hr, IntPtr environment); }

    [ComImport, Guid("6C4819F3-C9B7-4260-8127-C9F5BDE7F68C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IWv2ControllerCompletedHandler { [PreserveSig] int Invoke(int hr, IntPtr controller); }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class EnvironmentHandler : IWv2EnvironmentCompletedHandler
    {
        public Action<int, IntPtr> Callback;
        public int Invoke(int hr, IntPtr environment) { Callback(hr, environment); return 0; }
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class ControllerHandler : IWv2ControllerCompletedHandler
    {
        public Action<int, IntPtr> Callback;
        public int Invoke(int hr, IntPtr controller) { Callback(hr, controller); return 0; }
    }

    [ComImport, Guid("AB00B74C-15F1-4646-80E8-E76341D25D71"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IWv2ResourceRequestedHandler { [PreserveSig] int Invoke(IntPtr sender, IntPtr args); }

    [ComImport, Guid("D4C185FE-C81C-4989-97AF-2D3FA7AB5651"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IWv2NewWindowHandler { [PreserveSig] int Invoke(IntPtr sender, IntPtr args); }

    [ComImport, Guid("00F206A7-9D17-4605-91F6-4E8E4DE192E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IWv2SuspendHandler { [PreserveSig] int Invoke(int hr, int ok); }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class SuspendHandler : IWv2SuspendHandler
    {
        public int Invoke(int hr, int ok) { return 0; }
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class ResourceHandler : IWv2ResourceRequestedHandler
    {
        public Action<IntPtr> Callback;
        public int Invoke(IntPtr sender, IntPtr args) { Callback(args); return 0; }
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class NewWindowHandler : IWv2NewWindowHandler
    {
        public Action<IntPtr> Callback;
        public int Invoke(IntPtr sender, IntPtr args) { Callback(args); return 0; }
    }

    static class Vt
    {
        public delegate int PtrPtr(IntPtr self, IntPtr a, IntPtr b);
        public delegate int Ptr(IntPtr self, IntPtr a);
        public delegate int Int(IntPtr self, int v);
        public delegate int OutPtr(IntPtr self, out IntPtr v);
        public delegate int Str(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string s);
        public delegate int StrInt(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string s, int v);
        public delegate int StrOutPtr(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string s, out IntPtr v);
        public delegate int StrOutInt(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string s, out int v);
        public delegate int AddHandler(IntPtr self, IntPtr handler, out long token);
        public delegate int ReadBytes(IntPtr self, byte[] buffer, int cb, out int read);
        public delegate int CreateResponse(IntPtr self, IntPtr content, int status, [MarshalAs(UnmanagedType.LPWStr)] string reason, [MarshalAs(UnmanagedType.LPWStr)] string headers, out IntPtr response);
        public delegate int Rect(IntPtr self, RECT r);
        public delegate int Void(IntPtr self);

        static readonly System.Collections.Generic.Dictionary<string, Delegate> cache = new System.Collections.Generic.Dictionary<string, Delegate>();

        public static T Fn<T>(IntPtr obj, int slot) where T : class
        {
            IntPtr vtbl = Marshal.ReadIntPtr(obj);
            IntPtr fn = Marshal.ReadIntPtr(vtbl, (3 + slot) * IntPtr.Size);
            var key = typeof(T).Name + fn.ToInt64();
            Delegate d;
            lock (cache)
                if (!cache.TryGetValue(key, out d)) cache[key] = d = Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
            return d as T;
        }

        public static string OutString(IntPtr obj, int slot)
        {
            IntPtr p;
            if (Fn<OutPtr>(obj, slot)(obj, out p) < 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); }
            finally { Marshal.FreeCoTaskMem(p); }
        }
    }

    static class Win32
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
        [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)]
        public static extern IntPtr GetProcAddress(IntPtr h, string name);
        [DllImport("user32")]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32")]
        public static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32")]
        public static extern int GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32")]
        public static extern int GetSystemMetricsForDpi(int index, int dpi);
        [DllImport("user32")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("dwmapi")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateEnvironmentInternal([MarshalAs(UnmanagedType.I1)] bool checkRunningInstance, int runtimeType,
        [MarshalAs(UnmanagedType.LPWStr)] string userDataFolder, IntPtr environmentOptions, IntPtr handler);

    static class AppIcon
    {
        static byte[] data;

        static byte[] Data
        {
            get
            {
                if (data == null)
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                    {
                        if (s == null) return null;
                        var ms = new MemoryStream();
                        s.CopyTo(ms);
                        data = ms.ToArray();
                    }
                return data;
            }
        }

        public static Icon Get(int size)
        {
            try { if (Data != null) return new Icon(new MemoryStream(Data), size, size); } catch { }
            try { return Icon.ExtractAssociatedIcon(Program.ExePath); } catch { return SystemIcons.Application; }
        }
    }

    class MainWindow : Form
    {
        const int WM_SETICON = 0x80;
        IntPtr controller = IntPtr.Zero, env = IntPtr.Zero;
        EnvironmentHandler envHandler;
        ControllerHandler ctrlHandler;
        ResourceHandler resHandler;
        NewWindowHandler winHandler;
        int runtimeType = 1;
        bool retried;
        bool reallyClose;
        bool hintShown;
        bool shown = true;
        string pendingHash;
        Vt.Int putVisible, moveFocus;
        Vt.Rect putBounds;
        Vt.Void notifyMoved;
        public event Action<string> Failed;

        static string Url { get { return AppHost.Origin + "/"; } }

        public MainWindow()
        {
            Text = Program.Name;
            BackColor = Color.FromArgb(8, 9, 11);
            StartPosition = FormStartPosition.Manual;
            var wa = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(wa.Width - 40, Math.Max(1100, (int)(wa.Width * 0.8)));
            int h = Math.Min(wa.Height - 40, Math.Max(720, (int)(wa.Height * 0.85)));
            Bounds = new Rectangle(wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - h) / 2, w, h);
            MinimumSize = new Size(960, 640);
            LoadBounds();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyIcons();
            int on = 1, caption = 0x000B0908, text = 0x00F8F5F3;
            try
            {
                Win32.DwmSetWindowAttribute(Handle, 20, ref on, 4);
                Win32.DwmSetWindowAttribute(Handle, 35, ref caption, 4);
                Win32.DwmSetWindowAttribute(Handle, 34, ref caption, 4);
                Win32.DwmSetWindowAttribute(Handle, 36, ref text, 4);
            }
            catch { }
            StartWebView();
        }

        void ApplyIcons()
        {
            int dpi = 96;
            try { dpi = Win32.GetDpiForWindow(Handle); } catch { }
            int big = 32, small = 16;
            try { big = Win32.GetSystemMetricsForDpi(11, dpi); small = Win32.GetSystemMetricsForDpi(49, dpi); } catch { }
            var ib = AppIcon.Get(big);
            var ism = AppIcon.Get(small);
            Icon = ib;
            Win32.SendMessage(Handle, WM_SETICON, (IntPtr)1, ib.Handle);
            Win32.SendMessage(Handle, WM_SETICON, (IntPtr)0, ism.Handle);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            ApplyIcons();
        }

        static string FindRuntime()
        {
            foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                foreach (var key in new[] { @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}", @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}" })
                {
                    try
                    {
                        using (var k = root.OpenSubKey(key))
                        {
                            if (k == null) continue;
                            var ver = k.GetValue("pv") as string;
                            var loc = k.GetValue("location") as string;
                            if (string.IsNullOrEmpty(ver) || ver == "0.0.0.0") continue;
                            if (string.IsNullOrEmpty(loc)) loc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\EdgeWebView\Application");
                            var dll = Path.Combine(loc, ver, @"EBWebView\x64\EmbeddedBrowserWebView.dll");
                            if (File.Exists(dll)) return dll;
                        }
                    }
                    catch { }
                }
            }
            return null;
        }

        void StartWebView()
        {
            try
            {
                var dll = FindRuntime();
                if (dll == null) { Fail("WebView2 çalışma ortamı bulunamadı"); return; }
                var h = Win32.LoadLibraryEx(dll, IntPtr.Zero, 0x8);
                if (h == IntPtr.Zero) { Fail("WebView2 yüklenemedi: " + Marshal.GetLastWin32Error()); return; }
                var p = Win32.GetProcAddress(h, "CreateWebViewEnvironmentWithOptionsInternal");
                if (p == IntPtr.Zero) { Fail("WebView2 giriş noktası bulunamadı"); return; }
                var create = (CreateEnvironmentInternal)Marshal.GetDelegateForFunctionPointer(p, typeof(CreateEnvironmentInternal));

                Environment.SetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR", "FF08090B");
                var dataDir = Path.Combine(Program.LocalDir, "WebView2");
                Directory.CreateDirectory(dataDir);

                envHandler = new EnvironmentHandler { Callback = OnEnvironment };
                ctrlHandler = new ControllerHandler { Callback = OnController };
                IntPtr hp = Marshal.GetComInterfaceForObject(envHandler, typeof(IWv2EnvironmentCompletedHandler));
                int hr = create(true, runtimeType, dataDir, IntPtr.Zero, hp);
                Marshal.Release(hp);
                if (hr < 0 && !retried) { retried = true; runtimeType = runtimeType == 1 ? 0 : 1; StartWebView(); return; }
                if (hr < 0) Fail("WebView2 ortamı oluşturulamadı (0x" + hr.ToString("X8") + ")");
            }
            catch (Exception ex) { Fail("WebView2: " + ex.Message); }
        }

        void OnEnvironment(int hr, IntPtr e)
        {
            if (hr < 0 || e == IntPtr.Zero)
            {
                if (!retried) { retried = true; runtimeType = runtimeType == 1 ? 0 : 1; BeginInvoke((Action)StartWebView); return; }
                Fail("WebView2 ortamı hatası (0x" + hr.ToString("X8") + ")");
                return;
            }
            try
            {
                Marshal.AddRef(e);
                env = e;
                IntPtr hp = Marshal.GetComInterfaceForObject(ctrlHandler, typeof(IWv2ControllerCompletedHandler));
                int r = Vt.Fn<Vt.PtrPtr>(env, 0)(env, Handle, hp);
                Marshal.Release(hp);
                if (r < 0) Fail("WebView2 denetleyicisi oluşturulamadı (0x" + r.ToString("X8") + ")");
            }
            catch (Exception ex) { Fail("WebView2: " + ex.Message); }
        }

        void OnController(int hr, IntPtr ctrl)
        {
            if (hr < 0 || ctrl == IntPtr.Zero) { Fail("WebView2 denetleyici hatası (0x" + hr.ToString("X8") + ")"); return; }
            try
            {
                Marshal.AddRef(ctrl);
                controller = ctrl;
                putVisible = Vt.Fn<Vt.Int>(ctrl, 1);
                putBounds = Vt.Fn<Vt.Rect>(ctrl, 3);
                moveFocus = Vt.Fn<Vt.Int>(ctrl, 9);
                notifyMoved = Vt.Fn<Vt.Void>(ctrl, 20);
                IntPtr web;
                Vt.Fn<Vt.OutPtr>(ctrl, 22)(ctrl, out web);
                IntPtr settings;
                Vt.Fn<Vt.OutPtr>(web, 0)(web, out settings);
                bool dev = Array.IndexOf(Environment.GetCommandLineArgs(), "--devtools") >= 0;
                Vt.Fn<Vt.Int>(settings, 7)(settings, 0);
                Vt.Fn<Vt.Int>(settings, 9)(settings, dev ? 1 : 0);
                Vt.Fn<Vt.Int>(settings, 11)(settings, dev ? 1 : 0);
                Vt.Fn<Vt.Int>(settings, 15)(settings, 0);
                DisableBrowserKeys(settings, dev);
                Marshal.Release(settings);
                Vt.Fn<Vt.StrInt>(web, 54)(web, AppHost.Origin + "/*", 0);
                long token;
                resHandler = new ResourceHandler { Callback = OnResource };
                IntPtr rh = Marshal.GetComInterfaceForObject(resHandler, typeof(IWv2ResourceRequestedHandler));
                Vt.Fn<Vt.AddHandler>(web, 52)(web, rh, out token);
                Marshal.Release(rh);
                winHandler = new NewWindowHandler { Callback = OnNewWindow };
                IntPtr wh = Marshal.GetComInterfaceForObject(winHandler, typeof(IWv2NewWindowHandler));
                Vt.Fn<Vt.AddHandler>(web, 41)(web, wh, out token);
                Marshal.Release(wh);
                FitWebView();
                shown = Visible && WindowState != FormWindowState.Minimized;
                putVisible(ctrl, shown ? 1 : 0);
                Vt.Fn<Vt.Str>(web, 2)(web, Url + (pendingHash ?? ""));
                pendingHash = null;
                Marshal.Release(web);
                moveFocus(ctrl, 0);
            }
            catch (Exception ex) { Fail("WebView2: " + ex.Message); }
        }

        void OnResource(IntPtr args)
        {
            try
            {
                IntPtr req;
                if (Vt.Fn<Vt.OutPtr>(args, 0)(args, out req) < 0 || req == IntPtr.Zero) return;
                string uri, method, range = null;
                byte[] body = null;
                try
                {
                    uri = Vt.OutString(req, 0);
                    method = Vt.OutString(req, 2) ?? "GET";
                    if (uri == null || !uri.StartsWith(AppHost.Origin + "/", StringComparison.OrdinalIgnoreCase)) return;
                    IntPtr headers;
                    if (Vt.Fn<Vt.OutPtr>(req, 6)(req, out headers) >= 0 && headers != IntPtr.Zero)
                    {
                        int has;
                        IntPtr v;
                        if (Vt.Fn<Vt.StrOutInt>(headers, 2)(headers, "Range", out has) >= 0 && has != 0 && Vt.Fn<Vt.StrOutPtr>(headers, 0)(headers, "Range", out v) >= 0 && v != IntPtr.Zero)
                        {
                            range = Marshal.PtrToStringUni(v);
                            Marshal.FreeCoTaskMem(v);
                        }
                        Marshal.Release(headers);
                    }
                    if (method != "GET")
                    {
                        IntPtr content;
                        if (Vt.Fn<Vt.OutPtr>(req, 4)(req, out content) >= 0 && content != IntPtr.Zero)
                        {
                            body = ReadAll(content);
                            Marshal.Release(content);
                        }
                    }
                }
                finally { Marshal.Release(req); }

                IntPtr deferral;
                if (Vt.Fn<Vt.OutPtr>(args, 3)(args, out deferral) < 0 || deferral == IntPtr.Zero) return;
                Marshal.AddRef(args);
                var q = AppHost.Parse(method, uri, range, body);
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    var r = AppHost.Handle(q);
                    try { BeginInvoke((Action)(() => Respond(args, deferral, r))); }
                    catch { if (r.Stream != null) r.Stream.Dispose(); }
                });
            }
            catch (Exception ex) { Log.Write("Pencere isteği: " + ex.Message); }
        }

        static byte[] ReadAll(IntPtr stream)
        {
            var ms = new MemoryStream();
            var buf = new byte[65536];
            var read = Vt.Fn<Vt.ReadBytes>(stream, 0);
            while (true)
            {
                int n;
                if (read(stream, buf, buf.Length, out n) < 0 || n <= 0) break;
                ms.Write(buf, 0, n);
                if (ms.Length > 8 * 1024 * 1024) break;
            }
            return ms.ToArray();
        }

        void Respond(IntPtr args, IntPtr deferral, Resp r)
        {
            IntPtr stream = IntPtr.Zero, resp = IntPtr.Zero;
            try
            {
                stream = ComStream.Create(r.Stream ?? new MemoryStream(r.Body, false), r.Stream != null ? r.Length : r.Body.Length);
                if (env != IntPtr.Zero && Vt.Fn<Vt.CreateResponse>(env, 1)(env, stream, r.Code, Resp.Reason(r.Code), r.HeaderText(), out resp) >= 0 && resp != IntPtr.Zero)
                    Vt.Fn<Vt.Ptr>(args, 2)(args, resp);
            }
            catch (Exception ex) { Log.Write("Pencere yanıtı: " + ex.Message); }
            finally
            {
                if (resp != IntPtr.Zero) Marshal.Release(resp);
                if (stream != IntPtr.Zero) Marshal.Release(stream);
                else if (r.Stream != null) r.Stream.Dispose();
                try { Vt.Fn<Vt.Void>(deferral, 0)(deferral); } catch { }
                Marshal.Release(deferral);
                Marshal.Release(args);
            }
        }

        void OnNewWindow(IntPtr args)
        {
            try
            {
                var uri = Vt.OutString(args, 0) ?? "";
                Vt.Fn<Vt.Int>(args, 3)(args, 1);
                if (uri.StartsWith(Url, StringComparison.OrdinalIgnoreCase))
                {
                    var rest = uri.Substring(Url.Length);
                    int h = rest.IndexOf('#');
                    Navigate(h >= 0 ? rest.Substring(h) : "#/");
                }
                else if (uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true });
            }
            catch (Exception ex) { Log.Write("Yeni pencere: " + ex.Message); }
        }

        static void DisableBrowserKeys(IntPtr settings, bool dev)
        {
            if (dev) return;
            IntPtr s3;
            var iid = new Guid("FDB5AB74-AF33-4854-84F0-0A631DEB5EBA");
            if (Marshal.QueryInterface(settings, ref iid, out s3) == 0 && s3 != IntPtr.Zero)
            {
                try { Vt.Fn<Vt.Int>(s3, 21)(s3, 0); } catch { }
                Marshal.Release(s3);
            }
        }

        public void Navigate(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return;
            if (controller == IntPtr.Zero) { pendingHash = hash; return; }
            try
            {
                IntPtr web;
                Vt.Fn<Vt.OutPtr>(controller, 22)(controller, out web);
                if (web == IntPtr.Zero) return;
                try { Vt.Fn<Vt.Str>(web, 2)(web, Url + hash); }
                finally { Marshal.Release(web); }
            }
            catch (Exception ex) { Log.Write("Pencere: " + ex.Message); }
        }

        void Fail(string msg)
        {
            Log.Write("Pencere: " + msg);
            var f = Failed;
            if (f != null) f(msg);
        }

        void FitWebView()
        {
            if (controller == IntPtr.Zero || WindowState == FormWindowState.Minimized) return;
            var r = ClientRectangle;
            try { putBounds(controller, new RECT { Left = 0, Top = 0, Right = r.Width, Bottom = r.Height }); } catch { }
        }

        void SetVisible(bool on)
        {
            if (controller == IntPtr.Zero || on == shown) return;
            shown = on;
            try { putVisible(controller, on ? 1 : 0); } catch { }
            Suspend(!on);
        }

        static readonly Guid IidWebView3 = new Guid("A0D6DF20-3B92-416D-AA0C-437A9C727857");
        readonly SuspendHandler suspendHandler = new SuspendHandler();

        void Suspend(bool on)
        {
            IntPtr web = IntPtr.Zero, w3 = IntPtr.Zero;
            try
            {
                if (Vt.Fn<Vt.OutPtr>(controller, 22)(controller, out web) < 0 || web == IntPtr.Zero) return;
                var iid = IidWebView3;
                if (Marshal.QueryInterface(web, ref iid, out w3) != 0 || w3 == IntPtr.Zero) return;
                if (on)
                {
                    IntPtr h = Marshal.GetComInterfaceForObject(suspendHandler, typeof(IWv2SuspendHandler));
                    try { Vt.Fn<Vt.Ptr>(w3, 65)(w3, h); }
                    finally { Marshal.Release(h); }
                }
                else Vt.Fn<Vt.Void>(w3, 66)(w3);
            }
            catch { }
            finally
            {
                if (w3 != IntPtr.Zero) Marshal.Release(w3);
                if (web != IntPtr.Zero) Marshal.Release(web);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            SetVisible(Visible && WindowState != FormWindowState.Minimized);
            FitWebView();
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (controller != IntPtr.Zero) try { notifyMoved(controller); } catch { }
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (controller != IntPtr.Zero) try { moveFocus(controller, 0); } catch { }
        }

        public void ShowWindow()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            SetVisible(true);
            Activate();
            Win32.SetForegroundWindow(Handle);
        }

        public void CloseForReal()
        {
            reallyClose = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SaveBounds();
            if (!reallyClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                SetVisible(false);
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    System.Threading.Thread.Sleep(3000);
                    System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                    GC.Collect();
                });
                if (!hintShown && (Downloads.Instance.ActiveCount + Downloads.Instance.QueuedCount) > 0)
                {
                    hintShown = true;
                    var h = Hidden; if (h != null) h();
                }
                return;
            }
            if (controller != IntPtr.Zero)
            {
                try { Vt.Fn<Vt.Void>(controller, 21)(controller); } catch { }
                Marshal.Release(controller);
                controller = IntPtr.Zero;
            }
            if (env != IntPtr.Zero) { Marshal.Release(env); env = IntPtr.Zero; }
            base.OnFormClosing(e);
        }

        public event Action Hidden;

        string BoundsFile { get { return Path.Combine(Program.DataDir, "window.txt"); } }

        void LoadBounds()
        {
            try
            {
                if (!File.Exists(BoundsFile)) return;
                var p = File.ReadAllText(BoundsFile).Split(',');
                var r = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
                bool visible = false;
                foreach (var s in Screen.AllScreens) if (s.WorkingArea.IntersectsWith(r)) visible = true;
                if (visible && r.Width >= 600 && r.Height >= 400) Bounds = r;
                if (p.Length > 4 && p[4] == "1") WindowState = FormWindowState.Maximized;
            }
            catch { }
        }

        void SaveBounds()
        {
            try
            {
                var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                File.WriteAllText(BoundsFile, r.X + "," + r.Y + "," + r.Width + "," + r.Height + "," + (WindowState == FormWindowState.Maximized ? "1" : "0"));
            }
            catch { }
        }
    }
}
