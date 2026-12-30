# Security

## Report a problem

Found something unsafe, or did your antivirus name a threat? Email **vardombragames@proton.me** with what it said, the name of the file and your version. Please don't put details of a security hole in a public issue first.

## What runs on your PC, and why

| Program | What it does | Admin? |
| --- | --- | --- |
| `Project-Anima-Tester-Setup-….exe` | Copies the app and the benchmark into the folder you pick and adds shortcuts. It doesn't go online. With "Everyone", it also runs Microsoft's own installer for the parts Unreal games need, if the benchmark brings it. `Project-Anima-Tester-Update-….exe` is the same without the benchmark, and keeps the one you have. | Only if you pick "Everyone on this PC" |
| `Project-Anima-Game-Setup-….exe` | The same for the game itself, which isn't open source. | Only if you pick "Everyone on this PC" |
| `ProjectAnimaTools.exe` | The app. It reads your parts and settings, shows them, and runs the tests you pick. It does the memory test and the card slot test itself. The slot test draws small hidden pictures with DirectX, which is part of Windows. | Never |
| `ProjectAnimaDeepCheck.exe` | Reads drive wear, crash files and Windows' own file check, then closes. It only starts if you tick "Look deeper". | Yes, Windows asks you |
| `memtest_vulkan-v0.5.0.exe` | Open source test for graphics card memory. | Never |
| `FIRESTARTER-windows.exe` | Open source test for the processor. | Never |

Before the app starts one of the last three, it checks that the file's SHA-256 is the one it was built with. If not, it doesn't start it.

## Why an antivirus may warn you

- The two big setups have a whole Unreal game behind them in the same file. They check all of it before they change anything on your PC.
- The app is new and isn't signed yet, so antivirus programs haven't seen it before. Every new version is a new file to them.
- The two test programs work your hardware much harder than a normal program does.

A warning that a file is **unknown** is expected. A warning that **names a threat** is not. Don't run the file in that case, and tell me. **Never turn off your antivirus for this app.**

## What it never does

- It never installs a driver or a service, and never starts with Windows.
- It never downloads or runs anything by itself. It goes online only to send a report, look for a newer version or open a web page, each after you press something.
- It never reads your files, photos, passwords or browsing. The one thing it opens is the result that the game's own benchmark wrote.
- It never changes a Windows setting.

## Your report

You see the whole report before it goes anywhere. It has your parts, settings, crash counts, test results, your benchmark and your notes. You can leave the last two out. The names of open and crashed programs only go in if you tick the box for it. It has no PC name, username, serial numbers or internet address in it. The times in it are world time (UTC), so they don't show your time zone.

With a code it goes to the dev's own private website, over an encrypted connection, and to no other place. No other tester or visitor can open the reports there. The dev reads them, and so does Claude, an AI that helps the dev. The website knows which login a report came from. It runs on Cloudflare, and like with any website, Cloudflare sees the internet address you connect from. The website doesn't keep that address with your report. It only writes it down for 30 days when someone tries a wrong or switched-off code, to stop guessing. Without a code, the report is only saved on your desktop. Want yours deleted? Email me.

## What stays on your PC

The app keeps a few small files in `%LOCALAPPDATA%\Vardombra Games\Project Anima`: your website code, a report that couldn't be sent, the last result of each test, your notes, where a benchmark file is that you picked by hand, which test never finished, and a note if the app broke. While a test runs, there's also a note that says which one. Uninstalling removes them all.

If the website doesn't answer, the app keeps that report and shows it on the first page. It never goes by itself. You can send it later or remove it there.

A website code is yours alone and can only add reports. It works for one website and nothing else, and it's also how the app knows where that is. The app itself only has a fingerprint of the address. Windows locks it for your account before it's saved, which keeps other accounts and other PCs out. A program that already runs as you could still read it, so tell the dev if your PC gets a virus. Making a new code on the website switches the old one off, and the dev can block one login without touching anyone else's.
