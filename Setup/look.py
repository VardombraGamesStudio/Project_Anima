"""Makes what the setup looks like, in Setup/look: its pictures, its bigger windows and the agreement with colors.

build.py runs this. The pictures are cut out of the app's own background. The windows are NSIS' own, with the parts moved
and made bigger. Needs Pillow (pip install pillow).
"""
import os, re, struct
from pathlib import Path

from PIL import Image

SETUP = Path(__file__).resolve().parent
ART = SETUP.parent / "App" / "art"
LOOK = SETUP / "look"
NIGHT, HEAD = (23, 21, 20), (14, 13, 12)   # the same colors as in look.nsh
WIDE, TALL, FULL, TOP = 400, 268, 238, 50  # the window, a page without a header, and the header, in Windows' own dialog units

# ---- WINDOWS ----
# Which NSIS file has the window, and where each part goes: left, top, width, height. The numbers are NSIS' own names for them.
PAGE = (0, 0, 352, 168)
WINDOWS = {
    "modern_headerbmpr.exe": {105: {"window": (0, 0, WIDE, TALL), 3: (214, 246, 54, 15), 1: (272, 246, 58, 15), 2: (336, 246, 50, 15), 1018: (24, 62, *PAGE[2:]), 1044: (0, 0, WIDE, FULL),
        1035: (0, FULL, WIDE, 1), 1045: (0, FULL, WIDE, 1), 1036: (0, TOP, WIDE, 1), 1256: (14, 249, 196, 10), 1028: (14, 249, 196, 10),
        1034: (0, 0, WIDE, TOP), 1037: (22, 8, 220, 21), 1038: (23, 31, 220, 10), 1046: (246, 0, WIDE - 246, TOP)}},
    "modern.exe": {102: {"window": PAGE, 1040: (0, 0, 352, 12), 1000: (0, 14, 352, 126), 1006: (0, 146, 352, 20)},
        103: {"window": PAGE, 1006: (0, 0, 352, 34), 1020: (0, 46, 352, 30), 1019: (0, 50, 284, 14), 1001: (292, 49, 60, 16), 1023: (0, 78, 240, 10), 1024: (0, 90, 240, 10)},
        106: {"window": PAGE, 1006: (0, 0, 352, 10), 1004: (0, 14, 352, 9), 1027: (0, 32, 70, 14), 1016: (0, 32, 352, 136)},
        107: {"window": PAGE, 1006: (0, 0, 352, 34), 1029: (0, 47, 76, 10), 1000: (78, 45, 274, 13)}},
    "modern_smalldesc.exe": {104: {"window": PAGE, 1006: (0, 0, 352, 12), 1021: (0, 0, 1, 1), 1022: (0, 0, 1, 1), 1032: (0, 16, 352, 84), 1042: (0, 106, 352, 30), 1043: (0, 108, 352, 26), 1023: (0, 154, 240, 10)}},
}
LINES = {1035, 1036, 1045}   # these get a color of their own, so they can't be Windows' light lines


def dialogs(raw):
    """Where each dialog starts in a program file: walks through its list of resources."""
    get = lambda kind, at: struct.unpack_from("<" + kind, raw, at)
    pe, = get("I", 0x3C)
    parts, options = get("H", pe + 6)[0], get("H", pe + 20)[0]
    table, = get("I", pe + 24 + 96 + 16)
    sections = [get("4I", pe + 24 + options + 40 * i + 8) for i in range(parts)]
    place = lambda rva: next(rva - start + at for size, start, length, at in sections if start <= rva < start + max(size, length))
    base = place(table)

    def entries(at):
        named, numbered = get("2H", at + 12)
        return [get("2I", at + 16 + 8 * i) for i in range(named + numbered)]
    for kind, down in entries(base):
        if kind == 5:   # dialogs
            for name, languages in entries(base + (down & 0x7FFFFFFF)):
                for _, leaf in entries(base + (languages & 0x7FFFFFFF)):
                    yield name, place(get("I", base + leaf)[0])


def move(raw, start, places):
    """Gives the parts of one dialog their new places. Nothing changes size in the file itself."""
    get = lambda kind, at: struct.unpack_from("<" + kind, raw, at)

    def skip(at):   # over a text, or over a number that stands for one
        if get("H", at)[0] == 0xFFFF:
            return at + 4
        while get("H", at)[0]:
            at += 2
        return at + 2
    if get("2H", start) != (1, 0xFFFF):
        raise SystemExit("NSIS' windows look different than expected")
    style, count, left = get("I", start + 12)[0], get("H", start + 16)[0], dict(places)
    struct.pack_into("<4h", raw, start + 18, *left.pop("window"))
    at = skip(skip(skip(start + 26)))
    if style & 0x40:
        at = skip(at + 6)
    for _ in range(count):
        at = start + ((at - start + 3) & ~3)
        name, = get("i", at + 20)
        if name in left:
            struct.pack_into("<4h", raw, at + 12, *left.pop(name))
        if name in LINES:
            struct.pack_into("<I", raw, at + 8, get("I", at + 8)[0] & ~0x1F)
        at = skip(skip(at + 24))
        at += 2 + get("H", at)[0]
    if left:
        raise SystemExit(f"These parts aren't in NSIS' window: {list(left)}")


# ---- PICTURES ----
def cut(back, box, size, color, fade):
    """A piece of the background that fades into a plain color: at the left, right, top or bottom."""
    scale = back.width / 1120
    piece = back.crop([round(n * scale) for n in box]).resize(size, Image.LANCZOS).convert("RGB")
    wide, tall = size
    mask = Image.new("L", size, 255)
    for side, share in fade.items():
        steps = round((wide if side in ("left", "right") else tall) * share)
        ramp = Image.new("L", (steps, 1))
        ramp.putdata([round(255 * (i / steps) ** 1.3) for i in range(steps)])
        edge = Image.new("L", size, 255)
        if side in ("left", "right"):
            strip = ramp.resize((steps, tall))
            edge.paste(strip if side == "left" else strip.transpose(Image.FLIP_LEFT_RIGHT), (0 if side == "left" else wide - steps, 0))
        else:
            strip = ramp.rotate(90, expand=True).resize((wide, steps))
            edge.paste(strip.transpose(Image.FLIP_TOP_BOTTOM) if side == "top" else strip, (0, 0 if side == "top" else tall - steps))
        mask = Image.composite(edge, mask, Image.eval(edge, lambda v: 255 if v < 255 else 0)) if share else mask
    return Image.composite(piece, Image.new("RGB", size, color), mask)


def pictures():
    back, title = Image.open(ART / "background.jpg"), Image.open(ART / "title.png").convert("RGBA")
    for percent in (100, 150, 200):
        units = lambda x, y: (round(x * 1.75 * percent / 100), round(y * 1.875 * percent / 100))
        size = units(150, FULL)
        tall = 720
        side = cut(back, (182, 20, 182 + tall * size[0] / size[1], 20 + tall), size, NIGHT, {"right": 0.22})
        name = title.resize((round(size[0] * 0.45), round(size[0] * 0.45 * title.height / title.width)), Image.LANCZOS)
        side.paste(name, (round(size[0] * 0.07), round(size[1] * 0.04)), name)
        side.save(LOOK / f"side-{percent}.bmp")
        size = units(WIDE - 246, TOP)
        cut(back, (226, 128, 226 + 100 * size[0] / size[1], 228), size, HEAD, {"left": 0.45}).save(LOOK / f"head-{percent}.bmp")


# ---- THE AGREEMENT ----
def agreement():
    """agree.txt with its titles in bold and in color. The words are the same."""
    colors = r"{\colortbl;\red228\green220\blue203;\red224\green99\blue74;}"
    lines = []
    for line in (SETUP / "agree.txt").read_text("utf-8").splitlines():
        safe = re.sub(r"([\\{}])", r"\\\1", line)
        if not safe.isascii():
            raise SystemExit("agree.txt has a letter that isn't plain")
        heading = line.isupper()
        lines.append((r"\pard\sb60\sa60\cf2\b\fs20 " + safe + r"\b0" if heading else r"\pard\li160\fi-160\sa50\cf1\fs18 " + safe) + r"\par")
    (LOOK / "agree.rtf").write_bytes(("{\\rtf1\\ansi\\deff0{\\fonttbl{\\f0\\fswiss Segoe UI;}}" + colors + "\n" + "\n".join(lines) + "\n}").encode("ascii"))


def make(nsis):
    LOOK.mkdir(exist_ok=True)
    for name, windows in WINDOWS.items():
        raw = bytearray((Path(nsis) / "Contrib" / "UIs" / name).read_bytes())
        found = {number: at for number, at in dialogs(raw) if number in windows}
        for number, places in windows.items():
            move(raw, found[number], places)
        (LOOK / name).write_bytes(raw)
    pictures()
    agreement()


if __name__ == "__main__":
    make(os.environ["NSISDIR"])
