using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AnimaTools
{
    class Card { public string Name = ""; public double Bytes; public string Driver = ""; public DateTime? Date; public bool BuiltIn; }
    class Disk { public string Name = ""; public string Type = ""; public string Bus = ""; public double Size; public string Health = ""; }
    class Volume { public string Letter = ""; public double Size; public double Free; }
    class OpenProgram { public string Name = ""; public double Bytes; public double Cpu; }
    class DriveWear { public string Name = ""; public int Wear = -1; public int Heat; public int HeatMax; public int Hours; public long BadReads; public long BadWrites; }

    /// <summary>Maybe means it lost speed, but nothing could say if that was heat or a power limit.</summary>
    enum Slowed { No, Maybe, Heat }

    /// <summary>What the readings found, kept as numbers and names for the score and the tune-up path.</summary>
    class Pc
    {
        public bool Laptop, Battery;
        public string Windows = ""; public int Build; public int? Restart;
        public string Board = "", BoardName = ""; public DateTime? Bios;
        public string Cpu = ""; public int Cores, Threads;
        public List<Card> Cards = new List<Card>();
        public string Lanes = ""; public bool FewLanes, BadLink;
        /// <summary>If heat slowed a part down in its test. That's only known after the test ran.</summary>
        public Slowed CardSlowed, CpuSlowed;
        public string DirectX = ""; public bool FrameGen; public double GpuFree;
        public double Ram; public string RamType = ""; public int RamSpeed, RamMade, Sticks; public double RamFree; public bool RamFull;
        public List<Disk> Disks = new List<Disk>();
        public List<Volume> Volumes = new List<Volume>();
        public int Wide, Hz; public List<string> SlowScreens = new List<string>();
        public bool? Bar; public bool HagsOff, GameModeOff, Recording, VrrOff; public string Power = "";
        /// <summary>How many problems of each kind. A kind that couldn't be read isn't in here.</summary>
        public Dictionary<string, int> Crashes = new Dictionary<string, int>();
        public List<string> Pads = new List<string>(), Broken = new List<string>();
        /// <summary>"on", "off", or empty if Windows didn't say.</summary>
        public string Virus = "";
        public List<OpenProgram> Programs = new List<OpenProgram>();

        // Only filled in by "Look deeper".
        /// <summary>Problems in Windows' lists that the tune-up path has a step for, like "drive" or "memory-full".</summary>
        public Dictionary<string, int> Errors = new Dictionary<string, int>();
        public List<DriveWear> Wear = new List<DriveWear>();
        public string WindowsFiles = "";   // "ok", "repair" or "broken"
        public int StartSeconds;

        public string CardNames { get { return string.Join(" ", Cards.Select(c => c.Name)); } }
        public int Crash(string kind) { int n; return Crashes.TryGetValue(kind, out n) ? n : 0; }
        public int Error(string kind) { int n; return Errors.TryGetValue(kind, out n) ? n : 0; }
    }

    /// <summary>One part of the report, like "Memory (RAM)", with the lines it found.</summary>
    class Part
    {
        public string Title = "", Why = "", What = "";
        /// <summary>Only the person at this PC sees it. It never goes in the report.</summary>
        public bool Private;
        /// <summary>Has names of programs in it, so it can be left out of the report.</summary>
        public bool CanHide;
        public List<string> Found = new List<string>();
        public Func<IEnumerable<string>> Read;
    }

    static class Text
    {
        public const double MB = 1048576, GB = 1073741824;

        public static string Size(double bytes)
        {
            return bytes < GB ? Math.Round(bytes / MB).ToString(CultureInfo.InvariantCulture) + " MB"
                              : Math.Round(bytes / GB, 1).ToString(CultureInfo.InvariantCulture) + " GB";
        }

        public static string Day(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        /// <summary>Drops hidden characters and cuts very long names, so a device name can't mess with the window or the file.</summary>
        public static string Clean(string text, int most = 200)
        {
            var kept = new string((text ?? "").Where(c => !IsHidden(c)).ToArray());
            return kept.Length > most ? kept.Substring(0, most) : kept;
        }

        /// <summary>"PASSED" becomes "Passed". The report shouts a little so it's quick to scan, the window doesn't.</summary>
        public static string Calm(string text) { return text.Length < 2 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1).ToLowerInvariant(); }

        static bool IsHidden(char c)
        {
            var kind = char.GetUnicodeCategory(c);
            return kind == UnicodeCategory.Control || kind == UnicodeCategory.Format || kind == UnicodeCategory.Surrogate
                || kind == UnicodeCategory.PrivateUse || kind == UnicodeCategory.OtherNotAssigned;
        }

        /// <summary>Keeps letters, numbers, spaces, - and _ so a nickname is safe in a file name.</summary>
        public static string Nickname(string text)
        {
            var kept = new string((text ?? "").Where(c => char.IsLetter(c) || char.GetUnicodeCategory(c) == UnicodeCategory.DecimalDigitNumber || c == ' ' || c == '_' || c == '-').ToArray()).Trim();
            return kept.Length > 30 ? kept.Substring(0, 30).Trim() : kept;
        }

        public static string Lower(string name) { return name.ToLowerInvariant().Replace("nvidia", "NVIDIA"); }
    }
}
