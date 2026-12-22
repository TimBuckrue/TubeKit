// Suite "docs-gloves": the picture of item-glove-skin.md. Rail Kit's gloves (items\gloves: the page's Gloves on
// Gloves_Tactical_1, with a grid of four colors drawn by tests\gloves\make_package.py, never a game texture) put in the
// right glove slot as the wrist menu puts them there in the Indoor Range, both hands checked to draw the grid, then the
// worn pair as the game draws it laid out 1.2 m above the floor and pictured by Docs.Frame (lights of its own, a clear
// view, focus blur), with any other glove moved out of view. The package is read only for this suite (Register), so the other
// suites' VendO pictures show Rail Kit as their pages describe it. Left out of a release build.
using System;
using System.Collections;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitDocsShots
{
    internal static class DocsGloves
    {
        internal const string Suite = "docs-gloves", Id = "Gloves", Texture = "grid";
        static ItemPackage gloves;

        /// <summary>items\gloves beside the DLL, read in Awake for this suite only, and the suite</summary>
        internal static void Register(RailKitPlugin plugin)
        {
            plugin.Mod.SelfTest.Suite(Suite, Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            if (DocsCode.Suite() != Suite) return;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(plugin.Info.Location) ?? "";
                gloves = plugin.Mod.Items.LoadPackage(System.IO.Path.Combine(dir, "items", "gloves"));
                if (gloves.Status.IsAvailable) plugin.Mod.Vendo.AddPackage(gloves);
                else plugin.Mod.Log.Warning("Rail Kit cannot read its gloves (items\\gloves): " + gloves.Status.Reason);
            }
            catch (Exception e) { plugin.Mod.Log.Warning("Rail Kit's items\\gloves: " + e.Message); }
        }

        static IEnumerator Run(SelfTestRun run)
        {
            run.Check("TubeKit's gloves work on this game build", ItemFeatures.Gloves.IsAvailable, ItemFeatures.Gloves.ToString());
            var it = gloves != null ? gloves.Item(Id) : null;
            if (!run.Check("Rail Kit's Gloves are read", it != null, gloves == null ? "items\\gloves was not read" : gloves.Status.ToString())) yield break;
            // put on in the Hub, as a player does at the wrist menu there, and kept on into the Indoor Range by TubeKit:
            // put on in the Indoor Range itself, the hands stayed in the game's own gloves (run 2 of the 1.1.0 pictures)
            run.Stage("the gloves on, in the Hub", 180f);
            yield return run.WaitForHub();
            var p = Singleton<Player>.I;
            var head = p != null ? p.Head : null;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            var hp = head != null ? head.position : Vector3.up * 1.6f;
            GameObject glove = null;
            yield return run.Spawn(it.ContentId, hp + Vector3.up * 1.2f + fwd * 0.6f, g => glove = g);
            var w = glove != null ? glove.GetComponent<Wearable>() : null;
            if (!run.Check("Rail Kit's Gloves are spawned as a wearable", w != null && w.storable != null, glove != null ? glove.name : "nothing came")) yield break;
            WearableMenuSlot menu = null;
            foreach (var s in UnityEngine.Object.FindObjectsByType<WearableMenuSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s != null && s.slot == ItemWearableDef.Slot.Gloves && s.gloveHand == XRHand.Right) menu = s;
            if (menu != null) menu.Insert(w.storable);
            else p.wearableSlots.gloveRight.Store(w.storable, false);
            p.SaveCosmetics();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 10f && !(Dressed(p, XRHand.Right) && Dressed(p, XRHand.Left))) yield return null;
            run.Check("in the Hub both hands draw the gloves' grid", Dressed(p, XRHand.Right) && Dressed(p, XRHand.Left),
                      "right: " + Worn(p, XRHand.Right) + ", left: " + Worn(p, XRHand.Left));

            run.Stage("loading the Indoor Range", 480f);
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            p = Singleton<Player>.I;
            head = p != null ? p.Head : null;
            fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            hp = head != null ? head.position : Vector3.up * 1.6f;
            // 1.2 m above the floor under the player (on the desktop the head is at the floor), as TubeKit's hand suites
            var at = hp + Vector3.up * 1.2f + fwd * 0.6f;
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(hp + Vector3.up * 2f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider != null && !hit.collider.transform.IsChildOf(p.transform) && hit.distance < best)
                {
                    best = hit.distance;
                    at = hit.point + Vector3.up * 1.2f + fwd * 0.6f;
                }
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 30f && !(Dressed(p, XRHand.Right) && Dressed(p, XRHand.Left))) yield return null;
            run.Check("both hands draw the gloves' grid", Dressed(p, XRHand.Right) && Dressed(p, XRHand.Left),
                      "right: " + Worn(p, XRHand.Right) + ", left: " + Worn(p, XRHand.Left));

            // the picture: both hands of the worn gloves as the game draws them, laid out 1.2 m above the floor, through
            // Docs.Frame (its own lights, a clear view, focus blur). A glove the slot gave back (the game's default
            // Shooting Gloves of a new save) is moved out of view first
            run.Stage("the picture", 300f);
            foreach (var other in UnityEngine.Object.FindObjectsByType<Wearable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (other != null && !other.transform.IsChildOf(p.transform))
                {
                    var rb = other.GetComponent<Rigidbody>();
                    if (rb != null) rb.isKinematic = true;
                    other.transform.position = hp + Vector3.up * 60f;
                }
            Physics.SyncTransforms();
            ObjectHandle<GameObject> handle = null;
            GameObject pair = null;
            try
            {
                var def = ExternalReference<ItemDef>.Create(it.ContentId).GetAsset();
                handle = def.GetProperty<ItemWearableDef>().gloveWornPrefab.GetHandle();
                pair = UnityEngine.Object.Instantiate(handle.Object);
                pair.name = "Rail Kit Gloves (picture)";
                foreach (var mb in pair.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) UnityEngine.Object.DestroyImmediate(mb);
                foreach (var t in pair.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
                foreach (var smr in pair.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
                pair.transform.SetPositionAndRotation(at, Quaternion.LookRotation(fwd, Vector3.up));
                var bounds = new Bounds(at, Vector3.zero);
                bool any = false;
                foreach (var r in pair.GetComponentsInChildren<Renderer>()) { if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds); }
                pair.transform.position += at - bounds.center;
            }
            catch (Exception e) { run.Log("laying out the worn gloves: " + e.GetType().Name + ": " + e.Message); }
            if (run.Check("the worn gloves are laid out for the picture", pair != null))
                yield return Docs.Frame(run, "gloves_worn", new[] { pair }, -fwd, new Docs.Look { Elevation = 35f, WidthShare = 0.7f, MinShare = 0.3f });
            if (pair != null) UnityEngine.Object.Destroy(pair);
            try { handle?.Release(); } catch (Exception) { }
        }

        /// <summary>true when the hand's bound gloves draw the grid on every material</summary>
        static bool Dressed(Player p, XRHand h)
        {
            var ih = p != null ? p.GetInteractionHand(h) : null;
            var g = ih != null && ih.animator != null ? ih.animator.WearingGloves : null;
            var root = g != null ? g.GetRoot(h) : null;
            if (root == null) return false;
            bool any = false;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var m in smr.sharedMaterials)
                {
                    if (m == null) continue;
                    var t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    // the texture is named after its file in the package, with or without its folder and extension
                    if (t == null || System.IO.Path.GetFileNameWithoutExtension(t.name ?? "") != Texture) return false;
                    any = true;
                }
            return any;
        }

        /// <summary>what a hand wears, for a check's detail: the gloves' object and each material's base map</summary>
        static string Worn(Player p, XRHand h)
        {
            var ih = p != null ? p.GetInteractionHand(h) : null;
            var g = ih != null && ih.animator != null ? ih.animator.WearingGloves : null;
            var root = g != null ? g.GetRoot(h) : null;
            if (root == null) return g == null ? "no gloves bound" : g.name + ", no root for this hand";
            var names = new System.Collections.Generic.List<string>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var m in smr.sharedMaterials)
                    names.Add(m == null ? "no material" : m.name + " base map " + (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "none"));
            return g.name + ": " + string.Join("; ", names.ToArray());
        }
    }
}
