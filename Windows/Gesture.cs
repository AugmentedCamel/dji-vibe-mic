// The button's timing rules, following Sources/RemoteCore/Gestures.swift and the USB path of
// Sources/MenuApp/Interaction.swift on macOS. No Windows calls. All times are milliseconds on one monotonic clock.
using System;
using System.Collections.Generic;

namespace DjiMicButton
{
    public enum TapAction { None, Dictate, Send, Undo }

    public enum Pace { Fast, Normal, Relaxed }

    /// One schedule drives both the highlight and the recognition.
    public sealed class BeatTiming
    {
        public const int First = 550, Gap = 150;
        public static readonly TapAction[] Standard = { TapAction.Dictate, TapAction.Send, TapAction.Undo };
        public readonly int Slot, Quiet;
        public readonly TapAction[] Order;

        public BeatTiming(Pace pace, TapAction[] order)
        {
            Slot = pace == Pace.Fast ? 400 : pace == Pace.Normal ? 500 : 650;
            Quiet = (pace == Pace.Fast ? 770 : pace == Pace.Normal ? 880 : 1100) + Clicks.ReportMs;
            Order = IsOrder(order) ? (TapAction[])order.Clone() : Standard;
        }

        public int Duration { get { return First + 3 * Slot + 2 * Gap; } }
        public int StartOf(int index) { return First + index * (Slot + Gap); }

        /// The lit position, or -1 before, between and after the beats.
        public int IndexAt(long elapsed)
        {
            // No loop on purpose: .NET 8 was seen to optimise one into wrong beats after a while.
            if (elapsed < First || elapsed >= Duration) return -1;
            long into = elapsed - First;
            return into % (Slot + Gap) < Slot ? (int)(into / (Slot + Gap)) : -1;
        }

        public TapAction ActionAt(long elapsed) { int i = IndexAt(elapsed); return i < 0 ? TapAction.None : Order[i]; }

        /// Each action exactly once.
        public static bool IsOrder(TapAction[] order)
        {
            return order != null && order.Length == 3 && Array.IndexOf(order, TapAction.Dictate) >= 0
                && Array.IndexOf(order, TapAction.Send) >= 0 && Array.IndexOf(order, TapAction.Undo) >= 0;
        }
    }

    /// The first press opens the selector and the second confirms the lit action. A direct press can only mean Dictate.
    /// Anything ambiguous (bounce, a hold, a third press, a press outside a beat) cancels the whole gesture.
    public sealed class Clicks
    {
        public const int ReportMs = 110, HoldLimit = 700;
        public readonly BeatTiming Timing;
        private long lastTime, blockedUntil = -1;

        public Clicks(BeatTiming timing) { Timing = timing; }

        public long? Start { get; private set; }
        public long? Deadline { get; private set; }
        public bool Direct { get; private set; }
        public bool IsDown { get; private set; }
        public TapAction Selection { get; private set; }

        public bool IsBlocked(long now) { return now <= blockedUntil; }

        private void Clear()
        {
            Start = Deadline = null;
            Direct = IsDown = false;
            Selection = TapAction.None;
        }

        public void Interrupt(long now)
        {
            Clear();
            lastTime = Math.Max(lastTime, now);
            blockedUntil = Math.Max(blockedUntil, lastTime + Timing.Quiet);
        }

        public void Update(bool pressed, long now, bool direct = false)
        {
            if (now < lastTime) { Interrupt(lastTime); return; }
            lastTime = now;
            if (IsBlocked(now)) { if (pressed) Interrupt(now); return; }
            if (pressed == IsDown) return;
            if (pressed)
            {
                if (Start.HasValue)
                {
                    var action = Timing.ActionAt(now - Start.Value);
                    if (Selection != TapAction.None || action == TapAction.None) { Interrupt(now); return; }
                    Selection = action;
                }
                else
                {
                    Start = now;
                    Direct = direct;
                    if (direct) Selection = TapAction.Dictate;
                }
                IsDown = true;
                Deadline = now + HoldLimit;
            }
            else
            {
                if (!Start.HasValue || !Deadline.HasValue || now >= Deadline.Value) { Interrupt(now); return; }
                IsDown = false;
                // A short wait after the choice, to reject bounce or a third press.
                Deadline = Selection == TapAction.None ? Start.Value + Timing.Duration : now + ReportMs;
            }
        }

        public TapAction Resolve(long now)
        {
            if (!Deadline.HasValue || now < Deadline.Value) return TapAction.None;
            if (now < lastTime || IsDown || now - Deadline.Value > 150) { Interrupt(now); return TapAction.None; }
            lastTime = now;
            var result = Selection;
            if (Direct) blockedUntil = Start.Value + BeatTiming.First - 1;
            Clear();
            if (result != TapAction.None) blockedUntil = Math.Max(blockedUntil, now + ReportMs);
            return result;
        }
    }

    /// Turns complete reports into press and release edges. The button is down while either volume usage is present.
    public sealed class Shutter
    {
        public const int Vendor = 0x2CA3, MicMini = 0x4011;
        public const ushort VolumeUp = 0xE9, VolumeDown = 0xEA;
        private long device;

        public bool IsDown { get; private set; }

        /// True for a press, false for a release, null if nothing changed. A second receiver that joins in
        /// while the button is down is ambiguous: its reports never complete the first one's press.
        public bool? Report(long source, ushort[] usages, out bool ambiguous)
        {
            bool down = Array.IndexOf(usages, VolumeUp) >= 0 || Array.IndexOf(usages, VolumeDown) >= 0;
            ambiguous = IsDown && source != device;
            if (ambiguous || down == IsDown) return null;
            IsDown = down;
            device = source;
            return down;
        }

        /// Losing the receiver never counts as letting go.
        public void Reset() { IsDown = false; }
    }

    /// What the selector should show. Null when there is nothing to show.
    public sealed class Beat
    {
        public long Start;
        public BeatTiming Timing;
        public bool Armed;
        public TapAction Selection;

        /// The lit position: the confirmed one, or the one a press would choose now.
        public int IndexAt(long now)
        {
            if (Selection != TapAction.None) return Array.IndexOf(Timing.Order, Selection);
            return Armed ? Timing.IndexAt(now - Start) : -1;
        }
    }

    /// Joins the recogniser to a receiver, the clock and the rules for cancelling. One confirmed gesture gives at most
    /// one Result, and only if nothing changed in between.
    public sealed class Interaction
    {
        public const int StaleMs = 170; // reports that waited longer than this are not trusted
        private const int QueueMs = 18; // lets a report stamped just before a deadline be handled first

        private Clicks clicks;
        private long interruptedUntil, modeChangedAt = -1, practiceStartedAt = -1;
        private bool practicing, preview;
        private object direct;

        /// Not null while one press has a meaning of its own: a dictation to stop, or Dictation Only.
        public Func<object> DirectPress = delegate { return null; };
        public Func<bool> SelectorVisible = delegate { return true; };
        /// The first press of a gesture went down, outside Practice.
        public Action Began = delegate { };
        /// A complete physical press while practicing.
        public Action Pulse = delegate { };
        /// The action, what DirectPress gave, and whether it is only practice.
        public Action<TapAction, object, bool> Result = delegate { };

        public Interaction() { clicks = new Clicks(new BeatTiming(Pace.Normal, BeatTiming.Standard)); }

        public Beat Beat { get; private set; }
        public bool Pending { get { return clicks.Deadline.HasValue; } }
        public bool Practicing { get { return practicing; } }
        public BeatTiming Timing { get { return clicks.Timing; } }

        /// A press now would be ignored: the receiver just changed, or the last gesture was unclear.
        public bool Blocked(long now) { return now <= interruptedUntil || clicks.IsBlocked(now); }

        /// Entering or leaving Practice drops whatever was under way.
        public void SetPracticing(bool on, long now)
        {
            if (on == practicing) return;
            practicing = on;
            if (on) practiceStartedAt = now; else modeChangedAt = now;
            Reset(now, false);
        }

        public void SetTiming(BeatTiming timing, long now)
        {
            Reset(now, false);
            clicks = new Clicks(timing);
        }

        /// A new, lost or woken receiver has to stay quiet for a moment, so an old press cannot act.
        public void Reset(long now, bool changedDevice)
        {
            if (changedDevice || Pending || clicks.IsBlocked(now)) Quarantine(now);
            interruptedUntil = Math.Max(interruptedUntil, now);
            clicks = new Clicks(clicks.Timing);
            Forget();
        }

        public void Cancel(long now)
        {
            if (Pending) { Quarantine(now); clicks.Interrupt(now); }
            Forget();
        }

        private void Quarantine(long now) { interruptedUntil = Math.Max(interruptedUntil, now + clicks.Timing.Quiet); }

        private void Forget() { direct = null; Beat = null; preview = false; }

        /// A physical edge: when it happened, and the time now.
        public void Edge(bool pressed, long at, long now)
        {
            if (preview && Pending) return;
            preview = false;
            if (at <= interruptedUntil || at <= modeChangedAt || at <= practiceStartedAt)
            {
                if (Pending) Cancel(now); else if (pressed) Quarantine(at);
                return;
            }
            if (Math.Abs(now - at) >= StaleMs) { Reset(now, true); return; }
            Timed(pressed, at, now);
        }

        /// A click on the on-screen button. It never counts as the real one and never sends keys.
        public void Preview(long now)
        {
            if (Pending && !preview) return;
            preview = true;
            Timed(true, now, now);
            Timed(false, now, now);
        }

        private void Timed(bool pressed, long at, long now)
        {
            bool first = !clicks.Deadline.HasValue;
            if (pressed && clicks.Start.HasValue && (!CanConfirm()
                || clicks.Timing.ActionAt(at - clicks.Start.Value) != clicks.Timing.ActionAt(now - clicks.Start.Value))) { Cancel(now); return; }
            if (first) direct = pressed && !clicks.IsBlocked(at) ? DirectPress() : null;
            bool wasDown = clicks.IsDown, wasPreview = preview;
            clicks.Update(pressed, at, direct != null);
            if (practicing && !preview && wasDown && !pressed && clicks.Start.HasValue) Pulse();
            if (!clicks.Start.HasValue) { Forget(); preview = wasPreview && Pending; return; }
            if (first && clicks.IsDown && !practicing && !preview) Began();
            Beat = clicks.Direct ? null : new Beat
            {
                Start = clicks.Start.Value, Timing = clicks.Timing,
                Armed = clicks.Selection != TapAction.None || !clicks.IsDown, Selection = clicks.Selection
            };
        }

        // A recording may have been started from the keyboard since the selector opened.
        private bool CanConfirm() { return direct == null && SelectorVisible() && DirectPress() == null; }

        /// Call often while Pending.
        public void Tick(long now)
        {
            if (!Pending || now < clicks.Deadline.Value + QueueMs) return;
            var action = clicks.Resolve(now);
            if (action == TapAction.None) { Cancel(now); return; }
            if (!(direct == null ? SelectorVisible() : action == TapAction.Dictate) || !Equals(DirectPress(), direct)) { Cancel(now); return; }
            object what = direct;
            bool only = practicing || preview;
            Forget();
            Result(action, what, only);
        }
    }
}
