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
                new Part { Title = "Graphics card (GPU)", Why = "the biggest part of your FPS", Read = ReadGraphics, What = "Draws everything you see, so it matters the most for FPS. Your monitor should plug into it, not into the motherboard. Lanes are how wide the road between the two is, and 8 or 16 are both fine. Most cards rest at 30 to 55 C and play at 60 to 80 C." },
                new Part { Title = "Memory (RAM)", Why = "how much room the game gets", Read = ReadMemory, What = "Short-term memory for whatever is open right now. MT/s is its speed, and boxes often call it MHz. If it's lower than what you bought, XMP or EXPO may be off in your BIOS. The paging file is drive space Windows borrows when RAM gets full." },
                new Part { Title = "Drives", Why = "how fast the game can load", Read = ReadDrives, What = "HDD is an old spinning drive. SSD is much faster, and NVMe is the fastest kind. Games load best from an SSD with some space left free. Healthy is what the drive says about itself." },
                new Part { Title = "Monitors", Why = "how much there is to draw", Read = ReadScreens, What = "Your screens, in dots wide and tall. 2560 x 1440 is what people call 1440p. Hz is how many times a second the picture can change, so 60 Hz can show up to 60 FPS." },
                new Part { Title = "Settings that affect games", Why = "free FPS, sometimes", Read = ReadSettings, What = "Resizable BAR lets the processor reach all of the card's memory at once. HAGS lets the card manage more of its own work, and DLSS frame gen needs it. Variable refresh rate (G-Sync or FreeSync) keeps your screen in step with the game." },
                new Part { Title = "Crash history, last 30 days", Why = "old problems, counts only", Read = ReadCrashes, What = "Windows' own list of past problems: how many, and the latest date. One problem can leave a lot of records, so the ones close together count as one." },
                new Part { Title = "Controllers and devices", Why = "so the right buttons show up", Read = ReadDevices, What = "What kind of controller you play with, so the game can show the right buttons, like A or X. It has to be plugged in or turned on to show up. Then any keyboard, mouse or USB device Windows says has a problem." },
                new Part { Title = "Virus protection", Why = "only you see this one", Read = ReadVirus, Private = true, What = "If Windows says any virus protection is working, like its own, Avast or Norton. This one is just for you. It's not in the report." },
                new Part { Title = "Open programs", Why = "names and usage, nothing else", Read = ReadPrograms, CanHide = true, What = "By name only, never what you're doing in them. Shows which ones use the most of your PC. Closing the hungry ones before you play can help. You can leave these names out of the report." }
            };
        }

        /// <summary>Reads one part. It never throws.</summary>
        public static bool Fill(Part part)
        {
            var worked = true;
            List<string> found;
            try { found = part.Read().ToList(); }
            catch { found = new List<string> { "Could not be read on this PC" }; worked = false; }
            if (found.Count == 0) found.Add("Nothing found");
            part.Found = found.Select(line => Text.Clean(line)).ToList();
            return worked;
        }

        class NoReading : Exception { }

        static string Line(string name, Func<string> read)
        {
            try { return name + ": " + read(); }
            catch { return name + ": could not be read"; }
        }

        static bool Is(string text, string pattern) { return Regex.IsMatch(text ?? "", pattern, RegexOptions.IgnoreCase); }
        static Match Look(string text, string pattern) { return Regex.Match(text ?? "", pattern, RegexOptions.IgnoreCase); }
        static int Whole(string text) { return int.Parse(text, CultureInfo.InvariantCulture); }
        static string Show(double number) { return number.ToString(CultureInfo.InvariantCulture); }

        // ---- YOUR PC ----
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
                return Regex.Replace(pc.Windows, "^Microsoft Windows ", "") + " " + win.Registry(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion") + " (build " + pc.Build + ")";
            });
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
            var chips = win.Ask("Win32_Processor", "Name, NumberOfCores, NumberOfLogicalProcessors, LoadPercentage");
            pc.Cpu = chips[0].Text("Name").Trim();
            pc.Cores = (int)chips[0].Number("NumberOfCores");
            pc.Threads = (int)chips[0].Number("NumberOfLogicalProcessors");
            foreach (var chip in chips)
                yield return chip.Text("Name").Trim() + " - " + chip.Text("NumberOfCores") + " cores, " + chip.Text("NumberOfLogicalProcessors") + " threads";
            yield return Line("Busy right now", () =>
            {
                var loads = chips.Where(c => c.Has("LoadPercentage")).Select(c => c.Number("LoadPercentage")).ToList();
                if (loads.Count == 0) throw new NoReading();
                return Show(Math.Round(loads.Average())) + "%";
            });
        }

        // ---- GRAPHICS CARD ----
        const string DisplayDrivers = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        IEnumerable<string> ReadGraphics()
        {
            var cards = win.Ask("Win32_VideoController", "Name, DriverVersion, DriverDate, PNPDeviceID");
            // Remote desktop and VR apps add pretend cards. Real ones are plugged into the PCI bus.
            var real = cards.Where(c => Is(c.Text("PNPDeviceID"), @"^(PCI|ACPI)\\")).ToList();
            if (real.Count > 0) cards = real;
            pc.Cards = cards.Select(ReadCard).OrderBy(c => c.BuiltIn).ThenByDescending(c => c.Bytes).ToList();
            foreach (var card in pc.Cards)
            {
                var memory = card.BuiltIn ? "built in, shares your RAM" : card.Bytes > 0 ? Text.Size(card.Bytes) + " video memory" : "video memory unknown";
                yield return card.Name + " - " + memory + ", driver " + card.Driver + (card.Date.HasValue ? " from " + Text.Day(card.Date.Value) : "");
            }
            yield return Line("Video memory in use", () =>
            {
                var used = win.Ask("Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory", "DedicatedUsage");
                if (used.Count == 0) throw new NoReading();
                return Text.Size(used.Sum(u => u.Number("DedicatedUsage")));
            });
            yield return Line("Busy right now", () =>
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
            yield return Line("Temperature right now", () =>
            {
                var card = pc.Cards.FirstOrDefault(c => !c.BuiltIn) ?? pc.Cards.First();
                var heat = new CardHeat(win);
                var now = heat.Read(Is(card.Name, "NVIDIA") ? "NVIDIA" : Is(card.Name, "AMD|Radeon") ? "Radeon" : "Intel");
                return now > 0 ? now + " C (" + heat.From + " says so)" : "your card doesn't share it." + heat.Said;
            });
            if (Is(pc.CardNames, "NVIDIA")) yield return Line("Card slot", ReadSlot);
            yield return Line("DirectX 12", () =>
            {
                var best = win.DirectX12();
                pc.DirectX = best ?? "none";
                return best == null ? "not supported" : "yes, feature level " + best;
            });
            // Level 12_2 always includes ray tracing. Laptops can answer for the built-in chip, so the card's name counts too.
            yield return pc.DirectX == "12_2" || Is(pc.CardNames, @"NVIDIA.*RTX|Radeon.* RX [6-9]\d{3}|Intel.* Arc") ? "Ray tracing: yes" : "Ray tracing: no, or very slow";
            pc.FrameGen = Is(pc.CardNames, @"GeForce RTX [4-9]0\d0");
            yield return pc.FrameGen ? "DLSS: yes, with frame gen"
                : Is(pc.CardNames, @"GeForce RTX [23]0\d0") ? "DLSS: yes, but frame gen needs an RTX 40 card or newer"
                : Is(pc.CardNames, "NVIDIA.*RTX") ? "DLSS: yes" : "DLSS: no, it needs an NVIDIA RTX card";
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

        /// <summary>Only NVIDIA's own tool says this. A card can drop lanes while it rests (power state 5 and up), so then it can't tell.</summary>
        string ReadSlot() { return ReadSlot(win, pc); }

        /// <summary>The graphics card test asks this too, because a card that works hard should use every lane.</summary>
        public static string ReadSlot(IWindows win, Pc pc)
        {
            var text = win.Run("nvidia-smi.exe", "--query-gpu=pcie.link.width.current,pcie.link.width.max,pcie.link.gen.max,pstate --format=csv,noheader");
            var found = Look(text, @"^\s*(\d+), (\d+), (\d+), P(\d+)");
            if (!found.Success) throw new NoReading();
            int now = Whole(found.Groups[1].Value), most = Whole(found.Groups[2].Value), kind = Whole(found.Groups[3].Value), state = Whole(found.Groups[4].Value);
            if (now >= most) { pc.FewLanes = pc.BadLink = false; return most + " lanes, PCIe " + kind; }
            if (state >= 5) return "up to " + most + " lanes, PCIe " + kind + ". It was resting and using " + now + ". The graphics card test shows how many it uses at work";
            pc.Lanes = now + " of " + most;
            pc.FewLanes = now <= 4;
            pc.BadLink = now <= 2 && most >= 8;
            return "only using " + now + " of " + most + " lanes, PCIe " + kind;
        }

        // ---- MEMORY ----
        static readonly Dictionary<int, string> MemoryTypes = new Dictionary<int, string> { { 24, "DDR3" }, { 26, "DDR4" }, { 29, "LPDDR3" }, { 30, "LPDDR4" }, { 34, "DDR5" }, { 35, "LPDDR5" } };

        static string MemoryType(Row stick) { string type; return MemoryTypes.TryGetValue((int)stick.Number("SMBIOSMemoryType"), out type) ? type : ""; }

        IEnumerable<string> ReadMemory()
        {
            var sticks = win.Ask("Win32_PhysicalMemory", "Capacity, SMBIOSMemoryType, ConfiguredClockSpeed, PartNumber");
            var total = sticks.Sum(s => s.Number("Capacity"));
            pc.Ram = total / Text.GB;
            pc.RamType = MemoryType(sticks[0]);
            pc.Sticks = sticks.Count;
            pc.RamSpeed = (int)sticks[0].Number("ConfiguredClockSpeed");
            pc.RamMade = RatedSpeed(sticks[0].Text("PartNumber"), pc.RamType);
            yield return Text.Size(total) + " in total";
            // Sticks that are the same share one line.
            foreach (var same in sticks.GroupBy(s => Text.Size(s.Number("Capacity")) + " " + (MemoryType(s) == "" ? "type unknown" : MemoryType(s)) + " at " + s.Text("ConfiguredClockSpeed") + " MT/s"))
                yield return same.Count() + " x " + same.Key;
            if (pc.RamMade > 0) yield return "Sold as: " + pc.RamMade + " MT/s, going by its model number";
            yield return Line("Right now", () =>
            {
                var os = win.Ask("Win32_OperatingSystem", "FreePhysicalMemory, TotalVisibleMemorySize")[0];   // in KB
                double free = os.Number("FreePhysicalMemory"), all = os.Number("TotalVisibleMemorySize");
                pc.RamFree = free * 1024;
                pc.RamFull = free / all < 0.15;
                return Text.Size((all - free) * 1024) + " in use, " + Text.Size(pc.RamFree) + " free";
            });
            yield return Line("Paging file", () =>
            {
                var files = win.Ask("Win32_PageFileUsage", "Name, AllocatedBaseSize, CurrentUsage")
                    .Select(f => f.Text("Name").Substring(0, 2) + " " + Text.Size(f.Number("AllocatedBaseSize") * Text.MB) + ", " + Text.Size(f.Number("CurrentUsage") * Text.MB) + " in use").ToList();
                return files.Count > 0 ? string.Join("; ", files) : "off";
            });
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
                pc.Disks = win.Ask("MSFT_PhysicalDisk", "FriendlyName, MediaType, BusType, Size, HealthStatus", null, @"root\Microsoft\Windows\Storage").Select(d => new Disk
                {
                    Name = d.Text("FriendlyName").Trim(), Type = Name(DiskTypes, d, "MediaType"), Bus = Name(DiskBuses, d, "BusType"), Size = d.Number("Size"), Health = Name(DiskHealth, d, "HealthStatus")
                }).ToList();
                foreach (var disk in pc.Disks)
                {
                    var type = disk.Bus == "USB" ? "USB drive" : disk.Type == "SSD" || disk.Type == "HDD" ? disk.Type + ", " + disk.Bus : "type unknown, " + disk.Bus;
                    var health = disk.Health == "Healthy" ? ", healthy" : disk.Health == "Warning" || disk.Health == "Unhealthy" ? ", HAS A PROBLEM" : "";
                    lines.Add(disk.Name + " - " + type + ", " + Text.Size(disk.Size) + health);
                }
            }
            catch { lines.Add("The drives could not be read"); }
            pc.Volumes = win.Ask("Win32_LogicalDisk", "DeviceID, Size, FreeSpace", "DriveType=3").Where(v => v.Number("Size") > 0)
                .Select(v => new Volume { Letter = v.Text("DeviceID"), Size = v.Number("Size"), Free = v.Number("FreeSpace") }).ToList();
            lines.AddRange(pc.Volumes.Select(v => v.Letter + " " + Text.Size(v.Free) + " free of " + Text.Size(v.Size)));
            return lines;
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
                if (!Is(pc.CardNames, "NVIDIA")) return "can only be checked on NVIDIA cards";
                var found = Look(win.Run("nvidia-smi.exe", "-q -d MEMORY"), @"BAR1 Memory Usage\s+Total\s*:\s*(\d+) MiB");
                if (!found.Success) throw new NoReading();
                pc.Bar = Whole(found.Groups[1].Value) > 256;
                return pc.Bar.Value ? "on" : "off";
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
                return pc.Power = found.Groups[1].Value;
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
            catch { return name + ": could not be read"; }
            if (test != null) records = records.Where(test).ToList();
            var count = group ? Problems(records) : records.Count;
            pc.Crashes[name] = count;
            if (count == 0) return name + ": none";
            return name + ": " + count + (records.Count > count ? " (" + records.Count + " records)" : "") + ", latest on " + Text.Day(records[0].When);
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
                        var name = d.Text("Name") == "" ? "Unknown device" : d.Text("Name");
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
            if (small.Count > 0) lines.Add("Smaller ones: " + small.Count + ", using " + Text.Size(small.Sum(p => p.Bytes)) + " memory together");
            return lines;
        }
    }
}
