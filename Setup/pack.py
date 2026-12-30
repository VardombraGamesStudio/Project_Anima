"""Puts a whole game that Unreal packaged behind a setup, in the same file. game.py and build.py use this, and pack.nsh gets it out again.

The setup itself is small, and the game's files come right behind it, one after the other. Unreal already packed them, so packing them again
wouldn't make them smaller. NSIS reads its own part and leaves the rest alone. Windows doesn't start a file of 4 GB or more, so this stops before that.
"""
import hashlib, re, sys
from pathlib import Path

SETUP = Path(__file__).resolve().parent
PIECE = 4 << 20                       # the same as in pack.nsh
MARK = b"ANIMA-GAME-FILES"            # and this too
MOST = 3_900_000_000
LEAVE_OUT = re.compile(r"(^|/)Manifest_\w+\.txt$|\.pdb$", re.I)   # lists of the dev's own files, and files for finding bugs


def wide(path, lines):
    path.write_bytes(b"\xff\xfe" + "".join(line + "\r\n" for line in lines).encode("utf-16-le"))


def sha(path):
    whole = hashlib.sha256()
    with open(path, "rb") as f:
        while part := f.read(PIECE):
            whole.update(part)
    return whole.hexdigest()


class Pack:
    """folder is what Unreal packaged: Name.exe, with its files in Name/Content/Paks. A play.txt next to Name.exe says how it can be started."""

    def __init__(self, folder, only_benchmark=False):
        folder = Path(folder).resolve()
        names = [p.stem for p in folder.glob("*.exe") if (folder / p.stem / "Content" / "Paks").is_dir()]
        if len(names) != 1:
            sys.exit("The folder needs one Name.exe, with Name/Content/Paks next to it")
        self.name = names[0]
        found = [(p.relative_to(folder).as_posix(), p) for p in sorted(folder.rglob("*"))]
        if any(p.is_symlink() for _, p in found):
            sys.exit("There's a link in that folder")
        # Saved has the dev's own saves and logs.
        found = [(n, p) for n, p in found if not (n + "/").startswith(self.name + "/Saved/") and not LEAVE_OUT.search(n)]
        if any(n.split("/")[0].lower() in ("setup", "uninstall.exe") for n, _ in found):
            sys.exit("Setup and Uninstall.exe are names the setup needs itself")
        if bad := [n for n, _ in found if not re.fullmatch(r"[A-Za-z0-9 ._+()/-]{1,180}", n)]:
            sys.exit("This name can't go in: " + bad[0])
        self.folders = [n for n, p in found if p.is_dir()]
        self.files = [(n, p, p.stat().st_size) for n, p in found if p.is_file()]
        if only_benchmark:
            self.benchmark(folder / "play.txt")
        self.total = len(MARK) + sum(size for _, _, size in self.files)
        if self.total > MOST:
            sys.exit(f"That's {self.total / 1e9:.1f} GB, and Windows doesn't start a file that big")
        # One time through all of it for the SHA-256. The setup checks that one before it changes anything.
        whole = hashlib.sha256()
        for part in self.parts():
            whole.update(part)
        self.sha = whole.hexdigest()

    def benchmark(self, path):
        """The tester's setup goes to everyone who tests, so nothing else to play may be in it. And it gets a saved folder of its own: the
        benchmark and the game have the same inner name, so without this they'd share their settings, saves and logs."""
        lines = [line.strip() for line in path.read_text("utf-8").splitlines() if line.strip()] if path.is_file() else []
        if not lines or not all(re.fullmatch(r"[A-Za-z0-9 ]{1,30}\|(/Game/[A-Za-z0-9_/]{0,80}/)?BENCH( -[A-Za-z0-9_=.]+)*", line) for line in lines):
            sys.exit("Every line of the benchmark's play.txt has to start the BENCH map, so this one has something else in it")
        own = "".join(line + ("" if "-saveddirsuffix=" in line else " -saveddirsuffix=Bench") + "\r\n" for line in lines).encode()
        self.files = [(n, own, len(own)) if n == "play.txt" else (n, p, size) for n, p, size in self.files]

    def parts(self):
        for _, place, _ in self.files:
            if isinstance(place, bytes):
                yield place
                continue
            with open(place, "rb") as f:
                while part := f.read(PIECE):
                    yield part

    def lists(self):
        """What the setup needs before it's made: the list to unpack by, the list to uninstall by, and a few numbers."""
        back = lambda n: n.replace("/", "\\")
        wide(SETUP / "game.txt", [back(n) + "\\" for n in self.folders] + [back(n) for n, _, _ in self.files])
        wide(SETUP / "pack.txt", [f"folder|0|{back(n)}" for n in self.folders] + [f"{size // PIECE}|{size % PIECE}|{back(n)}" for n, _, size in self.files])
        moves = -(-self.total // PIECE) + sum(-(-size // PIECE) for _, _, size in self.files)
        return {"PACK_KB": -(-self.total // 1024), "PACK_BYTES": self.total, "PACK_MOVES": moves, "PACK_SHA": self.sha}

    def behind(self, setup):
        """Puts the files behind the finished setup, and reads that back, because it's the finished file that people get."""
        start = Path(setup).stat().st_size + len(MARK)
        with open(setup, "ab") as f:
            f.write(MARK)
            for part in self.parts():
                f.write(part)
        inside = hashlib.sha256()
        with open(setup, "rb") as f:
            f.seek(start)
            while part := f.read(PIECE):
                inside.update(part)
        if inside.hexdigest() != self.sha:
            sys.exit("The finished file isn't right. Did something in the folder change?")
