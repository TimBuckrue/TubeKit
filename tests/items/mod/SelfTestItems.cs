// The self-test suite "items" of TubeKit's Items module. It proves for TubeKit's
// items what the original mod's lights self-test proves for its lights:
//   - a prop built from code and an attachment from an item package carry the game's components, set up as a game item;
//   - held by the right hand by its copied grab point (InteractionHand.ForceGrab), and the toggle reads the hold;
//   - the attachment snaps to the top rail of a game M4A1 spawned for the test (Attachment.TryAttach: on the rail line
//     within 1 mm, part of the gun's compound body, TubeKit's Attached event, a direct grab allowed) and detaches;
//   - the game's index click plays while the held attachment slides along the rail (a counter on
//     Attachment.PlayIndexClickSound), through the profile made from the game laser's;
//   - an inert copy has nothing that runs; no item is a saved object;
//   - a rail light from the package: Unity's sphere as a lens glow and a spot beam, both shown by its toggle, which the
//     hand holding it by its grip flips, mounted or not;
//   - the rail light in the player's storage as the game's laser, with no save naming it (SelfTestStorage.cs);
//   - Clear Everything removes a loose spawned item and keeps the attachment on a held gun;
//   - nothing is left after a scene change: items, tracked assets, and game item templates.
// The game's classes are named here only to look at what TubeKit built. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using HarmonyLib;
using TubeKit;
using UnityEngine;

namespace TubeKitItemsTest
{
    /// <summary>the mod's own behavior on an item: a switch that only works while a hand holds the item</summary>
    public class TestToggle : MonoBehaviour
    {
        public BuiltItem Item;
        public bool On;
        public int Toggles;

        void Update()
        {
            if (Item != null && Item.WasReleased(ItemButton.Secondary)) Step(true);
        }

        /// <summary>one frame of the switch: a released button toggles while held</summary>
        public void Step(bool released)
        {
            if (!released || Item == null || Item.HeldBy == null) return;
            On = !On;
            Toggles++;
        }
    }

    public partial class ItemsTestMod
    {
        const string IndoorRangeGuid = "9970b863e61673f4cb1a96a8180fdb72";
        const string GunId = "extref://footlong.base/M4A1";
        static int indexClicks;

        partial void AddSuite() => Mod.SelfTest.Suite("items", Suite, new SelfTestOptions { TimeLimitSeconds = 900f });

        static void CountClick(Attachment __instance)
        {
            if (__instance != null && __instance.GetComponents<MonoBehaviour>().Any(m => m != null && m.GetType().Name == "TubeKitItem")) indexClicks++;
        }

        static bool HasTubeKitItem(GameObject go) => go != null && go.GetComponents<MonoBehaviour>().Any(m => m != null && m.GetType().Name == "TubeKitItem");

        static string F(Vector3 v) => $"({v.x * 1000f:F1}, {v.y * 1000f:F1}, {v.z * 1000f:F1}) mm";

        IEnumerator Suite(SelfTestRun run)
        {
            // ---- the package, read at start
            run.Stage("the item package", 30f);
            run.Check("TubeKit's items work on this game build", TubeFeatures.Items.IsAvailable, TubeFeatures.Items.ToString());
            var ids = Package.Items.Select(i => i.Id).ToArray();
            run.Check("the package was read: format 1, a prop and two attachments, nothing skipped",
                      Package.Status.IsAvailable && Package.FormatVersion == 1 && ids.SequenceEqual(new[] { "TestCube", "TestRailBlock", "TestRailLight" }) && Package.Skipped.Count == 0,
                      $"{Package.Status}; format {Package.FormatVersion}; items {string.Join(", ", ids)}; skipped {Package.Skipped.Count}");
            var cubeItem = Package.Item("TestCube");
            var railItem = Package.Item("TestRailBlock");
            run.Check("package items have their kinds, stable content IDs, and VendO parts",
                      cubeItem != null && railItem != null && cubeItem.Kind == ItemKind.Prop && railItem.Kind == ItemKind.Attachment &&
                      railItem.ContentId == Mod.ContentId("Item", "TestRailBlock") && cubeItem.Vendo != null && railItem.Vendo != null &&
                      railItem.Vendo.Type == VendoItemType.Attachment && railItem.Vendo.RelatedItems.Contains("Laser_Nstar"),
                      $"{cubeItem?.ContentId}, {railItem?.ContentId}");
            if (cubeItem == null || railItem == null) yield break;

            // ---- a sandbox level of the game
            run.Stage("loading the Indoor Range", 360f);
            var indoor = ContentLoadManager.GetAssetsOfType<SceneDef>().FirstOrDefault(d => d != null && d.Guid == IndoorRangeGuid);
            run.Check("the game's Indoor Range found", indoor != null, indoor != null ? indoor.RefId.RefId : "no SceneDef with guid " + IndoorRangeGuid);
            if (indoor == null) yield break;
            yield return run.LoadLevel(indoor.RefId.RefId, 300f);
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            Vector3 fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            Vector3 front = (head != null ? head.position : Vector3.up * 1.5f) + fwd * 0.8f;
            var hand = Singleton<Player>.I != null ? Singleton<Player>.I.RightInteractionHand : null;
            run.Check("the player and the right hand are there", hand != null, hand == null ? "no player or hand" : hand.name);

            // ---- a prop from code
            run.Stage("a prop built from code", 60f);
            var glass = Mod.Items.Template("LootItem_JuiceGlass");
            yield return glass.Wait(30f);
            run.Check("a game item loaded as a template, by its short ID", glass.Status.IsAvailable && glass.Prefab != null, glass.Status.ToString());
            var mesh = Mod.Items.Track(MakeCubeMesh());
            var mat = Mod.Items.GameMaterial(new MaterialDescription { Name = "Test orange", Color = new Color(1f, 0.5f, 0.1f), Roughness = 0.5f });
            run.Check("a material on the game's standard shader", mat != null && mat.shader != null && mat.shader.name == "Shader Graphs/Footlong Standard" &&
                      mat.IsKeywordEnabled("_NORMALMAP") && mat.GetTexture("_BumpMap") != null && mat.GetTexture("_PbrMap") != null && mat.renderQueue == 2000,
                      mat == null ? "null" : $"{mat.shader?.name}; keywords {string.Join(" ", mat.shaderKeywords)}; queue {mat.renderQueue}");
            TestToggle toggle = null;
            var spec = new ItemSpec
            {
                Name = "TubeKit test box",
                MassKg = 0.7f,
                RecoilMassKg = 0.2f,
                Visuals = { new ItemVisual { Mesh = mesh, Materials = new[] { mat }, Scale = Vector3.one * 0.12f } },
                Colliders = { new ItemCollider { Shape = ColliderShape.Box, Size = Vector3.one * 0.12f, Surface = "WoodSpruce_48mm" } },
                Grab = new GrabSpec { GrabPoints = { new GrabPointSpec { Name = "Grip", CopyFrom = "LootItem_JuiceGlass" } } },
                OnBuilt = b => { toggle = b.Root.AddComponent<TestToggle>(); toggle.Item = b; },
            };
            var box = Mod.Items.Build(spec, front + Vector3.up * 0.2f, Quaternion.identity);
            run.Check("built from code", box != null && box.Root != null && box.Root.activeInHierarchy && box.Mode == ItemMode.Live && Mod.Items.Live.Contains(box), box == null ? "null" : box.Root.name);
            if (box == null) yield break;
            yield return run.WaitGame(0.3f);
            var rb = box.Body;
            var vrb = box.Root.GetComponent<VirtualRigidbody>();
            var inter = box.Root.GetComponent<Interactable>();
            var thr = box.Root.GetComponent<Throwable>();
            var gps = inter != null ? inter.GrabPoints.ToList() : new List<GrabPoint>();
            var vol = box.Root.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c => c.isTrigger && c.gameObject.layer == 7);
            var surf = box.Root.GetComponentInChildren<SurfaceMaterial>(true);
            run.Check("the game's components as a game item: body, virtual body with the item mass, interactable, throwable, grab volume, surface",
                      rb != null && Mathf.Approximately(rb.mass, 0.7f) && vrb != null && Mathf.Approximately(vrb.Mass, 0.7f) && inter != null && thr != null && thr.distantGrabbable &&
                      box.Root.GetComponent<Attachment>() == null && vol != null && surf != null && surf.Def != null && HasTubeKitItem(box.Root),
                      $"mass {rb?.mass}, virtual mass {vrb?.Mass}, interactable {inter != null}, throwable {thr != null}, grab volume {vol != null}, surface {surf?.Def?.name}");
            run.Check("the copied grab point carries the game item's hold", gps.Count == 1 && gps[0].mainPose != null && gps[0].transform.IsChildOf(box.Root.transform),
                      $"{gps.Count} grab point(s); pose {(gps.Count > 0 && gps[0].mainPose != null ? gps[0].mainPose.name : "none")}");
            run.Check("the item is not a saved object", box.Root.GetComponentInChildren<SerializableObjectRoot>(true) == null);

            // ---- held by its grab point, and the toggle reads the hold
            run.Stage("held in the hand", 60f);
            if (hand != null && inter != null && gps.Count > 0)
            {
                bool grabbed = false;
                try { hand.ForceGrab(inter, gps[0]); grabbed = true; } catch (Exception e) { run.Log("ForceGrab: " + e.Message); }
                yield return run.WaitGame(0.5f);
                run.Check("held by the right hand by its copied grab point", grabbed && hand.HoldingInteractable == inter && hand.grabInfo.grabPoint == gps[0] &&
                          box.IsHeld && box.HeldBy == HandSide.Right,
                          $"holding {(hand.HoldingInteractable != null ? hand.HoldingInteractable.name : "nothing")}; IsHeld {box.IsHeld}; HeldBy {box.HeldBy}");
                int t0 = toggle != null ? toggle.Toggles : -1;
                toggle?.Step(true);
                run.Check("the mod's toggle switches while the item is held", toggle != null && toggle.Toggles == t0 + 1 && toggle.On && !box.IsPressed(ItemButton.Secondary),
                          $"toggles {toggle?.Toggles - t0}, on {toggle?.On}");
                try { hand.ForceDrop(); } catch (Exception) { }
                yield return run.WaitGame(0.3f);
                int t1 = toggle != null ? toggle.Toggles : -1;
                toggle?.Step(true);
                run.Check("dropped: the toggle does nothing and no hand holds it", toggle != null && toggle.Toggles == t1 && !box.IsHeld && box.HeldBy == null,
                          $"toggles {toggle?.Toggles - t1}, held {box.IsHeld}");
            }
            else run.Check("held by the right hand by its copied grab point", false, "no hand, interactable, or grab point");

            // ---- the attachment from the package
            run.Stage("the attachment from the package", 60f);
            var laser = Mod.Items.Template("Laser_Nstar");
            yield return laser.Wait(30f);
            var railSpec = railItem.Spec();
            run.Check("the package item's spec, made from its files", railSpec != null && railSpec.Nodes.Count == 4 && railSpec.Attachment != null &&
                      railSpec.Nodes[0].Mesh != null && railSpec.Nodes[0].Materials.Length == 1 && railSpec.Nodes[0].Materials[0] != null && railSpec.Sounds.ContainsKey(ItemSounds.Attach),
                      railSpec == null ? "null (see the log)" : $"{railSpec.Nodes.Count} nodes, mesh {railSpec.Nodes[0].Mesh?.vertexCount} vertices");
            if (railSpec == null) yield break;
            var block = Mod.Items.Build(railSpec, front + fwd * 0.3f + Vector3.up * 0.2f, Quaternion.LookRotation(fwd));
            yield return run.WaitGame(0.3f);
            var att = block?.Root.GetComponent<Attachment>();
            var trig = att != null ? (Collider[])AccessTools.Field(typeof(Attachment), "_triggerColliders").GetValue(att) : new Collider[0];
            var rail = SceneAssetsRail();
            run.Check("an attachment set up as the game's lasers: type, one rail attach point on the 1913 rail, footprint, mount trigger",
                      att != null && (Attachment.AttachmentType)AccessTools.Field(typeof(Attachment), "_attachmentType").GetValue(att) == Attachment.AttachmentType.LaserLight &&
                      att.AttachPoints.Length == 1 && att.AttachPoints[0].Shape == AttachmentShape.Rail &&
                      Mathf.Approximately(att.AttachPoints[0].RailDimensions.x, -0.05f) && Mathf.Approximately(att.AttachPoints[0].RailDimensions.y, 0.05f) &&
                      att.AttachPoints[0].CompatibleMounts.Length == 1 && att.AttachPoints[0].CompatibleMounts[0].GetAsset() == rail &&
                      trig.Length == 1 && trig[0].isTrigger && trig[0].gameObject.layer != 0,
                      att == null ? "no Attachment" : $"points {att.AttachPoints.Length}, rail {att.AttachPoints[0].RailDimensions}, mounts {att.AttachPoints[0].CompatibleMounts.Length}, triggers {trig.Length} on layer {(trig.Length > 0 ? trig[0].gameObject.layer : -1)}");
            run.Check("its nodes and points are found by name and role", block != null && block.Node("Body") != null && block.Point(ItemRoles.Muzzle) != null &&
                      block.Point(ItemRoles.Muzzle).parent == block.Node("Body") && block.Point(ItemRoles.AttachPoint) != null);
            var blockInter = block?.Root.GetComponent<Interactable>();
            var blockGrip = blockInter != null ? blockInter.GrabPoints.FirstOrDefault() : null;
            run.Check("its grab point is copied from the game laser's _MainGrip", blockGrip != null && blockGrip.mainPose != null && laser.Prefab != null &&
                      blockGrip.mainPose == laser.Prefab.GetComponentsInChildren<GrabPoint>(true).First(g => g.name == "_MainGrip").mainPose,
                      blockGrip == null ? "none" : blockGrip.mainPose?.name);
            if (block == null || att == null) yield break;
            int attachedEvents = 0, detachedEvents = 0;
            block.Attached += (b, m) => attachedEvents++;
            block.Detached += b => detachedEvents++;

            // ---- on a game gun's rail
            run.Stage("on a gun's rail", 180f);
            GameObject gun = null;
            yield return run.Spawn(GunId, front + Vector3.up * 0.4f, g => gun = g, 60f);
            AttachmentMount mount = null;
            if (gun != null)
            {
                var grb = gun.GetComponent<Rigidbody>();
                if (grb != null) grb.isKinematic = true;
                var mounts = gun.GetComponentsInChildren<AttachmentMount>(true).Where(m => m.Mounts.Any(x => x.MountType == rail && x.IsRail)).ToList();
                mount = mounts.FirstOrDefault(m => m.name.Contains("HandguardRailTop")) ?? mounts.FirstOrDefault();
            }
            run.Check("a game M4A1 with a 1913 rail spawned for the test", gun != null && mount != null, gun == null ? "no gun" : $"{gun.name}, rail {mount?.name}");
            if (mount != null)
            {
                var mt = mount.transform;
                if (block.Body != null) block.Body.isKinematic = false;
                block.Root.transform.SetPositionAndRotation(mt.position + mt.up * 0.003f, mt.rotation);
                if (block.Body != null) { block.Body.position = block.Root.transform.position; block.Body.rotation = block.Root.transform.rotation; }
                Physics.SyncTransforms();
                bool tried = false;
                try { tried = att.TryAttach(mount); } catch (Exception e) { run.Log("TryAttach: " + e.Message); }
                yield return null;
                yield return null;
                var lp = mt.InverseTransformPoint(block.Root.transform.position);
                bool grabbable = blockGrip == null || blockGrip.CheckGrabEnabledModifiers();
                run.Check("snapped to the rail by the game's own fit: on the rail line, part of the gun, the Attached event, its grip allowed while mounted",
                          tried && att.Attached && att.AttachedMount == mount && block.IsAttached && Mathf.Abs(lp.x) < 0.001f && Mathf.Abs(lp.y) < 0.001f &&
                          block.Root.GetComponent<VirtualRigidbody>().IsCompound && attachedEvents == 1 && grabbable,
                          $"TryAttach {tried}, attached {att.Attached}, at {F(lp)} on the rail, compound {block.Root.GetComponent<VirtualRigidbody>().IsCompound}, events {attachedEvents}, grip allowed {grabbable}");
                bool det = false;
                try { det = att.Detach(); } catch (Exception e) { run.Log("Detach: " + e.Message); }
                yield return null;
                yield return null;
                run.Check("detached: off the rail, its own body again, the Detached event",
                          det && !att.Attached && !block.IsAttached && !block.Root.GetComponent<VirtualRigidbody>().IsCompound && detachedEvents == 1 && block.Body != null,
                          $"Detach {det}, attached {att.Attached}, events {detachedEvents}, body {block.Body != null}");

                // ---- the rail click while the held attachment slides along the rail
                run.Stage("the rail click", 90f);
                var used = AccessTools.Field(typeof(Attachment), "_audioAttachmentDeserialized").GetValue(att) as AudioProfileAttachment;
                run.Check("the attachment has the rail-click profile made from the game laser's", used != null && !used.IndexClick.IsNull && used.Attach.IsNull && used.Detach.IsNull,
                          used == null ? "no profile" : used.name);
                var h = new Harmony("tubekit.tests.items.clicks");
                indexClicks = 0;
                try
                {
                    h.Patch(AccessTools.Method(typeof(Attachment), "PlayIndexClickSound"), prefix: new HarmonyMethod(typeof(ItemsTestMod), nameof(CountClick)));
                }
                catch (Exception e) { run.Log("patching PlayIndexClickSound: " + e.Message); }
                if (hand != null && blockInter != null && blockGrip != null)
                {
                    try { hand.ForceGrab(blockInter, blockGrip); } catch (Exception e) { run.Log("ForceGrab: " + e.Message); }
                    yield return run.WaitGame(0.3f);
                    block.Root.transform.SetPositionAndRotation(mt.position + mt.up * 0.003f, mt.rotation);
                    Physics.SyncTransforms();
                    try { att.TryAttach(mount); } catch (Exception e) { run.Log("TryAttach while held: " + e.Message); }
                    yield return null;
                    yield return null;
                    try { att.Detach(); } catch (Exception e) { run.Log("Detach while held: " + e.Message); }
                    var grb = mount.virtualRigidbody != null ? mount.virtualRigidbody.Rigidbody : null;
                    if (grb != null)
                    {
                        var gunT = grb.transform;
                        var mLocal = Quaternion.Inverse(gunT.rotation) * mt.rotation;
                        var rotGun = block.Root.transform.rotation * Quaternion.Inverse(mLocal);
                        for (int i = 0; i <= 60; i++)
                        {
                            float along = Mathf.Lerp(-0.04f, 0.04f, i / 60f);
                            var mPos = block.Root.transform.position - (rotGun * mLocal) * Vector3.forward * along;
                            var gunPos = mPos - rotGun * (Quaternion.Inverse(gunT.rotation) * (mt.position - gunT.position));
                            grb.MoveRotation(rotGun);
                            grb.MovePosition(gunPos);
                            yield return new WaitForFixedUpdate();
                        }
                    }
                    try { hand.ForceDrop(); } catch (Exception) { }
                    // a drop over the rail snaps it on by the game's own rule: take it off again, the rail is needed later
                    yield return null;
                    if (att.Attached) try { att.Detach(false); } catch (Exception e) { run.Log("Detach after the drop: " + e.Message); }
                }
                try { h.UnpatchSelf(); } catch (Exception) { }
                run.Check("sliding the held attachment along the rail plays the game's index click", indexClicks > 0, $"{indexClicks} click(s) while sliding 8 cm");
                yield return run.WaitGame(0.3f);
            }

            // ---- inert copies
            run.Stage("inert copies", 30f);
            var copy = Mod.Items.MakeInert(block.Root);
            var inert = Mod.Items.Build(railSpec, front + Vector3.up * 2f, Quaternion.identity, ItemMode.Inert);
            yield return null;
            yield return null;
            foreach (var (what, go) in new[] { ("MakeInert", copy), ("Build inert", inert?.Root) })
            {
                var pos0 = go != null ? go.transform.position : Vector3.zero;
                yield return run.WaitGame(0.3f);
                var behaviours = go != null ? go.GetComponentsInChildren<Behaviour>(true).Length : -1;
                run.Check(what + ": renderers only, nothing that runs, it does not fall",
                          go != null && go.GetComponentsInChildren<Renderer>(true).Length > 0 && go.GetComponentsInChildren<Collider>(true).Length == 0 &&
                          go.GetComponentsInChildren<Rigidbody>(true).Length == 0 && behaviours == 0 && go.transform.position == pos0 && !Mod.Items.Live.Any(b => b.Root == go),
                          go == null ? "null" : $"renderers {go.GetComponentsInChildren<Renderer>(true).Length}, colliders {go.GetComponentsInChildren<Collider>(true).Length}, behaviours {behaviours}");
            }
            if (copy != null) Destroy(copy);
            inert?.Destroy();
            block.Destroy();          // the rail is free for the lit attachment and the spawned block
            yield return null;

            // ---- a rail light from the package: a primitive lens glow and a spot beam shown by its toggle
            run.Stage("a rail light", 90f);
            var lightItem = Package.Item("TestRailLight");
            var lightSpec = lightItem != null ? lightItem.Spec() : null;
            run.Check("the lit attachment's spec: a primitive lens, a light, and a toggle", lightSpec != null && lightSpec.Toggles.Count == 1 &&
                      lightSpec.Nodes.Any(n => n.Light != null && n.ShowWhen == "Light") && lightSpec.Nodes.Any(n => n.Name == "Lens" && n.Mesh != null),
                      lightSpec == null ? "null (see the log)" : $"{lightSpec.Nodes.Count} nodes, {lightSpec.Toggles.Count} toggle(s)");
            if (lightSpec != null)
            {
                var lit = Mod.Items.Build(lightSpec, front + fwd * 0.3f + Vector3.up * 0.2f, Quaternion.LookRotation(fwd));
                yield return run.WaitGame(0.2f);
                var beam = lit?.Node("Beam");
                var lens = lit?.Node("Lens");
                var l = beam != null ? beam.GetComponent<Light>() : null;
                var lensMat = lens != null ? lens.GetComponent<MeshRenderer>()?.sharedMaterial : null;
                run.Check("built off: the light and the lens hidden, the toggle off", lit != null && l != null && lens != null && !beam.gameObject.activeSelf &&
                          !lens.gameObject.activeSelf && !lit.IsOn("Light") && !l.isActiveAndEnabled,
                          lit == null ? "null" : $"beam active {beam?.gameObject.activeSelf}, lens active {lens?.gameObject.activeSelf}, on {lit.IsOn("Light")}");
                run.Check("the lens is Unity's sphere with a glow material", lens != null && lens.GetComponent<MeshFilter>().sharedMesh != null &&
                          lens.GetComponent<MeshFilter>().sharedMesh == Mod.Items.PrimitiveMesh(PrimitiveType.Sphere) && lensMat != null,
                          lensMat == null ? "no material" : $"{lensMat.shader?.name}, queue {lensMat.renderQueue}");
                if (lensMat != null && lensMat.renderQueue != 3000) run.Log("the lens glow is drawn opaque: the game's particle shader was not loaded in this scene");
                int toggledEvents = 0;
                string lastToggle = null;
                bool lastOn = false;
                if (lit != null) lit.Toggled += (b, n, on) => { toggledEvents++; lastToggle = n; lastOn = on; };
                bool set = lit != null && lit.SetToggle("Light", true);
                yield return null;
                run.Check("switched on: the light shines as described, the lens shows, the Toggled event", set && l != null && lens != null && lit.IsOn("Light") && beam.gameObject.activeInHierarchy &&
                          lens.gameObject.activeInHierarchy && l.isActiveAndEnabled && l.type == LightType.Spot && Mathf.Approximately(l.spotAngle, 40f) &&
                          Mathf.Abs(l.innerSpotAngle - 35.2f) < 0.01f && Mathf.Approximately(l.range, 150f) && Mathf.Approximately(l.intensity, 1f) &&
                          l.shadows == LightShadows.None && Mathf.Approximately(l.color.r, 4.5f) && toggledEvents == 1 && lastToggle == "Light" && lastOn,
                          l == null ? "no light" : $"on {lit.IsOn("Light")}, light {l.type} {l.spotAngle}/{l.innerSpotAngle} deg, range {l.range}, color {l.color}, events {toggledEvents}");
                // the button path reads the hand that holds the light by its own grip, also while it is mounted
                var litAtt = lit?.Root.GetComponent<Attachment>();
                var litInter = lit?.Root.GetComponent<Interactable>();
                var litGrip = litInter != null ? litInter.GrabPoints.FirstOrDefault() : null;
                if (mount != null && litAtt != null && hand != null && litGrip != null)
                {
                    var mt = mount.transform;
                    lit.Root.transform.SetPositionAndRotation(mt.position + mt.up * 0.003f, mt.rotation);
                    if (lit.Body != null) { lit.Body.position = lit.Root.transform.position; lit.Body.rotation = lit.Root.transform.rotation; }
                    Physics.SyncTransforms();
                    bool on = false;
                    try { on = litAtt.TryAttach(mount); } catch (Exception e) { run.Log("TryAttach: " + e.Message); }
                    // a mounted part is held through the assembly's own Interactable (Interactable.Root), as a real hand takes it
                    try { hand.ForceGrab(litInter.Root, litGrip); } catch (Exception e) { run.Log("ForceGrab: " + e.Message); }
                    yield return run.WaitGame(0.3f);
                    run.Check("mounted and held by its grip: the hand that flips its toggle is the right hand", on && litAtt.Attached && lit.IsAttached && lit.HeldBy == HandSide.Right,
                              $"attached {litAtt.Attached}, held by {lit.HeldBy}");
                    try { hand.ForceDrop(); } catch (Exception) { }
                    yield return null;
                    if (litAtt.Attached) try { litAtt.Detach(false); } catch (Exception e) { run.Log("Detach: " + e.Message); }
                }
                bool off = lit != null && lit.SetToggle("Light", false);
                yield return null;
                run.Check("switched off: the light and the lens hidden again", off && beam != null && lens != null && !lit.IsOn("Light") && !beam.gameObject.activeSelf && !lens.gameObject.activeSelf && toggledEvents == 2 && !lastOn,
                          $"events {toggledEvents}");
                var litInert = Mod.Items.Build(lightSpec, front + Vector3.up * 2.2f, Quaternion.identity, ItemMode.Inert);
                run.Check("an inert copy of the light has no light", litInert != null && litInert.Root.GetComponentsInChildren<Light>(true).Length == 0,
                          litInert == null ? "null" : $"{litInert.Root.GetComponentsInChildren<Light>(true).Length} light(s)");
                litInert?.Destroy();
                lit?.Destroy();
                yield return null;
            }

            // ---- the player's storage: the rail light as the game's laser (SelfTestStorage.cs)
            if (lightSpec != null) yield return Storage(run, lightSpec, front, fwd, gun, mount);

            // ---- Clear Everything: a loose spawned item goes, an attachment on a held gun stays
            run.Stage("Clear Everything", 120f);
            GameObject spawnedCube = null, spawnedBlock = null;
            yield return run.Spawn(cubeItem.ContentId, front + Vector3.up * 0.3f, g => spawnedCube = g, 60f);
            yield return run.Spawn(railItem.ContentId, front + fwd * 0.2f + Vector3.up * 0.3f, g => spawnedBlock = g, 60f);
            run.Check("both package items spawned through the game's spawning", spawnedCube != null && spawnedBlock != null && HasTubeKitItem(spawnedCube) && HasTubeKitItem(spawnedBlock),
                      $"cube {spawnedCube?.name}, block {spawnedBlock?.name}");
            // a game laser on the same gun is the control: whatever the game's rule says of it, it must say of ours
            GameObject gameLaser = null;
            yield return run.Spawn("extref://footlong.base/Laser_Nstar", front + fwd * 0.1f + Vector3.up * 0.3f, g => gameLaser = g, 60f);
            bool heldGun = false;
            var spawnedAtt = spawnedBlock != null ? spawnedBlock.GetComponent<Attachment>() : null;
            var laserAtt = gameLaser != null ? gameLaser.GetComponent<Attachment>() : null;
            if (gun != null && mount != null && spawnedAtt != null && hand != null)
            {
                bool attached = PutOnRail(spawnedBlock, spawnedAtt, mount, run);
                // the laser on another rail of the gun when it has one, else further along the same rail
                var otherMount = gun.GetComponentsInChildren<AttachmentMount>(true).FirstOrDefault(m => m != mount && m.Mounts.Any(x => x.MountType == rail && x.IsRail)) ?? mount;
                bool laserOn = laserAtt != null && PutOnRail(gameLaser, laserAtt, otherMount, run);
                yield return null;
                // a real hand takes an assembled gun through the assembly's own Interactable (Interactable.Root, the
                // compound body's); a ForceGrab on the gun's own Interactable is not a hold of the assembly
                var gunInter = gun.GetComponent<Interactable>();
                var gunGrip = gunInter != null ? gunInter.GrabPoints.FirstOrDefault(g => g != null && g.mainPose != null) : null;
                try { if (gunInter != null) { hand.ForceGrab(gunInter.Root, gunGrip); heldGun = true; } } catch (Exception e) { run.Log("ForceGrab the gun: " + e.Message); }
                yield return run.WaitGame(0.5f);
                bool keptOurs = false, keptGame = false;
                try { keptOurs = CompoundBodyUtility.IsPlayerWearingOrHoldingObject(spawnedBlock); } catch (Exception e) { run.Log("IsPlayerWearingOrHoldingObject: " + e.Message); }
                try { keptGame = gameLaser != null && CompoundBodyUtility.IsPlayerWearingOrHoldingObject(gameLaser); } catch (Exception e) { run.Log("IsPlayerWearingOrHoldingObject (laser): " + e.Message); }
                run.Check("control: the game's own laser on the held gun counts as held by the game's rule",
                          laserOn && laserAtt.Attached && keptGame,
                          $"laser {(gameLaser == null ? "not spawned" : $"attached {laserAtt?.Attached} to {laserAtt?.AttachedMount?.name}")}, held by the game's rule {keptGame}");
                run.Check("before clearing: the spawned block is on the rail and the game counts it as held with the gun, as its own laser",
                          attached && spawnedAtt.Attached && heldGun && hand.IsHoldingSomething && keptOurs && keptOurs == keptGame,
                          $"TryAttach {attached}, attached {spawnedAtt.Attached}, the hand holds {(hand.HoldingInteractable != null ? hand.HoldingInteractable.name : "nothing")}, held by the game's rule {keptOurs} (the laser {keptGame})");
            }
            run.ClearEverything();
            yield return null;
            yield return null;
            run.Check("Clear Everything removes the loose item and keeps the attachments on the held gun, ours and the game's",
                      spawnedCube == null && heldGun && spawnedBlock != null && spawnedAtt != null && spawnedAtt.Attached && gun != null && gameLaser != null,
                      $"cube {(spawnedCube == null ? "removed" : "left")}; block {(spawnedBlock == null ? "removed" : spawnedAtt != null && spawnedAtt.Attached ? "on the held gun" : "left loose")}; laser {(gameLaser == null ? "removed" : "kept")}; gun held {heldGun}");
            try { hand?.ForceDrop(); } catch (Exception) { }
            yield return run.WaitGame(0.3f);
            run.ClearEverything();
            yield return null;
            yield return null;
            run.Check("dropped and cleared again: the gun and its attachments are removed", spawnedBlock == null && gun == null && gameLaser == null,
                      $"block {(spawnedBlock == null ? "removed" : "left")}, laser {(gameLaser == null ? "removed" : "left")}, gun {(gun == null ? "removed" : "left")}");

            // ---- nothing left after a scene change
            run.Stage("leaving the level", 180f);
            var roots = Mod.Items.Live.Select(b => b.Root).ToList();
            var tracked = new UnityEngine.Object[] { mesh, mat };
            run.Check("items are live before leaving", roots.Count >= 1, $"{roots.Count} live");
            yield return run.ReturnToHub(120f);
            yield return null;
            run.Check("after the scene change: no item, no tracked asset, and the templates released",
                      roots.All(r => r == null) && Mod.Items.Live.Count == 0 && tracked.All(o => o == null) && glass.Prefab == null && laser.Prefab == null &&
                      !glass.Status.IsAvailable && UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(m => m != null && m.GetType().Name == "TubeKitItem") == 0,
                      $"{roots.Count(r => r != null)} item(s) left, {Mod.Items.Live.Count} live, {tracked.Count(o => o != null)} asset(s) left, glass template {glass.Status}");
        }

        /// <summary>puts an attachment on a rail by the game's own fit: placed on the rail, then Attachment.TryAttach</summary>
        static bool PutOnRail(GameObject go, Attachment att, AttachmentMount mount, SelfTestRun run)
        {
            var mt = mount.transform;
            var rb = go.GetComponent<Rigidbody>();
            go.transform.SetPositionAndRotation(mt.position + mt.up * 0.003f, mt.rotation);
            if (rb != null) { rb.position = go.transform.position; rb.rotation = go.transform.rotation; }
            Physics.SyncTransforms();
            try { return att.TryAttach(mount) && att.Attached; }
            catch (Exception e) { run.Log("TryAttach " + go.name + ": " + e.Message); return false; }
        }

        static MountTypeDef SceneAssetsRail() => ContentLoadManager.GetAssetsOfType<MountTypeDef>().FirstOrDefault(m => m != null && m.RefId.RefId == MountTypes.Picatinny);

        /// <summary>a unit cube mesh made in code, readable</summary>
        static Mesh MakeCubeMesh()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = UnityEngine.Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
            m.name = "TubeKit test cube";
            UnityEngine.Object.Destroy(tmp);
            return m;
        }
    }
}
