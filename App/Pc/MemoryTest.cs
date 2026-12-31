using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace AnimaTools
{
    /// <summary>
    /// Memory: fills most of your free RAM with random numbers, then works out the same numbers again and compares.
    /// It's all right here, no other program is used. The memory is asked for once, straight from Windows, and used again
    /// and again. So it never uses more than it says, and it gives everything back at the end.
    /// </summary>
    class RamTest : HardwareTest
    {
        const int Block = 32 * 1024 * 1024;
        const double Spare = 3 * Text.GB;      // always left for Windows and everything else
        const double Tight = 1.5 * Text.GB;    // if another program takes so much that only this is left, the test stops

        /// <summary>Only the automatic checks use this, to break a bit on purpose.</summary>
        public Action<IntPtr> Spoil = null;

        public RamTest(IWindows win, Pc pc, ToolFolder tools, string notes) : base(win, pc, tools, notes)
        {
            Key = "ram"; Name = "Memory (RAM)"; Short = "Memory"; Hint = "PC may feel slow"; Picked = true;
            Line = "Fills your free RAM and checks it"; Mine("MemoryTest.cs");
            More = "**I made this one.** It borrows about three quarters of the RAM that's free, always leaves at least 3 GB alone, and gives it all back at the end. It's a quick look, so it can miss a small problem. It doesn't replace a full test like **MemTest86**, which runs for hours before Windows starts.";
            Uses = "This app does it by itself. No other program is started.";
            Does = "Fills most of your free memory with random data and checks that it comes back exactly the same. Bad memory causes random crashes and blue screens that look like the game's fault.";
            Feel = "Your PC may feel slow while it runs.";
            SkipIf = "you have something open that you can't save.";
        }

        public override int Seconds { get { return Settings.RamSeconds * Times; } }

        protected override string PassedMeaning()
        {
            var share = Pc.Ram > 0 ? Live.Held / (Pc.Ram * Text.GB) : 1;
            return "No mistakes. It tested " + Text.Size(Live.Held) + (Pc.Ram > 0 ? " of your " + Text.Size(Pc.Ram * Text.GB) : " of your memory") + ", over and over."
                + (share < 0.5 ? " The rest was in use, so it couldn't look there. Close your big programs and run it again to test more." : Live.Long ? " Even a longer look can miss a small problem." : " It's a quick look, so it can miss a small problem.");
        }

        protected override string Ready()
        {
            var left = Win.MemoryLeft();
            Pc.RamFree = left.Free;
            return Math.Min(left.Free, left.Promise) < Spare + Text.GB ? "Not enough memory is free. Close some programs, then run this again." : null;
        }

        protected override void Run()
        {
            var left = Win.MemoryLeft();
            var use = Math.Min(left.Free * Settings.RamShare, Math.Min(left.Free, left.Promise) - Spare);
            var blocks = new List<IntPtr>();
            var workers = new List<Thread>();
            Live.Say(Text.Size(left.Free) + " of your memory is free right now.");
            try
            {
                while ((blocks.Count + 1.0) * Block <= use && !Live.Stop)
                {
                    try { blocks.Add(Marshal.AllocHGlobal(Block)); } catch (OutOfMemoryException) { break; }
                }
                if (Live.Stop) { Live.Result = Outcome.Stopped; return; }
                if (blocks.Count == 0) { Live.Result = Outcome.Unclear; Live.Detail = "Windows didn't give it any memory"; return; }
                Live.Held = (double)Block * blocks.Count;
                Live.Say("Borrowed " + Text.Size(Live.Held) + ". The rest stays free for Windows and your programs.");
                var team = new Team { Blocks = blocks, Done = new int[Math.Max(1, Math.Min(blocks.Count, Math.Min(16, Environment.ProcessorCount)))] };
                Live.Say("Filling it with random numbers and checking every one, with " + team.Done.Length + " workers.");
                for (var i = 0; i < team.Done.Length; i++)
                {
                    var me = i;
                    var worker = new Thread(() => Work(team, me), 256 * 1024) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
                    worker.Start();
                    workers.Add(worker);
                }
                Watch(team, workers);
                Live.Result = team.Wrong ? Outcome.Mistakes : team.Broke != null ? Outcome.Unclear : Live.Stop ? Outcome.Stopped : team.Done.Min() > 0 ? Outcome.Passed : Outcome.Unclear;
                if (team.Broke != null) Live.Detail = team.Broke;
            }
            finally
            {
                // Nobody may be using the memory anymore when it's given back.
                Live.Stop = Live.Stop || workers.Any(w => w.IsAlive);
                workers.ForEach(w => w.Join());
                blocks.ForEach(Marshal.FreeHGlobal);
                Live.Say("Gave all the memory back.");
            }
        }

        /// <summary>What the workers share.</summary>
        class Team
        {
            public List<IntPtr> Blocks;
            /// <summary>How many rounds each worker has finished.</summary>
            public int[] Done;
            public long Checked;
            public volatile bool Wrong, Enough;
            public volatile string Broke;
        }

        /// <summary>Keeps the window up to date, and an eye on how much memory the rest of the PC has left.</summary>
        void Watch(Team team, List<Thread> workers)
        {
            var clock = Stopwatch.StartNew();
            int round = 0, looks = 0;
            while (workers.Any(w => w.IsAlive))
            {
                Thread.Sleep(100);
                Live.Part = Math.Min(1, clock.Elapsed.TotalSeconds / Seconds);
                Live.Checked = Interlocked.Read(ref team.Checked);
                var slowest = team.Done.Min();
                if (slowest > round) { round = slowest; Live.Say("Round " + round + " done, no mistakes. " + Text.Size(Live.Checked) + " checked so far."); }
                // A slow PC gets extra time to finish its first round, but not forever.
                if (clock.Elapsed.TotalSeconds >= Seconds && (round > 0 || clock.Elapsed.TotalSeconds >= 3 * Settings.RamSeconds)) team.Enough = true;
                if (++looks % 5 != 0 || team.Enough) continue;
                var left = Win.MemoryLeft();
                if (Math.Min(left.Free, left.Promise) >= Tight) continue;
                team.Enough = true;
                Live.Note = "It stopped early, because another program needed the memory.";
                Live.Say(Live.Note);
            }
            Live.Checked = Interlocked.Read(ref team.Checked);
        }

        /// <summary>One worker. It has its own share of the blocks, so workers never touch each other's.</summary>
        void Work(Team team, int me)
        {
            try
            {
                var seed = (ulong)Guid.NewGuid().GetHashCode() << 32;
                for (var round = 0; !team.Enough && !Live.Stop; round++)
                {
                    // Every second round has each bit the other way around, so all of them get tested as a 0 and as a 1.
                    var flip = round % 2 == 0 ? 0 : ulong.MaxValue;
                    if (round % 2 == 0) seed += 0x9E3779B97F4A7C15;
                    for (var i = me; i < team.Blocks.Count && !team.Enough && !Live.Stop; i += team.Done.Length) Fill(team.Blocks[i], seed + (ulong)i * Block, flip);
                    if (me == 0 && Spoil != null) Spoil(team.Blocks[0]);
                    for (var i = me; i < team.Blocks.Count && !team.Enough && !Live.Stop; i += team.Done.Length)
                    {
                        if (!Same(team.Blocks[i], seed + (ulong)i * Block, flip))
                        {
                            team.Wrong = team.Enough = true;
                            Live.Say("Something came back different. That's a mistake, so it stops here.");
                            return;
                        }
                        Interlocked.Add(ref team.Checked, Block);
                    }
                    if (!team.Enough && !Live.Stop) team.Done[me]++;
                }
            }
            // A worker that breaks ends the test, never the app.
            catch (Exception problem) { team.Broke = problem.GetType().Name; team.Enough = true; }
        }

        /// <summary>Turns a count into a number that looks random. The same count always gives the same number.</summary>
        static ulong Scramble(ulong x)
        {
            unchecked
            {
                x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9;
                x = (x ^ (x >> 27)) * 0x94D049BB133111EB;
                return x ^ (x >> 31);
            }
        }

        static unsafe void Fill(IntPtr block, ulong start, ulong flip)
        {
            var place = (ulong*)block;
            for (var i = 0; i < Block / 8; i++) place[i] = Scramble(start + (ulong)i) ^ flip;
        }

        static unsafe bool Same(IntPtr block, ulong start, ulong flip)
        {
            var place = (ulong*)block;
            ulong different = 0;
            for (var i = 0; i < Block / 8; i++) different |= place[i] ^ Scramble(start + (ulong)i) ^ flip;
            return different == 0;
        }
    }
}
