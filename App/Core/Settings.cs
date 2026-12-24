using System;

namespace AnimaTools
{
    /// <summary>The numbers and names worth changing, all in one place.</summary>
    static partial class Settings
    {
        public const string Version = "1";
        public const string Maker = "Vardombra Games";
        public const string Email = "vardombragames@proton.me";

        // How long each test runs, in seconds. The processor test is a few short bursts with a rest after each one.
        public static int GpuSeconds = 370;
        public static int RamSeconds = 120;
        public static double RamShare = 0.75;   // of the free memory
        public static int[] CpuRounds = { 10, 30, 60, 60 };
        public static int CpuRest = 8;

        /// <summary>The graphics card test stops at this temperature, in degrees C.</summary>
        public const int GpuLimit = 85;

        /// <summary>How far back it looks in Windows' own lists.</summary>
        public const int Days = 30;

        // Built.Date, Built.DeepCheckSha and Built.Updates are filled in when the program gets built. See App.csproj.
        // The address of the dev's private Drive folder isn't in here at all. It comes in its own small file.
    }
}
