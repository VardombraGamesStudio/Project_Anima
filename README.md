# Project Anima tester tools

A small Windows app for the people testing **Project Anima**, a game by Vardombra Games. It checks your PC, finds weak parts, and tells you how to make it run better.

> **This is an early first version.** It has only run on three real PCs so far. If you're not one of my testers, please wait for the next one.

![The first page of the app](docs/start.png)

## Download

There's no public download yet. Testers get it from the dev's private website. It needs 64-bit Windows 10 or 11.

- **Project-Anima-Tester-Setup** has the tester and the benchmark in one file, so it's big.
- **Project-Anima-Tester-Update** is only the tester. It's small, and keeps the benchmark you already have.
- **Project-Anima-Game-Setup** is the game itself, for people the dev gave access. The benchmark and the game aren't open source, so they're not in here.

Testers: sign in on the dev's private website and press **Make my code** on the Tester page. Paste that line on the app's "Send it?" page once, and your report goes straight to the dev when you press Send. Without a code, the app saves the report on your desktop. The code can only add a report. It can't open, change or delete anything. The dev reads the reports, and so does Claude, an AI that helps the dev.

## Is my download the real one?

The website shows each setup's SHA-256, which is a file's fingerprint. Check it before you open the file:

1. Search Windows for **PowerShell** and open it.
2. Type `Get-FileHash` and a space, drag the file in, and press Enter.
3. Compare it with the one on the website. If even one character is different, don't run the file.

Windows or your antivirus may still say it doesn't know the app, because it's new and isn't signed. If it says it **found a virus or threat**, stop and email me. Never turn off your antivirus for it. [SECURITY.md](SECURITY.md) lists every program in it and what each one does.

## What it does

- **Checks your PC.** It reads your parts, game settings and crash history, and gives your PC a score out of 5. This part only reads.
- **Looks deeper, if you want.** It also counts Windows errors and crash files, and reads how worn your drives are. **This part needs admin, so Windows asks you for it.** It's the only part of the app that does, it only reads, and it's off until you tick it.
- **Finds weak parts.** Four tests check your graphics card's slot and memory, your RAM and your processor. The slot test is short and light, and the other three work hard. Each one is optional, shows what it does while it runs, and stops whenever you want. You can also run them three times as long, if you overclock.
- **Watches the heat.** It logs speeds, and temperatures where Windows or your card shares them. If a part slows down because it's too warm, it says so and tells you what to check, like dust, fans, the pump or the paste.
- **Is honest about what it can't know.** The heat, slot and Resizable BAR checks for graphics cards only work on NVIDIA cards for now. Passing a test means it didn't find a problem, not that the part is perfect.
- **Compares with last time.** The last test results stay in a small file on your PC, so you can see if cleaning it really helped.
- **Keeps your notes.** Write down what you notice, also while a test runs. They save with every key, survive a crash, and go in your report. You see them there first, and you can leave them out.
- **Runs the game's benchmark.** It flies through a test map for a few minutes. The app waits for the result, shows it, and puts it in your report if you want. You can also send only that.
- **Starts the game** if you have it. If you don't, it opens the page on the dev's website where you can get it or ask for it.
- **Gives you a tune-up path.** That's a list of what to fix, update and turn on, in order.
- **Checks a SHA for you,** and tells you when there's a newer version. It never downloads or installs one by itself.

## What it doesn't do

- It doesn't change your settings.
- It doesn't open your files, photos, passwords or browsing.
- It doesn't put your PC name, username or serial numbers in the report.
- It doesn't save or send a report until you've seen it and said yes.

See [what's new](CHANGELOG.md) in the latest build, and the [known issues](KNOWN-ISSUES.md).

## Build it yourself

You need the free [.NET SDK](https://dotnet.microsoft.com/download), version 8 or newer.

```
dotnet build App -c Release      the app
dotnet run --project Tests       the automatic checks
python3 Setup/build.py           the tester's setup (its first lines say what else it needs)
python3 Setup/game.py            the setup of a game that Unreal packaged
```

- `App` is the window, the PC check, the tests and the score.
- `DeepCheck` is the small program behind "Look deeper".
- `Shared` has the questions both of them ask Windows.
- `Setup` makes the two installers, with [NSIS](https://nsis.sourceforge.io).

## Other people's work in it

- [memtest_vulkan](https://github.com/GpuZelenograd/memtest_vulkan) tests the graphics card (zlib license).
- [FIRESTARTER](https://github.com/tud-zih-energy/FIRESTARTER) tests the processor (GPLv3).
- The Grenze Gotisch font, and IM Fell English with a clearer 1, named Anima Old because its license asks for that (both SIL Open Font License).

Their licenses are in the [licenses](licenses) folder.

## License

The code is under the [MIT license](LICENSE). The art and the name Project Anima are not. Those belong to Vardombra Games.

You run this by choice and at your own risk. Questions? vardombragames@proton.me
