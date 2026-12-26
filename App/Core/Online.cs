using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>What the dev's update page says. Made is empty if nothing is posted yet.</summary>
    class NewVersion
    {
        public string Made, Sha, Version = "", Name = "";
        /// <summary>The name people know, or the number if there's no name.</summary>
        public string Shown { get { return Name != "" ? Name : Version; } }
    }

    /// <summary>
    /// "Check for updates": reads one small text file from the dev's GitHub page. It only does that after a press, and
    /// it never downloads or starts a program. The page only has the date and the SHA. The setup itself comes from the dev.
    /// </summary>
    static class Updates
    {
        /// <summary>Like "maker/name", or empty if there's no page yet.</summary>
        public static string Place { get { return Regex.IsMatch(Built.Updates, @"^[A-Za-z0-9-]{1,39}/[A-Za-z0-9._-]{1,100}$") ? Built.Updates : ""; } }
        public static string Page { get { return "https://github.com/" + Place; } }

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

        /// <summary>The lines "made: 2026-12-24 04:00 UTC" and "sha256: ...", and maybe "version: 1.0.0-alpha.2" and "name: Alpha 1". Null if it's anything else.</summary>
        public static NewVersion Parse(string text)
        {
            var made = Regex.Match(text, @"^made: (\d{4}-\d\d-\d\d \d\d:\d\d UTC)\r?$", RegexOptions.Multiline);
            var sha = Regex.Match(text, @"^sha256: ([0-9a-f]{64})\r?$", RegexOptions.Multiline);
            var version = Regex.Match(text, @"^version: (\d{1,3}\.\d{1,3}\.\d{1,3}(?:-[a-z]{1,10}\.\d{1,3})?)\r?$", RegexOptions.Multiline);
            var name = Regex.Match(text, @"^name: ([A-Z][a-z]{1,9} \d{1,3}(?:\.\d{1,3})?)\r?$", RegexOptions.Multiline);
            return made.Success && sha.Success ? new NewVersion { Name = name.Groups[1].Value, Made = made.Groups[1].Value, Sha = sha.Groups[1].Value, Version = version.Groups[1].Value } : null;
        }

        /// <summary>The dates are written so that the later one is also the bigger text.</summary>
        public static bool IsNewer(string made) { return string.CompareOrdinal(made, Built.Date) > 0; }
    }

    /// <summary>The address of the dev's private Drive folder. It comes in its own small file, next to the tools, so this app can be public and the folder can't.</summary>
    static class DropBox
    {
        const string FileName = "drop-box.txt";

        /// <summary>Where a code goes that someone pasted into the app. The app's own folder can be locked.</summary>
        public static string Pasted { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vardombra Games", "Project Anima"); } }

        /// <summary>Empty if there's no file, or something else is in it. Then the app only offers to save the report.</summary>
        public static string Address(string folder)
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, FileName));
                return file.Exists && file.Length <= 1000 ? Read(File.ReadAllText(file.FullName)) : "";
            }
            catch { return ""; }
        }

        /// <summary>
        /// Turns a pasted code into the address, or empty if it isn't one. It can be the whole address or only the long code in it.
        /// It can only ever become an address at Google, so a wrong code can't send a report to some other site.
        /// </summary>
        public static string Read(string code)
        {
            var found = Regex.Match(code ?? "", @"^\s*(?:https://script\.google\.com/macros/s/([A-Za-z0-9_-]{20,200})/exec|([A-Za-z0-9_-]{40,200}))\s*$");
            return found.Success ? "https://script.google.com/macros/s/" + found.Groups[1].Value + found.Groups[2].Value + "/exec" : "";
        }

        /// <summary>Remembers a pasted code. False if it isn't one, or it couldn't be written down.</summary>
        public static bool Keep(string folder, string code)
        {
            var address = Read(code);
            if (address == "") return false;
            try { Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, FileName), address + "\r\n"); return Address(folder) == address; }
            catch { return false; }
        }

        public static void Forget(string folder) { try { File.Delete(Path.Combine(folder, FileName)); } catch { } }
    }

    /// <summary>
    /// More than one way to start the game, if the build has a play.txt next to it. Each line is a name, a bar and what Unreal
    /// gets told, like: Benchmark|/Game/Maps/BENCH -SomeSetting. Without that file there's just one Play button.
    /// </summary>
    class PlayChoice
    {
        public string Name = "", Tells = "";
        /// <summary>The benchmark map plays by itself and writes down how fast it ran.</summary>
        public bool Bench { get { return Regex.IsMatch(Tells, @"(^|/)BENCH( |$)"); } }

        /// <summary>Which kind of ray tracing it asks the game for, if it says so.</summary>
        public string Mode { get { return Regex.IsMatch(Tells, "-AnimaSWLumen( |$)") ? "Software" : Regex.IsMatch(Tells, "-AnimaHWLumen( |$)") ? "Hardware" : ""; } }

        public static List<PlayChoice> Read(string folder)
        {
            var found = new List<PlayChoice>();
            try
            {
                var file = new FileInfo(Path.Combine(folder, "play.txt"));
                if (!file.Exists || file.Length > 2000) return found;
                foreach (var line in File.ReadAllLines(file.FullName))
                {
                    // Plain words, one map and plain settings only, and eight at most.
                    var m = Regex.Match(line.Trim(), @"^([A-Za-z0-9 ]{1,30})\|((?:[A-Za-z0-9_][A-Za-z0-9_/]{0,99} ?|/Game/[A-Za-z0-9_/]{1,99} ?)?(?:-[A-Za-z0-9_=.]+ ?){0,10})$");
                    if (m.Success && m.Groups[2].Value != "" && found.Count < 8) found.Add(new PlayChoice { Name = m.Groups[1].Value.Trim(), Tells = m.Groups[2].Value.Trim() });
                }
            }
            catch { }
            return found;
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
