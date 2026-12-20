"""Writes the dev sample scenarios' placeholder images to backend/tools/seed/media.

The images are flat shapes drawn here, not artwork, so they carry no third-party rights and ship under this repo's
license. Real scenario images are uploaded through scenario authoring (PRD 0003). Standard library only:

    python3 backend/tools/seed/make_placeholder_images.py
"""

import pathlib
import struct
import zlib

WIDTH, HEIGHT = 640, 400

# image key -> (background, figure colour, figure box as x0, y0, x1, y1)
IMAGES = {
    "6f0c2a58-dev-sample-1": ((58, 62, 70), (20, 22, 26), (380, 120, 450, 360)),
    "9a41d7e3-dev-sample-2": ((92, 76, 60), (30, 24, 20), (260, 90, 340, 380)),
    "c25e8b10-dev-sample-3": ((24, 30, 48), (8, 10, 16), (470, 140, 530, 390)),
}


def png(background, figure, box):
    x0, y0, x1, y1 = box
    rows = bytearray()

    for y in range(HEIGHT):
        rows.append(0)

        for x in range(WIDTH):
            rows.extend(figure if x0 <= x < x1 and y0 <= y < y1 else background)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    header = struct.pack(">IIBBBBB", WIDTH, HEIGHT, 8, 2, 0, 0, 0)

    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(bytes(rows), 9)) + chunk(b"IEND", b"")


if __name__ == "__main__":
    folder = pathlib.Path(__file__).parent / "media"
    folder.mkdir(exist_ok=True)

    for key, (background, figure, box) in IMAGES.items():
        (folder / f"{key}.png").write_bytes(png(background, figure, box))
