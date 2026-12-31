"""Makes what the setups look like, in Setup/look: its pictures, its bigger windows and the agreement with colors.

build.py and game.py run this. The pictures are put together from the app's own edge of moon rock and logo, and art/face.jpg: the reaper up close. The windows
are NSIS' own, with the parts moved and made bigger. Needs Pillow (pip install pillow).
"""
import os, re, struct
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

SETUP = Path(__file__).resolve().parent
ART = SETUP.parent / "App" / "art"
LOOK = SETUP / "look"
NIGHT = (21, 16, 17)    # the same color as in look.nsh
WIDE, TALL = 432, 298   # the window, in Windows' own dialog units

# ---- WINDOWS ----
# Which NSIS file has the window, and where each part goes: left, top, width, height. The numbers are NSIS' own names for them.
# The edge and its glow are about 22 units thick, so nothing goes closer to the edge than that. 1018 is where the pages go, and 1044 is the
# part of the first and the last page with words in it.
PAGE = (0, 0, 352, 168)
GONE = (0, 0, 1, 1)
WINDOWS = {
    "modern_headerbmpr.exe": {105: {"window": (0, 0, WIDE, TALL), 3: (228, 256, 52, 15), 1: (284, 256, 56, 15), 2: (344, 256, 48, 15), 1018: (40, 74, *PAGE[2:]), 1044: (222, 86, 172, 160),
        1035: (40, 248, 352, 1), 1045: (40, 248, 352, 1), 1036: (40, 67, 352, 1), 1256: (40, 259, 184, 10), 1028: (40, 259, 184, 10),
        1034: GONE, 1037: (40, 28, 218, 22), 1038: (41, 51, 218, 10), 1046: GONE}},
    "modern.exe": {102: {"window": PAGE, 1040: (0, 0, 352, 12), 1000: (0, 14, 352, 126), 1006: (0, 146, 352, 20)},
        103: {"window": PAGE, 1006: (0, 0, 352, 34), 1020: (0, 46, 352, 30), 1019: (0, 50, 284, 14), 1001: (292, 49, 60, 16), 1023: (0, 78, 240, 10), 1024: (0, 90, 240, 10)},
        106: {"window": PAGE, 1006: (0, 0, 352, 10), 1004: (0, 14, 352, 9), 1027: (0, 32, 70, 14), 1016: (0, 32, 352, 136)},
        107: {"window": PAGE, 1006: (0, 0, 352, 34), 1029: (0, 47, 76, 10), 1000: (78, 45, 274, 13)}},
    "modern_smalldesc.exe": {104: {"window": PAGE, 1006: (0, 0, 352, 12), 1021: GONE, 1022: GONE, 1032: (0, 16, 352, 84), 1042: (0, 106, 352, 30), 1043: (0, 108, 352, 26), 1023: (0, 154, 240, 10)}},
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
CORNER, REPEAT = 506, 810   # what's in frame.png: four corners and one repeat of each side, just like in the app's Frame.cs


def framed(back, unit):
    """Puts the frame around a picture, in one piece. A unit is how many pixels one of the frame's own pixels gets."""
    wide, tall = back.size
    art = Image.open(ART / "frame.png").convert("RGBA")
    from_, size = (0, CORNER, CORNER + REPEAT), (CORNER, REPEAT, CORNER)
    corner = round(CORNER * unit)

    def spots(length):
        between = length - 2 * corner
        times = max(1, round(between / (REPEAT * unit)))
        edges = [corner + round(between * i / times) for i in range(times + 1)]
        return [(0, 0, corner)] + [(1, a, b) for a, b in zip(edges, edges[1:])] + [(2, length - corner, length)]
    frame = Image.new("RGBA", back.size)
    for x, left, right in spots(wide):
        for y, top, bottom in spots(tall):
            if (x, y) != (1, 1) and x in (0, 2) or y in (0, 2):
                part = art.crop((from_[x], from_[y], from_[x] + size[x], from_[y] + size[y])).resize((right - left, bottom - top), Image.LANCZOS)
                frame.alpha_composite(part, (left, top))
    # Its red glow stops where the words start. Windows gives those a plain color behind them.
    near, far = 66 * 2.5 * unit, 92 * 2.5 * unit
    fade = Image.new("L", back.size)
    for i in range(round(near), round(far) + 1):
        ImageDraw.Draw(fade).rectangle((i, i, wide - 1 - i, tall - 1 - i), fill=round(255 * (i - near) / (far - near)))
    frame.putalpha(ImageChops.multiply(frame.getchannel("A"), ImageChops.invert(fade)))
    out = back.convert("RGBA")
    out.alpha_composite(frame)
    return out.convert("RGB")


def glow(size, box, soft):
    """A mask that is white inside a box and gets black around it, slowly."""
    small = Image.new("L", (size[0] // 4, size[1] // 4))
    ImageDraw.Draw(small).rectangle([round(n / 4) for n in box], fill=255)
    return small.filter(ImageFilter.GaussianBlur(soft / 4)).resize(size, Image.BICUBIC)


def pictures():
    face, title = Image.open(SETUP / "art" / "face.jpg").convert("RGB"), Image.open(ART / "title.png").convert("RGBA")
    Image.new("RGB", (1, 1), NIGHT).save(LOOK / "none.bmp")
    for percent in (100, 150, 200):
        u = 1.75 * percent / 100
        v = 1.875 * percent / 100
        size = (round(WIDE * u), round(TALL * v))
        # The first and the last page: the reaper on the left, the logo and the words on the right.
        big = Image.new("RGB", size, NIGHT)
        # The picture is as big as it is in the biggest window. Its edges have the window's own color already.
        big.paste(face.resize((round(face.width * percent / 200), round(face.height * percent / 200)), Image.LANCZOS))
        big = Image.composite(big, Image.new("RGB", size, NIGHT), glow(size, (0, 0, 213 * u, 250 * v), 4 * u))
        name = title.resize((round(158 * u), round(158 * u * title.height / title.width)), Image.LANCZOS)
        big.paste(name, (round(228 * u), round(24 * v)), name)
        framed(big, .235 * percent / 100).save(LOOK / f"first-{percent}.bmp")
        # The other pages: just his eyes, on the right above the line.
        page = Image.new("RGB", size, NIGHT)
        eyes = face.resize((round(face.width * .5 * percent / 200), round(face.height * .5 * percent / 200)), Image.LANCZOS)
        spot = (round(338 * u), round(43 * v))   # where the middle between his eyes goes
        page.paste(eyes, (round(spot[0] - .5 * eyes.width), round(spot[1] - .48 * eyes.height)))
        page = Image.composite(page, Image.new("RGB", size, NIGHT), glow(size, (286 * u, 0, 394 * u, 57 * v), 7 * u))
        ImageDraw.Draw(page).rectangle((0, round(66 * v), size[0], size[1]), fill=NIGHT)
        framed(page, .235 * percent / 100).save(LOOK / f"page-{percent}.bmp")


# ---- THE AGREEMENT ----
def agreement(name):
    """An agreement with its titles in bold and in color. The words are the same."""
    colors = r"{\colortbl;\red239\green230\blue216;\red232\green96\blue74;}"
    lines = []
    for line in (SETUP / f"{name}.txt").read_text("utf-8").splitlines():
        safe = re.sub(r"([\\{}])", r"\\\1", line)
        if not safe.isascii():
            raise SystemExit(f"{name}.txt has a letter that isn't plain")
        heading = line.isupper()
        lines.append((r"\pard\sb60\sa60\cf2\b\fs20 " + safe + r"\b0" if heading else r"\pard\li160\fi-160\sa50\cf1\fs18 " + safe) + r"\par")
    (LOOK / f"{name}.rtf").write_bytes(("{\\rtf1\\ansi\\deff0{\\fonttbl{\\f0\\fswiss Segoe UI;}}" + colors + "\n" + "\n".join(lines) + "\n}").encode("ascii"))


def make(nsis):
    LOOK.mkdir(exist_ok=True)
    for name, windows in WINDOWS.items():
        raw = bytearray((Path(nsis) / "Contrib" / "UIs" / name).read_bytes())
        found = {number: at for number, at in dialogs(raw) if number in windows}
        for number, places in windows.items():
            move(raw, found[number], places)
        (LOOK / name).write_bytes(raw)
    pictures()
    agreement("agree")
    agreement("agree-game")


if __name__ == "__main__":
    make(os.environ["NSISDIR"])
