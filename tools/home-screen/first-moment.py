"""The picture the engine shows before the game itself is there: the stars, the game's name and the first light on the edge of Charter, as the home screen begins (FirstLight, "Loading 0%").
Paul 2026-12-26: "give me a loader so i dont have a black screen as the first thing the player will see". No image file lies in the repository: it is kept as dots in godot/art/first-moment.json.

  python3 first-moment.py DOTS.json OUT.png        makes the engine's picture out of the dots (every build of godot/ does, PraedraViewer.csproj)
  python3 first-moment.py --keep PICTURE.png DOTS.json      keeps a new one (needs Pillow); PICTURE.png comes out of the game: godot --path godot --resolution 1440x810 -- --first-moment PICTURE.png
Do that again whenever the first moment changes, or the picture jumps when the game takes over."""
import base64, json, struct, sys, zlib


def keep(picture, out):
    from PIL import Image
    i = Image.open(picture).convert("RGB")
    json.dump({"_about": "The first moment of the home screen as dots, no image file: tools/home-screen/first-moment.py. points = red, green, blue of each dot, row by row, zlib in base64.", "w": i.width, "h": i.height, "points": base64.b64encode(zlib.compress(i.tobytes(), 9)).decode()}, open(out, "w"), indent=0)


def make(dots, out):
    d = json.load(open(dots)); w, h, raw = d["w"], d["h"], zlib.decompress(base64.b64decode(d["points"])); rows = b"".join(b"\0" + raw[y * w * 3:(y + 1) * w * 3] for y in range(h))
    part = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    open(out, "wb").write(b"\x89PNG\r\n\x1a\n" + part(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + part(b"IDAT", zlib.compress(rows, 9)) + part(b"IEND", b""))


if __name__ == "__main__": keep(*sys.argv[2:]) if sys.argv[1] == "--keep" else make(*sys.argv[1:])
