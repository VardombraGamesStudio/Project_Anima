using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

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

        public static string Check(string nickname, DateTimeOffset now, string toolDate, string toolSha, IEnumerable<Part> parts, List<HardwareTest> tests, bool hidePrograms)
        {
            var lines = Head("app check", nickname, now, toolDate, toolSha, "the person at this PC agreed to the waiver, said yes to each test that ran, saw this report and agreed to share it");
            if (tests != null && tests.Any(t => t.Result != Outcome.Skipped))
            {
                lines.Add("");
                lines.Add("Hardware tests");
                lines.AddRange(tests.SelectMany(t => new[] { "  " + t.ReportLine() }.Concat(t.ReportTrack().Select(l => "    " + l))));
            }
            lines.AddRange(Body(parts, hidePrograms));
            return Finish(lines);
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
                else lines.AddRange(part.Found.Take(40).Select(f => "  " + Text.Clean(f)));
            }
            return lines;
        }

        public static string Problem(string nickname, DateTimeOffset now, string toolDate, string toolSha, string words)
        {
            var lines = Head("problem", nickname, now, toolDate, toolSha, "the person at this PC wrote this, saw this report and agreed to share it");
            lines.Add("");
            lines.Add("What happened");
            if (words.Length > 4000) words = words.Substring(0, 4000);
            lines.AddRange(words.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => "  " + Text.Clean(l.Replace('\t', ' '), 4000)));
            return Finish(lines);
        }

        static List<string> Head(string kind, string nickname, DateTimeOffset now, string toolDate, string toolSha, string permission)
        {
            return new List<string>
            {
                FirstLine, "Kind: " + kind, "Nickname: " + nickname, "Created: " + now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
                "Tool: version " + Settings.Version + " app, made " + toolDate, "Tool SHA-256: " + toolSha, "Permission: " + permission
            };
        }

        static string Finish(List<string> lines)
        {
            // A real one is about 4,000 characters. The drop box says no above 20,000.
            var size = lines.Sum(l => l.Length + 2);
            while (size > Most) { size -= lines[lines.Count - 1].Length + 2; lines.RemoveAt(lines.Count - 1); }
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

    /// <summary>Sends a report to the dev's private Drive folder. Only runs after someone presses Send.</summary>
    static class Sender
    {
        public static bool Send(string address, string report)
        {
            if (!address.StartsWith("https://", StringComparison.Ordinal)) return false;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var bytes = Encoding.UTF8.GetBytes(report);
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.Method = "POST";
            request.ContentType = "text/plain; charset=utf-8";
            request.Timeout = request.ReadWriteTimeout = 30000;
            request.UserAgent = "ProjectAnimaTools/" + Settings.Version;
            request.ContentLength = bytes.Length;
            using (var body = request.GetRequestStream()) body.Write(bytes, 0, bytes.Length);
            using (var reply = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(reply.GetResponseStream(), Encoding.UTF8))
            {
                var buffer = new char[2000];
                var said = new string(buffer, 0, reader.ReadBlock(buffer, 0, buffer.Length));
                return System.Text.RegularExpressions.Regex.IsMatch(said, @"^\s*\{\s*""ok""\s*:\s*true\s*\}\s*$");
            }
        }
    }
}
