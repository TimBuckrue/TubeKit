"""The raw field reader for scripts without type trees. The first game's own files keep no type trees for its
scripts, so their fields are read from the bytes in Unity's serialization order, the order of the class's serialized
fields. A reader for a class lists that order (from the class's field names, never its code) and calls end() to check
that it used every byte: a mismatch means the build differs from the one the order was taken from.

Example, a class with a bool, a reference, and a list of floats:

    r = R(Level.mb_fields(mb))
    on = r.bool()
    target = r.pptr()
    values = r.f(r.count())
    r.end("MyClass")
"""
import struct


class R:
    def __init__(self, raw, o=0):
        self.b, self.o = raw, o

    def align(self):
        self.o += (-self.o) % 4

    def i(self):
        v = struct.unpack_from("<i", self.b, self.o)[0]
        self.o += 4
        return v

    def u8(self):
        v = self.b[self.o]
        self.o += 1
        return v

    def f(self, n=1):
        v = struct.unpack_from("<%df" % n, self.b, self.o)
        self.o += 4 * n
        return v[0] if n == 1 else list(v)

    def bool(self):
        v = self.b[self.o] != 0
        self.o += 1
        self.align()
        return v

    def pptr(self):
        fid, pid = struct.unpack_from("<iq", self.b, self.o)
        self.o += 12
        return (fid, pid)

    def count(self, limit=10000):
        n = self.i()
        if not 0 <= n < limit:
            raise ValueError("bad list length %d at byte %d" % (n, self.o - 4))
        return n

    def plist(self):
        return [self.pptr() for _ in range(self.count())]

    def ilist(self):
        return [self.i() for _ in range(self.count())]

    def flist(self):
        n = self.count()
        return self.f(n) if n > 1 else ([self.f()] if n == 1 else [])

    def string(self):
        n = self.count(1 << 20)
        v = self.b[self.o:self.o + n].decode("utf-8", "replace")
        self.o += n
        self.align()
        return v

    def vec(self, n=3):
        return self.f(n)

    def color(self):
        return self.f(4)

    def anim_curve(self):
        """an AnimationCurve as Unity 5.6 keeps it: keyframes of time, value, in slope, out slope"""
        keys = [self.f(4) for _ in range(self.count())]
        self.i()
        self.i()
        self.i()
        return keys

    def end(self, what):
        if self.o != len(self.b):
            raise ValueError("%s: read %d of %d bytes" % (what, self.o, len(self.b)))


def audio_event(r):
    """the first game's AudioEvent: clips, volume range, pitch range, length range"""
    return dict(clips=r.plist(), volume=r.f(2), pitch=r.f(2), length=r.f(2))


def audio_event_fields(ev):
    """the same from a type tree (a mod's bundle keeps one): clips as (file id, path id)"""
    return dict(clips=[(c["m_FileID"], c["m_PathID"]) for c in ev.get("Clips", [])],
                volume=[ev.get("VolumeRange", {}).get("x", 1.0), ev.get("VolumeRange", {}).get("y", 1.0)],
                pitch=[ev.get("PitchRange", {}).get("x", 1.0), ev.get("PitchRange", {}).get("y", 1.0)])
