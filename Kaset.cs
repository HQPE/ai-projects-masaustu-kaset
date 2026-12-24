using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Windows.Foundation;
using Windows.Media.Control;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace KasetApp
{
    // ================================================================ Windows API
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; public PT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT pos, ref PT size, IntPtr src, ref PT srcPos, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        public static string ClassOf(IntPtr h) { StringBuilder sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString(); }
    }

    // ================================================================ ayarlar (anahtar=değer)
    static class Cfg
    {
        static readonly Dictionary<string, string> d = new Dictionary<string, string>(); static string path;
        public static void Open(string dir)
        {
            Directory.CreateDirectory(dir); path = Path.Combine(dir, "ayarlar.txt");
            try { if (File.Exists(path)) foreach (string l in File.ReadAllLines(path)) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); } }
            catch (Exception ex) { Shell.Log("Ayar okunamadı: " + ex.Message); }
        }
        public static string Str(string k, string def) { string v; return d.TryGetValue(k, out v) ? v : def; }
        public static int Int(string k, int def) { int n; return int.TryParse(Str(k, ""), out n) ? n : def; }
        public static bool On(string k, bool def) { return Int(k, def ? 1 : 0) == 1; }
        public static void Set(string k, object v)
        {
            d[k] = v is bool ? ((bool)v ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture); if (path == null) return;
            try { List<string> l = new List<string>(); foreach (KeyValuePair<string, string> p in d) l.Add(p.Key + "=" + p.Value); File.WriteAllLines(path, l.ToArray()); }
            catch (Exception ex) { Shell.Log("Ayar yazılamadı: " + ex.Message); }
        }
    }

    // ================================================================ piksel tuval
    class Canvas
    {
        public readonly int W, H; public readonly int[] Buf;   // ARGB, düz alfa
        public Canvas(int w, int h) { W = w; H = h; Buf = new int[w * h]; }
        public void Clear() { Array.Clear(Buf, 0, Buf.Length); }
        // Aynı noktaya hep aynı sayıyı verir; dokular her karede yer değiştirmesin.
        public static double Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535.0; } }
        public static double Clamp(double v) { return Math.Max(0, Math.Min(1, v)); }
        public static int Mix(int a, int b, double f)
        {
            f = Clamp(f); int r = (int)(((a >> 16) & 255) * (1 - f) + ((b >> 16) & 255) * f), g = (int)(((a >> 8) & 255) * (1 - f) + ((b >> 8) & 255) * f), bl = (int)((a & 255) * (1 - f) + (b & 255) * f);
            return r << 16 | g << 8 | bl;
        }
        public void Px(int x, int y, int rgb, double a = 1)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || a <= 0) return; a = Math.Min(1, a);
            int i = y * W + x; double ba = ((Buf[i] >> 24) & 255) / 255.0, oa = a + ba * (1 - a);
            Buf[i] = (int)Math.Round(oa * 255) << 24 | Mix(Buf[i] & 0xffffff, rgb, a / oa);
        }
        public void Box(int x, int y, int w, int h, int rgb, double a = 1) { for (int yy = y; yy < y + h; yy++) for (int xx = x; xx < x + w; xx++) Px(xx, yy, rgb, a); }
        public void Disc(double cx, double cy, double r, int rgb, double a = 1) { for (int y = (int)(cy - r - 1); y <= cy + r + 1; y++) for (int x = (int)(cx - r - 1); x <= cx + r + 1; x++) if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Px(x, y, rgb, a); }

        static readonly string[] Dig = { "####.##.##.####", ".#.##..#..#.###", "###..#####..###", "###..####..####", "#.##.####..#..#", "####..###..####", "####..####.####", "###..#..#..#..#", "####.#####.####", "####.####..####" };
        // 3x5 rakamlar ve iki nokta; yazının genişliğini döndürür
        public int Num(string s, int x, int y, int rgb)
        {
            int cx = x;
            foreach (char c in s)
            {
                if (c == ':') { Px(cx, y + 1, rgb); Px(cx, y + 3, rgb); cx += 2; continue; }
                if (c >= '0' && c <= '9') for (int i = 0; i < 15; i++) if (Dig[c - '0'][i] == '#') Px(cx + i % 3, y + i / 3, rgb);
                cx += 4;
            }
            return cx - x - 1;
        }

        // Harfler Windows yazı tipinden 1 bit olarak alınır; böylece Türkçe ve diğer diller de piksel piksel yazılır.
        static readonly Dictionary<string, bool[,]> texts = new Dictionary<string, bool[,]>();
        public static bool[,] Glyphs(string s, int px, bool bold)
        {
            string key = px + (bold ? "b" : "n") + s; bool[,] m; if (texts.TryGetValue(key, out m)) return m; if (texts.Count > 60) texts.Clear();
            using (Font f = new Font("Tahoma", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel)) using (Bitmap one = new Bitmap(1, 1)) using (Graphics g1 = Graphics.FromImage(one))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap; g1.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                int w = Math.Max(1, Math.Min(1200, (int)Math.Ceiling(g1.MeasureString(s, f, 4000, sf).Width) + 1)), h = px + 4;
                using (Bitmap b = new Bitmap(w, h)) using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Black); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit; g.DrawString(s, f, Brushes.White, 0, 0, sf);
                    m = new bool[w, h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) m[x, y] = b.GetPixel(x, y).R > 127;
                }
            }
            texts[key] = m; return m;
        }
        public void Text(bool[,] m, int x, int y, int rgb, int x0, int x1) { for (int yy = 0; yy < m.GetLength(1); yy++) for (int xx = 0; xx < m.GetLength(0); xx++) if (m[xx, yy] && x + xx >= x0 && x + xx <= x1) Px(x + xx, y + yy, rgb); }

        int[] line;
        public void Blit(Bitmap b, int s)
        {
            int bw = W * s; if (line == null || line.Length != bw) line = new int[bw];
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int c = Buf[y * W + x], a = (c >> 24) & 255, p = a << 24 | ((c >> 16) & 255) * a / 255 << 16 | ((c >> 8) & 255) * a / 255 << 8 | (c & 255) * a / 255;
                    for (int k = 0; k < s; k++) line[x * s + k] = p;
                }
                for (int k = 0; k < s; k++) Marshal.Copy(line, 0, new IntPtr(d.Scan0.ToInt64() + (long)(y * s + k) * d.Stride), bw);
            }
            b.UnlockBits(d);
        }
        public Bitmap ToBitmap(int s) { Bitmap b = new Bitmap(W * s, H * s, PixelFormat.Format32bppPArgb); Blit(b, s); return b; }
    }

    // ================================================================ Loki: gri British Shorthair
    static class Loki
    {
        const int Line = 0x3b414d;
        static readonly string[] Sit = { "..g.......g..", "..gg.....gg..", "..ggggggggg..", ".ggggggggggg.", ".gaagggggaag.", ".gakggnggkag.", "..gggwwwggg..", "...ggggggg...", "..gdgggggdg..", ".ggdglllgdgg.", ".ggdglllgdgg.", ".gggdgggdggg.", ".ggwwdgdwwgg." };
        static readonly string[] Curl = { ".g..g............", ".gggggggggggg....", "ggggggggggggggg..", "gkkgkkgggggggggg.", "gggnggggddgggggg.", ".ggggggdggggggddd", "..wwwddddddddddd." };
        static int Col(char c) { return c == 'g' ? 0x8b93a1 : c == 'd' ? 0x737b89 : c == 'l' ? 0xa3abb8 : c == 'w' ? 0xc6ccd6 : c == 'a' ? 0xe8a33c : c == 'n' ? 0xd98a94 : 0x23262e; }
        static void Sprite(Canvas c, string[] art, int x, int y)
        {
            for (int j = 0; j < art.Length; j++) for (int i = 0; i < art[j].Length; i++) if (art[j][i] != '.') { c.Px(x + i - 1, y + j, Line); c.Px(x + i + 1, y + j, Line); c.Px(x + i, y + j - 1, Line); }
            for (int j = 0; j < art.Length; j++) for (int i = 0; i < art[j].Length; i++) if (art[j][i] != '.') c.Px(x + i, y + j, Col(art[j][i]));
        }
        // floor: bastığı yerin y değeri. closed: gözler kapalı
        public static void Awake(Canvas c, int x, int floor, double t, bool closed)
        {
            int y = floor - Sit.Length; double sw = Math.Sin(t * 1.3) * 2.2;
            for (int i = 0; i < 9; i++) { int tx = x + 12 + (int)Math.Round(i * 0.7), ty = floor - 1 - (int)Math.Round(i > 3 ? (i - 3) * (0.8 + sw * 0.15) : 0); c.Px(tx, ty, 0x7e8694); c.Px(tx, ty - 1, i > 6 ? 0x737b89 : 0x8b93a1); c.Px(tx, ty - 2, Line, 0.6); }
            Sprite(c, Sit, x, y);
            if (closed || t % 5.3 < 0.16) for (int i = 0; i < 2; i++) { c.Px(x + 2 + i, y + 4, 0x8b93a1); c.Px(x + 9 + i, y + 4, 0x8b93a1); c.Px(x + 2 + i, y + 5, 0x454b57); c.Px(x + 9 + i, y + 5, 0x454b57); }
        }
        public static void Asleep(Canvas c, int x, int floor, double t)
        {
            Sprite(c, Curl, x, floor - Curl.Length);
            for (int i = 0; i < 2; i++) { double q = (t * 0.35 + i * 0.5) % 1; int zx = x + 1 - (int)(q * 3), zy = floor - 10 - (int)(q * 9); for (int k = 0; k < 4; k++) { c.Px(zx + k, zy, 0xffffff, 1 - q); c.Px(zx + k, zy + 3, 0xffffff, 1 - q); } c.Px(zx + 2, zy + 1, 0xffffff, 1 - q); c.Px(zx + 1, zy + 2, 0xffffff, 1 - q); }
        }
        public static void Hearts(Canvas c, int x, int top, double h)
        {
            string[] art = { "h.h", "hhh", ".h." };
            for (int i = 0; i < 3; i++) { double q = h - i * 0.35; if (q < 0 || q > 1.8) continue; int hx = x + i * 4 + (int)(Math.Sin(q * 4 + i) * 1.5), hy = top - (int)(q * 7); for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) if (art[j][k] == 'h') c.Px(hx + k, hy + j, 0xe05a72, 1 - q / 2); }
        }
    }

    // ================================================================ pencere
    abstract class LayerForm : Form
    {
        protected readonly Canvas C; protected double Clock; Bitmap bmp; readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); readonly Stopwatch sw = Stopwatch.StartNew(); readonly int interval;
        double last, check; bool hidden, game, errored, down, moved; Point downAt, formAt;
        protected abstract void Draw(double dt);              // tuvale çizer
        protected abstract void Tap(int x, int y);            // tuval pikselinde tıklama
        protected virtual void Always(double dt) { }          // gizliyken de çalışır
        protected virtual bool Wanted { get { return true; } }
        protected abstract Point Home(Rectangle wa);          // ilk konum
        protected virtual bool Snap { get { return false; } } // görev çubuğuna yapış

        protected LayerForm(Canvas c, string title, int ms)
        {
            C = c; interval = ms; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = Cfg.On("ustte", true); Text = title; Cursor = Cursors.Hand; Rebuild();
            timer.Interval = ms; timer.Tick += delegate { Frame(); }; timer.Start();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80 | 0x08000000 | (Cfg.On("tiklama_gecsin", false) ? 0x20 : 0); return cp; } }
        public void ApplyThrough() { int ex = Native.GetWindowLong(Handle, -20); Native.SetWindowLong(Handle, -20, Cfg.On("tiklama_gecsin", false) ? ex | 0x20 : ex & ~0x20); }
        int Zoom { get { return Math.Max(2, Math.Min(5, Cfg.Int("boyut", 3))); } }
        public void Rebuild() { if (bmp != null) bmp.Dispose(); bmp = new Bitmap(C.W * Zoom, C.H * Zoom, PixelFormat.Format32bppPArgb); Size = bmp.Size; Place(); }
        public void Place()
        {
            int sx = Cfg.Int("x", int.MinValue), sy = Cfg.Int("y", int.MinValue); bool none = sx == int.MinValue || sy == int.MinValue;
            Rectangle wa = (none ? Screen.PrimaryScreen : Screen.FromPoint(new Point(sx + 40, sy + 40))).WorkingArea; Point p = none ? Home(wa) : new Point(sx, sy);
            Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, p.X)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, p.Y)));
        }
        bool GameOnTop()
        {
            IntPtr h = Native.GetForegroundWindow(); if (h == IntPtr.Zero || h == Handle) return false; string c = Native.ClassOf(h);
            if (c == "Progman" || c == "WorkerW" || c == "XamlExplorerHostIslandWindow" || c == "MultitaskingViewFrame") return false;
            Native.RECT r; if (!Native.GetWindowRect(h, out r)) return false; Rectangle b = Screen.FromControl(this).Bounds; return r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom;
        }
        void Frame()
        {
            try
            {
                double now = sw.Elapsed.TotalSeconds, dt = Math.Min(0.25, now - last); last = now; Clock += dt;
                if (now > check) { check = now + 1; game = GameOnTop(); }
                Always(dt); bool hide = game || !Wanted;
                if (hide != hidden) { hidden = hide; Visible = !hide; timer.Interval = hide ? 500 : interval; }
                if (hidden) return;
                C.Clear(); Draw(dt); C.Blit(bmp, Zoom); Push();
            }
            catch (Exception ex) { if (!errored) { errored = true; Shell.Log(ex.ToString()); } }
        }
        void Push()
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero), mem = Native.CreateCompatibleDC(screen), hb = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hb = bmp.GetHbitmap(Color.FromArgb(0)); old = Native.SelectObject(mem, hb);
                Native.PT pos = new Native.PT(Left, Top), size = new Native.PT(bmp.Width, bmp.Height), src = new Native.PT(0, 0); Native.BLEND b = new Native.BLEND(); b.Alpha = 255; b.Format = 1;
                if (!Native.UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref src, 0, ref b, 2) && !errored) { errored = true; Shell.Log("Pencere çizilemedi: " + Marshal.GetLastWin32Error()); }
            }
            finally { if (hb != IntPtr.Zero) { Native.SelectObject(mem, old); Native.DeleteObject(hb); } Native.DeleteDC(mem); Native.ReleaseDC(IntPtr.Zero, screen); }
        }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; moved = false; downAt = Cursor.Position; formAt = Location; } }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!down) return; Point c = Cursor.Position; int dx = c.X - downAt.X, dy = c.Y - downAt.Y; if (!moved && Math.Abs(dx) + Math.Abs(dy) < 6) return;
            moved = true; Location = new Point(formAt.X + dx, formAt.Y + dy);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Shell.ShowMenu(); return; }
            if (!down) return; down = false; if (!moved) { Tap(e.X / Zoom, e.Y / Zoom); return; }
            Rectangle wa = Screen.FromControl(this).WorkingArea; int y = Snap && Math.Abs(Bottom - wa.Bottom) < 40 ? wa.Bottom - Height : Top;
            Cfg.Set("x", Left); Cfg.Set("y", y); Place(); Cfg.Set("x", Left); Cfg.Set("y", Top);
        }
    }

    // ================================================================ simge, menü, tek kopya
    static class Shell
    {
        public static NotifyIcon Tray; public static LayerForm Form; static string log, script, vbs;
        public static void Log(string s) { if (log == null) return; try { File.AppendAllText(log, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + Environment.NewLine); } catch { } }
        // name: dosya adı (Kaset), title: görünen ad
        public static void Run(string scriptPath, string name, string title, Func<LayerForm> make, Func<Icon> icon, Action<ContextMenuStrip> fill, Func<string> status, string welcome)
        {
            script = scriptPath; vbs = name + ".vbs"; log = Path.Combine(Path.GetDirectoryName(script), name.ToLowerInvariant() + "-hata.log");
            EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, name + "MasaustuKapat");   // yeniden açılırsa eskisi kapanır
            bool mine; Mutex mx = new Mutex(true, name + "Masaustu", out mine);
            if (!mine) { quit.Set(); try { mine = mx.WaitOne(4000); } catch (AbandonedMutexException) { mine = true; } if (!mine) return; }
            try
            {
                Native.SetProcessDPIAware(); Application.EnableVisualStyles(); Application.ThreadException += delegate (object s, ThreadExceptionEventArgs e) { Log(e.Exception.ToString()); };
                // MASAUSTU_VERI yalnızca denemeler için: ayarları başka klasörde tutar.
                Cfg.Open(Environment.GetEnvironmentVariable("MASAUSTU_VERI") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), name + "Masaustu"));
                Form = make(); BuildTray(title, icon(), fill, status); Form.Show();
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { try { Form.BeginInvoke((MethodInvoker)delegate { Form.Place(); }); } catch { } };
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 500; int n = 0;
                t.Tick += delegate { if (quit.WaitOne(0)) { Application.Exit(); return; } if (n++ % 4 == 0) { string s = status(); Tray.Text = s.Length > 63 ? s.Substring(0, 63) : s; } }; t.Start();
                if (!Cfg.On("karsilandi", false)) { Cfg.Set("karsilandi", true); Tray.ShowBalloonTip(8000, title, welcome, ToolTipIcon.None); }
                Application.Run();
            }
            catch (Exception ex) { Log(ex.ToString()); }
            finally { if (Tray != null) Tray.Visible = false; try { mx.ReleaseMutex(); } catch { } GC.KeepAlive(mx); }
        }
        public static ToolStripMenuItem Item(string text, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(text); if (a != null) i.Click += delegate { a(); }; return i; }
        public static ToolStripMenuItem Toggle(string text, string key, bool def, Action after) { ToolStripMenuItem i = null; i = Item(text, delegate { Cfg.Set(key, !Cfg.On(key, def)); i.Checked = Cfg.On(key, def); if (after != null) after(); }); i.Checked = Cfg.On(key, def); return i; }
        public static ToolStripMenuItem Choice(string title, string key, int def, string[] names, int[] vals, Action after)
        {
            ToolStripMenuItem p = new ToolStripMenuItem(title); for (int i = 0; i < names.Length; i++) { int v = vals[i]; ToolStripMenuItem it = Item(names[i], delegate { Cfg.Set(key, v); if (after != null) after(); }); it.Tag = v; p.DropDownItems.Add(it); }
            p.DropDownOpening += delegate { foreach (ToolStripMenuItem it in p.DropDownItems) it.Checked = (int)it.Tag == Cfg.Int(key, def); }; return p;
        }
        public static void ShowMenu() { typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Tray, null); }
        static void BuildTray(string title, Icon icon, Action<ContextMenuStrip> fill, Func<string> status)
        {
            ContextMenuStrip m = new ContextMenuStrip(); ToolStripMenuItem top = Item("", null); top.Enabled = false; m.Items.Add(top); m.Opening += delegate { top.Text = status().Replace("&", "&&"); }; fill(m);
            m.Items.Add(new ToolStripSeparator()); m.Items.Add(Choice("Boyut", "boyut", 3, new[] { "Küçük", "Orta", "Büyük" }, new[] { 2, 3, 4 }, delegate { Form.Rebuild(); }));
            m.Items.Add(Toggle("Her zaman üstte", "ustte", true, delegate { Form.TopMost = Cfg.On("ustte", true); })); m.Items.Add(Toggle("Tıklamalar içinden geçsin", "tiklama_gecsin", false, delegate { Form.ApplyThrough(); }));
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), Path.ChangeExtension(vbs, ".lnk")); ToolStripMenuItem st = null;
            st = Item("Windows açılınca başlat", delegate { try { if (File.Exists(lnk)) File.Delete(lnk); else MakeLink(lnk); } catch (Exception ex) { Log("Başlangıç: " + ex.Message); } st.Checked = File.Exists(lnk); }); st.Checked = File.Exists(lnk); m.Items.Add(st);
            m.Items.Add(Item("Konumu sıfırla", delegate { Cfg.Set("x", ""); Cfg.Set("y", ""); Form.Place(); })); m.Items.Add(new ToolStripSeparator()); m.Items.Add(Item("Çıkış", delegate { Application.Exit(); }));
            Tray = new NotifyIcon(); Tray.Icon = icon; Tray.Text = title; Tray.ContextMenuStrip = m; Tray.Visible = true;
        }
        static void MakeLink(string lnk)
        {
            object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); string d = Path.GetDirectoryName(script);
            object s = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk }); Type t = s.GetType();
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { Path.Combine(Environment.SystemDirectory, "wscript.exe") });
            t.InvokeMember("Arguments", BindingFlags.SetProperty, null, s, new object[] { "\"" + Path.Combine(d, vbs) + "\"" });
            t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, s, new object[] { d }); t.InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
        }
        // 16x16 simge: her harf bir renk
        public static Icon Pixels(string[] art, Dictionary<char, int> pal)
        {
            using (Bitmap b = new Bitmap(16, 16))
            {
                for (int y = 0; y < art.Length; y++) for (int x = 0; x < art[y].Length; x++) if (pal.ContainsKey(art[y][x])) b.SetPixel(x, y + (16 - art.Length) / 2, Color.FromArgb(255, Color.FromArgb(pal[art[y][x]])));
                IntPtr h = b.GetHicon(); try { return (Icon)Icon.FromHandle(h).Clone(); } finally { Native.DestroyIcon(h); }
            }
        }
    }

    // ================================================================ çalan şarkı
    class Track
    {
        public string Title = "", Artist = "", App = ""; public bool Playing; public double Pos, Len; public DateTime At = DateTime.UtcNow;   // Pos, Len: saniye
        public double Now { get { double p = Pos + (Playing ? (DateTime.UtcNow - At).TotalSeconds : 0); return Len > 0 ? Math.Max(0, Math.Min(Len, p)) : Math.Max(0, p); } }
    }

    // Windows'un ses düğmelerinde gördüğün bilgiyi okur (Spotify, tarayıcı, YouTube...). Hiçbir şey internete gitmez.
    static class Media
    {
        public static volatile Track Cur; static volatile float peak; static int command; static bool logged;
        public static float Peak { get { return peak; } }
        public static void Send(int c) { Interlocked.Exchange(ref command, c); }   // 1 önceki, 2 oynat/duraklat, 3 sonraki
        public static void Start() { Thread t = new Thread(Loop); t.IsBackground = true; t.Name = "medya"; t.Start(); }

        static T Wait<T>(IAsyncOperation<T> op)
        {
            for (int i = 0; i < 300 && op.Status == AsyncStatus.Started; i++) Thread.Sleep(10);
            if (op.Status != AsyncStatus.Completed) throw new TimeoutException("Windows yanıt vermedi: " + op.Status); return op.GetResults();
        }
        static void Loop()
        {
            GlobalSystemMediaTransportControlsSessionManager man = null; IAudioMeterInformation meter = null;
            for (int i = 0; ; i++)
            {
                try
                {
                    if (i % 120 == 0) meter = Meter();                         // ses aygıtı değişmiş olabilir
                    float p = 0; if (meter != null && meter.GetPeakValue(out p) != 0) { p = 0; meter = null; } peak = p;
                    int c = Interlocked.Exchange(ref command, 0);
                    if (c != 0 || i % 12 == 0)
                    {
                        if (man == null) man = Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                        GlobalSystemMediaTransportControlsSession s = man.GetCurrentSession();
                        if (s != null && c != 0) { if (c == 1) Wait(s.TrySkipPreviousAsync()); else if (c == 2) PlayPause(s); else Wait(s.TrySkipNextAsync()); }
                        Cur = s == null ? null : Read(s);
                    }
                }
                catch (Exception ex) { if (!logged) { logged = true; Shell.Log("Medya: " + ex.Message); } man = null; meter = null; Thread.Sleep(2000); }
                Thread.Sleep(42);
            }
        }
        // Bazı uygulamalar "değiştir" komutunu duymaz; önce açıkça durdur ya da oynat denir.
        static void PlayPause(GlobalSystemMediaTransportControlsSession s)
        {
            bool on = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if (!Wait(on ? s.TryPauseAsync() : s.TryPlayAsync())) Wait(s.TryTogglePlayPauseAsync());
        }
        static Track Read(GlobalSystemMediaTransportControlsSession s)
        {
            GlobalSystemMediaTransportControlsSessionMediaProperties p = Wait(s.TryGetMediaPropertiesAsync()); GlobalSystemMediaTransportControlsSessionTimelineProperties t = s.GetTimelineProperties(); Track k = new Track();
            k.Title = (p.Title ?? "").Trim(); k.Artist = (p.Artist ?? "").Trim(); k.App = s.SourceAppUserModelId ?? "";
            k.Playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            k.Len = (t.EndTime - t.StartTime).TotalSeconds; k.Pos = (t.Position - t.StartTime).TotalSeconds; k.At = t.LastUpdatedTime.UtcDateTime;
            if (k.At.Year < 2000) { k.At = DateTime.UtcNow; k.Len = 0; }       // uygulama süre bildirmiyor
            return k;
        }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr list); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float p); }
        static IAudioMeterInformation Meter()
        {
            IMMDevice d; if (((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(0, 1, out d) != 0 || d == null) return null;
            Guid id = typeof(IAudioMeterInformation).GUID; object o; return d.Activate(ref id, 23, IntPtr.Zero, out o) == 0 ? (IAudioMeterInformation)o : null;
        }
    }

    // ================================================================ kasetin çizimi
    class Deck
    {
        public const int W = 108, H = 109, T = 22;     // T: kasetin üst kenarı
        public readonly Canvas C = new Canvas(W, H); public Track Now; public double Level, Pet = -9;
        double time, spin, slow, scroll, beat, press = -9; int pressed; string last = "";
        // gövde, açık ton, şerit 1, şerit 2. Her şarkı kendi rengini alır.
        static readonly int[][] Skins = {
            new[] { 0x3a4252, 0x566178, 0xe05a52, 0xf0a63c }, new[] { 0xb8433f, 0xd9665c, 0x2f5b93, 0xf0c75e }, new[] { 0x2f6f73, 0x4a9696, 0xf0a63c, 0xe05a52 }, new[] { 0x6a4a86, 0x8d69ad, 0xf3a6b8, 0x62c0b8 },
            new[] { 0xd9d2c0, 0xf0eadb, 0x3f7f4f, 0xe0884a }, new[] { 0x2f5b93, 0x4e86c8, 0xf0c75e, 0xe05a72 }, new[] { 0xd8774a, 0xf09a6c, 0x3a4252, 0x62ad6e }, new[] { 0x3f7f4f, 0x62ad6e, 0xf6f1e7, 0xe0884a } };
        public static int Skin(string title) { int h = 17; unchecked { foreach (char c in title) h = h * 31 + c; } return (h & 0x7fffffff) % Skins.Length; }
        public static string Clock(double s) { int n = (int)s; return n >= 6000 ? (n / 3600) + ":" + (n / 60 % 60).ToString("00") : (n / 60) + ":" + (n % 60).ToString("00"); }
        public void Push(int b) { pressed = b; press = time; }
        public int Hit(int x, int y) { return y < H - 14 ? 0 : x < 42 ? 1 : x < 66 ? 2 : 3; }

        public void Step(double dt)
        {
            time += dt; bool on = Now != null && Now.Playing; slow += ((on ? 1 : 0) - slow) * Math.Min(1, dt * 3); spin += dt * 2.6 * slow;
            beat = Math.Max(0, beat - dt * 4); if (on && Level > 0.22 && time % 0.5 < dt) beat = 1;
            string k = Now == null ? "" : Now.Title + Now.Artist; if (k != last) { last = k; scroll = -2.5; } else scroll += dt;
        }
        public void Render()
        {
            C.Clear(); bool any = Now != null && (Now.Title != "" || Now.Artist != ""), on = any && Now.Playing; int[] s = Skins[any ? Skin(Now.Title) : 0]; int edge = Canvas.Mix(s[0], 0x101218, 0.6);
            DrawLoki(on);
            // gövde
            int L = 3, R = W - 4, B = T + 68;
            for (int y = T; y <= B; y++) for (int x = L; x <= R; x++)
                {
                    int cx = Math.Min(x - L, R - x), cy = Math.Min(y - T, B - y); if (cx + cy < 2) continue;
                    bool rim = cx == 0 || cy == 0 || cx + cy == 2; C.Px(x, y, rim ? edge : y == T + 1 || x == L + 1 ? s[1] : y >= B - 2 ? Canvas.Mix(s[0], 0, 0.18) : s[0]);
                }
            foreach (int x in new[] { L + 3, R - 4 }) foreach (int y in new[] { T + 3, B - 5 }) { C.Box(x, y, 2, 2, edge); C.Px(x, y, 0xc8ccd2); }
            // etiket
            int paper = 0xf3ead6, ink = 0x3a2a2b; C.Box(10, T + 5, W - 20, 45, paper); C.Box(10, T + 5, W - 20, 2, s[2]); C.Box(10, T + 8, W - 20, 1, s[3]); C.Box(10, T + 47, W - 20, 3, s[2]); C.Box(10, T + 46, W - 20, 1, s[3]);
            Line(any ? (Now.Title == "" ? "Adsız parça" : Now.Title) : "Müzik yok", T + 9, ink, true); Line(any ? Now.Artist : "bir şarkı aç", T + 20, 0x7d6a60, false);
            // makara penceresi
            int wx = 31, wy = T + 34, ww = 46, wh = 11; double f = any && Now.Len > 0 ? Now.Now / Now.Len : 0.35; C.Box(wx - 1, wy - 1, ww + 2, wh + 2, edge); C.Box(wx, wy, ww, wh, 0x1b1d24);
            Reel(wx + 9, wy + 5, 5 + 8 * Math.Sqrt(1 - f), wx, wy, ww, wh); Reel(wx + ww - 10, wy + 5, 5 + 8 * Math.Sqrt(f), wx, wy, ww, wh);
            for (int i = 0; i < 6; i++) C.Px(wx + 18 + i, wy + 6 - i, 0xffffff, 0.12);
            if (any && Now.Len > 0) { C.Num(Clock(Now.Now), 12, T + 37, ink); string e = Clock(Now.Len); int w = e.Length * 4 - 1 - 2 * (e.Split(':').Length - 1); C.Num(e, W - 12 - w, T + 37, ink); }
            else C.Num("0:00", 12, T + 37, 0xb8a894);
            // alt parça: ses göstergesi
            for (int y = T + 53; y <= B; y++) { int d = (B - y) / 5; for (int x = 24 + d - 2; x <= W - 25 - d + 2; x++) C.Px(x, y, y == T + 53 || x == 22 + d || x == W - 23 - d ? edge : Canvas.Mix(s[0], 0, 0.1)); }
            double lv = on ? Math.Min(1, Math.Sqrt(Level) * 1.05) : 0; for (int i = 0; i < 14; i++) { bool lit = i < lv * 14; int c = i > 11 ? 0xe05a52 : i > 8 ? 0xf0c75e : 0x7bd88f; C.Box(33 + i * 3, T + 57, 2, 4, lit ? c : Canvas.Mix(c, 0x14161c, 0.8)); }
            foreach (int x in new[] { 33, 44, 62, 73 }) C.Box(x, T + 63, 3, 3, 0x14161c);
            // düğmeler
            for (int i = 1; i <= 3; i++)
            {
                int x = 20 + (i - 1) * 24, y = H - 13 + (pressed == i && time - press < 0.22 ? 2 : 0); C.Box(x, y, 21, 12 - (y - H + 13), 0x23262e); C.Box(x + 1, y + 1, 19, 8, 0xc9cdd4); C.Box(x + 1, y + 1, 19, 1, 0xeef0f3); C.Box(x + 1, y + 8, 19, 1, 0x9298a3);
                int m = x + 10, my = y + 5, k = 0x2d3039;
                if (i == 2 && on) { C.Box(m - 2, my - 2, 2, 5, k); C.Box(m + 1, my - 2, 2, 5, k); }
                else for (int a = -2; a <= 2; a++) { int len = 3 - Math.Abs(a); if (i == 2) C.Box(m - 1, my + a, len, 1, k); else if (i == 3) { C.Box(m - 3, my + a, len, 1, k); C.Box(m, my + a, len, 1, k); C.Px(m + 3, my + a, k); } else { C.Box(m + 3 - len, my + a, len, 1, k); C.Box(m - len, my + a, len, 1, k); C.Px(m - 4, my + a, k); } }
            }
        }
        // Sığmayan yazı kayar, başa dönmeden önce biraz bekler.
        void Line(string t, int y, int rgb, bool bold)
        {
            if (t == "") return; bool[,] g = Canvas.Glyphs(t, 11, bold); int w = g.GetLength(0), room = W - 26, x = 13;
            if (w <= room) { C.Text(g, x + (room - w) / 2, y, rgb, 12, W - 13); return; }
            double span = w + 22, o = Math.Max(0, scroll) * 14 % (span + 28); if (o > span) o = 0; C.Text(g, x - (int)o, y, rgb, 12, W - 13); C.Text(g, x - (int)o + (int)span, y, rgb, 12, W - 13);
        }
        void Reel(int cx, int cy, double pack, int wx, int wy, int ww, int wh)
        {
            for (int y = wy; y < wy + wh; y++) for (int x = wx; x < wx + ww; x++)
                {
                    double dx = x - cx, dy = y - cy, r = Math.Sqrt(dx * dx + dy * dy); if (r > pack) continue;
                    if (r > 4.6) { C.Px(x, y, ((int)(r * 1.5) & 1) == 0 ? 0x4a3228 : 0x573c30); continue; }
                    double a = Math.Atan2(dy, dx) + spin; bool tooth = r > 2.2 && r < 3.9 && Math.Cos(a * 6) > 0.45; C.Px(x, y, r > 3.9 ? 0xb9bdc6 : r <= 2.2 || !tooth ? (r <= 1.2 ? 0x1b1d24 : 0x2a2d36) : 0xf4f5f7);
                }
        }
        void DrawLoki(bool on)
        {
            if (!Cfg.On("loki", true)) return; int x = 72;
            if (!on) { Loki.Asleep(C, x, T, time); if (time - Pet < 2.5) Loki.Hearts(C, x + 3, T - 11, time - Pet); return; }
            int floor = T, y = floor - 13, bob = beat > 0.45 ? 1 : 0; Loki.Awake(C, x, floor, time, time - Pet < 2.5 || time % 9 > 6.5);
            // kulaklık, ritimle birlikte iner kalkar
            for (int i = 3; i <= 9; i++) C.Px(x + i, y + 1 + bob, 0xe05a52); C.Px(x + 2, y + 2 + bob, 0xe05a52); C.Px(x + 10, y + 2 + bob, 0xe05a52); C.Px(x + 1, y + 3 + bob, 0xe05a52); C.Px(x + 11, y + 3 + bob, 0xe05a52);
            C.Box(x - 1, y + 4 + bob, 2, 3, 0xe05a52); C.Box(x + 12, y + 4 + bob, 2, 3, 0xe05a52); C.Px(x - 1, y + 4 + bob, 0xf3a08e); C.Px(x + 12, y + 4 + bob, 0xf3a08e);
            for (int i = 0; i < 2; i++) { double q = (time * 0.4 + i * 0.5) % 1; int nx = x - 8 - i * 7 + (int)(Math.Sin(q * 6 + i) * 2), ny = floor - 5 - (int)(q * 13); int c = i == 0 ? 0xf0c75e : 0x7bd88f; C.Box(nx, ny, 2, 2, c, 1 - q); C.Box(nx + 2, ny - 4, 1, 5, c, 1 - q); C.Px(nx + 3, ny - 4, c, 1 - q); }
            if (time - Pet < 2.5) Loki.Hearts(C, x + 1, y - 2, time - Pet);
        }
        public void PetNow() { Pet = time; }
    }

    class KasetForm : LayerForm
    {
        readonly Deck deck; double quiet;
        public KasetForm(Deck d) : base(d.C, "Kaset", 66) { deck = d; }
        protected override Point Home(Rectangle wa) { return new Point(wa.Right - Width - 32, wa.Bottom - Height - 190); }
        protected override bool Wanted { get { return !Cfg.On("muzik_yokken_gizle", false) || quiet < 60; } }
        protected override void Always(double dt) { deck.Now = Media.Cur; quiet = deck.Now != null && deck.Now.Playing ? 0 : quiet + dt; }
        protected override void Draw(double dt) { deck.Level += (Media.Peak - deck.Level) * (Media.Peak > deck.Level ? 0.8 : 0.25); deck.Step(dt); deck.Render(); }
        protected override void Tap(int x, int y) { int b = deck.Hit(x, y); if (b > 0) { deck.Push(b); Media.Send(b); } else if (y < Deck.T) deck.PetNow(); else { deck.Push(2); Media.Send(2); } }
    }

    public static class App
    {
        static string Status() { Track t = Media.Cur; return t == null ? "Kaset: müzik yok" : (t.Title == "" ? "Adsız parça" : t.Title) + (t.Artist == "" ? "" : " - " + t.Artist); }
        static Icon MakeIcon()
        {
            return Shell.Pixels(new[] { "kkkkkkkkkkkkkkkk", "krrrrrrrrrrrrrrk", "krwwwwwwwwwwwwrk", "krwyyyyyyyyyywrk", "krwkkkkkkkkkkwrk", "krwkwkkkkkkwkwrk", "krwkkkkkkkkkkwrk", "krwwwwwwwwwwwwrk", "krrrkkkkkkkkrrrk", "krrkrrrrrrrrkrrk", "kkkkkkkkkkkkkkkk" },
                new Dictionary<char, int> { { 'k', 0x23262e }, { 'r', 0xd8574f }, { 'w', 0xf3ead6 }, { 'y', 0xf0a63c } });
        }
        public static void Run(string scriptPath)
        {
            Shell.Run(scriptPath, "Kaset", "Kaset", delegate { Media.Start(); return new KasetForm(new Deck()); }, MakeIcon, delegate (ContextMenuStrip m)
            {
                m.Items.Add(new ToolStripSeparator()); m.Items.Add(Shell.Item("Oynat / duraklat", delegate { Media.Send(2); })); m.Items.Add(Shell.Item("Önceki", delegate { Media.Send(1); })); m.Items.Add(Shell.Item("Sonraki", delegate { Media.Send(3); }));
                m.Items.Add(new ToolStripSeparator()); m.Items.Add(Shell.Toggle("Loki kasetin üstünde otursun", "loki", true, null)); m.Items.Add(Shell.Toggle("Müzik yokken gizlen", "muzik_yokken_gizle", false, null));
            }, Status, "Bir şarkı aç, kasette dönsün. Kasete tıklayınca durur, sağ tık menüyü açar.");
        }

        // ------------------------------------------------------------ README görselleri ve denemeler için
        public static Bitmap Picture(string title, string artist, bool playing, double pos, double len, double seconds, double level, int scale)
        {
            Deck d = new Deck(); if (title != null) { d.Now = new Track(); d.Now.Title = title; d.Now.Artist = artist; d.Now.Playing = playing; d.Now.Pos = pos; d.Now.Len = len; }
            d.Level = level; for (double t = 0; t < seconds; t += 0.066) d.Step(0.066); d.Render(); return d.C.ToBitmap(scale);
        }
        public static string TimeText(double s) { return Deck.Clock(s); }
        public static int Key(int x, int y) { return new Deck().Hit(x, y); }
        // Gerçek medya bilgisini birkaç saniye dinler.
        public static string Listen(int ms) { Media.Start(); Thread.Sleep(ms); Track t = Media.Cur; return t == null ? "oturum yok" : t.Title + " | " + t.Artist + " | caliyor=" + t.Playing + " | " + Deck.Clock(t.Now) + "/" + Deck.Clock(t.Len) + " | ses=" + Media.Peak.ToString("0.0000", CultureInfo.InvariantCulture); }
        public static string Press(int b, int ms) { Media.Send(b); Thread.Sleep(ms); Track t = Media.Cur; return t == null ? "oturum yok" : "caliyor=" + t.Playing; }
    }
}
