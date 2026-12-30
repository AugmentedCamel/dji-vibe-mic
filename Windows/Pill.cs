// The selector: one icon per number of presses, with a highlight that fills while another press still counts.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DjiMicButton
{
    internal sealed class PillState
    {
        private const int SlideMs = 150;
        private int count, from;
        private long changedAt;
        private bool chosen;

        public int Count { get { return count; } }
        public bool Visible { get { return count > 0; } }

        public void Set(int value, long now)
        {
            if (value == count && !chosen) return;
            from = count == 0 || chosen ? value : count;
            count = value;
            changedAt = now;
            chosen = false;
        }

        /// The count is final: keep it lit until Clear.
        public void Choose() { chosen = true; }

        public void Clear() { count = from = 0; chosen = false; }

        public bool Chosen { get { return chosen; } }

        public void Highlight(long now, out float centre, out float width, out float height, out float fill, out float alpha)
        {
            float u = from == count ? 1 : Math.Max(0, Math.Min(1, (now - changedAt) / (float)SlideMs));
            float travel = u * u * (3 - 2 * u), pinch = (float)Math.Pow(Math.Sin(Math.PI * u), 2);
            centre = Centre(from) + (Centre(count) - Centre(from)) * travel;
            width = 36 - 15 * pinch;
            height = 22 - 6 * pinch;
            alpha = 1 - 0.37f * pinch;
            fill = chosen ? 1 : Math.Max(0, Math.Min(1, (now - changedAt - (from == count ? 0 : SlideMs)) / (float)(Flow.GapMs - SlideMs)));
        }

        public static float Centre(int press) { return 22 + 34 * (press - 1); }
    }

    internal static class Pill
    {
        public const float Width = 146, Height = 30;
        public static readonly Glyph[] Icons = { Glyph.Mic, Glyph.Send, Glyph.Undo, Glyph.Next };

        public static void Paint(Graphics g, PointF origin, float scale, PillState state, long now)
        {
            var saved = g.Save();
            Draw.Smooth(g);
            g.TranslateTransform(origin.X, origin.Y);
            g.ScaleTransform(scale, scale);
            bool dark = Theme.Dark;
            Color ink = dark ? Color.White : Color.Black, tint = Theme.Tint;
            var shell = new RectangleF(0, 0, Width, Height);
            Draw.Fill(g, shell, Height / 2, dark ? Color.Black : Color.White);
            Draw.Edge(g, shell, Height / 2, Theme.Grey(dark ? 16 : 224), 1);
            if (state.Visible)
            {
                float x, w, h, fill, alpha;
                state.Highlight(now, out x, out w, out h, out fill, out alpha);
                var r = new RectangleF(x - w / 2, Height / 2 - h / 2, w, h);
                Draw.Fill(g, r, h / 2, Color.FromArgb((int)((dark ? 69 : 36) * alpha), tint));
                using (var filled = Filled(r, fill))
                using (var brush = new SolidBrush(Color.FromArgb((int)(255 * alpha), tint)))
                    if (fill > 0) g.FillPath(brush, filled);
                Draw.Edge(g, r, h / 2, state.Chosen ? Color.FromArgb(158, ink) : tint, 0.95f);
            }
            for (int i = 0; i < Icons.Length; i++)
            {
                bool lit = state.Visible && state.Count == i + 1;
                var color = lit ? (state.Chosen ? Theme.OnTint(tint) : ink) : Theme.Grey(dark ? 194 : 61);
                Draw.Icon(g, Icons[i], PillState.Centre(i + 1), Height / 2, 13, color);
            }
            g.Restore(saved);
        }

        /// The part of the capsule left of a slightly curved front.
        private static GraphicsPath Filled(RectangleF r, float fill)
        {
            const int Steps = 48;
            if (fill >= 1) return Draw.Round(r, r.Height / 2);
            var path = new GraphicsPath();
            float front = r.Left + r.Width * fill, bow = 3.5f * (float)Math.Sin(fill * Math.PI), radius = r.Height / 2;
            var points = new PointF[Steps * 2 + 2];
            for (int i = 0; i <= Steps; i++)
            {
                float v = i * 2f / Steps - 1, y = r.Top + radius * (1 + v), inset = radius * (1 - (float)Math.Sqrt(1 - v * v));
                float left = r.Left + inset, right = Math.Max(left, Math.Min(r.Right - inset, front - bow * v * v));
                points[i] = new PointF(left, y);
                points[points.Length - 1 - i] = new PointF(right, y);
            }
            path.AddPolygon(points);
            return path;
        }
    }

    /// Floats above other windows without taking focus or clicks.
    internal sealed class PillWindow : Form
    {
        private const float Zoom = 1.5f;
        private readonly System.Windows.Forms.Timer frames = new System.Windows.Forms.Timer { Interval = 16 };
        private readonly Func<long> clock;
        public readonly PillState State = new PillState();
        public bool Drawn { get; private set; }

        public PillWindow(Func<long> now)
        {
            clock = now;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "DJI Mic Button selector";
            Size = new Size((int)Math.Ceiling(Pill.Width * Zoom * Theme.Scale), (int)Math.Ceiling(Pill.Height * Zoom * Theme.Scale));
            frames.Tick += delegate { Render(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x20 | 0x8; // NOACTIVATE, LAYERED, TOOLWINDOW, TRANSPARENT, TOPMOST
                return p;
            }
        }

        /// Low and centred like on the Mac, but above the place where the voice typing bar opens.
        public void Present(IntPtr target)
        {
            if (frames.Enabled) { Native.RaiseWithoutFocus(Handle); return; }
            var area = Screen.FromHandle(target).WorkingArea;
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Bottom - Height - Theme.U(190));
            Render();
            Show();
            Native.RaiseWithoutFocus(Handle);
            frames.Start();
        }

        public void Dismiss()
        {
            State.Clear();
            if (!frames.Enabled) return;
            frames.Stop();
            Hide();
        }

        private void Render()
        {
            if (!State.Visible) return;
            using (var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bitmap)) Pill.Paint(g, PointF.Empty, Zoom * Theme.Scale, State, clock());
                Drawn = Native.SetLayer(Handle, bitmap, Location);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) frames.Dispose();
            base.Dispose(disposing);
        }
    }
}
