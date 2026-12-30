using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace AnimaTools
{
    /// <summary>Where the app starts.</summary>
    static class Start
    {
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool SetDllDirectoryW(string folder);

        [STAThread]
        static void Main()
        {
            // Never loads parts of Windows from whatever folder it happened to be started in.
            SetDllDirectoryW("");
            bool first;
            using (new Mutex(true, @"Local\VardombraGames.ProjectAnimaTools", out first))
            {
                if (!first) { MessageBox.Show("It's already open. Look for it on your taskbar.", "Project Anima tester tools"); return; }
                SiteCode.Host = SiteCode.ReadHost(System.IO.Path.GetDirectoryName(Look.Folder)); SiteCode.Lock = Secrets.Lock; SiteCode.Unlock = Secrets.Unlock;
                RunningTool.Tie = RealWindows.Tie;
                var app = new Application();
                var told = false;
                app.DispatcherUnhandledException += (s, e) =>
                {
                    e.Handled = true;
                    // Only the first one gets a window. Something that breaks over and over would open them without an end.
                    if (told) return;
                    told = true;
                    CrashNote.Write(Own.Folder, e.Exception);
                    MessageBox.Show("Something in this app broke. Your PC is fine.\n\nClose it and open it again. It wrote down what went wrong, and it will help you tell the dev.\n\n" + e.Exception.GetType().Name + (e.Exception.TargetSite == null ? "" : " in " + e.Exception.TargetSite.Name), "Project Anima tester tools");
                };
                // This one can't be stopped from closing the app, but it can be written down.
                AppDomain.CurrentDomain.UnhandledException += (s, e) => CrashNote.Write(Own.Folder, e.ExceptionObject as Exception);
                SiteCode.ForgetOld(Own.Folder);
                var window = new MainWindow();
                window.Loaded += (s, e) => Music.Update();
                app.Run(window);
            }
        }

#if DEMO
        // Only for taking pictures and trying the pages without a real Windows. Never in the app that people get.
        public static IWindows Windows() { return Demo.Windows(); }
        public static DeepState Deep(ToolFolder folder, List<string> lines) { return Demo.Deep(folder, lines); }
        public static int Pace(int normal) { return Demo.Pace; }
#else
        public static IWindows Windows() { return new RealWindows(); }
        public static DeepState Deep(ToolFolder folder, List<string> lines) { return DeepRunner.Run(folder, lines); }
        public static int Pace(int normal) { return normal; }
#endif
    }
}
