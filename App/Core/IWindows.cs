using System;
using System.Collections.Generic;

namespace AnimaTools
{
    class ScreenMode { public int Wide, Tall, Hz, MostHz; public bool Main; }

    class RunningProgram { public int Id; public string Name; public bool HasWindow; public double Bytes; public double CpuSeconds; }

    /// <summary>Free is what nobody uses right now. Promise is how much Windows can still hand out, and that can run out first.</summary>
    struct MemoryLeft { public double Free, Promise; }

    /// <summary>A light drawing job on one graphics card, to wake it up. It ends when it's disposed.</summary>
    abstract class CardWork : IDisposable
    {
        /// <summary>Goes up while the card really draws.</summary>
        public volatile int Pictures;
        /// <summary>Why it stopped or never began, or empty.</summary>
        public volatile string Trouble = "";
        public abstract void Dispose();
    }

    /// <summary>
    /// Everything this program asks Windows for. It's all reading, except Draw. The real one is in RealWindows.cs,
    /// and the tests use a pretend one.
    /// </summary>
    interface IWindows
    {
        /// <summary>Asks Windows' management service (WMI) a question. Only the named fields are asked for.</summary>
        List<Row> Ask(string what, string fields, string where = null, string space = @"root\cimv2");
        object Registry(string path, string name);
        string[] RegistryFolders(string path);
        /// <summary>Runs one of Windows' own programs from its System32 folder and gives back what it said.</summary>
        string Run(string program, string arguments);
        /// <summary>Records of the last 30 days, newest first, up to Record.Most. No such list or no records means an empty list.</summary>
        List<Record> Records(string list, string source, int[] ids, int[] levels);
        /// <summary>"Online", "Offline" or empty.</summary>
        string PowerPlug();
        List<ScreenMode> Screens();
        /// <summary>The highest DirectX 12 level that works, like "12_2", or null.</summary>
        string DirectX12();
        /// <summary>How much memory is left, in bytes.</summary>
        MemoryLeft MemoryLeft();
        /// <summary>The graphics card with this word in its name, in degrees C. Bus says which one, and -1 means the warmest. 0 if Windows doesn't know.</summary>
        int CardHeat(string maker, int bus);
        /// <summary>Starts the light drawing for the card slot test. Bus says on which card.</summary>
        CardWork Draw(int bus);
        /// <summary>0 is good, 1 isn't watched, 2 is poor and 3 is snoozing.</summary>
        int VirusProtection();
        List<RunningProgram> Programs();
        void Wait(int milliseconds);
        DateTime Now { get; }
    }
}
