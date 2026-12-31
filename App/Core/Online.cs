using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>What the dev's update page says. Made is empty if nothing is posted yet.</summary>
    class NewVersion
    {
        public string Made, Sha, FullSha = "", Version = "", Name = "";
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

        /// <summary>The lines "made: 2026-12-24 04:00 UTC" and "sha256: ...", and maybe "sha256-full: ..." for the setup with the benchmark in it, "version: 1.0.0-alpha.2" and "name: Alpha 1". Null if it's anything else.</summary>
        public static NewVersion Parse(string text)
        {
            var made = Regex.Match(text, @"^made: (\d{4}-\d\d-\d\d \d\d:\d\d UTC)\r?$", RegexOptions.Multiline);
            var sha = Regex.Match(text, @"^sha256: ([0-9a-f]{64})\r?$", RegexOptions.Multiline);
            var full = Regex.Match(text, @"^sha256-full: ([0-9a-f]{64})\r?$", RegexOptions.Multiline);
            var version = Regex.Match(text, @"^version: (\d{1,3}\.\d{1,3}\.\d{1,3}(?:-[a-z]{1,10}\.\d{1,3})?)\r?$", RegexOptions.Multiline);
            var name = Regex.Match(text, @"^name: ([A-Z][a-z]{1,9} \d{1,3}(?:\.\d{1,3}){0,2})\r?$", RegexOptions.Multiline);
            return made.Success && sha.Success ? new NewVersion { Name = name.Groups[1].Value, Made = made.Groups[1].Value, Sha = sha.Groups[1].Value, FullSha = full.Groups[1].Value, Version = version.Groups[1].Value } : null;
        }

        /// <summary>The dates are written so that the later one is also the bigger text.</summary>
        public static bool IsNewer(string made) { return string.CompareOrdinal(made, Built.Date) > 0; }
    }

    /// <summary>
    /// More than one way to start the game, if the build has a play.txt next to it. Each line is a name, a bar and what Unreal
    /// gets told, like: Benchmark|/Game/Maps/BENCH -SomeSetting. Without that file there's just one Play button.
    /// </summary>
    class PlayChoice
    {
        public string Name = "", Tells = "";
        /// <summary>The program it starts.</summary>
        public string Game = "";
        /// <summary>The benchmark map plays by itself and writes down how fast it ran.</summary>
        public bool Bench { get { return Regex.IsMatch(Tells, @"(^|/)BENCH( |$)"); } }

        /// <summary>Which kind of ray tracing it asks the game for, if it says so.</summary>
        public string Mode { get { return Regex.IsMatch(Tells, "-AnimaSWLumen( |$)") ? "Software" : Regex.IsMatch(Tells, "-AnimaHWLumen( |$)") ? "Hardware" : ""; } }

        /// <summary>
        /// The game can't tell by itself if a card does ray tracing. Without it, every benchmark is told to do the light in software, and the
        /// hardware one isn't offered, because both would be the same run.
        /// </summary>
        public static List<PlayChoice> WithoutRays(List<PlayChoice> runs)
        {
            return runs.Where(r => r.Mode != "Hardware" || runs.All(o => o.Mode != "Software")).Select(r => new PlayChoice { Name = r.Name, Game = r.Game, Tells = r.Tells + " -AnimaNoRT" }).ToList();
        }

        static List<PlayChoice> Of(string game)
        {
            var found = game == null ? new List<PlayChoice>() : Read(Path.GetDirectoryName(game));
            foreach (var one in found) one.Game = game;
            return found;
        }

        /// <summary>What comes with the tester goes first. An older game could have the benchmark in it too.</summary>
        public static List<PlayChoice> Benchmarks(string withTester, string game)
        {
            var found = Of(withTester).Where(c => c.Bench).ToList();
            return found.Count > 0 ? found : Of(game).Where(c => c.Bench).ToList();
        }

        /// <summary>The game's own setup goes first. Up to Alpha 1, the tester's setup could put a playable game on. Never the benchmark.</summary>
        public static List<PlayChoice> Games(string withTester, string game)
        {
            var found = Of(game).Where(c => !c.Bench).ToList();
            if (found.Count > 0) return found;
            if (game != null) return new List<PlayChoice> { new PlayChoice { Name = "Play", Game = game } };
            var older = Of(withTester);
            return withTester != null && older.Count == 0 ? new List<PlayChoice> { new PlayChoice { Name = "Play", Game = withTester } } : older.Where(c => !c.Bench).ToList();
        }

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

    /// <summary>A joke on the last page for a few made-up names. No real names in here: everybody can read this file.</summary>
    static class Jokes
    {
        public static string For(string nickname)
        {
            if (Regex.IsMatch(nickname, @"^vard\w*( games)?$", RegexOptions.IgnoreCase)) return "Unlikely, but okay.";
            return nickname.StartsWith("kronk", StringComparison.OrdinalIgnoreCase) ? "Wrong lever!" : null;
        }
    }
}
