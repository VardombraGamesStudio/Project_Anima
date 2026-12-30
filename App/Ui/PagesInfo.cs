using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace AnimaTools
{
    /// <summary>What it reads, the SHA check, updates, the code and help.</summary>
    partial class MainWindow
    {
        void WhatItReads()
        {
            var view = new StackPanel();
            var parts = new PcCheck(win, new Pc()).Parts;
            view.Children.Add(Look.Say("**Every check reads these:**", null, 15));
            foreach (var part in parts) view.Children.Add(Fact(part.Title, part.What, null, 14));
            view.Children.Add(Look.Divider(20, 16));
            view.Children.Add(Look.Say("**Only if you tick \"Look deeper\":**", null, 15));
            foreach (var part in new WindowsErrors(win, new Pc()).Parts) view.Children.Add(Fact(part.Title, part.What, null, 14));
            view.Children.Add(Fact(DeepCheck.Title, DeepCheck.What, null, 14));
            view.Children.Add(Look.Divider(20, 16));
            view.Children.Add(Fact("Only if they're there", "**Your notes**, if you wrote any. **Your benchmark results**, from the file the game's own benchmark writes. And if a test never finished: **which one, when**, and the **restart and blue screen code** Windows wrote down after it. All of it is in the report you see before it goes, and you can leave your notes and the benchmark out.", null, 14));
            view.Children.Add(Look.Divider(20, 16));
            view.Children.Add(Look.Say("**Never:** your files, photos, passwords, browsing, window titles, PC name, username, serial numbers or internet address.", null, 15));
            Show("What does it read?", "Only things that help a game run well, and only after you say yes.", "It goes online for three things, each after you press something: sending a report, checking for updates, and opening a web page.", view);
        }

        // ---- "CHECK THE SHA" ----
        /// <summary>With an update, the wanted SHA is already filled in, and a file that matches can be installed from here.</summary>
        void Sha(NewVersion update)
        {
            string file = null, sha = null;
            var stop = false;
            var name = Look.Raw("No file picked yet. You can also drop one on this window.", Look.Dust, 14.5, 8);
            var bar = new Bar { Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            var number = Look.Type("The file's SHA-256", "", true, true);
            number.FontFamily = Look.Mono; number.FontSize = 13; number.Visibility = Visibility.Collapsed; number.Margin = new Thickness(0, 6, 0, 0);
            var paste = Look.Type("Paste the SHA the dev posted", update == null ? "" : update.Sha, true);
            paste.FontFamily = Look.Mono; paste.FontSize = 13; paste.MinHeight = 56; paste.Margin = new Thickness(0, 6, 0, 0); paste.MaxLength = 2000;
            var answer = Look.Heading("", 25, 14);
            var more = Look.Say("", null, 14.5, 2);
            var install = Look.Press("Install it", () =>
            {
                try
                {
                    // Looks once more, in case the file changed since the check. While it's held open like this, no program can swap it.
                    using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        if (ShaCheck.OfFile(file, p => { }, () => false) != sha) { sha = null; more.Text = "The file changed just now, so it wasn't opened. Pick it again."; return; }
                        using (Process.Start(new ProcessStartInfo { FileName = file, UseShellExecute = true })) { }
                    }
                    Close();
                }
                catch { more.Text = "Windows didn't start it. Open the file yourself instead."; }
            }, true);
            install.Visibility = Visibility.Collapsed;
            Action compare = () =>
            {
                answer.Text = more.Text = "";
                install.Visibility = Visibility.Collapsed;
                // The setup with the benchmark in it has its own SHA on that page.
                if (update != null && sha != null && sha == update.FullSha && paste.Text != sha) { paste.Text = sha; return; }
                if (sha == null || paste.Text.Trim() == "") return;
                switch (ShaCheck.Compare(sha, paste.Text))
                {
                    case ShaAnswer.Same:
                        answer.Text = "They match"; answer.Foreground = Look.Moss;
                        more.Text = update != null ? "This is the file the dev made. The setup closes this app and puts the new version over the old one." : "This file is exactly the one that SHA belongs to. That only means something if you got the SHA from the dev's own page or message.";
                        if (update != null && file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) install.Visibility = Visibility.Visible;
                        break;
                    case ShaAnswer.Different:
                        answer.Text = "NOT the same. Don't run it"; answer.Foreground = Look.Ember;
                        more.Text = "It could be an older version, a broken download, or someone changed it. Download it again from the dev. Still different? Delete it and tell the dev: " + Settings.Email;
                        break;
                    default:
                        answer.Text = "That's not a whole SHA"; answer.Foreground = Look.Gold;
                        more.Text = "A SHA-256 is 64 letters and numbers. Copy all of it, and only one. A 40-character one is SHA-1, which is a different kind.";
                        break;
                }
            };
            Action<string> read = path =>
            {
                file = path; sha = null;
                name.Text = Path.GetFileName(path); name.Foreground = Look.Bone;
                number.Visibility = Visibility.Collapsed; bar.Visibility = Visibility.Visible; bar.Part = 0;
                compare();
                Later(() => { try { return ShaCheck.OfFile(path, p => Now(() => bar.Part = p), () => stop || file != path); } catch { return ""; } }, got =>
                {
                    if (got == null || file != path) return;
                    bar.Visibility = Visibility.Collapsed;
                    if (got == "") { name.Text = "That file couldn't be read. Is it still open or downloading?"; name.Foreground = Look.Gold; return; }
                    sha = got; number.Text = got; number.Visibility = Visibility.Visible;
                    compare();
                });
            };
            paste.TextChanged += (s, e) => compare();
            var pick = Look.Press("Pick a file", () => { var ask = new OpenFileDialog { Title = "Pick the file to check", Filter = "All files|*.*", CheckFileExists = true }; if (ask.ShowDialog(this) == true) read(ask.FileName); }, update == null);
            var view = Look.Stack(Look.Heading("1. The file", 21), Look.Row(8, pick), name, bar, number,
                Look.Heading(update == null ? "2. The SHA the dev posted" : "2. The SHA from the dev's page", 21, 16), paste, answer, more, Look.Row(10, install),
                Look.Divider(12, 12), Look.Say("**Don't trust this app either?** Good. Windows can do it too: search for PowerShell, open it, type **Get-FileHash** and a space, drag the file in and press Enter.", null, 14),
                Look.Say("This app's own SHA-256:", Look.Dust, 13, 10), Mine());
            view.Background = System.Windows.Media.Brushes.Transparent;
            AllowDrop = true;
            view.Unloaded += (s, e) => { stop = true; AllowDrop = false; dropped = null; };
            dropped = read;
            Show("Check the SHA", "A SHA is a file's **fingerprint**. Change one letter in the file and it comes out completely different.", "Do this **before** you open a setup file, and get the SHA from the dev's own page.", view, Updates.Place == "" ? null : Look.Row(0, Look.Press("Open the dev's page", () => Browsers.Open(Updates.Page))));
        }

        TextBox Mine() { var box = Look.Type("This app's own SHA-256", mySha, true, true); box.FontFamily = Look.Mono; box.FontSize = 12.5; box.Margin = new Thickness(0, 4, 0, 0); return box; }

        Action<string> dropped;
        protected override void OnDrop(DragEventArgs e)
        {
            var files = e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
            if (dropped != null && files != null && files.Length == 1 && File.Exists(files[0])) dropped(files[0]);
        }

        // ---- "CHECK FOR UPDATES" ----
        void CheckUpdates()
        {
            const string title = "Updates";
            var mine = "**You have " + Settings.Name + ", made on " + Built.Date + ".**";
            if (Updates.Place == "") { Show(title, "", "", Look.Say(mine + " There's no update page yet. The dev will send new versions by message.", null, 16)); return; }
            Show(title, "This only looks at one small text file on the dev's GitHub page.", "GitHub sees your internet address, like any website you open.", Look.Say(mine + " Looking for a newer one...", null, 16));
            var here = shown;
            Later(() => { try { return Tuple.Create(true, Updates.Look()); } catch { return Tuple.Create(false, (NewVersion)null); } }, got =>
            {
                if (shown != here) return;   // they went to another page
                UIElement view, buttons = null;
                if (!got.Item1 || got.Item2 == null) { view = Look.Say("The page couldn't be read. Check your internet, or ask the dev.", null, 16); buttons = Look.Row(0, Look.Press("Try again", CheckUpdates, true)); }
                else if (got.Item2.Made == "") view = Look.Say("Nothing is posted there yet, so there's nothing to update to. The dev will say so when there is.", null, 16);
                else if (!Updates.IsNewer(got.Item2.Made)) view = Look.Stack(Look.Heading("Nothing newer is posted", 28, 0, Look.Moss), Look.Say(mine + " Test versions can be on the dev's website before they're posted here. If there's a newer one there, use that.", null, 15, 6));
                else
                {
                    view = Look.Stack(Look.Heading("There's a newer one", 28, 0, Look.Ember), Look.Say(mine + " The new one" + (got.Item2.Shown != "" ? " is **" + got.Item2.Shown + "** and" : "") + " was made on **" + got.Item2.Made + "**.", null, 15, 6),
                        Promise(1, "Get the new setup **on the dev's website**, where you got this one. The small update is enough, and it keeps your benchmark."), Promise(2, "Come back here and press **I have it**."), Promise(3, "Pick the file. The app checks it's the real one, and then you can install it."));
                    buttons = Look.Row(0, Look.Press("I have it", () => Sha(got.Item2), true));
                }
                Show(title, "This only looks at one small text file on the dev's GitHub page.", "This app never downloads or installs anything by itself.", view, buttons);
            });
        }

        void SeeCode()
        {
            var folder = Path.Combine(Look.Folder, "source");
            try { if (Directory.Exists(folder)) { Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true }); return; } } catch { }
            Notice("See the code", "The code should be in a folder called \"source\", next to this app. It isn't there, so ask the dev for it: " + Settings.Email);
        }

        void Help()
        {
            var view = Look.Stack(
                Fact("Why did Windows warn me?", "That's **normal for a small homemade app**. Windows warns about files it hasn't seen before, not just bad ones. But if it said it **found a virus or threat**, that's different. Close this and tell the dev. **Never turn off your virus protection for this app**, and never run it as admin. It doesn't need either one.", null, 0),
                Fact("Can it break my PC?", "The check can't, because it only reads. The tests make your PC work hard, so one that already has a problem **can freeze or restart**. That's why they're optional."),
                Fact("A test program is missing", "Your virus protection may have removed it, because it doesn't like programs that push a PC this hard. **Don't turn yours off.** Tell the dev instead."),
                Fact("How do I get rid of it?", "Uninstall it like any other app: Settings, Apps, Project Anima Tester. The reports on your desktop stay until you delete them. Notes you didn't send are removed with it."),
                Fact("Something else?", "Ask the dev in chat, or email **" + Settings.Email + "**."));
            Button copy = null;
            copy = Look.Press("Copy the email address", () => { try { Clipboard.SetDataObject(Settings.Email, true); copy.Content = "Copied"; } catch { } });
            Show("Get help", "No question is too small. If it confused you, it'll confuse someone else too.", Settings.FullName + ", made " + Built.Date + ".", view, Look.Row(0, copy, Look.Press("Known issues", KnownIssues)));
        }

        void KnownIssues()
        {
            var view = new StackPanel();
            foreach (var issue in Known.Issues) view.Children.Add(Fact(issue.Key, issue.Value, null, view.Children.Count == 0 ? 0 : 16));
            Show("Known issues", "The dev knows about these already, so you don't have to report them.", "Something that isn't on this list? **Tell the dev**, even if it's small.", view, Look.Row(0, Look.Press("Report a problem", () => Problem("")), Look.Press("Go back", Help)));
        }
    }
}
