// The Unity-free half of TubeKit's texture files (docs\ITEM_PACKAGE.md, "The file formats"): the header, the size rule
// for block compression, and the mip chain. F45T (PackageBuild.cs) compresses the levels with Unity's own compressor.
//
// The size rule: block compressed formats need a width and height that are multiples of 4, so a picture of any other
// size is resampled (bilinear) up to the next multiples of 4 before its mips are made. Mips are box filtered, each from
// the level above. Color in an sRGB kind is averaged in linear light, alpha and every linear kind as stored.
using System;

namespace TubeKit.Unity.Editor
{
    internal static class TextureBytes
    {
        internal const int DXT1 = 10, DXT5 = 12;
        internal const int HeaderSize = 28;

        /// <summary>the 28-byte header and the data, as python\tubekit_py\unity\textures.py's pack_f45t</summary>
        internal static byte[] Pack(int format, int width, int height, int mips, byte[] data, bool linear)
        {
            var b = new byte[HeaderSize + data.Length];
            b[0] = (byte)'F'; b[1] = (byte)'4'; b[2] = (byte)'5'; b[3] = (byte)'T';
            Put16(b, 4, 1);
            Put16(b, 6, linear ? 1 : 0);
            Put32(b, 8, (uint)width);
            Put32(b, 12, (uint)height);
            Put32(b, 16, (uint)format);
            Put32(b, 20, (uint)mips);
            Put32(b, 24, (uint)data.Length);
            Buffer.BlockCopy(data, 0, b, HeaderSize, data.Length);
            return b;
        }

        /// <summary>the next multiple of 4, at least 4</summary>
        internal static int Up4(int n) => Math.Max(4, (n + 3) / 4 * 4);

        /// <summary>RGBA bytes (4 per pixel, bottom row first) resampled to a new size, bilinear, edges clamped</summary>
        internal static byte[] Resize(byte[] rgba, int w, int h, int nw, int nh, bool srgb)
        {
            if (nw == w && nh == h) return (byte[])rgba.Clone();
            var src = ToLinear(rgba, srgb);
            var dst = new float[nw * nh * 4];
            for (int y = 0; y < nh; y++)
            {
                double fy = (y + 0.5) * h / nh - 0.5;
                int y0 = (int)Math.Floor(fy);
                double ty = fy - y0;
                int ya = Clamp(y0, 0, h - 1), yb = Clamp(y0 + 1, 0, h - 1);
                for (int x = 0; x < nw; x++)
                {
                    double fx = (x + 0.5) * w / nw - 0.5;
                    int x0 = (int)Math.Floor(fx);
                    double tx = fx - x0;
                    int xa = Clamp(x0, 0, w - 1), xb = Clamp(x0 + 1, 0, w - 1);
                    for (int c = 0; c < 4; c++)
                    {
                        double a = src[(ya * w + xa) * 4 + c] * (1 - tx) + src[(ya * w + xb) * 4 + c] * tx;
                        double bb = src[(yb * w + xa) * 4 + c] * (1 - tx) + src[(yb * w + xb) * 4 + c] * tx;
                        dst[(y * nw + x) * 4 + c] = (float)(a * (1 - ty) + bb * ty);
                    }
                }
            }
            return FromLinear(dst, srgb);
        }

        /// <summary>every level of a full mip chain, the first one the picture itself</summary>
        internal static byte[][] MipChain(byte[] rgba, int w, int h, bool srgb)
        {
            int n = FullMips(w, h);
            var levels = new byte[n][];
            levels[0] = rgba;
            var cur = ToLinear(rgba, srgb);
            int cw = w, ch = h;
            for (int i = 1; i < n; i++)
            {
                int nw = Math.Max(1, w >> i), nh = Math.Max(1, h >> i);
                var next = new float[nw * nh * 4];
                for (int y = 0; y < nh; y++)
                {
                    // the source rows and columns this pixel covers: two each, or one where a side is already 1
                    int y0 = ch == nh ? y : 2 * y, y1 = ch == nh ? y : Math.Min(ch - 1, 2 * y + 1);
                    for (int x = 0; x < nw; x++)
                    {
                        int x0 = cw == nw ? x : 2 * x, x1 = cw == nw ? x : Math.Min(cw - 1, 2 * x + 1);
                        for (int c = 0; c < 4; c++)
                        {
                            float s = cur[(y0 * cw + x0) * 4 + c] + cur[(y0 * cw + x1) * 4 + c] + cur[(y1 * cw + x0) * 4 + c] + cur[(y1 * cw + x1) * 4 + c];
                            next[(y * nw + x) * 4 + c] = s * 0.25f;
                        }
                    }
                }
                levels[i] = FromLinear(next, srgb);
                cur = next;
                cw = nw;
                ch = nh;
            }
            return levels;
        }

        internal static int FullMips(int w, int h)
        {
            int n = 1, m = Math.Max(w, h);
            while (m > 1) { m >>= 1; n++; }
            return n;
        }

        static readonly float[] SrgbToLinear = MakeTable();

        static float[] MakeTable()
        {
            var t = new float[256];
            for (int i = 0; i < 256; i++)
            {
                double c = i / 255.0;
                t[i] = (float)(c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4));
            }
            return t;
        }

        static float[] ToLinear(byte[] rgba, bool srgb)
        {
            var f = new float[rgba.Length];
            for (int k = 0; k < rgba.Length; k++)
                f[k] = srgb && (k & 3) != 3 ? SrgbToLinear[rgba[k]] : rgba[k] / 255f;
            return f;
        }

        static byte[] FromLinear(float[] f, bool srgb)
        {
            var b = new byte[f.Length];
            for (int k = 0; k < f.Length; k++)
            {
                double c = Math.Max(0.0, Math.Min(1.0, f[k]));
                if (srgb && (k & 3) != 3) c = c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055;
                b[k] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(c * 255.0)));
            }
            return b;
        }

        static int Clamp(int x, int lo, int hi) => x < lo ? lo : x > hi ? hi : x;

        static void Put16(byte[] b, int o, int x) { b[o] = (byte)x; b[o + 1] = (byte)(x >> 8); }

        static void Put32(byte[] b, int o, uint x)
        {
            b[o] = (byte)x; b[o + 1] = (byte)(x >> 8); b[o + 2] = (byte)(x >> 16); b[o + 3] = (byte)(x >> 24);
        }
    }

    /// <summary>16-bit PCM WAV files. Unity-free: the offline tests read what it writes with the shared WavReader.</summary>
    internal static class WavBytes
    {
        /// <summary>a RIFF WAVE file of interleaved samples from -1 to 1, as 16-bit PCM</summary>
        internal static byte[] Pcm16(float[] samples, int channels, int rate)
        {
            int frames = samples.Length / channels;
            int dataLen = frames * channels * 2;
            var b = new byte[44 + dataLen];
            Ascii(b, 0, "RIFF");
            Put32(b, 4, (uint)(36 + dataLen));
            Ascii(b, 8, "WAVE");
            Ascii(b, 12, "fmt ");
            Put32(b, 16, 16);
            Put16(b, 20, 1);
            Put16(b, 22, channels);
            Put32(b, 24, (uint)rate);
            Put32(b, 28, (uint)(rate * channels * 2));
            Put16(b, 32, channels * 2);
            Put16(b, 34, 16);
            Ascii(b, 36, "data");
            Put32(b, 40, (uint)dataLen);
            for (int k = 0; k < frames * channels; k++)
            {
                float s = samples[k];
                if (float.IsNaN(s)) s = 0f;
                int q = (int)Math.Round(Math.Max(-1f, Math.Min(1f, s)) * 32767.0);
                Put16(b, 44 + 2 * k, q);
            }
            return b;
        }

        static void Ascii(byte[] b, int o, string s) { for (int k = 0; k < s.Length; k++) b[o + k] = (byte)s[k]; }

        static void Put16(byte[] b, int o, int x) { b[o] = (byte)x; b[o + 1] = (byte)(x >> 8); }

        static void Put32(byte[] b, int o, uint x)
        {
            b[o] = (byte)x; b[o + 1] = (byte)(x >> 8); b[o + 2] = (byte)(x >> 16); b[o + 3] = (byte)(x >> 24);
        }
    }
}
