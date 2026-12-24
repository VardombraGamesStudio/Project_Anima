using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>A pretend Windows, so everything can be tried without a real one. Change its lists to make another PC.</summary>
    class FakeWindows : IWindows
    {
        public DateTime Today = new DateTime(2026, 12, 24, 12, 0, 0);
        public Dictionary<string, List<Dictionary<string, object>>> Answers = new Dictionary<string, List<Dictionary<string, object>>>();
        public Dictionary<string, object> Keys = new Dictionary<string, object>();
        public Dictionary<string, string[]> Folders = new Dictionary<string, string[]>();
        public Func<string, string, string> OnRun = (p, a) => "";
        public Dictionary<string, List<Record>> Lists = new Dictionary<string, List<Record>>();
        public List<ScreenMode> ScreenList = new List<ScreenMode>();
        public string Dx = "12_2", Plug = "Online";
        public int Virus = 0;
        public List<RunningProgram> First = new List<RunningProgram>(), Second = new List<RunningProgram>();
        public bool Broken = false;
        public List<string> Asked = new List<string>();
        int looks;

        void Check(string what) { Asked.Add(what); if (Broken) throw new InvalidOperationException(); }

        public List<Row> Ask(string what, string fields, string where, string space)
        {
            Check(what + "|" + fields + "|" + where);
            List<Dictionary<string, object>> found;
            if (!Answers.TryGetValue(what + (where == null ? "" : "?" + where), out found) && !Answers.TryGetValue(what, out found)) return new List<Row>();
            // Gives back only what was asked for, like the real one.
            var wanted = fields.Split(',').Select(f => f.Trim()).ToList();
            return found.Select(f => new Row(f.Where(p => wanted.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value))).ToList();
        }
        object IWindows.Registry(string path, string name) { Check(path); object v; return Keys.TryGetValue(path + "|" + name, out v) ? v : null; }
        public string[] RegistryFolders(string path) { Check(path); string[] f; return Folders.TryGetValue(path, out f) ? f : new string[0]; }
        public string Run(string program, string arguments) { Check(program + " " + arguments); return OnRun(program, arguments); }
        public List<Record> Records(string list, string source, int[] ids, int[] levels)
        {
            Check(list + "/" + source);
            List<Record> r;
            return Lists.TryGetValue(source, out r) ? r.Where(x => ids == null || ids.Contains(x.Id)).OrderByDescending(x => x.When).Take(2000).ToList() : new List<Record>();
        }
        public string PowerPlug() { return Plug; }
        public List<ScreenMode> Screens() { Check("screens"); return ScreenList; }
        public string DirectX12() { Check("dx"); return Dx; }
        public Func<MemoryLeft> OnMemory = () => new MemoryLeft { Free = 12.4 * Text.GB, Promise = 20 * Text.GB };
        public MemoryLeft MemoryLeft() { Check("memory"); return OnMemory(); }
        public int WindowsHeat = 47;
        public int CardHeat(string maker, int bus) { Check("heat " + maker + " " + bus); return WindowsHeat; }

        // ---- NVIDIA'S TOOL ----
        /// <summary>The NVIDIA cards, each with what the tool says about them. A field that isn't here is [N/A], like on a real card.</summary>
        public List<Dictionary<string, string>> NvidiaCards = new List<Dictionary<string, string>>();
        public static Dictionary<string, string> NvidiaCard(string bus, string name, int mb, string more = "")
        {
            var card = new Dictionary<string, string> { { "pci.bus_id", "00000000:" + bus + ":00.0" }, { "name", name }, { "memory.total", mb.ToString() }, { "display_active", "Disabled" }, { "bar1", "16384" } };
            foreach (var pair in more.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) card[pair.Split('=')[0]] = pair.Split('=')[1];
            return card;
        }

        /// <summary>Answers like the real tool: every card, or only the one after --id.</summary>
        public string Nvidia(string arguments)
        {
            var id = Regex.Match(arguments, "--id=(\\S+)"); var fields = Regex.Match(arguments, "--query-gpu=(\\S+)");
            var cards = NvidiaCards.Where(c => !id.Success || c["pci.bus_id"] == id.Groups[1].Value).ToList();
            if (cards.Count == 0) return "No devices were found\r\n";
            if (!fields.Success) return string.Concat(cards.Select(c => "    BAR1 Memory Usage\n        Total                             : " + c["bar1"] + " MiB\n"));
            string value;
            return string.Concat(cards.Select(c => string.Join(", ", fields.Groups[1].Value.Split(',').Select(f => c.TryGetValue(f, out value) ? value : "[N/A]")) + "\r\n"));
        }

        /// <summary>What happens when the card has to draw. Look number 1 is the first one after it started.</summary>
        public Action<int> OnDraw = look => { };
        public string DrawTrouble = ""; public bool DrawStuck = false; public int DrawBus = -99;
        class PretendWork : CardWork
        {
            readonly FakeWindows win; readonly System.Threading.Timer timer; int look;
            public PretendWork(FakeWindows win) { this.win = win; Trouble = win.DrawTrouble; win.OnDraw(1); timer = new System.Threading.Timer(o => { if (!win.DrawStuck) Pictures++; win.OnDraw(++look); }, null, 1, 5); }
            public override void Dispose() { timer.Dispose(); }
        }
        public CardWork Draw(int bus) { Check("draw " + bus); DrawBus = bus; return new PretendWork(this); }
        public int VirusProtection() { Check("virus"); return Virus; }
        public List<RunningProgram> Programs() { Check("programs"); return looks++ % 2 == 0 ? First : Second; }
        public void Wait(int milliseconds) { }
        public DateTime Now { get { return Today; } }

        static Dictionary<string, object> D(params object[] pairs) { var d = new Dictionary<string, object>(); for (var i = 0; i < pairs.Length; i += 2) d[(string)pairs[i]] = pairs[i + 1]; return d; }
        static List<Dictionary<string, object>> L(params Dictionary<string, object>[] rows) { return rows.ToList(); }
        public void Add(string source, int id, int count, DateTime last, double minutesApart, params string[] values)
        {
            if (!Lists.ContainsKey(source)) Lists[source] = new List<Record>();
            for (var i = 0; i < count; i++) Lists[source].Add(new Record { Id = id, When = last.AddMinutes(-minutesApart * i), Values = values });
        }

        /// <summary>A normal gaming PC with a few things wrong.</summary>
        public static FakeWindows Gamer()
        {
            const string cards = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
            var w = new FakeWindows();
            var a = w.Answers;
            a["Win32_ComputerSystem"] = L(D("PCSystemType", 1));
            a["Win32_OperatingSystem"] = L(D("Caption", "Microsoft Windows 11 Pro", "BuildNumber", "22631", "LastBootUpTime", w.Today.AddDays(-9), "FreePhysicalMemory", 12.4 * Text.GB / 1024, "TotalVisibleMemorySize", 31.8 * Text.GB / 1024));
            a["Win32_BaseBoard"] = L(D("Manufacturer", "Micro-Star International Co., Ltd.", "Product", "PRO Z790-A WIFI (MS-7E07)"));
            a["Win32_BIOS"] = L(D("SMBIOSBIOSVersion", "A.G0", "ReleaseDate", new DateTime(2025, 4, 8)));
            a["Win32_Processor"] = L(D("Name", "13th Gen Intel(R) Core(TM) i7-13700K  ", "NumberOfCores", 16, "NumberOfLogicalProcessors", 24, "LoadPercentage", 7, "MaxClockSpeed", 3400));
            a["Win32_VideoController"] = L(D("Name", "Parsec Virtual Display Adapter", "DriverVersion", "0.45.0.0", "PNPDeviceID", @"ROOT\DISPLAY\0000"), D("Name", "NVIDIA GeForce RTX 4070", "DriverVersion", "32.0.16.1742", "DriverDate", new DateTime(2026, 7, 2), "PNPDeviceID", @"PCI\VEN_10DE&DEV_2786"), D("Name", "Intel(R) UHD Graphics 770", "DriverVersion", "32.0.101.7088", "PNPDeviceID", @"PCI\VEN_8086&DEV_A780"));
            w.Folders[cards] = new[] { "0000", "0001", "Properties" };
            w.Keys[cards + @"\0000|DriverDesc"] = "NVIDIA GeForce RTX 4070"; w.Keys[cards + @"\0000|HardwareInformation.qwMemorySize"] = (long)(12 * Text.GB); w.Keys[cards + @"\0001|DriverDesc"] = "Intel(R) UHD Graphics 770";
            w.Keys[@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion|DisplayVersion"] = "23H2"; w.Keys[@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion|EditionID"] = "Professional";
            w.Keys[@"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers|HwSchMode"] = 1;
            a["Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory"] = L(D("DedicatedUsage", 1.5 * Text.GB));
            a["Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine"] = L(D("Name", "pid_1_luid_A_phys_0_eng_0_engtype_3D", "UtilizationPercentage", 5), D("Name", "pid_22_luid_A_phys_0_eng_0_engtype_3D", "UtilizationPercentage", 6), D("Name", "pid_1_luid_B_phys_0_eng_0_engtype_3D", "UtilizationPercentage", 3));
            w.NvidiaCards.Add(NvidiaCard("01", "NVIDIA GeForce RTX 4070", 12282, "display_active=Enabled;memory.free=9000;memory.used=2900;temperature.gpu=71;clocks.gr=2610;clocks_event_reasons.active=0x0000000000000004;pcie.link.width.current=1;pcie.link.width.max=16;pcie.link.gen.current=1;pcie.link.gen.max=4;pstate=P8;utilization.gpu=3"));
            w.OnRun = (p, x) => p.StartsWith("powercfg") ? "Power Scheme GUID: 381b4222  (Balanced)" : w.Nvidia(x);
            w.OnDraw = look => { var card = w.NvidiaCards[0]; card["pstate"] = "P0"; card["utilization.gpu"] = "93"; card["pcie.link.gen.current"] = "4"; };
            a["Win32_PhysicalMemory"] = L(D("Capacity", 16 * Text.GB, "SMBIOSMemoryType", 34, "ConfiguredClockSpeed", 4800, "PartNumber", "F5-6000J3038F16G  "), D("Capacity", 16 * Text.GB, "SMBIOSMemoryType", 34, "ConfiguredClockSpeed", 4800, "PartNumber", "F5-6000J3038F16G  "));
            a["Win32_PageFileUsage"] = L(D("Name", @"C:\pagefile.sys", "AllocatedBaseSize", 8192, "CurrentUsage", 300));
            a["MSFT_PhysicalDisk"] = L(D("DeviceId", "0", "FriendlyName", "Samsung SSD 970 EVO Plus 2TB ", "MediaType", 4, "BusType", 17, "Size", 1863 * Text.GB, "HealthStatus", 0), D("DeviceId", "1", "FriendlyName", "WDC WD10EZEX", "MediaType", 3, "BusType", 11, "Size", 931.5 * Text.GB, "HealthStatus", 0));
            a["Win32_LogicalDisk"] = L(D("DeviceID", "C:", "Size", 1862.1 * Text.GB, "FreeSpace", 38.4 * Text.GB), D("DeviceID", "D:", "Size", 931 * Text.GB, "FreeSpace", 520 * Text.GB));
            Func<int, string, Dictionary<string, object>> place = (disk, letter) => D("Antecedent", "\\\\SECRETPC\\root\\cimv2:Win32_DiskPartition.DeviceID=\"Disk #" + disk + ", Partition #1\"", "Dependent", "\\\\SECRETPC\\root\\cimv2:Win32_LogicalDisk.DeviceID=\"" + letter + "\"");
            a["Win32_LogicalDiskToPartition"] = L(place(0, "C:"), place(1, "D:"));
            w.ScreenList.Add(new ScreenMode { Wide = 2560, Tall = 1440, Hz = 60, MostHz = 144, Main = true }); w.ScreenList.Add(new ScreenMode { Wide = 1920, Tall = 1080, Hz = 60, MostHz = 60 });
            a["Win32_PnPEntity?PNPClass='HIDClass'"] = L(D("HardwareID", new[] { @"HID\VID_045E&PID_02FF&IG_00", "HID_DEVICE_SYSTEM_GAME" }));
            a["Win32_PnPEntity?ConfigManagerErrorCode <> 0"] = L(D("Name", "CMDFU", "PNPClass", "", "ConfigManagerErrorCode", 28), D("Name", "Secret Printer", "PNPClass", "Printer", "ConfigManagerErrorCode", 10));
            a["Win32_PerfFormattedData_Counters_ProcessorInformation"] = L(D("PercentProcessorPerformance", 118));
            var day = new DateTime(2026, 12, 8, 20, 0, 0);
            w.Add("Display", 4101, 4, day, 1500); w.Add("nvlddmkm", 153, 135, day, 0.02); w.Add("nvlddmkm", 153, 60, day.AddDays(-4), 0.02);
            w.Add("disk", 153, 3, new DateTime(2026, 12, 19), 0.1); w.Add("Microsoft-Windows-WindowsUpdateClient", 20, 2, new DateTime(2026, 12, 11), 3000); w.Add("Service Control Manager", 7031, 5, new DateTime(2026, 12, 20), 900);
            w.Add("Microsoft-Windows-WER-SystemErrorReporting", 1001, 1, new DateTime(2026, 12, 8, 21, 0, 0), 1, "0x00000116 (0xffffb58a, 0xfffff800)", "C:\\WINDOWS\\Minidump\\120826-01.dmp"); w.Add("Microsoft-Windows-Kernel-Power", 41, 1, new DateTime(2026, 12, 8, 20, 58, 0), 1, "278");
            w.Add("Application Error", 1000, 15, new DateTime(2026, 12, 18), 700, "blender.exe", "1", "2", "nvwgf2umx.dll"); w.Add("Application Error", 1000, 2, new DateTime(2026, 12, 2), 700, "Discord.exe", "1", "2", "ntdll.dll"); w.Add("Application Hang", 1002, 1, new DateTime(2026, 12, 21), 1, "explorer.exe");
            foreach (var p in new[] { Tuple.Create("chrome", 2.2, 0.4), Tuple.Create("Discord", 0.6, 0.1), Tuple.Create("steam", 0.2, 0.0), Tuple.Create("svchost", 1.0, 0.3) })
            {
                w.First.Add(new RunningProgram { Id = w.First.Count + 1, Name = p.Item1, HasWindow = true, Bytes = p.Item2 * Text.GB, CpuSeconds = 10 });
                w.Second.Add(new RunningProgram { Id = w.Second.Count + 1, Name = p.Item1, HasWindow = true, Bytes = p.Item2 * Text.GB, CpuSeconds = 10 + p.Item3 });
            }
            return w;
        }

        public static readonly string[] DeepLines = { "drive\tSamsung SSD 970 EVO Plus 2TB\t4\t41\t68\t9120\t0\t0", "drive\tWDC WD10EZEX\t-\t33\t0\t31877\t2\t0", "dump\tmini\t1\t2026-12-08", "dump\tfull\t1\t2026-12-08", "dump\tlive:WATCHDOG\t3\t2026-09-01", "boot\t48\t2026-12-15\t41", "score\t6.4\t2026-12-23", "files\trepair" };
    }
}
