using System.Collections.Generic;

namespace AnimaTools
{
    /// <summary>
    /// What the dev already knows about, so nobody has to report it or worry about it. KNOWN-ISSUES.md has the same list for GitHub,
    /// and the automatic checks see if the two still match.
    /// </summary>
    static class Known
    {
        public static readonly KeyValuePair<string, string>[] Issues =
        {
            Of("Windows or your antivirus may warn you", "The app is new and isn't signed yet, so every new version looks unknown to them. If it says it **found a virus or threat**, that's different: don't run it, and tell the dev. Never turn your protection off for this."),
            Of("Some checks only work with NVIDIA cards", "The graphics card test, the card slot test and the Resizable BAR line need an NVIDIA card for now. With an AMD or Intel card, the rest still works and still helps."),
            Of("The processor's temperature isn't shown", "Windows doesn't give it to a normal program, and this app won't install a driver to get it. It watches the speed instead, because a processor that gets too hot slows itself down."),
            Of("The processor test can restart a PC with an unstable overclock", "It only works a bit harder than a game, but that can be enough. Save your work first. After a restart, open the app again, and it says which test was running."),
            Of("A second run of the same benchmark replaces the first", "The report has the newest result of each kind, hardware and software ray tracing. The older ones stay on your desktop. When the benchmark itself changes, results from before that drop out, because they can't be compared."),
            Of("The deeper look may need a second try", "Antivirus programs can hold a new program back while they check it. Give it a minute, then press \"Try the deeper look again\"."),
            Of("The Updates page can be behind", "Test versions go out by message first. If the dev sent you a newer one, use that one."),
            Of("Your saves are there twice after you move the game", "The setup copies them to the new place and never deletes the old ones. You can delete the old folder yourself once the game runs fine.")
        };

        static KeyValuePair<string, string> Of(string title, string words) { return new KeyValuePair<string, string>(title, words); }
    }
}
