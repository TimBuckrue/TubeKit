"""Sounds: a Unity 5.6 AudioClip to a WAV file. Unity 5.6 keeps a clip as a sound bank, which is decoded with the native
audio library RETUBED's Python already carries, called through ctypes with no output device. A clip that already holds
a WAV is kept as it is."""
import ctypes
import os
import re
import struct

from . import textures as T

LONG_WAV_BYTES = 8 << 20      # a decoded sound above this (about 45 s of 16-bit stereo) is called out to its maker

_OK = 0
_OPENMEMORY = 0x00000800
_CREATESAMPLE = 0x00000100
_OUTPUT_NOSOUND = 2
_TIMEUNIT_PCMBYTES = 0x00000004
_FORMAT_PCMFLOAT = 5


def _library():
    import importlib.util
    spec = importlib.util.find_spec("fmod_toolkit")     # found, not imported: its own module needs more packages
    if spec is None or not spec.submodule_search_locations:
        raise RuntimeError("the audio library of RETUBED's Python is not there")
    base = os.path.join(list(spec.submodule_search_locations)[0], "libfmod", "Windows")
    for root, _, files in os.walk(base):
        if "fmod.dll" in files and ("x64" in root or "64" in root or len(files) == 1):
            return ctypes.WinDLL(os.path.join(root, "fmod.dll"))
    return ctypes.WinDLL(os.path.join(base, "fmod.dll"))


class _ExInfo(ctypes.Structure):
    _fields_ = [("cbsize", ctypes.c_int), ("length", ctypes.c_uint)] + [("_rest", ctypes.c_byte * 512)]


def wav_header(pcm_len, channels, rate, bits, float_samples=False):
    block = channels * bits // 8
    return (b"RIFF" + struct.pack("<I", 36 + pcm_len) + b"WAVE" + b"fmt " +
            struct.pack("<IHHIIHH", 16, 3 if float_samples else 1, channels, rate, rate * block, block, bits) +
            b"data" + struct.pack("<I", pcm_len))


def bank_to_wav(data):
    """a sound bank to (wav bytes, channels, rate, seconds)"""
    lib = _library()
    system = ctypes.c_void_p()
    created = False
    for minor in range(0x00, 0x04):          # the header version this library accepts
        for patch in range(0x00, 0x40):
            if lib.FMOD_System_Create(ctypes.byref(system), ctypes.c_uint((0x0002 << 16) | (minor << 8) | patch)) == _OK:
                created = True
                break
        if created:
            break
    if not created:
        raise RuntimeError("the audio library refused every version it was offered")
    try:
        lib.FMOD_System_SetOutput(system, _OUTPUT_NOSOUND)
        r = lib.FMOD_System_Init(system, 4, 0, None)
        if r != _OK:
            raise RuntimeError("the audio library did not start (%d)" % r)
        buf = ctypes.create_string_buffer(bytes(data), len(data))
        sound = ctypes.c_void_p()
        ok = False
        for cb in range(200, 520, 4):          # the size of its info record differs between versions
            ex = _ExInfo()
            ex.cbsize = cb
            ex.length = len(data)
            if lib.FMOD_System_CreateSound(system, buf, _OPENMEMORY | _CREATESAMPLE, ctypes.byref(ex), ctypes.byref(sound)) == _OK:
                ok = True
                break
        if not ok:
            raise RuntimeError("the sound bank could not be opened")
        n = ctypes.c_int()
        lib.FMOD_Sound_GetNumSubSounds(sound, ctypes.byref(n))
        snd = sound
        if n.value > 0:
            sub = ctypes.c_void_p()
            if lib.FMOD_Sound_GetSubSound(sound, 0, ctypes.byref(sub)) == _OK:
                snd = sub
        stype, fmt, ch, bits = ctypes.c_int(), ctypes.c_int(), ctypes.c_int(), ctypes.c_int()
        lib.FMOD_Sound_GetFormat(snd, ctypes.byref(stype), ctypes.byref(fmt), ctypes.byref(ch), ctypes.byref(bits))
        freq, prio = ctypes.c_float(), ctypes.c_int()
        lib.FMOD_Sound_GetDefaults(snd, ctypes.byref(freq), ctypes.byref(prio))
        length = ctypes.c_uint()
        lib.FMOD_Sound_GetLength(snd, ctypes.byref(length), _TIMEUNIT_PCMBYTES)
        p1, p2 = ctypes.c_void_p(), ctypes.c_void_p()
        l1, l2 = ctypes.c_uint(), ctypes.c_uint()
        r = lib.FMOD_Sound_Lock(snd, 0, length, ctypes.byref(p1), ctypes.byref(p2), ctypes.byref(l1), ctypes.byref(l2))
        if r != _OK:
            raise RuntimeError("the sound could not be read (%d)" % r)
        pcm = ctypes.string_at(p1, l1.value) + (ctypes.string_at(p2, l2.value) if p2.value and l2.value else b"")
        lib.FMOD_Sound_Unlock(snd, p1, p2, l1, l2)
        lib.FMOD_Sound_Release(sound)
        channels = ch.value or 2
        rate = int(freq.value) or 44100
        fl = fmt.value == _FORMAT_PCMFLOAT
        bits_v = 32 if fl else (bits.value or 16)
        block = channels * bits_v // 8
        return wav_header(len(pcm), channels, rate, bits_v, fl) + pcm, channels, rate, len(pcm) / float(rate * block)
    finally:
        lib.FMOD_System_Release(system)


def clip_bytes(clip):
    """the stored bytes of an AudioClip (inline, or from its stream file)"""
    r = getattr(clip, "m_Resource", None)
    if r is not None and getattr(r, "m_Source", None):
        return T.read_stream(r.m_Source, r.m_Offset, r.m_Size, clip.object_reader.assets_file)
    return bytes(getattr(clip, "m_AudioData", b"") or b"")


def clip_to_wav(clip):
    """(wav bytes, info) of an AudioClip, where info has name, channels, rate, seconds"""
    raw = clip_bytes(clip)
    if raw[:4] == b"RIFF":
        wav = raw
        ch, rate = struct.unpack_from("<HI", raw, 22) if len(raw) >= 28 else (0, 0)
    else:
        wav, ch, rate, _ = bank_to_wav(raw)
    return bytes(wav), dict(name=clip.m_Name, channels=ch, rate=rate, seconds=round(float(getattr(clip, "m_Length", 0.0)), 3))


def check_wav(buf):
    """problems of a WAV file the game's loader reads (PCM 16-bit, PCM 8-bit, or float 32-bit) ([] when none)"""
    if len(buf) < 44 or buf[:4] != b"RIFF" or buf[8:12] != b"WAVE":
        return ["not a WAV file"]
    o, fmt, data = 12, None, None
    while o + 8 <= len(buf):
        cid, n = buf[o:o + 4], struct.unpack_from("<I", buf, o + 4)[0]
        if cid == b"fmt ":
            fmt = struct.unpack_from("<HHIIHH", buf, o + 8)
        elif cid == b"data":
            data = n
        o += 8 + n + (n & 1)
    if fmt is None or data is None:
        return ["the WAV file has no format or no data"]
    tag, ch, rate, _, _, bits = fmt
    if (tag, bits) not in ((1, 16), (1, 8), (3, 32)) or not 1 <= ch <= 8 or rate <= 0:
        return [f"the WAV file's sample format ({tag}, {bits} bits, {ch} channels) is not one the game reads"]
    return []


def safe_name(name):
    return re.sub(r"[^A-Za-z0-9_.-]", "_", name or "sound").strip("._") or "sound"
