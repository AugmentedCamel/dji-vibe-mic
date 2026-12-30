// Look and controls. Sizes and colours follow the macOS app; icons are drawn here.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DjiMicButton
{
    internal enum Glyph { Mic, Send, Undo, Next, Link, Gear, Power, Play, Pause, Check, ArrowOut, Stop }

    internal static class Theme
    {
        public static bool Dark;
        public static float Scale = 1;
        public static Color Tint = Color.FromArgb(0x0A, 0x84, 0xFF);
        public static readonly Color[] Tints =
        {
            Color.FromArgb(0x00, 0xF9, 0x00), Color.FromArgb(0x00, 0xC7, 0xBE), Color.FromArgb(0x0A, 0x84, 0xFF),
            Color.FromArgb(0xBF, 0x5A, 0xF2), Color.FromArgb(0xFF, 0x37, 0x5F), Color.FromArgb(0xFF, 0x9F, 0x0A)
        };
        public static readonly string[] TintNames = { "Green", "Mint", "Blue", "Purple", "Pink", "Orange" };

        private static readonly string Family = Pick("Segoe UI Variable Text", "Segoe UI", "Selawik");
        private static readonly string Strong = Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold", "Selawik Semibold");
        private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static Color Back { get { return Grey(Dark ? 30 : 255); } }
        public static Color Card { get { return Grey(Dark ? 36 : 247); } }
        public static Color Line { get { return Grey(Dark ? 57 : 224); } }
        public static Color Text { get { return Grey(Dark ? 224 : 38); } }
        public static Color Dim { get { return Grey(Dark ? 158 : 118); } }
        public static Color Fill { get { return Grey(Dark ? 51 : 229); } }
        public static Color FillHover { get { return Grey(Dark ? 62 : 218); } }
        public static Color TabBar { get { return Grey(Dark ? 58 : 218); } }
        public static Color TabOn { get { return Grey(Dark ? 82 : 232); } }
        public static Color TabEdge { get { return Grey(Dark ? 98 : 200); } }
        public static Color Cap { get { return Grey(Dark ? 45 : 237); } }
        public static Color CapEdge { get { return Grey(Dark ? 58 : 226); } }

        public static Color Grey(int v) { return Color.FromArgb(v, v, v); }
        public static int U(double v) { return (int)Math.Round(v * Scale); }

        public static Color OnTint(Color c)
        {
            return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B) > 0.30 ? Color.Black : Color.White;
        }

        private static double Linear(int v)
        {
            double c = v / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        public static Font Font(double size, bool strong = false)
        {
            string key = size + "|" + strong + "|" + Scale;
            Font font;
            if (!fonts.TryGetValue(key, out font))
                fonts[key] = font = new Font(strong ? Strong : Family, (float)(size * Scale), FontStyle.Regular, GraphicsUnit.Pixel);
            return font;
        }

        private static string Pick(params string[] names)
        {
            using (var all = new InstalledFontCollection())
                foreach (var name in names)
                    foreach (var family in all.Families)
                        if (family.Name == name) return name;
            return SystemFonts.MessageBoxFont.FontFamily.Name;
        }

        public static bool WindowsIsDark(string value)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return key != null && key.GetValue(value) is int && (int)key.GetValue(value) == 0;
            }
            catch (Exception) { return false; }
        }
    }

    internal static class Draw
    {
        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.1f) { path.AddRectangle(r); return path; }
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Fill(Graphics g, RectangleF r, float radius, Color color)
        {
            using (var path = Round(r, radius)) using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
        }

        /// Stroke kept inside the shape.
        public static void Edge(Graphics g, RectangleF r, float radius, Color color, float width)
        {
            r.Inflate(-width / 2, -width / 2);
            using (var path = Round(r, radius - width / 2)) using (var pen = new Pen(color, width)) g.DrawPath(pen, path);
        }

        public static void Text(Graphics g, string text, Font font, Rectangle r, Color color, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, text, font, r, color, flags | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        public static Size Measure(string text, Font font)
        {
            return TextRenderer.MeasureText(text, font, new Size(9999, 9999), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        /// Icons live on a 16 by 16 grid centred on the given point.
        public static void Icon(Graphics g, Glyph glyph, float cx, float cy, float size, Color color)
        {
            var state = g.Save();
            Smooth(g);
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(size / 16f, size / 16f);
            using (var brush = new SolidBrush(color))
            using (var pen = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var path = new GraphicsPath())
                switch (glyph)
                {
                    case Glyph.Mic:
                        Fill(g, new RectangleF(-2.7f, -7.6f, 5.4f, 9.8f), 2.7f, color);
                        pen.Width = 1.5f;
                        path.AddLine(-5, -1.4f, -5, -0.4f);
                        path.AddArc(-5, -5.4f, 10, 10, 180, -180);
                        path.AddLine(5, -0.4f, 5, -1.4f);
                        g.DrawPath(pen, path);
                        g.DrawLine(pen, 0, 4.8f, 0, 7);
                        g.DrawLine(pen, -2.8f, 7.1f, 2.8f, 7.1f);
                        break;
                    case Glyph.Send:
                        pen.Width = 0.9f;
                        path.AddPolygon(new[] { new PointF(7, -7), new PointF(-7.1f, -0.6f), new PointF(-1.9f, 1.3f) });
                        path.CloseFigure();
                        path.AddPolygon(new[] { new PointF(7, -7), new PointF(-0.7f, 2.4f), new PointF(1.4f, 7.2f) });
                        path.CloseFigure();
                        g.FillPath(brush, path);
                        g.DrawPath(pen, path);
                        break;
                    case Glyph.Undo:
                        path.AddLine(-6.2f, -2.4f, 2.4f, -2.4f);
                        path.AddArc(-1.7f, -2.4f, 8.2f, 8.2f, 270, 180);
                        path.AddLine(2.4f, 5.8f, -0.6f, 5.8f);
                        g.DrawPath(pen, path);
                        g.DrawLines(pen, new[] { new PointF(-2.7f, -6), new PointF(-6.3f, -2.4f), new PointF(-2.7f, 1.2f) });
                        break;
                    case Glyph.Next: // the arrow and bar printed on Tab keys
                        g.DrawLine(pen, -6.6f, 0, 3.2f, 0);
                        g.DrawLines(pen, new[] { new PointF(-0.5f, -4), new PointF(3.5f, 0), new PointF(-0.5f, 4) });
                        g.DrawLine(pen, 6.5f, -4.4f, 6.5f, 4.4f);
                        break;
                    case Glyph.Link:
                        pen.Width = 1.5f;
                        g.RotateTransform(45); // two open links hooked into each other
                        path.AddLine(-2.7f, -1.9f, -2.7f, -4.4f);
                        path.AddArc(-2.7f, -7.1f, 5.4f, 5.4f, 180, 180);
                        path.AddLine(2.7f, -4.4f, 2.7f, -1.4f);
                        path.AddArc(-2.7f, -4.1f, 5.4f, 5.4f, 0, 75);
                        path.StartFigure();
                        path.AddLine(2.7f, 1.9f, 2.7f, 4.4f);
                        path.AddArc(-2.7f, 1.7f, 5.4f, 5.4f, 0, 180);
                        path.AddLine(-2.7f, 4.4f, -2.7f, 1.4f);
                        path.AddArc(-2.7f, -1.3f, 5.4f, 5.4f, 180, 75);
                        g.DrawPath(pen, path);
                        break;
                    case Glyph.Gear:
                        pen.Width = 1.3f;
                        var teeth = new List<PointF>();
                        for (int i = 0; i < 32; i++)
                        {
                            double a = (i - 0.5) * Math.PI / 16;
                            double radius = i % 4 < 2 ? 7.2 : 5.5;
                            teeth.Add(new PointF((float)(radius * Math.Cos(a)), (float)(radius * Math.Sin(a))));
                        }
                        g.DrawPolygon(pen, teeth.ToArray());
                        g.DrawEllipse(pen, -2.3f, -2.3f, 4.6f, 4.6f);
                        break;
                    case Glyph.Power:
                        pen.Width = 1.4f;
                        g.DrawArc(pen, -6, -5.4f, 12, 12, -58, 296);
                        g.DrawLine(pen, 0, -7, 0, -0.6f);
                        break;
                    case Glyph.Play:
                        pen.Width = 1;
                        path.AddPolygon(new[] { new PointF(-4, -5.4f), new PointF(5.6f, 0), new PointF(-4, 5.4f) });
                        g.FillPath(brush, path);
                        g.DrawPath(pen, path);
                        break;
                    case Glyph.Pause:
                        Fill(g, new RectangleF(-4.8f, -5.6f, 3.4f, 11.2f), 1, color);
                        Fill(g, new RectangleF(1.4f, -5.6f, 3.4f, 11.2f), 1, color);
                        break;
                    case Glyph.Stop:
                        Fill(g, new RectangleF(-5, -5, 10, 10), 1.5f, color);
                        break;
                    case Glyph.Check:
                        pen.Width = 2;
                        g.DrawLines(pen, new[] { new PointF(-4.4f, 0.4f), new PointF(-1.3f, 3.8f), new PointF(4.6f, -4) });
                        break;
                    case Glyph.ArrowOut:
                        g.DrawLine(pen, -4, 4, 4, -4);
                        g.DrawLines(pen, new[] { new PointF(-2.4f, -4), new PointF(4, -4), new PointF(4, 2.4f) });
                        break;
                }
            g.Restore(state);
        }

        public static int CapsWidth(string[] caps)
        {
            int width = 0;
            foreach (var cap in caps) width += CapWidth(cap) + Theme.U(3);
            return width - Theme.U(3);
        }

        private static int CapWidth(string cap) { return Math.Max(Theme.U(23), Measure(cap, Theme.Font(12.5)).Width + Theme.U(12)); }

        public static void Caps(Graphics g, string[] caps, int right, int cy)
        {
            Smooth(g);
            int x = right - CapsWidth(caps), h = Theme.U(22);
            foreach (var cap in caps)
            {
                var r = new Rectangle(x, cy - h / 2, CapWidth(cap), h);
                Fill(g, r, Theme.U(6), Theme.Cap);
                Edge(g, r, Theme.U(6), Theme.CapEdge, Math.Max(1, Theme.Scale * 0.8f));
                Text(g, cap, Theme.Font(12.5), r, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                x += r.Width + Theme.U(3);
            }
        }
    }

    /// A button that paints itself. Real buttons underneath keep keyboard use and screen readers working.
    internal class SoftButton : Button
    {
        protected bool Hover;
        public Glyph? Icon;
        public bool Flat; // no background until the pointer is over it

        public SoftButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = Theme.Font(13);
        }

        public SoftButton Fit()
        {
            Size = new Size(Draw.Measure(Text, Font).Width + Theme.U(24), Theme.U(26));
            return this;
        }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Draw.Smooth(g);
            if (!Flat || Hover) Draw.Fill(g, ClientRectangle, Theme.U(7), Hover ? Theme.FillHover : Theme.Fill);
            if (Icon.HasValue) Draw.Icon(g, Icon.Value, Width / 2f, Height / 2f, Theme.U(15), Theme.Text);
            else Draw.Text(g, Text, Font, ClientRectangle, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            FocusRing(g, ClientRectangle, Theme.U(7));
        }

        protected void FocusRing(Graphics g, Rectangle r, float radius)
        {
            if (Focused && ShowFocusCues) Draw.Edge(g, r, radius, Theme.Tint, Theme.U(2));
        }
    }

    internal sealed class LinkButton : SoftButton
    {
        public bool Out;

        public LinkButton Fit2()
        {
            Size = new Size(Draw.Measure(Text, Font).Width + Theme.U(Out ? 16 : 2), Theme.U(22));
            Cursor = Cursors.Hand;
            return this;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            var color = Hover ? Theme.Text : Theme.Dim;
            Draw.Text(g, Text, Font, ClientRectangle, color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            if (Out) Draw.Icon(g, Glyph.ArrowOut, Width - Theme.U(7), Height / 2f + Theme.U(1), Theme.U(9), color);
            FocusRing(g, ClientRectangle, Theme.U(4));
        }
    }

    /// The editable shortcut on the right of a row.
    internal sealed class CapsButton : SoftButton
    {
        private string[] caps = new string[0];
        private bool recording;

        public void Show(string[] value, bool isRecording, int right)
        {
            caps = value;
            recording = isRecording;
            Text = string.Join(" ", caps); // read out by screen readers
            int width = recording ? Draw.Measure(Prompt, Font).Width + Theme.U(20) : Draw.CapsWidth(caps);
            SetBounds(right - width, Top, width, Theme.U(28));
            Cursor = Cursors.Hand;
            Invalidate();
        }

        private const string Prompt = "Press shortcut\u2026";

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Draw.Smooth(g);
            if (recording)
            {
                Draw.Fill(g, ClientRectangle, Height / 2f, Color.FromArgb(Theme.Dark ? 50 : 28, Theme.Tint));
                Draw.Text(g, Prompt, Font, ClientRectangle, Theme.Dark ? ControlPaint.Light(Theme.Tint, 0.2f) : ControlPaint.Dark(Theme.Tint, 0.05f),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else Draw.Caps(g, caps, Width, Height / 2);
            FocusRing(g, ClientRectangle, Theme.U(7));
        }
    }

    internal sealed class Toggle : CheckBox
    {
        public Toggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            AutoSize = false;
            Size = new Size(Theme.U(36), Theme.U(20));
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Draw.Smooth(g);
            var track = new RectangleF(0, Theme.U(2), Width, Height - Theme.U(4));
            Draw.Fill(g, track, track.Height / 2, Checked ? Theme.Tint : Theme.Grey(Theme.Dark ? 70 : 213));
            float w = Theme.U(20), pad = Math.Max(1, Theme.U(1.5));
            var knob = new RectangleF(Checked ? Width - w - pad : pad, track.Top + pad, w, track.Height - pad * 2);
            Draw.Fill(g, knob, knob.Height / 2, Color.White);
            if (Focused && ShowFocusCues) Draw.Edge(g, ClientRectangle, Height / 2f, Theme.Text, Theme.U(1.5));
        }
    }

    internal sealed class Swatch : RadioButton
    {
        private readonly Color color;

        public Swatch(Color value, string name)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            color = value;
            AccessibleName = name;
            Size = new Size(Theme.U(26), Theme.U(28));
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Draw.Smooth(g);
            float d = Theme.U(20);
            var r = new RectangleF((Width - d) / 2, (Height - d) / 2, d, d);
            Draw.Fill(g, r, d / 2, color);
            if (Checked) Draw.Icon(g, Glyph.Check, Width / 2f, Height / 2f, Theme.U(13), Theme.OnTint(color));
            if (Focused && ShowFocusCues) Draw.Edge(g, ClientRectangle, Theme.U(6), Theme.Text, Theme.U(1.5));
        }
    }

    internal sealed class Tabs : Control
    {
        private readonly string[] names;
        private int selected;
        public event Action<int> Picked;

        public Tabs(params string[] items)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            names = items;
            TabStop = true;
            AccessibleRole = AccessibleRole.PageTabList;
            Size = new Size(Theme.U(100 * items.Length + 6), Theme.U(37));
        }

        /// -1 leaves no tab lit.
        public int Selected
        {
            get { return selected; }
            set { selected = value; AccessibleName = value < 0 ? "" : names[value]; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (Picked != null) Picked(Math.Max(0, Math.Min(names.Length - 1, e.X * names.Length / Width)));
        }

        protected override bool IsInputKey(Keys key) { return key == Keys.Left || key == Keys.Right || base.IsInputKey(key); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int next = selected + (e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0);
            if (next != selected && next >= 0 && next < names.Length && Picked != null) Picked(next);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Draw.Smooth(g);
            Draw.Fill(g, ClientRectangle, Height / 2f, Theme.TabBar);
            int pad = Theme.U(3), cell = (Width - pad * 2) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var r = new Rectangle(pad + i * cell, pad, cell, Height - pad * 2);
                if (i == selected)
                {
                    Draw.Fill(g, r, r.Height / 2f, Theme.TabOn);
                    Draw.Edge(g, r, r.Height / 2f, Theme.TabEdge, Math.Max(1, Theme.Scale));
                }
                Draw.Text(g, names[i], Theme.Font(14), r, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    /// A rounded card of rows separated by hairlines, with labels on the left and controls on the right.
    internal sealed class Card : Panel
    {
        private sealed class Row { public string Label, Note, Value; public Glyph? Icon; public string[] Caps; public int Top, Height; }
        private readonly List<Row> rows = new List<Row>();

        public Card(int width)
        {
            DoubleBuffered = true;
            BackColor = Theme.Card; // children read this
            Width = width;
            Height = 0;
        }

        public int Add(string label, params Control[] right) { return Add(null, null, label, null, 40, right); }

        public int Add(Glyph? icon, string note, string label, string[] caps, int height, params Control[] right)
        {
            var row = new Row { Icon = icon, Note = note, Label = label, Caps = caps, Top = Height, Height = Theme.U(height) };
            int x = Width - Theme.U(10);
            for (int i = right.Length - 1; i >= 0; i--)
            {
                var c = right[i];
                x -= c.Width;
                c.Location = new Point(x, row.Top + (row.Height - c.Height) / 2);
                x -= Theme.U(9);
                c.BackColor = Theme.Card;
                if (string.IsNullOrEmpty(c.AccessibleName) && c is Toggle) c.AccessibleName = label;
                Controls.Add(c);
            }
            rows.Add(row);
            Height += row.Height;
            return rows.Count - 1;
        }

        public void SetValue(int row, string value) { rows[row].Value = value; Invalidate(); }

        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Theme.Back); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Draw.Smooth(g);
            Draw.Fill(g, ClientRectangle, Theme.U(12), Theme.Card);
            int pad = Theme.U(10);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (i > 0)
                    using (var brush = new SolidBrush(Theme.Line))
                        g.FillRectangle(brush, pad, row.Top, Width - pad * 2, Math.Max(1, Theme.U(1)));
                int x = pad;
                var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
                if (row.Icon.HasValue)
                {
                    Draw.Icon(g, row.Icon.Value, x + Theme.U(11), row.Top + row.Height / 2f, Theme.U(15), Theme.Text);
                    x += Theme.U(31);
                }
                if (row.Note != null)
                {
                    Draw.Text(g, row.Note, Theme.Font(14), new Rectangle(x, row.Top, Width, row.Height), Theme.Dim, flags);
                    x += Theme.U(72);
                }
                Draw.Text(g, row.Label, Theme.Font(14, row.Icon.HasValue), new Rectangle(x, row.Top, Width, row.Height), Theme.Text, flags);
                if (row.Caps != null) Draw.Caps(g, row.Caps, Width - pad, row.Top + row.Height / 2);
                if (row.Value != null)
                    Draw.Text(g, row.Value, Theme.Font(14), new Rectangle(0, row.Top, Width - pad, row.Height), Theme.Dim,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }
}
