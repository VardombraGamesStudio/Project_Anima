using System;
using System.Collections.Generic;
using System.Threading;

namespace AnimaTools
{
    /// <summary>For taking pictures of the window with a pretend PC. It's never in the app that people get.</summary>
    static class Demo
    {
        public const int Pace = 150;
        public static IWindows Windows() { Settings.GpuSeconds = 12; Settings.SlotSeconds = 12; Settings.RamSeconds = 6; Settings.RamShare = 0.15; Settings.CpuRounds = new[] { 2, 2, 2, 2 }; Settings.CpuRest = 1; return FakeWindows.Gamer(); }
        static int asked;
        // The first time it fails, to see that page too.
        public static DeepState Deep(ToolFolder folder, List<string> lines) { Thread.Sleep(1500); if (asked++ == 0) return DeepState.Failed; lines.AddRange(FakeWindows.DeepLines); return DeepState.Done; }
    }
}
