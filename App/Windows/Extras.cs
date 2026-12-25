using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace AnimaTools
{
    /// <summary>
    /// Starts the small program that looks deeper. Windows asks the person for admin, and only that program gets it.
    /// This app keeps its normal rights the whole time.
    /// </summary>
    static class DeepRunner
    {
        public const string Program = "ProjectAnimaDeepCheck.exe";

        /// <summary>Windows' own number for what went wrong, for the report.</summary>
        public static string Said = "";

        public static DeepState Run(ToolFolder folder, List<string> lines)
        {
            Said = "";
            try { return folder.Use(Program, path => Talk(path, lines), DeepState.Changed); }
            catch (FileNotFoundException) { return DeepState.Missing; }
            catch (DirectoryNotFoundException) { return DeepState.Missing; }
            catch (Exception problem) { Said = problem.GetType().Name + (problem is IOException ? " " + (problem.HResult & 0xFFFF) : ""); return DeepState.Failed; }
        }

        static DeepState Talk(string path, List<string> lines)
        {
            // A private line with a name nobody can guess. Things only come in through it, nothing goes out.
            var name = "anima-" + Guid.NewGuid().ToString("N");
            using (var line = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            {
                Process helper;
                try { helper = Process.Start(new ProcessStartInfo { FileName = path, Arguments = name, Verb = "runas", UseShellExecute = true, WorkingDirectory = Environment.SystemDirectory }); }
                catch (Win32Exception e) { Said = "error " + e.NativeErrorCode; return e.NativeErrorCode == 1223 ? DeepState.SaidNo : DeepState.Failed; }   // 1223 means the person said no
                using (helper)
                {
                    // Virus protection can hold a new program back while it looks at it, so this waits up to two minutes.
                    var joined = line.WaitForConnectionAsync();
                    var clock = Stopwatch.StartNew();
                    while (!joined.Wait(250))
                    {
                        if (Gone(helper) && !joined.Wait(1000)) return DeepState.Closed;
                        if (clock.Elapsed.TotalSeconds > 120) return DeepState.Silent;
                    }
                    // Only the program that was just started may talk here.
                    uint id;
                    if (!GetNamedPipeClientProcessId(line.SafePipeHandle, out id) || id != helper.Id) return DeepState.Stranger;
                    var reading = Task.Run(() =>
                    {
                        using (var reader = new StreamReader(line, Encoding.UTF8, false, 1024, true))
                        {
                            var text = new StringBuilder();
                            for (var c = reader.Read(); c >= 0 && lines.Count < 200; c = reader.Read())
                            {
                                if (c != '\n') { if (text.Length < 500) text.Append((char)c); continue; }
                                if (text.ToString() == "end") return true;
                                lock (lines) lines.Add(text.ToString());
                                text.Clear();
                            }
                            return false;
                        }
                    });
                    // Stopped halfway? What did arrive still counts, and the rest shows up as "could not be read".
                    try { reading.Wait(150000); } catch (AggregateException) { }
                    lock (lines) return lines.Count > 0 ? DeepState.Done : Gone(helper) ? DeepState.Closed : DeepState.Silent;
                }
            }
        }

        /// <summary>False if Windows won't say, because then it's better to keep waiting.</summary>
        static bool Gone(Process helper) { try { return helper.HasExited; } catch (Win32Exception) { return false; } catch (InvalidOperationException) { return false; } }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint id);
    }

    /// <summary>Windows' own lock for small secrets (DPAPI). Only the same Windows account on the same PC can open it again.</summary>
    static class Secrets
    {
        public static byte[] Lock(byte[] plain) { return ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser); }
        public static byte[] Unlock(byte[] locked) { return ProtectedData.Unprotect(locked, null, DataProtectionScope.CurrentUser); }
    }

    class Browser { public string Name, Program; }

    /// <summary>Opens web pages. Only ever addresses that are written in this app, and only after a press.</summary>
    static class Browsers
    {
        /// <summary>The first one is always the person's usual browser. The rest come from Windows' own list.</summary>
        public static List<Browser> Installed()
        {
            var list = new List<Browser> { new Browser { Name = "Your usual browser" } };
            foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
                try
                {
                    using (var all = root.OpenSubKey(@"SOFTWARE\Clients\StartMenuInternet", false))
                        foreach (var folder in all == null ? new string[0] : all.GetSubKeyNames())
                            using (var one = all.OpenSubKey(folder, false))
                            using (var command = all.OpenSubKey(folder + @"\shell\open\command", false))
                            {
                                var name = Text.Clean(one.GetValue(null) as string, 30).Trim();
                                var found = Regex.Match(command == null ? "" : command.GetValue(null) as string ?? "", "^\\s*\"?([A-Za-z]:\\\\[^\"]+?\\.exe)\"?\\s*$", RegexOptions.IgnoreCase);
                                if (name == "" || name == "Internet Explorer" || !found.Success || !File.Exists(found.Groups[1].Value)) continue;
                                if (!list.Any(b => string.Equals(b.Program, found.Groups[1].Value, StringComparison.OrdinalIgnoreCase))) list.Add(new Browser { Name = name, Program = found.Groups[1].Value });
                            }
                }
                catch { }
            return list;
        }

        public static bool Open(string address, Browser with = null)
        {
            if (!Regex.IsMatch(address, "^https://[A-Za-z0-9./_?=#-]+$")) return false;
            try
            {
                if (with == null || with.Program == null) Process.Start(new ProcessStartInfo { FileName = address, UseShellExecute = true });
                else Process.Start(new ProcessStartInfo { FileName = with.Program, Arguments = address, UseShellExecute = false });
                return true;
            }
            catch { return false; }
        }
    }

    /// <summary>The quiet music in the background. Windows plays the file by itself, over and over.</summary>
    static class Music
    {
        static bool wanted = true, held;
        static string Song { get { return Path.Combine(Look.Folder, "art", "music.wav"); } }
        public static bool Exists { get { return File.Exists(Song); } }
        public static bool On { get { return wanted; } set { wanted = value; Update(); } }
        /// <summary>It goes quiet while a test runs, so people can hear their fans.</summary>
        public static bool Held { set { held = value; Update(); } }

        public static void Update()
        {
            try
            {
                if (wanted && !held && Exists) PlaySoundW(Song, IntPtr.Zero, 0x20000 | 0x8 | 0x1 | 0x2);   // a file, looping, in the background, and no beep if it fails
                else PlaySoundW(null, IntPtr.Zero, 0);
            }
            catch { }
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("winmm.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool PlaySoundW(string sound, IntPtr module, uint how);
    }
}
