using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LRMediaDownloader
{
    class TrayMenu : Form
    {
        static readonly Color CBg = Color.FromArgb(16, 18, 22);
        static readonly Color CCard = Color.FromArgb(20, 23, 28);
        static readonly Color CCardLine = Color.FromArgb(39, 42, 46);
        static readonly Color CHover = Color.FromArgb(30, 34, 41);
        static readonly Color CThumb = Color.FromArgb(25, 28, 34);
        static readonly Color CLine = Color.FromArgb(35, 37, 41);
        static readonly Color CEdge = Color.FromArgb(45, 47, 51);
        static readonly Color CText = Color.FromArgb(243, 245, 248);
        static readonly Color CText2 = Color.FromArgb(201, 208, 219);
        static readonly Color CMuted = Color.FromArgb(152, 157, 168);
        static readonly Color CFaint = Color.FromArgb(111, 118, 132);
        static readonly Color CBlue = Color.FromArgb(76, 141, 255);
        static readonly Color CBlueLight = Color.FromArgb(179, 209, 255);
        static readonly Color CBlueSoft = Color.FromArgb(23, 33, 50);
        static readonly Color CGreen = Color.FromArgb(74, 222, 128);
        static readonly Color CYellow = Color.FromArgb(250, 204, 21);
        static readonly Color CRed = Color.FromArgb(248, 113, 113);
        static readonly Color CRedText = Color.FromArgb(252, 165, 165);
        static readonly Color CRedSoft = Color.FromArgb(38, 23, 25);
        const int EdgeBgr = 0x00332F2D;

        const int BaseWidth = 340;
        const int MaxRows = 4;

        enum Kind { Brand, Engine, Section, Job, More, Empty, Separator, Item }

        class Block
        {
            public Kind Kind;
            public Rectangle R;
            public string Key, Text, Icon;
            public int Count;
            public Job Job;
            public bool Click, Enabled = true, Danger;
            public Action Run;
        }

        readonly Action<string> openUi;
        readonly Action pauseAll, quit;
        readonly List<Block> blocks = new List<Block>();
        readonly Timer refresh = new Timer { Interval = 1000 };
        readonly Timer watch = new Timer { Interval = 100 };
        readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>();
        Icon brandIcon;
        int dpi;
        float k = 1;
        Font fBrand, fName, fTitle, fSmall, fLabel, fItem, fPill;
        Size menuSize;
        Point anchor;
        string hotKey;
        bool dwmRound;

        List<Job> active = new List<Job>();
        int running;

        public TrayMenu(Action<string> openUi, Action pauseAll, Action quit)
        {
            this.openUi = openUi;
            this.pauseAll = pauseAll;
            this.quit = quit;
            Text = Program.Name;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = CBg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            refresh.Tick += (s, e) => { LoadData(); Rebuild(); };
            watch.Tick += (s, e) => CheckOutsideClick();
            SetDpi(96);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                cp.ExStyle |= 0x80;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int dark = 1, round = 2, edge = EdgeBgr;
                Win32.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
                dwmRound = Win32.DwmSetWindowAttribute(Handle, 33, ref round, 4) == 0;
                if (dwmRound) Win32.DwmSetWindowAttribute(Handle, 34, ref edge, 4);
            }
            catch { }
        }

        public void ShowAt(Point pt)
        {
            anchor = pt;
            SetDpi(MonitorDpi(pt));
            LoadData();
            hotKey = null;
            Build();
            Place();
            if (!Visible) Show();
            Activate();
            Win32.SetForegroundWindow(Handle);
            Invalidate();
            refresh.Start();
            watch.Start();
        }

        void HideMenu()
        {
            refresh.Stop();
            watch.Stop();
            hotKey = null;
            if (Visible) Hide();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            HideMenu();
        }

        void CheckOutsideClick()
        {
            if (!Visible) { watch.Stop(); return; }
            bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0;
            if (down && !Bounds.Contains(Cursor.Position)) HideMenu();
        }

        void Place()
        {
            var wa = Screen.FromPoint(anchor).WorkingArea;
            int w = menuSize.Width, h = Math.Min(menuSize.Height, wa.Height);
            int x = anchor.X, y = anchor.Y;
            if (x + w > wa.Right) x = anchor.X - w;
            if (y + h > wa.Bottom) y = anchor.Y - h;
            x = Math.Max(wa.Left, Math.Min(x, wa.Right - w));
            y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - h));
            var r = new Rectangle(x, y, w, h);
            if (Bounds != r) Bounds = r;
        }

        void Rebuild()
        {
            var old = menuSize;
            Build();
            if (menuSize != old) Place();
            Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0)
            {
                int d = (int)((long)m.WParam & 0xFFFF);
                if (d != dpi) { SetDpi(d); Build(); Place(); Invalidate(); }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        void LoadData()
        {
            try { active = Downloads.Instance.ActiveJobs(); }
            catch (Exception ex) { Log.Write("TrayMenu: " + ex.Message); active = new List<Job>(); }
            running = active.Count;
        }

        int S(float v) { return (int)Math.Round(v * k); }

        Block Add(Kind kind, int x, ref int y, int w, int h)
        {
            var b = new Block { Kind = kind, R = new Rectangle(x, y, w, h) };
            blocks.Add(b);
            y += h;
            return b;
        }

        void Build()
        {
            blocks.Clear();
            int w = S(BaseWidth), pad = S(6), x = pad, iw = w - pad * 2, y = pad;
            Add(Kind.Brand, x, ref y, iw, S(30));
            var eng = Add(Kind.Engine, x, ref y, iw, S(56));
            eng.Click = true;
            eng.Key = "engine";
            eng.Run = () => openUi(null);
            y += S(6);

            var head = Add(Kind.Section, x, ref y, iw, S(28));
            head.Text = "Aktif indirmeler";
            head.Count = active.Count;
            if (active.Count == 0) Add(Kind.Empty, x, ref y, iw, S(24)).Text = "Şu an indirilen bir şey yok";
            foreach (var j in active.Take(MaxRows))
            {
                var b = Add(Kind.Job, x, ref y, iw, S(52));
                b.Job = j;
                b.Click = true;
                b.Key = "job:" + j.id;
                b.Run = () => openUi("#/downloads");
            }
            if (active.Count > MaxRows)
            {
                var m = Add(Kind.More, x, ref y, iw, S(28));
                m.Text = "+" + (active.Count - MaxRows) + " indirme daha";
                m.Click = true;
                m.Key = "more";
                m.Run = () => openUi("#/downloads");
            }
            y += S(4);

            Add(Kind.Separator, x, ref y, iw, S(9));
            var clip = ClipWatch.Url;
            Item("panel", "Paneli aç", true, false, () => openUi(null), x, ref y, iw);
            Item("paste", "Kopyalanan bağlantıyı indir", clip != null && Tools.Ready, false,
                () => openUi("#/video/u/" + Uri.EscapeDataString(clip ?? "")), x, ref y, iw);
            Item("folder", "İndirme klasörünü aç", true, false, OpenFolder, x, ref y, iw);
            Item("pause", "Tümünü duraklat", running > 0, false, pauseAll, x, ref y, iw);
            Item("exit", "Çıkış", true, true, quit, x, ref y, iw);
            y += pad;
            menuSize = new Size(w, y);
        }

        static void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Settings.D.downloadDir);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + Settings.D.downloadDir + "\"");
            }
            catch (Exception ex) { Log.Write("Open folder: " + ex.Message); }
        }

        void Item(string icon, string text, bool enabled, bool danger, Action run, int x, ref int y, int w)
        {
            var b = Add(Kind.Item, x, ref y, w, S(34));
            b.Icon = icon;
            b.Text = text;
            b.Enabled = enabled;
            b.Danger = danger;
            b.Click = true;
            b.Key = "item:" + icon;
            b.Run = run;
        }

        int HitIndex(Point p)
        {
            for (int i = 0; i < blocks.Count; i++)
                if (blocks[i].Click && blocks[i].Enabled && blocks[i].R.Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitIndex(e.Location);
            string key = i < 0 ? null : blocks[i].Key;
            if (key != hotKey) { hotKey = key; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hotKey != null) { hotKey = null; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = HitIndex(e.Location);
            if (i >= 0) Run(blocks[i]);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape: HideMenu(); return true;
                case Keys.Down: MoveHot(1); return true;
                case Keys.Up: MoveHot(-1); return true;
                case Keys.Enter:
                case Keys.Space:
                    var b = blocks.FirstOrDefault(x => x.Click && x.Enabled && x.Key == hotKey);
                    if (b != null) Run(b);
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void MoveHot(int dir)
        {
            var list = blocks.Where(b => b.Click && b.Enabled).ToList();
            if (list.Count == 0) return;
            int i = list.FindIndex(b => b.Key == hotKey);
            i = i < 0 ? (dir > 0 ? 0 : list.Count - 1) : (i + dir + list.Count) % list.Count;
            hotKey = list[i].Key;
            Invalidate();
        }

        void Run(Block b)
        {
            HideMenu();
            if (b.Run == null) return;
            try { b.Run(); } catch (Exception ex) { Log.Write("TrayMenu: " + ex); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(CBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var b in blocks) Draw(g, b, b.Key != null && b.Key == hotKey);
            if (!dwmRound)
            {
                g.SmoothingMode = SmoothingMode.None;
                using (var p = new Pen(CEdge)) g.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        void Draw(Graphics g, Block b, bool hot)
        {
            var r = b.R;
            switch (b.Kind)
            {
                case Kind.Brand:
                {
                    int ic = S(16);
                    var ir = new Rectangle(r.X + S(8), r.Y + (r.Height - ic) / 2, ic, ic);
                    if (brandIcon == null) brandIcon = AppIcon.Get(ic);
                    g.DrawIcon(brandIcon, ir);
                    Txt(g, Program.Name, fBrand, CText2, new Rectangle(ir.Right + S(8), r.Y, r.Right - ir.Right - S(16), r.Height));
                    break;
                }
                case Kind.Engine:
                    DrawEngine(g, r, hot);
                    break;
                case Kind.Section:
                    Txt(g, b.Text, fLabel, CMuted, new Rectangle(r.X + S(8), r.Y, r.Width - S(16), r.Height));
                    if (b.Count > 0) Pill(g, b.Count.ToString(), r.Right - S(8), r.Y + r.Height / 2);
                    break;
                case Kind.Empty:
                    Txt(g, b.Text, fSmall, CFaint, new Rectangle(r.X + S(8), r.Y, r.Width - S(16), r.Height));
                    break;
                case Kind.Job:
                    DrawJob(g, b.Job, r, hot);
                    break;
                case Kind.More:
                    if (hot) FillRound(g, r, S(8), CHover);
                    Txt(g, b.Text, fSmall, CMuted, new Rectangle(r.X + S(10), r.Y, r.Width - S(20), r.Height));
                    Txt(g, "Tümünü gör", fSmall, hot ? CText : CBlueLight, new Rectangle(r.X, r.Y, r.Width - S(10), r.Height), true);
                    break;
                case Kind.Separator:
                {
                    var sm = g.SmoothingMode;
                    g.SmoothingMode = SmoothingMode.None;
                    int ly = r.Y + r.Height / 2;
                    using (var p = new Pen(CLine)) g.DrawLine(p, r.X + S(4), ly, r.Right - S(4), ly);
                    g.SmoothingMode = sm;
                    break;
                }
                case Kind.Item:
                {
                    bool en = b.Enabled, h = hot && en;
                    if (h) FillRound(g, r, S(8), b.Danger ? CRedSoft : CHover);
                    Color fg = !en ? CFaint : h ? (b.Danger ? CRedText : CText) : CText2;
                    Color ic = !en ? CFaint : h ? (b.Danger ? CRedText : CText) : CMuted;
                    int isz = S(16);
                    var ir = new Rectangle(r.X + S(10), r.Y + (r.Height - isz) / 2, isz, isz);
                    Glyph(g, b.Icon, ir, ic);
                    Txt(g, b.Text, fItem, fg, new Rectangle(ir.Right + S(10), r.Y, r.Right - ir.Right - S(20), r.Height));
                    break;
                }
            }
        }

        void DrawEngine(Graphics g, Rectangle r, bool hot)
        {
            FillRound(g, r, S(10), hot ? CHover : CCard);
            StrokeRound(g, r, S(10), CCardLine);
            int av = S(38);
            var ar = new Rectangle(r.X + S(9), r.Y + (r.Height - av) / 2, av, av);
            FillRound(g, ar, S(10), CHover);
            Glyph(g, "download", new Rectangle(ar.X + S(10), ar.Y + S(10), S(18), S(18)), CBlueLight);
            int tx = ar.Right + S(11), tw = r.Right - S(12) - tx;

            string title, sub;
            Color dot;
            if (Tools.Busy)
            {
                title = "İndirme motoru kuruluyor";
                sub = Tools.Step + (Tools.Total > 0 ? " · %" + (int)(Tools.Done * 100 / Tools.Total) : "");
                dot = CYellow;
            }
            else if (Tools.Updating) { title = "İndirme motoru güncelleniyor"; sub = "yt-dlp " + Tools.YtDlpVersion; dot = CYellow; }
            else if (Tools.Ready) { title = "İndirme motoru hazır"; sub = "yt-dlp " + Tools.YtDlpVersion; dot = CGreen; }
            else { title = "İndirme motoru eksik"; sub = string.IsNullOrEmpty(Tools.Error) ? "Paneli açıp kurulumu başlat" : "Kurulum başarısız"; dot = CRed; }
            Txt(g, title, fName, CText, new Rectangle(tx, r.Y + S(9), tw, S(20)));
            int d = S(7), ly = r.Y + S(31), lh = S(16);
            Dot(g, new Rectangle(tx, ly + (lh - d) / 2, d, d), dot);
            Txt(g, sub, fSmall, CMuted, new Rectangle(tx + d + S(7), ly, tw - d - S(7), lh));
        }

        void DrawJob(Graphics g, Job j, Rectangle r, bool hot)
        {
            if (hot) FillRound(g, r, S(8), CHover);
            var cr = new Rectangle(r.X + S(8), r.Y + (r.Height - S(30)) / 2, S(53), S(30));
            var th = Thumb(j.thumb, cr.Size);
            if (th != null) FillImage(g, th, cr, S(5));
            else
            {
                FillRound(g, cr, S(5), CThumb);
                Glyph(g, j.mode == "audio" ? "music" : "video", new Rectangle(cr.X + (cr.Width - S(14)) / 2, cr.Y + (cr.Height - S(14)) / 2, S(14), S(14)), CFaint);
            }

            int tx = cr.Right + S(10), right = r.Right - S(10), tw = right - tx;
            bool run = j.status == "downloading" || j.status == "processing";
            string st = j.status == "queued" ? "Sırada" : j.status == "processing" ? "İşleniyor" : j.percent >= 0 ? "%" + (int)j.percent : "İndiriliyor";
            int ly = r.Y + S(5), lh = S(18), dot = S(6);
            int stw = Measure(g, st, fSmall), sx = right - stw;
            Dot(g, new Rectangle(sx - dot - S(5), ly + (lh - dot) / 2, dot, dot), run ? CBlue : CFaint);
            Txt(g, st, fSmall, run ? CBlueLight : CMuted, new Rectangle(sx, ly, stw + S(2), lh));
            Txt(g, string.IsNullOrEmpty(j.title) ? j.url : j.title, fTitle, CText, new Rectangle(tx, ly, sx - dot - S(13) - tx, lh));

            var pr = new Rectangle(tx, r.Y + S(27), tw, Math.Max(2, S(4)));
            FillRound(g, pr, pr.Height / 2, CHover);
            if (j.percent > 0)
            {
                int fw = (int)Math.Round(pr.Width * Math.Min(1, j.percent / 100));
                if (fw > 0) FillRound(g, new Rectangle(pr.X, pr.Y, Math.Max(fw, pr.Height), pr.Height), pr.Height / 2, run ? CBlue : CFaint);
            }

            string left, rightText;
            if (j.status == "downloading" && j.downloaded > 0)
            {
                left = Fmt.Bytes(j.downloaded) + (j.total > 0 ? " / " + (j.totalApprox ? "≈" : "") + Fmt.Bytes(j.total) : "");
                rightText = (j.speed > 0 ? Fmt.Bytes(j.speed) + "/sn" : "") + (j.eta > 0 ? " · " + Fmt.Eta(j.eta) : "");
            }
            else
            {
                left = string.IsNullOrEmpty(j.stage) ? (j.status == "queued" ? "Sırada bekliyor" : "Hazırlanıyor") : j.stage;
                rightText = j.label ?? "";
            }
            var nr = new Rectangle(tx, r.Y + S(33), tw, S(16));
            int lw = Math.Min(Measure(g, left, fSmall), tw);
            Txt(g, left, fSmall, CText2, new Rectangle(nr.X, nr.Y, lw + S(2), nr.Height));
            Txt(g, rightText, fSmall, CMuted, new Rectangle(nr.X + lw + S(10), nr.Y, nr.Width - lw - S(10), nr.Height), true);
        }

        void Pill(Graphics g, string text, int right, int cy)
        {
            int h = S(18), w = Math.Max(h, Measure(g, text, fPill) + S(10));
            var pr = new Rectangle(right - w, cy - h / 2, w, h);
            FillRound(g, pr, h / 2, CBlueSoft);
            Txt(g, text, fPill, CBlueLight, pr, false, true);
        }

        static void Glyph(Graphics g, string name, Rectangle r, Color c)
        {
            float k = r.Width / 24f;
            var st = g.Save();
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(k, k);
            using (var p = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                switch (name)
                {
                    case "panel":
                        using (var path = Round(new RectangleF(3, 4, 18, 16), 2.5f)) g.DrawPath(p, path);
                        g.DrawLine(p, 3, 9, 21, 9);
                        break;
                    case "pause":
                        g.DrawLine(p, 9, 6, 9, 18);
                        g.DrawLine(p, 15, 6, 15, 18);
                        break;
                    case "exit":
                        g.DrawArc(p, 4.5f, 5f, 15f, 15f, -60f, 300f);
                        g.DrawLine(p, 12, 3, 12, 11);
                        break;
                    case "download":
                        g.DrawLine(p, 12, 4, 12, 15);
                        g.DrawLines(p, new[] { new PointF(7, 10), new PointF(12, 15), new PointF(17, 10) });
                        g.DrawLine(p, 5, 20, 19, 20);
                        break;
                    case "paste":
                        using (var path = Round(new RectangleF(8, 3, 8, 4), 1f)) g.DrawPath(p, path);
                        g.DrawLines(p, new[] { new PointF(16, 5), new PointF(18, 5), new PointF(20, 7), new PointF(20, 19), new PointF(18, 21), new PointF(6, 21), new PointF(4, 19), new PointF(4, 7), new PointF(6, 5), new PointF(8, 5) });
                        break;
                    case "folder":
                        g.DrawLines(p, new[] { new PointF(3, 7), new PointF(5, 5), new PointF(9, 5), new PointF(11, 7), new PointF(19, 7), new PointF(21, 9), new PointF(21, 17), new PointF(19, 19), new PointF(5, 19), new PointF(3, 17), new PointF(3, 7) });
                        break;
                    case "video":
                        using (var path = Round(new RectangleF(3, 6, 13, 12), 2f)) g.DrawPath(p, path);
                        g.DrawLines(p, new[] { new PointF(16, 10), new PointF(21, 7), new PointF(21, 17), new PointF(16, 14) });
                        break;
                    case "music":
                        g.DrawLines(p, new[] { new PointF(9, 18), new PointF(9, 5), new PointF(20, 3), new PointF(20, 16) });
                        g.DrawEllipse(p, 3, 15, 6, 6);
                        g.DrawEllipse(p, 14, 13, 6, 6);
                        break;
                }
            }
            g.Restore(st);
        }

        const TextFormatFlags TextBase = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

        static void Txt(Graphics g, string s, Font f, Color c, Rectangle r, bool alignRight = false, bool center = false)
        {
            if (r.Width <= 0) return;
            var fl = TextBase | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            fl |= center ? TextFormatFlags.HorizontalCenter : alignRight ? TextFormatFlags.Right : TextFormatFlags.Left;
            TextRenderer.DrawText(g, s ?? "", f, r, c, fl);
        }

        static int Measure(Graphics g, string s, Font f)
        {
            return TextRenderer.MeasureText(g, s ?? "", f, new Size(int.MaxValue, int.MaxValue), TextBase).Width;
        }

        static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static void FillRound(Graphics g, Rectangle r, int radius, Color c)
        {
            using (var p = Round(r, radius))
            using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        static void StrokeRound(Graphics g, Rectangle r, int radius, Color c)
        {
            using (var p = Round(new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), radius))
            using (var pen = new Pen(c)) g.DrawPath(pen, p);
        }

        static void Dot(Graphics g, Rectangle r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
        }

        static void FillImage(Graphics g, Bitmap img, Rectangle r, int radius)
        {
            using (var p = Round(r, radius))
            using (var tb = new TextureBrush(img, WrapMode.Clamp))
            {
                tb.TranslateTransform(r.X, r.Y);
                if (img.Width != r.Width || img.Height != r.Height) tb.ScaleTransform(r.Width / (float)img.Width, r.Height / (float)img.Height);
                g.FillPath(tb, p);
            }
        }

        Bitmap Thumb(string key, Size size)
        {
            if (key == null) return null;
            Bitmap b;
            if (thumbs.TryGetValue(key, out b)) return b;
            b = null;
            try
            {
                var f = Thumbs.FileFor(key);
                if (f != null) b = LoadScaled(f, size);
            }
            catch { }
            if (b != null || Thumbs.FileFor(key) != null) thumbs[key] = b;
            return b;
        }

        static Bitmap LoadScaled(string file, Size size)
        {
            using (var ms = new MemoryStream(File.ReadAllBytes(file)))
            using (var src = Image.FromStream(ms))
            {
                var dst = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(dst))
                using (var ia = new ImageAttributes())
                {
                    g.Clear(CThumb);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    float k = Math.Min(size.Width / (float)src.Width, size.Height / (float)src.Height);
                    int w = Math.Max(1, (int)Math.Round(src.Width * k)), h = Math.Max(1, (int)Math.Round(src.Height * k));
                    var to = new Rectangle((size.Width - w) / 2, (size.Height - h) / 2, w, h);
                    g.DrawImage(src, to, 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                }
                return dst;
            }
        }

        void SetDpi(int value)
        {
            if (value <= 0) value = 96;
            if (value == dpi) return;
            dpi = value;
            k = dpi / 96f;
            DisposeFonts();
            fBrand = MakeFont(12f, true);
            fName = MakeFont(13.5f, true);
            fTitle = MakeFont(12.5f, true);
            fSmall = MakeFont(11.5f, false);
            fLabel = MakeFont(12f, true);
            fItem = MakeFont(13f, false);
            fPill = MakeFont(10.5f, true);
            DisposeImages();
        }

        Font MakeFont(float px, bool semibold)
        {
            if (semibold)
            {
                var f = new Font("Segoe UI Semibold", px * k, FontStyle.Regular, GraphicsUnit.Pixel);
                if (f.Name == "Segoe UI Semibold") return f;
                f.Dispose();
                return new Font("Segoe UI", px * k, FontStyle.Bold, GraphicsUnit.Pixel);
            }
            return new Font("Segoe UI", px * k, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        void DisposeFonts()
        {
            foreach (var f in new[] { fBrand, fName, fTitle, fSmall, fLabel, fItem, fPill }) if (f != null) f.Dispose();
        }

        void DisposeImages()
        {
            foreach (var b in thumbs.Values) if (b != null) b.Dispose();
            thumbs.Clear();
            if (brandIcon != null) { brandIcon.Dispose(); brandIcon = null; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                refresh.Dispose();
                watch.Dispose();
                DisposeFonts();
                DisposeImages();
            }
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }

        [DllImport("user32")]
        static extern IntPtr MonitorFromPoint(POINT pt, uint flags);

        [DllImport("shcore")]
        static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

        [DllImport("user32")]
        static extern short GetAsyncKeyState(int key);

        static int MonitorDpi(Point p)
        {
            try
            {
                uint x, y;
                var m = MonitorFromPoint(new POINT { X = p.X, Y = p.Y }, 2);
                if (m != IntPtr.Zero && GetDpiForMonitor(m, 0, out x, out y) == 0 && x > 0) return (int)x;
            }
            catch { }
            return 96;
        }
    }
}
