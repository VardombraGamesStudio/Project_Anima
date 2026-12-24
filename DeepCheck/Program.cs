using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace AnimaTools
{
    /// <summary>
    /// The small program behind "Look deeper". Windows only shares a few things with an admin, so this one asks for that,
    /// and it's the only part that does. It reads five things, sends them to the app as short lines, and closes.
    /// It takes no orders: the only thing it accepts is the name of the app's private line. It never writes a file,
    /// never changes a setting, and never goes online.
    /// </summary>
    static class Program
    {
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool SetDllDirectoryW(string folder);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(IntPtr window, string text, string title, uint kind);

        static int Main(string[] args)
        {
            // Never loads parts of Windows from the folder someone happened to start this in.
            SetDllDirectoryW("");
            if (args.Length != 1 || !Regex.IsMatch(args[0], "^anima-[0-9a-f]{32}\\z"))
            {
                MessageBoxW(IntPtr.Zero, "This is a small helper for the Project Anima tester tools. It does nothing by itself.\n\nOpen the tester tools and tick \"Look deeper\" instead.\n\nNothing was read.", "Project Anima deeper check", 0x40);
                return 1;
            }
            try
            {
                // Anonymous means the other side can't borrow this program's admin rights.
                using (var line = new NamedPipeClientStream(".", args[0], PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Anonymous))
                {
                    line.Connect(10000);
                    using (var writer = new StreamWriter(line, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" })
                    {
                        Send(writer, "drive", Drives);
                        Send(writer, "dump", CrashFiles);
                        Send(writer, "boot", StartTime);
                        Send(writer, "score", Stability);
                        Send(writer, "files", WindowsFiles);
                        writer.WriteLine("end");
                        line.WaitForPipeDrain();
                    }
                }
                return 0;
            }
            catch { return 2; }   // the app was closed, so there is nobody to tell
        }

        /// <summary>If one reading fails, the others still work.</summary>
        static void Send(StreamWriter writer, string name, Func<IEnumerable<string>> read)
        {
            var lines = new List<string>();
            var why = "failed";
            try { lines = read().ToList(); } catch (Exception problem) { if (Sys.Denied(problem)) why = "denied"; }
            if (lines.Count == 0) lines.Add("fail\t" + name + "\t" + why);
            foreach (var line in lines) writer.WriteLine(line);
        }

        static string Whole(Row row, string field) { return row.Has(field) ? row.Number(field).ToString("0", CultureInfo.InvariantCulture) : "-"; }
        static string Day(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        // ---- 1. HOW WORN EACH DRIVE IS ----
        static IEnumerable<string> Drives()
        {
            return Sys.DriveCounters().Select(d =>
            {
                var name = new string(d.Text("Name").Where(c => c >= ' ' && c < 127).Take(80).ToArray()).Trim();
                if (name == "") name = "A drive without a name";
                if (d.Text("State") != "ok") return "nodrive\t" + name + "\t" + d.Text("State");
                return string.Join("\t", new[] { "drive", name, Whole(d, "Wear"), Whole(d, "Temperature"), Whole(d, "TemperatureMax"), Whole(d, "PowerOnHours"), Whole(d, "ReadErrorsUncorrected"), Whole(d, "WriteErrorsUncorrected") });
            });
        }

        // ---- 2. HOW MANY CRASH FILES THERE ARE ----
        // Only the number and the latest date. The files are never opened.
        static IEnumerable<string> CrashFiles()
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            yield return Count("mini", Path.Combine(windows, "Minidump"));
            var full = new FileInfo(Path.Combine(windows, "MEMORY.DMP"));
            yield return "dump\tfull\t" + (full.Exists ? "1\t" + Day(full.LastWriteTime) : "0\t-");
            var live = new DirectoryInfo(Path.Combine(windows, "LiveKernelReports"));
            if (!live.Exists) yield break;
            var folders = new DirectoryInfo[0];
            var why = "";
            try { folders = live.GetDirectories(); } catch (Exception problem) { why = Sys.Denied(problem) ? "denied" : "failed"; }
            if (why != "") yield return "dump\tlive\t" + why;
            foreach (var folder in folders.Where(f => Regex.IsMatch(f.Name, "^[A-Za-z0-9_-]{1,40}\\z")).Take(20)) yield return Count("live:" + folder.Name, folder.FullName);
        }

        static string Count(string kind, string folder)
        {
            try
            {
                var files = new DirectoryInfo(folder).GetFiles("*.dmp");
                return "dump\t" + kind + "\t" + files.Length + "\t" + (files.Length > 0 ? Day(files.Max(f => f.LastWriteTime)) : "-");
            }
            catch (DirectoryNotFoundException) { return "dump\t" + kind + "\t0\t-"; }
            catch (Exception problem) { return "dump\t" + kind + "\t" + (Sys.Denied(problem) ? "denied" : "failed"); }
        }

        // ---- 3. HOW LONG THE PC TAKES TO START ----
        static IEnumerable<string> StartTime()
        {
            var found = Sys.Records("Microsoft-Windows-Diagnostics-Performance/Operational", "Microsoft-Windows-Diagnostics-Performance", new[] { 100 }, null, 90, "BootTime");
            var times = found.Select(r => { long ms; return Tuple.Create(r.When, long.TryParse(r.Values[0], out ms) ? ms / 1000 : 0); }).Where(t => t.Item2 > 0).ToList();
            if (times.Count > 0) yield return "boot\t" + times[0].Item2 + "\t" + Day(times[0].Item1) + "\t" + Math.Round(times.Average(t => t.Item2)).ToString(CultureInfo.InvariantCulture);
            else yield return "none\tboot";
        }

        // ---- 4. WINDOWS' OWN STABILITY SCORE, 1 TO 10 ----
        static IEnumerable<string> Stability()
        {
            var newest = Sys.Ask("Win32_ReliabilityStabilityMetrics", "SystemStabilityIndex, TimeGenerated", null, @"root\cimv2").Where(r => r.Date("TimeGenerated") != null).OrderByDescending(r => r.Date("TimeGenerated")).FirstOrDefault();
            if (newest != null && newest.Has("SystemStabilityIndex")) yield return "score\t" + Math.Max(0, Math.Min(10, newest.Number("SystemStabilityIndex"))).ToString("0.0", CultureInfo.InvariantCulture) + "\t" + Day(newest.Date("TimeGenerated").Value);
        }

        // ---- 5. IF WINDOWS' OWN FILES ARE FINE ----
        // CheckHealth only looks at a note Windows already keeps. It repairs nothing.
        static IEnumerable<string> WindowsFiles()
        {
            var said = Sys.Run("dism.exe", "/English /Online /Cleanup-Image /CheckHealth", 90);
            if (said.Contains("No component store corruption detected")) yield return "files\tok";
            else if (said.Contains("component store is repairable")) yield return "files\trepair";
            else if (said.Contains("component store cannot be repaired")) yield return "files\tbroken";
        }
    }
}
