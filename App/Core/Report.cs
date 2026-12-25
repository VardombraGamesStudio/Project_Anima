using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// The text file for the dev. The person at the PC sees exactly this before anything is saved or sent.
    /// The last line is the fingerprint of everything above it, so a changed or cut-off report shows.
    /// </summary>
    static class Report
    {
        public const string FirstLine = "VARDOMBRA GAMES - PROJECT ANIMA PC CHECK";   // the drop box only takes files that start with this
        const int Most = 18000;

        public static string Check(string nickname, DateTimeOffset now, string toolDate, string toolSha, IEnumerable<Part> parts, List<HardwareTest> tests, bool hidePrograms, string times = "", string cut = "", string notes = "", IEnumerable<Bench> benches = null, bool benchLeftOut = false, string benchMissing = "")
        {
            var lines = Head("app check", nickname, now, toolDate, toolSha, "the person at this PC agreed to the waiver, said yes to each test that ran, saw this report and agreed to share it");
            if (times != "") lines.Add("Times: " + times);
            if (cut != "") lines.Add("Cut off: " + cut);
            if (notes.Trim() != "")
            {
                lines.Add("");
                lines.Add("Notes from the tester");
                // Empty lines are left out, so a lot of them can't push the readings off the end.
                var said = Lines(notes).Where(l => l.Trim() != "").ToList();
                lines.AddRange(said.Take(60));
                if (said.Count > 60) lines.Add("  And " + Text.Many(said.Count - 60, "more line"));
            }
            if (tests != null && tests.Any(t => t.Result != Outcome.Skipped))
            {
                lines.Add("");
                lines.Add("Hardware tests");
                lines.Add("  A pass means nothing went wrong in those minutes. It isn't a promise that the part is fine.");
                lines.AddRange(tests.SelectMany(t => new[] { "  " + t.ReportLine() }.Concat(t.ReportTrack().Select(l => "    " + l))));
            }
            else if (tests != null) lines.AddRange(new[] { "", "Hardware tests", "  None were run" });
            var runs = (benches ?? new Bench[0]).ToList();
            if (benchLeftOut) lines.AddRange(new[] { "", "Game benchmark", "  Left out by the tester" });
            else if (runs.Count > 0) { lines.Add(""); lines.Add("Game benchmark"); lines.AddRange(runs.SelectMany(b => b.ReportLines())); }
            else if (benchMissing != "") lines.AddRange(new[] { "", "Game benchmark", "  " + benchMissing });
            lines.AddRange(Body(parts, hidePrograms));
            return Finish(lines);
        }

        /// <summary>Like "PC check at 17:12:04, tests from 17:12:40 to 17:25:31, started by themselves".</summary>
        public static string Times(DateTime check, DateTime from, DateTime to, bool byItself)
        {
            Func<DateTime, string> clock = t => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            return "PC check at " + clock(check) + (to > from ? ", tests from " + clock(from) + " to " + clock(to) + (byItself ? ", started by themselves" : ", started by hand") : "");
        }

        /// <summary>Just the readings, without a nickname or any other line on top. This is also what "Check with..." copies.</summary>
        public static List<string> Body(IEnumerable<Part> parts, bool hidePrograms)
        {
            var lines = new List<string>();
            foreach (var part in parts.Where(p => !p.Private))
            {
                lines.Add("");
                lines.Add(part.Title);
                if (hidePrograms && part.CanHide) lines.Add("  Left out by the tester");
                else
                {
                    lines.AddRange(part.Found.Take(40).Select(f => "  " + Text.Clean(f)));
                    if (part.Found.Count > 40) lines.Add("  And " + Text.Many(part.Found.Count - 40, "more line"));
                }
            }
            return lines;
        }

        public static string Problem(string nickname, DateTimeOffset now, string toolDate, string toolSha, string words)
        {
            var lines = Head("problem", nickname, now, toolDate, toolSha, "the person at this PC wrote this, saw this report and agreed to share it");
            lines.Add("");
            lines.Add("What happened");
            if (words.Length > 4000) words = words.Substring(0, 4000);
            lines.AddRange(Lines(words));
            return Finish(lines);
        }

        /// <summary>What someone typed, as lines that can't be mistaken for the report's own.</summary>
        static IEnumerable<string> Lines(string typed) { return typed.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => "  " + Text.Clean(l.Replace('\t', ' '), 4000)); }

        static List<string> Head(string kind, string nickname, DateTimeOffset now, string toolDate, string toolSha, string permission)
        {
            return new List<string>
            {
                FirstLine, "Kind: " + kind, "Nickname: " + nickname, "Created: " + now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
                "Tool: PC tester " + Settings.Version + ", made " + toolDate, "Report format: " + Settings.ReportFormat, "Tool SHA-256: " + toolSha, "Permission: " + permission
            };
        }

        static string Finish(List<string> lines)
        {
            // A real one is about 4,000 characters. The drop box says no above 20,000.
            var size = lines.Sum(l => l.Length + 2);
            if (size > Most)
            {
                while (size > Most) { size -= lines[lines.Count - 1].Length + 2; lines.RemoveAt(lines.Count - 1); }
                lines.Add("");
                lines.Add("Cut off here, because the rest didn't fit");
            }
            var text = string.Join("\r\n", lines);
            return text + "\r\n\r\nReport SHA-256: " + Sha(Encoding.UTF8.GetBytes(text));
        }

        public static string Sha(byte[] bytes) { return ToolFolder.Fingerprint(bytes); }

        /// <summary>Saves under a new name if the name is taken, so it never writes over anything. Gives back the full path.</summary>
        public static string SaveNew(string folder, string name, string end, string text)
        {
            for (var i = 1; ; i++)
            {
                var path = Path.Combine(folder, name + (i == 1 ? "" : "_" + i) + end);
                if (File.Exists(path) && i < 1000) continue;
                using (var file = new FileStream(path, FileMode.CreateNew)) { var bytes = Encoding.UTF8.GetBytes(text); file.Write(bytes, 0, bytes.Length); }
                return path;
            }
        }
    }

    enum SendAnswer { Sent, NoAnswer, BadCode, NotTaken, Full, Changed }

    /// <summary>Sends a report to the dev. Only runs after someone presses Send, and only to the one place that page named.</summary>
    static class Sender
    {
        public static SendAnswer Send(ReportPlace place, string report)
        {
            if (!place.Address.StartsWith("https://", StringComparison.Ordinal)) return SendAnswer.NoAnswer;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var bytes = Encoding.UTF8.GetBytes(report);
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(place.Address);
                request.Method = "POST";
                request.ContentType = "text/plain; charset=utf-8";
                request.Timeout = request.ReadWriteTimeout = 30000;
                request.UserAgent = "ProjectAnimaTools/" + Settings.Version;
                request.ContentLength = bytes.Length;
                // Google answers from a second address. The dev's server never does, so the key only ever goes to the one place.
                request.AllowAutoRedirect = !place.Server;
                if (place.Server) request.Headers["Authorization"] = "Bearer " + place.Key;
                using (var body = request.GetRequestStream()) body.Write(bytes, 0, bytes.Length);
                using (var reply = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(reply.GetResponseStream(), Encoding.UTF8))
                {
                    var buffer = new char[2000];
                    var said = new string(buffer, 0, reader.ReadBlock(buffer, 0, buffer.Length));
                    if (!place.Server) return Regex.IsMatch(said, @"^\s*\{\s*""ok""\s*:\s*true\s*\}\s*$") ? SendAnswer.Sent : SendAnswer.NotTaken;
                    // The server says which fingerprint it saved, so a report that got damaged on the way shows.
                    var sha = Regex.Match(said, @"""sha256""\s*:\s*""([0-9a-f]{64})""");
                    if (reply.StatusCode != HttpStatusCode.OK || !Regex.IsMatch(said, @"""ok""\s*:\s*true") || !sha.Success) return SendAnswer.NotTaken;
                    return sha.Groups[1].Value == Report.Sha(bytes) ? SendAnswer.Sent : SendAnswer.Changed;
                }
            }
            catch (WebException problem)
            {
                var reply = problem.Response as HttpWebResponse;
                if (reply == null) return SendAnswer.NoAnswer;
                using (reply)
                    switch ((int)reply.StatusCode)
                    {
                        case 401: case 403: return SendAnswer.BadCode;
                        case 400: case 413: case 422: return SendAnswer.NotTaken;
                        case 429: case 507: return SendAnswer.Full;
                        default: return SendAnswer.NoAnswer;
                    }
            }
            catch (IOException) { return SendAnswer.NoAnswer; }
        }

        /// <summary>What went wrong, and what the person can do about it.</summary>
        public static string Words(SendAnswer answer, bool server)
        {
            switch (answer)
            {
                case SendAnswer.BadCode: return "The dev's server doesn't know your code any more. Ask the dev for a new one.";
                case SendAnswer.NotTaken: return "It got there, but wasn't accepted. Send the dev the saved file instead.";
                case SendAnswer.Full: return "The dev's server can't take more reports right now. Try again later, or send the dev the saved file.";
                case SendAnswer.Changed: return "It got there damaged. Try it once more.";
                default: return server ? "The dev's server didn't answer. Check that Tailscale is on. The server can also be off for a while." : "There was no answer. Check your internet, then try again.";
            }
        }
    }
}
