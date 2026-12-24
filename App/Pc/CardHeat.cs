using System.Globalization;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// How warm the graphics card is. NVIDIA's own tool gets asked first. If that one doesn't say, Windows does: it's the same
    /// number Task Manager shows. This is the card's normal temperature. NVIDIA hides the "hot spot" on RTX 50 cards.
    /// </summary>
    class CardHeat
    {
        readonly IWindows win;
        readonly NvidiaCard card;
        int silent;

        /// <summary>Who answered last: "NVIDIA", "Windows", or empty if nobody did.</summary>
        public string From = "";
        /// <summary>A sentence about why NVIDIA's tool had no temperature. It helps the dev find out why.</summary>
        public string Said = "";

        /// <summary>With a card, only that one is asked. Without one, it's whatever Windows knows.</summary>
        public CardHeat(IWindows win, NvidiaCard card = null) { this.win = win; this.card = card; }

        /// <summary>In degrees C, or 0 if nobody knows.</summary>
        public int Read(string maker)
        {
            var heat = 0;
            // After two misses in a row it isn't asked again, because waiting for it could take too long during a test.
            if (card != null && silent < 2)
            {
                try
                {
                    var text = Nvidia.Ask(win, card, "temperature.gpu");
                    heat = text == null ? 0 : Parse(text[0]);
                    if (heat == 0) Said = " NVIDIA's tool said: " + (text == null ? "nothing useful" : Text.Clean(text[0], 80));
                }
                catch { Said = " NVIDIA's tool didn't answer"; }
                silent = heat > 0 ? 0 : silent + 1;
            }
            From = heat > 0 ? "NVIDIA" : "";
            if (heat > 0) return heat;
            try { heat = Sane(win.CardHeat(maker, card == null ? -1 : card.BusNumber)); } catch { }
            if (heat > 0) From = "Windows";
            return heat;
        }

        public static int Parse(string text)
        {
            var found = Regex.Match(text ?? "", @"^\s*(\d{1,3})\s*$");
            return found.Success ? Sane(int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture)) : 0;
        }

        /// <summary>A card is never really at 0 or 200 degrees, so numbers like that mean "I don't know".</summary>
        static int Sane(int heat) { return heat >= 5 && heat <= 130 ? heat : 0; }
    }
}
