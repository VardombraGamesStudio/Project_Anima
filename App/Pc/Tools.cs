using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace AnimaTools
{
    enum FileState { Ok, Missing, Changed }

    /// <summary>
    /// The programs that came with this app: the two open source test programs, and the small one that looks deeper.
    /// Each one's fingerprint is checked right before it starts, so a swapped or damaged one never runs.
    /// </summary>
    class ToolFolder
    {
        public const string GpuTool = "memtest_vulkan-v0.5.0.exe", CpuTool = "FIRESTARTER-windows.exe";

        public static readonly Dictionary<string, string> TestTools = new Dictionary<string, string>
        {
            { GpuTool, "09e67704210762ae8d8ad70fe6d71275eefbe815cc2c0658cd5afc8e231d0df6" },
            { CpuTool, "854c57c3a28a01e2c03b0cc460ca68b676f6bdbce06061e4e454aeedbdbd9aac" }
        };

        // Little files Windows makes by itself.
        static readonly string[] Harmless = { "desktop.ini", "Thumbs.db" };

        readonly string folder;
        readonly Dictionary<string, string> expected;

        public ToolFolder(string folder, Dictionary<string, string> expected) { this.folder = folder; this.expected = expected; }

        public static string Fingerprint(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>Missing also means that virus protection won't let anyone open it.</summary>
        public FileState Check(string name)
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(Path.Combine(folder, name)); } catch { return FileState.Missing; }
            return Fingerprint(bytes) == expected[name] ? FileState.Ok : FileState.Changed;
        }

        /// <summary>An extra file in the folder could be loaded by the programs next to it, so that counts as changed too.</summary>
        public bool Tampered()
        {
            if (!Directory.Exists(folder)) return false;   // then they are just missing
            return expected.Keys.Any(name => Check(name) == FileState.Changed)
                || Directory.GetFileSystemEntries(folder).Any(e => !expected.Keys.Concat(Harmless).Contains(Path.GetFileName(e), StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>How long a file that's in use gets to come free.</summary>
        public static TimeSpan Patience = TimeSpan.FromSeconds(20);

        /// <summary>Virus protection looks at a new program the first time something opens it, and Windows then says that the file is in use. So this waits and asks again.</summary>
        static FileStream Free(string path)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (true)
                try { return File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
                catch (IOException e) { if (e is FileNotFoundException || e is DirectoryNotFoundException || clock.Elapsed > Patience) throw; System.Threading.Thread.Sleep(250); }
        }

        /// <summary>Opens the file while the work runs, so nothing can swap it after its fingerprint was checked.</summary>
        public T Use<T>(string name, Func<string, T> work, T changed)
        {
            var path = Path.Combine(folder, name);
            using (Free(path))
                return Tampered() || Check(name) != FileState.Ok ? changed : work(path);
        }
    }

    /// <summary>A test program that runs in the background. It always ends when its test ends, or when this app closes.</summary>
    class RunningTool : IDisposable
    {
        /// <summary>Ties a program to this app, so Windows ends it if this app closes. Set by the real Windows part.</summary>
        public static Action<Process> Tie = p => { };

        public readonly Process Process;

        public RunningTool(string path, string arguments, string folder)
        {
            Process = Process.Start(new ProcessStartInfo
            {
                FileName = path, Arguments = arguments, WorkingDirectory = folder,
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            });
            try { Tie(Process); } catch { }
            // Everything else on the PC goes first, so the window and its stop button keep working.
            try { Process.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        }

        public void Dispose()
        {
            try { if (!Process.HasExited) { Process.Kill(); Process.WaitForExit(5000); } } catch { }
            Process.Dispose();
        }
    }
}
