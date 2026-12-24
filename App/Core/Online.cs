using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>What the dev's update page says. Made is empty if nothing is posted yet.</summary>
    class NewVersion { public string Made, Sha, Page; }

    /// <summary>
    /// "Check for updates": reads one small text file from the dev's GitHub page. It only does that after a press, and
    /// it never downloads or starts a program. The person gets the new setup from the page in their own browser.
    /// </summary>
    static class Updates
    {
        /// <summary>Like "maker/name", or empty if there's no page yet.</summary>
        public static string Place { get { return Regex.IsMatch(Built.Updates, @"^[A-Za-z0-9-]{1,39}/[A-Za-z0-9._-]{1,100}$") ? Built.Updates : ""; } }
        public static string Page { get { return "https://github.com/" + Place + "/releases/latest"; } }

        public static NewVersion Look()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create("https://raw.githubusercontent.com/" + Place + "/main/latest.txt");
            request.Timeout = request.ReadWriteTimeout = 15000;
            request.UserAgent = "ProjectAnimaTools/" + Settings.Version;
            request.AllowAutoRedirect = false;
            try
            {
                using (var reply = request.GetResponse())
                using (var reader = new StreamReader(reply.GetResponseStream(), Encoding.UTF8))
                {
                    var buffer = new char[2000];
                    return Parse(new string(buffer, 0, reader.ReadBlock(buffer, 0, buffer.Length)));
                }
            }
            catch (WebException problem)
            {
                var reply = problem.Response as HttpWebResponse;
                if (reply != null && reply.StatusCode == HttpStatusCode.NotFound) return new NewVersion { Made = "" };   // the page works, but nothing is on it yet
                throw;
            }
        }

        /// <summary>Two lines, "made: 2026-12-24 04:00 UTC" and "sha256: ...". Null if it's anything else.</summary>
        public static NewVersion Parse(string text)
        {
            var made = Regex.Match(text, @"^made: (\d{4}-\d\d-\d\d \d\d:\d\d UTC)\r?$", RegexOptions.Multiline);
            var sha = Regex.Match(text, @"^sha256: ([0-9a-f]{64})\r?$", RegexOptions.Multiline);
            return made.Success && sha.Success ? new NewVersion { Made = made.Groups[1].Value, Sha = sha.Groups[1].Value, Page = Page } : null;
        }

        /// <summary>The dates are written so that the later one is also the bigger text.</summary>
        public static bool IsNewer(string made) { return string.CompareOrdinal(made, Built.Date) > 0; }
    }

    /// <summary>The address of the dev's private Drive folder. It comes in its own small file, next to the tools, so this app can be public and the folder can't.</summary>
    static class DropBox
    {
        /// <summary>Empty if there's no file, or something else is in it. Then the app only offers to save the report.</summary>
        public static string Address(string folder)
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, "drop-box.txt"));
                if (!file.Exists || file.Length > 1000) return "";
                var found = Regex.Match(File.ReadAllText(file.FullName), @"^\s*(https://script\.google\.com/macros/s/[A-Za-z0-9_-]{20,200}/exec)\s*$");
                return found.Success ? found.Groups[1].Value : "";
            }
            catch { return ""; }
        }
    }

    /// <summary>
    /// A line just for you on the last page, if the dev knows your nickname. Those lines come in a small file of their own,
    /// so the names of the dev's friends aren't in the public code. Each line is a name, a bar and the words.
    /// </summary>
    static class Friends
    {
        public static string Hello(string folder, string nickname)
        {
            if (Regex.IsMatch(nickname, @"^vard\w*( games)?$", RegexOptions.IgnoreCase)) return "Unlikely, but okay.";
            if (nickname.StartsWith("kronk", StringComparison.OrdinalIgnoreCase)) return "Wrong lever!";
            try
            {
                var file = new FileInfo(Path.Combine(folder, "friends.txt"));
                if (!file.Exists || file.Length > 10000) return null;
                foreach (var line in File.ReadAllLines(file.FullName))
                {
                    var bar = line.IndexOf('|');
                    if (bar > 1 && nickname.StartsWith(line.Substring(0, bar).Trim(), StringComparison.OrdinalIgnoreCase)) return Text.Clean(line.Substring(bar + 1), 100).Trim();
                }
            }
            catch { }
            return null;
        }
    }
}
