using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace AnimaTools
{
    /// <summary>
    /// Card slot: a resting card drops lanes and PCIe speed to save power, so a look at a resting card says nothing. This gives
    /// the card a few seconds of light drawing to wake it up, and looks again and again while it draws. It isn't a stress test.
    /// </summary>
    class SlotTest : HardwareTest
    {
        /// <summary>This many looks at a card that's awake and drawing before it says anything.</summary>
        const int Enough = 6;

        public SlotTest(IWindows win, Pc pc, ToolFolder tools, string notes) : base(win, pc, tools, notes)
        {
            Key = "slot"; Name = Short = "Card slot"; Hint = "Is the card plugged in right?"; Picked = true;
            Line = "Checks that it's plugged in right"; Mine("SlotTest.cs");
            Uses = "This draws a small hidden picture with **DirectX**, which is part of Windows. No other program runs.";
            Does = "Wakes your graphics card up with a few seconds of light drawing, and looks at how many lanes it uses. Lanes are how wide the road between your card and your processor is, and more is better.";
            Feel = "You won't notice much. The card's fans may speed up for a moment.";
            SkipIf = "your PC freezes as soon as something 3D starts.";
        }

        public override int Seconds { get { return Settings.SlotSeconds; } }

        protected override string PassedMeaning()
        {
            var look = Live.Link;
            if (Live.Looks < Enough) return "Every lane is there: " + look.Words + ". The card stayed half asleep during the test, and then it uses a slower PCIe. That's normal.";
            return look.Lanes >= look.MostLanes ? "It uses every lane when it works: " + look.Words + "." + (Live.Rest != null && Live.Rest.Lanes < look.Lanes ? " It drops to " + Live.Rest.Lanes + " when it rests, and that's normal." : Live.Rest != null && Live.Rest.Awake ? " It was awake before the test too, so another program was using it." : "")
                : "It uses " + look.Words + " when it works. Many boards split the lanes when a second card or drive is plugged in, and " + look.Lanes + " is still fine for games.";
        }

        public string FewMeaning()
        {
            return "It stayed at " + Live.Link.Words + " while it was working. That can slow games down. It doesn't mean the card is bad: the slot, a riser cable, a BIOS setting or a drive that shares its lanes can all do this. Your tune-up path says what to check.";
        }

        protected override string Ready()
        {
            if (!Pc.HasNvidia) return "It needs an NVIDIA card, because that's the only kind this can ask about its lanes.";
            if (Pc.Nvidia == null) return "NVIDIA's own tool (nvidia-smi) didn't answer, so there's nothing to look at. It comes with the driver, so a fresh driver usually fixes that.";
            return LinkLook.At(Win, Pc.Nvidia) == null ? "Your card doesn't share how many lanes it uses." : null;
        }

        protected override void Run()
        {
            Pc.FewLanes = Pc.BadLink = false;
            Pc.Lanes = "";
            Live.Rest = LinkLook.At(Win, Pc.Nvidia);
            if (Live.Rest != null) Live.Say("Before: " + Live.Rest.Words + " (" + Live.Rest.State + ").");
            List<LinkLook> all = new List<LinkLook>(), working = new List<LinkLook>();
            var trouble = "";
            int seen = 0, silent = 0;
            Live.Say("Drawing a small hidden picture on " + Pc.Nvidia.Label + ".");
            var clock = Stopwatch.StartNew();
            using (var drawing = Win.Draw(Pc.Nvidia.BusNumber))
            {
                while (clock.Elapsed.TotalSeconds < Seconds)
                {
                    for (var i = 0; i < 4 && !Live.Stop; i++) Thread.Sleep(Settings.SlotPause / 4);
                    if (Live.Stop) { Live.Result = Outcome.Stopped; return; }
                    Live.Part = clock.Elapsed.TotalSeconds / Seconds;
                    trouble = drawing.Trouble;
                    if (trouble != "") break;
                    LinkLook look = null;
                    try { look = LinkLook.At(Win, Pc.Nvidia); } catch { }
                    if (look == null) { if (++silent >= 4) break; continue; }
                    silent = 0;
                    if (look.Heat >= Settings.GpuLimit) { Live.Hottest = look.Heat; Live.Result = Outcome.Hot; return; }
                    var drew = drawing.Pictures > seen;   // new pictures since the last look prove the card is really drawing
                    seen = drawing.Pictures;
                    Live.Now = Math.Max(0, look.Busy);
                    Live.Link = look;
                    all.Add(look);
                    Live.Say(look.Words + " (" + look.State + (look.Busy >= 0 ? ", " + look.Busy + "% busy" : "") + ")" + (drew ? "" : ", no new picture yet"));
                    if (drew && look.Awake) working.Add(look);
                }
            }
            Live.Looks = working.Count;
            Live.Part = 1;
            Live.States = string.Join(", ", all.Where(l => l.Power >= 0).GroupBy(l => l.Power).OrderBy(g => g.Key).Select(g => "P" + g.Key + " " + Text.Many(g.Count(), "time")));
            if (working.Count < Enough)
            {
                // A resting card can hide lanes, but it can't show lanes that aren't there. So all of them is an answer, awake or not.
                var full = all.Where(l => l.Lanes >= l.MostLanes).OrderBy(l => l.Gen).LastOrDefault();
                if (full != null && trouble == "" && silent < 4 && seen > 0)
                {
                    Live.Link = full;
                    Pc.Lanes = full.Lanes + " of " + full.MostLanes;
                    Live.Result = Outcome.Passed;
                    return;
                }
                Live.Link = null;
                Live.Result = Outcome.Unclear;
                Live.Detail = trouble != "" ? trouble : silent >= 4 ? "the card stopped answering" : seen == 0 ? "the card never started drawing" : "the card didn't wake up enough to tell";
                return;
            }
            // The best it reached counts, because lanes and speed can take a moment to come back.
            var best = Live.Link = working.OrderBy(l => l.Lanes).ThenBy(l => l.Gen).Last();
            Pc.Lanes = best.Lanes + " of " + best.MostLanes;
            Pc.FewLanes = best.Lanes <= 4 && best.Lanes < best.MostLanes;
            Pc.BadLink = best.Lanes <= 2 && best.MostLanes >= 8;
            Live.Result = Pc.FewLanes ? Outcome.FewLanes : Outcome.Passed;
        }
    }
}
