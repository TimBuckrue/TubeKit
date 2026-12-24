// Level scenes to levels.json beside items.json, in the same item package and by the same rules as items: their meshes
// and materials go into items.json (shared with the items), their pictures into levels\, and their nodes, start, VendO
// place, sky, light, fog, and sound into levels.json (docs\LEVEL_PACKAGE.md). TubeKit's own LevelReader then reads what
// was written, with the sizes of the files held in memory, so the export says what the game would.
//
// The file is level file format 2. minReader is the oldest format that shows every level correctly: 1, or more when a
// level feature needs it (LevelFeature.MinReader). Each level feature writes its own fields (LevelFeature.Editor.cs).
using System;
using System.Collections.Generic;
using System.Text;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.Editor
{
    internal static class LevelExporter
    {
        /// <summary>The oldest TubeKit that reads levels.json (ModLevels.AddPackage).</summary>
        internal const string LevelsVersion = "1.0.0";

        /// <summary>
        /// The editor's own checks of a level, fast enough for an inspector. The level's scene must be open. Writes
        /// nothing.
        /// </summary>
        internal static IssueList Validate(TubeKitLevel level)
        {
            if (level == null)
            {
                var none = new IssueList();
                none.Error("No level is selected. Select the GameObject with the TubeKit Level.");
                return none;
            }
            return ExportCache.Get(level.gameObject, () =>
            {
                var issues = new IssueList();
                try { new LevelPass(level.gameObject.scene, issues, null, null).Run(); }
                catch (Exception e)
                {
                    issues.Error("The check stopped on an unexpected problem: " + e.Message.TrimEnd('.') + ". See the Console for details.", level);
                    Debug.LogException(e);
                }
                return issues;
            });
        }

        /// <summary>the scene asset's path, or null when the object is not a scene asset</summary>
        internal static string ScenePath(UnityEngine.Object o)
        {
            if (!(o is SceneAsset)) return null;
            string p = AssetDatabase.GetAssetPath(o);
            return string.IsNullOrEmpty(p) ? null : p;
        }

        /// <summary>
        /// Walks each level scene into the package being built: its meshes and materials into build.Doc, its picture
        /// into build's files. A scene that is not open is opened beside the others for the walk and closed again. Run
        /// it before build.Check, then Finish.
        /// </summary>
        internal static List<LevelPass> Add(PackageBuild build, ExportShared shared, IList<UnityEngine.Object> scenes, IssueList issues)
        {
            var passes = new List<LevelPass>();
            if (scenes == null) return passes;
            var ids = new Dictionary<string, string>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var o in scenes)
            {
                string path = ScenePath(o);
                if (path == null)
                {
                    issues.Error(o == null ? "A level in the list is missing. Choose its scene, or remove the empty line." : o.name + " is not a scene. The levels list takes scenes.", o);
                    continue;
                }
                if (!seen.Add(path))
                {
                    issues.Warning(o.name + " is in the levels list more than once, so it is exported once. Remove the other lines.", o);
                    continue;
                }
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = false;
                try
                {
                    if (!scene.IsValid() || !scene.isLoaded)
                    {
                        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                        opened = true;
                    }
                    else if (scene.isDirty)
                    {
                        var i = issues.Warning("The scene " + scene.name + " has changes that are not saved. The export takes them as they are. Save the scene to keep them.", o, null);
                        var s = scene;
                        i.FixLabel = "Save the scene";
                        i.Fix = () => { EditorSceneManager.SaveScene(s); ExportCache.Bump(); };
                    }
                    var pass = new LevelPass(scene, issues, build, shared);
                    try { pass.Run(); }
                    catch (Exception e)
                    {
                        issues.Error("The export of the level " + scene.name + " stopped on an unexpected problem: " + e.Message.TrimEnd('.') + ". See the Console for details.", o);
                        Debug.LogException(e);
                        continue;
                    }
                    if (pass.Lvl == null) continue;
                    if (pass.Lvl.Id.Length > 0)
                    {
                        if (ids.TryGetValue(pass.Lvl.Id, out var other))
                            issues.Error("The levels " + other + " and " + scene.name + " both use the ID " + pass.Lvl.Id + ". Give each its own ID.", pass.Level, pass.Id);
                        else ids[pass.Lvl.Id] = scene.name;
                    }
                    pass.Lvl.Index = passes.Count;
                    passes.Add(pass);
                }
                finally
                {
                    if (opened && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
                }
            }
            return passes;
        }

        /// <summary>
        /// Writes levels.json into the build and reads it back with TubeKit's LevelReader, beside the items.json the
        /// item reader read (checkedItems). The reader's error, left-out levels, and warnings become issues, each on the
        /// object it names. Returns what the reader read, or null when there is nothing to write.
        /// </summary>
        internal static LvlDoc Finish(PackageBuild build, PkgDoc checkedItems, List<LevelPass> passes, IssueList issues)
        {
            if (passes == null || passes.Count == 0) return null;
            var levels = new List<LvlLevel>();
            foreach (var p in passes) levels.Add(p.Lvl);
            string json = ToJson(levels, ItemExporter.Producer);
            build.AddFile(LevelReader.FileName, new UTF8Encoding(false).GetBytes(json));
            var bin = build.MeshesBin;
            var seen = LevelReader.Read(json, checkedItems, rel =>
            {
                if (string.Equals(rel, PackageReader.MeshFile, StringComparison.OrdinalIgnoreCase)) return build.Doc.Meshes.Count > 0 ? bin.LongLength : -1;
                return build.Files.TryGetValue(rel, out var b) ? b.LongLength : -1;
            });
            if (seen.Error != null)
            {
                // a broken items.json is said once already, by the item reader's check
                if (seen.ErrorPath != "items")
                    issues.Error("The game cannot read the levels. " + seen.Error, passes[0].Level).Path = "levels." + seen.ErrorPath;
                return seen;
            }
            foreach (var kv in seen.Skipped)
            {
                var pass = passes.Find(p => p.Lvl.Id == kv.Key) ?? PassAt(passes, kv.Key);
                if (pass != null && pass.Errors > 0) continue;
                string path = PathOf(kv.Value);
                issues.Error("The game leaves this level out. " + kv.Value, pass != null ? pass.Resolve(path) : null, pass != null ? pass.Id : kv.Key).Path = "levels." + (path ?? "");
            }
            foreach (var w in seen.Warnings)
            {
                var pass = passes.Find(p => w.StartsWith(p.Lvl.Id + ": ", StringComparison.Ordinal));
                string rest = pass != null ? w.Substring(pass.Lvl.Id.Length + 2) : w;
                issues.Warning("The game's check: " + rest, pass != null ? pass.Resolve(PathOf(rest)) : null, pass?.Id);
            }
            return seen;
        }

        /// <summary>
        /// The profile's TubeKit Version against what the levels use: one warning, with the fix, for the first level
        /// feature an older TubeKit would leave out in a way a player sees (LevelFeature.Since and OlderTubeKit), and one
        /// when the file needs a newer reader than that TubeKit has.
        /// </summary>
        internal static void FeatureVersions(List<LevelPass> passes, TubeKitModProfile profile, IssueList issues)
        {
            if (passes == null || passes.Count == 0 || profile == null) return;
            var levels = new List<LvlLevel>();
            foreach (var p in passes) if (p.Lvl != null) levels.Add(p.Lvl);
            foreach (var f in LevelFeatureList.All)
            {
                if (f.Since == null || !ItemExporter.OlderThan(profile.tubeKitVersion, f.Since)) continue;
                foreach (var l in levels)
                {
                    string what = f.OlderTubeKit(l);
                    if (what == null) continue;
                    ItemExporter.VersionWarning(issues, profile, f.Since, "The level " + l.Id + " uses " + f.Name + ", which needs TubeKit " + f.Since
                                               + " or newer. Set TubeKit Version to " + f.Since + ", or an older TubeKit " + what.TrimEnd('.') + ".");
                    return;
                }
            }
        }

        static LevelPass PassAt(List<LevelPass> passes, string key)
        {
            if (!key.StartsWith("levels[", StringComparison.Ordinal)) return null;
            int end = key.IndexOf(']');
            return end > 7 && int.TryParse(key.Substring(7, end - 7), out int k) && k >= 0 && k < passes.Count ? passes[k] : null;
        }

        static string PathOf(string message)
        {
            if (string.IsNullOrEmpty(message)) return null;
            int c = message.IndexOf(": ", StringComparison.Ordinal);
            if (c <= 0) return null;
            string p = message.Substring(0, c);
            return p.IndexOf(' ') >= 0 ? null : p;
        }

        // ------------------------------------------------------------------------------------------ levels.json
        internal static string ToJson(IList<LvlLevel> levels, string producer)
        {
            var root = new JsonOut.Obj();
            root.Add("format", JsonOut.Text(LevelReader.FormatName));
            root.Add("version", JsonOut.Int(LevelReader.ReaderVersion));
            root.Add("minReader", JsonOut.Int(LevelFeatureList.MinReader(levels)));
            if (!string.IsNullOrEmpty(producer)) root.Add("producer", JsonOut.Text(producer));
            var arr = new JsonOut.Arr();
            foreach (var l in levels) arr.Add(Level(l));
            root.Add("levels", arr);
            var sb = new StringBuilder();
            root.Write(sb, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        static JsonOut.Node Level(LvlLevel l)
        {
            var o = new JsonOut.Obj();
            o.Add("id", JsonOut.Text(l.Id ?? ""));
            if (l.ContentId != null) o.Add("contentId", JsonOut.Text(l.ContentId));
            if (l.SceneGuid != null) o.Add("sceneGuid", JsonOut.Text(l.SceneGuid));
            o.Add("name", JsonOut.Text(l.Name ?? ""));
            if (!string.IsNullOrEmpty(l.Description)) o.Add("description", JsonOut.Text(l.Description));
            if (l.GridDescription != LevelReader.DefaultGridDescription) o.Add("gridDescription", JsonOut.Text(l.GridDescription ?? ""));
            if (l.Picture != null) o.Add("picture", JsonOut.Text(l.Picture));
            var sp = new JsonOut.Obj();
            sp.Add("pos", Vec(l.SpawnPos ?? new float[] { 0, 0, 0 }));
            sp.Add("rot", Vec(l.SpawnRot ?? new float[] { 0, 0, 0, 1 }));
            o.Add("spawn", sp);
            if (l.VendoPos != null)
            {
                var v = new JsonOut.Obj();
                v.Add("pos", Vec(l.VendoPos));
                v.Add("rot", Vec(l.VendoRot ?? new float[] { 0, 0, 0, 1 }));
                o.Add("vendo", v);
            }
            if (l.DrawDistance > 0f) o.Add("drawDistance", JsonOut.Num(l.DrawDistance));
            if (!l.ReturnToHub) o.Add("returnToHub", JsonOut.Bool(false));
            if (l.Tail != null || l.Reverb != null || l.Ambience != null)
            {
                var s = new JsonOut.Obj();
                if (l.Tail != null) s.Add("tail", JsonOut.Text(l.Tail));
                if (l.Reverb != null) s.Add("reverb", JsonOut.Text(l.Reverb));
                if (l.Ambience != null) s.Add("ambience", JsonOut.Text(l.Ambience));
                o.Add("sound", s);
            }
            if (l.Sky != null) o.Add("sky", One("color", Color(l.Sky)));
            if (l.Ambient != null)
            {
                var a = new JsonOut.Obj();
                a.Add("color", Color(l.Ambient));
                a.Add("intensity", JsonOut.Num(l.AmbientIntensity));
                o.Add("ambient", a);
            }
            if (l.FogColor != null)
            {
                var f = new JsonOut.Obj();
                f.Add("color", Color(l.FogColor));
                f.Add("density", JsonOut.Num(l.FogDensity));
                o.Add("fog", f);
            }
            if (l.Surface != null) o.Add("surface", JsonOut.Text(l.Surface));
            foreach (var f in LevelFeatureList.All) f.Write(o, l);
            var nodes = new JsonOut.Arr();
            foreach (var n in l.Nodes) nodes.Add(Node(n, l.Surface));
            o.Add("nodes", nodes);
            return o;
        }

        static JsonOut.Node Node(LvlNode n, string levelSurface)
        {
            var o = new JsonOut.Obj();
            o.Add("name", JsonOut.Text(n.Name ?? "Node"));
            if (n.Parent.HasValue) o.Add("parent", JsonOut.Int(n.Parent.Value));
            if (!Same(n.Pos, 0, 0, 0)) o.Add("pos", Vec(n.Pos));
            if (!Same(n.Rot, 0, 0, 0, 1)) o.Add("rot", Vec(n.Rot));
            if (!Same(n.Scale, 1, 1, 1)) o.Add("scale", Vec(n.Scale));
            if (n.Mesh.HasValue) o.Add("mesh", JsonOut.Int(n.Mesh.Value));
            if (n.Primitive != null) o.Add("primitive", JsonOut.Text(n.Primitive));
            if (n.Materials.Count > 0)
            {
                var m = new JsonOut.Arr();
                foreach (var id in n.Materials) m.Add(JsonOut.Text(id));
                o.Add("materials", m);
            }
            if (n.CastShadows) o.Add("castShadows", JsonOut.Bool(true));
            if (n.Colliders.Count > 0)
            {
                var cs = new JsonOut.Arr();
                foreach (var c in n.Colliders) cs.Add(Collider(c));
                o.Add("colliders", cs);
                if (n.Surface != null && n.Surface != levelSurface) o.Add("surface", JsonOut.Text(n.Surface));
            }
            if (n.Light != null) o.Add("light", Light(n.Light));
            foreach (var f in LevelFeatureList.All) f.WriteNode(o, n);
            return o;
        }

        static JsonOut.Node Collider(LvlCollider c)
        {
            var o = new JsonOut.Obj();
            o.Add("shape", JsonOut.Text(c.Shape));
            if (!Same(c.Center, 0, 0, 0)) o.Add("center", Vec(c.Center));
            switch (c.Shape)
            {
                case "box": o.Add("size", Vec(c.Size)); break;
                case "sphere": o.Add("radius", JsonOut.Num(c.Radius)); break;
                case "capsule":
                    o.Add("radius", JsonOut.Num(c.Radius));
                    o.Add("height", JsonOut.Num(c.Height));
                    if (c.Axis != 1) o.Add("axis", JsonOut.Int(c.Axis));
                    break;
                default: o.Add("mesh", c.Mesh.HasValue ? JsonOut.Int(c.Mesh.Value) : JsonOut.Null()); break;
            }
            return o;
        }

        static JsonOut.Node Light(LvlLight l)
        {
            var o = new JsonOut.Obj();
            o.Add("type", JsonOut.Text(l.Type));
            o.Add("color", Color(l.Color));
            o.Add("intensity", JsonOut.Num(l.Intensity));
            if (l.Type == "directional") return o;
            o.Add("range", JsonOut.Num(l.Range));
            if (l.Type != "spot") return o;
            o.Add("spotAngle", JsonOut.Num(l.SpotAngle));
            if (l.InnerAngle.HasValue) o.Add("innerAngle", JsonOut.Num(l.InnerAngle.Value));
            return o;
        }

        static JsonOut.Node One(string key, JsonOut.Node value)
        {
            var o = new JsonOut.Obj();
            o.Add(key, value);
            return o;
        }

        static JsonOut.Node Vec(float[] a)
        {
            var arr = new JsonOut.Arr();
            foreach (var f in a) arr.Add(JsonOut.Num(f));
            return arr;
        }

        static JsonOut.Node Color(float[] c) => Vec(c.Length == 4 && c[3] == 1f ? new[] { c[0], c[1], c[2] } : c);

        static bool Same(float[] a, params float[] b)
        {
            if (a == null || a.Length != b.Length) return a == null;
            for (int k = 0; k < a.Length; k++) if (a[k] != b[k]) return false;
            return true;
        }
    }
}
