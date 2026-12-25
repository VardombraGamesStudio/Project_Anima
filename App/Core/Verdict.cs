using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>The results in a few words, for the top of the results page and the tune-up page.</summary>
    class Verdict
    {
        public readonly string Title, Words, Color;
        /// <summary>Like "All 4 passed" or "2 passed, 1 stopped by you, 1 skipped".</summary>
        public readonly string Tests, TestsColor;

        public Verdict(TuneUp path, List<HardwareTest> tests)
        {
            int fix = path.Fix.Steps.Count, tips = path.Update.Steps.Count + path.Tune.Steps.Count + path.Buy.Steps.Count;
            var broken = tests.Any(t => HardwareTest.Color(t.Result) == "red");
            Title = fix == 0 ? "Looking good" : fix == 1 ? "One thing to look at" : fix + " things to look at";
            Color = broken ? "red" : fix > 0 ? "gold" : "green";
            Words = fix > 0 ? "Start with this: " + path.Fix.Steps[0].Title + "." : "Nothing here needs fixing." + (tips > 0 ? " There " + (tips == 1 ? "is 1 optional tip" : "are " + tips + " optional tips") + " if you want to get more out of it." : "");

            if (tests.All(t => t.Result == Outcome.Skipped)) { Tests = "not run yet"; TestsColor = "dim"; return; }
            var kinds = tests.GroupBy(t => t.Result).OrderBy(g => g.Key == Outcome.Passed ? 0 : g.Key == Outcome.Skipped ? 2 : 1).ToList();
            Tests = kinds.Count == 1 && kinds[0].Key == Outcome.Passed ? "all " + tests.Count + " passed" : string.Join(", ", kinds.Select(g => g.Count() + " " + Regex.Replace(HardwareTest.Word(g.Key).ToLowerInvariant(), ", (.+)$", " ($1)")));
            TestsColor = broken ? "red" : tests.Any(t => HardwareTest.Color(t.Result) == "gold") ? "gold" : tests.Any(t => t.Result == Outcome.Passed) ? "green" : "dim";
        }
    }
}
