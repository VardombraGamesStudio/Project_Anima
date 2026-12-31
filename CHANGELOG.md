# What's new

This is an early version. Each build also has its own date, which the app shows under "Get help".

## Alpha 1.1.2 (1.0.0-alpha.22)

- The moon and the progress bars are glass now, with blood rising in them. They only move along with the test, so they take nothing from what it measures.
- A new, much more detailed reaper on the first page and behind the others.
- The setups have a new first page: the reaper up close.
- Run the benchmark twice and the app says if it got better or worse, and by how much. It only compares runs with the same settings.
- After the tests, the benchmark is always the next step, also if you ran it earlier that day. You can skip it.
- The first page shows when your version was made.
- The benchmark knows when your card can't do ray tracing, and runs in software then.
- One short "Are you sure?" before the check, the tests and the benchmark, instead of a long page. The details are still there, folded away.
- A calmer look: a thin edge of moon rock instead of the iron and thorns, in the app and both setups.
- "Run them longer" on the first page: the graphics card, memory and processor tests run three times as long. It's off unless you tick it, and it says how much time it adds. Mostly for power users and overclocks. The report says which run it was.
- The notes box takes 500 characters now and counts them. Longer notes from an older version stay whole.
- Nothing talks about loud fans any more. Fans that work hard aren't a problem.
- After you leave full screen, there's a link at the top to go back. The maximize button of the window does the same.
- Reports go to the dev's own private website now, and not to Google Drive any more. You make your own code there and paste it in the app once. Codes for the older versions don't work in this one.
- If the website doesn't answer, the app keeps your report. You can send it later from the first page, or remove it.
- Every time in the report is world time (UTC) now, so it doesn't show your time zone.
- The names of your open and crashed programs stay out of the report now, unless you tick the box for it.
- The little file with lines for some nicknames is gone, and the setup takes the old one off.
- No more zip. The tester is one .exe, and the benchmark is in it.
- There's also a small update without the benchmark. It keeps the one you have.
- The game has its own setup now. The tester finds it by itself. If it isn't there, "Get the game" opens the page on the dev's website.
- The benchmark keeps its own settings, saves and logs, so it doesn't mix with the game.
- Both setups check their whole file before they change anything, so a broken download can't leave you with half of it.
- Reads the new benchmark (version 3), which also shows what lights with shadows cost and runs in full screen. Older results can't be compared with it, so they're marked.
- A result that an FPS limit held back is marked, because your PC could be faster than that. Before each run, the app reminds you to turn such a limit off.
- A result from a screen that isn't 16:9 is marked, because the game then draws more or less of the map.
- Says that your antivirus may hold the benchmark back while it checks it, and that you can run it again after that.
- Says that the benchmark's first start can take a few minutes to load.
- After the hardware tests, the app asks if you want to run the benchmark too. You can skip it. It also tells you when a report has no benchmark in it.
- You can send only the benchmark, without the PC check or the tests. The app then reads just your graphics card, processor, RAM and main screen.
- If the benchmark closes without a result, the app says so and what to do. The report now says why a result didn't count, or that the benchmark was never started.
- The first page goes from checking your PC to the benchmark. "Report a problem" is at the bottom now.

## Alpha 1 (1.0.0-alpha.15)

- The first version with a name instead of a long number. The next one will be Alpha 1.1. Inside, it still counts on from alpha.14, so the report and the update page can tell every build apart.
- Nothing else changed since alpha.14.

## 1.0.0-alpha.14

- Goes with version 0.4 of the test game, which has a map to play on and the benchmark.
- The benchmark runs at 1920 x 1080 for everyone now. If a run had another size, the result says so, because it can't be compared as well.
- The report lists every benchmark run it finds, and says it when there's no hardware or software run. The app also remembers which one you started, even after you close it, and warns you if the game ran the other one.
- The card slot test could let a resting card fall asleep again and then couldn't tell. Now it keeps the card awake.
- Your notes go in the report with their empty lines and without a limit on lines. When the box is full, it says so.
- The benchmark page doesn't promise 5 minutes anymore, because the time can change.

## 1.0.0-alpha.13

A security and debug check of the whole app and the setup, before 1.0. What it changed:

- If a phone, a headset or a power plan on your PC has a name in it, like "Kim's phone", that name stays out of the report now.
- "Everyone on this PC" with the game in its own folder: the setup skipped the Windows parts that Unreal games need. Now it installs them.
- The setup only makes shortcuts for the lines in a game's list of maps that the app takes too, and there's always at least one to start the game with.
- "Install it" on the SHA page keeps the file locked from the last check until Windows opens it, so no other program can swap it in between.
- If something in the app breaks over and over, you see one message about it and not a pile of them.
- A benchmark with a very long list of stutters was too big to be read. Now it isn't.
- "Get help" has a list of known issues, and "Updates" says it when a newer version could be out by message.
- Every small file the app reads was tried empty, damaged, huge and locked. None of them can stop it.

## 1.0.0-alpha.12

- A new look for the app and the setup: a reaper in front of a blood moon, inside one frame of iron and thorns, with bigger and older letters.
- While a test runs, the moon fills up with blood and shows the time that's left.
- "Slowed by heat?" is now "Overheating?". It says "No", "Close" or "Yes", and whether heat is really holding the card or the processor back.
- Every number in the tests says what it should be: how warm your card may get, the speed its maker promises, the speed your processor and your memory should reach.
- The setup's window is bigger, and its first page is shorter.

## 1.0.0-alpha.11

- The game's benchmark is found wherever the game saved it. If something keeps the game from writing on your desktop, it saves in its own folder instead. Before, the app only looked there when the game was installed next to it, and under one name.
- It also looks in OneDrive's desktop and documents, and a result you picked by hand is still there after you close the app.
- The tester has its own icon, made from the game's art.
- No benchmark? Then the report and the results page say where it looked and what it saw.

## 1.0.0-alpha.10

- The app opens in full screen. Esc or "Leave full screen" makes it a normal window, F11 brings full screen back, and "Minimize" and "Close" are in the top right corner.
- The tests start big, with every step, the notes box, the time left and the Stop button in view. "Show it in the corner" makes them small.
- When a test is done, its numbers and steps stay up with the result on top, for 30 seconds or until you press "Next test". "Wait for me" keeps it there.
- The processor test is one steady run now: 10 seconds to warm up, then 3 minutes without a break, as heavy as before. That's closer to a game than short bursts. If Windows says your PC slows down because of heat, the test ends right there.
- The card slot test takes 20 seconds now. Before, it was over before you could read along.
- The PC check takes its time too: each step stays up a little longer, the finished ones stay in view, and "Speed it up" is there if you've seen it before.
- If there's no benchmark to send, the report says so, and how many benchmark folders it saw. Before, it said nothing.
- The benchmark shortcuts in the Start menu have the tester's icon now, so they don't look like the game.
- The small words and numbers in the tests are bigger and brighter, like "Slowed by heat?".

## 1.0.0-alpha.9

- "Look deeper" could fail the first time after an update, because its file was still in use, most likely by virus protection looking at it. Now it waits up to 20 seconds for the file and tries again.
- If you leave your benchmark out, the report says that it was left out. Before, it looked like there was none.

## 1.0.0-alpha.8

- The results are easier to read. The first tab says in one line if something needs a look, and what to start with. The tests, the benchmark and your PC are below it, each with a short answer. Click one to see the rest.
- "What to do" has its steps in groups: fix first, then update, then tune. Only the first step is open, and the others open with a click.
- While a benchmark runs, the page says which one it is, and results from earlier runs have their own title. The new one says "Just now".
- If you start the software benchmark and the game writes down hardware ray tracing, or the other way around, the app says so and marks it in the report.
- "What it read" is in groups too, and says which parts have something to look at.
- The tune-up page it saves on your desktop starts with the same short version. The steps to fix are open, the rest open with a click, and printed they're all there.

## 1.0.0-alpha.7

- The tests run inside the app now, in a panel in the bottom left corner. "Details" shows which program runs and every step, and "Full screen" makes it big. The time left and the Stop button are always in view.
- There's a notes box, also while a test runs. It saves with every key, survives a crash, and goes in the report. You see it there first, and you can leave it out.
- Start the game's benchmark from the app, and it picks up the result by itself: average FPS, the slowest moments and the settings it ran with. It goes in the report after you've seen it, and you can leave it out or pick the file by hand.
- Right before the processor test it reminds you to save your work. It goes on by itself after 20 seconds, or waits if you ask it to.
- The setup has a new look: dark and bigger, with the game's own picture and letters. It still installs the same things in the same places.
- The processor test no longer shows "wmic is not recognized". Its program asks an old Windows tool for the processor's name, and newer Windows doesn't have that tool. It never changed the test, so now it just says so.
- The processor test is gentler. It still keeps every core busy, a bit harder than a game does, but without the heavy math that stress tests use. It can miss a problem that only shows at full power.
- If a test never finished, the report says which one and when, and if Windows listed a sudden restart or blue screen after it, with its code. "Tell the dev" looks that up too.

## 1.0.0-alpha.6

**Fixed**
- The graphics card test's own 15-second rest really doesn't count as a slow moment now. The fix in alpha.3 looked for it at the wrong time, and it also lost the speed at the end of the test.

**New**
- If "Look deeper" doesn't start, you can try only that part again from the results. The report has Windows' own error number.
- The report says at what time the check and the tests ran, and if they started by themselves.

## 1.0.0-alpha.5

- One start does it all: the PC check goes straight on to the tests you ticked, after a short countdown. The first page says so and lists every test, and one yes covers both. "Only the check" is still there.
- If big programs are open, the countdown is longer and you can make it wait.
- The first page shows the version.

## 1.0.0-alpha.4

- It says plainly when your Windows no longer gets security updates, with the date. It says "unknown" if it doesn't know your version.
- It says when your NVIDIA card no longer gets new game drivers.
- There's a new step for Windows updates that keep failing.
- Before the tests it names the big programs that are still open, and the memory test says how much of your memory it could reach.

## 1.0.0-alpha.3

- After the PC check it goes straight on to the tests you ticked. They still need their own yes, and you can skip them.
- The graphics card test no longer counts its own break after 5 minutes as a slow moment.
- "Last time" has its own line in the report.
- If no tests ran, the results and the report say so.
- "Look deeper" waits longer, because virus protection can hold a new program back while it checks it.
- If it stops halfway, you still see the part that arrived. If it can't start, the report says why.

## 1.0.0-alpha.2

**Fixed**
- With more than one NVIDIA card, every reading and test now uses the same card. Before, the app could test one card and watch another.
- A resting graphics card is never blamed for using few lanes anymore. Cards do that by themselves to save power.
- A drive that doesn't share its error count isn't shown as a drive with zero errors.
- If Windows doesn't answer one question, only that line says so. The rest of that part still shows.
- Windows drives like C: are only matched to a real drive when Windows says which one it is.

**New**
- Card slot test: about 15 seconds of light drawing that wakes your NVIDIA card up, to see how many lanes it really gets.
- Pick which NVIDIA card to test, if you have more than one.
- Reports can go to the dev's own private server, with a code that's only yours. The dev can switch it off, and Windows locks it before it's saved.
- If sending fails, the report is saved on your desktop.
- The report says which version made it, and when it had to cut something off.

**Clearer**
- Crash files Windows still has from long ago are kept apart from the errors of the last 30 days, and the stability score has its date.
- "None found", "could not be read" and "Windows has more than this looked at" are three different answers now.
- Memory speed and Resizable BAR say what was measured, and what to check to be sure.
- Passing a test means it didn't find a problem, not that the part is perfect.

## Build of 2026-12-24 18:39 UTC

**Fixed**
- The memory test could use several times more memory than planned and close the app. It's rebuilt, and an error in one test no longer stops the others.

**New**
- Each test opens its own window with live numbers, a graph and a log.
- It notices when a part slows down because of heat, and tells you what to check: dust, fans, the pump, the paste.
- Temperatures and speeds over time are in the report.
- It compares your tests with the last time you ran them.
- If the app breaks, it keeps a note and helps you tell the dev.
- The setup always asks where the tools go, and where the game goes if it came with the download. Both can move to another drive.

## Build of 2026-12-24 05:30 UTC and before

- First version: PC check, score, tune-up steps, three hardware tests, sending a report.
