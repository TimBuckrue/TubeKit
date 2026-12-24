// COPY of src\Levels\Features\Lighting\LightingFeature.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "lighting": baked lighting and the sky of a level, made with Unity's own tools (the Lighting
// window, Reflection Probes, Light Probe Groups, and the Environment's skybox) and read by TubeKit for Unity. This is its
// part of levels.json, shared by every reader (LevelFeature.cs). The game's part is LightingFeature.Game.cs, TubeKit for
// Unity's is Editor\Levels\Features\LightingFeature.Editor.cs, the Python validator's is
// python\tubekit_py\levelfeatures\lighting.py.
//
// A level's field "lighting", an object:
//   "reflections"   a list of reflection probes, each where it stands and what it covers. No picture is carried: the game
//                   renders each probe once, from its place, while the level loads. A cubemap made at run time is never
//                   taken as a reflection by the game's shaders, so rendering in the game is the only way that works.
//                   pos (3 numbers, required), rot (a rotation), size (3 numbers above 0, required), center (3 numbers),
//                   boxProjection (default false), blendDistance (0 or more, default 1), importance (0 to 1000, default
//                   1), intensity (0 or more, default 1), resolution (16 to 1024, a power of 2, default 128), near (above
//                   0, default 0.3), far (above near, default 1000), background (a color: the probe clears to it. Missing:
//                   it sees the level's sky).
//   "sky"           the maker's skybox, rendered to a cubemap at export and drawn in the game by the game's own cubemap
//                   sky shader: cubemap (a .f45c file of the package, required), exposure (0 to 8, default 1), rotation
//                   (0 to 360 degrees, default 0), tint (a color, default 0.5 gray, as Unity's). The level's sky.color
//                   stays beside it, for a TubeKit without it and for a sky whose file is missing.
//   "lightmaps"     the bake of Unity's Lighting window: mode ("nonDirectional", the default, or "directional"), and
//                   maps, at most 32, each a color map (color: a .f45t file, full HDR, BC6H or half floats) and, when
//                   directional, a direction map (dir: a .f45t file). A node that is lightmapped has "lightmap": index
//                   (of maps) and scaleOffset (4 numbers, as Unity's lightmapScaleOffset), and needs a mesh with its
//                   second UVs (uv1). Lightmaps are not an extra: the level's Baked lights are in them alone, so a
//                   level without them would be dark. A mistake leaves the level out, and minReader is 2.
//   "probes"        the bake's light probes: file (a .bin of the package: "TKLP", version 1, the count, then per probe
//                   3 numbers of its place in the level and Unity's 27 SphericalHarmonicsL2 numbers, all little-endian
//                   32-bit floats) and count (1 to 4604, the most the game's probe sets can give). Moving things, the
//                   player's hands, items, and enemies take their light from them. An extra: a mistake is a warning,
//                   and moving things take the ambient light instead.
//   "ambient"       the ambient light as Unity computed it from the Lighting window's Environment: probe, 27 numbers,
//                   Unity's SphericalHarmonicsL2 (9 coefficients of red, then green, then blue). The level's
//                   ambient.color stays beside it, the same way.
// Every level also gets the environment probe in the game, with or without the field, so shiny metal never reflects
// black. A level without the field reads as an empty list.
//
// The sky and the ambient light are extras too: a mistake in either is a warning, and the level shows its color.
// A reflection probe is an extra: a level reads without it. A probe with a mistake is left out with a warning, and the
// level loads. minReader stays 1 for reflections: a TubeKit without them shows the level as before.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed partial class LightingFeature : LevelFeature
    {
        internal override string Name => "lighting";
        internal override int Order => 300;

        /// <summary>the most reflection probes a level may have. The game's shaders blend at most 32 in view, the environment probe one of them</summary>
        internal const int MostReflections = 64;
        /// <summary>the probe sizes the game renders: powers of two</summary>
        internal static readonly int[] Resolutions = { 16, 32, 64, 128, 256, 512, 1024 };
        internal const int MostImportance = 1000;

        internal const string ProbeLeftOut = " The level loads without this reflection probe.";

        internal override void ReadLevel(LevelRead r, JValue level, LvlLevel l)
        {
            var part = new LightingPart();
            l.Parts.Set(part);
            var lv = level.Get("lighting");
            if (lv == null || lv.IsNull) return;
            LevelReader.Obj(lv, "lighting");
            ReadReflections(r, lv, part);
            ReadSky(r, lv, part);
            ReadAmbient(r, lv, part);
            ReadLightmaps(r, lv, part);
            ReadProbes(r, lv, part);
        }

        /// <summary>the most light probes a level may have: the base scene's 604 and 20 loads of the game's probe scene of 200 each</summary>
        internal const int MostProbes = 4604;
        internal const int ProbeHeaderBytes = 12, ProbeBytesEach = 30 * 4;
        internal const string ProbesLeftOut = " Moving things take the ambient light instead.";

        /// <summary>the size of a probes file of so many probes</summary>
        internal static long ProbesFileBytes(int count) => ProbeHeaderBytes + (long)count * ProbeBytesEach;

        static void ReadProbes(LevelRead r, JValue lighting, LightingPart part)
        {
            var v = lighting.Get("probes");
            if (v == null || v.IsNull) return;
            try
            {
                LevelReader.Obj(v, "lighting.probes");
                var fv = LevelReader.Need(v, "file", "lighting.probes.file");
                if (fv.Kind != JKind.String) throw new LevelReader.Mistake("lighting.probes.file", "must be a path in the package.");
                if (!PackageReader.SafePath(fv.String)) throw new LevelReader.Mistake("lighting.probes.file", "must be a path inside the package, with forward slashes.");
                if (!fv.String.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)) throw new LevelReader.Mistake("lighting.probes.file", "must be a .bin file.");
                int count = LevelReader.ReqInt(v, "count", "lighting.probes.count", 1, MostProbes);
                if (r.ChecksFiles)
                {
                    long size = r.FileSize(fv.String);
                    if (size < 0) throw new LevelReader.Mistake("lighting.probes.file", "the file " + fv.String + " is missing.");
                    if (size != ProbesFileBytes(count))
                        throw new LevelReader.Mistake("lighting.probes.file", "is " + size + " bytes, and " + count + " probes take " + ProbesFileBytes(count) + ".");
                }
                part.Probes = new LvlProbes { File = fv.String, Count = count };
            }
            catch (LevelReader.Mistake m) { r.Warn(m.Path, m.What + ProbesLeftOut); }
        }

        /// <summary>the most lightmaps a level may have</summary>
        internal const int MostLightmaps = 32;
        internal static readonly string[] LightmapModes = { "nonDirectional", "directional" };

        static void ReadLightmaps(LevelRead r, JValue lighting, LightingPart part)
        {
            var v = lighting.Get("lightmaps");
            if (v == null || v.IsNull) return;
            LevelReader.Obj(v, "lighting.lightmaps");
            var mv = v.Get("mode");
            part.Directional = mv != null && !mv.IsNull && LevelReader.Enum(mv, "lighting.lightmaps.mode", LightmapModes) == "directional";
            var maps = LevelReader.ReqList(v, "maps", "lighting.lightmaps.maps");
            if (maps.Count > MostLightmaps) throw new LevelReader.Mistake("lighting.lightmaps.maps", "a level has at most " + MostLightmaps + " lightmaps.");
            for (int k = 0; k < maps.Count; k++)
            {
                string p = "lighting.lightmaps.maps[" + k + "]";
                LevelReader.Obj(maps[k], p);
                var m = new LvlLightmap { Color = TexturePath(r, maps[k], "color", p + ".color", true, part) };
                m.Dir = TexturePath(r, maps[k], "dir", p + ".dir", part.Directional, part);
                if (m.Dir != null && !part.Directional) throw new LevelReader.Mistake(p + ".dir", "a non-directional lightmap has no direction map.");
                part.Lightmaps.Add(m);
            }
        }

        static string TexturePath(LevelRead r, JValue o, string key, string p, bool required, LightingPart part)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull)
            {
                if (required) throw new LevelReader.Mistake(p, "is required.");
                return null;
            }
            if (v.Kind != JKind.String) throw new LevelReader.Mistake(p, "must be a path in the package.");
            if (!PackageReader.SafePath(v.String)) throw new LevelReader.Mistake(p, "must be a path inside the package, with forward slashes.");
            if (!v.String.EndsWith(".f45t", StringComparison.OrdinalIgnoreCase)) throw new LevelReader.Mistake(p, "must be a .f45t file.");
            if (r.ChecksFiles)
            {
                long size = r.FileSize(v.String);
                if (size < 0) throw new LevelReader.Mistake(p, "the file " + v.String + " is missing.");
                part.LightmapBytes += size;
            }
            return v.String;
        }

        internal override void ReadNode(LevelRead r, JValue node, string path, int index, LvlLevel l, LvlNode n)
        {
            var v = node.Get("lightmap");
            if (v == null || v.IsNull) return;
            string p = path + ".lightmap";
            LevelReader.Obj(v, p);
            var lm = new LvlNodeLightmap
            {
                Index = LevelReader.ReqInt(v, "index", p + ".index", 0, MostLightmaps - 1),
                ScaleOffset = LevelReader.ReqVec(v, "scaleOffset", p + ".scaleOffset", 4),
            };
            if (!n.Mesh.HasValue) throw new LevelReader.Mistake(p, "a lightmapped node needs a mesh with its second UVs (uv1).");
            var mesh = r.Items.Mesh(n.Mesh.Value);
            if (mesh != null && (mesh.Flags & 8) == 0) throw new LevelReader.Mistake(p, "mesh " + n.Mesh.Value + " has no second UVs (uv1), which a lightmap needs.");
            n.Parts.Set(lm);
        }

        internal override void CheckLevel(LevelRead r, LvlLevel l)
        {
            var part = Of(l);
            for (int i = 0; i < l.Nodes.Count; i++)
            {
                var lm = l.Nodes[i].Parts.Get<LvlNodeLightmap>();
                if (lm != null && lm.Index >= part.Lightmaps.Count)
                    throw new LevelReader.Mistake("nodes[" + i + "].lightmap.index", "the level has " + part.Lightmaps.Count + (part.Lightmaps.Count == 1 ? " lightmap." : " lightmaps."));
            }
        }

        internal override int MinReader(LvlLevel l) => Of(l).Lightmaps.Count > 0 ? 2 : 1;

        internal const string SkyLeftOut = " The level shows its sky color instead.", AmbientLeftOut = " The level takes its ambient color instead.";
        internal const float MostExposure = 8f;

        static void ReadSky(LevelRead r, JValue lighting, LightingPart part)
        {
            var v = lighting.Get("sky");
            if (v == null || v.IsNull) return;
            try
            {
                LevelReader.Obj(v, "lighting.sky");
                var sky = new LvlSky();
                sky.Cubemap = CubemapPath(v, "cubemap", "lighting.sky.cubemap");
                sky.Exposure = LevelReader.OptNum(v, "exposure", "lighting.sky.exposure", 0f, MostExposure, 1f);
                sky.Rotation = LevelReader.OptNum(v, "rotation", "lighting.sky.rotation", 0f, 360f, 0f);
                sky.Tint = LevelReader.OptColor(v, "tint", "lighting.sky.tint", sky.Tint, 1f);
                if (r.ChecksFiles && r.FileSize(sky.Cubemap) < 0)
                {
                    r.Warn("lighting.sky.cubemap", "the file " + sky.Cubemap + " is missing." + SkyLeftOut);
                    return;
                }
                part.Sky = sky;
            }
            catch (LevelReader.Mistake m) { r.Warn(m.Path, m.What + SkyLeftOut); }
        }

        static string CubemapPath(JValue o, string key, string p)
        {
            var v = LevelReader.Need(o, key, p);
            if (v.Kind != JKind.String) throw new LevelReader.Mistake(p, "must be a path in the package.");
            if (!PackageReader.SafePath(v.String)) throw new LevelReader.Mistake(p, "must be a path inside the package, with forward slashes.");
            if (!v.String.EndsWith(".f45c", StringComparison.OrdinalIgnoreCase)) throw new LevelReader.Mistake(p, "must be a .f45c file.");
            return v.String;
        }

        static void ReadAmbient(LevelRead r, JValue lighting, LightingPart part)
        {
            var v = lighting.Get("ambient");
            if (v == null || v.IsNull) return;
            try
            {
                LevelReader.Obj(v, "lighting.ambient");
                part.AmbientProbe = LevelReader.ReqVec(v, "probe", "lighting.ambient.probe", 27);
            }
            catch (LevelReader.Mistake m) { r.Warn(m.Path, m.What + AmbientLeftOut); }
        }

        static void ReadReflections(LevelRead r, JValue lighting, LightingPart part)
        {
            var list = lighting.Get("reflections");
            if (list == null || list.IsNull) return;
            if (list.Kind != JKind.Array)
            {
                r.Warn("lighting.reflections", "must be a list. The level loads without its reflection probes.");
                return;
            }
            for (int k = 0; k < list.Items.Count; k++)
            {
                if (part.Reflections.Count == MostReflections)
                {
                    r.Warn("lighting.reflections", "a level has at most " + MostReflections + " reflection probes, so the ones after the first " + MostReflections + " are left out.");
                    break;
                }
                string p = "lighting.reflections[" + k + "]";
                try { part.Reflections.Add(Reflection(list.Items[k], p)); }
                catch (LevelReader.Mistake m) { r.Warn(m.Path, m.What + ProbeLeftOut); }
            }
        }

        static LvlReflection Reflection(JValue v, string p)
        {
            LevelReader.Obj(v, p);
            var e = new LvlReflection();
            e.Pos = LevelReader.ReqVec(v, "pos", p + ".pos", 3);
            e.Rot = LevelReader.OptRot(v, "rot", p + ".rot", e.Rot);
            e.Size = LevelReader.ReqVec(v, "size", p + ".size", 3);
            if (!(e.Size[0] > 0f && e.Size[1] > 0f && e.Size[2] > 0f)) throw new LevelReader.Mistake(p + ".size", "must be 3 numbers above 0.");
            e.Center = LevelReader.OptVec(v, "center", p + ".center", 3, e.Center);
            e.BoxProjection = LevelReader.OptBool(v, "boxProjection", p + ".boxProjection", false);
            e.BlendDistance = LevelReader.OptNum(v, "blendDistance", p + ".blendDistance", 0f, float.MaxValue, 1f);
            e.Importance = LevelReader.OptInt(v, "importance", p + ".importance", 0, MostImportance, 1);
            e.Intensity = LevelReader.OptNum(v, "intensity", p + ".intensity", 0f, float.MaxValue, 1f);
            e.Resolution = LevelReader.OptInt(v, "resolution", p + ".resolution", 1, int.MaxValue, 128);
            if (Array.IndexOf(Resolutions, e.Resolution) < 0) throw new LevelReader.Mistake(p + ".resolution", "must be 16, 32, 64, 128, 256, 512, or 1024.");
            e.Near = LevelReader.OptNum(v, "near", p + ".near", 0f, float.MaxValue, 0.3f, true);
            e.Far = LevelReader.OptNum(v, "far", p + ".far", 0f, float.MaxValue, 1000f, true);
            if (!(e.Far > e.Near)) throw new LevelReader.Mistake(p + ".far", "must be above near.");
            var bg = v.Get("background");
            if (bg != null && !bg.IsNull) e.Background = LevelReader.Color(bg, p + ".background", 1f);
            return e;
        }

        /// <summary>what the lighting feature read of a package's level, or an empty part for a level without it</summary>
        internal static LightingPart Of(LvlLevel l) => (l != null ? l.Parts.Get<LightingPart>() : null) ?? new LightingPart();

        /// <summary>
        /// the bytes of a probe's picture in the game, mips included: six faces of half floats. It is also what the
        /// render at load costs, so the load time is counted from it
        /// </summary>
        internal static long ProbeBytes(int resolution) => (long)resolution * resolution * 6 * 8 * 4 / 3;

        /// <summary>about how long rendering one probe holds the view black, in milliseconds (6 faces, more for a larger probe)</summary>
        internal static long ProbeMilliseconds(int resolution) => Math.Max(10L, 10L * resolution * resolution / (128 * 128));

        internal override void Budget(LvlLevel l, LevelBudget b)
        {
            var part = Of(l);
            long bytes = ProbeBytes(EnvironmentResolution), ms = ProbeMilliseconds(EnvironmentResolution);
            foreach (var e in part.Reflections)
            {
                bytes += ProbeBytes(e.Resolution);
                ms += ProbeMilliseconds(e.Resolution);
            }
            b.Add(LevelBudget.Kind.Memory, bytes, "reflection probes");
            b.Add(LevelBudget.Kind.LoadTime, ms, "reflection probes");
            if (part.Sky != null && part.SkyBytes > 0) b.Add(LevelBudget.Kind.Memory, part.SkyBytes, "the sky");
            b.Add(LevelBudget.Kind.Memory, part.LightmapBytes, "lightmaps");
            if (part.Probes != null)
            {
                int loads = Math.Max(0, (part.Probes.Count - 604 + 199) / 200);
                b.Add(LevelBudget.Kind.LoadTime, 10L * loads + part.Probes.Count / 100, "light probes");
            }
        }

        /// <summary>the environment probe's size: it stands in for the sky's reflection, blurry by nature</summary>
        internal const int EnvironmentResolution = 128;

        internal override string Digest(LvlLevel l)
        {
            var part = Of(l);
            var sb = new StringBuilder();
            sb.Append("reflections ").Append(part.Reflections.Count.ToString(CultureInfo.InvariantCulture));
            foreach (var e in part.Reflections)
            {
                sb.Append("; ").Append(V(e.Pos)).Append(' ').Append(V(e.Rot)).Append(' ').Append(V(e.Size)).Append(' ').Append(V(e.Center))
                  .Append(' ').Append(e.BoxProjection ? "box" : "nobox").Append(' ').Append(N(e.BlendDistance))
                  .Append(' ').Append(e.Importance.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(N(e.Intensity))
                  .Append(' ').Append(e.Resolution.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(N(e.Near)).Append(' ').Append(N(e.Far))
                  .Append(' ').Append(e.Background != null ? V(e.Background) : "sky");
            }
            if (part.Sky != null)
                sb.Append("; sky ").Append(part.Sky.Cubemap).Append(' ').Append(N(part.Sky.Exposure)).Append(' ').Append(N(part.Sky.Rotation)).Append(' ').Append(V(part.Sky.Tint));
            if (part.AmbientProbe != null) sb.Append("; ambient ").Append(V(part.AmbientProbe));
            if (part.Probes != null) sb.Append("; probes ").Append(part.Probes.File).Append(' ').Append(part.Probes.Count.ToString(CultureInfo.InvariantCulture));
            if (part.Lightmaps.Count > 0)
            {
                sb.Append("; lightmaps ").Append(part.Directional ? "directional" : "nonDirectional");
                foreach (var m in part.Lightmaps) sb.Append(' ').Append(m.Color).Append('+').Append(m.Dir ?? "-");
            }
            return sb.ToString();
        }

        internal override string DigestNode(LvlNode n)
        {
            var lm = n.Parts.Get<LvlNodeLightmap>();
            return lm == null ? null : "lightmap " + lm.Index.ToString(CultureInfo.InvariantCulture) + " " + V(lm.ScaleOffset);
        }

        // the digest's numbers, as the offline test's: rounded to 5 places
        static string N(float f)
        {
            double v = Math.Round((double)f, 5);
            return v == 0 ? "0" : v.ToString("0.#####", CultureInfo.InvariantCulture);
        }

        static string V(float[] a)
        {
            var parts = new string[a.Length];
            for (int i = 0; i < a.Length; i++) parts[i] = N(a[i]);
            return "(" + string.Join(" ", parts) + ")";
        }
    }

    /// <summary>what the lighting feature read of a level</summary>
    internal sealed class LightingPart
    {
        /// <summary>the level's reflection probes, rendered in the game when it loads</summary>
        internal readonly List<LvlReflection> Reflections = new List<LvlReflection>();
        /// <summary>the cubemap sky, or null: the level's sky color</summary>
        internal LvlSky Sky;
        /// <summary>the sky file's size in bytes, when the export knows it (for the budget), else 0</summary>
        internal long SkyBytes { get; set; }
        /// <summary>the ambient light as Unity computed it, 27 numbers, or null: the level's ambient color</summary>
        internal float[] AmbientProbe;
        /// <summary>the bake's lightmaps, and whether they have direction maps</summary>
        internal readonly List<LvlLightmap> Lightmaps = new List<LvlLightmap>();
        internal bool Directional;
        /// <summary>the lightmap files' sizes in bytes, when the reader checks files (for the budget)</summary>
        internal long LightmapBytes;
        /// <summary>the bake's light probes, or null</summary>
        internal LvlProbes Probes;
    }

    /// <summary>a level's light probes: their file and how many</summary>
    internal sealed class LvlProbes
    {
        internal string File;
        internal int Count;
    }

    /// <summary>one lightmap of a level: its color map, full HDR, and its direction map or null</summary>
    internal sealed class LvlLightmap
    {
        internal string Color, Dir;
    }

    /// <summary>a node's place in a lightmap, as Unity's lightmapIndex and lightmapScaleOffset</summary>
    internal sealed class LvlNodeLightmap
    {
        internal int Index;
        internal float[] ScaleOffset;
    }

    /// <summary>a level's cubemap sky</summary>
    internal sealed class LvlSky
    {
        internal string Cubemap;
        internal float Exposure = 1f, Rotation;
        internal float[] Tint = { 0.5f, 0.5f, 0.5f, 1f };
    }

    /// <summary>one reflection probe of a level: where it stands and what it covers, in the level's space</summary>
    internal sealed class LvlReflection
    {
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 }, Size = { 10, 10, 10 }, Center = { 0, 0, 0 };
        internal bool BoxProjection;
        internal float BlendDistance = 1f, Intensity = 1f, Near = 0.3f, Far = 1000f;
        internal int Importance = 1, Resolution = 128;
        /// <summary>null: the probe sees the level's sky. Else the color it clears to, 4 numbers</summary>
        internal float[] Background;
    }
}
