// Run with "build.cmd test". Replays the shared receiver and selector cases, and checks cancellation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using DjiMicButton;

static class Tests
{
    static int n, bad;
    static void Is(bool ok, string name) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + name); } }
    static string Join(IEnumerable<int> list) { return string.Join(" ", new List<int>(list).ConvertAll(v => v.ToString()).ToArray()); }

    // ---- shared fixtures ----

    class SelectorCase
    {
        public string id, expected;
        public int? secondDownMs, holdMs;
        public bool direct, interruptBeforeRelease;
        public int[] order;
    }

    class Fixtures { public int version; public Scenario[] cases; }
    class Scenario { public string id; public Input[] events; public int[] downMs, upMs, practiceMs; }
    class Input { public int ms, delayMs; public string kind; public ushort[] usages; }

    static BeatTiming Timing(int[] order)
    {
        return new BeatTiming(Pace.Normal, order == null ? BeatTiming.Standard : Array.ConvertAll(order, v => (TapAction)v));
    }

    // Straight through the recogniser, as Tests/RemoteCoreTests/SelectorParityTests.swift does.
    static string Recognise(SelectorCase c)
    {
        var clicks = new Clicks(Timing(c.order));
        clicks.Update(true, 0, c.direct);
        clicks.Update(false, 1);
        if (c.secondDownMs.HasValue)
        {
            int down = c.secondDownMs.Value;
            if (clicks.Resolve(down) != TapAction.None) return "early";
            clicks.Update(true, down);
            if (c.interruptBeforeRelease) clicks.Interrupt(down);
            clicks.Update(false, down + (c.holdMs ?? 1));
        }
        long due = clicks.Deadline ?? 4000;
        string got = clicks.Resolve(due).ToString().ToLowerInvariant();
        return clicks.Resolve(due + 1) == TapAction.None ? got : "twice";
    }

    // The same case through everything between a receiver report and the action.
    static string Perform(SelectorCase c)
    {
        const int T = 5000; // well after the receiver was connected
        var got = new List<string>();
        var shutter = new Shutter();
        var g = new Interaction();
        g.SetTiming(Timing(c.order), 0);
        g.Reset(0, true);
        g.DirectPress = delegate { return c.direct ? "stop" : null; };
        g.Result = delegate(TapAction a, object d, bool practice) { got.Add(practice ? "practice" : a.ToString().ToLowerInvariant()); };
        int second = c.secondDownMs ?? -1, up = second + (c.holdMs ?? 1);
        for (int t = 0; t < 6000; t++)
        {
            bool ambiguous;
            if (t == 0 || t == second) g.Edge(shutter.Report(1, new ushort[] { 0xE9 }, out ambiguous).Value, T + t, T + t);
            if (t == second && c.interruptBeforeRelease) g.Cancel(T + t);
            if (t == 1 || (second >= 0 && t == up)) g.Edge(shutter.Report(1, new ushort[0], out ambiguous).Value, T + t, T + t);
            g.Tick(T + t);
        }
        return got.Count == 0 ? "none" : string.Join("+", got.ToArray());
    }

    static void Selector(string path)
    {
        var cases = new JavaScriptSerializer().Deserialize<SelectorCase[]>(File.ReadAllText(path));
        Is(cases.Length >= 15, "selector cases present");
        foreach (var c in cases)
        {
            Is(Recognise(c) == c.expected, "selector " + c.id + ": " + Recognise(c));
            Is(Perform(c) == c.expected, "selector end to end " + c.id + ": " + Perform(c));
        }
    }

    static void Receiver(string path)
    {
        var data = new JavaScriptSerializer().Deserialize<Fixtures>(File.ReadAllText(path));
        Is(data.version == 1 && data.cases.Length > 0, "receiver cases present");
        foreach (var c in data.cases)
        {
            List<int> downs = new List<int>(), ups = new List<int>(), pulses = new List<int>();
            int now = 0;
            bool acted = false;
            var g = new Interaction();
            var shutter = new Shutter();
            g.SetPracticing(true, 0);
            g.Pulse = delegate { pulses.Add(now); };
            g.Result = delegate(TapAction a, object d, bool practice) { if (!practice) acted = true; };
            foreach (var e in c.events)
            {
                now = e.ms + e.delayMs;
                if (e.kind != "report") { shutter.Reset(); g.Reset(now, true); Is(!g.Pending, c.id + ": nothing pending"); continue; }
                bool ambiguous;
                bool? edge = shutter.Report(1, e.usages, out ambiguous);
                if (!edge.HasValue) continue;
                (edge.Value ? downs : ups).Add(e.ms);
                g.Edge(edge.Value, e.ms, now);
            }
            Is(Join(downs) == Join(c.downMs) && Join(ups) == Join(c.upMs), c.id + ": edges [" + Join(downs) + "] [" + Join(ups) + "]");
            Is(Join(pulses) == Join(c.practiceMs), c.id + ": pulses [" + Join(pulses) + "]");
            Is(!acted, c.id + ": practice never acts");
        }
    }

    // ---- what the shared cases don't cover ----

    static void Gestures()
    {
        var got = new List<string>();
        var g = new Interaction();
        g.Result = delegate(TapAction a, object d, bool practice) { got.Add(a + (practice ? "?" : "") + (d == null ? "" : ":" + d)); };
        Action<int, int> run = (from, to) => { for (int t = from; t < to; t++) g.Tick(t); };
        Action<int, int> press = (at, hold) => { g.Edge(true, at, at); run(at, at + hold); g.Edge(false, at + hold, at + hold); };
        Func<string> take = () => { string r = string.Join(" ", got.ToArray()); got.Clear(); return r; };

        press(5000, 90); run(5090, 5700); press(5700, 90); run(5790, 6400); g.Edge(true, 6400, 6400); run(6400, 7250); g.Edge(false, 7250, 7250); run(7250, 12000);
        Is(take() == "Dictate", "review 1: 0/90, 700/790, then a long hold never sends");
        press(20000, 850); run(20850, 25000); Is(take() == "", "a hold alone does nothing");
        press(30000, 60); run(30060, 31200); press(31200, 60); run(31260, 31300); press(31300, 30); run(31330, 36000);
        Is(take() == "", "a third press cancels");
        press(40000, 60); run(40060, 41200); press(41200, 60); g.Cancel(41270); run(41270, 46000); Is(take() == "", "cancelled between release and action");
        object listening = null;
        g.DirectPress = delegate { return listening; };
        press(50000, 60); run(50060, 51200); listening = 7; press(51200, 60); run(51260, 56000); Is(take() == "", "a dictation that began meanwhile blocks the choice");
        press(60000, 60); run(60060, 61000); Is(take() == "Dictate:7", "one press stops the dictation");
        press(70000, 60); listening = null; run(70060, 75000); Is(take() == "", "it had ended already: nothing is toggled");
        g.SelectorVisible = delegate { return false; };
        press(80000, 60); run(80060, 81200); press(81200, 60); run(81260, 86000); Is(take() == "", "no choice without a visible selector");
        g.SelectorVisible = delegate { return true; };
        g.SetPracticing(true, 90000); press(91000, 60); run(91060, 92200); press(92200, 60); run(92260, 96000); Is(take() == "Send?", "practice only shows the choice");
        press(97000, 60); g.SetPracticing(false, 97100); run(97100, 98200); press(98200, 60); run(98260, 99500); Is(take() == "", "a press does not carry over out of Practice");
        g.Edge(true, 99990, 100500); g.Edge(false, 99991, 100500); run(100500, 104000); Is(!g.Pending && take() == "", "old reports are not trusted");
        g.SetPracticing(true, 110000); int pulses = 0; g.Pulse = delegate { pulses++; };
        g.Preview(112000); run(112000, 113200); g.Preview(113200); run(113200, 117000); Is(take() == "Send?" && pulses == 0, "preview works but is not the real button");

        foreach (Pace pace in Enum.GetValues(typeof(Pace)))
        {
            var beats = new BeatTiming(pace, null);
            bool same = true;
            for (int e = -5; e < 3000; e++)
            {
                int want = -1;
                for (int i = 0; i < 3; i++) if (e >= beats.StartOf(i) && e < beats.StartOf(i) + beats.Slot) want = i;
                same &= beats.IndexAt(e) == want;
            }
            Is(same, "beats at " + pace);
        }

        // As in the macOS tests: a press made before or at the moment Practice opens never counts.
        foreach (int offset in new[] { -2, -1, 0, 1 })
        {
            g = new Interaction(); pulses = 0; g.Pulse = delegate { pulses++; };
            g.SetPracticing(true, 7000); g.Edge(true, 7000 + offset, 7001); g.Edge(false, 7001 + offset, 7002);
            Is(pulses == (offset > 0 ? 1 : 0) && g.Pending == (offset > 0), "entering Practice, press at " + offset);
        }
        // A press or only its release that arrives after leaving Practice does nothing, and the next press still works.
        foreach (bool queued in new[] { false, true })
        {
            int began = 0; got.Clear();
            g = new Interaction(); g.Began = delegate { began++; }; g.Result = delegate(TapAction x, object d, bool p) { got.Add(x.ToString()); };
            g.SetPracticing(true, 5000);
            if (!queued) g.Edge(true, 5999, 5999);
            g.SetPracticing(false, 6000);
            if (queued) g.Edge(true, 5999, 6100);
            g.Edge(false, 6001, 6100);
            Is(began == 0 && !g.Pending && got.Count == 0, "late " + (queued ? "press" : "release") + " after leaving Practice");
            g.Edge(true, 6991, 6991); g.Edge(false, 6992, 6992);
            Is(began == 1 && g.Pending, "and the next press works");
        }

        bool ambiguous;
        var s = new Shutter();
        Is(s.Report(1, new ushort[] { 0xE9 }, out ambiguous) == true && s.Report(2, new ushort[0], out ambiguous) == null && ambiguous && s.IsDown, "another receiver cannot finish the press");
        Is(s.Report(1, new ushort[0], out ambiguous) == false && !ambiguous, "the same one can");
    }

    static int Main(string[] args)
    {
        string selector = Path.Combine(args[0], "Interaction/selector.json");
        string cases = Path.Combine(args[0], "ReceiverPractice/cases.json");
        Selector(selector);
        Receiver(cases);
        Gestures();
        Console.WriteLine((n - bad) + "/" + n + " passed");
        return bad;
    }
}
