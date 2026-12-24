using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>Where a report goes: an address, and for the dev's own server also this tester's own key.</summary>
    class ReportPlace
    {
        public string Address = "", Key = "";
        /// <summary>The dev's own server, instead of the Google Drive folder.</summary>
        public bool Server { get { return Key != ""; } }
    }

    /// <summary>
    /// The code for the dev's own server: its address and one tester's key. The key can only add reports. It can't open, list or
    /// delete anything, and the dev can switch off one key without touching the others. Windows locks it for this Windows
    /// account before it's written down. That keeps other people out, but a program that runs as you could still read it.
    /// </summary>
    static class ServerCode
    {
        const string FileName = "server-code.bin";

        /// <summary>Windows' own lock for small secrets. Set by the real Windows part.</summary>
        public static Func<byte[], byte[]> Lock, Unlock;

        /// <summary>
        /// Like "https://builds.name.ts.net/report" and 43 letters and numbers. Only addresses inside a private Tailscale network
        /// count, so a wrong code can't send a report to some other site. Null if it's anything else.
        /// </summary>
        public static ReportPlace Read(string code)
        {
            var found = Regex.Match(code ?? "", @"^\s*(https://(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.){2,3}ts\.net(?::[1-9]\d{1,4})?/report)\s+([A-Za-z0-9_-]{43})\s*$");
            return found.Success ? new ReportPlace { Address = found.Groups[1].Value, Key = found.Groups[2].Value } : null;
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
    }
}
