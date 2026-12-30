// The settings window and the tray panel. No Windows calls: App.cs supplies the state and carries out the changes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace DjiMicButton
{
    internal static class Art
    {
        public static readonly Image Rest = Image.FromStream(Open("Rest.png")), Down = Image.FromStream(Open("Down.png"));
        public static readonly Icon App = new Icon(Open("mic.ico"));

        private static Stream Open(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
    }

    internal class SettingsWindow : Form
    {
        public const string Version = "0.6";
        protected const int DevicePage = 0, ShortcutsPage = 1, PracticePage = 2, DiagnosticsPage = 3;
        private const int PageWidth = 480, Side = 20;

        protected bool connected, paused, sayEnter = true, autostart, capturing;
        protected Chord chord = Chord.Default;
        protected readonly List<string> activity = new List<string>();
        protected int Page { get; private set; }
        protected PracticeView Practice { get; private set; }

        private readonly Tabs tabs;
        private readonly Panel body = new Panel();
        private Card receiver;
        private Toggle listen;
        private CapsButton keys;
        private SoftButton reset;
        private ListBox log;

        public SettingsWindow()
        {
            Text = "DJI Mic Button";
            Icon = Art.App;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            tabs = new Tabs("Device", "Shortcuts", "Practice");
            tabs.Location = new Point((Theme.U(PageWidth) - tabs.Width) / 2, Theme.U(10));
            tabs.Picked += Go;
            body.Location = new Point(0, Theme.U(57));
            Controls.Add(tabs);
            Controls.Add(body);
        }

        // What App.cs does when something is changed here.
        protected virtual void OnListen(bool on) { }
        protected virtual void OnSayEnter(bool on) { }
        protected virtual void OnAutostart(bool on) { }
        protected virtual void OnTint(int index) { }
        protected virtual void OnRecord() { }
        protected virtual void OnResetKeys() { }
        protected virtual void OnLeavePage() { }
        protected virtual void OnQuit() { }
        protected virtual void OnOpenLink(string address) { }
        protected virtual void OnThemed() { }

        /// Rebuilds the page, also after a change of theme.
        public void Go(int page)
        {
            OnLeavePage();
            Page = page;
            tabs.Selected = page < DiagnosticsPage ? page : -1;
            SuspendLayout();
            var old = new Control[body.Controls.Count];
            body.Controls.CopyTo(old, 0);
            body.Controls.Clear();
            foreach (var control in old) control.Dispose();
            receiver = null; listen = null; keys = null; reset = null; log = null; Practice = null;

            BackColor = Theme.Back;
            tabs.BackColor = body.BackColor = Theme.Back;
            body.Width = Theme.U(PageWidth);
            int bottom = page == DevicePage ? BuildDevice() : page == ShortcutsPage ? BuildShortcuts()
                : page == PracticePage ? BuildPractice() : BuildDiagnostics();
            body.Height = bottom + Theme.U(20);
            ClientSize = new Size(body.Width, body.Top + body.Height);
            ResumeLayout();
            Sync();
            OnThemed();
            Invalidate(true);
        }

        /// Shows the current state on the page that is open.
        protected void Sync()
        {
            if (receiver != null) receiver.SetValue(0, connected ? "Connected" : "Plug it in by USB");
            if (listen != null) listen.Checked = !paused;
            if (keys != null)
            {
                bool changed = !capturing && chord.ToString() != Chord.Default.ToString();
                int right = body.Width - Theme.U(Side * 2 + 10);
                reset.Visible = changed;
                keys.Show(chord.ToString().Split(new[] { " + " }, StringSplitOptions.None), capturing, changed ? right - reset.Width - Theme.U(6) : right);
            }
        }

        protected void Log(string text)
        {
            activity.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + text);
            if (activity.Count > 200) activity.RemoveAt(0);
            ShowLog();
        }

        private void ShowLog()
        {
            if (log == null) return;
            log.BeginUpdate();
            log.Items.Clear();
            log.Items.AddRange(activity.ToArray());
            log.EndUpdate();
            log.TopIndex = Math.Max(0, log.Items.Count - 1);
        }

        // ---- pages ----

        private int BuildDevice()
        {
            listen = new Toggle { Checked = !paused };
            listen.CheckedChanged += delegate { if (listen != null && listen.Checked == paused) OnListen(listen.Checked); };
            var sound = new SoftButton { Text = "Sound settings" }.Fit();
            sound.Click += delegate { OnOpenLink("ms-settings:sound"); };
            receiver = NewCard();
            receiver.Add("Receiver");
            receiver.Add("Listen for the mic button", listen);
            receiver.Add("Use the DJI mic as input", sound);

            var login = new Toggle { Checked = autostart };
            login.CheckedChanged += delegate { autostart = login.Checked; OnAutostart(autostart); };
            var github = new LinkButton { Text = "GitHub", Out = true, AccessibleName = "Original project on GitHub" }.Fit2();
            github.Click += delegate { OnOpenLink("https://github.com/Misakago/dji-vibe-mic"); };
            var app = NewCard();
            app.Add("Open at login", login);
            app.SetValue(app.Add("Version"), Version);
            app.Add("Original project", github);

            int y = Place(receiver, 16);
            y = Place(app, y, 20);
            y = Footer("Closing this window keeps the button working. Quit app stops it.", y);

            var more = new LinkButton { Text = "Diagnostics\u2026" }.Fit2();
            more.Click += delegate { Go(DiagnosticsPage); };
            var quit = new SoftButton { Text = "Quit app" }.Fit();
            quit.Click += delegate { OnQuit(); };
            return Ends(more, quit, y);
        }

        private int BuildShortcuts()
        {
            keys = new CapsButton { AccessibleDescription = "Click, then press the new shortcut" };
            keys.Size = new Size(Theme.U(80), Theme.U(28));
            keys.Click += delegate { OnRecord(); };
            reset = new SoftButton { Icon = Glyph.Undo, Flat = true, AccessibleName = "Use Win + H again", Size = new Size(Theme.U(26), Theme.U(26)) };
            reset.Click += delegate { OnResetKeys(); };
            int y = Headline("Pairing button", 16);
            var actions = NewCard();
            actions.Add(Glyph.Mic, "1 press", "Dictate", null, 54, keys, reset);
            actions.Add(Glyph.Send, "2 presses", "Send", new[] { "Enter" }, 54);
            actions.Add(Glyph.Undo, "3 presses", "Undo", new[] { "Ctrl", "Z" }, 54);
            actions.Add(Glyph.Next, "4 presses", "Next box", new[] { "Tab" }, 54);
            y = Place(actions, y, 0);
            y = Footer("Leave a little over half a second between presses. Two very quick ones can change the mic's own mode.", y);

            y = Headline("While dictating", y + Theme.U(16));
            var say = new Toggle { Checked = sayEnter };
            say.CheckedChanged += delegate { sayEnter = say.Checked; OnSayEnter(sayEnter); };
            var voice = NewCard();
            voice.Add("Say \u201Cpress enter\u201D to send", say);
            y = Place(voice, y, 0);

            var swatches = new Control[Theme.Tints.Length];
            var row = new Panel { Size = new Size(Theme.U(26 * swatches.Length + 6 * (swatches.Length - 1)), Theme.U(28)), BackColor = Theme.Card, AccessibleName = "Highlight" };
            for (int i = 0; i < swatches.Length; i++)
            {
                int index = i;
                var swatch = new Swatch(Theme.Tints[i], Theme.TintNames[i]) { Location = new Point(Theme.U(32 * i), 0), BackColor = Theme.Card };
                swatch.Checked = Theme.Tints[i] == Theme.Tint;
                swatch.CheckedChanged += delegate { if (swatch.Checked) { Theme.Tint = Theme.Tints[index]; OnTint(index); body.Invalidate(true); } };
                row.Controls.Add(swatch);
            }
            var look = NewCard();
            look.Add("Highlight", row);
            return Place(look, y, 20);
        }

        private int BuildPractice()
        {
            Practice = new PracticeView { Location = new Point(Theme.U(Side), Theme.U(16)), Size = new Size(Theme.U(PageWidth - Side * 2), Theme.U(392)) };
            body.Controls.Add(Practice);
            return Footer("Practice here first. No keys are sent while this page is in front. You can also click the button beside the icons.", Practice.Bottom);
        }

        private int BuildDiagnostics()
        {
            int y = Headline("Activity", 16);
            log = new ListBox
            {
                Location = new Point(Theme.U(Side), y), Size = new Size(Theme.U(PageWidth - Side * 2), Theme.U(280)), IntegralHeight = false,
                BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Text, Font = Theme.Font(12), HorizontalScrollbar = true
            };
            body.Controls.Add(log);
            ShowLog();
            var back = new SoftButton { Text = "Back" }.Fit();
            back.Click += delegate { Go(DevicePage); };
            var copy = new SoftButton { Text = "Copy activity" }.Fit();
            copy.Click += delegate
            {
                try { Clipboard.SetText("DJI Mic Button " + Version + Environment.NewLine + string.Join(Environment.NewLine, activity.ToArray())); copy.Text = "Copied"; }
                catch (Exception) { copy.Text = "Try again"; }
            };
            return Ends(back, copy, log.Bottom);
        }

        // ---- layout ----

        private static Card NewCard() { return new Card(Theme.U(PageWidth - Side * 2)); }

        private int Place(Card card, int top, int gap = -1)
        {
            card.Location = new Point(Theme.U(Side), gap < 0 ? Theme.U(top) : top + Theme.U(gap));
            body.Controls.Add(card);
            return card.Bottom;
        }

        private int Headline(string text, int y)
        {
            if (y == 16) y = Theme.U(16);
            var label = new Label { Text = text, Font = Theme.Font(14, true), ForeColor = Theme.Text, AutoSize = true, Location = new Point(Theme.U(Side + 7), y) };
            body.Controls.Add(label);
            return y + Theme.U(28);
        }

        private int Footer(string text, int y)
        {
            int width = Theme.U(PageWidth - Side * 2 - 14);
            var label = new Label { Text = text, Font = Theme.Font(12.5), ForeColor = Theme.Dim, UseMnemonic = false, Location = new Point(Theme.U(Side + 7), y + Theme.U(8)) };
            // Measured a little narrower than it is drawn, so the last line is never cut off.
            label.Size = new Size(width, TextRenderer.MeasureText(text, label.Font, new Size(width - Theme.U(10), 9999), TextFormatFlags.WordBreak).Height + Theme.U(2));
            body.Controls.Add(label);
            return label.Bottom;
        }

        private int Ends(Control left, Control right, int y)
        {
            y += Theme.U(16);
            left.BackColor = right.BackColor = Theme.Back;
            left.Location = new Point(Theme.U(left is LinkButton ? Side + 7 : Side), y + (right.Height - left.Height) / 2);
            right.Location = new Point(Theme.U(PageWidth - Side) - right.Width, y);
            body.Controls.Add(left);
            body.Controls.Add(right);
            return y + right.Height;
        }
    }

    /// The mic, its button and the selector, driven by the same press counting as the real thing.
    internal sealed class PracticeView : Control
    {
        private const int RippleMs = 450, ShowMs = 1600, TooQuickMs = 450;
        private readonly System.Windows.Forms.Timer frames = new System.Windows.Forms.Timer { Interval = 16 };
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private readonly Flow flow = new Flow();
        private readonly PillState pill = new PillState();
        private bool down, talking;
        private long downAt, upAt = -100000, shownAt = -100000, now;
        private const string Hint = "Press once to start dictating";
        private string caption = Hint;

        public PracticeView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = "Practice button";
            AccessibleDescription = caption;
            frames.Tick += delegate { Step(clock.ElapsedMilliseconds); Invalidate(); };
        }

        public void Press(bool pressed) { Press(pressed, clock.ElapsedMilliseconds); }

        internal void Press(bool pressed, long at)
        {
            if (pressed == down) return;
            down = pressed;
            now = at;
            if (pressed) downAt = at;
            else if (at - downAt < TapDetector.LongPressMs)
            {
                bool quick = downAt - upAt < TooQuickMs;
                flow.Press(downAt, at);
                pill.Set(flow.Count, at);
                if (flow.Count == 1) talking = flow.Talking;
                Say(quick ? "Slower: quick presses can change the mic's mode"
                    : flow.Count == 1 ? (talking ? "1 press: dictate" : "1 press: stop dictating")
                    : flow.Count == 2 ? "2 presses: send" : flow.Count == 3 ? "3 presses: undo" : "4 presses: next box");
                upAt = at;
            }
            frames.Start();
            Invalidate();
        }

        internal void Step(long at)
        {
            now = at;
            int count = flow.Count;
            if (!down) flow.Resolve(at);
            if (count > 0 && flow.Count == 0)
            {
                pill.Choose();
                shownAt = at;
                if (count > 1 || !talking) Say(new[] { "Dictation stopped", "Sent", "Undone", "Moved to the next box" }[count - 1]);
                else Say("Dictating. Press once to stop, twice to send");
            }
            if (pill.Chosen && at - shownAt > ShowMs)
            {
                pill.Clear();
                if (!flow.Talking) Say(Hint);
            }
            if (!down && !pill.Visible && at - downAt > RippleMs) frames.Stop();
        }

        private void Say(string text) { caption = text; AccessibleDescription = text; }

        private RectangleF LinkButton { get { return new RectangleF((Width - Theme.U(350)) / 2f, Theme.U(262), Theme.U(34), Theme.U(56)); } }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (LinkButton.Contains(e.Location)) { Capture = true; Press(true); } }
        protected override void OnMouseUp(MouseEventArgs e) { Press(false); }
        protected override void OnMouseMove(MouseEventArgs e) { Cursor = LinkButton.Contains(e.Location) ? Cursors.Hand : Cursors.Default; }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Press(true); base.OnKeyDown(e); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Press(false); base.OnKeyUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Press(false); Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Back);
            Draw.Smooth(g);
            Draw.Fill(g, ClientRectangle, Theme.U(12), Theme.Card);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(down ? Art.Down : Art.Rest, new Rectangle((Width - Theme.U(300)) / 2, Theme.U(6), Theme.U(300), Theme.U(240)));

            var ink = Theme.Dark ? Color.White : Color.Black;
            var button = LinkButton;
            float age = (now - downAt) / (float)RippleMs;
            if (downAt > 0 && age >= 0 && age < 1)
            {
                var ring = button;
                float grow = Theme.U(11) * (1 - (1 - age) * (1 - age));
                ring.Inflate(grow, grow);
                Draw.Edge(g, ring, ring.Width / 2, Color.FromArgb((int)(150 * (1 - age)), Theme.Tint), Theme.U(2));
            }
            if (down) button.Inflate(-button.Width * 0.045f, -button.Height * 0.045f);
            bool lit = down || pill.Visible;
            Draw.Fill(g, button, button.Width / 2, lit ? Theme.Tint : Color.FromArgb(20, ink));
            if (!lit) Draw.Edge(g, button, button.Width / 2, Color.FromArgb(43, ink), Theme.U(1));
            Draw.Icon(g, Glyph.Link, button.Left + button.Width / 2, button.Top + button.Height / 2, Theme.U(18), lit ? Theme.OnTint(Theme.Tint) : Theme.Text);

            float zoom = 2 * Theme.Scale;
            Pill.Paint(g, new PointF((Width - Theme.U(350)) / 2f + Theme.U(58), Theme.U(260)), zoom, pill, now);
            Draw.Text(g, caption, Theme.Font(17), new Rectangle(0, Theme.U(336), Width, Theme.U(32)), Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues) Draw.Edge(g, ClientRectangle, Theme.U(12), Theme.Tint, Theme.U(2));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) frames.Dispose();
            base.Dispose(disposing);
        }
    }

    /// Opened from the tray icon.
    internal sealed class TrayPanel : Form
    {
        private long hiddenAt = -1000;
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        public event Action Listen, Settings, Quit;

        public TrayPanel()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            Text = "DJI Mic Button menu";
        }

        public void Fill(Chord talk, string status, bool paused)
        {
            var old = new Control[Controls.Count];
            Controls.CopyTo(old, 0);
            Controls.Clear();
            foreach (var control in old) control.Dispose();
            BackColor = Theme.Back;
            int pad = Theme.U(8), width = Theme.U(318);
            var card = new Card(width - pad * 2) { Location = new Point(pad, pad) };
            card.Add(Glyph.Mic, "1 press", "Dictate", talk.ToString().Split(new[] { " + " }, StringSplitOptions.None), 42);
            card.Add(Glyph.Send, "2 presses", "Send", new[] { "Enter" }, 42);
            card.Add(Glyph.Undo, "3 presses", "Undo", new[] { "Ctrl", "Z" }, 42);
            card.Add(Glyph.Next, "4 presses", "Next box", new[] { "Tab" }, 42);
            Controls.Add(card);

            int y = card.Bottom + Theme.U(6);
            AddButton(paused ? Glyph.Play : Glyph.Pause, paused ? "Start listening" : "Pause", pad, y, delegate { if (Listen != null) Listen(); });
            Controls.Add(new Label
            {
                Text = status, Font = Theme.Font(13), ForeColor = Theme.Dim, AutoSize = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(pad + Theme.U(36), y), Size = new Size(width - pad * 2 - Theme.U(104), Theme.U(30))
            });
            AddButton(Glyph.Gear, "Settings", width - pad - Theme.U(64), y, delegate { Hide(); if (Settings != null) Settings(); });
            AddButton(Glyph.Power, "Quit app", width - pad - Theme.U(30), y, delegate { if (Quit != null) Quit(); });
            ClientSize = new Size(width, y + Theme.U(30) + pad);
        }

        private void AddButton(Glyph icon, string name, int x, int y, EventHandler click)
        {
            var button = new SoftButton { Icon = icon, Flat = true, AccessibleName = name, BackColor = Theme.Back, Location = new Point(x, y), Size = new Size(Theme.U(30), Theme.U(30)) };
            new ToolTip().SetToolTip(button, name);
            button.Click += click;
            Controls.Add(button);
        }

        /// False if the click that would open it has just closed it.
        public bool ShowAt(Point pointer)
        {
            if (clock.ElapsedMilliseconds - hiddenAt < 300) return false;
            var area = Screen.FromPoint(pointer).WorkingArea;
            int gap = Theme.U(10);
            Location = new Point(Math.Max(area.Left + gap, Math.Min(pointer.X - Width / 2, area.Right - Width - gap)),
                pointer.Y < area.Top + area.Height / 2 ? area.Top + gap : area.Bottom - Height - gap);
            Show();
            Activate();
            return true;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (Visible) { hiddenAt = clock.ElapsedMilliseconds; Hide(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Hide();
            base.OnKeyDown(e);
        }
    }
}
