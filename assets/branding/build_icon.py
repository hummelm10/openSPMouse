"""Build the Windows icon from the original PNG mark.

Requires ffmpeg only when regenerating the artwork; the checked-in .ico is used
directly by the application build.
"""

from pathlib import Path
import struct
import subprocess
import tempfile


HERE = Path(__file__).resolve().parent
SOURCE = HERE / "openspmouse-mark.png"
OUTPUT = HERE / "openspmouse.ico"
SIZES = (16, 24, 32, 48, 64, 128, 256)


def main() -> None:
    images = []
    with tempfile.TemporaryDirectory() as temporary:
        for size in SIZES:
            png = Path(temporary) / f"{size}.png"
            subprocess.run(
                [
                    "ffmpeg", "-hide_banner", "-loglevel", "error", "-y",
                    "-i", str(SOURCE),
                    "-vf", f"scale={size}:{size}:flags=lanczos",
                    "-frames:v", "1", str(png),
                ],
                check=True,
            )
            images.append(png.read_bytes())

    offset = 6 + 16 * len(SIZES)
    with OUTPUT.open("wb") as icon:
        icon.write(struct.pack("<HHH", 0, 1, len(SIZES)))
        for size, data in zip(SIZES, images):
            icon.write(struct.pack("<BBBBHHII", size % 256, size % 256,
                                   0, 0, 1, 32, len(data), offset))
            offset += len(data)
        for data in images:
            icon.write(data)
    print(OUTPUT)


if __name__ == "__main__":
    main()
