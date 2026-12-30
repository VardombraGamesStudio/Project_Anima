"""Builds the game's setup: one .exe with the whole game in it.

    python3 Setup/game.py FOLDER 0.4.2 OUT.exe [made, like "2026-12-24 04:00 UTC"]

FOLDER is what Unreal packaged. pack.py says what has to be in it. The benchmark doesn't belong in there: that one comes with the tester.
Needs NSIS and Pillow, like build.py. With ANIMA_MUSIC set to a .wav file, the setup plays it.
"""
import datetime, os, re, subprocess, sys
from pathlib import Path

import look, pack


def main(folder, version, out, made):
    nsis = os.environ.get("NSISDIR") or sys.exit("Say where NSIS is first, in NSISDIR")
    if not re.fullmatch(r"\d{1,3}(\.\d{1,5}){1,2}", version):
        sys.exit("The version has to look like 0.4.2")
    out, game = Path(out).resolve(), pack.Pack(folder)
    look.make(nsis)
    tell = {"MADE": made, "OUT": out, "VERSION": version, "NUMBER": ".".join((version.split(".") + ["0", "0", "0"])[:4]), "EXE": game.name, **game.lists()}
    if music := os.environ.get("ANIMA_MUSIC"):
        tell["MUSIC"] = Path(music).resolve()
    done = subprocess.run(["makensis", "-V2", "-WX", *(f"-D{k}={v}" for k, v in tell.items()), "game.nsi"], cwd=pack.SETUP, capture_output=True, text=True)
    if done.returncode:
        sys.exit((done.stdout + done.stderr)[-3000:])
    game.behind(out)
    print(f"{out.name}: {out.stat().st_size:,} bytes, {len(game.files)} files of the game\nversion: {version}\nmade: {made}\nsha256: {pack.sha(out)}")


if __name__ == "__main__":
    if len(sys.argv) not in (4, 5):
        sys.exit(__doc__)
    main(*sys.argv[1:4], sys.argv[4] if len(sys.argv) == 5 else datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d %H:%M UTC"))
