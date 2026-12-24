using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AnimaTools
{
    /// <summary>The real Windows. See IWindows.cs for what each one is for.</summary>
    class RealWindows : IWindows
    {
        public List<Row> Ask(string what, string fields, string where, string space) { return Sys.Ask(what, fields, where, space); }
        public string Run(string program, string arguments) { return Sys.Run(program, arguments, 15); }
        public List<Record> Records(string list, string source, int[] ids, int[] levels) { return Sys.Records(list, source, ids, levels, Settings.Days); }
        public void Wait(int milliseconds) { Thread.Sleep(milliseconds); }
        public DateTime Now { get { return DateTime.Now; } }

        // Every folder is opened for reading only.
        static RegistryKey Open(string path)
        {
            var root = path.StartsWith("HKLM") ? Registry.LocalMachine : Registry.CurrentUser;
            return root.OpenSubKey(path.Substring(5), false);
        }
        object IWindows.Registry(string path, string name) { using (var key = Open(path)) return key == null ? null : key.GetValue(name); }
        public string[] RegistryFolders(string path) { using (var key = Open(path)) return key == null ? new string[0] : key.GetSubKeyNames(); }

        public string PowerPlug()
        {
            var plug = SystemInformation.PowerStatus.PowerLineStatus;
            return plug == PowerLineStatus.Unknown ? "" : plug.ToString();
        }

        public List<ScreenMode> Screens()
        {
            return Screen.AllScreens.Select(screen =>
            {
                var now = Mode(screen.DeviceName, -1);   // -1 is the one in use right now
                if (now == null) return null;
                now.Main = screen.Primary;
                now.MostHz = now.Hz;
                for (var i = 0; ; i++)
                {
                    var other = Mode(screen.DeviceName, i);
                    if (other == null) return now;
                    if (other.Wide == now.Wide && other.Tall == now.Tall) now.MostHz = Math.Max(now.MostHz, other.Hz);
                }
            }).ToList();
        }

        static ScreenMode Mode(string screen, int number)
        {
            var bytes = new byte[220];                           // Windows calls this block DEVMODE
            BitConverter.GetBytes((short)220).CopyTo(bytes, 68); // its own size
            if (!EnumDisplaySettingsW(screen, number, bytes)) return null;
            return new ScreenMode { Wide = BitConverter.ToInt32(bytes, 172), Tall = BitConverter.ToInt32(bytes, 176), Hz = BitConverter.ToInt32(bytes, 184) };
        }

        public string DirectX12()
        {
            // Asks if it could be started at each level. Nothing really gets started.
            var id = new Guid("189819f1-1db6-4b57-be54-1821339b85f7");
            var levels = new[] { Tuple.Create(0xc200, "12_2"), Tuple.Create(0xc100, "12_1"), Tuple.Create(0xc000, "12_0"), Tuple.Create(0xb100, "11_1"), Tuple.Create(0xb000, "11_0") };
            var best = levels.FirstOrDefault(l => D3D12CreateDevice(IntPtr.Zero, l.Item1, ref id, IntPtr.Zero) >= 0);
            return best == null ? null : best.Item2;
        }

        public MemoryLeft MemoryLeft()
        {
            var facts = new byte[64];                            // Windows calls this block MEMORYSTATUSEX
            BitConverter.GetBytes(64).CopyTo(facts, 0);          // its own size
            if (!GlobalMemoryStatusEx(facts)) throw new InvalidOperationException();
            return new MemoryLeft { Free = BitConverter.ToUInt64(facts, 16), Promise = BitConverter.ToUInt64(facts, 32) };
        }

        /// <summary>The same reading Task Manager shows. The numbers below are places in blocks of memory that Windows fills in.</summary>
        public int CardHeat(string maker, int bus)
        {
            const int one = 20, most = 32, namePlace = 8, heatPlace = 62;
            var hottest = 0;
            var list = Marshal.AllocHGlobal(one * most);
            try
            {
                var cards = new CardList { Count = most, Cards = list };
                if (D3DKMTEnumAdapters2(ref cards) < 0) return 0;
                for (var i = 0; i < Math.Min(cards.Count, most); i++)
                {
                    var card = Marshal.ReadInt32(list, i * one);
                    try
                    {
                        var name = AskCard(card, namePlace, 2080);   // four texts of 260 letters, the first one is the name
                        if (name == null || Encoding.Unicode.GetString(name, 0, 520).Split('\0')[0].IndexOf(maker, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (bus >= 0 && Bus(card) != bus) continue;
                        var facts = AskCard(card, heatPlace, 64);    // Windows calls this block D3DKMT_ADAPTER_PERFDATA
                        if (facts != null) hottest = Math.Max(hottest, (int)Math.Round(BitConverter.ToUInt32(facts, 56) / 10.0));   // in tenths of a degree
                    }
                    finally { D3DKMTCloseAdapter(ref card); }
                }
            }
            finally { Marshal.FreeHGlobal(list); }
            return hottest;
        }

        public CardWork Draw(int bus) { return new Drawing(bus); }

        /// <summary>Where a card is plugged in, by the number DirectX uses for it. -1 if Windows doesn't say.</summary>
        public static int BusOf(long id)
        {
            var one = new CardOpen { Id = id };
            if (D3DKMTOpenAdapterFromLuid(ref one) < 0) return -1;
            try { return Bus(one.Card); } finally { D3DKMTCloseAdapter(ref one.Card); }
        }

        static int Bus(int card)
        {
            var place = AskCard(card, 6, 12);   // Windows calls this block D3DKMT_ADAPTERADDRESS, and the bus comes first
            return place == null ? -1 : BitConverter.ToInt32(place, 0);
        }

        static byte[] AskCard(int card, int what, int size)
        {
            var place = Marshal.AllocHGlobal(size);
            try
            {
                var facts = new byte[size];
                Marshal.Copy(facts, 0, place, size);   // starts out empty
                var question = new CardQuestion { Card = card, What = what, Place = place, Size = size };
                if (D3DKMTQueryAdapterInfo(ref question) < 0) return null;
                Marshal.Copy(place, facts, 0, size);
                return facts;
            }
            finally { Marshal.FreeHGlobal(place); }
        }

        [StructLayout(LayoutKind.Sequential)] struct CardList { public int Count; public IntPtr Cards; }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct CardOpen { public long Id; public int Card; }
        [StructLayout(LayoutKind.Sequential)] struct CardQuestion { public int Card, What; public IntPtr Place; public int Size; }

        public int VirusProtection()
        {
            int health;
            if (WscGetSecurityProviderHealth(4, out health) != 0) throw new InvalidOperationException();   // 4 means virus protection
            return health;
        }

        public List<RunningProgram> Programs()
        {
            var list = new List<RunningProgram>();
            foreach (var process in Process.GetProcesses())
                using (process)
                    try
                    {
                        var one = new RunningProgram { Id = process.Id, Name = process.ProcessName, HasWindow = process.MainWindowHandle != IntPtr.Zero, Bytes = process.WorkingSet64 };
                        // Windows keeps this one to itself for programs that run as admin.
                        try { one.CpuSeconds = process.TotalProcessorTime.TotalSeconds; } catch { }
                        list.Add(one);
                    }
                    catch (InvalidOperationException) { }   // it closed just now
            return list;
        }

        // ---- FOR THE TESTS ----
        /// <summary>Asks Windows not to sleep or turn the screen off during a test. It wears off by itself when the app closes.</summary>
        public static void StayAwake(bool on) { SetThreadExecutionState(on ? 0x80000003 : 0x80000000); }

        static IntPtr leash;

        /// <summary>Puts a test program on a leash, so Windows ends it when this app closes, even if the app crashes.</summary>
        public static void Tie(Process process)
        {
            if (leash == IntPtr.Zero)
            {
                leash = CreateJobObjectW(IntPtr.Zero, null);
                var limits = new byte[144];                           // Windows calls this block JOBOBJECT_EXTENDED_LIMIT_INFORMATION
                BitConverter.GetBytes(0x2000).CopyTo(limits, 16);     // end everything when the leash is gone
                SetInformationJobObject(leash, 9, limits, limits.Length);
            }
            AssignProcessToJobObject(leash, process.Handle);
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("user32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool EnumDisplaySettingsW(string screen, int mode, byte[] settings);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("d3d12.dll")] static extern int D3D12CreateDevice(IntPtr adapter, int level, ref Guid id, IntPtr device);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref CardList list);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref CardQuestion question);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref int card);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromLuid(ref CardOpen card);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("wscapi.dll")] static extern int WscGetSecurityProviderHealth(int providers, out int health);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx([In, Out] byte[] facts);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr security, string name);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] info, int size);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    }
}
