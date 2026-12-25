"""The Mac app's icon file, made from the dots in godot/art/app-icon.json: python3 -I make-icns.py app-icon.json OUT.icns
macOS takes an app's icon only as a file inside the app, so the build makes it (godot/build-mac.sh); no image file lies in the repository. Nothing but Python itself is needed.
The picture is 103 dots wide, as wide as Apple's icon shape is at 128 points; at 256, 512 and 1024 points a dot is 2, 4 and 8 points. For 64 points and less there are smaller pictures of their own."""
import base64, json, struct, sys, zlib


def picture(d):
    inks = bytes.fromhex(d["inks"]); w = d["w"]; at = zlib.decompress(base64.b64decode(d["points"]))
    return w, [[inks[i * 3:i * 3 + 3] for i in at[y * w:(y + 1) * w]] for y in range(w)]


def corner(b, fine=8):
    """How solid the shape is in each row of its upper left quarter: a square with corners that bend in slowly, as every Mac icon has them. (first point, cover) for each row."""
    a, n, rows = 0.50, 2.5, []
    for y in range((b + 1) // 2):
        cover = [0.0] * ((b + 1) // 2 + 1)
        for s in range(fine):
            v = max(0.0, (1 - 2 * (y + (s + 0.5) / fine) / b - 1 + a) / a); x = (1 - (1 - a + a * (1 - v ** n) ** (1 / n))) * b / 2  # where the shape begins in this fine row
            for i in range(int(x), min(int(x) + 1, len(cover))): cover[i] += (1 - (x - int(x))) / fine
            for i in range(int(x) + 1, len(cover)): cover[i] += 1 / fine
        rows.append(cover)
    return rows


def png(px, w, dots):
    b = w * max(1, px * 824 // 1024 // w); each = b // w; gap = (px - b) // 2; solid = corner(b); data = bytearray(); clear = bytes(px * 4 + 1)
    for y in range(px):
        q = y - gap
        if q < 0 or q >= b: data += clear; continue
        cover = solid[min(q, b - 1 - q)]; row = bytearray(clear); line = dots[q // each]
        for x in range(b): p = 1 + (gap + x) * 4; row[p:p + 3] = line[x // each]; row[p + 3] = min(255, int(cover[min(x, b - 1 - x)] * 255 + 0.5))
        data += row
    part = lambda k, v: struct.pack(">I", len(v)) + k + v + struct.pack(">I", zlib.crc32(k + v))
    return b"\x89PNG\r\n\x1a\n" + part(b"IHDR", struct.pack(">IIBBBBB", px, px, 8, 6, 0, 0, 0)) + part(b"sRGB", b"\0") + part(b"IDAT", zlib.compress(bytes(data), 9)) + part(b"IEND", b"")


def icns(file):
    every = {int(k): picture(v) for k, v in json.load(open(file))["sizes"].items()}; made = {px: png(px, *every[min(k for k in every if k >= min(px, 128))]) for px in (16, 32, 64, 128, 256, 512, 1024)}
    body = b"".join(name + struct.pack(">I", len(made[px]) + 8) + made[px] for name, px in ((b"icp4", 16), (b"ic11", 32), (b"icp5", 32), (b"ic12", 64), (b"ic07", 128), (b"ic13", 256), (b"ic08", 256), (b"ic14", 512), (b"ic09", 512), (b"ic10", 1024)))
    return b"icns" + struct.pack(">I", len(body) + 8) + body


if __name__ == "__main__": open(sys.argv[2], "wb").write(icns(sys.argv[1]))
