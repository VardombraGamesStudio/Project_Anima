"""Builds the app, and then Project-Anima-Setup.exe with everything in it.

    python3 Setup/build.py [made, like "2026-12-24 04:00 UTC"]

You need the .NET SDK (8 or newer) and NSIS 3.13, both free. The two test programs aren't in this repository.
Get them from their makers and put them in Setup/programs. Their fingerprints get checked here:
    memtest_vulkan-v0.5.0.exe   https://github.com/GpuZelenograd/memtest_vulkan
    FIRESTARTER-windows.exe     https://github.com/tud-zih-energy/FIRESTARTER (version 2.1)
"""
import datetime, hashlib, os, re, shutil, subprocess, sys
from pathlib import Path

SETUP = Path(__file__).resolve().parent
ROOT = SETUP.parent
TOOLS = SETUP / "files" / "Tools"
made = sys.argv[1] if len(sys.argv) > 1 else datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d %H:%M UTC")


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def run(*command, folder):
    done = subprocess.run([str(c) for c in command], cwd=folder, capture_output=True, text=True)
    if done.returncode:
        sys.exit((done.stdout + done.stderr)[-3000:])


# 1. The app, from clean folders.
for folder in [ROOT / "build", SETUP / "files", *(ROOT / part / made_by for part in ("App", "DeepCheck") for made_by in ("bin", "obj"))]:
    shutil.rmtree(folder, ignore_errors=True)
run("dotnet", "build", "-c", "Release", f"-p:Made={made}", "-o", ROOT / "build", "--nologo", folder=ROOT / "App")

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
for name in ("setup.nsi", "build.py", "agree.txt"):
    shutil.copy(SETUP / name, source / "Setup")

# 3. The list of files that uninstall goes by.
files = sorted(p.relative_to(TOOLS).as_posix() for p in TOOLS.rglob("*") if p.is_file())
folders = sorted(p.relative_to(TOOLS).as_posix() for p in TOOLS.rglob("*") if p.is_dir())
lines = [f + "/" for f in folders] + files
(SETUP / "tools.txt").write_bytes(b"\xff\xfe" + "".join(line.replace("/", "\\") + "\r\n" for line in lines).encode("utf-16-le"))
kit = ["; Written by build.py: the files of the tester tools.", 'Section "Tester tools" SecTools', '  DetailPrint "Copying the tester tools."',
       '  Push "$INSTDIR\\Tools"', '  Push "tools.txt"', "  Call RemoveListed", '  SetOutPath "$INSTDIR\\Setup"', '  File "tools.txt"', '  File "art/anima.ico"']
for folder in ["", *folders]:
    here = [f for f in files if os.path.dirname(f) == folder]
    if here:
        kit.append('  SetOutPath "$INSTDIR\\Tools' + ("\\" + folder.replace("/", "\\") if folder else "") + '"')
        kit += [f'  File "files/Tools/{f}"' for f in here]
kit += ["  Call CopyLittleFiles", "SectionEnd", ""]
(SETUP / "kit.nsh").write_text("\n".join(kit), "utf-8")

# 4. The setup.
setup = SETUP / "Project-Anima-Setup.exe"
run("makensis", "-V2", "-WX", f"-DMADE={made}", f"-DOUT={setup.name}", "setup.nsi", folder=SETUP)
print(f"made: {made}\nsha256: {sha(setup)}")
