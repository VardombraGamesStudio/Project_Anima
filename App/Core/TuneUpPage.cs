using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace AnimaTools
{
    /// <summary>
    /// The score, the test results and the tune-up path as one web page, just for the person at this PC. It loads nothing
    /// from the internet and has no scripts in it. Everything read from the PC is made safe first, so a device name can
    /// only ever show up as text.
    /// </summary>
    static class TuneUpPage
    {
        static string Safe(string text) { return WebUtility.HtmlEncode(Text.Clean(text, 2000)); }

        const string Style = ":root{--red:#c8402f;--gold:#d8a94c;--green:#7fb069;--blue:#7fa9c4;--dim:#96918a}*{box-sizing:border-box}"
            + "body{margin:0;background:#0d0b0a;color:#cfc8bd;font:17px/1.6 \"Segoe UI\",system-ui,sans-serif}"
            + "main{max-width:820px;margin:0 auto;padding:48px 24px 72px}h1,h2{font-family:Georgia,\"Times New Roman\",serif;color:#eee3d0;font-weight:400}"
            + "h1{font-size:clamp(30px,6vw,44px);line-height:1.15;margin:6px 0 10px}h2{font-size:26px;margin:0 0 6px}h3{font-size:19px;line-height:1.35;color:#fff;margin:0}p{margin:0 0 10px}b{color:#fff}"
            + ".maker{color:var(--gold)}.dimmed{color:var(--dim);font-size:15px}section{margin-top:44px}"
            + ".row{display:flex;flex-wrap:wrap;gap:4px 18px;padding:14px 0;border-bottom:1px solid #2b2420}.row b{flex:0 0 210px}.row span{font-weight:600}.row p{flex:1 1 100%;margin:0}"
            + ".red{color:var(--red)}.gold{color:var(--gold)}.green{color:var(--green)}.blue{color:var(--blue)}.dim{color:var(--dim)}"
            + ".step{margin-top:16px;padding:20px 22px;background:#181412;border-left:3px solid currentColor}.step>*{color:#cfc8bd}.head{display:flex;flex-wrap:wrap;align-items:baseline;gap:6px 14px;margin-bottom:8px}"
            + ".level{font-size:12px;font-weight:700;padding:2px 9px;border:1px solid currentColor;white-space:nowrap}"
            + "ol,ul{margin:0;padding-left:22px}li{margin:0 0 6px}li::marker{color:var(--dim)}a{color:var(--blue)}.links{margin:12px 0 0}.links a{margin-right:20px}footer{margin-top:52px}"
            + "@media print{body{background:#fff;color:#222}h1,h2,h3,b,.step>*{color:#000}.step{background:#fff;border:1px solid #999}}";

        static readonly string[] ScoreColors = { "dim", "red", "red", "gold", "green", "green" };

        public static string Make(string nickname, DateTime now, Score score, List<HardwareTest> tests, TuneUp path, string cutOff)
        {
            var page = new StringBuilder();
            Action<string> add = line => page.Append(line).Append("\r\n");
            add("<!DOCTYPE html>");
            add("<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            add("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\">");
            add("<title>PC tune-up path for " + Safe(nickname) + "</title><style>" + Style + "</style></head><body><main>");
            add("<p class=\"maker\">Vardombra Games, Project Anima</p><h1>Your PC tune-up path</h1>");
            add("<p>Made for " + Safe(nickname) + " on " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ". <b>This one is yours.</b> Nobody else gets it unless you share it.</p>");
            add("<p>Go from top to bottom, <b>one step at a time</b>, and use your PC for a bit after each one. That way, if something gets worse, you know what did it. Every step is optional, and you do them yourself. Nothing here was changed for you.</p>");
            add("<p class=\"dimmed\"><span class=\"green\">EASY</span> anyone can do it. <span class=\"gold\">TAKE CARE</span> read all of it first. <span class=\"red\">ASK FIRST</span> check with the dev, or someone who knows PCs.</p>");
            add("<section><h2>Your PC score</h2>");
            if (score.Total > 0) add("<p><b>" + score.Total + " out of 5. " + Safe(score.Word) + ".</b> " + Safe(score.Quip) + "</p><p>" + Safe(score.Why) + "</p>");
            else add("<p>Your graphics card or processor isn't on the list yet, so there's no total.</p>");
            foreach (var part in score.Parts)
                add("<div class=\"row\"><b>" + Safe(part.Name) + "</b><span class=\"" + ScoreColors[part.Score] + "\">" + (part.Score > 0 ? part.Score + " out of 5" : "couldn't be scored") + "</span><p class=\"dimmed\">" + Safe(part.Score > 0 ? part.Note + ". " + part.Why : "") + "</p></div>");
            if (score.Preset != "") add("<p style=\"margin-top:16px\"><b>Your likely preset:</b> " + Safe(score.Preset) + "</p>" + (score.Help == "" ? "" : "<p><b>How you help:</b> " + Safe(score.Help) + "</p>"));
            add("<p class=\"dimmed\">A rough guess from your parts, not a speed test. A low score isn't bad news. Older PCs help the most to find slow spots.</p></section>");
            if (tests.Any(t => t.Result != Outcome.Skipped))
            {
                add("<section><h2>How the tests went</h2>");
                foreach (var test in tests) add("<div class=\"row\"><b>" + Safe(test.Name) + "</b><span class=\"" + HardwareTest.Color(test.Result) + "\">" + HardwareTest.Word(test.Result) + "</span><p class=\"dimmed\">" + Safe(test.Meaning()) + "</p></div>");
                add("</section>");
            }
            if (!string.IsNullOrEmpty(cutOff)) add("<p class=\"red\">" + Safe(cutOff) + "</p>");
            var number = 0;
            foreach (var stage in path.Stages.Where(s => s.Steps.Count > 0 || s.IfEmpty != ""))
            {
                add("<section><h2>" + Safe(stage.Title) + "</h2>");
                if (stage.Steps.Count == 0) add("<p class=\"green\">" + Safe(stage.IfEmpty) + "</p>");
                foreach (var step in stage.Steps)
                {
                    number++;
                    add("<div class=\"step " + stage.Color + "\"><div class=\"head\"><h3>" + number + ". " + Safe(step.Title) + "</h3><span class=\"level " + step.LevelColor + "\">" + step.LevelWord + "</span></div><p>" + Safe(step.Why) + "</p>");
                    if (step.How.Count == 1) add("<p><b>How:</b> " + Safe(step.How[0]) + "</p>");
                    else add("<ol>" + string.Concat(step.How.Select(h => "<li>" + Safe(h) + "</li>")) + "</ol>");
                    if (step.Links.Count > 0) add("<p class=\"links\">" + string.Concat(step.Links.Select(l => "<a href=\"" + l.Address + "\" rel=\"noopener noreferrer\">" + Safe(l.Name) + "</a>")) + "</p>");
                    add("</div>");
                }
                add("</section>");
            }
            add("<section><h2>Then check again</h2><p>Run the check once more and compare. If a test made mistakes before and passes now, you fixed it.</p></section>");
            if (path.Good.Count > 0) add("<section><h2>Already good</h2><ul>" + string.Concat(path.Good.Select(g => "<li>" + Safe(g) + "</li>")) + "</ul></section>");
            add("<footer><p>If anything, I hope I helped you make your PC run better!<br><b>Vardombra Games</b></p><p class=\"dimmed\">This page works offline and has no scripts in it. The links only go to Microsoft, Intel, NVIDIA, AMD or your PC's maker, and only if you click them. The dates in it were right in December 2026.</p></footer>");
            add("</main></body></html>");
            return page.ToString();
        }
    }
}
