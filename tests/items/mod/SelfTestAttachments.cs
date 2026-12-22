// The self-test suite "attachments" of TubeKit's Items module: attachments that do more than light up, each built from
// the format 6 package beside the DLL (parts\, make_parts.py) and put on a game M4A1, and each proved the way a player
// would notice it:
//   - a laser on the bottom rail, switched by the game's own laser button (B or Y, the press read through the game's
//     Input, faked here), whose dot sits where the beam meets a target in front of the gun, and goes when it is switched
//     off; mounted and in a pocket it does what the game's own laser does (the controls);
//   - a reflex sight with the package's own reticle: drawn on the lens, on the sight's line moved only by the game's zero,
//     brighter at a higher brightness step, and as wide as the picture's size says; ours and the game's Micro T2, and our
//     holographic sight and the game's, measured the same way in the open: where the reticle is, how far it moves when
//     the eye moves 8 mm, and its second color, ours against the game's;
//   - a scope: the gun's aiming lists it (the eye pull and eye relief read that list), the game's scope camera draws its
//     picture when the head looks through it, a target is magnified by the zoom (its area grows with the zoom squared),
//     the zoom ring turns with the zoom, and the ring has a hold copied from the game scope's ring;
//   - a mount type of the package's own: a block of that type goes on a riser's mount of it, and is refused by a game
//     rail; the game's laser is refused by the riser's mount; a mount type declared in code is in the game's content;
//   - a foregrip on the bottom rail: the gun's aiming lists its grip, as for the game's foregrips;
//   - inert copies have no working part; nothing is left after leaving the level.
// The game's classes are named here only to look at what TubeKit built. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using TubeKit;
using UnityEngine;
using GameInput = Footlong.Input;

namespace TubeKitItemsTest
{
    public partial class ItemsTestMod
    {
        partial void AddPartsSuite() => Mod.SelfTest.Suite("attachments", Parts, new SelfTestOptions { TimeLimitSeconds = 1200f });

        // ------------------------------------------------------------------------------------------ the faked button
        static int pressFrame = -10;
        static GameInput.XRHand pressHand;
        static GameInput.XRKeyCode pressKey = GameInput.XRKeyCode.Secondary;

        static bool FakeButton(GameInput.XRKeyCode keyCode, GameInput.XRHand hand, ref bool __result)
        {
            if (keyCode != pressKey || hand != pressHand || Time.frameCount != pressFrame) return true;
            __result = true;
            return false;
        }

        static bool FakeButtonUp(GameInput.XRKeyCode keyCode, GameInput.XRHand hand, ref bool __result)
        {
            if (keyCode != pressKey || hand != pressHand || Time.frameCount != pressFrame + 1) return true;
            __result = true;
            return false;
        }

        /// <summary>one short press of the button, as the game's Input reports it: down one frame, up the next</summary>
        static IEnumerator Press(InteractionHand hand, GameInput.XRKeyCode key)
        {
            pressHand = hand.xrHand;
            pressKey = key;
            pressFrame = Time.frameCount + 1;
            for (int i = 0; i < 4; i++) yield return null;
            pressFrame = -10;
        }

        // ------------------------------------------------------------------------------------------ helpers
        static T Field<T>(object o, string name) => o == null ? default(T) : (T)AccessTools.Field(o.GetType(), name).GetValue(o);

        static string V(Vector3 v) => $"({v.x:F3}, {v.y:F3}, {v.z:F3})";

        /// <summary>the item's game components of a type, under its root</summary>
        static T Part<T>(BuiltItem b) where T : Component => b != null && b.Root != null ? b.Root.GetComponentInChildren<T>(true) : null;

        /// <summary>a target to aim at: a lit box of the game's standard material, its own collider on the default layer</summary>
        GameObject Target(string name, Vector3 at, Vector3 facing, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "TubeKit test target " + name;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
            go.transform.localScale = size;
            var mat = Mod.Items.GameMaterial(new MaterialDescription { Name = "Test target " + name, Color = color, Emission = color * 2f, Roughness = 0.9f });
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>a frame drawn by a camera of the test's own, read back</summary>
        static IEnumerator Render(Vector3 from, Quaternion rot, float fov, int size, Action<Color32[]> done)
        {
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "TubeKit test render" };
            rt.Create();
            var go = new GameObject("TubeKit test render camera");
            var cam = go.AddComponent<Camera>();
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.targetTexture = rt;
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 500f;
            go.transform.SetPositionAndRotation(from, rot);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var prev = RenderTexture.active;
            Color32[] px = null;
            try
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
                tex.Apply(false);
                px = tex.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                cam.targetTexture = null;
                Destroy(go);
                rt.Release();
                Destroy(rt);
                Destroy(tex);
            }
            done(px);
        }

        /// <summary>the pixels a lens adds: where the picture with it differs from the picture without it by a rule</summary>
        sealed class Blob
        {
            public int Count;
            public float X, Y, Width, Height, Sum;
            public override string ToString() => Count == 0 ? "nothing drawn" : $"{Count} px around ({X:F1}, {Y:F1}), {Width:F0} x {Height:F0} px";
        }

        static Blob Diff(Color32[] with, Color32[] without, int size, Func<Color32, Color32, float> rule, float threshold)
        {
            var b = new Blob();
            if (with == null || without == null) return b;
            int minX = size, maxX = -1, minY = size, maxY = -1;
            double sx = 0, sy = 0;
            for (int i = 0; i < with.Length; i++)
            {
                float d = rule(with[i], without[i]);
                if (d <= threshold) continue;
                int x = i % size, y = i / size;
                b.Count++;
                b.Sum += d;
                sx += x;
                sy += y;
                minX = System.Math.Min(minX, x); maxX = System.Math.Max(maxX, x); minY = System.Math.Min(minY, y); maxY = System.Math.Max(maxY, y);
            }
            if (b.Count > 0)
            {
                b.X = (float)(sx / b.Count);
                b.Y = (float)(sy / b.Count);
                b.Width = maxX - minX + 1;
                b.Height = maxY - minY + 1;
            }
            return b;
        }

        /// <summary>how much a pixel moved toward a color: the change along the color's direction, less the change across it</summary>
        static float Toward(Color32 a, Color32 b, Color c)
        {
            var d = new Vector3(a.r - b.r, a.g - b.g, a.b - b.b);
            var u = new Vector3(c.r, c.g, c.b);
            if (u.sqrMagnitude < 1e-6f) return 0f;
            u.Normalize();
            float along = Vector3.Dot(d, u);
            return along - (d - u * along).magnitude * 0.5f;
        }

        /// <summary>
        /// the reticle seen from behind the sight on its line lies at the picture's middle, moved only by the sight's zero:
        /// the game zeroes a reflex sight to the gun it is on (its base zero) and the player's windage and elevation, and
        /// draws the reticle that many degrees off the line, either way. The detail says where it is and where it may be
        /// </summary>
        static bool OnLine(Blob b, ReflexSight rs, float fov, int size, out string why)
        {
            float c = (size - 1) / 2f;
            var zero = Field<Vector2>(rs, "_baseZeroWindageElevationDegrees") + Field<Vector2>(rs, "_windageElevationDegrees");
            float perDeg = size * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float ex = Mathf.Tan(zero.x * Mathf.Deg2Rad) * perDeg, ey = Mathf.Tan(zero.y * Mathf.Deg2Rad) * perDeg;
            float dx = b.X - c, dy = b.Y - c;
            bool ok = b.Count > 0 && Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(ex)) < 1.5f && Mathf.Abs(Mathf.Abs(dy) - Mathf.Abs(ey)) < 1.5f;
            why = $"{b}; {dx:F1}, {dy:F1} px from the middle; the sight's zero {zero.x:F3}, {zero.y:F3} degrees puts it {Mathf.Abs(ex):F1}, {Mathf.Abs(ey):F1} px off";
            return ok;
        }

        static float Green(Color32 a, Color32 b) => (a.g - b.g) - System.Math.Max(0, (a.r - b.r)) * 0.5f;
        static float Red(Color32 a, Color32 b) => (a.r - b.r) - System.Math.Max(0, (a.g - b.g)) * 0.5f;
        static float Any(Color32 a, Color32 b) => System.Math.Abs(a.r - b.r) + System.Math.Abs(a.g - b.g) + System.Math.Abs(a.b - b.b);

        /// <summary>
        /// holds the gun still with its own object at a pose. A gun with attachments is a compound body: the game puts the
        /// gun and its attachments under the compound's object, which holds the rigidbody, so that object is moved (moving
        /// the gun's own object would leave its attachments behind). The body is made kinematic each time, as the game may
        /// make it again after a hand lets go
        /// </summary>
        static void Pin(GameObject gun, Vector3 pos, Quaternion rot)
        {
            if (gun == null) return;
            var vrb = gun.GetComponent<VirtualRigidbody>();
            var mover = vrb != null && vrb.IsCompound && vrb.parent != null ? vrb.parent.transform : gun.transform;
            var relRot = Quaternion.Inverse(mover.rotation) * gun.transform.rotation;
            var relPos = mover.InverseTransformPoint(gun.transform.position);
            var mRot = rot * Quaternion.Inverse(relRot);
            var mPos = pos - mRot * Vector3.Scale(relPos, mover.lossyScale);
            var rb = mover.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = true; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            mover.SetPositionAndRotation(mPos, mRot);
            if (rb != null) { rb.position = mPos; rb.rotation = mRot; }
            Physics.SyncTransforms();
        }

        /// <summary>
        /// the aiming the game fills with a gun's attached scopes and grips: the compound body's own FirearmAiming
        /// (CompoundRigidbody.UpdateInheritedComponents), not the gun's, which becomes its child
        /// </summary>
        static FirearmAiming CompoundAiming(GameObject part)
        {
            var vrb = part != null ? part.GetComponent<VirtualRigidbody>() : null;
            return vrb != null && vrb.IsCompound && vrb.parent != null ? vrb.parent.aiming : null;
        }

        /// <summary>moves the gun (kinematic) so a point of it, with a rotation, lands at a pose in the world</summary>
        static void PlaceGun(GameObject gun, Transform part, Vector3 pos, Quaternion rot)
        {
            var g = gun.transform;
            var relRot = Quaternion.Inverse(g.rotation) * part.rotation;
            var relPos = g.InverseTransformPoint(part.position);
            var gunRot = rot * Quaternion.Inverse(relRot);
            var gunPos = pos - gunRot * Vector3.Scale(relPos, g.lossyScale);
            Pin(gun, gunPos, gunRot);
        }

        /// <summary>the end of a wait: whether it was ready, after how long, and what was not ready when it was not</summary>
        sealed class Waited
        {
            public bool Ready;
            public float Seconds;
            public string NotReady = "";
            public override string ToString() => Ready ? $"ready after {Seconds:F2} s" : $"not ready after {Seconds:F1} s: {NotReady}";
        }

        /// <summary>
        /// waits until a state is ready, checked after each physics step and frame, at most a time limit in real seconds.
        /// <paramref name="each"/> runs before each check (holding a gun or a sight still). <paramref name="ready"/> returns
        /// null when ready, else what is not ready yet
        /// </summary>
        static IEnumerator Until(Func<string> ready, float seconds, Action each, Action<Waited> done)
        {
            float t0 = Time.realtimeSinceStartup;
            var w = new Waited();
            while (true)
            {
                each?.Invoke();
                string why;
                try { why = ready(); } catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
                w.Seconds = Time.realtimeSinceStartup - t0;
                if (why == null) { w.Ready = true; break; }
                w.NotReady = why;
                if (w.Seconds > seconds) break;
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            done(w);
        }

        /// <summary>holds an item still at a pose every frame and physics step while <paramref name="keep"/> is true (a loose sight being measured)</summary>
        IEnumerator HoldAt(GameObject root, Vector3 pos, Quaternion rot, Func<bool> keep)
        {
            while (root != null && keep())
            {
                var rb = root.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = true; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.position = pos; rb.rotation = rot; }
                root.transform.SetPositionAndRotation(pos, rot);
                yield return new WaitForFixedUpdate();
                if (root == null) yield break;
                root.transform.SetPositionAndRotation(pos, rot);
                yield return null;
            }
        }

        /// <summary>
        /// null when a sight draws its reticle now: a reticle set, its picture loaded, the lens drawing it with a picture, on
        /// and active, and the sight where it is held for the last 3 checks
        /// </summary>
        static string SightReady(ReflexSight rs, Renderer lens, Vector3 at, ref int still)
        {
            if (rs == null || lens == null) return "no sight or no lens";
            var cur = Field<ReflexSightReticle>(rs, "_currentReticle");
            if (cur == null) return "no reticle is set";
            var req = cur.ReticleLoadRequest;
            if (req == null || !req.Completed) return "its reticle picture is loading";
            var m = lens.sharedMaterial;
            if (m == null || !m.HasProperty("_MainTex") || m.GetTexture("_MainTex") == null) return "the lens has no reticle picture";
            if (!lens.enabled || !lens.gameObject.activeInHierarchy) return "the lens is off";
            if (Vector3.Distance(rs.transform.position, at) > 0.0005f) { still = 0; return $"the sight is {Vector3.Distance(rs.transform.position, at) * 1000f:F1} mm from where it is held"; }
            return ++still >= 3 ? null : "the sight has been still for " + still + " check(s)";
        }

        /// <summary>the object that carries the gun and its attachments: the compound body's, else the gun's own</summary>
        static Transform CompoundRoot(GameObject gun)
        {
            var vrb = gun != null ? gun.GetComponent<VirtualRigidbody>() : null;
            return vrb != null && vrb.IsCompound && vrb.parent != null ? vrb.parent.transform : gun.transform;
        }

        /// <summary>meters along a line before the first collider that is not under a root, and its name; 40 when there is none</summary>
        static float Clear(Vector3 from, Vector3 dir, Transform skip, out string what)
        {
            var hit = Physics.RaycastAll(from, dir, 40f, ~0, QueryTriggerInteraction.Ignore)
                .Where(x => x.collider != null && !x.collider.transform.IsChildOf(skip)).OrderBy(x => x.distance).FirstOrDefault();
            what = hit.collider != null ? hit.collider.name : "nothing within 40 m";
            return hit.collider != null ? hit.distance : 40f;
        }

        // ------------------------------------------------------------------------------------------ the suite
        IEnumerator Parts(SelfTestRun run)
        {
            // ---- the package and the features
            run.Stage("the parts package", 30f);
            foreach (var f in new[] { ItemFeatures.Lasers, ItemFeatures.Sights, ItemFeatures.Scopes, ItemFeatures.MountTypes, ItemFeatures.Foregrips })
                run.Check(f.Name + " works on this game build", f.IsAvailable, f.ToString());
            var ids = PartsPackage.Items.Select(i => i.Id).ToArray();
            var want = new[] { "TestLaser", "TestReflex", "TestHolo", "TestScope", "TestRiser", "TestDovetailBlock", "TestForegrip" };
            run.Check("the parts package was read: format 6, seven attachments, nothing skipped",
                      PartsPackage.Status.IsAvailable && PartsPackage.FormatVersion == 6 && ids.SequenceEqual(want) && PartsPackage.Skipped.Count == 0,
                      $"{PartsPackage.Status}; format {PartsPackage.FormatVersion}; items {string.Join(", ", ids)}; skipped {PartsPackage.Skipped.Count}");

            // ---- the mount types of the mod's own
            run.Stage("mount types of the mod's own", 30f);
            string dovetailId = Mod.ContentId("MountType", "TestDovetail");
            MountTypeDef dovetail = null, codeRail = null, picatinny = null;
            try
            {
                ExternalReference<MountTypeDef>.Create(dovetailId).TryGetAsset(out dovetail);
                if (CodeMountType != null) ExternalReference<MountTypeDef>.Create(CodeMountType).TryGetAsset(out codeRail);
                ExternalReference<MountTypeDef>.Create(MountTypes.Picatinny).TryGetAsset(out picatinny);
            }
            catch (Exception e) { run.Log("looking up the mount types: " + e.Message); }
            run.Check("the package's mount type is in the game's content under the mod's own content ID, a type of its own",
                      dovetail != null && dovetail.DisplayName == "Test Dovetail" && picatinny != null && dovetail != picatinny && dovetailId.StartsWith("extref://" + Mod.ContentModule + "/"),
                      dovetail == null ? "not found: " + dovetailId : $"{dovetailId}: {dovetail.DisplayName}, bespoke {dovetail.IsBespoke}");
            run.Check("a mount type declared in code is in the game's content too", codeRail != null && codeRail.DisplayName == "Test Code Rail" && CodeMountType == Mod.ContentId("MountType", "TestCodeRail"),
                      CodeMountType == null ? "AddMountType returned null" : codeRail == null ? "not found: " + CodeMountType : codeRail.DisplayName);
            run.Check("declaring the same mount type again gives the same type", Mod.Items.AddMountType("TestCodeRail", "Test Code Rail") == CodeMountType);

            // ---- a sandbox level and a game gun held still in front of the player
            run.Stage("loading the Indoor Range", 360f);
            var indoor = ContentLoadManager.GetAssetsOfType<SceneDef>().FirstOrDefault(d => d != null && d.Guid == IndoorRangeGuid);
            run.Check("the game's Indoor Range found", indoor != null);
            if (indoor == null) yield break;
            yield return run.LoadLevel(indoor.RefId.RefId, 300f);
            var player = Singleton<Player>.I;
            var head = player != null ? player.Head : null;
            var hand = player != null ? player.RightInteractionHand : null;
            Vector3 fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            Vector3 front = (head != null ? head.position : Vector3.up * 1.5f) + fwd * 0.8f;
            run.Check("the player, the head, and the right hand are there", head != null && hand != null);
            if (head == null || hand == null) yield break;

            // the specs, made in this level: a spec's meshes, materials, and pictures go with the scene they were made in
            var specs = new Dictionary<string, ItemSpec>();
            foreach (var id in want)
            {
                var s = PartsPackage.Item(id)?.Spec();
                if (s != null) specs[id] = s;
            }
            run.Check("each item's spec is made in the level, with its part on its node and its materials and reticle picture",
                      specs.Count == want.Length && specs.Values.All(s => s.Nodes.All(n => n.Mesh == null || (n.Materials.Length > 0 && n.Materials.All(m => m != null)))) &&
                      specs["TestLaser"].Nodes.Any(n => n.Laser != null && n.Laser.Color == new Color(0, 1, 0, 1) && n.Laser.Range == 60f) &&
                      specs["TestReflex"].Nodes.Any(n => n.ReflexSight != null && n.ReflexSight.Reticle != null && n.ReflexSight.Colors.Count == 2 && n.ReflexSight.Brightness.Count == 5) &&
                      specs["TestScope"].Nodes.Any(n => n.Scope != null && n.Scope.MinZoom == 1f && n.Scope.MaxZoom == 6f && n.Scope.Ring == "Ring" && n.Scope.Objective == "Objective") &&
                      specs["TestRiser"].Nodes.Any(n => n.Mount != null && n.Mount.Type == "own:TestDovetail"),
                      $"{specs.Count} of {want.Length} specs (see the log for the rest)");
            if (specs.Count != want.Length) yield break;

            run.Stage("a game gun", 120f);
            GameObject gun = null;
            yield return run.Spawn(GunId, front, g => gun = g, 60f);
            var homeRot = Quaternion.LookRotation(fwd);
            Pin(gun, front, homeRot);
            var gunBody = gun != null ? gun.GetComponent<Rigidbody>() : null;
            yield return run.WaitGame(0.3f);
            var rails = gun != null ? gun.GetComponentsInChildren<AttachmentMount>(true).Where(m => m.Mounts.Any(x => x.MountType == picatinny && x.IsRail)).ToList() : new List<AttachmentMount>();
            var top = rails.Where(m => m.transform.up.y > 0.7f).OrderByDescending(m => m.name.Contains("Top") ? 1 : 0).ThenByDescending(m => m.transform.position.y).FirstOrDefault();
            var bottom = rails.FirstOrDefault(m => m.transform.up.y < -0.7f);
            run.Check("a game M4A1 held still, with a top rail and a bottom rail", gun != null && gunBody != null && top != null && bottom != null,
                      gun == null ? "no gun" : $"top {top?.name}, bottom {bottom?.name}, rails {string.Join(", ", rails.Select(r => r.name + " up " + V(r.transform.up)).ToArray())}");
            if (gun == null || gunBody == null || top == null) yield break;

            var h = new Harmony("tubekit.tests.items.buttons");
            try
            {
                var down = new HarmonyMethod(typeof(ItemsTestMod), nameof(FakeButton));
                h.Patch(AccessTools.Method(typeof(GameInput), nameof(GameInput.GetButton), new[] { typeof(GameInput.XRKeyCode), typeof(GameInput.XRHand) }), prefix: down);
                h.Patch(AccessTools.Method(typeof(GameInput), nameof(GameInput.GetButtonDown), new[] { typeof(GameInput.XRKeyCode), typeof(GameInput.XRHand) }), prefix: down);
                h.Patch(AccessTools.Method(typeof(GameInput), nameof(GameInput.GetButtonUp), new[] { typeof(GameInput.XRKeyCode), typeof(GameInput.XRHand) }),
                        prefix: new HarmonyMethod(typeof(ItemsTestMod), nameof(FakeButtonUp)));
            }
            catch (Exception e) { run.Log("patching the game's Input for a press: " + e.Message); }
            try
            {
                var mid = rails.FirstOrDefault(m => m != top && m.transform.up.y > 0.7f);
                // the laser on the bottom rail: from the top rails the M4's own front sight stands in the beam
                yield return Laser(run, specs["TestLaser"], gun, bottom, mid, hand, fwd, front, homeRot);
                yield return Reflex(run, specs["TestReflex"], specs["TestHolo"], gun, top, front, fwd, homeRot);
                yield return ScopeSteps(run, specs["TestScope"], gun, top, head, front, homeRot);
                yield return Mounts(run, specs["TestRiser"], specs["TestDovetailBlock"], gun, top, bottom, dovetail, front, fwd, homeRot);
                yield return Foregrip(run, specs["TestForegrip"], gun, bottom, front, fwd, homeRot);
            }
            finally { try { h.UnpatchSelf(); } catch (Exception) { } }

            // ---- inert copies
            run.Stage("inert copies", 30f);
            foreach (var id in new[] { "TestLaser", "TestReflex", "TestScope", "TestRiser" })
            {
                var inert = Mod.Items.Build(specs[id], front + Vector3.up * 2f, Quaternion.identity, ItemMode.Inert);
                yield return null;
                int working = inert == null ? -1 : inert.Root.GetComponentsInChildren<Behaviour>(true).Length;
                run.Check($"an inert {id} has no working part and nothing that runs", inert != null && working == 0 && inert.Root.GetComponentsInChildren<Renderer>(true).Length > 0,
                          inert == null ? "null" : $"{working} behaviour(s)");
                inert?.Destroy();
            }

            // ---- nothing left after a scene change
            run.Stage("leaving the level", 180f);
            var roots = Mod.Items.Live.Select(b => b.Root).ToList();
            yield return run.ReturnToHub(120f);
            yield return null;
            run.Check("after the scene change: no item, no scope in the game's scope list, no laser",
                      roots.All(r => r == null) && Mod.Items.Live.Count == 0 && !Scope.scopes.Any(s => s != null && HasTubeKitItem(s.gameObject)) &&
                      !UnityEngine.Object.FindObjectsByType<LaserAttachment>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(l => l != null && HasTubeKitItem(l.transform.root.gameObject)),
                      $"{roots.Count(r => r != null)} item(s) left, {Mod.Items.Live.Count} live");
        }

        // ------------------------------------------------------------------------------------------ the laser
        IEnumerator Laser(SelfTestRun run, ItemSpec spec, GameObject gun, AttachmentMount top, AttachmentMount mid, InteractionHand hand, Vector3 fwd, Vector3 front, Quaternion homeRot)
        {
            run.Stage("a laser", 300f);
            var game = Mod.Items.Template("Laser_Nstar");
            yield return game.Wait(30f);
            var laser = Mod.Items.Build(spec, front + Vector3.up * 0.3f, Quaternion.LookRotation(fwd));
            yield return run.WaitGame(0.2f);
            var la = Part<LaserAttachment>(laser);
            var gameLa = game.Prefab != null ? game.Prefab.GetComponentInChildren<LaserAttachment>(true) : null;
            var line = Field<LineRenderer>(la, "laserLine");
            var dot = Field<MeshRenderer>(la, "laserEnd");
            var grip = Field<GrabPoint>(la, "laserGrabPoint");
            var inter = laser?.Root.GetComponent<Interactable>();
            var gameLine = Field<LineRenderer>(gameLa, "laserLine");
            run.Check("the game's laser on the item: the game laser's beam, its dot, its reach set by the package, the item's grip as its switch",
                      la != null && line != null && dot != null && grip != null && inter != null && inter.GrabPoints.Contains(grip) && gameLine != null &&
                      line.sharedMaterial != null && Mathf.Approximately(Field<float>(la, "laserRange"), 60f) && line.transform.IsChildOf(laser.Node("Emitter")) &&
                      Field<LayerMask>(la, "laserMask").value == Field<LayerMask>(gameLa, "laserMask").value,
                      la == null ? "no LaserAttachment" : $"line {line?.name}, dot {dot?.name}, grip {grip?.name}, range {Field<float>(la, "laserRange")}, material {line?.sharedMaterial?.name} (the game's {gameLine?.sharedMaterial?.name})");
            run.Check("it starts off: no beam, no dot", la != null && !laser.IsLaserOn && !line.enabled && !dot.enabled, la == null ? "no laser" : $"on {laser.IsLaserOn}, beam {line.enabled}, dot {dot.enabled}");
            if (la == null) { laser?.Destroy(); yield break; }

            // the game's switch: the hand holds the laser by its grip and presses B
            try { hand.ForceGrab(inter, grip); } catch (Exception e) { run.Log("ForceGrab: " + e.Message); }
            yield return run.WaitGame(0.4f);
            bool held = grip.IsBeingHeld;
            yield return Press(hand, GameInput.XRKeyCode.Secondary);
            yield return null;
            bool onByButton = laser.IsLaserOn && line.enabled;
            try { hand.ForceDrop(); } catch (Exception) { }
            yield return run.WaitGame(0.3f);
            run.Check("the game's laser button switches it on: the beam shows, and stays when the hand lets go", held && onByButton && laser.IsLaserOn && line.enabled,
                      $"held by its grip {held}, on after the press {onByButton}, on after letting go {laser.IsLaserOn}, beam {line.enabled}");

            // on the gun's top rail, the gun held still and aimed at a target 4 m ahead
            Pin(gun, front, homeRot);
            var att = laser.Root.GetComponent<Attachment>();
            bool on = PutOnRail(laser.Root, att, top, run);
            yield return null;
            Pin(gun, front, homeRot);
            var emitter = laser.Node("Emitter");
            float angle = Vector3.Angle(emitter.forward, gun.transform.forward);
            float onRail = top.transform.InverseTransformPoint(laser.Root.transform.position).y;
            run.Check("on the rail, the laser sits on it and points where the gun points", on && att.Attached && Mathf.Abs(onRail) < 0.002f && angle < 1f,
                      $"attached {att.Attached}, {onRail * 1000f:F1} mm off the rail, {angle:F2} degrees from the gun's forward");
            // a clear lane: the gun turned about up from where it pointed, to where the beam's line runs longest before the
            // first thing on it that is not the gun or the laser (the range's walls stand close on some lines)
            var gunRootT = CompoundRoot(gun);
            float bestClear = -1f;
            var bestRot = homeRot;
            for (int yaw = -80; yaw <= 80; yaw += 10)
            {
                var r = Quaternion.AngleAxis(yaw, Vector3.up) * homeRot;
                Pin(gun, front, r);
                float clear = Clear(emitter.position, emitter.forward, gunRootT, out _);
                if (clear > bestClear) { bestClear = clear; bestRot = r; }
            }
            homeRot = bestRot;
            Pin(gun, front, homeRot);
            float targetAt = Mathf.Clamp(bestClear - 1.5f, 1f, 4f);
            Clear(emitter.position, emitter.forward, gunRootT, out var firstThing);
            run.Check("a clear lane for the beam: at least 3 m before the first thing on its line", bestClear >= 3f,
                      $"{bestClear:F2} m to {firstThing}, the gun turned {Quaternion.Angle(Quaternion.LookRotation(fwd), homeRot):F0} degrees; the target at {targetAt:F2} m");
            var target = Target("laser", emitter.position + gun.transform.forward * targetAt, -gun.transform.forward, new Vector3(1.5f, 1.5f, 0.05f), new Color(0.6f, 0.6f, 0.6f));
            var mask = Field<LayerMask>(la, "laserMask");
            RaycastHit hit = default;
            bool hits = false;
            float off = -1f;
            Func<string> where = () => hits ? $"the beam meets {hit.collider.name} at {hit.distance:F3} m; the dot {(dot.enabled ? "shown" : "hidden")} {off * 1000f:F1} mm from it; the beam's end at {line.GetPosition(1).z:F3} m; the gun at {V(gun.transform.position)}" : "the beam meets nothing";
            Action measure = () =>
            {
                hits = Physics.Raycast(emitter.position, emitter.forward, out hit, 60f, mask, QueryTriggerInteraction.Ignore);
                off = hits ? Vector3.Distance(dot.transform.position, hit.point) : -1f;
            };
            // the game moves the beam and the dot in its physics step: wait (the gun held still) until they show where the
            // beam meets the target, at most 5 s, and say what did not
            Func<string> onTarget = () =>
            {
                measure();
                if (!line.enabled) return "the beam is off";
                if (!dot.enabled) return "the dot is hidden";
                if (!hits || hit.collider.gameObject != target) return hits ? "the beam meets " + hit.collider.name + ", not the target" : "the beam meets nothing";
                if (off >= 0.01f) return $"the dot is {off * 1000f:F1} mm from where the beam meets the target";
                if (Mathf.Abs(line.GetPosition(1).z - hit.distance) >= 0.02f) return $"the beam ends at {line.GetPosition(1).z:F3} m, the target is at {hit.distance:F3} m";
                return null;
            };
            Waited settled = null;
            yield return Until(onTarget, 5f, () => Pin(gun, front, homeRot), x => settled = x);
            run.Check("the dot is on the target the gun points at, where the beam meets it", settled.Ready, settled + "; " + where());
            run.Check("the beam and the dot take the package's color", line.colorGradient.colorKeys.All(k => k.color.g > 0.9f && k.color.r < 0.1f),
                      string.Join(", ", line.colorGradient.colorKeys.Select(k => k.color.ToString()).ToArray()));
            var dotAt = hits ? hit.point : emitter.position + emitter.forward * 4f;
            yield return run.Picture("laser_on", emitter.position - gun.transform.forward * 0.6f + gun.transform.right * 0.35f + Vector3.up * 0.15f, emitter.position + gun.transform.forward * 2f, 50f);
            yield return run.Picture("laser_dot", dotAt - gun.transform.forward * 1.2f + gun.transform.right * 0.4f, dotAt, 40f);

            // the target moved 1 m further: the dot follows it
            var before = dot.transform.position;
            target.transform.position += gun.transform.forward * 1f;
            Physics.SyncTransforms();
            yield return Until(() => onTarget() ?? (Vector3.Distance(before, dot.transform.position) > 0.9f ? null : "the dot has not moved yet"), 5f, () => Pin(gun, front, homeRot), x => settled = x);
            float moved = Vector3.Distance(before, dot.transform.position);
            run.Check("the target moved 1 m away: the dot moved with it", settled.Ready && moved > 0.9f && moved < 1.1f, $"moved {moved:F3} m; {settled}; " + where());

            // mounted, the hand on the grip and B: the game's laser on the gun's other rail is the control
            GameObject ctl = null;
            yield return run.Spawn("extref://footlong.base/Laser_Nstar", front + Vector3.up * 0.4f, g => ctl = g, 60f);
            var ctlAtt = ctl != null ? ctl.GetComponent<Attachment>() : null;
            var ctlLa = ctl != null ? ctl.GetComponentInChildren<LaserAttachment>(true) : null;
            var ctlGrip = Field<GrabPoint>(ctlLa, "laserGrabPoint");
            var mounted = new List<string>();
            if (mid != null && ctlAtt != null && ctlGrip != null)
            {
                foreach (var (what, attach, gp, isOn) in new[]
                         {
                             ("the game's", ctlAtt, ctlGrip, (Func<bool>)(() => Field<bool>(ctlLa, "laserEnabled"))),
                             ("ours", att, grip, (Func<bool>)(() => laser.IsLaserOn)),
                         })
                {
                    Pin(gun, front, homeRot);
                    if (!attach.Attached) PutOnRail(attach.gameObject, attach, attach == att ? top : mid, run);
                    yield return null;
                    bool before0 = isOn();
                    try { hand.ForceGrab(attach.GetComponent<Interactable>().Root, gp); } catch (Exception e) { run.Log("ForceGrab " + what + ": " + e.Message); }
                    yield return run.WaitGame(0.4f);
                    bool heldNow = gp.IsBeingHeld;
                    yield return Press(hand, GameInput.XRKeyCode.Secondary);
                    yield return null;
                    bool after0 = isOn();
                    bool still = attach.Attached;
                    try { hand.ForceDrop(); } catch (Exception) { }
                    yield return run.WaitGame(0.3f);
                    Pin(gun, front, homeRot);
                    mounted.Add($"held {heldNow}, switched {before0 != after0}, still on the rail {still}");
                }
            }
            run.Check("mounted, held by its grip, B does to our laser what it does to the game's laser on the same gun",
                      mounted.Count == 2 && mounted[0] == mounted[1],
                      mounted.Count < 2 ? $"no control: rail {mid?.name}, game laser {(ctl == null ? "not spawned" : ctlGrip == null ? "without a switch grip" : "ok")}" : "the game's: " + mounted[0] + "; ours: " + mounted[1]);
            if (ctlAtt != null && ctlAtt.Attached) try { ctlAtt.Detach(false); } catch (Exception) { }
            if (ctl != null) Destroy(ctl);
            if (!att.Attached) PutOnRail(laser.Root, att, top, run);

            bool offApi = laser.SetLaser(false);
            yield return new WaitForFixedUpdate();
            yield return null;
            run.Check("SetLaser(false) switches it off: no beam, no dot", offApi && !laser.IsLaserOn && !line.enabled && !dot.enabled, $"on {laser.IsLaserOn}, beam {line.enabled}, dot {dot.enabled}");
            Pin(gun, front, homeRot);
            target.transform.position = emitter.position + gun.transform.forward * targetAt;
            Physics.SyncTransforms();
            bool apiOn = laser.SetLaser(true);
            yield return Until(onTarget, 5f, () => Pin(gun, front, homeRot), x => settled = x);
            run.Check("SetLaser(true) switches it on as the button does, the dot on the target again",
                      apiOn && laser.IsLaserOn && settled.Ready, $"SetLaser {apiOn}, on {laser.IsLaserOn}, {settled}; " + where());
            laser.SetLaser(false);
            if (att.Attached) try { att.Detach(false); } catch (Exception e) { run.Log("Detach: " + e.Message); }
            Destroy(target);
            yield return null;

            // the player's storage, lit, against the game's own laser
            run.Stage("a laser in the player's storage", 180f);
            GameObject gameLaser = null;
            yield return run.Spawn("extref://footlong.base/Laser_Nstar", front + Vector3.up * 0.2f, g => gameLaser = g, 60f);
            var gameAtt = gameLaser != null ? gameLaser.GetComponentInChildren<LaserAttachment>(true) : null;
            var ours = laser.Root.GetComponent<Storable>();
            var theirs = gameLaser != null ? gameLaser.GetComponent<Storable>() : null;
            List<Pocket> pockets = new List<Pocket>();
            try { pockets = Singleton<Player>.I.pockets.AllPockets().Where(p => p != null && !p.virtualPocket && p.isActiveAndEnabled && !p.Occupied).ToList(); } catch (Exception e) { run.Log("the player's pockets: " + e.Message); }
            var pocket = pockets.FirstOrDefault(p => ours != null && theirs != null && p.CanStore(ours) && p.CanStore(theirs));
            run.Check("a pocket takes both lasers", ours != null && theirs != null && gameAtt != null && pocket != null, $"{pockets.Count} free pocket(s)");
            if (pocket != null && gameAtt != null)
            {
                var results = new List<string>();
                foreach (var (what, root, store, isOn, setOn) in new[]
                         {
                             ("the game's", gameLaser, theirs, (Func<bool>)(() => Field<bool>(gameAtt, "laserEnabled")),
                              (Action)(() => ((Footlong.Serialization.ISavableState)gameAtt).RestoreState(null, new LaserAttachment.SavedState { Enabled = true }))),
                             ("ours", laser.Root, ours, (Func<bool>)(() => laser.IsLaserOn), (Action)(() => laser.SetLaser(true))),
                         })
                {
                    setOn();
                    yield return new WaitForFixedUpdate();
                    var lr = root.GetComponentInChildren<LaserAttachment>(true);
                    var beam = Field<LineRenderer>(lr, "laserLine");
                    bool stored = false;
                    try { if (pocket.CanStore(store)) { pocket.Store(store, true, false, true); stored = true; } } catch (Exception e) { run.Log("Store " + what + ": " + e.Message); }
                    Waited inPocket = null;
                    yield return Until(() => !store.IsInStorage ? "not in the pocket yet" : root.activeInHierarchy ? "still out" : AccessTools.Field(typeof(Pocket), "proxyRenderer").GetValue(pocket) == null ? "the pocket has no picture yet" : null,
                                       5f, null, x => inPocket = x);
                    run.Log(what + " laser in the pocket: " + inPocket);
                    var proxy = AccessTools.Field(typeof(Pocket), "proxyRenderer").GetValue(pocket) as GameObject;
                    var beamMats = new HashSet<Material>(new Renderer[] { beam, Field<MeshRenderer>(lr, "laserEnd") }.Where(r => r != null).SelectMany(r => r.sharedMaterials).Where(m => m != null));
                    bool proxyBeam = proxy != null && proxy.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Any(m => m != null && beamMats.Contains(m)));
                    bool drawnStored = beam != null && beam.enabled && beam.gameObject.activeInHierarchy;
                    try { pocket.GrabbedPocket(hand); } catch (Exception e) { run.Log("GrabbedPocket " + what + ": " + e.Message); }
                    Waited outOf = null;
                    yield return Until(() => store.IsInStorage ? "still in the pocket" : !root.activeInHierarchy ? "not active yet" : null, 5f, null, x => outOf = x);
                    yield return new WaitForFixedUpdate();
                    run.Log(what + " laser taken out: " + outOf);
                    bool onAfter = isOn();
                    bool drawnAfter = beam != null && beam.enabled && beam.gameObject.activeInHierarchy;
                    try { hand.ForceDrop(); } catch (Exception) { }
                    yield return run.WaitGame(0.3f);
                    results.Add($"stored {stored}, beam drawn while stored {drawnStored}, beam in the pocket's picture {proxyBeam}, on after {onAfter}, beam drawn after {drawnAfter}");
                }
                run.Check("stored lit in a pocket and taken out, our laser does what the game's laser does", results.Count == 2 && results[0] == results[1],
                          "the game's: " + results.ElementAtOrDefault(0) + "; ours: " + results.ElementAtOrDefault(1));
                run.Check("while stored no beam is drawn, and the beam is back when taken out", results.Count == 2 && results[1].Contains("beam drawn while stored False") && results[1].Contains("beam drawn after True"), results.ElementAtOrDefault(1));
            }
            if (gameLaser != null) Destroy(gameLaser);
            laser.Destroy();
            yield return null;
        }

        // ------------------------------------------------------------------------------------------ the sights
        IEnumerator Reflex(SelfTestRun run, ItemSpec reflexSpec, ItemSpec holoSpec, GameObject gun, AttachmentMount top, Vector3 front, Vector3 fwd, Quaternion homeRot)
        {
            run.Stage("a reflex sight with its own reticle", 240f);
            var game = Mod.Items.Template("Reflex_MicroT2");
            yield return game.Wait(30f);
            var sight = Mod.Items.Build(reflexSpec, front + Vector3.up * 0.3f, Quaternion.LookRotation(fwd));
            yield return run.WaitGame(0.2f);
            var rs = sight?.Root.GetComponent<ReflexSight>();
            var gameRs = game.Prefab != null ? game.Prefab.GetComponentInChildren<ReflexSight>(true) : null;
            var lens = Field<MeshRenderer>(rs, "_lensRenderer");
            var gameLens = Field<MeshRenderer>(gameRs, "_lensRenderer");
            var reticles = Field<ExternalReference<ReflexSightReticle>[]>(rs, "_reticles");
            run.Check("the game's reflex sight on the item: the game sight's lens shader on the package's lens, the package's reticle, colors, and steps",
                      rs != null && lens != null && gameLens != null && lens.sharedMaterial != null && lens.sharedMaterial.shader == gameLens.sharedMaterial.shader &&
                      lens.transform.IsChildOf(sight.Node("Lens")) && reticles != null && reticles.Length == 1 &&
                      Field<Color[]>(rs, "_reticleColors").Length == 2 && Field<ReflexSight.IntensitySetting[]>(rs, "_reticleIntensities").Length == 5 &&
                      rs.IntensityIndex == 2 && rs.ColorIndex == 0,
                      rs == null ? "no ReflexSight" : $"shader {lens?.sharedMaterial?.shader?.name} (the game's {gameLens?.sharedMaterial?.shader?.name}), reticles {reticles?.Length}, color {rs.ColorIndex}, step {rs.IntensityIndex}");
            if (rs == null || lens == null) { sight?.Destroy(); yield break; }
            var att = sight.Root.GetComponent<Attachment>();
            Pin(gun, front, homeRot);
            bool on = PutOnRail(sight.Root, att, top, run);
            yield return run.WaitGame(0.3f);
            Pin(gun, front, homeRot);
            int stillMounted = 0;
            Waited mountedReady = null;
            yield return Until(() => SightReady(rs, lens, rs.transform.position, ref stillMounted), 10f, () => Pin(gun, front, homeRot), x => mountedReady = x);
            run.Log("the mounted reflex sight's reticle: " + mountedReady);
            var lt = lens.transform;
            run.Check("on the rail, its line runs along the gun", on && Vector3.Angle(lt.forward, gun.transform.forward) < 1f, $"attached {on}, {Vector3.Angle(lt.forward, gun.transform.forward):F2} degrees");

            // pictures from behind the sight, along its line: with the lens and without it
            const int size = 512;
            const float fov = 12f;
            Color32[] with = null, without = null, dim = null;
            var eye = lt.position - lt.forward * 0.12f;
            var look = Quaternion.LookRotation(lt.forward, lt.up);
            yield return Render(eye, look, fov, size, p => with = p);
            lens.enabled = false;
            yield return Render(eye, look, fov, size, p => without = p);
            lens.enabled = true;
            var dotBlob = Diff(with, without, size, Green, 40f);
            float expect = 2f * Mathf.Tan(4f * 44f / 64f * 0.5f * Mathf.Deg2Rad) / (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) * size;
            run.Check("the reticle is drawn in the package's green, once the sight said it was ready", mountedReady.Ready && dotBlob.Count > 50, dotBlob + "; the reticle " + mountedReady);
            run.Check("the reticle lies on the sight's line, moved only by the game's zero: centered from behind the sight", OnLine(dotBlob, rs, fov, size, out var lineWhy), lineWhy);
            run.Check("the reticle is the package's picture at its size: a ring 2.75 degrees across", dotBlob.Count > 0 && dotBlob.Width > expect * 0.75f && dotBlob.Width < expect * 1.25f,
                      $"{dotBlob.Width:F0} px across, {expect:F0} px expected");
            rs.SetReticleIntensity(0);
            yield return Render(eye, look, fov, size, p => dim = p);
            var dimBlob = Diff(dim, without, size, Green, 10f);
            rs.SetReticleIntensity(4);
            Color32[] bright = null;
            yield return Render(eye, look, fov, size, p => bright = p);
            var brightBlob = Diff(bright, without, size, Green, 10f);
            run.Check("a higher brightness step draws a brighter reticle", dimBlob.Sum > 0f && brightBlob.Sum > dimBlob.Sum * 1.5f, $"step 1: {dimBlob.Sum:F0}, step 5: {brightBlob.Sum:F0}");
            rs.SetReticleIntensity(2);
            rs.SetReticleColor(0);
            yield return run.Picture("reflex_sight", eye, lt.position + lt.forward * 10f, 20f);

            att.Detach(false);
            yield return null;
            // the reflex sight against the game's own, measured the same way
            yield return Control(run, sight, rs, lens, "Reflex_MicroT2", "the reflex sight", front, fwd, null);
            sight.Destroy();
            yield return null;

            // a holographic sight with the game's reticles
            run.Stage("a holographic sight with the game's reticles", 120f);
            var holo = Mod.Items.Build(holoSpec, front + Vector3.up * 0.3f, Quaternion.LookRotation(fwd));
            yield return run.WaitGame(0.2f);
            var hs = holo?.Root.GetComponent<ReflexSight>();
            var hl = Field<MeshRenderer>(hs, "_lensRenderer");
            run.Check("holographic, with the game holographic sight's reticles", hs != null && Field<bool>(hs, "_holographic") && hl != null && hl.sharedMaterial.IsKeywordEnabled("HOLOGRAPHIC") &&
                      Field<ExternalReference<ReflexSightReticle>[]>(hs, "_reticles").Length > 0, hs == null ? "no ReflexSight" : $"keywords {string.Join(" ", hl?.sharedMaterial?.shaderKeywords ?? new string[0])}");
            // the holographic sight against the game's own, measured the same way
            yield return Control(run, holo, hs, hl, "Reflex_ClassicHolosight", "the holographic sight", front, fwd, "holographic_sight");
            holo?.Destroy();
            yield return null;
        }

        // ------------------------------------------------------------------------------------------ a sight against the game's
        /// <summary>what one sight draws, seen through its lens the same way for ours and the game's</summary>
        sealed class SightLook
        {
            public Blob Behind, Side;
            public bool HasSecond, Switched;
            /// <summary>the wait for the reticle before the pictures, and how far the sight was from its spot after them</summary>
            public Waited Ready;
            public float Moved;
            public int First, Second;
            public string Note = "";
            public float ShiftX => Side.X - Behind.X;
            public float ShiftY => Side.Y - Behind.Y;
            public override string ToString() =>
                $"from behind {Behind}; from 8 mm to the side {Side}, moved {ShiftX:F1}, {ShiftY:F1} px; " +
                (HasSecond ? $"second color: {Second} px of it, {First} px of the first, switched {Switched}" : "one color") + Note;
        }

        static string PictureName(string what) => what.Replace("the ", "").Replace(' ', '_') + "_control";

        const int SightSize = 512;
        const float SightFov = 12f;

        /// <summary>
        /// The sight held still in the open (no gun, so no zero moves its reticle), facing down the range. Pictures from 12 cm
        /// behind its lens along the lens's z, with the lens drawn and not drawn; the same from 8 mm to the side; and from
        /// behind with its second color. The reticle is what the lens adds toward its color.
        /// </summary>
        IEnumerator Look(GameObject root, ReflexSight rs, Renderer lens, Vector3 spot, Vector3 fwd, Action<SightLook> done)
        {
            // held at the spot every frame and physics step while it is measured (a loose item's body is the game's, and
            // the game makes it again after a mount, so one setting does not hold it), then measured only once its reticle
            // is ready and it has been still
            var rot = Quaternion.LookRotation(fwd);
            bool holding = true;
            StartCoroutine(HoldAt(root, spot, rot, () => holding));
            int still = 0;
            Waited w = null;
            yield return Until(() => SightReady(rs, lens, spot, ref still), 10f, null, x => w = x);
            var r = new SightLook { Ready = w };
            var lt = lens.transform;
            r.Note = $"; the lens's z {Vector3.Angle(lt.forward, fwd):F1} degrees from the sight's front";
            var colors = Field<Color[]>(rs, "_reticleColors") ?? new Color[0];
            int ci = rs.ColorIndex;
            Color c1 = ci >= 0 && ci < colors.Length ? colors[ci] : Color.red;
            var look = Quaternion.LookRotation(lt.forward, lt.up);
            Color32[] with = null, without = null, sideWith = null, sideWithout = null, second = null;
            var eye = lt.position - lt.forward * 0.12f;
            var side = eye + lt.right * 0.008f;
            yield return Render(eye, look, SightFov, SightSize, p => with = p);
            yield return Render(side, look, SightFov, SightSize, p => sideWith = p);
            lens.enabled = false;
            yield return Render(eye, look, SightFov, SightSize, p => without = p);
            yield return Render(side, look, SightFov, SightSize, p => sideWithout = p);
            lens.enabled = true;
            r.Behind = Diff(with, without, SightSize, (a, b) => Toward(a, b, c1), 40f);
            // what the lens draws at all, and the lens's state, for a sight that draws nothing toward its color
            var any = Diff(with, without, SightSize, Any, 30f);
            var m = lens.sharedMaterial;
            Func<string, string> vec = n => m != null && m.HasProperty(n) ? m.GetVector(n).ToString("F3") : "-";
            r.Note += $"; all it changes {any}; lens {(lens.enabled ? "on" : "off")}, {(lens.gameObject.activeInHierarchy ? "active" : "inactive")}, at {V(lt.position)}, " +
                      $"{(m == null ? "no material" : m.name + " (" + m.shader?.name + ") keywords " + string.Join(" ", m.shaderKeywords))}, " +
                      $"_ReticlePosSize {vec("_ReticlePosSize")}, _ReticleColor {vec("_ReticleColor")}, _ReticleIntensity {(m != null && m.HasProperty("_ReticleIntensity") ? m.GetFloat("_ReticleIntensity").ToString("F3") : "-")}, " +
                      $"_SDFData {vec("_SDFData")}, color {c1}, reticle {Field<ReflexSightReticle>(rs, "_currentReticle")?.name}";
            r.Side = Diff(sideWith, sideWithout, SightSize, (a, b) => Toward(a, b, c1), 40f);
            if (colors.Length >= 2)
            {
                int ni = (ci + 1) % colors.Length;
                Color c2 = colors[ni];
                rs.SetReticleColor(ni);
                yield return Render(eye, look, SightFov, SightSize, p => second = p);
                rs.SetReticleColor(ci);
                r.HasSecond = true;
                r.Second = Diff(second, without, SightSize, (a, b) => Toward(a, b, c2), 40f).Count;
                r.First = Diff(second, without, SightSize, (a, b) => Toward(a, b, c1), 40f).Count;
                r.Switched = r.Second > 50 && r.First < r.Second / 4;
            }
            r.Moved = Vector3.Distance(root.transform.position, spot);
            holding = false;
            done(r);
        }

        /// <summary>
        /// ours and the game's sight it copies, side by side in the open and measured the same way: ours must draw its
        /// reticle where the game's draws its own (within 3 px of the picture's middle of each other), move as much when the
        /// eye moves 8 mm (within 2 px), and switch to its second color when the game's does
        /// </summary>
        IEnumerator Control(SelfTestRun run, BuiltItem ours, ReflexSight rs, Renderer lens, string gameItem, string what, Vector3 front, Vector3 fwd, string picture)
        {
            // the game item's content ID by its name or the end of its content ID, as TubeKit finds the item it copies
            var def = ContentLoadManager.GetAssetsOfType<ItemDef>().FirstOrDefault(d => d != null && (d.name == gameItem || (d.RefId.RefId ?? "").EndsWith("/" + gameItem)));
            string gameId = def != null ? def.RefId.RefId : null;
            GameObject g = null;
            if (gameId != null) yield return run.Spawn(gameId, front + Vector3.up * 0.6f, x => g = x, 60f);
            var grs = g != null ? g.GetComponentInChildren<ReflexSight>(true) : null;
            var glens = Field<MeshRenderer>(grs, "_lensRenderer");
            run.Check($"control: the game's {gameItem} is spawned with its sight", grs != null && glens != null,
                      gameId == null ? $"the game's content has no item named {gameItem}" : g == null ? $"{gameId} did not spawn (see the spawn line before)" :
                      grs == null ? $"{gameId} spawned as {g.name} with no ReflexSight" : glens == null ? $"{g.name}'s ReflexSight has no lens" : $"{gameId}: {g.name}");
            if (grs == null || glens == null || rs == null || lens == null) { if (g != null) Destroy(g); yield break; }
            var spot = front + Vector3.up * 0.35f;
            SightLook mine = null, theirs = null;
            yield return Look(g, grs, glens, spot, fwd, x => theirs = x);
            var gl = glens.transform;
            yield return run.Picture(PictureName(what) + "_game", gl.position - gl.forward * 0.12f, gl.position + gl.forward * 10f, SightFov);
            // the game's sight goes before ours is measured at the same spot: held nowhere, it would fall back through it
            Destroy(g);
            g = null;
            yield return null;
            Physics.SyncTransforms();
            yield return Look(ours.Root, rs, lens, spot, fwd, x => mine = x);
            var ol = lens.transform;
            yield return run.Picture(PictureName(what) + "_ours", ol.position - ol.forward * 0.12f, ol.position + ol.forward * 10f, SightFov);
            run.Log($"{what}, the game's {gameItem}: {theirs}");
            run.Log($"{what}, ours: {mine}");
            float c = (SightSize - 1) / 2f;
            run.Check($"{what}: ours and the game's {gameItem} were measured with their reticles ready, held still",
                      mine.Ready.Ready && theirs.Ready.Ready && mine.Moved < 0.0005f && theirs.Moved < 0.0005f,
                      $"ours {mine.Ready}, {mine.Moved * 1000f:F2} mm off its spot after; the game's {theirs.Ready}, {theirs.Moved * 1000f:F2} mm off");
            run.Check($"{what}: drawn, as the game's {gameItem} is", theirs.Behind.Count > 20 && mine.Behind.Count > 20, $"ours {mine.Behind}; the game's {theirs.Behind}");
            run.Check($"{what}: from behind its lens, its reticle is where the game's {gameItem} draws its own, within 3 px",
                      mine.Behind.Count > 20 && theirs.Behind.Count > 20 && Mathf.Abs((mine.Behind.X - c) - (theirs.Behind.X - c)) < 3f && Mathf.Abs((mine.Behind.Y - c) - (theirs.Behind.Y - c)) < 3f,
                      $"ours {mine.Behind.X - c:F1}, {mine.Behind.Y - c:F1} px from the middle; the game's {theirs.Behind.X - c:F1}, {theirs.Behind.Y - c:F1} px");
            run.Check($"{what}: with the eye 8 mm to the side, its reticle moves as the game's {gameItem}'s does, within 2 px",
                      mine.Side.Count > 20 && theirs.Side.Count > 20 && Mathf.Abs(mine.ShiftX - theirs.ShiftX) < 2f && Mathf.Abs(mine.ShiftY - theirs.ShiftY) < 2f,
                      $"ours moved {mine.ShiftX:F1}, {mine.ShiftY:F1} px ({mine.Side}); the game's {theirs.ShiftX:F1}, {theirs.ShiftY:F1} px ({theirs.Side})");
            run.Check($"{what}: switched to its second color, ours shows only its second color, and the game's {gameItem} does too when it has two",
                      (mine.HasSecond ? mine.Switched && mine.First == 0 : !theirs.HasSecond) && (!(mine.HasSecond && theirs.HasSecond) || theirs.Switched),
                      $"ours: {(mine.HasSecond ? $"{mine.Second} px of the second color, {mine.First} px of the first" : "one color")}; the game's: {(theirs.HasSecond ? $"{theirs.Second} px of the second, {theirs.First} px of the first" : "one color")}");
            if (picture != null)
            {
                var lt = lens.transform;
                yield return run.Picture(picture, lt.position - lt.forward * 0.12f, lt.position + lt.forward * 10f, 20f);
            }
            if (g != null) Destroy(g);
            yield return null;
        }

        // ------------------------------------------------------------------------------------------ the scope
        IEnumerator ScopeSteps(SelfTestRun run, ItemSpec spec, GameObject gun, AttachmentMount top, Transform head, Vector3 front, Quaternion homeRot)
        {
            run.Stage("a scope", 300f);
            var game = Mod.Items.Template("Scope_VRZ_1_6x24mm");
            yield return game.Wait(30f);
            var scope = Mod.Items.Build(spec, gun.transform.position + Vector3.up * 0.4f, gun.transform.rotation);
            yield return run.WaitGame(0.2f);
            var sc = scope?.Root.GetComponent<Scope>();
            var gameSc = game.Prefab != null ? game.Prefab.GetComponentInChildren<Scope>(true) : null;
            var wheel = scope?.Root.GetComponentInChildren<ScopeMagnificationWheel>(true);
            var ring = scope?.Node("Ring");
            var ringGrip = ring != null ? ring.GetComponentsInChildren<GrabPoint>(true).FirstOrDefault() : null;
            var gameWheel = game.Prefab != null ? game.Prefab.GetComponentInChildren<ScopeMagnificationWheel>(true) : null;
            var gameRingGrip = Field<GrabPoint[]>(gameWheel, "grabPoints")?.FirstOrDefault(g => g != null);
            run.Check("the game's scope on the item: the game scope's lens shader on the eyepiece and the objective, zoom 1x to 6x",
                      sc != null && gameSc != null && sc.lensRendererOcular != null && sc.lensRendererObjective != null &&
                      sc.lensRendererOcular.sharedMaterial.shader == gameSc.lensRendererOcular.sharedMaterial.shader &&
                      Mathf.Approximately(sc.baseMagnification, 1f) && Mathf.Abs(scope.Zoom.GetValueOrDefault() - 1f) < 0.01f && sc.ocularDiameter > 20f && sc.ocularDiameter < 30f,
                      sc == null ? "no Scope" : $"shader {sc.lensRendererOcular?.sharedMaterial?.shader?.name}, zoom {scope.Zoom}, eyepiece {sc.ocularDiameter:F1} mm, objective {sc.objectiveDiameter:F1} mm, field {sc.baseFOV:F1} degrees");
            run.Check("its zoom ring: the game's wheel on the ring, held by a copy of the game scope's ring hold",
                      wheel != null && Field<Transform>(wheel, "wheelTransform") == ring && ringGrip != null && gameRingGrip != null && ringGrip.mainPose == gameRingGrip.mainPose &&
                      Field<GrabPoint[]>(wheel, "grabPoints").Contains(ringGrip),
                      $"wheel {wheel != null}, ring hold {ringGrip?.name} (the game's {gameRingGrip?.name})");
            if (sc == null) { scope?.Destroy(); yield break; }
            var att = scope.Root.GetComponent<Attachment>();
            var gunPos = front;
            var gunRot = homeRot;
            Pin(gun, front, homeRot);
            bool on = PutOnRail(scope.Root, att, top, run);
            Waited listed = null;
            yield return Until(() => CompoundAiming(scope.Root) == null ? "the scope is in no compound body" : CompoundAiming(scope.Root).AttachedScopes.Contains(sc) ? null : "the compound body's aiming does not list it",
                               3f, () => Pin(gun, front, homeRot), x => listed = x);
            float relief = sc.GetEyeReliefOcular();
            var aiming = CompoundAiming(scope.Root);
            run.Check("on the rail, the gun's aiming (the compound body's) lists it, as the eye pull and eye relief read it", on && listed.Ready && relief > 0.02f && relief < 0.2f,
                      $"attached {on}, compound body {(aiming != null ? aiming.name : "none")}, {listed}, eye relief {relief * 1000f:F0} mm");

            // the head looks through it: the eyepiece at the eye relief in front of the head, on the head's line
            var ocular = sc.lensRendererOcular.transform;
            // the target on the line the scope looks along (its eyepiece's z through the eyepiece), before the first thing on
            // that line that is not the gun: the range's pillars stand in it further on
            PlaceGun(gun, ocular, head.position + head.forward * relief, Quaternion.LookRotation(head.forward, head.up));
            yield return null;
            Vector3 axis = ocular.forward;
            var gunRoot = gun.GetComponent<VirtualRigidbody>() is VirtualRigidbody gv && gv.IsCompound && gv.parent != null ? gv.parent.transform : gun.transform;
            var hitsOnLine = Physics.RaycastAll(ocular.position, axis, 40f, ~0, QueryTriggerInteraction.Ignore)
                .Where(x => x.collider != null && !x.collider.transform.IsChildOf(gunRoot) && !x.collider.transform.IsChildOf(scope.Root.transform)).OrderBy(x => x.distance).ToList();
            float room = hitsOnLine.Count > 0 ? hitsOnLine[0].distance : 40f;
            float dist = Mathf.Clamp(room - 0.4f, 1.5f, 15f);
            var blocked = Physics.RaycastAll(ocular.position, axis, dist, ~0, QueryTriggerInteraction.Ignore).Where(x => x.collider != null && x.collider.transform.IsChildOf(gunRoot)).Select(x => x.collider.name).ToList();
            run.Log($"the scope's line: the first thing on it {(hitsOnLine.Count > 0 ? hitsOnLine[0].collider.name + " at " + room.ToString("F2") + " m" : "none")}, the target at {dist:F2} m; the gun's colliders on the line: {(blocked.Count == 0 ? "none" : string.Join(", ", blocked.ToArray()))}");
            var target = Target("scope", ocular.position + axis * dist, -axis, new Vector3(0.12f, 0.12f, 0.02f) * (dist / 10f), new Color(1f, 0f, 1f));
            var scopeCam = Scope_ScopeCamera.instance;
            Func<int> count = () =>
            {
                var rt = scopeCam != null && scopeCam.cam != null ? scopeCam.cam.targetTexture : null;
                if (rt == null) return -1;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                var prev = RenderTexture.active;
                try
                {
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                    tex.Apply(false);
                    return tex.GetPixels32().Count(q => q.r > 140 && q.b > 140 && q.g < 110);
                }
                finally { RenderTexture.active = prev; Destroy(tex); }
            };
            int c1 = -1, c6 = -1;
            float fov1 = 0f, fov6 = 0f;
            bool rendering1 = false, rendering6 = false;
            var startRing = ring != null ? ring.localRotation : Quaternion.identity;
            for (int z = 0; z < 2; z++)
            {
                float zoom = z == 0 ? 1f : 6f;
                scope.SetZoom(zoom);
                // the game's scope camera picks its scope and sets its view in LateUpdate: wait (the gun held at the eye)
                // until it draws ours at this zoom's field of view, then until two readings of its picture agree
                Waited drawn = null, steady = null;
                Action place = () => PlaceGun(gun, ocular, head.position + head.forward * relief, Quaternion.LookRotation(head.forward, head.up));
                yield return Until(() => scopeCam == null ? "no scope camera" : !scopeCam.cam.enabled ? "the scope camera is off" : Field<Scope>(scopeCam, "scopeToRender") != sc ? "the scope camera draws another scope or none" :
                                         !sc.IsRendering ? "the scope is not drawing" : Mathf.Abs(sc.Magnification - zoom) > 0.01f ? $"the zoom is {sc.Magnification:F2}" :
                                         Mathf.Abs(scopeCam.cam.fieldOfView - sc.CameraFOVOcular) > 0.01f ? $"the camera's view is {scopeCam.cam.fieldOfView:F2} degrees, the zoom's {sc.CameraFOVOcular:F2}" : null,
                                   5f, place, x => drawn = x);
                int last = -2;
                yield return Until(() => { int k = count(); bool same = last >= 0 && System.Math.Abs(k - last) <= System.Math.Max(2, last / 50); string why = same ? null : $"the picture changed from {last} to {k} px"; last = k; return why; },
                                   3f, place, x => steady = x);
                bool rendering = drawn.Ready;
                run.Log($"the scope at {zoom:F0}x: {drawn}; the picture {steady}");
                int n = count();
                if (z == 0) { c1 = n; fov1 = scopeCam != null ? scopeCam.cam.fieldOfView : 0f; rendering1 = rendering; }
                else { c6 = n; fov6 = scopeCam != null ? scopeCam.cam.fieldOfView : 0f; rendering6 = rendering; }
                yield return run.Picture(z == 0 ? "scope_1x" : "scope_6x", head.position, head.position + head.forward * 5f, 40f);
            }
            float tanRatio = fov6 > 0f ? Mathf.Tan(fov1 * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(fov6 * 0.5f * Mathf.Deg2Rad) : 0f;
            run.Check("the game's scope camera draws its picture while the head looks through it", rendering1 && rendering6, $"at 1x {rendering1}, at 6x {rendering6}");
            run.Check("the picture's field of view narrows by the zoom: 6x is 6 times narrower than 1x", Mathf.Abs(tanRatio - 6f) < 0.3f, $"{fov1:F2} and {fov6:F2} degrees, {tanRatio:F2} times");
            run.Check("the target is magnified by the zoom: about 36 times its area at 6x", c1 > 10 && c6 > c1 * 20 && c6 < c1 * 55, $"{c1} px at 1x, {c6} px at 6x");
            float turned = ring != null ? Quaternion.Angle(startRing, ring.localRotation) : -1f;
            float turn = wheel != null ? Field<float>(wheel, "rotation") : 0f;
            float expectTurn = Quaternion.Angle(Quaternion.identity, Quaternion.AngleAxis(turn, Vector3.forward));
            run.Check("the zoom ring turned with the zoom, as far as the game scope's ring turns", ring != null && Mathf.Abs(turned - expectTurn) < 2f, $"{turned:F1} degrees, {expectTurn:F1} expected");
            Destroy(target);
            scope.SetZoom(1f);
            Pin(gun, gunPos, gunRot);
            if (att.Attached) att.Detach(false);
            scope.Destroy();
            yield return run.WaitGame(0.2f);
        }

        // ------------------------------------------------------------------------------------------ mount types
        IEnumerator Mounts(SelfTestRun run, ItemSpec riserSpec, ItemSpec blockSpec, GameObject gun, AttachmentMount top, AttachmentMount bottom, MountTypeDef dovetail, Vector3 front, Vector3 fwd, Quaternion homeRot)
        {
            run.Stage("a mount type of the mod's own", 180f);
            var riser = Mod.Items.Build(riserSpec, front + Vector3.up * 0.3f, Quaternion.LookRotation(fwd));
            var block = Mod.Items.Build(blockSpec, front + Vector3.up * 0.5f, Quaternion.LookRotation(fwd));
            yield return run.WaitGame(0.2f);
            var rAtt = riser?.Root.GetComponent<Attachment>();
            var bAtt = block?.Root.GetComponent<Attachment>();
            var own = riser != null ? riser.Root.GetComponentsInChildren<AttachmentMount>(true).FirstOrDefault() : null;
            run.Check("the riser carries a mount of the package's type on its top, on its own body", own != null && own.Mounts.Length == 1 && own.Mounts[0].MountType == dovetail && own.Mounts[0].IsRail &&
                      own.virtualRigidbody == riser.Root.GetComponent<VirtualRigidbody>() && own.transform.IsChildOf(riser.Node("Top")),
                      own == null ? "no mount" : $"{own.name}: {own.Mounts[0].MountType?.DisplayName}");
            run.Check("the block fits only that type", bAtt != null && bAtt.AttachPoints[0].CompatibleMounts.Length == 1 && bAtt.AttachPoints[0].CompatibleMounts[0].GetAsset() == dovetail);
            if (own == null || bAtt == null || rAtt == null) { riser?.Destroy(); block?.Destroy(); yield break; }
            Pin(gun, front, homeRot);
            bool riserOn = PutOnRail(riser.Root, rAtt, top, run);
            yield return run.WaitGame(0.3f);
            bool blockOn = PutOnRail(block.Root, bAtt, own, run);
            yield return run.WaitGame(0.3f);
            run.Check("the riser goes on the gun's rail, and the block goes on the riser's own mount", riserOn && blockOn && bAtt.Attached && bAtt.AttachedMount == own,
                      $"riser {riserOn}, block {blockOn}");
            yield return run.Picture("own_mount", block.Root.transform.position + gun.transform.right * 0.3f + Vector3.up * 0.1f, block.Root.transform.position, 40f);
            bAtt.Detach(false);
            yield return null;
            bool onGameRail = bottom != null && PutOnRail(block.Root, bAtt, bottom, run);
            run.Check("a game rail refuses the block", bottom != null && !onGameRail && !bAtt.Attached, $"attached {bAtt.Attached}");
            if (bAtt.Attached) bAtt.Detach(false);
            GameObject gameLaser = null;
            yield return run.Spawn("extref://footlong.base/Laser_Nstar", front + Vector3.up * 0.6f, g => gameLaser = g, 60f);
            var lAtt = gameLaser != null ? gameLaser.GetComponent<Attachment>() : null;
            bool laserOn = lAtt != null && PutOnRail(gameLaser, lAtt, own, run);
            run.Check("the riser's own mount refuses the game's laser", lAtt != null && !laserOn && !lAtt.Attached, lAtt == null ? "no game laser" : $"attached {lAtt.Attached}");
            if (lAtt != null && lAtt.Attached) lAtt.Detach(false);
            if (gameLaser != null) Destroy(gameLaser);
            if (rAtt.Attached) rAtt.Detach(false);
            riser.Destroy();
            block.Destroy();
            yield return run.WaitGame(0.2f);
        }

        // ------------------------------------------------------------------------------------------ the foregrip
        IEnumerator Foregrip(SelfTestRun run, ItemSpec spec, GameObject gun, AttachmentMount bottom, Vector3 front, Vector3 fwd, Quaternion homeRot)
        {
            run.Stage("a foregrip", 120f);
            var game = Mod.Items.Template("Foregrip_KVertForegrip");
            yield return game.Wait(30f);
            var fore = Mod.Items.Build(spec, front + Vector3.up * 0.3f, Quaternion.LookRotation(fwd));
            yield return run.WaitGame(0.2f);
            var grip = fore?.Root.GetComponent<Grip>();
            var gameGrip = game.Prefab != null ? game.Prefab.GetComponentInChildren<Grip>(true) : null;
            var gp = fore?.Root.GetComponent<Interactable>()?.GrabPoints.FirstOrDefault();
            run.Check("its grab point copied from the game's foregrip is a grip of the same kind", grip != null && gameGrip != null && grip.grabPoint == gp && grip.type == gameGrip.type &&
                      grip.allowTwoHandGrip == gameGrip.allowTwoHandGrip,
                      grip == null ? "no Grip" + (gameGrip == null ? " (and the game's foregrip has none)" : "") : $"{grip.type}, two hands {grip.allowTwoHandGrip} (the game's {gameGrip?.type})");
            if (grip == null || bottom == null) { fore?.Destroy(); yield break; }
            var att = fore.Root.GetComponent<Attachment>();
            Pin(gun, front, homeRot);
            bool on = PutOnRail(fore.Root, att, bottom, run);
            Waited listed = null;
            yield return Until(() => CompoundAiming(fore.Root) == null ? "the foregrip is in no compound body" : CompoundAiming(fore.Root).AttachedGrips.Contains(grip) ? null : "the compound body's aiming does not list its grip",
                               3f, () => Pin(gun, front, homeRot), x => listed = x);
            var aiming = CompoundAiming(fore.Root);
            run.Check("on the bottom rail, the gun's aiming (the compound body's) lists its grip, as the game's foregrips'", on && listed.Ready,
                      $"attached {on}, compound body {(aiming != null ? aiming.name : "none")}, {listed}");
            yield return run.Picture("foregrip", fore.Root.transform.position + gun.transform.right * 0.35f, fore.Root.transform.position, 45f);
            if (att.Attached) att.Detach(false);
            fore.Destroy();
            yield return null;
        }
    }
}
