using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    enum Level { Easy, Care, Ask }

    class Link { public string Name, Address; public Link(string name, string address) { Name = name; Address = address; } }

    class Step
    {
        public Level Level; public string Title, Why; public List<string> How; public List<Link> Links;
        public string LevelWord { get { return Level == Level.Easy ? "EASY" : Level == Level.Care ? "TAKE CARE" : "ASK FIRST"; } }
        public string LevelColor { get { return Level == Level.Easy ? "green" : Level == Level.Care ? "gold" : "red"; } }
    }

    class Stage { public string Title, Color, IfEmpty; public List<Step> Steps = new List<Step>(); }

    /// <summary>
    /// Turns the readings and test results into steps, with simple rules. It reads nothing extra and changes nothing.
    /// Every step is something the person does by hand, or doesn't.
    /// </summary>
    class TuneUp
    {
        public readonly Stage Fix = new Stage { Title = "Fix first", Color = "red", IfEmpty = "Nothing to fix. Nice!" };
        public readonly Stage Update = new Stage { Title = "Then update", Color = "gold", IfEmpty = "You're up to date." };
        public readonly Stage Tune = new Stage { Title = "Then tune", Color = "blue", IfEmpty = "Your settings already look good." };
        public readonly Stage Buy = new Stage { Title = "Only if you want to spend money", Color = "dim", IfEmpty = "" };
        public readonly List<string> Good = new List<string>();
        public IEnumerable<Stage> Stages { get { return new[] { Fix, Update, Tune, Buy }; } }

        // The only addresses this app ever offers in the steps. They open in the browser, and only when clicked.
        static readonly Dictionary<string, Link> Sites = new Dictionary<string, Link>
        {
            { "nvidia", new Link("NVIDIA drivers", "https://www.nvidia.com/en-us/drivers/") }, { "amd", new Link("AMD drivers", "https://www.amd.com/en/support/download/drivers.html") },
            { "intel", new Link("Intel drivers", "https://www.intel.com/content/www/us/en/download-center/home.html") }, { "windows", new Link("Windows 11 from Microsoft", "https://www.microsoft.com/software-download/windows11") },
            { "key", new Link("Your BitLocker key", "https://aka.ms/myrecoverykey") }, { "chip", new Link("Intel's page about it", "https://www.intel.com/content/www/us/en/support/articles/000102331/processors.html") },
            { "ASUS", new Link("ASUS support", "https://www.asus.com/support/") }, { "MSI", new Link("MSI support", "https://www.msi.com/support") }, { "Gigabyte", new Link("Gigabyte support", "https://www.gigabyte.com/Support") },
            { "ASRock", new Link("ASRock support", "https://www.asrock.com/support/index.asp") }, { "Dell", new Link("Dell support", "https://www.dell.com/support/home/") }, { "HP", new Link("HP support", "https://support.hp.com/") },
            { "Lenovo", new Link("Lenovo support", "https://support.lenovo.com/") }, { "Acer", new Link("Acer support", "https://www.acer.com/support") }
        };

        static readonly KeyValuePair<string, string>[] Makers =
        {
            new KeyValuePair<string, string>("ASUS", "ASUS"), new KeyValuePair<string, string>("MSI", "Micro-Star|MSI"), new KeyValuePair<string, string>("Gigabyte", "Gigabyte"),
            new KeyValuePair<string, string>("ASRock", "ASRock"), new KeyValuePair<string, string>("Dell", "Dell|Alienware"), new KeyValuePair<string, string>("HP", "^(HP|Hewlett)"),
            new KeyValuePair<string, string>("Lenovo", "Lenovo"), new KeyValuePair<string, string>("Acer", "Acer")
        };

        static bool Is(string text, string pattern) { return Regex.IsMatch(text ?? "", pattern, RegexOptions.IgnoreCase); }
        static DateTime Day(string day) { return DateTime.ParseExact(day, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
        static string[] How(params string[] steps) { return steps.Where(s => s != null).ToArray(); }

        static void Add(Stage stage, Level level, string title, string why, string[] how, params string[] links)
        {
            stage.Steps.Add(new Step { Level = level, Title = title, Why = why, How = how.ToList(), Links = links.Where(l => l != null).Select(l => Sites[l]).ToList() });
        }

        public TuneUp(Pc pc, Func<string, Outcome> result, DateTime today)
        {
            Outcome slot = result("slot"), gpu = result("gpu"), ram = result("ram"), cpu = result("cpu");
            Func<Outcome, bool> bad = o => o == Outcome.Mistakes || o == Outcome.Crashed;
            int blue = pc.Crash("Blue screens"), faults = pc.Crash("Hardware errors"), off = pc.Crash("Sudden power-offs or resets");
            var driverTrouble = pc.Crash("Graphics driver restarts") + pc.Crash("NVIDIA driver errors") + pc.Crash("Graphics and driver freezes") + pc.Error("amd-driver");
            var names = pc.CardNames;
            var shaky = bad(ram) || bad(cpu) || pc.Error("memory-bad") > 0 || blue > 0 || faults > 0;
            // Intel's 13th and 14th gen desktop chips have a known problem that a BIOS update prevents.
            var chip = Is(pc.Cpu, @"i[579]-1[34]\d{3}(?![HUP\d])") && !pc.Laptop;
            var chipLink = chip ? "chip" : null;
            var maker = Makers.FirstOrDefault(m => Is(pc.Board, m.Value)).Key;

            // ---- 1. FIX FIRST ----
            if (pc.Virus == "off") Add(Fix, Level.Easy, "Turn your virus protection back on", "Windows says it's off or out of date. That doesn't mean you have a virus.", How("Search Windows for \"Windows Security\" and open Virus & threat protection.", "Turn it on, then run a quick scan. It's free and already on your PC.", "If you use another brand and it ran out, renew it or uninstall it first."));
            foreach (var disk in pc.Disks.Where(d => d.Health == "Warning" || d.Health == "Unhealthy"))
                Add(Fix, Level.Care, "Back up your drive " + disk.Name, "Windows says this drive has a problem, and a failing drive can stop working without a warning.", How("Copy anything important to another drive or the cloud today.", "Then look at replacing it."));
            foreach (var disk in pc.Wear.Where(d => d.Errors > 0 || d.Wear >= 90))
                Add(Fix, Level.Care, "Back up your drive " + disk.Name, disk.Wear >= 90 ? "It says " + disk.Wear + "% of its life is used up." : "It had errors it couldn't fix (" + disk.Errors + "). One can be old news, but it's worth being safe.", How("Copy anything important to another drive or the cloud today.", disk.Wear >= 90 ? "Then look at replacing it." : "Look again in a week. If the number went up, replace the drive."));
            if (pc.Error("drive") > 0) Add(Fix, Level.Care, "Check on your drives", "Windows listed " + pc.Error("drive") + " drive problem" + (pc.Error("drive") > 1 ? "s" : "") + " in the last 30 days, like slow answers or bad spots.", How("Back up anything important first.", "Desktop PC? With it off and unplugged, push the drive's cables in all the way.", "Search Windows for \"cmd\", right-click it, pick Run as administrator, type chkdsk and press Enter. That only looks, it doesn't change anything."));
            if (bad(gpu)) Add(Fix, Level.Ask, "Sort out your graphics card", "It made mistakes or crashed in the memory test. That can cause crashes, odd colors and black screens in any game.", How("If you overclock it, set it back to normal in that program.", "Get a fresh driver (see the update steps), then run this test again.", "Still mistakes? The card may be failing. Check if it's still under warranty before you spend money.", "Tell the dev either way, so your crashes don't get blamed on the game."));
            if (pc.BadLink) Add(Fix, Level.Ask, "Check how your graphics card is plugged in", "It stayed at " + pc.Lanes + " lanes while it was working, which can really slow games down. That doesn't mean the card is bad. It's often the connection, and sometimes a setting.",
                How("Run the card slot test once more first, to be sure.", "Look in your motherboard's manual: some slots share their lanes with an M.2 drive or another slot, and only one slot is the full-speed one.", "Look in your BIOS if the slot is set to x1, x4 or Gen 1. Auto is the normal setting.",
                    "Ask the dev, or someone who knows PCs, before you open it up. Then, with the PC off and unplugged: take the card out, look for dust in the slot, and push it back in until it clicks.", "If it uses a riser cable, try it without one.", "Run the card slot test again. It should say 16 lanes, or 8."));
            var dust = "Turn the PC off and unplug it. Then blow the dust out of the " + (pc.Laptop ? "vents." : "card, the case and its filters.");
            if (gpu == Outcome.Hot || pc.CardSlowed == Slowed.Heat)
                Add(Fix, Level.Easy, "Cool your graphics card down", (gpu == Outcome.Hot ? "It reached " + Settings.GpuLimit + " C or more." : "It slowed itself down in the test because of heat.") + " That's how it protects itself, and it costs you FPS.",
                    pc.Laptop ? How("Put your laptop on something hard and flat, and lift the back a little.", dust, "Still hot, and a few years old? The paste inside may have dried out. A repair shop can replace it.", "Run this test again and compare.")
                    : How("Fans: look inside while a game runs. All of the card's fans should spin. Don't touch them.", dust, "Air: keep the case away from walls, and check that air can get in at the front and out at the back.",
                        "Water-cooled card? Its pump has to run too, and the radiator's fans.", "Still hot, and a few years old? The paste and pads inside may have dried out. Check your warranty first, then ask someone who's done it.", "Run this test again and compare."));
            if (bad(ram)) Add(Fix, Level.Care, "Sort out your memory", "Something came back different from what was written. That causes random crashes, and can damage files.", How("If XMP or EXPO is on in your BIOS, turn it off. Then run this test again.", "Search Windows for \"Windows Memory Diagnostic\" and pick Restart now. It checks everything, before Windows starts.", "Still mistakes? Test one stick at a time to find the bad one. Many brands have a lifetime warranty."));
            else if (pc.Error("memory-bad") > 0) Add(Fix, Level.Care, "Sort out your memory", "Windows' own memory test found mistakes in the last 30 days. Bad memory causes random crashes, and can damage files.", How("If XMP or EXPO is on in your BIOS, turn it off. Then search Windows for \"Windows Memory Diagnostic\" and run it again.", "Still mistakes? Test one stick at a time to find the bad one. Many brands have a lifetime warranty."));
            if (bad(cpu)) Add(Fix, Level.Care, "Sort out your processor", "It made a mistake or crashed while it worked hard. That's usually an overclock, an undervolt or an old BIOS.", How("If you overclocked or undervolted it, load the default settings in your BIOS.", "Update your BIOS (see the update steps), then run this test again.", chip ? "Still mistakes? Some 13th and 14th gen Intel chips wear out early. Intel added 2 years of warranty for that." : "Still mistakes? Ask the dev for help. It can also be the memory or the power supply."), chipLink);
            var sure = cpu == Outcome.Hot || cpu == Outcome.Slow || pc.CpuSlowed == Slowed.Heat;
            if (sure || pc.CpuSlowed == Slowed.Maybe)
                Add(Fix, Level.Easy, sure ? "Cool your processor down" : "Check your processor's cooling", sure ? "It slowed itself down while it worked hard. That's how it protects itself, and it costs you speed." : "It lost speed while it worked hard. That's heat or a power limit, and Windows can't tell which. A power limit is normal on many PCs, so just check the easy things.",
                    pc.Laptop ? How("Put your laptop on something hard and flat, lift the back a little, and plug it in.", dust, "Still hot, and a few years old? The paste inside may have dried out. A repair shop can replace it.", "Run this test again and compare.")
                    : How("Air cooler? Its fan should spin, and the cooler shouldn't wobble.", "Water cooler (AIO)? The pump has to run. Your BIOS shows its speed, often as AIO PUMP or CPU FAN, and it shouldn't be 0. Its radiator fans should spin too.", dust,
                        "Not touched in 4 or 5 years? Fresh thermal paste can help a lot. Ask someone who's done it.", "Just built? Check that the plastic film is off the bottom of the cooler.", "The free program HWiNFO shows the real temperature. Under about 90 C while this test runs is fine."));
            if (off > 0) Add(Fix, Level.Easy, "Find out why it turned off (" + off + " in 30 days)", "Your PC lost power or reset without shutting down.", How("Was it a power cut, or you holding the power button? Then you're fine.", "If not, check that the power cables are pushed in all the way, and look for dust and heat.", "If it happens in games, the power supply could be too weak or worn out. Tell the dev."));
            if (blue > 0 || faults > 0) Add(Fix, Level.Care, "Look into your crashes", "In the last 30 days, Windows listed " + string.Join(" and ", new[] { blue > 0 ? Text.Many(blue, "blue screen") : "", faults > 0 ? Text.Many(faults, "hardware error") : "" }.Where(w => w != "")) + ".", How("Turn off any overclock, and turn off XMP or EXPO for a week.", "Do the update steps below.", "If it keeps happening, run the memory and processor tests here, and tell the dev what they say."));
            if (pc.WindowsFiles == "repair" || pc.WindowsFiles == "broken") Add(Fix, Level.Care, "Repair Windows' own files", "Windows says some of its own files are damaged. That can cause crashes and failed updates.", How("Search Windows for \"cmd\", right-click it and pick Run as administrator.", "Type  DISM /Online /Cleanup-Image /RestoreHealth  and press Enter. It can take 20 minutes.", "Then type  sfc /scannow  and press Enter. Restart when it's done."));
            foreach (var volume in pc.Volumes.Where(v => v.Free >= 0 && v.Free < 100 * Text.GB && v.Free / v.Size < 0.1))
                Add(Fix, Level.Easy, "Make room on drive " + volume.Letter, "Only " + Text.Size(volume.Free) + " of " + Text.Size(volume.Size) + " is free. Windows and games slow down, or fail to update, when space runs out.", How("Open Settings, System, Storage, then Cleanup recommendations.", "Uninstall games you don't play, and move big files to another drive."));
            if (pc.RamFull) Add(Fix, Level.Easy, "Free up some memory", "Almost all of your RAM was in use, with only " + Text.Size(pc.RamFree) + " free.", How("Close programs you don't need before you play.", "In Settings, Apps, Startup, turn off what doesn't need to start with Windows."));
            else if (pc.Error("memory-full") > 0) Add(Fix, Level.Easy, "Stop Windows from running out of memory", "It ran out " + pc.Error("memory-full") + " time" + (pc.Error("memory-full") > 1 ? "s" : "") + " in the last 30 days. Games usually crash when that happens.", How("Close programs you don't need before you play.", "Keep at least 30 GB free on the drive Windows is on, so it can make its paging file bigger."));
            foreach (var device in pc.Broken) Add(Fix, Level.Easy, "Check this device: " + device, "Windows says it has a problem.", How("If you use it, unplug it and plug it back in.", "If that doesn't help, reinstall its driver. If you don't use it, ignore this."));

            // ---- 2. UPDATE ----
            if (pc.Restart >= 7) Add(Update, Level.Easy, "Restart your PC", "It hasn't fully restarted in " + pc.Restart + " days.", How("Pick Restart, not Shut down. On most PCs, only Restart really starts fresh."));
            var windows = pc.Support;
            if (windows.Maybe) Add(Update, Level.Care, "Check if your Windows 10 still gets security updates", "The normal ones stopped on " + windows.Ends + ". Microsoft gives free extra ones until 2027-10-12, but only to people who sign up.", How("Open Settings, Windows Update. If it offers to enroll in Extended Security Updates, that's the free way to stay on Windows 10.", "Or move on: that same page says if your PC can get Windows 11 for free. Back up anything important first."), "windows");
            else if (windows.Over) Add(Update, Level.Care, pc.Build >= 22000 ? "Get a newer version of Windows 11" : "Move on from this version of Windows 10", "Yours stopped getting security updates on " + windows.Ends + ", so newly found holes in it stay open. Games and this tester still work, so it's your call.", How("Back up anything important first. It keeps your files and programs, but be safe.", "Open Settings, Windows Update, Check for updates, and install the newest version it offers.", "Not offered? Use the Installation Assistant on Microsoft's own page."), "windows");
            else Add(Update, Level.Easy, "Update Windows", windows.Ends != "" ? "Yours gets security updates until " + windows.Ends + ". This just makes sure you have the latest." : "This makes sure you have the latest fixes.", How("Save your work, then open Settings, Windows Update, and pick Check for updates.", "Install what it finds, restart, and check once more."));
            // One or two are normal, and Windows gets those by itself.
            if (pc.Error("updates") >= 3) Add(Update, Level.Care, "Find out why Windows updates fail", "Windows listed " + pc.Error("updates") + " failed tries in the last 30 days. That's often one update that gets stuck again and again.",
                How("Open Settings, Windows Update, Update history. If the same one keeps failing, write down its name and the code that starts with 0x.", "Restart your PC, then try again. Keep at least 20 GB free on the drive Windows is on.",
                    "Still failing? Search Windows for \"troubleshoot settings\", open Other troubleshooters and run the one for Windows Update.", pc.WindowsFiles == "repair" || pc.WindowsFiles == "broken" ? "Do the step \"Repair Windows' own files\" first. Damaged files can cause this." : "Still stuck? Tell the dev the code."));
            var card = pc.Cards.FirstOrDefault();
            if (card != null)
            {
                var brand = Is(names, "NVIDIA") ? "nvidia" : Is(names, "AMD|Radeon") ? "amd" : Is(names, "Intel") ? "intel" : null;
                var old = card.Date.HasValue ? Math.Floor((today - card.Date.Value).TotalDays) : -1;
                var age = "You have " + card.Driver + (card.Date.HasValue ? ", from " + Text.Day(card.Date.Value) : "") + ".";
                var clean = brand == "nvidia" && (driverTrouble > 0 || bad(gpu));
                if (old >= 0 && old <= 45 && !clean) Good.Add("Your graphics driver is recent (" + Text.Day(card.Date.Value) + ").");
                else Add(Update, Level.Easy, "Get a fresh graphics driver",
                    driverTrouble > 0 ? age + " Windows listed " + driverTrouble + " graphics driver problem" + (driverTrouble > 1 ? "s" : "") + " in the last 30 days, and a fresh driver often fixes that."
                        : Support.OldCard(card.Name) ? age + " Your card doesn't get new game drivers anymore, but NVIDIA still fixes security holes in them until October 2028. So take the newest one there is for it. New games can run worse on it over time."
                        : old > 90 ? age + " That's about " + Math.Round(old / 30) + " months old. New games often need a newer one." : age + " Check if there's a newer one.",
                    How(pc.Laptop ? "Try your laptop maker's support page first. If theirs is old, use the page below." : null,
                        "Go to the page below, pick your card (" + Regex.Replace(card.Name, @"\((R|TM)\)", "", RegexOptions.IgnoreCase) + ") and download the newest driver.",
                        clean ? "In the installer pick Custom, then tick \"Perform a clean installation\". It resets your NVIDIA settings." : null,
                        "Your screen may flash or go black for a few seconds. That's normal. Restart when it's done."), brand);
            }
            if (pc.Bios.HasValue)
            {
                var bios = pc.Bios.Value;
                var when = Text.Day(bios);
                string reason = null;
                if (chip && bios < Day("2025-05-01")) reason = "Some 13th and 14th gen Intel desktop chips can slowly damage themselves with an older BIOS. Intel says to have one with \"microcode 0x12F\" or newer. Yours is probably from before that fix.";
                else if (bad(cpu)) reason = "Your processor made mistakes in the test, and a newer BIOS can fix that.";
                else if (Is(pc.Cpu, @"Ryzen \d 7\d{3}") && !pc.Laptop && bios < Day("2023-06-01")) reason = "Early BIOS versions for Ryzen 7000 could give the processor too much power. Newer ones fixed that.";
                else if (pc.Bar == false && Is(names, @"RTX [3-9]0\d0") && bios < Day("2021-03-01")) reason = "Yours is from before Resizable BAR came out, so it probably doesn't have that setting. A newer one may add it.";
                if (reason != null) Add(Update, Level.Ask, "Update your BIOS", reason + " (Yours is dated " + when + ".)", How("Not sure? Ask the dev first. This is the one update that can stop a PC from starting if it's cut off halfway.", "Save your BitLocker key first, or Windows may lock you out until you have it.", "Go to your maker's support page and look up: " + pc.BoardName.Trim() + ". Follow their guide exactly.", "Never turn the PC off while it runs, and don't do it during a storm.", "It resets your BIOS settings, so turn XMP or EXPO back on after."), maker, "key", chipLink);
                else if ((today - bios).TotalDays / 365.25 >= 3) Good.Add("Your BIOS is from " + when + ". That's old, but if everything works, leave it. A BIOS update is only worth it when it fixes something you have.");
                else Good.Add("Your BIOS is fairly new (" + when + "), so leave it alone.");
            }

            // ---- 3. TUNE ----
            foreach (var screen in pc.SlowScreens) Add(Tune, Level.Easy, "Run your monitor at full speed", "One is set to " + screen + ". You paid for those.", How("Right-click your desktop, then pick Display settings, Advanced display.", "Choose the right screen at the top, then the highest refresh rate.", "If it isn't listed, try the cable that came with the monitor."));
            if (pc.Laptop) Add(Tune, Level.Easy, "Plug your laptop in when you play", "Games run a lot slower on battery.", How("If your laptop has a performance mode, turn that on too."));
            if (Is(pc.Power, "power saver")) Add(Tune, Level.Easy, "Stop saving power while you play", "Your PC is set to save power, which slows games down.", How("Search Windows for \"Choose a power plan\" and pick Balanced or High performance."));
            if (pc.GameModeOff) Add(Tune, Level.Easy, "Turn Game Mode on", "It keeps Windows from doing other work while you play.", How("Open Settings, Gaming, Game Mode, and turn it on."));
            if (pc.Recording) Add(Tune, Level.Easy, "Turn off background recording", "Windows is recording your games all the time, which can cost some FPS.", How("If you don't use those clips, turn it off in Settings, Gaming, Captures."));
            if (pc.FrameGen && pc.HagsOff) Add(Tune, Level.Easy, "Turn on graphics scheduling (HAGS)", "DLSS frame gen needs it.", How("Search Windows for \"Graphics settings\", turn on Hardware-accelerated GPU scheduling, then restart."));
            if (pc.VrrOff) Add(Tune, Level.Easy, "Turn on variable refresh rate", "If your monitor has G-Sync or FreeSync, games look smoother with it.", How("Search Windows for \"Graphics settings\" and turn on Variable refresh rate. No such switch? Your screen doesn't have it."));
            var hungry = pc.Programs.Where(p => p.Bytes >= 500 * Text.MB).Take(3).Select(p => p.Name + " (" + Text.Size(p.Bytes) + ")").ToList();
            if (hungry.Count > 0) Add(Tune, Level.Easy, "Close the hungry programs before you play", "These were using the most memory: " + string.Join(", ", hungry) + ".", How("Save your work, then close the ones you don't need while you play."));
            var slowRam = (pc.RamMade > 0 && pc.RamSpeed < pc.RamMade - 100) || (pc.RamMade == 0 && ((pc.RamType == "DDR4" && pc.RamSpeed < 2900) || (pc.RamType == "DDR5" && pc.RamSpeed < 5200)));
            if (slowRam && !pc.Laptop && pc.RamSpeed > 0)
            {
                if (shaky) Good.Add("Your memory may be able to run faster, but leave that until the crashes or mistakes above are gone.");
                else Add(Tune, Level.Care, "See if your memory can run faster", pc.RamMade > 0 ? "It looks like it was sold as " + pc.RamMade + " MT/s, but it's running at " + pc.RamSpeed + ". That can be a setting. It can also be your motherboard, your processor, or " + (pc.RamMixed ? "sticks that aren't the same kind" : "having four sticks") + ", and then it's as fast as it gets." : "It's running at " + pc.RamSpeed + " MT/s, which is on the slow side for " + pc.RamType + ". Check what speed it says on the box or your order.", How("Look up your motherboard's support page: it lists the memory speeds that work with it.", "Restart, and tap Delete or F2 to open your BIOS. If " + PcCheck.Profile(pc) + " is off, turn on profile 1. Save and restart.", "This makes your memory run faster than the basic standard, so it can cause crashes on some PCs. If it does, turn it back off.", "If the PC won't start, wait a few minutes. Most boards undo it by themselves after a few tries.", "Then run the memory test here again. If it makes mistakes, turn it back off."));
            }
            if (pc.AskSlot && slot == Outcome.Skipped) Add(Tune, Level.Easy, "Run the card slot test", "Your graphics card was using fewer lanes than it can. It was probably just resting. The test takes a few seconds and shows what it does at work.", How("On the first page, under \"Find weak parts\", tick Card slot."));
            if (pc.Bar == false && Is(names, @"RTX [3-9]0\d0") && !pc.Laptop) Add(Tune, Level.Ask, "Check Resizable BAR", "It looks like it's off. When it's on, the processor can reach all of your card's memory at once, which speeds up some games." + (pc.Bios < Day("2021-03-01") ? " You'll need the BIOS update first." : ""), How("Make sure first: open the NVIDIA Control Panel, click System Information at the bottom left, and look for Resizable BAR. If it says Yes, you're done.", "If it says No: in your BIOS, turn on Above 4G Decoding and Resizable BAR. CSM has to be off.", "If Windows doesn't start after that, go back and undo it.", "Can't find it? Your board may not have it, and that's okay."));
            if (pc.FewLanes && !pc.BadLink && !pc.Laptop) Add(Tune, Level.Ask, "Check which slot your graphics card is in", "It stayed at " + pc.Lanes + " lanes while it was working.", How("Your motherboard's manual says if that slot shares its lanes with an M.2 drive.", "If your motherboard has a full-size slot closer to the processor, that one is usually faster. If not, leave it."));
            var drives = pc.Disks.Where(d => d.Bus != "USB").ToList();
            bool spinning = drives.Any(d => d.Type == "HDD"), fast = drives.Any(d => d.Type == "SSD" || d.Bus == "NVMe");
            if (spinning && fast) Add(Tune, Level.Easy, "Keep your games on the SSD", "You have a fast drive and a slow spinning one. Games load much faster from the fast one.", How("Steam: right-click a game, Properties, Installed Files, Move install folder."));

            // ---- 4. ONLY IF YOU WANT TO SPEND MONEY ----
            if (pc.DirectX == "none" && pc.Cards.Count > 0) Add(Buy, Level.Ask, "A newer graphics card", "Yours doesn't support DirectX 12, so Anima and many newer games won't start.", How("Ask the dev before you buy anything. A used one can be enough."));
            if (spinning && !fast) Add(Buy, Level.Care, "An SSD", "You only have a spinning hard drive. This is the biggest jump you can buy for little money.", How("Even a small one for Windows and one or two games helps a lot."));
            if (pc.Ram > 0 && pc.Ram < 15) Add(Buy, Level.Care, "More memory", "You have " + Math.Round(pc.Ram) + " GB. 16 GB or more fits newer games better.", How("Check your motherboard or laptop's support page for the kind that fits."));
            else if (pc.Sticks == 1 && !pc.Laptop) Add(Buy, Level.Care, "A second stick of memory", "You have one stick. Two matching ones work together and are faster in games.", How("Buy the same model, or a set of two."));

            // ---- WHAT LOOKED FINE ----
            if (slot == Outcome.Passed) Good.Add("Your graphics card uses " + pc.Lanes + " lanes when it works.");
            if (gpu == Outcome.Passed) Good.Add("Graphics card memory test: no mistakes.");
            if (ram == Outcome.Passed) Good.Add("Memory (RAM) test: no mistakes.");
            if (cpu == Outcome.Passed) Good.Add("Processor test: no mistakes.");
            if (pc.Virus == "on") Good.Add("Your virus protection is working.");
            if (pc.Disks.Count > 0 && pc.Disks.All(d => d.Health == "Healthy")) Good.Add("All of your drives say they're healthy.");
            if (pc.Bar == true) Good.Add("Resizable BAR is on.");
            if (pc.WindowsFiles == "ok") Good.Add("Windows' own files look fine.");
            if (pc.Crashes.Count > 0 && pc.Crashes.Values.All(n => n == 0)) Good.Add("No crashes listed in the last 30 days.");
        }
    }
}
