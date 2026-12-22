"""Unpacks one crunched texture (standard input to standard output) in a child process, so a fault in the native
decoder cannot end the converter. Unity 5.6 writes the original crunch format (texture2ddecoder.unpack_crunch). The
decoder for Unity 2017.3 and later corrupted memory when given 5.6 data."""
import sys

import texture2ddecoder


def main():
    data = sys.stdin.buffer.read()
    sys.stdout.buffer.write(texture2ddecoder.unpack_crunch(data))
    sys.stdout.buffer.flush()


if __name__ == "__main__":
    main()
