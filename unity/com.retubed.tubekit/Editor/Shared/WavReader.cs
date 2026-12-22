// COPY of src\Items\Backend\WavReader.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// A RIFF WAV reader: PCM 8, 16, 24, and 32 bit, and 32-bit float, any channel count (the original mod's Wav.ToClip, checked).
// Unity-free: ModItems.LoadWav makes the clip from its samples, and the offline test runs it on made-up files.
using System;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed class WavData
    {
        internal int Channels, Rate, Frames;
        internal float[] Samples;
    }

    internal static class WavReader
    {
        /// <summary>the samples, or null with the reason</summary>
        internal static WavData Decode(byte[] b, out string why)
        {
            why = null;
            if (b == null || b.Length < 12) { why = "the file is too short to be a WAV file"; return null; }
            if (Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE") { why = "it is not a RIFF WAVE file"; return null; }
            long p = 12;
            int fmt = -1, channels = 0, rate = 0, bits = 0;
            long dataOff = -1, dataLen = 0;
            while (p + 8 <= b.Length)
            {
                string id = Encoding.ASCII.GetString(b, (int)p, 4);
                long len = BitConverter.ToUInt32(b, (int)p + 4);
                long body = p + 8;
                if (id == "fmt ")
                {
                    if (len < 16 || body + 16 > b.Length) { why = "its format chunk is too short"; return null; }
                    fmt = BitConverter.ToUInt16(b, (int)body);
                    channels = BitConverter.ToUInt16(b, (int)body + 2);
                    rate = BitConverter.ToInt32(b, (int)body + 4);
                    bits = BitConverter.ToUInt16(b, (int)body + 14);
                    if (fmt == 0xFFFE && len >= 26 && body + 26 <= b.Length) fmt = BitConverter.ToUInt16(b, (int)body + 24);   // WAVE_FORMAT_EXTENSIBLE
                }
                else if (id == "data")
                {
                    dataOff = body;
                    dataLen = Math.Min(len, b.Length - body);
                    break;
                }
                p = body + len + (len & 1);
            }
            if (fmt < 0) { why = "it has no format chunk"; return null; }
            if (dataOff < 0) { why = "it has no data chunk"; return null; }
            if (fmt != 1 && fmt != 3) { why = "its encoding (" + fmt + ") is not PCM or float"; return null; }
            if (channels < 1 || channels > 16) { why = "its channel count (" + channels + ") is not supported"; return null; }
            if (rate < 1000 || rate > 384000) { why = "its sample rate (" + rate + ") is not supported"; return null; }
            if (fmt == 3 && bits != 32) { why = "float samples must be 32 bit"; return null; }
            if (bits != 8 && bits != 16 && bits != 24 && bits != 32) { why = "its sample size (" + bits + " bit) is not supported"; return null; }
            int bytesPer = bits / 8;
            long frames = dataLen / (bytesPer * channels);
            if (frames < 1) { why = "it has no samples"; return null; }
            if (frames * channels > int.MaxValue / 2) { why = "it is too long"; return null; }
            var samples = new float[frames * channels];
            for (long i = 0; i < samples.Length; i++)
            {
                int o = (int)(dataOff + i * bytesPer);
                switch (bits)
                {
                    case 8: samples[i] = (b[o] - 128) / 128f; break;
                    case 16: samples[i] = BitConverter.ToInt16(b, o) / 32768f; break;
                    case 24: samples[i] = ((b[o] << 8 | b[o + 1] << 16 | b[o + 2] << 24) >> 8) / 8388608f; break;
                    default: samples[i] = fmt == 3 ? BitConverter.ToSingle(b, o) : BitConverter.ToInt32(b, o) / 2147483648f; break;
                }
            }
            return new WavData { Channels = channels, Rate = rate, Frames = (int)frames, Samples = samples };
        }
    }
}
