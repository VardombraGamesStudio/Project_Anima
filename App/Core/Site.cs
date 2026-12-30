using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>Where the app keeps its own small files. Its program folder can be locked.</summary>
    static class Own
    {
        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vardombra Games", "Project Anima"); } }
    }

    /// <summary>Where a report goes: the dev's website, and this tester's own key for it.</summary>
    class ReportPlace { public string Host = "", Address = "", Key = ""; }

    /// <summary>
    /// The code for the dev's website. Each tester makes their own there, after signing in. It can only add reports. It can't open, list
    /// or delete anything, and one code can be switched off without touching the others. Windows locks it for this Windows
    /// account before it's written down. That keeps other people out, but a program that runs as you could still read it.
    /// </summary>
    static class SiteCode
    {
        const string FileName = "site-code.bin";

        /// <summary>Windows' own lock for small secrets. Set by the real Windows part.</summary>
        public static Func<byte[], byte[]> Lock, Unlock;

        /// <summary>
        /// The fingerprint of the one website this app can send to. The name itself is only in the code someone pastes, so it isn't in the program
        /// or in the public source. Empty means this app can only save reports.
        /// </summary>
        public static string Print = Built.SitePrint;

        /// <summary>
        /// Takes the line from the Tester page: the website's address and 43 letters and numbers. Only a website with the right fingerprint counts,
        /// so a wrong code can't send a report to some other site. Null if it's anything else.
        /// </summary>
        public static ReportPlace Read(string code)
        {
            var found = Regex.Match(code ?? "", @"^\s*https://((?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.){1,4}[a-z]{2,20})/report\s+([A-Za-z0-9_-]{43})\s*$");
            return Print != "" && found.Success && Fingerprint(found.Groups[1].Value) == Print ? new ReportPlace { Host = found.Groups[1].Value, Address = "https://" + found.Groups[1].Value + "/report", Key = found.Groups[2].Value } : null;
        }

        static string lastName = "", lastPrint = "";
        /// <summary>Slow on purpose, so nobody can quickly try a long list of names. Setup/build.py works it out the same way.</summary>
        public static string Fingerprint(string name)
        {
            if (name == lastName) return lastPrint;
            using (var slow = new Rfc2898DeriveBytes(Encoding.ASCII.GetBytes(name), Encoding.ASCII.GetBytes("Project Anima website"), 100000, HashAlgorithmName.SHA256))
                lastPrint = string.Concat(slow.GetBytes(32).Select(b => b.ToString("x2")));
            lastName = name;
            return lastPrint;
        }

        public static bool Keep(string folder, string code)
        {
            var place = Read(code);
            if (place == null || Lock == null) return false;
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, FileName), Lock(Encoding.ASCII.GetBytes(place.Address + " " + place.Key)));
                var kept = Find(folder);
                return kept != null && kept.Key == place.Key;
            }
            catch { return false; }
        }

        /// <summary>Null if there's none, or if Windows can't unlock it, like on another PC.</summary>
        public static ReportPlace Find(string folder)
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, FileName));
                return file.Exists && file.Length <= 5000 && Unlock != null ? Read(Encoding.ASCII.GetString(Unlock(File.ReadAllBytes(file.FullName)))) : null;
            }
            catch { return null; }
        }

        public static void Forget(string folder) { try { File.Delete(Path.Combine(folder, FileName)); } catch { } }

        /// <summary>Takes off the codes someone pasted into a version before Alpha 1.1. They don't work any more.</summary>
        public static void ForgetOld(string folder) { foreach (var name in new[] { "drop-box.txt", "server-code.bin" }) try { File.Delete(Path.Combine(folder, name)); } catch { } }
    }

    /// <summary>
    /// A report that someone wanted to send while the website didn't answer. It stays on this PC, so the next time the app opens it can be
    /// sent without doing the tests again. It never goes by itself: that takes another press on Send. Only the newest one is kept.
    /// </summary>
    static class Unsent
    {
        const string FileName = "unsent-report.txt";

        public static void Keep(string folder, string report)
        {
            try { Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, FileName), report, new UTF8Encoding(false)); } catch { }   // there's still the copy on the desktop
        }

        /// <summary>The report, or null if there's none or something in it changed.</summary>
        public static string Read(string folder)
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, FileName));
                if (!file.Exists || file.Length > 100000) return null;
                var report = File.ReadAllText(file.FullName, Encoding.UTF8);
                return Report.Whole(report) ? report : null;
            }
            catch { return null; }
        }

        public static void Forget(string folder) { try { File.Delete(Path.Combine(folder, FileName)); } catch { } }
    }
}
