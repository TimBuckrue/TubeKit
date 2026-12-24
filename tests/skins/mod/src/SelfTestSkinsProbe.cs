// Suite "skins-probe": what the design of skins on the game's items needs to know, read from the game in the Hub.
// Nothing here changes the game's items for longer than the suite runs. The findings are the PROBE lines of the log, the
// table skins_probe_items.tsv in the output folder (one row for each material of each renderer of each item), and the
// pictures.
//   1. every game item's prefab: its renderers, meshes (readable or not), materials, shaders, keywords, and textures
//   2. counts: items of each kind, the textures and materials of a firearm, and which textures and materials more
//      than one item uses (a skin on one of them would show on the others)
//   3. one pistol spawned twice: whether the copies draw with the prefab's own material objects, a copy with the base
//      map replaced on copies of its materials (as a skin applied at spawn would do it), pictured beside the other
//   4. the same with the base map replaced on the prefab's own material (as a skin applied to the asset would do it):
//      whether a gun spawned afterwards shows it, and whether the material is the same object after every copy is
//      gone and the prefab is asked for again
// The checks are only that each part ran. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;

namespace TubeKitSkinsTest
{
    internal static class SkinsProbe
    {
        const string Pistol = "G17Gen3";
        static readonly string[] MapProps = { "_BaseMap", "_BumpMap", "_PbrMap", "_EmissionMap", "_TintMap", "_DetailMap", "_DecalMap" };

        sealed class Row
        {
            public string Item, Kinds, Path, Renderer, Mesh, Material, Shader, Keywords, Maps, OtherMaps, BaseColor;
            public int MeshId, Verts, SubMeshes, MatIndex, MatId, BaseMapId, Lod;
            public bool Readable, Active, Uv2;
        }

        static string Tail(ItemDef d)
        {
            string id = d != null ? d.RefId.RefId ?? d.name : "(none)";
            int s = id.LastIndexOf('/');
            return s >= 0 ? id.Substring(s + 1) : id;
        }

        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return parts.Count == 0 ? "." : string.Join("/", parts);
        }

        static string Tex(Texture t) => t == null ? "none" : $"{t.name} {t.width}x{t.height} #{t.GetInstanceID()}";

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("finding the game's items", 120f);
            yield return run.WaitGame(1f);
            var items = new List<ItemDef>();
            try
            {
                foreach (var d in ItemDb.GetAllItems())
                    if (d != null && !items.Contains(d) && d.RefId.RefId != null && d.RefId.RefId.Contains("footlong.")) items.Add(d);
            }
            catch (Exception e) { run.Log("PROBE reading the item database: " + e.GetType().Name + ": " + e.Message); }
            run.Check("the game has items", items.Count > 0, items.Count + " items");
            var modules = items.GroupBy(d => d.RefId.RefId.Split(new[] { "//" }, StringSplitOptions.None).Last().Split('/')[0]).Select(g => g.Key + " " + g.Count());
            run.Log("PROBE " + items.Count + " game items: " + string.Join(", ", modules));

            // 1. every item's prefab
            run.Stage("1. every item's prefab", 1500f);
            var rows = new List<Row>();
            var kindsOf = new Dictionary<string, string>(StringComparer.Ordinal);
            int loaded = 0, failed = 0, n = 0;
            float started = Time.realtimeSinceStartup;
            foreach (var d in items)
            {
                n++;
                string name = Tail(d);
                string kinds = "";
                try { kinds = string.Join("+", d.GetAllProperties().Where(p => p != null).Select(p => p.GetType().Name.Replace("Item", "").Replace("Def", "")).OrderBy(x => x)); }
                catch (Exception e) { kinds = "?" + e.GetType().Name; }
                kindsOf[name] = kinds;
                ObjectHandle<GameObject> h = null;
                try
                {
                    h = d.Prefab.GetHandle();
                    var go = h != null ? h.Object : null;
                    if (go == null) { failed++; run.Log($"PROBE {name}: no prefab"); continue; }
                    loaded++;
                    var lodOf = new Dictionary<Renderer, int>();
                    foreach (var g in go.GetComponentsInChildren<LODGroup>(true))
                    {
                        var lods = g.GetLODs();
                        for (int i = 0; i < lods.Length; i++)
                            foreach (var r in lods[i].renderers) if (r != null && !lodOf.ContainsKey(r)) lodOf[r] = i;
                    }
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                        Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : (r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null);
                        var mats = r.sharedMaterials;
                        for (int mi = 0; mi < mats.Length; mi++)
                        {
                            var m = mats[mi];
                            var row = new Row
                            {
                                Item = name, Kinds = kinds, Path = PathOf(r.transform, go.transform), Renderer = r.GetType().Name,
                                Active = r.enabled && r.gameObject.activeInHierarchy, Lod = lodOf.TryGetValue(r, out int lod) ? lod : -1,
                                Mesh = mesh != null ? mesh.name : "none", MeshId = mesh != null ? mesh.GetInstanceID() : 0,
                                Verts = mesh != null ? mesh.vertexCount : 0, SubMeshes = mesh != null ? mesh.subMeshCount : 0,
                                Readable = mesh != null && mesh.isReadable,
                                Uv2 = mesh != null && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1),
                                MatIndex = mi, Material = m != null ? m.name : "none", MatId = m != null ? m.GetInstanceID() : 0,
                                Shader = m != null && m.shader != null ? m.shader.name : "none",
                                Keywords = m != null ? string.Join(" ", m.shaderKeywords) : "",
                            };
                            if (m != null)
                            {
                                var known = new List<string>();
                                foreach (var p in MapProps)
                                    if (m.HasProperty(p)) known.Add(p + "=" + Tex(m.GetTexture(p)));
                                row.Maps = string.Join("; ", known);
                                var other = new List<string>();
                                foreach (var p in m.GetTexturePropertyNames())
                                    if (Array.IndexOf(MapProps, p) < 0 && m.GetTexture(p) != null) other.Add(p + "=" + Tex(m.GetTexture(p)));
                                row.OtherMaps = string.Join("; ", other);
                                var bm = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                                row.BaseMapId = bm != null ? bm.GetInstanceID() : 0;
                                row.BaseColor = m.HasProperty("_BaseColor") ? "#" + ColorUtility.ToHtmlStringRGBA(m.GetColor("_BaseColor")) : "";
                            }
                            rows.Add(row);
                        }
                    }
                }
                catch (Exception e) { failed++; run.Log($"PROBE {name}: {e.GetType().Name}: {e.Message}"); }
                finally { try { h?.Release(); } catch (Exception) { } }
                if (n % 8 == 0) yield return null;
                if (n % 100 == 0) run.Log($"PROBE read {n} of {items.Count} items, {Time.realtimeSinceStartup - started:F0} s");
            }
            run.Check("1. the items' prefabs were read", loaded > 0 && failed < items.Count / 4, $"{loaded} read, {failed} failed, {rows.Count} rows");
            try
            {
                var sb = new StringBuilder("item\tkinds\trenderer path\trenderer\tactive\tlod\tmesh\tmesh id\tvertices\tsubmeshes\treadable\tuv2\tmaterial index\tmaterial\tmaterial id\tshader\tkeywords\tbase color\tmaps\tother maps\n");
                foreach (var r in rows)
                    sb.Append(string.Join("\t", new object[] { r.Item, r.Kinds, r.Path, r.Renderer, r.Active, r.Lod, r.Mesh, r.MeshId, r.Verts, r.SubMeshes, r.Readable, r.Uv2, r.MatIndex, r.Material, r.MatId, r.Shader, r.Keywords, r.BaseColor, r.Maps, r.OtherMaps })).Append('\n');
                File.WriteAllText(Path.Combine(run.OutputFolder, "skins_probe_items.tsv"), sb.ToString());
                run.Log("PROBE the table: skins_probe_items.tsv, " + rows.Count + " rows");
            }
            catch (Exception e) { run.Log("PROBE writing the table: " + e.GetType().Name + ": " + e.Message); }

            // 2. counts
            run.Stage("2. counts", 120f);
            try { Counts(run, rows, kindsOf); }
            catch (Exception e) { run.Log("PROBE counts: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            run.Check("2. the counts were made", true);

            // 3. and 4. one pistol
            yield return run.Guard("3. a skin applied at spawn", AtSpawn(run));
            yield return run.Guard("4. a skin applied to the asset", OnAsset(run));
        }

        static void Counts(SelfTestRun run, List<Row> rows, Dictionary<string, string> kindsOf)
        {
            bool Is(string item, string kind) => kindsOf.TryGetValue(item, out var k) && k.Split('+').Contains(kind);
            var kinds = new[] { "Firearm", "RoundContainer", "Attachment", "MuzzleDevice", "MeleeWeapon", "Round", "Wearable", "SosigHoldable", "Tool", "Explosive" };
            run.Log("PROBE items of each kind: " + string.Join(", ", kinds.Select(k => k + " " + kindsOf.Count(x => x.Value.Split('+').Contains(k)))));
            run.Log("PROBE kind combinations: " + string.Join(" | ", kindsOf.GroupBy(x => x.Value).OrderByDescending(g => g.Count()).Take(25).Select(g => g.Key + " " + g.Count())));
            var byItem = rows.GroupBy(r => r.Item).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var kind in new[] { "Firearm", "RoundContainer", "Attachment", "MeleeWeapon" })
            {
                var its = byItem.Where(x => Is(x.Key, kind)).ToList();
                if (its.Count == 0) { run.Log($"PROBE {kind}: no items with renderers"); continue; }
                string Dist(Func<List<Row>, int> f) => string.Join(", ", its.GroupBy(x => f(x.Value)).OrderBy(g => g.Key).Select(g => g.Key + ": " + g.Count()));
                run.Log($"PROBE {kind} ({its.Count} items): materials of an item -> items  {Dist(l => l.Select(r => r.MatId).Where(i => i != 0).Distinct().Count())}");
                run.Log($"PROBE {kind}: base maps of an item -> items  {Dist(l => l.Select(r => r.BaseMapId).Where(i => i != 0).Distinct().Count())}");
                run.Log($"PROBE {kind}: renderers of an item -> items  {Dist(l => l.Select(r => r.Path).Distinct().Count())}");
                run.Log($"PROBE {kind}: shaders, by materials: " + string.Join(", ", its.SelectMany(x => x.Value).GroupBy(r => r.MatId).Select(g => g.First()).GroupBy(r => r.Shader).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())));
                var mats = its.SelectMany(x => x.Value).GroupBy(r => r.MatId).Select(g => g.First()).ToList();
                run.Log($"PROBE {kind}: keywords, by materials of {mats.Count}: " + string.Join(", ", mats.SelectMany(r => r.Keywords.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).GroupBy(k => k).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())));
                var meshes = its.SelectMany(x => x.Value).GroupBy(r => r.MeshId).Select(g => g.First()).Where(r => r.MeshId != 0).ToList();
                run.Log($"PROBE {kind}: meshes {meshes.Count}, readable {meshes.Count(r => r.Readable)}, with a second UV set {meshes.Count(r => r.Uv2)}, with LOD groups {its.Count(x => x.Value.Any(r => r.Lod >= 0))} items, skinned renderers in {its.Count(x => x.Value.Any(r => r.Renderer == "SkinnedMeshRenderer"))} items");
                run.Log($"PROBE {kind}: base map sizes: " + string.Join(", ", its.SelectMany(x => x.Value).Where(r => r.BaseMapId != 0).GroupBy(r => r.BaseMapId).Select(g => g.First().Maps.Split(';')[0]).Select(s => s.Split(' ').Reverse().Skip(1).FirstOrDefault() ?? "?").GroupBy(s => s).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())));
                var noBase = its.Where(x => x.Value.All(r => r.BaseMapId == 0)).Select(x => x.Key).ToList();
                if (noBase.Count > 0) run.Log($"PROBE {kind}: no base map at all on {noBase.Count}: " + string.Join(", ", noBase.Take(20)));
            }
            // shared between items: a skin on one would show on the others
            foreach (var what in new[] { "base map", "material" })
            {
                var shared = rows.Where(r => (what == "material" ? r.MatId : r.BaseMapId) != 0)
                                 .GroupBy(r => what == "material" ? r.MatId : r.BaseMapId)
                                 .Select(g => new { Name = what == "material" ? g.First().Material : g.First().Maps.Split(';')[0], Items = g.Select(r => r.Item).Distinct().OrderBy(x => x).ToList() })
                                 .Where(x => x.Items.Count > 1).OrderByDescending(x => x.Items.Count).ToList();
                var guns = shared.Where(x => x.Items.Count(i => Is(i, "Firearm")) > 1).ToList();
                var gunAndOther = shared.Where(x => x.Items.Count(i => Is(i, "Firearm")) == 1).ToList();
                run.Log($"PROBE shared {what}s: {shared.Count} are used by more than one item, {guns.Count} of them by more than one firearm, {gunAndOther.Count} by one firearm and other items");
                foreach (var x in guns.Take(40)) run.Log($"PROBE   shared by firearms: {what} {x.Name} -> {x.Items.Count} items: {string.Join(", ", x.Items.Take(14))}{(x.Items.Count > 14 ? ", ..." : "")}");
                foreach (var x in gunAndOther.Take(25)) run.Log($"PROBE   one firearm and others: {what} {x.Name} -> {string.Join(", ", x.Items.Take(10))}{(x.Items.Count > 10 ? ", ..." : "")}");
                foreach (var x in shared.Where(s => s.Items.All(i => !Is(i, "Firearm"))).Take(12)) run.Log($"PROBE   no firearm among them: {what} {x.Name} -> {x.Items.Count} items: {string.Join(", ", x.Items.Take(8))}{(x.Items.Count > 8 ? ", ..." : "")}");
            }
            // the firearms' own tables, for the note
            foreach (var g in byItem.Where(x => Is(x.Key, "Firearm")).OrderBy(x => x.Key).Take(400))
            {
                var l = g.Value;
                run.Log($"PROBE gun {g.Key}: {l.Select(r => r.Path).Distinct().Count()} renderers, materials [{string.Join(" | ", l.GroupBy(r => r.MatId).Select(m => m.First().Material + " (" + m.First().Shader.Split('/').Last() + ") " + m.First().Maps.Split(';')[0]))}]");
            }
        }

        // ---------------------------------------------------------------------------------------------- one pistol
        static Texture2D Grid()
        {
            const int size = 512, cell = 32;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "probe_grid", wrapMode = TextureWrapMode.Repeat };
            var colors = new[] { new Color32(230, 30, 30, 255), new Color32(30, 200, 60, 255), new Color32(40, 80, 240, 255), new Color32(240, 220, 30, 255) };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = (x % cell < 2 || y % cell < 2) ? new Color32(255, 255, 255, 255) : colors[((x / cell) + 2 * (y / cell)) % 4];
            t.SetPixels32(px);
            t.Apply(true, false);
            return t;
        }

        /// <summary>the pixels of a saved picture that are as saturated as the grid's colors</summary>
        static int Saturated(SelfTestRun run, string name)
        {
            try
            {
                string file = Path.Combine(run.OutputFolder, run.Suite + "_" + name + ".png");
                if (!File.Exists(file)) file = Directory.GetFiles(run.OutputFolder, "*" + name + ".png").FirstOrDefault();
                if (file == null) return -1;
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(file));
                int c = 0;
                // by share, not by level: the Hub is dim, and the grid's red is drawn there as about (120, 20, 20)
                foreach (var p in t.GetPixels32())
                {
                    int hi = Mathf.Max(p.r, Mathf.Max(p.g, p.b)), lo = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                    if (hi > 50 && hi - lo > hi * 0.6f) c++;
                }
                UnityEngine.Object.Destroy(t);
                return c;
            }
            catch (Exception e) { run.Log("PROBE reading the picture " + name + ": " + e.Message); return -1; }
        }

        static void Hold(GameObject g, Vector3 at, Quaternion rot)
        {
            foreach (var rb in g.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
            g.transform.SetPositionAndRotation(at, rot);
            Physics.SyncTransforms();
        }

        static void Where(out Vector3 at, out Vector3 fwd, out Vector3 right)
        {
            var player = Singleton<Player>.I;
            var head = player != null ? player.Head : null;
            var hp = head != null ? head.position : Vector3.up * 1.6f;
            fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            right = Vector3.Cross(Vector3.up, fwd).normalized;
            at = hp + Vector3.up * 1.2f + fwd * 0.7f;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(hp + Vector3.up * 2f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && (player == null || !h.collider.transform.IsChildOf(player.transform)) && h.distance < best)
                {
                    best = h.distance;
                    at = h.point + Vector3.up * 1.2f + fwd * 0.7f;
                }
        }

        static List<Renderer> Drawn(GameObject g) => g.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToList();

        static string Ids(IEnumerable<Material> ms) => string.Join(",", ms.Where(m => m != null).Select(m => m.GetInstanceID()).Distinct().OrderBy(i => i));

        static IEnumerator AtSpawn(SelfTestRun run)
        {
            run.Stage("3. a skin applied at spawn", 300f);
            Where(out var at, out var fwd, out var right);
            var side = Quaternion.LookRotation(right, Vector3.up);          // the guns' left sides toward the camera
            GameObject a = null, b = null;
            yield return run.Spawn(Pistol, at - right * 0.14f, g => a = g);
            yield return run.Spawn(Pistol, at + right * 0.14f, g => b = g);
            if (!run.Check("3. two pistols spawned", a != null && b != null)) yield break;
            Hold(a, at - right * 0.14f, side);
            Hold(b, at + right * 0.14f, side);
            yield return run.WaitGame(0.5f);
            ItemDef def = null;
            try { def = ItemDb.GetAllItems().FirstOrDefault(d => d != null && Tail(d) == Pistol); } catch (Exception) { }
            ObjectHandle<GameObject> h = null;
            try { h = def != null ? def.Prefab.GetHandle() : null; } catch (Exception e) { run.Log("PROBE the pistol's prefab: " + e.Message); }
            var prefabMats = h != null && h.Object != null ? Drawn(h.Object).SelectMany(r => r.sharedMaterials) : Enumerable.Empty<Material>();
            run.Log($"PROBE material objects: the prefab's [{Ids(prefabMats)}], the first copy's [{Ids(Drawn(a).SelectMany(r => r.sharedMaterials))}], the second copy's [{Ids(Drawn(b).SelectMany(r => r.sharedMaterials))}]");
            var from = at - fwd * 0.55f + Vector3.up * 0.05f;
            yield return run.Picture("pistols_as_they_are", from, at, 40f);
            int before = Saturated(run, "pistols_as_they_are");
            // the first copy as a skin at spawn makes it: one copy of each of its materials with the base map replaced
            var grid = Grid();
            var made = new Dictionary<Material, Material>();
            foreach (var r in Drawn(a))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_BaseMap")) continue;
                    if (!made.TryGetValue(mats[i], out var m))
                    {
                        m = new Material(mats[i]) { name = mats[i].name + " (probe skin)" };
                        m.SetTexture("_BaseMap", grid);
                        if (m.HasProperty("_USERGBTINTMAP")) m.SetFloat("_USERGBTINTMAP", 0f);
                        m.DisableKeyword("_USERGBTINTMAP");
                        made[mats[i]] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            yield return run.WaitGame(0.3f);
            yield return run.Picture("pistols_left_skinned_at_spawn", from, at, 40f);
            int after = Saturated(run, "pistols_left_skinned_at_spawn");
            run.Log($"PROBE a skin at spawn: {made.Count} materials copied for one pistol, saturated pixels {before} before and {after} after");
            run.Check("3. the grid shows on the copy that got it", after > before + 5000, $"{before} -> {after}");
            // does the game put the materials back by itself? a second look after two seconds of play
            yield return run.WaitGame(2f);
            bool kept = Drawn(a).SelectMany(r => r.sharedMaterials).Any(m => m != null && made.ContainsValue(m));
            run.Log("PROBE a skin at spawn: after two seconds the copy still draws with the skin's materials: " + kept);
            UnityEngine.Object.Destroy(a);
            UnityEngine.Object.Destroy(b);
            foreach (var m in made.Values) UnityEngine.Object.Destroy(m);
            try { h?.Release(); } catch (Exception) { }
            yield return run.WaitGame(0.5f);
        }

        static IEnumerator OnAsset(SelfTestRun run)
        {
            run.Stage("4. a skin applied to the asset", 300f);
            Where(out var at, out var fwd, out var right);
            var side = Quaternion.LookRotation(right, Vector3.up);
            ItemDef def = null;
            try { def = ItemDb.GetAllItems().FirstOrDefault(d => d != null && Tail(d) == Pistol); } catch (Exception) { }
            if (!run.Check("4. the pistol's item is found", def != null)) yield break;
            ObjectHandle<GameObject> h = null;
            try { h = def.Prefab.GetHandle(); } catch (Exception e) { run.Log("PROBE the pistol's prefab: " + e.Message); }
            if (h == null || h.Object == null) { run.Check("4. the pistol's prefab loads", false); yield break; }
            var mats = Drawn(h.Object).SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("_BaseMap")).Distinct().ToList();
            string idsBefore = Ids(mats);
            var grid = Grid();
            var originals = mats.ToDictionary(m => m, m => m.GetTexture("_BaseMap"));
            foreach (var m in mats) m.SetTexture("_BaseMap", grid);
            GameObject g = null;
            yield return run.Spawn(Pistol, at, x => g = x);
            if (g != null) Hold(g, at, side);
            yield return run.WaitGame(0.5f);
            var from = at - fwd * 0.45f + Vector3.up * 0.05f;
            yield return run.Picture("pistol_skinned_on_the_asset", from, at, 40f);
            int withSkin = Saturated(run, "pistol_skinned_on_the_asset");
            foreach (var m in mats) if (m != null) m.SetTexture("_BaseMap", originals[m]);
            yield return run.WaitGame(0.3f);
            yield return run.Picture("pistol_asset_put_back", from, at, 40f);
            int putBack = Saturated(run, "pistol_asset_put_back");
            run.Log($"PROBE a skin on the asset: a pistol spawned after the prefab's {mats.Count} materials got the grid shows it: saturated pixels {withSkin} with it, {putBack} after it was put back");
            run.Check("4. the grid shows on a pistol spawned after the asset was changed", withSkin > putBack + 5000, $"{putBack} -> {withSkin}");
            // the asset's lifetime: every copy gone and every handle of ours released, then asked for again
            if (g != null) UnityEngine.Object.Destroy(g);
            try { h.Release(); } catch (Exception) { }
            yield return run.WaitGame(1f);
            var op = Resources.UnloadUnusedAssets();
            float t0 = Time.realtimeSinceStartup;
            while (!op.isDone && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return run.WaitGame(1f);
            ObjectHandle<GameObject> h2 = null;
            try { h2 = def.Prefab.GetHandle(); } catch (Exception e) { run.Log("PROBE the pistol's prefab again: " + e.Message); }
            string idsAfter = h2 != null && h2.Object != null ? Ids(Drawn(h2.Object).SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("_BaseMap"))) : "(not loaded)";
            run.Log($"PROBE the asset's lifetime: material objects [{idsBefore}] before, [{idsAfter}] after every copy was destroyed, the handle released, and unused assets unloaded: {(idsBefore == idsAfter ? "the same objects (the asset stayed loaded)" : "other objects (the asset was loaded again, a change to it would be gone)")}");
            try { h2?.Release(); } catch (Exception) { }
            UnityEngine.Object.Destroy(grid);
        }
    }
}
