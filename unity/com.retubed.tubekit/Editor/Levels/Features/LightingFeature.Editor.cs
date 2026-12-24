// TubeKit for Unity's part of the level feature "lighting" (the reading part is Editor\Shared\LightingFeature.cs). It adds
// no component and no field: it reads what the maker made with Unity's own tools.
//
// Reflection probes: every Reflection Probe of the level's scene that is exported (on, not under EditorOnly) goes into
// levels.json as where it stands and what it covers. Its picture is not carried, whatever its Type: the game renders it
// from its place when the level loads. The checks: the count the game blends, a resolution that costs a lot of memory,
// a probe of size 0, and notes for a Custom probe's own cubemap and a probe that Unity refreshes every frame.
//
// The sky: with the TubeKit Level's Sky on Skybox, the Lighting window's skybox material is drawn into a cubemap
// (LightingSky) and written as light\<level ID>_sky.f45c, with the sky's horizon color as the level's sky color for a
// TubeKit without it. The checks: a skybox to draw, and a fog color near the horizon's (the game never fogs its sky).
// Lightmaps: the bake of the Lighting window (LightingBake). Each exported renderer Unity lightmapped keeps its place in
// its lightmap, and its mesh goes with its second UVs (a Unity shape too: the game's shapes may not have Unity's second
// UVs). The lightmaps it uses are written full HDR (BC6H), with their direction maps (BC7) in Directional mode. Baked
// lights are in the lightmaps, so they are not lights of the level. The checks: the settings the game's shaders draw
// (Linear color space, the High Quality encoding, Baked Indirect for Mixed lights, no Realtime GI, Light Probe Groups),
// a bake that is out of date or still running, a moving object that is lightmapped, a mesh without second UVs, a Baked
// light with no bake, the sizes and the count, and Non-Directional for a shooting course. Moving objects are read from
// the scene itself (an Animator or an Animation on the object or above it) and what the motion feature says moves.
//
// The ambient light: with Ambient on Environment, Unity's own ambient probe of the scene is written, with its mean
// color as the level's ambient color beside it.
using System.Collections.Generic;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal sealed partial class LightingFeature
    {
        /// <summary>the game blends at most 32 reflection probes in view (repair 574's limit), the environment probe one of them</summary>
        internal const int MostBlendedReflections = 31;

        internal override string InspectorGroup => LevelInspector.SkyAndLight;

        internal override bool Handles(Component c)
        {
            if (c is ReflectionProbe || c is LightProbeGroup) return true;
            // a bake's lights and lightmapped renderers are this feature's to check
            if (c is Light l) return HasBake() && l.lightmapBakeType != LightmapBakeType.Realtime || l.lightmapBakeType == LightmapBakeType.Baked;
            if (c is MeshRenderer r) return HasBake() && r.lightmapIndex >= 0 && r.lightmapIndex < 65534;
            return false;
        }

        /// <summary>
        /// The object, or one above it, that moves in the game, or null: an Animator or an Animation read from the scene,
        /// or what another feature says moves (OtherFeatureSaysMoves)
        /// </summary>
        static Component Moves(GameObject go)
        {
            var c = LightingBake.Mover(go);
            return c != null ? c : OtherFeatureSaysMoves(go);
        }

        /// <summary>
        /// Does another feature say this object moves? THE ONE PLACE to ask the motion feature: its own answer,
        /// MotionFeature.Moves (a clip moves, turns, or scales the object or one above it). Returns what to name as the
        /// mover, its TubeKit Motion or else the object, or null
        /// </summary>
        internal static Component OtherFeatureSaysMoves(GameObject go)
        {
            if (go == null || !MotionFeature.Moves(go)) return null;
            var m = go.GetComponentInParent<TubeKitMotion>(true);
            return m != null ? (Component)m : go.transform;
        }

        /// <summary>
        /// Does another feature say this scene is a shooting course? THE ONE PLACE to ask the course feature: today a
        /// component named TubeKitCourse in the scene. At the merge it calls the course feature's own answer
        /// </summary>
        internal static bool IsCourse(UnityEngine.SceneManagement.Scene scene) => CourseFeature.IsCourseScene(scene);

        /// <summary>true when the active scene has lightmaps from a bake</summary>
        static bool HasBake() => LightmapSettings.lightmaps != null && LightmapSettings.lightmaps.Length > 0;

        // ------------------------------------------------------------------------------------------------ lightmaps

        /// <summary>the largest lightmap the game takes, on a side</summary>
        internal const int LargestLightmap = 4096;
        /// <summary>lightmaps above this many bytes in the game are a warning, above MostLightmapBytes an error</summary>
        internal const long ManyLightmapBytes = 64L * 1024 * 1024, MostLightmapBytes = 256L * 1024 * 1024;

        internal override void ExportNode(LevelExport e, GameObject go, LvlNode n, int index)
        {
            // the node's own mesh: the inspector's checks give a node no mesh ID, so the renderer is read here
            var mr = go.GetComponent<MeshRenderer>();
            var mf = go.GetComponent<MeshFilter>();
            if (mr == null || !mr.enabled || mf == null || mf.sharedMesh == null || !HasBake()) return;
            if (e.Building && n.Mesh == null && n.Primitive == null) return;
            int li = mr.lightmapIndex;
            if (li < 0 || li >= 65534) return;
            if (li >= LightmapSettings.lightmaps.Length)
            {
                var i = e.Error(go.name + " is lightmapped in a lightmap the scene no longer has: the bake is out of date. Bake the lighting again.", mr);
                i.FixLabel = "Bake again";
                i.Fix = LightingBake.Rebake;
                return;
            }
            var mover = Moves(go);
            if (mover != null)
            {
                var i = e.Error(go.name + " moves in the game (it has " + ObjectNames.NicifyVariableName(mover.GetType().Name) + " on " + mover.name + "), and its lightmap would stay where it was baked. Clear Contribute GI on it, so light probes light it, and bake again.", go);
                i.FixLabel = "Clear Contribute GI";
                i.Fix = () => ExportFix.Change("Clear Contribute GI", go, () => GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~StaticEditorFlags.ContributeGI));
                return;
            }
            var mesh = mf.sharedMesh;
            if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord1))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) as ModelImporter;
                var i = e.Error("The mesh " + mesh.name + " of " + go.name + " has no second UVs, which its lightmap needs. Turn on Generate Lightmap UVs in its model's import settings, and bake again.", mr);
                if (importer != null)
                {
                    i.FixLabel = "Generate Lightmap UVs";
                    i.Fix = () => { importer.generateSecondaryUV = true; importer.SaveAndReimport(); LightingBake.Rebake(); };
                }
                return;
            }
            // a Unity shape goes as a mesh: its second UVs are the ones Unity baked
            if (n.Primitive != null && e.Building)
            {
                int id = e.Build.AddMesh(mesh, go);
                if (id < 0) return;
                n.Mesh = id;
                n.Primitive = null;
            }
            var so = mr.lightmapScaleOffset;
            n.Parts.Set(new LvlNodeLightmap { Index = li, ScaleOffset = new[] { so.x, so.y, so.z, so.w } });
        }

        /// <summary>
        /// A terrain's chunks (LevelExport.TerrainChunkNodes) have no renderer of their own in the scene: Unity bakes the
        /// Terrain whole, with one lightmap index and scale and offset, and a chunk's UV1 is the terrain's own lightmap
        /// UV, 0 to 1 over the whole terrain. So each chunk node takes the terrain's place in the lightmaps as it is.
        /// A terrain's trees and a skinned mesh are never lightmapped by Unity: light probes light them, here and in the game
        /// </summary>
        static void ExportTerrainLightmaps(LevelExport e)
        {
            if (!e.Building || !HasBake()) return;
            var told = new HashSet<Terrain>();
            foreach (var kv in e.TerrainChunkNodes)
            {
                var t = kv.Value;
                if (t == null || kv.Key < 0 || kv.Key >= e.Lvl.Nodes.Count) continue;
                int li = t.lightmapIndex;
                if (li < 0 || li >= 65534) continue;
                if (li >= LightmapSettings.lightmaps.Length)
                {
                    if (told.Add(t))
                    {
                        var i = e.Error("The terrain " + t.name + " is lightmapped in a lightmap the scene no longer has: the bake is out of date. Bake the lighting again.", t);
                        i.FixLabel = "Bake again";
                        i.Fix = LightingBake.Rebake;
                    }
                    continue;
                }
                var mover = Moves(t.gameObject);
                if (mover != null)
                {
                    if (told.Add(t))
                    {
                        var go = t.gameObject;
                        var i = e.Error("The terrain " + t.name + " moves in the game (it has " + ObjectNames.NicifyVariableName(mover.GetType().Name) + " on " + mover.name + "), and its lightmap would stay where it was baked. Clear Contribute GI on it, so light probes light it, and bake again.", t);
                        i.FixLabel = "Clear Contribute GI";
                        i.Fix = () => ExportFix.Change("Clear Contribute GI", go, () => GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~StaticEditorFlags.ContributeGI));
                    }
                    continue;
                }
                var so = t.lightmapScaleOffset;
                e.Lvl.Nodes[kv.Key].Parts.Set(new LvlNodeLightmap { Index = li, ScaleOffset = new[] { so.x, so.y, so.z, so.w } });
            }
        }

        static void ExportLightmaps(LevelExport e, LightingPart part)
        {
            CheckBakedLights(e);
            CheckSettings(e);
            // the lightmaps the exported renderers use, in Unity's order, numbered from 0
            var used = new SortedDictionary<int, int>();
            foreach (var n in e.Lvl.Nodes)
            {
                var lm = n.Parts.Get<LvlNodeLightmap>();
                if (lm != null && !used.ContainsKey(lm.Index)) used[lm.Index] = 0;
            }
            if (used.Count == 0) return;
            var maps = LightmapSettings.lightmaps;
            bool directional = LightmapSettings.lightmapsMode == LightmapsMode.CombinedDirectional;
            if (directional && IsCourse(e.Scene))
            {
                var i = e.Error("A shooting course is built beside the Dynamic Shooting scene's own lightmap, which has no direction map, so its lightmaps must be Non-Directional. Set Directional Mode to Non-Directional in the Lighting window, and bake again.", e.Level);
                var ls = LightingBake.Settings();
                if (ls != null)
                {
                    i.FixLabel = "Use Non-Directional and bake";
                    i.Fix = () => { Undo.RecordObject(ls, "Use Non-Directional"); ls.directionalityMode = LightmapsMode.NonDirectional; LightingBake.Rebake(); };
                }
                return;
            }
            if (used.Count > MostLightmaps)
            {
                e.Error("The level uses " + used.Count + " lightmaps, and a level has at most " + MostLightmaps + ". Raise Max Lightmap Size, or lower Lightmap Resolution, in the Lighting window, and bake again.", e.Level);
                return;
            }
            long bytes = 0;
            var keys = new List<int>(used.Keys);
            for (int k = 0; k < keys.Count; k++)
            {
                used[keys[k]] = k;
                var color = maps[keys[k]].lightmapColor;
                if (color == null) { e.Error("Lightmap " + keys[k] + " of the bake has no color map. Bake the lighting again.", e.Level); return; }
                if (color.width > LargestLightmap || color.height > LargestLightmap)
                {
                    e.Error("Lightmap " + keys[k] + " is " + color.width + " x " + color.height + ". The game takes lightmaps up to " + LargestLightmap + " on a side. Set Max Lightmap Size to " + LargestLightmap + " or less in the Lighting window, and bake again.", color);
                    return;
                }
                if (!LightingBake.FullHdr(color))
                {
                    var i = e.Error("The lightmaps are not full HDR (" + color.format + "), and the game reads them so. Set Lightmap Encoding to High Quality in Project Settings, Player, for Windows, and bake again.", color);
                    i.FixLabel = "Use High Quality and bake";
                    i.Fix = () => { if (LightingBake.SetHighQualityEncoding()) LightingBake.Rebake(); else SettingsService.OpenProjectSettings("Project/Player"); };
                    return;
                }
                if (maps[keys[k]].shadowMask != null)
                {
                    e.Error("The bake has shadowmask textures, which the game's shaders do not draw. Set Lighting Mode to Baked Indirect in the Lighting window, and bake again.", e.Level);
                    return;
                }
                bytes += LightingBake.ColorBytes(color.width, color.height) * (directional ? 2 : 1);
            }
            if (bytes > MostLightmapBytes)
            {
                e.Error("The lightmaps take " + Mb(bytes) + " in the game, above " + Mb(MostLightmapBytes) + ". Lower Lightmap Resolution in the Lighting window, and bake again.", e.Level);
                return;
            }
            if (bytes > ManyLightmapBytes)
                e.Warning("The lightmaps take " + Mb(bytes) + " in the game, and the level loads slowly. Lower Lightmap Resolution in the Lighting window, and bake again, unless the level needs them so sharp.", e.Level);
            foreach (var n in e.Lvl.Nodes)
            {
                var lm = n.Parts.Get<LvlNodeLightmap>();
                if (lm != null) lm.Index = used[lm.Index];
            }
            part.Directional = directional;
            string id = e.Lvl.Id.Length > 0 ? e.Lvl.Id : "level";
            for (int k = 0; k < keys.Count; k++)
            {
                var m = new LvlLightmap { Color = "light/" + id + "_lightmap" + k + ".f45t" };
                if (directional) m.Dir = "light/" + id + "_direction" + k + ".f45t";
                part.Lightmaps.Add(m);
                if (!e.Building) continue;
                var data = maps[keys[k]];
                var file = LightingBake.ColorFile(data.lightmapColor, out string why);
                if (file == null) { e.Error("Lightmap " + keys[k] + " could not be written: " + why + ".", data.lightmapColor); return; }
                e.Build.AddFile(m.Color, file);
                if (!directional) continue;
                if (data.lightmapDir == null) { e.Error("Lightmap " + keys[k] + " has no direction map, and the bake is Directional. Bake the lighting again.", e.Level); return; }
                file = LightingBake.DirectionFile(data.lightmapDir, out why);
                if (file == null) { e.Error("The direction map of lightmap " + keys[k] + " could not be written: " + why + ".", data.lightmapDir); return; }
                e.Build.AddFile(m.Dir, file);
            }
        }

        /// <summary>a Baked light with no bake shows nothing in the game</summary>
        static void CheckBakedLights(LevelExport e)
        {
            if (HasBake()) return;
            foreach (var l in e.Find<Light>())
            {
                if (!l.enabled || l.lightmapBakeType != LightmapBakeType.Baked) continue;
                var i = e.Warning("The light on " + l.name + " is Baked, and the scene has no bake yet, so the game shows nothing of it. Bake the lighting in the Lighting window (Generate Lighting), or set the light to Realtime.", l);
                i.FixLabel = "Set to Realtime";
                i.Fix = () => ExportFix.Change("Set light to Realtime", l, () => l.lightmapBakeType = LightmapBakeType.Realtime);
                return;
            }
        }

        /// <summary>the project's and the scene's settings a bake must have for the game</summary>
        static void CheckSettings(LevelExport e)
        {
            bool mixed = false;
            foreach (var l in e.Find<Light>()) if (l.enabled && l.lightmapBakeType == LightmapBakeType.Mixed) mixed = true;
            if (!HasBake() && !mixed) return;
            if (Lightmapping.isRunning)
                e.Error("The lighting is still baking. Wait until the bake is done, then build again.", e.Level);
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                var i = e.Error("The project's Color Space is Gamma, and the game draws in Linear, so the bake would look wrong. Set Color Space to Linear in Project Settings, Player, and bake again.", e.Level);
                i.FixLabel = "Use Linear and bake";
                i.Fix = () => { PlayerSettings.colorSpace = ColorSpace.Linear; LightingBake.Rebake(); };
            }
            var ls = LightingBake.Settings();
            if (ls != null && mixed && ls.mixedBakeMode != MixedLightingMode.IndirectOnly)
            {
                var i = e.Error("Lighting Mode is " + ObjectNames.NicifyVariableName(ls.mixedBakeMode.ToString()) + ", and the game's shaders draw only Baked Indirect. Set Lighting Mode to Baked Indirect in the Lighting window, and bake again.", ls);
                i.FixLabel = "Use Baked Indirect and bake";
                i.Fix = () => { Undo.RecordObject(ls, "Use Baked Indirect"); ls.mixedBakeMode = MixedLightingMode.IndirectOnly; LightingBake.Rebake(); };
            }
            if (ls != null && ls.realtimeGI)
            {
                var i = e.Error("Realtime Global Illumination is on, and the game has no realtime GI. Turn it off in the Lighting window, and bake again.", ls);
                i.FixLabel = "Turn it off and bake";
                i.Fix = () => { Undo.RecordObject(ls, "Turn off Realtime GI"); ls.realtimeGI = false; LightingBake.Rebake(); };
            }
            string system = LightingBake.ProbeSystem(out _, out _);
            if (system != null && system.IndexOf("Volume", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var i = e.Error("The project's URP asset uses Adaptive Probe Volumes, and the game uses Light Probe Groups. Set Light Probe System to Light Probe Groups in the URP asset, and bake again.", e.Level);
                i.FixLabel = "Use Light Probe Groups";
                i.Fix = () => { if (LightingBake.UseLightProbeGroups()) LightingBake.Rebake(); };
            }
        }

        internal override string Since => "1.2.0";

        internal override string OlderTubeKit(LvlLevel l)
        {
            var part = Of(l);
            if (part.Lightmaps.Count > 0) return null;
            if (part.Probes != null) return "lights moving things with its ambient light in place of its light probes";
            if (part.Sky != null) return "shows one sky color in place of its skybox";
            if (part.AmbientProbe != null) return "lights it with one ambient color in place of its Environment Lighting";
            return part.Reflections.Count > 0 ? "shows its shiny surfaces without the level's reflection probes" : null;
        }

        internal override void Export(LevelExport e)
        {
            var part = new LightingPart();
            e.Lvl.Parts.Set(part);
            ExportReflections(e, part);
            ExportSky(e, part);
            ExportAmbient(e, part);
            ExportTerrainLightmaps(e);
            ExportLightmaps(e, part);
            ExportProbes(e, part);
        }

        // ------------------------------------------------------------------------------------------------ light probes

        /// <summary>a course adds its probes beside its scene's own, so only the probe scene's loads are its: 20 of 200</summary>
        internal const int MostCourseProbes = 4000;

        /// <summary>
        /// the most a baked probe stands from its placed probe on each axis: Unity 6000.3 bakes each probe's position cut
        /// to whole centimeters, per axis, toward zero (8.9 becomes 8.89, as the float 8.9 is 8.8999996), so up to a
        /// centimeter, and a little for the float
        /// </summary>
        internal const float BakedProbeSlack = 0.0101f;

        /// <summary>
        /// How many placed probes (world space) are not in the bake, and how many baked ones no placed probe matches
        /// (Unity's own additions, such as a probe for each tree of a terrain).
        ///
        /// The fact this rests on, measured on a real bake (Unity 6000.3.3f1, the showcase yard, 661 placed probes): Unity
        /// cuts each baked probe's position to whole centimeters, per axis, toward zero, in floats ((int)(x * 100f) * 0.01f
        /// gives every measured case to the last bit). 277 probes stood on whole
        /// centimeters and kept their place, the rest moved up to 10.0002 mm on one axis. So two probes closer than a
        /// centimeter become one baked probe (Unity's "merging"), and a placed probe and its baked copy may stand up to a
        /// centimeter apart on each axis with the bake current.
        ///
        /// So a placed probe is in the bake when a baked probe stands within BakedProbeSlack of it on every axis. The
        /// window is per axis, as the cut is, and not the exact cut: another Unity version may round the other way, and
        /// a window holds either way. What the check cannot catch: a probe moved after the bake by less than about a
        /// centimeter on each axis (without crossing a centimeter line in a way that takes it past the window). Such a
        /// move changes no light a player could see. A probe moved more, a group moved, or one added after the bake is
        /// caught. firstMissing and nearest name the first missing probe and its straight distance to the nearest baked
        /// probe. The search is plain, every placed probe against every baked one (at most 4604 x 4604, a fraction of a
        /// second). The level gets the baked positions, not the placed ones.
        /// </summary>
        internal static int MissingProbes(IList<Vector3> placed, IList<Vector3> baked, out Vector3 firstMissing, out float nearest, out int added)
        {
            var matched = new bool[baked.Count];
            int missing = 0;
            firstMissing = Vector3.zero;
            nearest = 0f;
            foreach (var p in placed)
            {
                int best = -1, inside = -1;
                float bestD = float.MaxValue, insideD = float.MaxValue;
                for (int i = 0; i < baked.Count; i++)
                {
                    var b = baked[i];
                    float d = (b - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                    if (d < insideD && Mathf.Abs(b.x - p.x) <= BakedProbeSlack && Mathf.Abs(b.y - p.y) <= BakedProbeSlack && Mathf.Abs(b.z - p.z) <= BakedProbeSlack)
                    {
                        insideD = d;
                        inside = i;
                    }
                }
                if (inside >= 0) matched[inside] = true;
                else
                {
                    if (missing == 0)
                    {
                        firstMissing = p;
                        nearest = best >= 0 ? Mathf.Sqrt(bestD) : float.PositiveInfinity;
                    }
                    missing++;
                }
            }
            added = 0;
            foreach (bool m in matched) if (!m) added++;
            return missing;
        }

        static void ExportProbes(LevelExport e, LightingPart part)
        {
            var groups = new List<LightProbeGroup>();
            var placed = new List<Vector3>();
            foreach (var g in e.Find<LightProbeGroup>())
            {
                if (!g.enabled) continue;
                groups.Add(g);
                foreach (var p in g.probePositions) placed.Add(g.transform.TransformPoint(p));
            }
            if (groups.Count == 0 || placed.Count == 0) return;
            var lp = LightmapSettings.lightProbes;
            if (lp == null || lp.count == 0)
            {
                var i = e.Warning("The Light Probe Group on " + groups[0].name + " has no bake yet, so moving things in the game take the ambient light. Bake the lighting in the Lighting window (Generate Lighting).", groups[0]);
                i.FixLabel = "Bake";
                i.Fix = LightingBake.Rebake;
                return;
            }
            var positions = lp.positions;
            var light = lp.bakedProbes;
            // the bake is current when every placed probe is one of the baked ones. Counts prove nothing: Unity bakes a
            // probe more for each tree of a terrain that bakes light probes for trees, and merges probes at one place
            int added = 0;
            Vector3 where = Vector3.zero;
            float off = 0f;
            int missing = light == null || light.Length != positions.Length ? placed.Count : MissingProbes(placed, positions, out where, out off, out added);
            if (missing > 0)
            {
                var i = e.Error("The bake's light probes do not match the level's Light Probe Groups: " + missing + " placed probe(s) are not in the bake, such as the one at "
                                + ExportText.Vec(where) + ", " + Meters(off) + " from the nearest baked probe. The bake is out of date. Bake the lighting again.", groups[0]);
                i.FixLabel = "Bake again";
                i.Fix = LightingBake.Rebake;
                return;
            }
            bool course = IsCourse(e.Scene);
            int most = course ? MostCourseProbes : MostProbes;
            if (positions.Length > most)
            {
                e.Error("The level has " + positions.Length + " light probes" + (added > 0 ? " (" + added + " of them Unity baked beside the Light Probe Groups, such as one for each tree of a terrain)" : "")
                        + ", and " + (course ? "a course" : "a level") + " has at most " + most + ". Place them farther apart, where the light changes"
                        + (added > 0 ? ", or turn off Bake Light Probes For Trees on the terrain" : "") + ".", groups[0]);
                return;
            }
            part.Probes = new LvlProbes { File = "light/" + (e.Lvl.Id.Length > 0 ? e.Lvl.Id : "level") + "_probes.bin", Count = positions.Length };
            if (!e.Building) return;
            var b = new byte[ProbesFileBytes(positions.Length)];
            b[0] = (byte)'T'; b[1] = (byte)'K'; b[2] = (byte)'L'; b[3] = (byte)'P';
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(1), 0, b, 4, 4);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(positions.Length), 0, b, 8, 4);
            for (int k = 0; k < positions.Length; k++)
            {
                int o = ProbeHeaderBytes + k * ProbeBytesEach;
                var nums = new float[30];
                nums[0] = positions[k].x; nums[1] = positions[k].y; nums[2] = positions[k].z;
                var sh = LightingSky.Numbers(light[k]);
                System.Array.Copy(sh, 0, nums, 3, 27);
                System.Buffer.BlockCopy(nums, 0, b, o, 120);
            }
            e.Build.AddFile(part.Probes.File, b);
        }

        // ------------------------------------------------------------------------------------------------ the sky

        /// <summary>the size of a face when only the checks run: enough to know the horizon's color</summary>
        internal const int CheckSkySize = 16;
        /// <summary>how far the fog's color may be from the horizon's, per channel of 0 to 1 (sRGB), before the check warns</summary>
        internal const float FogFromHorizon = 0.15f;

        static void ExportSky(LevelExport e, LightingPart part)
        {
            var level = e.Level;
            if (level.sky != LevelSky.Skybox) return;
            var skybox = RenderSettings.skybox;
            if (skybox == null)
            {
                var i = e.Error("Sky is Skybox, but the Lighting window's Environment has no Skybox Material. Set one there, or set Sky to Color.", level);
                i.FixLabel = "Use Color";
                i.Fix = () => ExportFix.Change("Set Sky to Color", level, () => level.sky = LevelSky.Color);
                return;
            }
            int size = e.Building ? (int)level.skySize : CheckSkySize;
            if (size != 512 && size != 1024) size = 512;
            if (!e.Building) size = CheckSkySize;
            var faces = LightingSky.Faces(skybox, size, out string why);
            if (faces == null)
            {
                e.Error("The skybox " + skybox.name + " could not be drawn into the sky's cubemap: " + why + ". Set another Skybox Material, or set Sky to Color.", skybox);
                return;
            }
            var horizon = LightingSky.Horizon(faces, size).gamma;
            var sky = new[] { Mathf.Clamp01(horizon.r), Mathf.Clamp01(horizon.g), Mathf.Clamp01(horizon.b), 1f };
            e.Lvl.Sky = sky;
            if (level.fog == LevelFog.Fog)
            {
                var f = level.fogColor;
                float d = Mathf.Max(Mathf.Abs(f.r - sky[0]), Mathf.Abs(f.g - sky[1]), Mathf.Abs(f.b - sky[2]));
                if (d > FogFromHorizon)
                {
                    var i = e.Warning("The fog's color is far from the sky's at the horizon. The game never draws fog over the sky, so far things fade into a color the sky does not have. Use a fog color near the horizon's.", level);
                    var c = new Color(sky[0], sky[1], sky[2], 1f);
                    i.FixLabel = "Use the horizon's color";
                    i.Fix = () => ExportFix.Change("Set fog color", level, () => level.fogColor = c);
                }
            }
            part.Sky = new LvlSky { Cubemap = "light/" + (e.Lvl.Id.Length > 0 ? e.Lvl.Id : "level") + "_sky.f45c" };
            if (!e.Building) return;
            var file = LightingSky.CubemapFile(faces, size, out why);
            if (file == null)
            {
                e.Error("The sky's cubemap could not be written: " + why + ".", skybox);
                part.Sky = null;
                return;
            }
            e.Build.AddFile(part.Sky.Cubemap, file);
            part.SkyBytes = file.LongLength;
        }

        static void ExportAmbient(LevelExport e, LightingPart part)
        {
            var level = e.Level;
            if (level.ambient != LevelAmbient.Environment) return;
            try { if (e.Building) DynamicGI.UpdateEnvironment(); } catch (System.Exception) { }
            var sh = RenderSettings.ambientProbe;
            var mean = LightingSky.Mean(sh);
            if (Mathf.Max(mean.r, mean.g, mean.b) < 0.005f)
            {
                var i = e.Warning("Ambient is Environment, and the Lighting window's Environment Lighting is black, so the level has no ambient light. Set its Source and Intensity Multiplier, or set Ambient to Color.", level);
                i.FixLabel = "Use Color";
                i.Fix = () => ExportFix.Change("Set Ambient to Color", level, () => level.ambient = LevelAmbient.Color);
            }
            part.AmbientProbe = LightingSky.Numbers(sh);
            var g = mean.gamma;
            e.Lvl.Ambient = new[] { Mathf.Clamp01(g.r), Mathf.Clamp01(g.g), Mathf.Clamp01(g.b), 1f };
            e.Lvl.AmbientIntensity = 1f;
        }

        // ------------------------------------------------------------------------------------------------ reflections

        static void ExportReflections(LevelExport e, LightingPart part)
        {
            var all = e.Find<ReflectionProbe>();
            var on = new List<ReflectionProbe>();
            foreach (var rp in all)
            {
                if (rp.enabled) on.Add(rp);
                else e.Note("The Reflection Probe on " + rp.name + " is off, so it is left out.", rp);
            }
            if (on.Count > MostReflections)
                e.Error("The level has " + on.Count + " Reflection Probes, and a level has at most " + MostReflections + ". Remove " + (on.Count - MostReflections) + ".", on[MostReflections]);
            else if (on.Count > MostBlendedReflections)
                e.Warning("The level has " + on.Count + " Reflection Probes. The game blends at most " + (MostBlendedReflections + 1) + " in view, and the level's environment probe is one of them. Where more are in view, some reflect nothing. Use fewer, larger probes.", on[MostBlendedReflections]);
            bool customNoted = false, everyFrameNoted = false;
            foreach (var rp in on)
            {
                if (part.Reflections.Count == MostReflections) break;
                var r = Reflection(e, rp);
                if (r == null) continue;
                part.Reflections.Add(r);
                if (rp.mode == ReflectionProbeMode.Custom && rp.customBakedTexture != null && !customNoted)
                {
                    customNoted = true;
                    e.Note("The Reflection Probe on " + rp.name + " is Custom. Its own cubemap is not used: the game renders the probe from its place when the level loads.", rp);
                }
                if (rp.mode == ReflectionProbeMode.Realtime && rp.refreshMode == ReflectionProbeRefreshMode.EveryFrame && !everyFrameNoted)
                {
                    everyFrameNoted = true;
                    e.Note("The Reflection Probe on " + rp.name + " refreshes every frame in Unity. The game renders it once, when the level loads, so moving things do not show in it.", rp);
                }
            }
        }

        static LvlReflection Reflection(LevelExport e, ReflectionProbe rp)
        {
            var t = rp.transform;
            var size = new Vector3(Mathf.Abs(rp.size.x), Mathf.Abs(rp.size.y), Mathf.Abs(rp.size.z));
            if (!(size.x > 0f && size.y > 0f && size.z > 0f))
            {
                var i = e.Error("The Reflection Probe on " + rp.name + " has a size of 0 on an axis, so it covers nothing. Give its Box Size a size above 0 on every axis.", rp);
                i.FixLabel = "Set Box Size to 10 m";
                i.Fix = () => ExportFix.Change("Set Box Size", rp, () => rp.size = new Vector3(10f, 10f, 10f));
                return null;
            }
            int res = rp.resolution;
            if (System.Array.IndexOf(Resolutions, res) < 0)
            {
                var i = e.Error("The Reflection Probe on " + rp.name + " has a resolution of " + res + ", which takes " + Mb(ProbeBytes(res)) + " in the game. Use 512 or less.", rp);
                i.FixLabel = "Set Resolution to 512";
                i.Fix = () => ExportFix.Change("Set Resolution", rp, () => rp.resolution = 512);
                return null;
            }
            if (res > 512)
            {
                var i = e.Warning("The Reflection Probe on " + rp.name + " has a resolution of " + res + ", which takes " + Mb(ProbeBytes(res)) + " in the game and slows the level's loading. 256 or 512 is sharp enough for most surfaces.", rp);
                i.FixLabel = "Set Resolution to 512";
                i.Fix = () => ExportFix.Change("Set Resolution", rp, () => rp.resolution = 512);
            }
            if (rp.importance < 0 || rp.importance > MostImportance)
            {
                var i = e.Error("The Reflection Probe on " + rp.name + " has an importance of " + rp.importance + ". Use 0 to " + MostImportance + ".", rp);
                i.FixLabel = "Set Importance to 1";
                i.Fix = () => ExportFix.Change("Set Importance", rp, () => rp.importance = 1);
                return null;
            }
            float near = rp.nearClipPlane, far = rp.farClipPlane;
            if (!(near > 0f) || !(far > near))
            {
                var i = e.Error("The Reflection Probe on " + rp.name + " needs a Near Clip above 0 and a Far Clip above it.", rp);
                i.FixLabel = "Use 0.3 and 1000";
                i.Fix = () => ExportFix.Change("Set clip planes", rp, () => { rp.nearClipPlane = 0.3f; rp.farClipPlane = 1000f; });
                return null;
            }
            var r = new LvlReflection
            {
                Pos = V3(t.position),
                Rot = Rot(t.rotation),
                Size = V3(size),
                Center = V3(rp.center),
                BoxProjection = rp.boxProjection,
                BlendDistance = Mathf.Max(0f, rp.blendDistance),
                Importance = rp.importance,
                Intensity = Mathf.Max(0f, rp.intensity),
                Resolution = res,
                Near = near,
                Far = far,
            };
            if (rp.clearFlags == ReflectionProbeClearFlags.SolidColor)
            {
                var c = rp.backgroundColor;
                r.Background = new[] { Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f };
            }
            return r;
        }

        /// <summary>a distance for a message: millimeters below a meter, so a tiny one reads as tiny</summary>
        static string Meters(float d) => float.IsInfinity(d) ? "with no baked probe"
            : d < 1f ? (d * 1000f).ToString(d < 0.01f ? "0.###" : "0", System.Globalization.CultureInfo.InvariantCulture) + " mm"
            : d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " m";

        static string Mb(long bytes) => (bytes / (1024.0 * 1024.0)).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " MB";

        // ------------------------------------------------------------------------------------------------ levels.json

        internal override void Write(JsonOut.Obj o, LvlLevel l)
        {
            var part = Of(l);
            var lighting = new JsonOut.Obj();
            bool any = false;
            if (part.Reflections.Count > 0)
            {
                var arr = new JsonOut.Arr();
                foreach (var r in part.Reflections) arr.Add(WriteReflection(r));
                lighting.Add("reflections", arr);
                any = true;
            }
            if (part.Sky != null)
            {
                var sky = new JsonOut.Obj();
                sky.Add("cubemap", JsonOut.Text(part.Sky.Cubemap));
                if (part.Sky.Exposure != 1f) sky.Add("exposure", JsonOut.Num(part.Sky.Exposure));
                if (part.Sky.Rotation != 0f) sky.Add("rotation", JsonOut.Num(part.Sky.Rotation));
                if (!Same(part.Sky.Tint, 0.5f, 0.5f, 0.5f, 1f)) sky.Add("tint", Vec(new[] { part.Sky.Tint[0], part.Sky.Tint[1], part.Sky.Tint[2] }));
                lighting.Add("sky", sky);
                any = true;
            }
            if (part.Lightmaps.Count > 0)
            {
                var lm = new JsonOut.Obj();
                if (part.Directional) lm.Add("mode", JsonOut.Text("directional"));
                var arr = new JsonOut.Arr();
                foreach (var m in part.Lightmaps)
                {
                    var mo = new JsonOut.Obj();
                    mo.Add("color", JsonOut.Text(m.Color));
                    if (m.Dir != null) mo.Add("dir", JsonOut.Text(m.Dir));
                    arr.Add(mo);
                }
                lm.Add("maps", arr);
                lighting.Add("lightmaps", lm);
                any = true;
            }
            if (part.Probes != null)
            {
                var pr = new JsonOut.Obj();
                pr.Add("file", JsonOut.Text(part.Probes.File));
                pr.Add("count", JsonOut.Int(part.Probes.Count));
                lighting.Add("probes", pr);
                any = true;
            }
            if (part.AmbientProbe != null)
            {
                var amb = new JsonOut.Obj();
                amb.Add("probe", Vec(part.AmbientProbe));
                lighting.Add("ambient", amb);
                any = true;
            }
            if (any) o.Add("lighting", lighting);
        }

        internal override void WriteNode(JsonOut.Obj o, LvlNode n)
        {
            var lm = n.Parts.Get<LvlNodeLightmap>();
            if (lm == null) return;
            var v = new JsonOut.Obj();
            v.Add("index", JsonOut.Int(lm.Index));
            v.Add("scaleOffset", Vec(lm.ScaleOffset));
            o.Add("lightmap", v);
        }

        static JsonOut.Node WriteReflection(LvlReflection r)
        {
            var o = new JsonOut.Obj();
            o.Add("pos", Vec(r.Pos));
            if (!Same(r.Rot, 0, 0, 0, 1)) o.Add("rot", Vec(r.Rot));
            o.Add("size", Vec(r.Size));
            if (!Same(r.Center, 0, 0, 0)) o.Add("center", Vec(r.Center));
            if (r.BoxProjection) o.Add("boxProjection", JsonOut.Bool(true));
            if (r.BlendDistance != 1f) o.Add("blendDistance", JsonOut.Num(r.BlendDistance));
            if (r.Importance != 1) o.Add("importance", JsonOut.Int(r.Importance));
            if (r.Intensity != 1f) o.Add("intensity", JsonOut.Num(r.Intensity));
            if (r.Resolution != 128) o.Add("resolution", JsonOut.Int(r.Resolution));
            if (r.Near != 0.3f) o.Add("near", JsonOut.Num(r.Near));
            if (r.Far != 1000f) o.Add("far", JsonOut.Num(r.Far));
            if (r.Background != null) o.Add("background", Vec(new[] { r.Background[0], r.Background[1], r.Background[2] }));
            return o;
        }

        // ------------------------------------------------------------------------------------------------ helpers

        static float[] V3(Vector3 v) => new[] { v.x, v.y, v.z };

        static float[] Rot(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (m < 1e-6f) return new float[] { 0, 0, 0, 1 };
            return new[] { q.x / m, q.y / m, q.z / m, q.w / m };
        }

        static bool Same(float[] a, params float[] b)
        {
            if (a == null || a.Length != b.Length) return false;
            for (int k = 0; k < a.Length; k++) if (a[k] != b[k]) return false;
            return true;
        }

        static JsonOut.Node Vec(float[] a)
        {
            var r = new JsonOut.Arr();
            foreach (var f in a) r.Add(JsonOut.Num(f));
            return r;
        }
    }
}
