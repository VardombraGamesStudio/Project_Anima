using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>One NVIDIA card. Bus is the place it's plugged in, like 00000000:01:00.0. It says nothing about who owns it.</summary>
    class NvidiaCard
    {
        public string Bus = "", Name = "";
        public double Bytes;
        /// <summary>A screen is running on it.</summary>
        public bool Shows;

        /// <summary>The middle part of the place, as a number. Windows uses the same one.</summary>
        public int BusNumber { get { return int.Parse(Bus.Split(':')[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture); } }
        /// <summary>Two cards can have the same name, so this adds the place.</summary>
        public string Label { get { return Name + " (bus " + Bus.Split(':')[1] + ")"; } }
    }

    /// <summary>
    /// Questions for nvidia-smi, the tool that comes with NVIDIA's driver. Every question names the card it's about,
    /// so with two cards in a PC, their numbers never get mixed up.
    /// </summary>
    static class Nvidia
    {
        const string Tool = "nvidia-smi.exe", Plain = " --format=csv,noheader,nounits";

        /// <summary>Every NVIDIA card. The first one is what the tests use, unless the person picks another: the one with a screen on it, or else the one with the most memory.</summary>
        public static List<NvidiaCard> Cards(IWindows win)
        {
            return Regex.Matches(win.Run(Tool, "--query-gpu=pci.bus_id,name,memory.total,display_active" + Plain) ?? "", @"^\s*([0-9A-Fa-f]{4,8}:[0-9A-Fa-f]{2}:[0-9A-Fa-f]{2}\.[0-9A-Fa-f]), ([^\r\n]{1,100}), ([^,\r\n]{1,30}), ([^,\r\n]{1,30})\r?$", RegexOptions.Multiline)
                .Cast<Match>().Select(m => new NvidiaCard { Bus = m.Groups[1].Value, Name = Text.Clean(m.Groups[2].Value, 80).Trim(), Bytes = Math.Max(0, Number(m.Groups[3].Value)) * Text.MB, Shows = m.Groups[4].Value.Trim() == "Enabled" })
                .GroupBy(c => c.Bus).Select(g => g.First()).OrderByDescending(c => c.Shows).ThenByDescending(c => c.Bytes).ThenBy(c => c.BusNumber).ToList();
        }

        /// <summary>One answer for each field, or null if the tool didn't answer this question. A field the card doesn't share stays as text, like [N/A].</summary>
        public static string[] Ask(IWindows win, NvidiaCard card, string fields)
        {
            var said = (win.Run(Tool, "--id=" + card.Bus + " --query-gpu=" + fields + Plain) ?? "").Trim();
            var values = said.Split(',').Select(v => v.Trim()).ToArray();
            return said.IndexOf('\n') < 0 && values.Length == fields.Split(',').Length ? values : null;
        }

        /// <summary>What the tool says about the card's memory, in words.</summary>
        public static string AskMemory(IWindows win, NvidiaCard card) { return win.Run(Tool, "--id=" + card.Bus + " -q -d MEMORY"); }

        /// <summary>-1 means the card doesn't share it. That's not the same as 0.</summary>
        public static int Number(string value)
        {
            var found = Regex.Match(value ?? "", @"^\s*P?(\d{1,7})(\.\d+)?\s*$");
            return found.Success ? int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
        }
    }

    /// <summary>One look at the road between a graphics card and the processor. -1 means the card doesn't share it.</summary>
    class LinkLook
    {
        public int Lanes = -1, MostLanes = -1, Gen = -1, MostGen = -1, Power = -1, Busy = -1, Heat = -1;

        /// <summary>Power state 0 is full power and 8 is resting. A card that rests can use fewer lanes and a slower PCIe, and that's normal.</summary>
        public bool Awake { get { return Power >= 0 && Power <= 4; } }

        /// <summary>Null if the lanes aren't known, because then there's nothing to say.</summary>
        public static LinkLook At(IWindows win, NvidiaCard card)
        {
            var all = Nvidia.Ask(win, card, "pcie.link.width.current,pcie.link.width.max,pcie.link.gen.current,pcie.link.gen.max,pstate,utilization.gpu,temperature.gpu");
            if (all == null) return null;
            var n = all.Select(Nvidia.Number).ToArray();
            return n[0] < 1 || n[1] < 1 ? null : new LinkLook { Lanes = n[0], MostLanes = n[1], Gen = n[2], MostGen = n[3], Power = n[4], Busy = n[5], Heat = n[6] };
        }

        /// <summary>Like "1 of 16 lanes, PCIe 1 of 4".</summary>
        public string Words { get { return Lanes + " of " + MostLanes + " lanes" + (Gen > 0 ? ", PCIe " + Gen + (MostGen > 0 ? " of " + MostGen : "") : MostGen > 0 ? ", up to PCIe " + MostGen : ""); } }
        public string State { get { return Power < 0 ? "it doesn't say if it's resting" : Awake ? "awake, P" + Power : "resting, P" + Power; } }
    }
}
