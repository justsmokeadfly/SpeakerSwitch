using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SpeakerSwitch
{
    static class Artwork
    {
        static readonly Color Ink = Color.FromArgb(21, 28, 38);
        static readonly Color Aqua = Color.FromArgb(96, 238, 210);
        static readonly Color Gold = Color.FromArgb(255, 197, 100);
        static readonly Color Muted = Color.FromArgb(176, 191, 207);
        public const int Width = 352, Height = 96;

        static GraphicsPath Box(float x, float y, float w, float h, float r)
        {
            var path = new GraphicsPath();
            float d = r * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        static void Speaker(Graphics g, Brush brush, int x, int y, int angle)
        {
            var save = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angle);
            using (var shape = Box(-3, -7, 6, 14, 2)) g.FillPath(brush, shape);
            g.Restore(save);
        }

        static void Diagram(Graphics g, bool surround)
        {
            Color accent = surround ? Gold : Aqua;
            using (var brush = new SolidBrush(accent))
            using (var pen = new Pen(Color.FromArgb(152, accent), 2))
            using (var faint = new Pen(Color.FromArgb(50, accent), 1.4f))
            {
                g.DrawEllipse(faint, 14, 14, 36, 36);
                g.FillEllipse(brush, 28, 28, 8, 8);
                if (surround)
                {
                    Speaker(g, brush, 12, 14, 45);
                    Speaker(g, brush, 52, 14, -45);
                    Speaker(g, brush, 32, 6, 90);
                    Speaker(g, brush, 10, 48, -42);
                    Speaker(g, brush, 54, 48, 42);
                    g.DrawEllipse(pen, 27, 51, 10, 10);
                }
                else
                {
                    Speaker(g, brush, 6, 32, 0);
                    Speaker(g, brush, 58, 32, 0);
                    g.DrawArc(pen, 6, 23, 18, 18, -36, 72);
                    g.DrawArc(pen, 40, 23, 18, 18, 144, 72);
                }
            }
        }

        public static Bitmap AppIcon(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size / 64f, size / 64f);
                using (var bg = Box(1, 1, 62, 62, 15))
                using (var fill = new LinearGradientBrush(new Point(0,0), new Point(64,64), Color.FromArgb(28,64,78), Ink))
                    g.FillPath(fill, bg);
                using (var teal = new SolidBrush(Aqua))
                using (var gold = new SolidBrush(Gold))
                {
                    Speaker(g, teal, 11, 32, 0);
                    Speaker(g, teal, 53, 32, 0);
                    Speaker(g, gold, 32, 11, 90);
                    Speaker(g, gold, 18, 50, -52);
                    Speaker(g, gold, 46, 50, 52);
                    g.FillEllipse(Brushes.White, 25, 25, 14, 14);
                }
            }
            return bmp;
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
        public static Icon Badge(bool surround)
        {
            // Hand-drawn digits remain readable in a 16-pixel notification area.
            string[] glyph = surround
                ? new[] { "1111100000011000", "1100000000111000", "1100000001111000", "1111000000011000",
                          "0001100000011000", "0001100000011000", "0001101100011000", "1111001101111100" }
                : new[] { "0111000000111000", "1101100001101100", "0001100001101100", "0011000001101100",
                          "0110000001101100", "1100000001101100", "1100001101101100", "1111101100111000" };
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            using (var brush = new SolidBrush(surround ? Gold : Aqua))
            using (var ink = new SolidBrush(Ink))
            using (var box = Box(0, 1, 32, 30, 7))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(brush, box);
                g.SmoothingMode = SmoothingMode.None;
                for (int y = 0; y < glyph.Length; ++y)
                    for (int x = 0; x < 14; ++x)
                        if (glyph[y][x] == '1') g.FillRectangle(ink, 2 + x * 2, 8 + y * 2, 2, 2);
                IntPtr handle = bmp.GetHicon();
                try { using (var borrowed = Icon.FromHandle(handle)) return (Icon)borrowed.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        static void Line(Graphics g, string s, RectangleF rect, Color color, float pixels, bool bold)
        {
            using (var face = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pixels, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var style = new StringFormat { LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(s, face, brush, rect, style);
        }

        public static void Paint(Graphics g, float scale, Report state, bool intro)
        {
            bool surround = state.Format.Surround;
            Color accent = surround ? Gold : Aqua;
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Ink);
            using (var back = new LinearGradientBrush(new Point(0, 0), new Point(158, 0), Color.FromArgb(30, accent), Color.FromArgb(0, accent)))
                g.FillRectangle(back, 0, 0, 155, Height);
            var save = g.Save();
            g.TranslateTransform(16, 16);
            Diagram(g, surround);
            g.Restore(save);
            using (var pen = new Pen(Color.FromArgb(62, 76, 91)))
                g.DrawLine(pen, 95, 22, 95, 74);
            string heading = intro ? Ui.Intro : surround ? Ui.Surround : state.Format.Two ? Ui.Stereo : Ui.Title;
            string detail = intro ? Ui.IntroHint : state.Name + "  ·  " + state.Format.Quality;
            Line(g, heading, new RectangleF(110, 16, 171, 37), Color.White, 20, true);
            Line(g, state.Format.Mode, new RectangleF(282, 14, 67, 39), accent, 25, true);
            Line(g, detail, new RectangleF(111, 51, 229, 25), Muted, 14, false);
        }
    }

    sealed class Overlay : Form
    {
        const int NoActivate = 0x08000000, ToolWindow = 0x80, Transparent = 0x20;
        readonly Timer timer = new Timer();
        readonly Report state;
        readonly bool intro;
        readonly float scale;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= NoActivate | ToolWindow | Transparent;
                return p;
            }
        }
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);

        public Overlay(Report state, bool intro)
        {
            this.state = state;
            this.intro = intro;
            Text = Ui.Title + " " + state.Format.Mode;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(21,28,38);
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            var area = Screen.PrimaryScreen.WorkingArea;
            int w = (int)Math.Round(Artwork.Width * scale), h = (int)Math.Round(Artwork.Height * scale);
            Bounds = new Rectangle(area.X + (area.Width - w) / 2, area.Bottom - h - (int)(28 * scale), w, h);
            int d = (int)(32 * scale);
            IntPtr mask = CreateRoundRectRgn(0, 0, w + 1, h + 1, d, d);
            try { Region = Region.FromHrgn(mask); }
            finally { DeleteObject(mask); }
            timer.Interval = intro ? 3000 : 1600;
            timer.Tick += delegate { timer.Stop(); Close(); };
            Shown += delegate { timer.Start(); };
        }
        protected override void OnPaint(PaintEventArgs e) { Artwork.Paint(e.Graphics, scale, state, intro); }
        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
