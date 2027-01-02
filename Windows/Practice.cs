// Practice for the DJI Mic Mini's pairing button on Windows, through its USB receiver. Shows one pulse for each
// complete press. It sends no keys, does not touch the volume and saves nothing.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Mic Mini Practice")]

namespace DjiMicButton
{
    internal static class Program
    {
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { Application.Run(new PracticeWindow()); }
            catch (Exception e)
            {
                // On top, because there may be no window to find it by.
                MessageBox.Show("Mic Mini Practice could not start. Press Ctrl+C to copy this message.\n\n" + e, "Mic Mini Practice",
                    MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1, (MessageBoxOptions)0x50000); // TOPMOST, SETFOREGROUND
            }
        }
    }

    internal sealed class PracticeWindow : Form
    {
        private const int PulseMs = 450;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Timer tick = new Timer { Interval = 15 };
        private readonly Interaction gesture = new Interaction();
        private readonly Shutter shutter = new Shutter();
        private readonly Label status = new Label(), count = new Label(), note = new Label();
        private readonly Light light = new Light();
        private string receivers = "";
        private long pulseAt = -PulseMs, lastAt;
        private int presses, connections;

        public PracticeWindow()
        {
            Text = "Mic Mini Practice (experimental)";
            Font = SystemFonts.MessageBoxFont;
            BackColor = SystemColors.Window;
            ForeColor = SystemColors.WindowText;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            int unit = Font.Height;
            ClientSize = new Size(unit * 26, unit * 21);
            light.SetBounds((ClientSize.Width - unit * 8) / 2, unit, unit * 8, unit * 8);
            Place(status, new Font(Font.FontFamily, Font.Size * 1.4f), unit * 10, unit * 2);
            Place(count, Font, unit * 12, unit * 2);
            Place(note, Font, unit * 15, unit * 5);
            note.Text = "This window never sends keys. The button is also a volume key, so your playback volume may change.\n\n"
                + "Test: press once, unplug the receiver, plug it back in, wait for \u201cReady\u201d, then press once more.";
            Controls.Add(light);

            gesture.SetPracticing(true, 0);
            gesture.Pulse = delegate { presses++; pulseAt = clock.ElapsedMilliseconds; };
            tick.Tick += delegate { Step(); };
        }

        private void Place(Label label, Font font, int top, int height)
        {
            label.Font = font;
            label.TextAlign = ContentAlignment.TopCenter;
            label.SetBounds(Font.Height, top, ClientSize.Width - Font.Height * 2, height);
            Controls.Add(label);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!Receiver.Listen(Handle)) note.Text = "Windows refused access to the receiver's button (error " + Marshal.GetLastWin32Error() + ").";
            CheckReceivers();
            Step();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Receiver.WM_INPUT) OnInput(m.LParam);
            else if (m.Msg == Receiver.WM_INPUT_DEVICE_CHANGE) CheckReceivers();
            base.WndProc(ref m);
        }

        private void CheckReceivers() { Connected(Receiver.Connected()); }

        private void Connected(List<long> devices)
        {
            string ids = string.Join(",", devices.ConvertAll(d => d.ToString()).ToArray());
            if (ids == receivers) return; // some other device came or went
            receivers = ids;
            // Losing the receiver never counts as letting go of the button.
            shutter.Reset();
            long now = clock.ElapsedMilliseconds;
            gesture.Reset(now, true);
            presses = 0;
            if (devices.Count > 0) connections++;
            tick.Start();
        }

        private void OnInput(IntPtr input)
        {
            IntPtr device;
            var reports = Receiver.ConsumerReports(input, out device);
            if (reports.Count == 0 || !Receiver.IsMicMini(device)) return;
            foreach (var usages in reports)
                if (usages != null) OnReport(device.ToInt64(), usages);
        }

        private void OnReport(long device, ushort[] usages)
        {
            long now = clock.ElapsedMilliseconds;
            // When the report was made, not when it is handled.
            long at = lastAt = Math.Max(lastAt, now - Receiver.MessageAge());
            bool ambiguous;
            bool? edge = shutter.Report(device, usages, out ambiguous);
            if (ambiguous) { shutter.Reset(); gesture.Reset(now, true); }
            if (edge.HasValue) gesture.Edge(edge.Value, at, now);
            tick.Start();
        }

        private void Step()
        {
            long now = clock.ElapsedMilliseconds;
            gesture.Tick(now);
            bool connected = receivers.Length > 0, ready = connected && !gesture.Blocked(now);
            status.Text = !connected ? "Plug in the Mic Mini receiver" : ready ? "Ready. Press the button once" : "Wait a moment\u2026";
            count.Text = !connected ? "" : "Presses since " + (connections > 1 ? "reconnecting" : "connecting") + ": " + presses;
            light.Show(connected, Math.Max(0, 1 - (now - pulseAt) / (float)PulseMs));
            if (!gesture.Pending && (ready || !connected) && now - pulseAt > PulseMs) tick.Stop();
        }
    }

    /// A ring that fills once for each accepted press.
    internal sealed class Light : Control
    {
        private bool on;
        private float level;

        public Light()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            AccessibleName = "Button indicator";
        }

        public void Show(bool connected, float brightness)
        {
            if (on == connected && level == brightness) return;
            on = connected;
            level = brightness;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float edge = Width / 24f;
            var ring = new RectangleF(edge, edge, Width - edge * 2, Height - edge * 2);
            using (var fill = new SolidBrush(Color.FromArgb((int)(255 * level), SystemColors.Highlight))) e.Graphics.FillEllipse(fill, ring);
            using (var pen = new Pen(on ? SystemColors.Highlight : SystemColors.GrayText, edge)) e.Graphics.DrawEllipse(pen, ring);
        }
    }
}
