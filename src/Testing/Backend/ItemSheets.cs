// The item sheet in the game: armed only by -tubekit-item-sheet <folder> with -tubekit-item-ids <ID>,<ID> (and
// -tubekit-item-no-textures to leave the pictures out). tools\tubekit.py items starts the game with them, and so do
// `templates` and `hands` with --item-sheets, beside their own switches, so one start of the game writes both. Once the
// content system is up and the Hub settled, it writes into <folder> (docs\ITEM_SHEET.md), for each ID:
//   <ID>.item.json             the item's objects, renderers, and materials
//   <ID>.<N>.itemmesh          each renderer's mesh, in the hand sheet's mesh format (HandMeshFile)
//   <ID>.<texture>.item.png    each base map as the texture holds it (HandTextures)
// then itemsheet.json, the items written and one line for each ID or part that got none. It quits the game when it is
// the only sheet asked for (unless -tubekit-selftest-keep). The hand sheet and the template sheets wait for it before
// they quit. Without the switch nothing of it runs.
//
// Each item is found by the run time's own lookup (VendoBackend.FindGameItem), a mod's item refused, and its prefab
// loaded through the content system with a handle that is released after the read: read only, never instantiated.
// Meshes are read from the graphics buffers by the hand sheet's reader (HandSheetRead.Vertices and Indices), textures
// through GameTextures. One ID or one renderer that fails is one line, and the run goes on with the others.
//
// Game side (v200599): Footlong.Serialization.SerializableObjectRoot marks a child that is an item of its own.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal sealed class ItemSheets : MonoBehaviour
    {
        internal const string Arg = "-tubekit-item-sheet", IdsArg = "-tubekit-item-ids", NoTexturesArg = "-tubekit-item-no-textures";
        static ItemSheets instance;
        string folder;
        bool textures = true, done;
        readonly List<string> ids = new List<string>();

        /// <summary>true while an item sheet is armed and not written yet: the hand sheet and the template sheets wait for it</summary>
        internal static bool Busy => instance != null && !instance.done;

        /// <summary>from SelfTestBoot: arms the item sheet when the command line asks for it. True when armed</summary>
        internal static bool Arm()
        {
            if (instance != null) return true;
            if (!TubeGame.HasArg(Arg)) return false;
            string folder = TubeGame.ArgValue(Arg);
            if (string.IsNullOrEmpty(folder) || folder.StartsWith("-"))
            {
                KitLog.Warning($"item sheet not started: {Arg} needs a folder");
                return false;
            }
            var asked = new List<string>();
            foreach (var part in (TubeGame.ArgValue(IdsArg) ?? "").Split(','))
            {
                string id = part.Trim();
                if (id.Length > 0 && !id.StartsWith("-") && !asked.Contains(id)) asked.Add(id);
            }
            if (asked.Count == 0)
            {
                KitLog.Warning($"item sheet not started: {IdsArg} needs one ID or more");
                return false;
            }
            try
            {
                folder = Path.GetFullPath(folder);
                Directory.CreateDirectory(folder);
                var old = Path.Combine(folder, ItemSheetRunFile.FileName);
                if (File.Exists(old)) File.Delete(old);
            }
            catch (Exception e)
            {
                KitLog.Warning($"item sheet not started: {folder} cannot be written ({e.Message})");
                return false;
            }
            Application.runInBackground = true;
            var go = new GameObject("TubeKit item sheet");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            instance = go.AddComponent<ItemSheets>();
            instance.folder = folder;
            instance.textures = !TubeGame.HasArg(NoTexturesArg);
            instance.ids.AddRange(asked);
            KitLog.Info("item sheet armed: " + string.Join(", ", asked.ToArray()) + " into " + folder);
            return true;
        }

        void Start() => StartCoroutine(Run());

        IEnumerator Run()
        {
            float t0 = Time.realtimeSinceStartup, since = -1f;
            // the content system up and the Hub settled for 3 s. At most 10 minutes
            while (Time.realtimeSinceStartup - t0 < 600f)
            {
                bool ready = TubeGame.IsContentReady && Settled();
                if (ready) { if (since < 0) since = Time.realtimeSinceStartup; if (Time.realtimeSinceStartup - since >= 3f) break; }
                else since = -1f;
                try { if (!Application.isFocused && SelfTestGame.IsPaused() && !SelfTestGame.Transitioning()) SelfTestGame.ForceUnpause(); }
                catch (Exception) { }
                yield return new WaitForSecondsRealtime(0.5f);
            }
            var info = TubeGame.Info;
            var run = new ItemSheetRunFile(TubeKitInfo.Version, info.RetubedVersion, info.GameBuild, info.UnityVersion);
            run.Asked.AddRange(ids);
            if (!TubeGame.IsContentReady)
            {
                foreach (var id in ids) run.Problem(id, "the game's content system never came up");
            }
            else
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var id in ids)
                {
                    var job = new Job { Id = id };
                    Begin(job, run, seen);
                    if (job.Request == null) continue;
                    float l0 = Time.realtimeSinceStartup;
                    while (!Completed(job) && Time.realtimeSinceStartup - l0 < 60f) yield return null;
                    Finish(job, run);
                    yield return null;
                }
            }
            string path = Path.Combine(folder, ItemSheetRunFile.FileName);
            if (run.Write(path)) KitLog.Message($"item sheet: {run.Count} items written to {folder}, {run.Problems.Count} problems");
            else KitLog.Error("item sheet: " + path + " could not be written");
            foreach (var p in run.Problems) KitLog.Warning("item sheet: " + p);
            done = true;
            // the hand sheet and the template sheets quit the game themselves, after this
            if (SelfTestArgs.KeepOpen || TubeGame.HasArg(HandSheets.Arg) || TubeGame.HasArg(TemplateSheets.Arg)) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        static bool Settled()
        {
            try { return SelfTestGame.Settled() && SelfTestGame.InHub(); }
            catch (Exception) { return true; }
        }

        sealed class Job
        {
            internal string Id;
            internal ItemDef Def;
            internal object Request;
        }

        void Begin(Job job, ItemSheetRunFile run, HashSet<string> seen)
        {
            try
            {
                string why = Find(job);
                if (why != null) { run.Problem(job.Id, why); return; }
                if (!seen.Add(job.Def.RefId.RefId)) return;      // the same item asked for twice, by two forms of its ID
                job.Request = TemplateCopy.LoadAsync(job.Def);
                if (job.Request == null) run.Problem(job.Id, "its prefab could not be loaded");
            }
            catch (Exception e)
            {
                job.Request = null;
                run.Problem(job.Id, "it could not be read (" + HandSheetRead.Why(e) + ")");
                KitLog.Debug(e.ToString());
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Find(Job job)
        {
            var def = VendoBackend.FindGameItem(job.Id);
            if (def == null) return "the game has no item " + job.Id;
            if (TemplateDefs.Of(def) != null || VendoBackend.ByDef.ContainsKey(def)) return job.Id + " is a mod's item. An item sheet is of the game's own items";
            job.Def = def;
            return null;
        }

        static bool Completed(Job job)
        {
            try { return TemplateCopy.Completed(job.Request); }
            catch (Exception) { return true; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Finish(Job job, ItemSheetRunFile run)
        {
            ObjectHandle<GameObject> handle = null;
            try
            {
                handle = TemplateCopy.HandleOf(job.Request);
                var prefab = handle?.Object;
                if (prefab == null) { run.Problem(job.Id, "its prefab did not load in time"); return; }
                var info = TubeGame.Info;
                var f = new ItemSheetFile(TubeKitInfo.Version, info.RetubedVersion, info.GameBuild, info.UnityVersion)
                {
                    Id = job.Id.StartsWith("extref://", StringComparison.Ordinal) ? VendoMath.Tail(job.Id) : job.Id,
                    ContentId = job.Def.RefId.RefId,
                    Name = ItemsGame.VendoName(job.Def),
                };
                string stem = TemplateSheetFile.FileStem(f.Id);
                var tex = new HandTextures(folder, textures, stem + ".", ItemSheetFile.PictureSuffix);
                ItemSheetRead.Read(f, prefab, folder, stem, tex);
                string file = stem + ItemSheetFile.Suffix;
                if (!f.Write(Path.Combine(folder, file))) { run.Problem(job.Id, "its sheet could not be written to " + folder); return; }
                run.Item(f.Id, f.ContentId, f.Name, file);
            }
            catch (Exception e)
            {
                run.Problem(job.Id, "it could not be read (" + HandSheetRead.Why(e) + ")");
                KitLog.Debug(e.ToString());
            }
            finally
            {
                TemplateCopy.Release(handle);
            }
        }
    }

    /// <summary>one loaded prefab read into an item sheet: its objects, each renderer's mesh file, and the materials</summary>
    internal static class ItemSheetRead
    {
        static readonly float[] Identity = { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Read(ItemSheetFile f, GameObject prefab, string folder, string stem, HandTextures tex)
        {
            var root = prefab.transform;
            var order = new List<Transform>();
            var paths = new Dictionary<Transform, string>();
            var stack = new Stack<Transform>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                string path = t == root ? "" : Segment(paths[t.parent], t);
                paths[t] = path;
                order.Add(t);
                f.Objects.Add(ObjectOf(t, root, path, t == root ? null : paths[t.parent]));
                for (int i = t.childCount - 1; i >= 0; i--) stack.Push(t.GetChild(i));
            }
            foreach (var t in order)
            {
                foreach (var r in t.GetComponents<Renderer>())
                {
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    try { ReadRenderer(f, r, paths[t], folder, stem, tex); }
                    catch (Exception e) { f.Problem(paths[t], "its renderer could not be read (" + HandSheetRead.Why(e) + ")"); }
                }
            }
        }

        /// <summary>a path segment as a template sheet writes it: a second sibling of one name gets "#2"</summary>
        static string Segment(string parent, Transform t)
        {
            string seg = t.name;
            int same = 0;
            for (int i = 0; i < t.GetSiblingIndex(); i++) if (t.parent.GetChild(i).name == t.name) same++;
            if (same > 0) seg += "#" + (same + 1);
            return parent.Length == 0 ? seg : parent + "/" + seg;
        }

        static ItemSheetObjectData ObjectOf(Transform t, Transform root, string path, string parent)
        {
            var o = new ItemSheetObjectData { Name = t.name, Path = path, Parent = parent, Active = t.gameObject.activeSelf };
            if (t != root)
            {
                var p = root.InverseTransformPoint(t.position);
                o.Pos = new[] { p.x, p.y, p.z };
                var q = Quaternion.Inverse(root.rotation) * t.rotation;
                o.Rot = new[] { q.x, q.y, q.z, q.w };
                var s = Vector3.one;
                for (var x = t; x != null && x != root; x = x.parent) s = Vector3.Scale(s, x.localScale);
                o.Scale = new[] { s.x, s.y, s.z };
                o.Item = t.GetComponent<SerializableObjectRoot>() != null;
            }
            return o;
        }

        static void ReadRenderer(ItemSheetFile f, Renderer r, string path, string folder, string stem, HandTextures tex)
        {
            var smr = r as SkinnedMeshRenderer;
            Mesh mesh = smr != null ? smr.sharedMesh : (r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null);
            if (mesh == null) return;
            string what = path.Length == 0 ? "the root" : path;
            var side = new HandMeshSide { Side = 0, Mesh = mesh.name, BoneJoints = new[] { -1 }, BindPoses = (float[])Identity.Clone() };
            string how = HandSheetRead.Vertices(mesh, side, false, out string why);
            if (how == null) { f.Problem(what, "its mesh " + mesh.name + " could not be read: " + why); return; }
            string idx = HandSheetRead.Indices(mesh, r, side, out why);
            if (idx == null) { f.Problem(what, "its mesh " + mesh.name + " could not be read: " + why); return; }
            string bad = HandMeshFile.Problem(side);
            if (bad != null) { f.Problem(what, "its mesh " + mesh.name + " did not read whole: " + bad); return; }
            string file = stem + "." + f.Renderers.Count + ItemSheetFile.MeshSuffix;
            if (!HandMeshFile.Write(Path.Combine(folder, file), new HandModelData { Left = side })) { f.Problem(what, "its mesh file could not be written to " + folder); return; }
            var e = new ItemSheetRendererData
            {
                Path = path, File = file, Mesh = mesh.name, Skinned = smr != null, Enabled = r.enabled,
                Vertices = side.VertexCount, Triangles = side.Triangles, Submeshes = side.Submeshes.Count,
            };
            var mats = r.sharedMaterials ?? new Material[0];
            for (int s = 0; s < e.Submeshes; s++)
            {
                var m = s < mats.Length ? mats[s] : null;
                if (m == null || string.IsNullOrEmpty(m.name)) { e.Materials.Add(null); continue; }
                e.Materials.Add(m.name);
                if (f.Material(m.name) == null) f.Materials.Add(ReadMaterial(m, f, tex));
            }
            f.Renderers.Add(e);
        }

        static ItemSheetMaterialData ReadMaterial(Material m, ItemSheetFile f, HandTextures tex)
        {
            var o = new ItemSheetMaterialData { Name = m.name };
            var sh = m.shader;
            o.Shader = sh != null ? sh.name : null;
            string what = "material " + m.name;
            try
            {
                string color = HandSheetRead.Flagged(sh, ShaderPropertyFlags.MainColor, ShaderPropertyType.Color) ?? HandSheetRead.First(m, sh, HandSheetRead.ColorNames, ShaderPropertyType.Color);
                if (color != null) { var c = m.GetColor(color); o.Color = new[] { c.r, c.g, c.b, c.a }; }
                string baseMap = HandSheetRead.Flagged(sh, ShaderPropertyFlags.MainTexture, ShaderPropertyType.Texture) ?? HandSheetRead.First(m, sh, HandSheetRead.BaseMapNames, ShaderPropertyType.Texture);
                var bt = baseMap != null ? m.GetTexture(baseMap) : null;
                if (bt != null)
                {
                    o.Texture = bt.name;
                    o.Size = new[] { System.Math.Max(1, bt.width), System.Math.Max(1, bt.height) };
                    if (tex.Enabled) o.BaseMap = tex.Save(bt, HandTextures.Kind.Color, what, f.Problem, out _);
                }
            }
            catch (Exception e) { f.Problem(what, "its values could not be read (" + HandSheetRead.Why(e) + ")"); }
            return o;
        }
    }
}
