using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// Step 1, the PC check. It only reads. If one line fails, only that line is skipped.
    /// Only the fields that are needed are asked for, so serial numbers are never even read.
    /// </summary>
    class PcCheck
    {
        readonly IWindows win;
        readonly Pc pc;
        public readonly List<Part> Parts;

        public PcCheck(IWindows win, Pc pc)
        {
            this.win = win;
            this.pc = pc;
            Parts = new List<Part>
            {
                new Part { Title = "Your PC", Why = "the basics", Read = ReadBasics, What = "The BIOS is the small program on your motherboard that starts your PC. A really old one can be missing fixes. A full restart clears out leftovers, and on most PCs Shut down doesn't do that, but Restart does." },
                new Part { Title = "Processor (CPU)", Why = "runs game logic, like NPCs", Read = ReadProcessor, What = "The brain. It runs game logic, like NPCs. More or faster cores usually means more FPS." },
                new Part { Title = "Graphics card (GPU)", Why = "the biggest part of your FPS", Read = ReadGraphics, What = "Draws everything you see, so it matters the most for FPS. Your monitor should plug into it, not into the motherboard. Lanes are how wide the road between the card and the processor is. A resting card uses fewer, so the card slot test checks that while it works. Most cards rest at 30 to 55 C and play at 60 to 80 C." },
                new Part { Title = "Memory (RAM)", Why = "how much room the game gets", Read = ReadMemory, What = "Short-term memory for whatever is open right now. MT/s is its speed, and boxes often call it MHz. It can be lower than what you bought, for more than one reason, and the tune-up path explains them. The paging file is drive space Windows borrows when RAM gets full." },
                new Part { Title = "Drives", Why = "how fast the game can load", Read = ReadDrives, What = "HDD is an old spinning drive. SSD is much faster, and NVMe is the fastest kind. Games load best from an SSD with some space left free. Healthy is what the drive says about itself, so it's a hint and not a promise." },
                new Part { Title = "Monitors", Why = "how much there is to draw", Read = ReadScreens, What = "Your screens, in dots wide and tall. 2560 x 1440 is what people call 1440p. Hz is how many times a second the picture can change, so 60 Hz can show up to 60 FPS." },
                new Part { Title = "Settings that affect games", Why = "free FPS, sometimes", Read = ReadSettings, What = "Resizable BAR lets the processor reach all of the card's memory at once. HAGS lets the card manage more of its own work, and DLSS frame gen needs it. Variable refresh rate (G-Sync or FreeSync) keeps your screen in step with the game." },
                new Part { Title = "Crash history, last 30 days", Why = "old problems, counts only", Read = ReadCrashes, What = "Windows' own list of past problems: how many, and the latest date. One problem can leave a lot of records, so for some kinds the ones less than 5 minutes apart count as one." },
                new Part { Title = "Controllers and devices", Why = "so the right buttons show up", Read = ReadDevices, What = "What kind of controller you play with, so the game can show the right buttons, like A or X. It has to be plugged in or turned on to show up. Then any keyboard, mouse or USB device Windows says has a problem." },
                new Part { Title = "Virus protection", Why = "only you see this one", Read = ReadVirus, Private = true, What = "If Windows says any virus protection is working, like its own, Avast or Norton. This one is just for you. It's not in the report." },
                new Part { Title = "Open programs", Why = "names and usage, nothing else", Read = ReadPrograms, CanHide = true, What = "Only programs with a window, by name, never what you're doing in them. Services and other hidden programs aren't listed, so this doesn't add up to everything your PC is doing. Closing the hungry ones before you play can help. These names stay out of the report unless you add them." }
            };
        }

        /// <summary>Reads one part. It never throws.</summary>
        public static bool Fill(Part part)
        {
            var worked = true;
            List<string> found;
            try { found = part.Read().ToList(); }
            catch (Exception problem) { found = new List<string> { "Could not be read on this PC" + Why(problem) }; worked = false; }
            if (found.Count == 0) found.Add("Nothing found");
            part.Found = found.Select(line => Text.Clean(line)).ToList();
            return worked;
        }

        /// <summary>For someone who only sends the benchmark: what it ran on, in four or five lines. It reads nothing else.</summary>
        public static List<string> Basics(IWindows win)
        {
            var pc = new Pc();
            var check = new PcCheck(win, pc);
            var lines = new List<string>();
            Action<string, Func<IEnumerable<string>>> add = (name, read) =>
            {
                var found = new List<string>();
                try { found.AddRange(read().Where(f => f != "")); } catch { }
                lines.AddRange((found.Count == 0 ? new List<string> { "could not be read" } : found).Select(f => Text.Clean(name + ": " + f)));
            };
            add("Graphics card", () => { check.FindCards(); return pc.Cards.Select(CardLine); });
            add("Processor", () => win.Ask("Win32_Processor", "Name, NumberOfCores").Select(c => c.Text("Name").Trim() + (c.Has("NumberOfCores") ? " - " + c.Text("NumberOfCores") + " cores" : "")));
            // The total and the kinds of sticks. The lines about their model numbers stay out.
            add("RAM", () => { var sticks = win.Ask("Win32_PhysicalMemory", "Capacity, SMBIOSMemoryType, ConfiguredClockSpeed"); return sticks.Count == 0 ? new string[0] : new[] { string.Join(", ", check.ReadSticks(sticks).TakeWhile(l => !l.StartsWith("Sold as", StringComparison.Ordinal))) }; });
            add("Main screen", () => win.Screens().Where(s => s != null && s.Main).Select(s => s.Wide + " x " + s.Tall + " at " + s.Hz + " Hz"));
            return lines;
        }

        class NoReading : Exception { }

        static string Line(string name, Func<string> read)
        {
            try { return name + ": " + read(); }
            catch (Exception problem) { return name + ": could not be read" + Why(problem); }
        }

        /// <summary>The reason in a few plain words, if there's a clear one.</summary>
        public static string Why(Exception problem)
        {
            return problem is UnauthorizedAccessException ? " (Windows didn't allow it)" : problem is TimeoutException ? " (it took too long)" : "";
        }

        /// <summary>A number that has to be there. A missing one must never look like a 0.</summary>
        static double Need(Row row, string field) { if (!row.Has(field)) throw new NoReading(); return row.Number(field); }

        static bool Is(string text, string pattern) { return Regex.IsMatch(text ?? "", pattern, RegexOptions.IgnoreCase); }
        static Match Look(string text, string pattern) { return Regex.Match(text ?? "", pattern, RegexOptions.IgnoreCase); }
        static int Whole(string text) { return int.Parse(text, CultureInfo.InvariantCulture); }
        static string Show(double number) { return number.ToString(CultureInfo.InvariantCulture); }

        // ---- YOUR PC ----
        const string RayCards = @"NVIDIA.*RTX|Radeon.* RX [6-9]\d{3}|Radeon.* W[67]\d{3}|Intel.* Arc";
        /// <summary>Cards that certainly can't, or only so slowly that the game doesn't use it.</summary>
        const string OldCards = @"GeForce (GTX|GTS|GT|MX|[1-9]\d{2}M?\b)|Radeon.*( RX ?([45]\d{2}|5\d{3})| Vega| HD | R[579] )|Intel.* (HD|UHD|Iris)";

        /// <summary>
        /// True only if no card in this PC can do ray tracing, for sure. The benchmark needs to know, and the game can't tell by itself. Older
        /// versions of Windows 10 never say 12_2, and a laptop can answer for its built-in chip, so then only a known name counts.
        /// </summary>
        public static bool NoRays(IWindows win)
        {
            try
            {
                var pc = new Pc();
                new PcCheck(win, pc).FindCards();
                if (pc.Cards.Count == 0 || Is(pc.CardNames, RayCards)) return false;
                var best = win.DirectX12();
                if (best == null || best == "12_2") return false;
                if (pc.Cards.All(c => Is(c.Name, OldCards))) return true;
                return pc.Cards.Count == 1 && Is(pc.CardNames, "NVIDIA|Radeon|Intel") && Whole(win.Ask("Win32_OperatingSystem", "BuildNumber")[0].Text("BuildNumber")) >= 19041;
            }
            catch { return false; }
        }

        IEnumerable<string> ReadBasics()
        {
            yield return Line("Kind", () =>
            {
                pc.Laptop = win.Ask("Win32_ComputerSystem", "PCSystemType")[0].Number("PCSystemType") == 2;
                if (!pc.Laptop) return "desktop or other";
                var plug = win.PowerPlug();
                pc.Battery = plug == "Offline";
                return pc.Battery ? "laptop, on battery" : plug == "Online" ? "laptop, plugged in" : "laptop";
            });
            yield return Line("Windows", () =>
            {
                var os = win.Ask("Win32_OperatingSystem", "Caption, BuildNumber")[0];
                pc.Windows = os.Text("Caption");
                pc.Build = Whole(os.Text("BuildNumber"));
                object edition = null;
                try { edition = win.Registry(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID"); } catch { }
                pc.Support = Support.Of(pc.Windows, edition as string, pc.Build, win.Now);
                return Regex.Replace(pc.Windows, "^Microsoft Windows ", "") + " " + win.Registry(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion") + " (build " + pc.Build + ")";
            });
            yield return pc.Support.Line;
            yield return Line("Last full restart", () =>
            {
                var start = win.Ask("Win32_OperatingSystem", "LastBootUpTime")[0].Date("LastBootUpTime");
                if (start == null) throw new NoReading();
                var days = (int)Math.Floor((win.Now - start.Value).TotalDays);
                pc.Restart = days;
                return days < 1 ? "less than a day ago" : days == 1 ? "1 day ago" : days + " days ago";
            });
            yield return Line("Motherboard", () =>
            {
                var board = win.Ask("Win32_BaseBoard", "Manufacturer, Product")[0];
                pc.BoardName = board.Text("Product");
                return pc.Board = board.Text("Manufacturer") + " " + pc.BoardName;
            });
            yield return Line("BIOS", () =>
            {
                var bios = win.Ask("Win32_BIOS", "SMBIOSBIOSVersion, ReleaseDate")[0];
                pc.Bios = bios.Date("ReleaseDate");
                return bios.Text("SMBIOSBIOSVersion") + ", dated " + Text.Day(pc.Bios.Value);
            });
        }

        // ---- PROCESSOR ----
        IEnumerable<string> ReadProcessor()
        {
            var chips = new List<Row>();
            try { chips = win.Ask("Win32_Processor", "Name, NumberOfCores, NumberOfLogicalProcessors, LoadPercentage, MaxClockSpeed"); } catch { }
            if (chips.Count == 0)
            {
                // Windows also writes the name down somewhere else.
                try { pc.Cpu = ((win.Registry(@"HKLM\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") as string) ?? "").Trim(); } catch { }
                yield return pc.Cpu != "" ? pc.Cpu + " - cores unknown" : "The processor could not be read";
                yield break;
            }
            pc.Cpu = chips[0].Text("Name").Trim();
            pc.Cores = (int)chips[0].Number("NumberOfCores");
            pc.Threads = (int)chips[0].Number("NumberOfLogicalProcessors");
            pc.BaseMhz = (int)chips[0].Number("MaxClockSpeed");
            foreach (var chip in chips)
                yield return (chip.Text("Name").Trim() == "" ? "Name unknown" : chip.Text("Name").Trim()) + " - " + (chip.Has("NumberOfCores") ? chip.Text("NumberOfCores") + " cores" : "cores unknown") + ", " + (chip.Has("NumberOfLogicalProcessors") ? chip.Text("NumberOfLogicalProcessors") + " threads" : "threads unknown");
            yield return "Base speed: " + (pc.BaseMhz > 0 ? Ghz(pc.BaseMhz) + ". It can boost above that by itself" : "Windows doesn't say");
            yield return Line("Busy right now", () =>
            {
                var loads = chips.Where(c => c.Has("LoadPercentage")).Select(c => c.Number("LoadPercentage")).ToList();
                if (loads.Count == 0) throw new NoReading();
                return Show(Math.Round(loads.Average())) + "%";
            });
        }

        public static string Ghz(double mhz) { return (mhz / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " GHz"; }

        // ---- GRAPHICS CARD ----
        const string DisplayDrivers = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        void FindCards()
        {
            var cards = win.Ask("Win32_VideoController", "Name, DriverVersion, DriverDate, PNPDeviceID");
            // Remote desktop and VR apps add pretend cards. Real ones are plugged into the PCI bus.
            var real = cards.Where(c => Is(c.Text("PNPDeviceID"), @"^(PCI|ACPI)\\")).ToList();
            if (real.Count > 0) cards = real;
            pc.Cards = cards.Select(ReadCard).OrderBy(c => c.BuiltIn).ThenByDescending(c => c.Bytes).ToList();
        }

        static string CardLine(Card card)
        {
            var memory = card.BuiltIn ? "built in, shares your RAM" : card.Bytes > 0 ? Text.Size(card.Bytes) + " video memory" : "video memory unknown";
            return card.Name + " - " + memory + ", driver " + card.Driver + (card.Date.HasValue ? " from " + Text.Day(card.Date.Value) : "");
        }

        IEnumerable<string> ReadGraphics()
        {
            FindCards();
            foreach (var card in pc.Cards)
            {
                yield return CardLine(card);
                if (Support.OldCard(card.Name)) yield return Support.OldCardLine;
            }
            if (pc.HasNvidia) try { pc.NvidiaCards = Nvidia.Cards(win); } catch { }
            pc.Nvidia = pc.NvidiaCards.FirstOrDefault();
            // With two NVIDIA cards, every line says which one it's about.
            Func<string, NvidiaCard, string> about = (what, card) => pc.NvidiaCards.Count > 1 ? what + ", " + card.Label : what;
            foreach (var card in pc.NvidiaCards)
                yield return Line(about("Video memory in use", card), () =>
                {
                    var memory = Nvidia.Ask(win, card, "memory.used,memory.total");
                    if (memory == null || Nvidia.Number(memory[0]) < 0) throw new NoReading();
                    return Text.Size(Nvidia.Number(memory[0]) * Text.MB) + (Nvidia.Number(memory[1]) > 0 ? " of " + Text.Size(Nvidia.Number(memory[1]) * Text.MB) : "");
                });
            if (pc.NvidiaCards.Count == 0) yield return Line("Video memory in use", () =>
            {
                var used = win.Ask("Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory", "DedicatedUsage").Where(u => u.Has("DedicatedUsage")).ToList();
                if (used.Count == 0) throw new NoReading();
                return Text.Size(used.Sum(u => u.Number("DedicatedUsage"))) + (pc.Cards.Count > 1 ? ", all graphics chips added up" : "");
            });
            yield return Line(pc.Cards.Count > 1 ? "Busiest graphics chip right now" : "Busy right now", () =>
            {
                // The first reading only starts the counter, the second one is real.
                Func<List<Row>> ask = () => win.Ask("Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine", "Name, UtilizationPercentage", "Name LIKE '%engtype_3D'");
                ask();
                win.Wait(1000);
                var engines = ask();
                if (engines.Count == 0) throw new NoReading();
                // Adds up the work on each card, then shows the busiest card.
                var busiest = engines.GroupBy(e => Regex.Replace(e.Text("Name"), @"^pid_\d+_", "")).Max(g => g.Sum(e => e.Number("UtilizationPercentage")));
                return Show(Math.Min(100, busiest)) + "%";
            });
            foreach (var card in pc.NvidiaCards.Count > 0 ? pc.NvidiaCards : new List<NvidiaCard> { null })
                yield return Line(card == null ? "Temperature right now" : about("Temperature right now", card), () =>
                {
                    var name = card != null ? "NVIDIA" : (pc.Cards.FirstOrDefault(c => !c.BuiltIn) ?? pc.Cards.First()).Name;
                    var heat = new CardHeat(win, card);
                    var now = heat.Read(Is(name, "NVIDIA") ? "NVIDIA" : Is(name, "AMD|Radeon") ? "Radeon" : "Intel");
                    return now > 0 ? now + " C (" + heat.From + " says so)" : "your card doesn't share it." + heat.Said;
                });
            foreach (var card in pc.NvidiaCards) yield return Line(about("Card slot right now", card), () => ReadSlot(card));
            if (pc.NvidiaCards.Count == 0) yield return "Card slot: " + (pc.HasNvidia ? "NVIDIA's tool didn't answer, so it's unknown" : "can only be read on NVIDIA cards");
            yield return Line("DirectX 12", () =>
            {
                var best = win.DirectX12();
                pc.DirectX = best ?? "none";
                return best == null ? "not supported" : "yes, feature level " + best;
            });
            // Level 12_2 always includes ray tracing. Laptops can answer for the built-in chip, so the card's name counts too.
            yield return pc.DirectX == "12_2" || Is(pc.CardNames, RayCards) ? "Ray tracing: the card can do it" : "Ray tracing: no, or very slow";
            pc.FrameGen = Is(pc.CardNames, @"GeForce RTX [4-9]0\d0");
            yield return pc.FrameGen ? "DLSS: the card can do it, with frame gen"
                : Is(pc.CardNames, @"GeForce RTX [23]0\d0") ? "DLSS: the card can do it, but frame gen needs an RTX 40 card or newer"
                : Is(pc.CardNames, "NVIDIA.*RTX") ? "DLSS: the card can do it" : "DLSS: no, it needs an NVIDIA RTX card";
        }

        Card ReadCard(Row row)
        {
            var card = new Card { Name = row.Text("Name"), Driver = row.Text("DriverVersion"), Date = row.Date("DriverDate") };
            // Windows' usual video memory reading stops at 4 GB, so this uses the driver's own value.
            foreach (var folder in win.RegistryFolders(DisplayDrivers).Where(f => Is(f, @"^\d{4}$")))
            {
                var path = DisplayDrivers + "\\" + folder;
                if (!string.Equals(win.Registry(path, "DriverDesc") as string, card.Name, StringComparison.OrdinalIgnoreCase)) continue;
                var bytes = win.Registry(path, "HardwareInformation.qwMemorySize");
                if (!(bytes is long) || (long)bytes == 0) continue;
                card.Bytes = (long)bytes;
                break;
            }
            // NVIDIA's public driver number is the last 5 digits of the Windows one.
            var digits = Regex.Replace(card.Driver, @"\D", "");
            if (Is(card.Name, "NVIDIA") && digits.Length >= 5) card.Driver = digits.Substring(digits.Length - 5).Insert(3, ".");
            card.BuiltIn = Is(card.Name, @"Intel.*(HD|Iris|Graphics)|Radeon\S* (Graphics|\d{3}M)|Vega \d+ Graphics") && !Is(card.Name, @"Arc\S* [AB]\d{3}");
            return card;
        }

        /// <summary>One look, and most likely at a resting card. Fewer lanes don't mean anything then, so only the card slot test may call it a problem.</summary>
        string ReadSlot(NvidiaCard card)
        {
            var look = LinkLook.At(win, card);
            if (look == null) throw new NoReading();
            var few = look.Lanes < look.MostLanes;
            if (few && card == pc.Nvidia) pc.AskSlot = true;
            return look.Words + " (" + look.State + ")" + (!few ? "" : look.Awake ? ". The card slot test looks closer" : ". Cards drop lanes while they rest, so this says nothing yet. The card slot test checks it at work");
        }

        // ---- MEMORY ----
        static readonly Dictionary<int, string> MemoryTypes = new Dictionary<int, string> { { 24, "DDR3" }, { 26, "DDR4" }, { 29, "LPDDR3" }, { 30, "LPDDR4" }, { 34, "DDR5" }, { 35, "LPDDR5" } };

        static string MemoryType(Row stick) { string type; return MemoryTypes.TryGetValue((int)stick.Number("SMBIOSMemoryType"), out type) ? type : ""; }

        /// <summary>In MT/s, or 0 if the stick doesn't say something that can be true.</summary>
        static int Speed(Row stick) { var speed = stick.Number("ConfiguredClockSpeed"); return speed >= 400 && speed <= 12000 ? (int)speed : 0; }

        IEnumerable<string> ReadMemory()
        {
            var sticks = new List<Row>();
            try { sticks = win.Ask("Win32_PhysicalMemory", "Capacity, SMBIOSMemoryType, ConfiguredClockSpeed, PartNumber"); } catch { }
            if (sticks.Count == 0) yield return "The memory sticks could not be read, so their size, type and speed are unknown";
            else foreach (var line in ReadSticks(sticks)) yield return line;
            yield return Line("Right now", () =>
            {
                var os = win.Ask("Win32_OperatingSystem", "FreePhysicalMemory, TotalVisibleMemorySize")[0];   // in KB
                double free = Need(os, "FreePhysicalMemory"), all = Need(os, "TotalVisibleMemorySize");
                pc.RamFree = free * 1024;
                pc.RamFull = free / all < 0.15;
                if (pc.Ram == 0) pc.Ram = all * 1024 / Text.GB;   // a little less than what's really in the PC
                return Text.Size((all - free) * 1024) + " in use, " + Text.Size(pc.RamFree) + " free";
            });
            yield return Line("Paging file", () =>
            {
                var files = win.Ask("Win32_PageFileUsage", "Name, AllocatedBaseSize, CurrentUsage")
                    .Select(f => f.Text("Name").Substring(0, 2) + " " + Text.Size(f.Number("AllocatedBaseSize") * Text.MB) + ", " + Text.Size(f.Number("CurrentUsage") * Text.MB) + " in use").ToList();
                return files.Count > 0 ? string.Join("; ", files) : "off";
            });
        }

        IEnumerable<string> ReadSticks(List<Row> sticks)
        {
            pc.Sticks = sticks.Count;
            var total = sticks.Sum(s => s.Number("Capacity"));
            if (sticks.All(s => s.Number("Capacity") > 0)) pc.Ram = total / Text.GB;
            yield return pc.Ram > 0 ? Text.Size(total) + " in total" : "Total size unknown, because a stick doesn't say how big it is";
            // Sticks that are the same share one line.
            var kinds = sticks.GroupBy(s => (s.Number("Capacity") > 0 ? Text.Size(s.Number("Capacity")) : "size unknown,") + " " + (MemoryType(s) == "" ? "type unknown" : MemoryType(s)) + (Speed(s) > 0 ? " at " + Speed(s) + " MT/s" : ", speed unknown")).ToList();
            foreach (var same in kinds) yield return same.Count() + " x " + same.Key;

            var types = sticks.Select(MemoryType).Distinct().ToList();
            pc.RamType = types.Count == 1 ? types[0] : "";
            var speeds = sticks.Select(Speed).ToList();
            pc.RamSpeed = speeds.Contains(0) ? 0 : speeds.Min();   // they all run together, so the slowest one counts
            var made = sticks.Select(s => RatedSpeed(s.Text("PartNumber"), MemoryType(s))).ToList();
            pc.RamMade = made.Contains(0) ? 0 : made.Min();
            pc.RamMixed = made.Distinct().Count() > 1 || kinds.Count > 1 || sticks.Select(s => s.Text("PartNumber").Trim()).Distinct().Count() > 1;
            if (made.All(m => m == 0)) yield return "Sold as: unknown, because the model number doesn't say";
            else if (made.Contains(0)) yield return "Sold as: " + made.Max() + " MT/s going by " + made.Count(m => m > 0) + " of " + made.Count + " model numbers. The rest don't say";
            else yield return "Sold as: " + string.Join(" and ", made.Distinct().OrderBy(m => m)) + " MT/s, going by the model number";
            if (pc.RamMixed) yield return "The sticks aren't all the same kind, so they all have to run at a speed that suits the slowest one";
            if (pc.RamSpeed > 0 && pc.RamMade > 0 && pc.RamSpeed < pc.RamMade - 100)
                yield return "That's slower than it was sold as. " + Profile(pc) + " may be off, but the motherboard, the processor, or more or mixed sticks can hold it back too";
        }

        /// <summary>What the setting for faster memory is called on this kind of PC.</summary>
        public static string Profile(Pc pc)
        {
            return Is(pc.Cpu, "Intel") ? "XMP" : !Is(pc.Cpu, "AMD") ? "XMP or EXPO" : pc.RamType == "DDR4" ? "XMP (some AMD boards call it DOCP or A-XMP)" : pc.RamType == "DDR5" ? "EXPO" : "XMP or EXPO";
        }

        /// <summary>The speed a memory stick was sold as, if its model number says so, like the 3600 in F4-3600C16. Otherwise 0.</summary>
        public static int RatedSpeed(string model, string type)
        {
            var speed = 0;
            var full = Look(model, @"^F[45]-(\d{4})|^CM\w+[A-Z](\d{4})[CZ]\d\d|UD[45]-(\d{4})|G(\d{4})HC");
            var brief = Look(model, @"^KF[45](\d\d)C|^BL\w*G(\d\d)C\d\dU");
            if (full.Success) speed = Whole(string.Concat(Enumerable.Range(1, 4).Select(i => full.Groups[i].Value)));
            else if (brief.Success) speed = 100 * Whole(brief.Groups[1].Value + brief.Groups[2].Value);
            var possible = (type == "DDR4" && speed >= 2133 && speed <= 5333) || (type == "DDR5" && speed >= 4800 && speed <= 10000);
            return possible ? speed : 0;
        }

        // ---- DRIVES ----
        static readonly Dictionary<int, string> DiskTypes = new Dictionary<int, string> { { 0, "Unspecified" }, { 3, "HDD" }, { 4, "SSD" }, { 5, "SCM" } };
        static readonly Dictionary<int, string> DiskBuses = new Dictionary<int, string> { { 1, "SCSI" }, { 2, "ATAPI" }, { 3, "ATA" }, { 7, "USB" }, { 8, "RAID" }, { 9, "iSCSI" }, { 10, "SAS" }, { 11, "SATA" }, { 12, "SD" }, { 13, "MMC" }, { 15, "File Backed Virtual" }, { 16, "Storage Spaces" }, { 17, "NVMe" } };
        static readonly Dictionary<int, string> DiskHealth = new Dictionary<int, string> { { 0, "Healthy" }, { 1, "Warning" }, { 2, "Unhealthy" } };

        static string Name(Dictionary<int, string> names, Row row, string field) { string name; return row.Has(field) && names.TryGetValue((int)row.Number(field), out name) ? name : "Unknown"; }

        IEnumerable<string> ReadDrives()
        {
            var lines = new List<string>();
            try
            {
                pc.Disks = win.Ask("MSFT_PhysicalDisk", "DeviceId, FriendlyName, MediaType, BusType, Size, HealthStatus", null, @"root\Microsoft\Windows\Storage").Select(d => new Disk
                {
                    Number = d.Text("DeviceId").Trim(), Name = d.Text("FriendlyName").Trim() == "" ? "A drive without a name" : d.Text("FriendlyName").Trim(), Type = Name(DiskTypes, d, "MediaType"), Bus = Name(DiskBuses, d, "BusType"), Size = d.Number("Size"), Health = Name(DiskHealth, d, "HealthStatus")
                }).ToList();
                foreach (var disk in pc.Disks)
                {
                    var type = disk.Bus == "USB" ? "USB drive" : disk.Type == "SSD" || disk.Type == "HDD" ? disk.Type + ", " + disk.Bus : "type unknown, " + disk.Bus;
                    var health = disk.Health == "Healthy" ? ", healthy" : disk.Health == "Warning" || disk.Health == "Unhealthy" ? ", HAS A PROBLEM" : ", health unknown";
                    lines.Add(disk.Name + " - " + type + ", " + (disk.Size > 0 ? Text.Size(disk.Size) : "size unknown") + health);
                }
            }
            catch (Exception problem) { lines.Add("The drives could not be read" + Why(problem)); }
            var places = Places();
            pc.Volumes = win.Ask("Win32_LogicalDisk", "DeviceID, Size, FreeSpace", "DriveType=3").Where(v => v.Number("Size") > 0)
                .Select(v => new Volume { Letter = v.Text("DeviceID"), Size = v.Number("Size"), Free = v.Has("FreeSpace") ? v.Number("FreeSpace") : -1 }).ToList();
            foreach (var volume in pc.Volumes) volume.On = OnDrive(volume, places);
            lines.AddRange(pc.Volumes.Select(v => v.Letter + " " + (v.Free < 0 ? "free space unknown" : Text.Size(v.Free) + " free") + " of " + Text.Size(v.Size) + (v.On != "" ? ", on " + v.On : pc.Disks.Count > 1 ? ", and Windows doesn't say which drive it's on" : "")));
            return lines;
        }

        /// <summary>Which drive numbers a letter is on, going by Windows' own list.</summary>
        ILookup<string, string> Places()
        {
            var found = new List<Tuple<string, string>>();
            try
            {
                foreach (var row in win.Ask("Win32_LogicalDiskToPartition", "Antecedent, Dependent"))
                {
                    // These are long texts with the PC's name in front, so only the drive number and the letter are taken out.
                    Match drive = Look(row.Text("Antecedent"), @"DeviceID=""Disk #(\d{1,3}), "), letter = Look(row.Text("Dependent"), @"DeviceID=""([A-Z]:)""$");
                    if (drive.Success && letter.Success) found.Add(Tuple.Create(letter.Groups[1].Value, drive.Groups[1].Value));
                }
            }
            catch { }
            return found.Distinct().ToLookup(f => f.Item1, f => f.Item2);
        }

        /// <summary>The name of the drive, or empty unless it's certain: every number has to be exactly one drive, and the letter has to fit on them.</summary>
        string OnDrive(Volume volume, ILookup<string, string> places)
        {
            var numbers = places[volume.Letter].ToList();
            var drives = numbers.Select(n => pc.Disks.Where(d => d.Number == n).ToList()).ToList();
            if (numbers.Count == 0 || drives.Any(d => d.Count != 1) || volume.Size > drives.Sum(d => d[0].Size) * 1.01) return "";
            return string.Join(" and ", drives.Select(d => d[0].Name));
        }

        // ---- MONITORS ----
        IEnumerable<string> ReadScreens()
        {
            foreach (var screen in win.Screens())
            {
                if (screen == null) { yield return "A monitor could not be read"; continue; }
                var size = screen.Wide + " x " + screen.Tall + " at " + screen.Hz + " Hz";
                var slow = screen.MostHz > screen.Hz + 5;
                if (slow) pc.SlowScreens.Add(size + ", and Windows says it can do " + screen.MostHz + " Hz");
                if (screen.Main) { pc.Wide = screen.Wide; pc.Hz = screen.Hz; }
                yield return size + (screen.Main ? " (main)" : "") + (slow ? ", can do " + screen.MostHz + " Hz" : "");
            }
        }

        // ---- SETTINGS ----
        IEnumerable<string> ReadSettings()
        {
            yield return Line("Resizable BAR", () =>
            {
                if (pc.Cards.Count == 0) throw new NoReading();
                if (!pc.HasNvidia) return "can only be checked on NVIDIA cards";
                if (pc.Nvidia == null) throw new NoReading();
                // This is how much of the card's memory the processor can reach at once. The driver doesn't share the setting itself.
                var found = Look(Nvidia.AskMemory(win, pc.Nvidia), @"BAR1 Memory Usage\s+Total\s*:\s*(\d{1,7}) MiB");
                if (!found.Success || pc.Nvidia.Bytes == 0) throw new NoReading();
                var reach = Whole(found.Groups[1].Value) * Text.MB;
                pc.Bar = reach >= 0.9 * pc.Nvidia.Bytes ? true : reach <= 256 * Text.MB ? false : (bool?)null;
                var facts = "The processor can reach " + (pc.Bar == true ? "all " + Text.Size(pc.Nvidia.Bytes) : Text.Size(reach) + " of " + Text.Size(pc.Nvidia.Bytes)) + " at once";
                return pc.Bar == true ? "on. " + facts : (pc.Bar == false ? "looks off. " + facts + ", the usual size without it" : "not clear. " + facts) + ". NVIDIA's own app says it for sure, under System Information";
            });
            yield return Line("Graphics scheduling (HAGS)", () =>
            {
                var mode = win.Registry(@"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode") as int?;
                pc.HagsOff = mode == 1;
                return mode == 2 ? "on" : mode == 1 ? "off" : "never changed, so Windows decides";
            });
            yield return Line("Game Mode", () =>
            {
                var mode = win.Registry(@"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled") as int?;
                pc.GameModeOff = mode == 0;
                return mode == null ? "never changed, so it's normally on" : mode == 0 ? "off" : "on";
            });
            yield return Line("Background recording", () =>
            {
                pc.Recording = win.Registry(@"HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled") as int? == 1;
                return pc.Recording ? "on" : "off";
            });
            yield return Line("Variable refresh rate", () =>
            {
                var value = win.Registry(@"HKCU\Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings") as string;
                pc.VrrOff = Is(value, "VRROptimizeEnable=0");
                return Is(value, "VRROptimizeEnable=1") ? "on" : pc.VrrOff ? "off" : "never changed, so Windows decides";
            });
            yield return Line("Power plan", () =>
            {
                var found = Look(win.Run("powercfg.exe", "/getactivescheme"), @"\((.+)\)");
                if (!found.Success) throw new NoReading();
                return pc.Power = Text.IsPersonal(found.Groups[1].Value) ? "one you made yourself" : found.Groups[1].Value;
            });
        }

        // ---- CRASH HISTORY ----
        const string Engine = @"-Win(64|GDK)-|^UE4|^UE5|^Unreal";
        const string GraphicsFile = @"^(nvwgf|nvoglv|nvd3d|nvgpucomp|nvldumd|nvngx|amdxc|amdxx|amdvlk|ati|igd|igc|d3d|dxgi|dxcore)\w*\.dll$";

        IEnumerable<string> ReadCrashes()
        {
            yield return Count("Graphics driver restarts", "System", "Display", new[] { 4101 }, null, true);
            yield return Count("NVIDIA driver errors", "System", "nvlddmkm", null, new[] { 2 }, true);
            // Windows can skip these, for example when its error reporting is turned off, so this one never says a plain "none".
            yield return Regex.Replace(Count("Graphics and driver freezes", "Application", "Windows Error Reporting", new[] { 1001 }, null, true, r => r.Values.Take(4).Contains("LiveKernelEvent")), ": none$", ": none that Windows listed");
            yield return Count("Hardware errors", "System", "Microsoft-Windows-WHEA-Logger", null, new[] { 1, 2, 3 }, true);
            yield return Count("Blue screens", "System", "Microsoft-Windows-WER-SystemErrorReporting", new[] { 1001 }, null, false);
            yield return Count("Sudden power-offs or resets", "System", "Microsoft-Windows-Kernel-Power", new[] { 41 }, null, false);
            // In these records, field 0 is the program and field 3 is the part that failed.
            yield return Count("Unreal Engine crashes", "Application", "Application Error", new[] { 1000 }, null, false, r => Is(Value(r, 0), Engine));
            yield return Count("Unreal Engine freezes", "Application", "Application Hang", new[] { 1002 }, null, false, r => Is(Value(r, 0), Engine));
            yield return Count("Other programs crashing in graphics code", "Application", "Application Error", new[] { 1000 }, null, false, r => !Is(Value(r, 0), Engine) && Is(Value(r, 3), GraphicsFile));
        }

        public static string Value(Record record, int number) { return number < record.Values.Length ? record.Values[number] ?? "" : ""; }

        /// <summary>
        /// Counts Windows' own records of one kind. One driver problem can write dozens of records in a few seconds,
        /// so with "group", records less than 5 minutes apart count as one problem.
        /// </summary>
        string Count(string name, string list, string source, int[] ids, int[] levels, bool group, Func<Record, bool> test = null)
        {
            List<Record> records;
            try { records = win.Records(list, source, ids, levels); }
            catch (Exception problem) { return name + ": could not be read" + Why(problem); }
            var full = records.Count >= Record.Most;   // there can be more than it looked at
            if (test != null) records = records.Where(test).ToList();
            var count = group ? Problems(records) : records.Count;
            pc.Crashes[name] = count;
            if (count == 0) return name + ": none" + (full ? " in the newest " + Text.Many(Record.Most, "record") + ", but Windows has more" : "");
            return name + ": " + HowMany(count, records.Count, full) + ", latest on " + Text.Day(records[0].When);
        }

        /// <summary>Like "3 (from 195 records)", or "at least 3" if Windows has more than it looked at.</summary>
        public static string HowMany(int count, int records, bool full)
        {
            return (full ? "at least " : "") + count + (records > count ? " (from " + Text.Many(records, "record") + ")" : "") + (full ? ", because it stops at " + Text.Many(Record.Most, "record") : "");
        }

        public static int Problems(List<Record> records)
        {
            var count = 0;
            DateTime? last = null;
            foreach (var record in records)
            {
                if (last == null || (last.Value - record.When).TotalMinutes > 5) count++;
                last = record.When;
            }
            return count;
        }

        // ---- CONTROLLERS AND DEVICES ----
        static readonly Dictionary<int, string> DeviceReasons = new Dictionary<int, string> { { 10, "can't start" }, { 22, "turned off" }, { 28, "no driver" }, { 31, "driver not working" }, { 43, "stopped after a problem" } };
        static readonly string[] DeviceKinds = { "Keyboard", "Mouse", "HIDClass", "XnaComposite", "XboxComposite", "USB" };

        IEnumerable<string> ReadDevices()
        {
            yield return Line("Controller", () =>
            {
                // Windows marks game controllers with one of these IDs. The maker's number says which kind it is.
                // Only the kind is kept. The IDs themselves never go in the report.
                pc.Pads = win.Ask("Win32_PnPEntity", "HardwareID", "PNPClass='HIDClass'").Select(d => string.Join(" ", d.Words("HardwareID")))
                    .Where(id => Is(id, "HID_DEVICE_SYSTEM_GAME|HID_DEVICE_UP:0001_U:000[45]")).Select(ControllerKind).Distinct().ToList();
                return pc.Pads.Count > 0 ? string.Join("; ", pc.Pads) : "none plugged in or turned on";
            });
            yield return Line("Device problems", () =>
            {
                pc.Broken = win.Ask("Win32_PnPEntity", "Name, PNPClass, ConfigManagerErrorCode", "ConfigManagerErrorCode <> 0")
                    .Where(d => d.Text("PNPClass") == "" || DeviceKinds.Contains(d.Text("PNPClass"), StringComparer.OrdinalIgnoreCase))
                    .Select(d =>
                    {
                        string reason;
                        var code = (int)d.Number("ConfigManagerErrorCode");
                        var name = d.Text("Name") == "" ? "Unknown device" : Text.IsPersonal(d.Text("Name")) ? "A device with a name in it" : d.Text("Name");
                        return name + " (" + (DeviceReasons.TryGetValue(code, out reason) ? reason : "Windows code " + code) + ")";
                    }).ToList();
                return pc.Broken.Count > 0 ? string.Join(", ", pc.Broken) : "none";
            });
        }

        static string ControllerKind(string id)
        {
            Func<string, bool> maker = number => Is(id, @"VID[_&]\w{0,4}?" + number + "(?![0-9A-F])");
            Func<string, bool> model = numbers => Is(id, @"PID[_&]\w{0,4}?(" + numbers + ")(?![0-9A-F])");
            if (maker("054C")) return model("0CE6|0DF2") ? "PlayStation 5 controller" : model("05C4|09CC|0BA0") ? "PlayStation 4 controller" : "PlayStation controller";
            if (maker("057E")) return "Nintendo controller";
            if (maker("045E")) return "Xbox controller, or one that acts like it";
            return Is(id, "[_&]IG_") ? "Xbox-style controller from another brand" : "something else, like a wheel or a flight stick";
        }

        // ---- VIRUS PROTECTION ----
        IEnumerable<string> ReadVirus()
        {
            // Asks Windows Security, which counts every brand. No brand names are read.
            var health = win.VirusProtection();
            if (health != 0 && health != 2 && health != 3) throw new NoReading();
            pc.Virus = health == 0 ? "on" : "off";
            return new[] { health == 0 ? "Working" : "Off or out of date" };
        }

        // ---- OPEN PROGRAMS ----
        // Windows' own windows, and this one.
        static readonly string[] Skip = { "ApplicationFrameHost", "TextInputHost", "TabTip", "explorer", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "SystemSettings", "LockApp", "svchost", "dwm", "Taskmgr", "powershell", "pwsh", "cmd", "conhost", "WindowsTerminal", "ProjectAnimaTools" };

        IEnumerable<string> ReadPrograms()
        {
            var first = win.Programs();
            var names = new HashSet<string>(first.Where(p => p.HasWindow && !Skip.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            if (names.Count == 0) return new[] { "None" };
            // Measures processor use over 2 seconds. One program can be many processes, so this adds them up.
            var before = first.ToDictionary(p => p.Id, p => p.CpuSeconds);
            win.Wait(2000);
            var all = win.Programs().Where(p => names.Contains(p.Name)).GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g =>
            {
                double old;
                var seconds = g.Sum(p => before.TryGetValue(p.Id, out old) ? p.CpuSeconds - old : 0);
                return new OpenProgram { Name = g.Key, Bytes = g.Sum(p => p.Bytes), Cpu = Math.Round(100 * seconds / 2 / Environment.ProcessorCount, 1) };
            }).OrderByDescending(p => p.Bytes).ToList();
            // The small ones don't matter, so they are only counted.
            pc.Programs = all.Where(p => p.Bytes >= 300 * Text.MB || p.Cpu >= 1).ToList();
            var lines = pc.Programs.Select(p => p.Name + " - " + Text.Size(p.Bytes) + " memory, " + Show(p.Cpu) + "% CPU").ToList();
            var small = all.Except(pc.Programs).ToList();
            if (lines.Count == 0 && small.Count == 0) lines.Add("None");
            if (small.Count > 0) lines.Add("Smaller ones: " + small.Count + ", using " + Text.Size(small.Sum(p => p.Bytes)) + " memory together");
            lines.Add("Programs without a window aren't listed, so this isn't everything your PC is doing");
            return lines;
        }
    }
}
