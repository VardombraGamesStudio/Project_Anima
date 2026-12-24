using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    class ScorePart { public string Name = "", Note = "", Thing = "", Why = ""; public int Score; public double Memory; }

    /// <summary>
    /// The PC score out of 5. A rough guess from part names and sizes, set by hand from public benchmark rankings.
    /// Nothing is speed tested. 5 is made for the newest games, 3 is a solid middle, 1 is old or not made for games,
    /// and 0 means it couldn't be scored.
    /// </summary>
    class Score
    {
        public int Total;
        public string Why = "", Preset = "", Help = "", Quip = "", Word = "";
        public List<ScorePart> Parts;

        static bool Is(string text, string pattern) { return Regex.IsMatch(text ?? "", pattern, RegexOptions.IgnoreCase); }
        static string Cut(string text, string pattern) { return Regex.Replace(text, pattern, "", RegexOptions.IgnoreCase); }
        static int Pick(int key, params int[] pairs) { for (var i = 0; i + 1 < pairs.Length; i += 2) if (pairs[i] == key) return pairs[i + 1]; return 0; }

        static readonly KeyValuePair<int, string>[] CardTiers =
        {
            new KeyValuePair<int, string>(5, "RTX (5090|5080|5070 Ti|4090|4080|4070 Ti S|3090 Ti|[6-9]0[7-9]0)|RX (9070 XT|7900 XT)"),
            new KeyValuePair<int, string>(4, @"RTX (5070|5060 Ti|4070|3090|3080|3070 Ti|[6-9]060)|RX (9070|9060 XT|7900|7800|7700|69\d0|6800)"),
            new KeyValuePair<int, string>(3, @"RTX (5060|5050|4060|3070|3060|2080|2070|2060 S|[6-9]050)|GTX 1080 Ti|RX (9060|7650|7600|67\d0|66\d0|5700)|Radeon (VII|8060S)|Arc\S* [AB][57]\d0"),
            new KeyValuePair<int, string>(2, @"RTX (4050|3050|2060|2050)|GTX (16\d0|1080|1070|1060|980)|RX (6500|5600|5500|590|580|570|480|470|Vega(?!.*Graphics))"),
            new KeyValuePair<int, string>(1, "GeForce (GTX?|MX)|Radeon|Intel.*(HD|Iris|Arc|Graphics)")
        };

        public static int OfCard(string name)
        {
            foreach (var tier in CardTiers)
                if (Is(name, tier.Value))
                    // Laptop chips are slower than desktop cards with the same name.
                    return tier.Key >= 4 && Is(name, @"Laptop|Mobile|Max-Q|\d0M\b") ? tier.Key - 1 : tier.Key;
            return 0;
        }

        public static int OfProcessor(string name)
        {
            var m = Regex.Match(name, @"Core\S* i([3579])-(1[0-4]|[2-9])\d{2,3}(\w*)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                int family = int.Parse(m.Groups[1].Value), year = int.Parse(m.Groups[2].Value);   // Intel calls the second one the generation
                var end = m.Groups[3].Value;
                int score;
                if (year >= 12) score = Pick(family, 3, 3, 5, 4, 7, 5, 9, 5);
                else if (year >= 10) score = Pick(family, 3, 2, 5, 3, 7, 4, 9, 4);
                else if (year >= 8) score = Pick(family, 3, 2, 5, 3, 7, 3, 9, 3);
                else if (year >= 6) score = Pick(family, 3, 1, 5, 2, 7, 2, 9, 2);
                else score = year >= 4 && family >= 7 ? 2 : 1;
                if (year >= 13 && family == 5 && Is(end, "^K")) score = 5;
                // Laptop chips. U, Y, P and G are the low-power ones.
                if (Is(end, @"^(U|Y|P|G\d)")) score--;
                else if (Is(end, "^H(K|S|Q)?$")) score = Math.Min(score, 4);
                return Math.Max(1, score);
            }
            m = Regex.Match(name, @"Core\S* (Ultra X?)?([3579]) \d{3}(\w*)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string family = m.Groups[2].Value, end = m.Groups[3].Value;
                if (Is(end, "^[UV]")) return 3;
                if (!m.Groups[1].Success || end.Equals("H", StringComparison.OrdinalIgnoreCase)) return 4;
                if (family == "3") return 3;
                return family == "5" && !Is(end, "^(K|HX)") ? 4 : 5;
            }
            if (Is(name, @"Ryzen (AI|[3579] \d{3}\b)|Threadripper")) return 4;
            m = Regex.Match(name, @"Ryzen ([3579]) (?:PRO )?(\d)\d(\d)\d(\w*)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                int family = int.Parse(m.Groups[1].Value), year = int.Parse(m.Groups[2].Value), design = int.Parse(m.Groups[3].Value);
                var end = m.Groups[4].Value;
                if (Is(end, "X3D")) return 5;
                var score = Pick(year, 1, 2, 2, 2, 3, 3, 4, 3, 5, 4, 6, 4, 7, 5, 8, 4, 9, 5);
                // On newer laptop chips, the third number says how old the design really is.
                if (year >= 7 && Is(end, "^(U|H|HS)$")) score = Pick(design, 0, 2, 1, 2, 2, 2, 3, 3, 4, 4, 5, 4, 6, 4);
                if (Is(end, "^(U|C)$") || (Is(end, "^G") && year <= 5)) score--;
                if (family == 3) score--;
                return Math.Max(1, score);
            }
            return Is(name, @"Pentium|Celeron|Athlon|Phenom|Sempron|Atom| FX|A\d+-\d|\bN\d{2,3}\b|Core\S*2 |Core\S* (i\d|m\d)") ? 1 : 0;
        }

        static readonly KeyValuePair<int, string>[] CardYears =
        {
            new KeyValuePair<int, string>(2025, @"RTX 50[5-9]0|RX 90\d0"), new KeyValuePair<int, string>(2024, @"Arc\S* B\d{3}"),
            new KeyValuePair<int, string>(2022, @"RTX 40[5-9]0|RX 7\d\d0|Arc\S* A\d{3}"), new KeyValuePair<int, string>(2020, @"RTX 30[5-9]0|RX 6\d\d0"),
            new KeyValuePair<int, string>(2019, @"GTX 16\d0|RX 5[3-7]00|Radeon VII"), new KeyValuePair<int, string>(2018, "RTX 20[6-8]0"),
            new KeyValuePair<int, string>(2017, @"RX (5\d0\b|Vega)"), new KeyValuePair<int, string>(2016, @"GTX 10\d0|RX 4\d0\b"), new KeyValuePair<int, string>(2014, @"GTX 9\d0")
        };

        /// <summary>Roughly when a part came out, like "Older, from around 2018". Empty for parts that aren't on the list.</summary>
        public static string Age(string name, int thisYear)
        {
            var year = 0;
            var m = Regex.Match(name, @"Core\S* i[3579]-(1[0-4]|[2-9])\d{2,3}", RegexOptions.IgnoreCase);
            var u = Regex.Match(name, @"Core\S* Ultra X?[3579] ([12])\d\d", RegexOptions.IgnoreCase);
            var r = Regex.Match(name, @"Ryzen [3579] (?:PRO )?([1-9])\d{3}", RegexOptions.IgnoreCase);
            if (m.Success) year = Pick(int.Parse(m.Groups[1].Value), 2, 2011, 3, 2012, 4, 2013, 5, 2015, 6, 2015, 7, 2017, 8, 2017, 9, 2018, 10, 2020, 11, 2021, 12, 2021, 13, 2022, 14, 2023);
            else if (u.Success) year = Pick(int.Parse(u.Groups[1].Value), 1, 2023, 2, 2024);
            else if (r.Success) year = Pick(int.Parse(r.Groups[1].Value), 1, 2017, 2, 2018, 3, 2019, 4, 2020, 5, 2020, 6, 2022, 7, 2022, 8, 2024, 9, 2024);
            else year = CardYears.FirstOrDefault(c => Is(name, c.Value)).Key;
            if (year == 0) return "";
            var age = thisYear - year;
            return age >= 6 ? "Older, from around " + year : age <= 2 ? "Newer, from around " + year : "From around " + year;
        }

        static readonly string[] Serious = { "Blue screens", "Hardware errors", "Graphics driver restarts", "NVIDIA driver errors", "Graphics and driver freezes", "Sudden power-offs or resets" };

        public Score(Pc pc, DateTime today)
        {
            // The best graphics card counts, because that is the one games use.
            var gpu = new ScorePart { Name = "Graphics", Thing = "graphics card" };
            foreach (var card in pc.Cards)
            {
                var score = OfCard(card.Name);
                if (score <= gpu.Score) continue;
                gpu.Score = score;
                gpu.Note = Cut(card.Name, @"^(NVIDIA |AMD |GeForce )+|\((R|TM)\)");
                var facts = new List<string> { Age(card.Name, today.Year) };
                if (card.BuiltIn)
                {
                    facts = new List<string> { "Built into the processor, so it borrows your regular RAM" };
                    gpu.Thing = "graphics chip";
                }
                else if (card.Bytes >= 1.5 * Text.GB)
                {
                    gpu.Memory = Math.Round(card.Bytes / Text.GB);
                    facts.Add(gpu.Memory + " GB of video memory");
                }
                if (Is(card.Name, "Laptop|Mobile|Max-Q")) facts.Add("laptop version");
                var line = string.Join(", ", facts.Where(f => f != ""));
                gpu.Why = (line == "" ? "" : line + ". ") + new[] { "", "Anima will probably struggle.", "Anima may need some settings turned down.", "Should be fine for Anima.", "Plenty for Anima.", "More than enough for Anima." }[score];
            }
            var cpu = new ScorePart { Name = "Processor", Thing = "processor" };
            if (pc.Cpu != "")
            {
                cpu.Score = OfProcessor(pc.Cpu);
                cpu.Why = string.Join(", ", new[] { Age(pc.Cpu, today.Year), pc.Cores > 0 ? pc.Cores + " cores" : "" }.Where(f => f != "")) + ". "
                    + new[] { "", "It's far behind what games need, so Anima will probably struggle.", "It's falling behind, and may slow Anima down in busy places.", "It's starting to fall behind, but should be fine for Anima.", "Plenty for Anima.", "More than enough for Anima." }[cpu.Score];
                cpu.Note = Regex.Replace(Cut(pc.Cpu, @"\((R|TM)\)|CPU|@.*|\S+-Core.*|with .*|w/ .*|\d+th Gen |AMD |Intel"), @"\s+", " ").Trim();
            }
            var ram = new ScorePart { Name = "Memory", Thing = "memory" };
            if (pc.Ram > 0)
            {
                ram.Note = Math.Round(pc.Ram, 1).ToString(CultureInfo.InvariantCulture) + " GB of RAM";
                ram.Score = pc.Ram >= 31 ? 5 : pc.Ram >= 23 ? 4 : pc.Ram >= 15 ? 3 : pc.Ram >= 7 ? 2 : 1;
                ram.Why = new[] { "", "Very low for games. 16 GB would be a huge jump.", "Low for newer games. 16 GB would be a big jump.", "Enough for Anima, but close other big programs first.", "Plenty for Anima.", "More than enough for Anima, even with other programs open." }[ram.Score]
                    + (pc.RamType == "DDR3" ? " It's DDR3, which is falling behind." : pc.RamType == "DDR4" ? " DDR5 is faster, but DDR4 is fine." : pc.RamType == "DDR5" ? " It's DDR5 too, the fastest kind." : "");
            }
            // The fastest built-in drive counts. One point off if no drive has 50 GB free for a game.
            var disk = new ScorePart { Name = "Drives", Thing = "drive" };
            foreach (var drive in pc.Disks.Where(d => d.Bus != "USB"))
            {
                var score = drive.Bus == "NVMe" ? 5 : drive.Type == "SSD" ? 4 : drive.Type == "HDD" ? 2 : 0;
                if (score <= disk.Score) continue;
                disk.Score = score;
                disk.Note = score == 5 ? "NVMe SSD" : score == 4 ? "SSD" : "hard drive only";
                disk.Why = score == 5 ? "The fastest kind, so games and new areas load quickly." : score == 4 ? "Fast, so games and new areas load quickly." : "Games load slowly and can stutter in new areas. An SSD would be a huge jump.";
            }
            if (disk.Score > 0 && pc.Volumes.Count > 0 && !pc.Volumes.Any(v => v.Free >= 50 * Text.GB))
            {
                disk.Score--;
                disk.Note += ", low on space";
                disk.Why += " No drive has 50 GB free, and big games need room.";
            }
            // Starts at 5. Graphics driver trouble and power-offs cost one point each, or two for the driver if it happens a lot.
            // Hardware errors and blue screens cost two each.
            var calm = new ScorePart { Name = "Stability", Note = "last 30 days" };
            if (pc.Crashes.Count > 0)
            {
                var driver = Math.Max(Math.Max(pc.Crash("Graphics driver restarts"), pc.Crash("NVIDIA driver errors")), pc.Crash("Graphics and driver freezes"));
                calm.Score = Math.Max(1, 5 - (driver > 0 ? 1 : 0) - (driver >= 5 ? 1 : 0) - (pc.Crash("Sudden power-offs or resets") > 0 ? 1 : 0)
                    - (pc.Crash("Hardware errors") > 0 ? 2 : 0) - (pc.Crash("Blue screens") > 0 ? 2 : 0));
                var kinds = Serious.Where(k => pc.Crash(k) > 0).Select(k => Text.Lower(k) + " (" + pc.Crash(k) + ")").ToList();
                calm.Why = kinds.Count == 0 ? "Windows didn't list anything serious. So if Anima crashes, it's probably my fault." : "Windows listed " + string.Join(", ", kinds) + ".";
                if (pc.Crash("Sudden power-offs or resets") > 0) calm.Why += " Power outages count too.";
            }
            // Graphics is half the score, the processor a quarter, memory 15% and drives 10%. Stability is only shown.
            // A PC is only as quick as its slowest big part, so the total stays within one point of it.
            var weights = new[] { Tuple.Create(gpu, 50), Tuple.Create(cpu, 25), Tuple.Create(ram, 15), Tuple.Create(disk, 10) };
            if (gpu.Score > 0 && cpu.Score > 0)
            {
                double sum = weights.Sum(w => w.Item1.Score * w.Item2), weight = weights.Where(w => w.Item1.Score > 0).Sum(w => w.Item2);
                Total = (int)Math.Min(Math.Floor(sum / weight + 0.2), Math.Min(gpu.Score, cpu.Score) + 1);
            }
            // What costs the most points. If two are even, it's the one with the lower score.
            var worst = gpu;
            var cost = -1;
            foreach (var w in weights)
            {
                var lost = w.Item2 * (5 - w.Item1.Score);
                if (w.Item1.Score > 0 && (lost > cost || (lost == cost && w.Item1.Score < worst.Score))) { worst = w.Item1; cost = lost; }
            }
            Why = Total == 5 ? "Graphics counts the most, then the processor. Nothing big is holding yours back."
                : "Graphics counts the most, then the processor. Your " + worst.Thing + " holds it back the most.";
            // The dev's targets: Medium for cards like the RTX 3060, High for the RTX 5070, Epic for the RTX 5070 Ti and up.
            Preset = new[] { "", "Medium, with everything turned down. It may still struggle.", "Medium, with some things turned down.", "Medium. That's the lightest one, and it should still look good.", "High. That's the default, and what the game is built around.", "Epic. That's the top one for normal play." }[gpu.Score];
            if (Is(gpu.Note, @"RTX \d090(?! Laptop)")) Preset += " You can try Cinematic too, for showing off.";
            if (Preset != "" && pc.Wide >= 3800) Preset += " Your 4K screen is harder to run, so it may be one lower.";
            // How this PC helps the most. The first one that fits.
            if (gpu.Score > 0 && cpu.Score > 0)
                Help = gpu.Score <= 2 ? "You'll show me how low Anima can go before it struggles. That's a huge help."
                    : cpu.Score <= 3 && gpu.Score >= 4 ? "Your graphics card is ahead of your processor, so you'll show me where busy places slow the processor down."
                    : gpu.Memory > 0 && gpu.Memory <= 8 ? "Lots of players have " + gpu.Memory + " GB of video memory, so you'll show me if my textures are too heavy."
                    : ram.Score > 0 && ram.Score <= 3 ? "You'll show me if Anima eats too much RAM."
                    : gpu.Score == 5 ? "You'll test the top settings. If something is slow on your PC, that's on me, not you."
                    : gpu.Score == 4 ? "You're right at the default settings, so you'll show me if Anima runs the way I planned."
                    : "You're close to what lots of players have, so what's slow for you is slow for many.";
            var pad = Regex.Match(string.Join(" ", pc.Pads), "^(Xbox|PlayStation|Nintendo)");
            if (Help != "" && pad.Success) Help += " Your " + pad.Groups[1].Value + " controller also helps me check the controls and button icons.";
            Quip = new[] { "", "A true survivor. Respect.", "It has seen some things, and it's still going.", "It shows up and does the work.", "Nice rig. Somebody saved up.", "Okay, show-off." }[Total];
            Word = new[] { "", "A true classic", "Getting up there", "Solid", "Strong", "Beast mode" }[Total];
            Parts = new List<ScorePart> { gpu, cpu, ram, disk, calm };
        }
    }
}
