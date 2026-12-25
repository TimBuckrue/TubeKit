// Suite "gloves-probe": what the research note could not settle without the game, written to the log as lines that
// start with "PROBE", in the Hub where the self-test starts. Nothing here changes the game's items.
//   1. every glove item: its worn prefab's hands (skinned meshes, vertex counts, bones), each material's shader,
//      keywords, maps, and the values of the shader's switches (_USERGBTINTMAP, _USEDETAILMAP, _USEDECALMAP)
//   2. whether the families share one bind pose: each family's first item's bind poses and right hand bones against
//      Gloves_Tactical_1's, the largest difference in millimeters
//   3. whether a replaced base map shows on each family: the family's worn gloves laid out flat, pictured as they are
//      and again with the grid texture as the base map of a copy of each material (as a skin makes it), and the
//      pixels near the grid's four colors counted in both pictures. Camo is the family the note suspects. A family whose
//      worn gloves TubeKit refuses as a template (GloveTemplates.CheckWorn: drawn by another shader than the game's
//      standard one, such as v200609's Slime gloves on Shader Graphs/Slime, which has no base map) is pictured as well,
//      and its check is the refusal and its reason instead
//   4. the pickup objects: each family's first item's prefab, its components, renderers, colliders, and size, pictured
// The checks are only that each part ran. The findings are the PROBE lines and the pictures. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitGlovesTest
{
    internal static class ProbeSuite
    {
        static readonly string[] Switches = { "_USERGBTINTMAP", "_USEDETAILMAP", "_USEDECALMAP" };

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("finding the game's gloves", 60f);
            yield return run.WaitGame(1f);
            var gloves = new List<ItemDef>();
            try
            {
                foreach (var d in ItemDb.GetItemsWithProperty<ItemWearableDef>())
                {
                    if (d == null || gloves.Contains(d) || !d.TryGetProperty<ItemWearableDef>(out var w) || w == null || w.slot != ItemWearableDef.Slot.Gloves) continue;
                    if (d.RefId.RefId != null && d.RefId.RefId.StartsWith(Kit.ModModule, StringComparison.Ordinal)) continue;
                    gloves.Add(d);
                }
            }
            catch (Exception e) { run.Log("PROBE reading the item database: " + e.GetType().Name + ": " + e.Message); }
            run.Check("the game has glove items", gloves.Count > 0, gloves.Count + " glove items");
            run.Log("PROBE " + gloves.Count + " glove items: " + string.Join(", ", gloves.Select(Tail)));

            // 1. every glove's worn prefab
            run.Stage("1. every glove's worn prefab", 300f);
            var families = new Dictionary<string, ItemDef>(StringComparer.Ordinal);
            var dumped = new HashSet<string>(StringComparer.Ordinal);
            int read = 0;
            foreach (var d in gloves)
            {
                string fam = Family(Tail(d));
                if (!families.ContainsKey(fam)) families[fam] = d;
                ObjectHandle<GameObject> h = null;
                try
                {
                    var w = d.GetProperty<ItemWearableDef>();
                    run.Log($"PROBE {Tail(d)}: family {fam}, wearMode {w.wearMode}, worn prefab guid {w.gloveWornPrefab?.AssetGuid ?? "(none)"}");
                    h = w.gloveWornPrefab.GetHandle();
                    var g = h?.Object != null ? h.Object.GetComponent<Gloves>() : null;
                    if (g == null) { run.Log($"PROBE {Tail(d)}: no Gloves on the worn prefab {(h?.Object != null ? h.Object.name : "(not loaded)")}"); continue; }
                    run.Log($"PROBE {Tail(d)}: worn prefab {h.Object.name}, Gloves type {g.GetType().Name}");
                    foreach (var hand in Gl.Both)
                    {
                        var root = g.GetRoot(hand);
                        var bones = g.GetBones(hand);
                        var smrs = root != null ? root.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0];
                        run.Log($"PROBE {Tail(d)} {Gl.Side(hand)}: root {(root != null ? root.name : "(none)")}, {bones?.Length ?? 0} bones, {smrs.Length} skinned meshes");
                        foreach (var smr in smrs)
                        {
                            var mesh = smr.sharedMesh;
                            run.Log($"PROBE {Tail(d)} {Gl.Side(hand)} {smr.name}: mesh {(mesh != null ? mesh.name : "(none)")}, {(mesh != null ? mesh.vertexCount : 0)} vertices, {(mesh != null ? mesh.subMeshCount : 0)} submeshes, readable {(mesh != null && mesh.isReadable)}, {smr.bones?.Length ?? 0} bones");
                            foreach (var m in smr.sharedMaterials)
                            {
                                run.Log($"PROBE {Tail(d)} {Gl.Side(hand)} material: {MaterialFacts(m)}");
                                // every property once per material, for the tint map mode's companions and the named gloves'
                                if (m != null && dumped.Add(m.name)) run.Log($"PROBE {Tail(d)} material {m.name} every property: {AllProperties(m)}");
                            }
                        }
                    }
                    read++;
                }
                catch (Exception e) { run.Log($"PROBE {Tail(d)}: {e.GetType().Name}: {e.Message}"); }
                finally { try { h?.Release(); } catch (Exception) { } }
                if (read % 8 == 0) yield return null;
            }
            run.Check("1. every glove's worn prefab was read", read == gloves.Count, read + " of " + gloves.Count);
            run.Log("PROBE families: " + string.Join(", ", families.Select(kv => kv.Key + " (" + Tail(kv.Value) + ")")));

            // 2. one bind pose for every family?
            run.Stage("2. the families' bind poses", 120f);
            BindPoses(run, families);

            // 3. does a replaced base map show?
            run.Stage("3. a replaced base map on each family", 600f);
            Texture grid = null;
            var mine = Kit.Def(Kit.Grid);
            if (mine != null)
            {
                ObjectHandle<GameObject> h = null;
                try
                {
                    h = mine.GetProperty<ItemWearableDef>().gloveWornPrefab.GetHandle();
                    var m = Gl.Materials(h.Object.GetComponent<Gloves>(), XRHand.Right).FirstOrDefault();
                    grid = m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                }
                catch (Exception e) { run.Log("PROBE the grid texture: " + e.Message); }
                finally { try { h?.Release(); } catch (Exception) { } }
            }
            run.Check("3. the grid texture of " + Kit.Grid + " was found", grid != null && grid.name == Kit.GridTexture, grid != null ? grid.name + " " + grid.width + " x " + grid.height : "none");
            if (grid != null)
                foreach (var kv in families)
                    yield return ShowsOn(run, kv.Key, kv.Value, grid);

            // 4. the pickup objects
            run.Stage("4. the pickup objects", 300f);
            int pickups = 0;
            var place = Place.Now();
            foreach (var kv in families)
            {
                ObjectHandle<GameObject> h = null;
                GameObject copy = null;
                try
                {
                    h = kv.Value.Prefab.GetHandle();
                    var p = h?.Object;
                    if (p == null) { run.Log($"PROBE pickup {kv.Key}: its prefab did not load"); continue; }
                    var comps = p.GetComponents<Component>().Select(c => c != null ? c.GetType().Name : "(missing)");
                    var rends = p.GetComponentsInChildren<Renderer>(true);
                    var cols = p.GetComponentsInChildren<Collider>(true);
                    run.Log($"PROBE pickup {kv.Key} ({Tail(kv.Value)}): prefab {p.name}, root components {string.Join(", ", comps)}, {rends.Length} renderers ({string.Join(", ", rends.Select(r => r.name + ":" + string.Join("+", r.sharedMaterials.Where(m => m != null).Select(m => m.name))))}), {cols.Length} colliders, Wearable {(p.GetComponent<Wearable>() != null)}, save component {(p.GetComponent<Footlong.Serialization.SerializableObjectRoot>() != null)}");
                    copy = UnityEngine.Object.Instantiate(p);
                    foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) UnityEngine.Object.DestroyImmediate(mb);
                    foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
                    copy.transform.SetPositionAndRotation(place.Table(0.5f), place.Facing);
                    var b = Gl.DrawnBounds(copy);
                    run.Log($"PROBE pickup {kv.Key}: drawn size {b.size.x * 100f:F1} x {b.size.y * 100f:F1} x {b.size.z * 100f:F1} cm");
                    pickups++;
                }
                catch (Exception e) { run.Log($"PROBE pickup {kv.Key}: {e.GetType().Name}: {e.Message}"); }
                if (copy != null)
                {
                    var b = Gl.DrawnBounds(copy);
                    float dist = Mathf.Clamp(b.extents.magnitude * 3.5f, 0.2f, 1.2f);
                    yield return Kit.LitPicture(run, "pickup_" + kv.Key, b.center - place.Fwd * dist + Vector3.up * dist * 0.4f, b.center, 35f, new[] { copy }, _ => { });
                    UnityEngine.Object.Destroy(copy);
                }
                try { h?.Release(); } catch (Exception) { }
                yield return null;
            }
            run.Check("4. each family's pickup object was read", pickups == families.Count, pickups + " of " + families.Count);
        }

        static string Tail(ItemDef d)
        {
            string id = d != null ? d.RefId.RefId ?? d.name : "(none)";
            int s = id.LastIndexOf('/');
            return s >= 0 ? id.Substring(s + 1) : id;
        }

        /// <summary>Gloves_Camo_3 is Camo, Tactical Gloves is itself, Gloves_SausageLeather_Preorder is SausageLeather_Preorder</summary>
        static string Family(string tail)
        {
            var m = Regex.Match(tail, @"^Gloves_(.+?)_\d+$");
            if (m.Success) return m.Groups[1].Value;
            return tail.StartsWith("Gloves_", StringComparison.Ordinal) ? tail.Substring(7) : tail;
        }

        /// <summary>every property of the material's shader with the material's value: floats, colors, vectors, and textures</summary>
        static string AllProperties(Material m)
        {
            var s = new List<string>();
            try
            {
                var sh = m.shader;
                for (int i = 0; sh != null && i < sh.GetPropertyCount(); i++)
                {
                    string n = sh.GetPropertyName(i);
                    switch (sh.GetPropertyType(i))
                    {
                        case UnityEngine.Rendering.ShaderPropertyType.Color: s.Add(n + "=" + m.GetColor(n)); break;
                        case UnityEngine.Rendering.ShaderPropertyType.Vector: s.Add(n + "=" + m.GetVector(n)); break;
                        case UnityEngine.Rendering.ShaderPropertyType.Texture: s.Add(n + "=" + (m.GetTexture(n) != null ? m.GetTexture(n).name : "none")); break;
                        default: s.Add(n + "=" + m.GetFloat(n).ToString("0.###")); break;
                    }
                }
            }
            catch (Exception e) { s.Add("(" + e.Message + ")"); }
            return string.Join(", ", s);
        }

        static string MaterialFacts(Material m)
        {
            if (m == null) return "(none)";
            var s = new List<string> { m.name, "shader " + (m.shader != null ? m.shader.name : "(none)"), "keywords [" + string.Join(" ", m.shaderKeywords ?? new string[0]) + "]" };
            foreach (var k in Switches) if (m.HasProperty(k)) s.Add(k + " " + m.GetFloat(k));
            if (m.HasProperty("_BaseColor")) s.Add("_BaseColor " + m.GetColor("_BaseColor"));
            if (m.HasProperty("_BumpScale")) s.Add("_BumpScale " + m.GetFloat("_BumpScale"));
            try
            {
                var sh = m.shader;
                for (int i = 0; sh != null && i < sh.GetPropertyCount(); i++)
                {
                    if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture) continue;
                    string n = sh.GetPropertyName(i);
                    var t = m.GetTexture(n);
                    if (t != null) s.Add(n + " " + t.name + " " + t.width + "x" + t.height + " scale " + m.GetTextureScale(n) + " offset " + m.GetTextureOffset(n));
                }
            }
            catch (Exception e) { s.Add("(its textures could not be read: " + e.Message + ")"); }
            return string.Join(", ", s);
        }

        static void BindPoses(SelfTestRun run, Dictionary<string, ItemDef> families)
        {
            Matrix4x4[] refPoses = null;
            Vector3[] refBones = null;
            string refName = null;
            var reference = families.Values.FirstOrDefault(d => Tail(d) == Kit.GridTemplate) ?? families.Values.FirstOrDefault();
            var order = new List<ItemDef> { reference };
            order.AddRange(families.Values.Where(d => d != reference));
            int compared = 0;
            float worst = 0f, worstBones = 0f;
            foreach (var d in order)
            {
                if (d == null) continue;
                ObjectHandle<GameObject> h = null;
                try
                {
                    h = d.GetProperty<ItemWearableDef>().gloveWornPrefab.GetHandle();
                    var g = h.Object.GetComponent<Gloves>();
                    var smr = g.GetRoot(XRHand.Right).GetComponentInChildren<SkinnedMeshRenderer>(true);
                    Matrix4x4[] poses = null;
                    try { poses = smr.sharedMesh.bindposes; } catch (Exception e) { run.Log($"PROBE bind poses of {Tail(d)} cannot be read: {e.Message}"); }
                    var bones = g.GetBones(XRHand.Right).Select(b => b != null ? b.localPosition : Vector3.zero).ToArray();
                    if (refName == null)
                    {
                        refPoses = poses;
                        refBones = bones;
                        refName = Tail(d);
                        run.Log($"PROBE bind poses: the reference is {refName}, {poses?.Length ?? 0} bind poses, {bones.Length} bones");
                        continue;
                    }
                    float poseMm = float.NaN, boneMm = 0f;
                    if (poses != null && refPoses != null && poses.Length == refPoses.Length)
                    {
                        poseMm = 0f;
                        for (int i = 0; i < poses.Length; i++)
                            for (int k = 0; k < 16; k++) poseMm = Mathf.Max(poseMm, Mathf.Abs(poses[i][k] - refPoses[i][k]) * (k >= 12 || k % 4 == 3 ? 1000f : 1f));
                    }
                    for (int i = 0; i < Mathf.Min(bones.Length, refBones.Length); i++) boneMm = Mathf.Max(boneMm, Vector3.Distance(bones[i], refBones[i]) * 1000f);
                    run.Log($"PROBE bind poses: {Tail(d)} against {refName}: {poses?.Length ?? 0} bind poses, the largest difference {(float.IsNaN(poseMm) ? "not comparable" : poseMm.ToString("F3"))} (translations in mm, rotations as matrix entries), right hand bones' local places within {boneMm:F2} mm, its mesh {(smr.sharedMesh != null ? smr.sharedMesh.name : "?")}");
                    if (float.IsNaN(poseMm) || poseMm > worst) worst = float.IsNaN(poseMm) ? float.PositiveInfinity : poseMm;
                    worstBones = Mathf.Max(worstBones, boneMm);
                    compared++;
                }
                catch (Exception e) { run.Log($"PROBE bind poses of {Tail(d)}: {e.GetType().Name}: {e.Message}"); }
                finally { try { h?.Release(); } catch (Exception) { } }
            }
            run.Log($"PROBE bind poses, every family: {compared} compared with {refName}, the largest bind pose difference {(float.IsInfinity(worst) ? "not comparable" : worst.ToString("F3"))}, bones within {worstBones:F2} mm: {(worst <= 0.01f && worstBones <= 0.1f ? "one bind pose for every family" : "the families differ")}");
            run.Check("2. every family's bind poses were compared", compared == families.Count - 1, compared + " of " + (families.Count - 1));
        }

        /// <summary>
        /// a family's gloves flat, lit, pictured three times: as they are, with the grid as the base map and nothing else
        /// changed, and with the grid as a skin makes it (the tint map mode off, GloveTemplates.Skinned). The grid's colors
        /// are counted on the hands in each, and the verdict compares each grid picture with the one as it was
        /// </summary>
        /// <summary>
        /// TubeKit's refusal of the glove's worn gloves as a template (GloveTemplates.CheckWorn on the worn prefab, as a mod's
        /// glove is checked), or null when it takes them
        /// </summary>
        static string Refused(ItemDef d, string family)
        {
            var m = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.GloveTemplates")?.GetMethod("CheckWorn",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (m == null) return "TubeKit's GloveTemplates.CheckWorn is missing";
            ObjectHandle<GameObject> h = null;
            try
            {
                h = d.GetProperty<ItemWearableDef>().gloveWornPrefab.GetHandle();
                return m.Invoke(null, new object[] { h != null ? h.Object : null, family }) as string;
            }
            catch (Exception e) { return "the check failed: " + e.GetType().Name; }
            finally { try { h?.Release(); } catch (Exception) { } }
        }

        static IEnumerator ShowsOn(SelfTestRun run, string family, ItemDef d, Texture grid)
        {
            var place = Place.Now();
            var at = place.Table(0.55f, 0f, 0.15f);
            GameObject flat = null;
            ObjectHandle<GameObject> h = null;
            string why = null;
            try { flat = Gl.Flat(d, at, place.Facing, out h, out why); }
            catch (Exception e) { why = e.Message; }
            if (flat == null) { run.Log($"PROBE base map on {family}: the gloves could not be laid out ({why})"); yield break; }
            Gl.Center(flat, at);
            string refused = Refused(d, family);
            var b = Gl.DrawnBounds(flat);
            float dist = Mathf.Clamp(b.extents.magnitude * 2.6f, 0.25f, 1.2f);
            var from = Kit.Above(b.center, place.Fwd, dist);
            var subject = new[] { flat };
            Kit.Seen asIs = null, swapped = null, skin = null;
            yield return Kit.LitPicture(run, "basemap_" + family + "_as_is", from, b.center, 35f, subject, x => asIs = x);
            var made = new List<Material>();
            var smrs = flat.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var originals = smrs.Select(r => r.sharedMaterials).ToArray();
            void Put(bool tintOff)
            {
                for (int n = 0; n < smrs.Length; n++)
                {
                    var mats = (Material[])originals[n].Clone();
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        var m = new Material(mats[i]);
                        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", grid);
                        if (tintOff)
                        {
                            if (m.HasProperty("_USERGBTINTMAP")) m.SetFloat("_USERGBTINTMAP", 0f);
                            m.DisableKeyword("_USERGBTINTMAP");
                        }
                        made.Add(m);
                        mats[i] = m;
                    }
                    smrs[n].sharedMaterials = mats;
                }
            }
            Put(false);
            yield return Kit.LitPicture(run, "basemap_" + family + "_grid_only", from, b.center, 35f, subject, x => swapped = x);
            Put(true);
            yield return Kit.LitPicture(run, "basemap_" + family + "_grid", from, b.center, 35f, subject, x => skin = x);
            bool onlyShows = swapped != null && swapped.GridOver(asIs, out int c1);
            bool skinShows = skin != null && skin.GridOver(asIs, out int c2);
            run.Log($"PROBE base map on {family} ({Tail(d)}): with only the base map replaced shows {(onlyShows ? "yes" : "no")}, as a skin makes it (tint map mode off) shows {(skinShows ? "yes" : "no")}. As is: {asIs}. Only the base map: {swapped}. As a skin: {skin}");
            if (family != "Wireframe Hands")
            {
                if (refused != null)
                    run.Check($"3. {family} is refused as a glove skin's template, as its shader has no maps a skin replaces", refused.Contains("not the game's standard shader") && !skinShows,
                              refused + ". As a skin: " + (skin != null ? skin.ToString() : "not pictured"));
                else
                    run.Check($"3. a skin's grid shows on {family}", skinShows, skin != null ? skin.ToString() : "not pictured");
            }
            foreach (var m in made) UnityEngine.Object.Destroy(m);
            Gl.Drop(flat, h);
            yield return null;
        }
    }
}
