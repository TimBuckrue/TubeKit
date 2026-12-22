"""Writes the sound files of the sounds test mod (tests\\sounds\\mod\\items\\sounds): short sine beeps of TubeKit's own,
mono, 16-bit, 48000 Hz, so a replaced sound is easy to tell by ear when the suite runs with sound. Run it again only
to change them:

    python tests\\sounds\\make_test_sounds.py
"""
import math
import os
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "mod", "items", "sounds")
RATE = 48000

# name -> (frequency in Hz, seconds)
BEEPS = {"beep_high.wav": (1760.0, 0.25), "beep_low.wav": (440.0, 0.25), "hum_loop.wav": (220.0, 1.0)}


def beep(freq, seconds):
    n = int(RATE * seconds)
    fade = int(RATE * 0.01)
    out = bytearray()
    for i in range(n):
        env = min(1.0, i / fade, (n - 1 - i) / fade) if fade else 1.0
        out += struct.pack("<h", int(12000 * env * math.sin(2 * math.pi * freq * i / RATE)))
    return bytes(out)


def wav(data):
    return (b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVE" + b"fmt " +
            struct.pack("<IHHIIHH", 16, 1, 1, RATE, RATE * 2, 2, 16) + b"data" + struct.pack("<I", len(data)) + data)


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, (f, s) in BEEPS.items():
        with open(os.path.join(OUT, name), "wb") as fh:
            fh.write(wav(beep(f, s)))
        print(os.path.join(OUT, name))


if __name__ == "__main__":
    main()
