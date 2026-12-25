using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>What a number should be. Every number in a test gets a short line with this, so nobody has to know it by heart.</summary>
    static class Rated
    {
        // The speed NVIDIA promises for each card, in MHz. A card in a normal case usually runs faster than this.
        // From https://www.nvidia.com/en-us/geforce/graphics-cards/compare.md and NVIDIA's older card pages. If there are two versions of a card, it's the slower one.
        static readonly Dictionary<string, int> Boost = new Dictionary<string, int>
        {
            { "GTX 1050", 1455 }, { "GTX 1050 TI", 1392 }, { "GTX 1060", 1708 }, { "GTX 1070", 1683 }, { "GTX 1070 TI", 1683 }, { "GTX 1080", 1733 }, { "GTX 1080 TI", 1582 },
            { "GTX 1630", 1785 }, { "GTX 1650", 1590 }, { "GTX 1650 SUPER", 1725 }, { "GTX 1660", 1785 }, { "GTX 1660 SUPER", 1785 }, { "GTX 1660 TI", 1770 },
            { "RTX 2060", 1650 }, { "RTX 2060 SUPER", 1650 }, { "RTX 2070", 1620 }, { "RTX 2070 SUPER", 1770 }, { "RTX 2080", 1710 }, { "RTX 2080 SUPER", 1815 }, { "RTX 2080 TI", 1545 },
            { "RTX 3050", 1470 }, { "RTX 3060", 1777 }, { "RTX 3060 TI", 1665 }, { "RTX 3070", 1725 }, { "RTX 3070 TI", 1770 }, { "RTX 3080", 1710 }, { "RTX 3080 TI", 1665 }, { "RTX 3090", 1695 }, { "RTX 3090 TI", 1860 },
            { "RTX 4060", 2460 }, { "RTX 4060 TI", 2535 }, { "RTX 4070", 2475 }, { "RTX 4070 SUPER", 2475 }, { "RTX 4070 TI", 2610 }, { "RTX 4070 TI SUPER", 2610 }, { "RTX 4080", 2505 }, { "RTX 4080 SUPER", 2550 }, { "RTX 4090", 2520 },
            { "RTX 5050", 2570 }, { "RTX 5060", 2497 }, { "RTX 5060 TI", 2570 }, { "RTX 5070", 2510 }, { "RTX 5070 TI", 2450 }, { "RTX 5080", 2617 }, { "RTX 5090", 2407 }
        };

        /// <summary>In MHz, or 0 for a card that isn't in the list. Laptop cards aren't, because every laptop maker sets their own.</summary>
        public static int CardSpeed(string name)
        {
            var found = Regex.Match(name ?? "", @"GeForce ((GTX|RTX) \d{4}( Ti)?( SUPER)?)( \d{1,2} ?GB)?\s*$", RegexOptions.IgnoreCase);
            int speed;
            return found.Success && Boost.TryGetValue(found.Groups[1].Value.ToUpperInvariant(), out speed) ? speed : 0;
        }

        /// <summary>This many degrees before that, it's close.</summary>
        const int Near = 5;

        /// <summary>The temperature where this card slows itself down, or 0 if that isn't known. Left is how many degrees the card says it still has, or -1.</summary>
        public static int Limit(int heat, int left) { var limit = heat + left; return heat > 0 && left >= 0 && limit >= 75 && limit <= 105 ? limit : 0; }

        /// <summary>The highest temperature that's still fine. The test itself stops at a fixed one, so it's always below that.</summary>
        public static int FineUntil(int limit) { return Math.Min(limit > 0 ? limit - Near : Settings.GpuLimit, Settings.GpuLimit - 2); }

        /// <summary>"Overheating?" in three parts: the answer, what it means, and the name of its color.</summary>
        public static string[] Heat(string part, Slowed slowed, int heat, int limit)
        {
            if (slowed == Slowed.Heat) return new[] { "Yes", "It's too hot, so it slows itself down", "red" };
            if (slowed == Slowed.Maybe) return new[] { "Maybe", "It lost speed: heat or a power limit", "gold" };
            if (part == "gpu" && heat > 0 && heat > FineUntil(limit)) return new[] { "Close", limit > 0 ? "At " + limit + " C it slows itself down" : "Most cards slow themselves down soon after this", "gold" };
            return new[] { "No", part == "gpu" ? "Heat isn't holding it back" : "It keeps its speed", "green" };
        }

        /// <summary>The processor's speed as a number in GHz, and what it should be. Without a base speed it stays a percentage.</summary>
        public static string[] Processor(int part, int baseMhz)
        {
            if (part <= 0) return new[] { "...", baseMhz > 0 ? "Should be " + PcCheck.Ghz(baseMhz) + " or more" : "Should be 100% or more", "" };
            var low = part < 97 ? "gold" : "";
            return baseMhz > 0 ? new[] { PcCheck.Ghz(baseMhz * part / 100.0), "Should be " + PcCheck.Ghz(baseMhz) + " or more", low } : new[] { part + "%", "Should be 100% of its base speed or more", low };
        }

        /// <summary>The memory's speed, and what its sticks are made for.</summary>
        public static string[] Memory(int now, int made)
        {
            if (now <= 0) return new[] { "Not known", "Windows doesn't say", "" };
            if (made <= 0) return new[] { now + " MT/s", "The sticks don't say what they're made for", "" };
            return made > now + 100 ? new[] { now + " MT/s", "Should be " + made + ", your results say how", "gold" } : new[] { now + " MT/s", "Should be " + made + ", so that's right", "" };
        }
    }
}
