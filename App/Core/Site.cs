using System;
using System.IO;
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
    class ReportPlace { public string Address = "", Key = ""; }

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

        /// <summary>The one website this app can send to, like "name.example.com". Empty means it can only save reports.</summary>
        public static string Host = "";

        /// <summary>
        /// The website's name comes in a small file next to the setup, and not in the public code. Only a plain name counts: no other path, no port,
        /// no user name in front.
        /// </summary>
        public static string ReadHost(string folder)
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, "report-site.txt"));
                var name = file.Exists && file.Length <= 300 ? File.ReadAllText(file.FullName).Trim() : "";
                return Regex.IsMatch(name, @"^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.){1,4}[a-z]{2,20}\z") ? name : "";
            }
            catch { return ""; }
        }

        /// <summary>
        /// Takes the line from the Tester page: the website's address and 43 letters and numbers. Only the website above counts, so a wrong code
        /// can't send a report to some other site. Null if it's anything else.
        /// </summary>
        public static ReportPlace Read(string code)
        {
            if (Host == "") return null;
            var address = "https://" + Host + "/report";
            var found = Regex.Match(code ?? "", @"^\s*" + Regex.Escape(address) + @"\s+([A-Za-z0-9_-]{43})\s*$");
            return found.Success ? new ReportPlace { Address = address, Key = found.Groups[1].Value } : null;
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
