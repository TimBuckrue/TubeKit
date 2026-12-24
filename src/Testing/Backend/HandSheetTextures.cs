// The hand sheet's textures: a hand model's maps saved as PNG files beside the sheet, <texture name>.hand.png. The game's
// textures are not readable by code, so each is drawn into a render target of its own size (at most 2048 on a side,
// smaller in proportion) and read back (GameTextures.Read). A color map is drawn as sRGB, so the PNG holds the colors the texture holds. A
// normal map is written as a plain tangent-space map (x in red, y in green, z in blue, alpha 1): the game's normal maps
// keep x in alpha and y in green, which the texture's format tells, or else the pixels do. A packed map is written as it
// is. Each texture is saved once in a run. Nothing throws: a texture that fails is one problem line.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed class HandTextures
    {
        internal enum Kind { Color, Normal, Packed }
        internal const string Suffix = ".hand.png";
        const int MaxSize = 2048;

        readonly string folder, prefix, suffix;
        internal readonly bool Enabled;
        readonly Dictionary<string, string> done = new Dictionary<string, string>();
        readonly Dictionary<string, string> froms = new Dictionary<string, string>();
        readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
        internal int Written;

        internal HandTextures(string folder, bool enabled) : this(folder, enabled, "", Suffix) { }

        /// <summary>the files are named prefix + the texture's name + suffix: an item sheet's are &lt;ID&gt;.&lt;texture&gt;.item.png</summary>
        internal HandTextures(string folder, bool enabled, string prefix, string suffix)
        {
            this.folder = folder;
            Enabled = enabled;
            this.prefix = prefix ?? "";
            this.suffix = suffix ?? Suffix;
        }

        /// <summary>one problem line per shader and missing value, with the shader's properties</summary>
        internal void Unknown(Shader sh, string what, string value, HandSheetRun run)
        {
            string key = (sh != null ? sh.name : "") + "|" + value;
            if (!reported.Add(key)) return;
            run.Problem(what, "its shader " + (sh != null ? sh.name : "(none)") + " has no " + value + " TubeKit knows. Its properties: " +
                              HandSheetRead.PropertyList(sh));
        }

        /// <summary>the texture saved as a PNG beside the sheet -> its file name, or null when there is none or it fails</summary>
        internal string Save(Texture t, Kind kind, string what, HandSheetRun run, out string normalFrom) =>
            Save(t, kind, what, run.Problem, out normalFrom);

        /// <summary>as Save, each problem given to problem(what, why)</summary>
        internal string Save(Texture t, Kind kind, string what, Action<string, string> problem, out string normalFrom)
        {
            var run = new ProblemSink(problem);
            normalFrom = null;
            if (t == null) return null;
            string key = t.GetInstanceID() + "|" + kind;
            if (done.TryGetValue(key, out var file))
            {
                froms.TryGetValue(key, out normalFrom);
                return file;
            }
            done[key] = null;
            Texture2D tex = null;
            try
            {
                int w = t.width, h = t.height;
                if (w <= 0 || h <= 0) { run.Problem(what, "its texture " + t.name + " has no size"); return null; }
                float k = Mathf.Min(1f, (float)MaxSize / Mathf.Max(w, h));
                w = Mathf.Max(1, Mathf.RoundToInt(w * k));
                h = Mathf.Max(1, Mathf.RoundToInt(h * k));
                bool linear = kind != Kind.Color;
                tex = GameTextures.Read(t, w, h, linear);
                if (kind == Kind.Normal)
                {
                    var px = tex.GetPixels32();
                    normalFrom = Normals(t, px);
                    tex.SetPixels32(px);
                }
                tex.Apply(false);
                var png = tex.EncodeToPNG();
                if (png == null || png.Length == 0) { run.Problem(what, "its texture " + t.name + " could not be written as a PNG"); return null; }
                file = Name(t.name, kind);
                File.WriteAllBytes(Path.Combine(folder, file), png);
                done[key] = file;
                if (normalFrom != null) froms[key] = normalFrom;
                Written++;
                return file;
            }
            catch (Exception e)
            {
                run.Problem(what, "its texture " + t.name + " could not be read (" + HandSheetRead.Why(e) + ")");
                return null;
            }
            finally
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
        }

        string Name(string texture, Kind kind)
        {
            string stem = HandSheetJson.Stem(string.IsNullOrEmpty(texture) ? kind.ToString().ToLowerInvariant() : texture);
            string n = stem;
            for (int i = 2; !names.Add(n); i++) n = stem + "_" + i;
            return prefix + n + suffix;
        }

        sealed class ProblemSink
        {
            readonly Action<string, string> problem;
            internal ProblemSink(Action<string, string> problem) { this.problem = problem; }
            internal void Problem(string what, string why) => problem?.Invoke(what, why);
        }

        /// <summary>
        /// the pixels of a normal map made plain, in place -> where x and y were read from. By the format: two channels
        /// (BC5, RG) give x in red and y in green, DXT5 (BC3) x in alpha and y in green. Any other format is told by its
        /// pixels: red and green alike with alpha that varies is x in alpha, a high blue is a plain map
        /// </summary>
        static string Normals(Texture t, Color32[] px)
        {
            string fmt;
            try { fmt = t.graphicsFormat.ToString(); } catch (Exception) { fmt = "unknown"; }
            string layout;
            string f = fmt.ToUpperInvariant();
            if (f.Contains("BC5") || f.StartsWith("RG_") || f.StartsWith("R8G8_") || f.StartsWith("R16G16_")) layout = "rg";
            else if (f.Contains("DXT5") || f.Contains("BC3")) layout = "ag";
            else
            {
                long rg = 0, b = 0;
                bool alpha = false;
                int step = Math.Max(1, px.Length / 4096), n = 0;
                for (int i = 0; i < px.Length; i += step, n++)
                {
                    rg += Math.Abs(px[i].r - px[i].g);
                    b += px[i].b;
                    if (px[i].a < 250) alpha = true;
                }
                n = Math.Max(1, n);
                layout = rg / n < 6 && alpha ? "ag" : b / n > 160 ? "rgb" : "rg";
            }
            for (int i = 0; i < px.Length; i++)
            {
                var p = px[i];
                float x = (layout == "ag" ? p.a : p.r) / 255f * 2f - 1f, y = p.g / 255f * 2f - 1f;
                float z = layout == "rgb" ? p.b / 255f * 2f - 1f : Mathf.Sqrt(Mathf.Max(0f, 1f - x * x - y * y));
                px[i] = new Color32(B(x), B(y), B(z), 255);
            }
            return fmt + ", " + (layout == "ag" ? "x from alpha, y from green" : layout == "rg" ? "x from red, y from green" : "x, y, and z from red, green, and blue");
        }

        static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt((v * 0.5f + 0.5f) * 255f), 0, 255);
    }
}
