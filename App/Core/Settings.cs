using System;

namespace AnimaTools
{
    /// <summary>The numbers and names worth changing, all in one place.</summary>
    static partial class Settings
    {
        /// <summary>The tester's own version. It has nothing to do with the game's. Common.props has the same one, and Setup/build.py checks that.</summary>
        public const string Version = "1.0.0-alpha.10";
        /// <summary>Goes up when the lines of the report change in a way that someone who reads them has to know about.</summary>
        public const int ReportFormat = 2;
        public const string Maker = "Vardombra Games";
        public const string Email = "vardombragames@proton.me";

        // How long each test runs, in seconds. The processor test is a few short bursts with a rest after each one.
        public static int SlotSeconds = 15, SlotPause = 600;   // the pause is in milliseconds, between two looks
        public static int GpuSeconds = 370;
        public static double GpuRest = 18;   // the memory test program sleeps for 15 seconds once, and the card needs a moment to get back up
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
