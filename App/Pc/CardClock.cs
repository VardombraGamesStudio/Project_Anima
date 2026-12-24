using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>How fast the graphics card runs right now, and if heat is holding it back. Only NVIDIA's own tool says this.</summary>
    class CardClock
    {
        // NVIDIA renamed this one. Newer drivers know the first name, older ones the second.
        static readonly string[] Names = { "clocks_event_reasons.active", "clocks_throttle_reasons.active" };

        readonly IWindows win;
        readonly NvidiaCard card;
        int name, misses;

        public int Mhz;
        /// <summary>True when the card slows itself down because it's too warm.</summary>
        public bool Hot;

        public CardClock(IWindows win, NvidiaCard card) { this.win = win; this.card = card; }

        public bool Read()
        {
            while (card != null && name < Names.Length)
            {
                string[] text = null;
                try { text = Nvidia.Ask(win, card, "clocks.gr," + Names[name]); } catch { }
                if (text != null && Parse(string.Join(", ", text))) { misses = 0; return true; }
                // One miss can happen. After two in a row it tries the other name, and then it gives up.
                if (++misses < 2) return false;
                misses = 0;
                name++;
            }
            return false;
        }

        /// <summary>Like "2610, 0x0000000000000004". Every reason has its own bit.</summary>
        public bool Parse(string text)
        {
            var found = Regex.Match(text ?? "", @"^\s*(\d{1,5}), 0x([0-9a-fA-F]{1,16})\s*$");
            if (!found.Success) return false;
            const ulong driverSlowsForHeat = 0x20, cardSlowsForHeat = 0x40;
            Mhz = int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture);
            Hot = (Convert.ToUInt64(found.Groups[2].Value, 16) & (driverSlowsForHeat | cardSlowsForHeat)) != 0;
            return true;
        }
    }
}
