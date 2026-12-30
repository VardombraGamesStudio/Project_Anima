"""Builds the app, and then its setups with everything in them.

    python3 Setup/build.py [made, like "2026-12-24 04:00 UTC"]

You need the .NET SDK (8 or newer), NSIS 3.13 and Pillow (pip install pillow), all free. NSISDIR has to say where NSIS is. The two test programs aren't in this repository.
Get them from their makers and put them in Setup/programs. Their fingerprints get checked here:
    memtest_vulkan-v0.5.0.exe   https://github.com/GpuZelenograd/memtest_vulkan
    FIRESTARTER-windows.exe     https://github.com/tud-zih-energy/FIRESTARTER (version 2.1)
Three things only the dev has, and it works without them:
    ANIMA_SITE   the name of the dev's website, like name.example.com. Only a fingerprint of it goes in. Without it, the app can only save reports.
    ANIMA_MUSIC  a .wav file the setup plays.
    ANIMA_BENCH  the folder with the benchmark that Unreal packaged. It isn't open source. With it, this makes a second, full setup that has it in it.
The small setup keeps a benchmark that's already on the PC, so it does for updates. The game's own setup comes from game.py.
"""
import datetime, hashlib, os, re, shutil, subprocess, sys
from pathlib import Path

import look, pack

SETUP = Path(__file__).resolve().parent
ROOT = SETUP.parent
TOOLS = SETUP / "files" / "Tools"
nsis = os.environ.get("NSISDIR") or sys.exit("Say where NSIS is first, in NSISDIR")
site, music = os.environ.get("ANIMA_SITE", ""), os.environ.get("ANIMA_MUSIC", "")
if site and not re.fullmatch(r"(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.){1,4}[a-z]{2,20}", site):
    sys.exit("ANIMA_SITE has to be only the website's name, like name.example.com")
# Slow on purpose, so nobody can quickly try a long list of names. App/Core/Site.cs works it out the same way.
site_print = hashlib.pbkdf2_hmac("sha256", site.encode(), b"Project Anima website", 100000).hex() if site else ""
made = sys.argv[1] if len(sys.argv) > 1 else datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d %H:%M UTC")


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def run(*command, folder):
    done = subprocess.run([str(c) for c in command], cwd=folder, capture_output=True, text=True)
    if done.returncode:
        sys.exit((done.stdout + done.stderr)[-3000:])


# 0. One version number, the same everywhere.
def find(path, pattern):
    return re.search(pattern, (ROOT / path).read_text("utf-8"), re.M).group(1)


versions = {"the app": find("App/Core/Settings.cs", r'string Version = "(.+?)"'), "the programs": find("Shared/Common.props", r"<Version>(.+?)<"),
            "the setup": find("Setup/setup.nsi", r'!define VERSION_NUMBER "(.+?)"'), "the changelog": find("CHANGELOG.md", r"^## .+?\((.+?)\)$")}
if len(set(versions.values())) != 1 or find("Shared/Common.props", r"<FileVersion>(.+?)<") != find("Setup/setup.nsi", r'!define NUMBER "(.+?)"'):
    sys.exit(f"The versions aren't the same: {versions}")
version = versions["the app"]
names = {"the app": find("App/Core/Settings.cs", r'string Name = "(.+?)"'), "the setup": find("Setup/setup.nsi", r'!define SHOWN "(.+?)"'), "the changelog": find("CHANGELOG.md", r"^## (.+?) \(")}
if len(set(names.values())) != 1:
    sys.exit(f"The names aren't the same: {names}")

# 1. The app, from clean folders.
for folder in [ROOT / "build", SETUP / "files", *(ROOT / part / made_by for part in ("App", "DeepCheck") for made_by in ("bin", "obj"))]:
    shutil.rmtree(folder, ignore_errors=True)
run("dotnet", "build", "-c", "Release", f"-p:Made={made}", f"-p:SitePrint={site_print}", "-o", ROOT / "build", "--nologo", folder=ROOT / "App")

# 2. Everything that goes in the Tools folder.
TOOLS.mkdir(parents=True)
for name in ("ProjectAnimaTools.exe", "ProjectAnimaTools.exe.config"):
    shutil.copy(ROOT / "build" / name, TOOLS)
for name in ("deep-check", "art"):
    shutil.copytree(ROOT / "build" / name, TOOLS / name)
shutil.copytree(ROOT / "licenses", TOOLS / "licenses")
(TOOLS / "tests").mkdir()
wanted = re.findall(r'\{ (?:GpuTool|CpuTool), "([0-9a-f]{64})" \}', (ROOT / "App/Pc/Tools.cs").read_text("utf-8"))
for name, fingerprint in zip(("memtest_vulkan-v0.5.0.exe", "FIRESTARTER-windows.exe"), wanted, strict=True):
    if sha(SETUP / "programs" / name) != fingerprint:
        sys.exit(name + " isn't the right one")
    shutil.copy(SETUP / "programs" / name, TOOLS / "tests")
source = TOOLS / "source"
for name in ("App", "DeepCheck", "Shared", "Tests"):
    shutil.copytree(ROOT / name, source / name, ignore=shutil.ignore_patterns("bin", "obj"))
shutil.copy(ROOT / "LICENSE", source)
(source / "Setup").mkdir()
for name in ("setup.nsi", "game.nsi", "both.nsh", "pack.nsh", "look.nsh", "look.py", "build.py", "game.py", "pack.py", "agree.txt", "agree-game.txt"):
    shutil.copy(SETUP / name, source / "Setup")

# Nothing private may be in there: no keys, passwords, home addresses or folders from the dev's PC. Only these kinds of files either.
KINDS = {".exe", ".config", ".jpg", ".png", ".ttf", ".txt", ".cs", ".csproj", ".props", ".manifest", ".ico", ".nsi", ".nsh", ".py"}
PRIVATE = [rb"macros/s/(?!A{20})[A-Za-z0-9_-]{20}", rb"-----BEGIN [A-Z ]*PRIVATE KEY", rb"\bgh[pousr]_[A-Za-z0-9]{20}", rb"github_pat_[A-Za-z0-9_]{20}", rb"tskey-[A-Za-z0-9-]{10}",
           rb"\b192\.168\.\d+\.\d+", rb"\b100\.(?:6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.\d+\.\d+", rb"[A-Za-z]:\\{1,2}Users\\{1,2}(?!someone|secretname|me\b)[A-Za-z]", rb"/(?:home|root)/(?!secretname)[a-z]", rb"[\w.]+@(?:gmail|outlook|hotmail)\.com"]
if site:
    PRIVATE.append(re.escape(site.encode()))
# The two test programs, and the source of one that its license asks for, are their makers' own.
own = [p for p in TOOLS.rglob("*") if p.is_file() and p.parent != TOOLS / "tests" and p.name != "FIRESTARTER-2.1-source.zip"]
for path in own:
    if path.suffix not in KINDS and path.name != "LICENSE":
        sys.exit(f"This kind of file doesn't belong in the package: {path.relative_to(TOOLS)}")
    data = path.read_bytes()
    for text in (data, data[::2], data[1::2]):   # the last two read the text inside programs, which has two bytes for each letter
        for pattern in PRIVATE:
            found = re.search(pattern, text)
            if found and path.name != "build.py":
                sys.exit(f"This looks private, in {path.relative_to(TOOLS)}: {found.group()[:40]}")

# 3. The list of files that uninstall goes by. File only takes a \ on Windows, and NSIS on Linux takes both.
files = sorted(p.relative_to(TOOLS).as_posix() for p in TOOLS.rglob("*") if p.is_file())
folders = sorted(p.relative_to(TOOLS).as_posix() for p in TOOLS.rglob("*") if p.is_dir())
lines = [f + "/" for f in folders] + files
(SETUP / "tools.txt").write_bytes(b"\xff\xfe" + "".join(line.replace("/", "\\") + "\r\n" for line in lines).encode("utf-16-le"))
kit = ["; Written by build.py: the files of the tester tools.", 'Section "Tester tools" SecTools', '  DetailPrint "Copying the tester tools."',
       '  Push "$INSTDIR\\Tools"', '  Push "tools.txt"', "  Call RemoveListed", '  SetOutPath "$INSTDIR\\Setup"', '  File "tools.txt"', '  File "art\\anima.ico"']
for folder in ["", *folders]:
    here = [f for f in files if os.path.dirname(f) == folder]
    if here:
        kit.append('  SetOutPath "$INSTDIR\\Tools' + ("\\" + folder.replace("/", "\\") if folder else "") + '"')
        kit += ['  File "files\\Tools\\' + f.replace("/", "\\") + '"' for f in here]
kit += ["SectionEnd", ""]
(SETUP / "kit.nsh").write_text("\n".join(kit), "utf-8")

# 4. The setups: how they look, and then the files themselves. The version is in the name, so two of them never get mixed up.
look.make(nsis)
def setup(what, tell):
    file = SETUP / f"Project-Anima-Tester-{what}-{names['the app'].replace(' ', '-')}.exe"
    tell = {"MADE": made, "OUT": file.name, **({"MUSIC": Path(music).resolve()} if music else {}), **tell}
    run("makensis", "-V2", "-WX", *(f"-D{k}={v}" for k, v in tell.items()), "setup.nsi", folder=SETUP)
    return file


for old in SETUP.glob("Project-Anima-*.exe"):
    old.unlink()
small = setup("Update", {})
sums = "".join(f"{sha(TOOLS / f)}  {f}\n" for f in files) + f"{sha(small)}  {small.name}\n"
latest = f"made: {made}\nversion: {version}\nname: {names['the app']}\nsha256: {sha(small)}\n"
if bench := os.environ.get("ANIMA_BENCH"):
    game = pack.Pack(bench, only_benchmark=True)
    full = setup("Setup", game.lists())
    game.behind(full)
    sums += f"{pack.sha(full)}  {full.name}\n"
    latest += f"sha256-full: {pack.sha(full)}\n"
(SETUP / "files" / "SHA256SUMS.txt").write_text(sums, "utf-8")
(SETUP / "files" / "latest.txt").write_text(latest, "utf-8")   # goes on GitHub once testers can get this one
print(latest + f"{len(files)} files inside, none of them private")
print("It sends reports to the website you gave" if site else "It can only save reports, because there's no ANIMA_SITE", "and it plays your music" if music else "and it has no music", sep=", ")
print(f"The full one has the benchmark: {full.stat().st_size:,} bytes. Never put that one on GitHub." if bench else "There's only the small one, because there's no ANIMA_BENCH")
