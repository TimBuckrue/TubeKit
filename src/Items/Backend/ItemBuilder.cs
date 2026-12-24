// Builds an item from an ItemSpec with the game's own components, as the original mod builds its lights: an inactive
// root, the node tree and renderers, colliders with surfaces, a grab volume,
// Rigidbody, VirtualRigidbody, Interactable, Throwable, Attachment, a Storable as the donor's (ItemStorage.cs), grab points
// copied from game items, then OnBuilt and activation. An inert copy is the node tree and renderers only.
//
// Game side: VirtualRigidbody (_mass, _isKinematic, overrideItemMass, itemMassOverride, onCreateLocalRigidbody),
// Interactable (grabAllowed, twoHandGrabAllowed, private grabPoints, AddGrabPoint), Throwable (distantGrabbable,
// canDistantGrabWhileKinematic), Attachment (_attachmentType, _triggerColliders, AttachPoints, GrabPointEnabledModifier),
// Attachment.AttachPoint (Default, Shape, RailDimensions, ThreadLength, CompatibleMounts, Point), AttachmentShape.Rail,
// LocalPoint, MountTypeDef, ExternalReference<MountTypeDef>.Create, SurfaceMaterial.Def, GrabPoint (its serialized
// fields, shape, shapeLength, shapeAllowSliding, allowHandedness, grabDistanceMul, AddGrabEnabledModifier),
// Player.Handedness. A grab point's blend settings and hand shapes: Hands\HandShapes.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal static class ItemBuilder
    {
        /// <summary>a mistake in the spec, said in one sentence</summary>
        internal sealed class SpecException : Exception
        {
            internal SpecException(string message) : base(message) { }
        }

        // ------------------------------------------------------------------------------------------ checks (Unity only)
        internal static void Check(ItemSpec spec)
        {
            if (spec == null) throw new SpecException("the spec is null");
            var names = new HashSet<string>(StringComparer.Ordinal);
            var nodes = spec.Nodes ?? new List<ItemNode>();
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                if (n == null) throw new SpecException($"Nodes[{i}] is null");
                if (string.IsNullOrEmpty(n.Name)) throw new SpecException($"Nodes[{i}] has no name");
                if (!names.Add(n.Name)) throw new SpecException($"two nodes are named {n.Name}");
                if (n.Scale.x == 0f || n.Scale.y == 0f || n.Scale.z == 0f) throw new SpecException($"node {n.Name} has a scale of 0");
            }
            var roles = new HashSet<string>(StringComparer.Ordinal);
            foreach (var n in nodes)
            {
                if (n.Parent != null && !names.Contains(n.Parent)) throw new SpecException($"node {n.Name} names the parent {n.Parent}, which is not a node of the item");
                var cur = n;
                for (int step = 0; cur?.Parent != null; step++)
                {
                    if (step > nodes.Count) throw new SpecException($"the parents of node {n.Name} make a loop");
                    cur = nodes.FirstOrDefault(x => x.Name == cur.Parent);
                }
                if (n.Role != null && !roles.Add(n.Role)) throw new SpecException($"two nodes have the role {n.Role}");
                if (n.Role == ItemRoles.MountTrigger && !(n.Colliders ?? new List<ItemCollider>()).Any(c => c != null && c.Shape == ColliderShape.Box))
                    throw new SpecException($"node {n.Name} has the mount trigger role and no box collider");
            }
            var toggles = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in spec.Toggles ?? new List<ItemToggle>())
            {
                if (t == null || string.IsNullOrEmpty(t.Name)) throw new SpecException("a toggle has no name");
                if (!toggles.Add(t.Name)) throw new SpecException($"two toggles are named {t.Name}");
            }
            foreach (var n in nodes)
            {
                if (n.ShowWhen != null && !toggles.Contains(n.ShowWhen)) throw new SpecException($"node {n.Name} is shown when {n.ShowWhen}, which is not a toggle of the item");
                var l = n.Light;
                if (l == null) continue;
                if (l.Type != LightType.Spot && l.Type != LightType.Point) throw new SpecException($"the light on node {n.Name} must be a spot or point light");
                if (!(l.Range > 0f) || l.Intensity < 0f) throw new SpecException($"the light on node {n.Name} needs a range above 0 and an intensity of 0 or more");
                if (l.Type == LightType.Spot && !(l.SpotAngle > 0f && l.SpotAngle <= 179f)) throw new SpecException($"the light on node {n.Name} needs a spot angle above 0 and at most 179");
            }
            if (spec.MassKg <= 0f || float.IsNaN(spec.MassKg)) throw new SpecException("MassKg must be above 0");
            if (spec.RecoilMassKg.HasValue && !(spec.RecoilMassKg.Value > 0f)) throw new SpecException("RecoilMassKg must be above 0");
            foreach (var gp in spec.Grab?.GrabPoints ?? new List<GrabPointSpec>())
            {
                if (gp == null) throw new SpecException("a grab point is null");
                if (string.IsNullOrEmpty(gp.CopyFrom)) throw new SpecException($"grab point {gp.Name} names no game item in CopyFrom");
                if (gp.Node != null && !names.Contains(gp.Node)) throw new SpecException($"grab point {gp.Name} names the node {gp.Node}, which is not a node of the item");
                if (gp.CopiesAround < 0 || gp.CopiesAround > 64) throw new SpecException($"grab point {gp.Name}: CopiesAround must be from 0 to 64");
            }
            AttachmentParts.Check(spec, names);
        }

        // ------------------------------------------------------------------------------------------ build
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static BuiltItem Build(TubeMod mod, ItemSpec spec, Vector3 position, Quaternion rotation, ItemMode mode)
        {
            Check(spec);
            var log = mod.Log;
            var root = new GameObject(string.IsNullOrEmpty(spec.Name) ? "Item" : spec.Name);
            root.SetActive(false);
            var state = new ItemState { Mod = mod };
            try
            {
                root.transform.SetPositionAndRotation(position, rotation);
                bool live = mode == ItemMode.Live;
                // 2. the node tree, the visuals, and the model's copy
                var made = new Dictionary<ItemNode, GameObject>();
                foreach (var n in spec.Nodes ?? new List<ItemNode>())
                {
                    var go = new GameObject(n.Name);
                    made[n] = go;
                    state.Nodes[n.Name] = go.transform;
                    if (n.Role != null) state.Roles[n.Role] = go.transform;
                }
                foreach (var kv in made)
                {
                    var n = kv.Key;
                    var parent = n.Parent != null ? state.Nodes[n.Parent] : root.transform;
                    kv.Value.transform.SetParent(parent, false);
                }
                foreach (var kv in made)
                {
                    var n = kv.Key;
                    var t = kv.Value.transform;
                    t.localPosition = n.Position;
                    t.localRotation = Norm(n.Rotation);
                    t.localScale = n.Scale;
                    if (n.Mesh != null) AddRenderer(kv.Value, n.Mesh, n.Materials, n.CastShadows, spec.Name + "/" + n.Name, log);
                    else if (n.GamePart != null) GameParts.Put(kv.Value, n.GamePart, live, log);
                }
                int vi = 0;
                foreach (var v in spec.Visuals ?? new List<ItemVisual>())
                {
                    vi++;
                    if (v == null || v.Mesh == null) { log.Warning($"{spec.Name}: visual {vi} has no mesh and was left out."); continue; }
                    var go = new GameObject(string.IsNullOrEmpty(v.Name) ? "Model" : v.Name);
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = v.Position;
                    go.transform.localRotation = Norm(v.Rotation);
                    go.transform.localScale = v.Scale;
                    AddRenderer(go, v.Mesh, v.Materials, v.CastShadows, spec.Name + "/" + go.name, log);
                    if (!state.Nodes.ContainsKey(go.name)) state.Nodes[go.name] = go.transform;
                }
                if (spec.Model != null)
                {
                    var copy = UnityEngine.Object.Instantiate(spec.Model, root.transform, false);
                    copy.name = spec.Model.name;
                    copy.SetActive(true);
                    Strip(copy, keepColliders: live);
                    if (!state.Nodes.ContainsKey(copy.name)) state.Nodes[copy.name] = copy.transform;
                }
                // lights (live items only) and toggles with the nodes that follow them
                state.Spec = spec;
                if (live)
                    foreach (var kv in made)
                        if (kv.Key.Light != null) AddLight(kv.Value, kv.Key.Light);
                foreach (var t in spec.Toggles ?? new List<ItemToggle>())
                    state.Toggles[t.Name] = new ItemState.Toggle { Spec = t, On = t.On };
                foreach (var kv in made)
                    if (kv.Key.ShowWhen != null && state.Toggles.TryGetValue(kv.Key.ShowWhen, out var tg)) tg.Shown.Add(kv.Value);
                foreach (var tg in state.Toggles.Values) ItemState.Apply(tg);
                if (live) BuildLive(mod, spec, root, state, made);
                state.Built = new BuiltItem(root, mode, spec) { State = state };
                if (spec.OnBuilt != null && !Safe.Run(log, spec.Name + ": OnBuilt", () => spec.OnBuilt(state.Built)))
                    log.Warning($"{spec.Name}: OnBuilt failed, so the item is built without what it adds.");
                if (root != null) root.SetActive(true);
                if (live && root != null) AttachmentParts.AfterWake(mod, state);
                // Storable.Awake has run and read no definition: the stand-in now (else TubeKitItem.Start sets it)
                if (root != null && root.activeInHierarchy && state.Behaviour != null && state.Behaviour.Storable != null)
                    Safe.Run(log, spec.Name + ": its storage", () => ItemStorage.Fit(state.Behaviour));
                return state.Built;
            }
            catch
            {
                if (root != null) UnityEngine.Object.Destroy(root);
                throw;
            }
        }

        internal static Quaternion Norm(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m < 1e-6f ? Quaternion.identity : new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }

        internal static void AddRenderer(GameObject go, Mesh mesh, Material[] mats, bool shadows, string what, ModLog log)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var m = mats ?? new Material[0];
            if (m.Length == 0 || m.Any(x => x == null)) log.WarningOnce("tk-nomat:" + what, $"{what}: a material is missing, so it draws in Unity's error color.");
            if (m.Length != 0 && m.Length != mesh.subMeshCount) log.WarningOnce("tk-matcount:" + what, $"{what}: {m.Length} materials for {mesh.subMeshCount} submeshes.");
            mr.sharedMaterials = m;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------------------------------ the live parts
        static void BuildLive(TubeMod mod, ItemSpec spec, GameObject root, ItemState state, Dictionary<ItemNode, GameObject> made)
        {
            var log = mod.Log;
            var rt = root.transform;
            // a pocket's picture of the item (ProxyRendererCreator, at store time) leaves out every renderer under a
            // HideInProxyRenderer: the nodes a toggle shows (a lit light's glow and beam) are not drawn in it
            foreach (var kv in made)
                if (kv.Key.ShowWhen != null && kv.Value.GetComponent<HideInProxyRenderer>() == null)
                    kv.Value.AddComponent<HideInProxyRenderer>();
            // 3. colliders on the Default layer, each with its surface; the mount trigger node's boxes kept apart
            var physical = new List<Collider>();
            var triggers = new List<Collider>();
            int ci = 0;
            foreach (var c in spec.Colliders ?? new List<ItemCollider>())
            {
                var col = AddCollider(rt, c, ci++, spec.Name, log);
                if (col != null) physical.Add(col);
            }
            foreach (var kv in made)
            {
                bool isTrigger = kv.Key.Role == ItemRoles.MountTrigger;
                int k = 0;
                foreach (var c in kv.Key.Colliders ?? new List<ItemCollider>())
                {
                    if (isTrigger)
                    {
                        if (c == null || c.Shape != ColliderShape.Box) continue;
                        var tg = new GameObject("_MountTrigger" + (k++ == 0 ? "" : " " + k)) { layer = ItemsGame.MountTriggerLayer };
                        tg.transform.SetParent(kv.Value.transform, false);
                        var b = tg.AddComponent<BoxCollider>();
                        b.isTrigger = true;
                        b.center = c.Center;
                        b.size = Abs(c.Size);
                        triggers.Add(b);
                    }
                    else
                    {
                        var col = AddCollider(kv.Value.transform, c, k++, spec.Name + "/" + kv.Key.Name, log);
                        if (col != null) physical.Add(col);
                    }
                }
            }
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                if (col != null && !col.isTrigger && !physical.Contains(col) && !triggers.Contains(col)) physical.Add(col);   // the model's
            if (physical.Count == 0) log.WarningOnce("tk-nocol:" + spec.Name, $"{spec.Name} has no colliders: it falls through the floor, and hands cannot find it.");
            var bodyBounds = ColliderBounds(rt, physical, out bool anyBody);

            // 4. a grab volume on the interaction layer
            var grab = spec.Grab;
            if (grab != null && grab.GrabVolume && anyBody)
            {
                var vgo = new GameObject("_GrabVolume") { layer = ItemsGame.InteractionTriggerLayer };
                vgo.transform.SetParent(rt, false);
                var vol = vgo.AddComponent<BoxCollider>();
                vol.isTrigger = true;
                vol.center = bodyBounds.center;
                vol.size = bodyBounds.size + Vector3.one * 0.002f;
            }

            // 5. Rigidbody (gravity before Throwable.Awake reads it)
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = spec.MassKg;
            rb.linearDamping = Mathf.Max(0f, spec.Drag);
            rb.angularDamping = Mathf.Max(0f, spec.AngularDrag);
            rb.useGravity = spec.UseGravity;
            rb.isKinematic = spec.Kinematic;

            // 6. VirtualRigidbody: the mass, the item mass a gun feels, and the body kept as asked when the game remakes it
            var vrb = root.AddComponent<VirtualRigidbody>();
            ItemsGame.VrbMass.SetValue(vrb, spec.MassKg);
            ItemsGame.VrbKinematic.SetValue(vrb, spec.Kinematic);
            ItemsGame.VrbOverride.SetValue(vrb, true);
            ItemsGame.VrbOverrideMass.SetValue(vrb, (spec.RecoilMassKg ?? spec.MassKg) * 1000f);
            float drag = rb.linearDamping, adrag = rb.angularDamping;
            bool gravity = spec.UseGravity;
            vrb.onCreateLocalRigidbody = (Action)Delegate.Combine(vrb.onCreateLocalRigidbody, (Action)(() =>
            {
                var b = vrb != null ? vrb.GetComponent<Rigidbody>() : null;
                if (b == null) return;
                b.linearDamping = drag;
                b.angularDamping = adrag;
                b.useGravity = gravity;
            }));

            // mounts on the item for other attachments, on its body (ItemMounts.cs)
            ItemMounts.Add(mod, spec, root, made);

            // 7. Interactable and Throwable (an attachment needs them even when no hand may take it)
            var att = spec.Attachment;
            Interactable inter = null;
            if (grab != null || att != null)
            {
                inter = root.AddComponent<Interactable>();
                inter.grabAllowed = grab != null;
                inter.twoHandGrabAllowed = grab != null && grab.TwoHanded;
                var thr = root.AddComponent<Throwable>();
                thr.distantGrabbable = grab != null && grab.DistanceGrab;
                thr.canDistantGrabWhileKinematic = grab != null && grab.DistanceGrabWhileKinematic;
                // it lands, holsters, and unholsters as the game item its first grab point copies (ItemImpacts)
                ItemImpacts.FromDonor(mod, spec, thr);
                state.Interactable = inter;
            }

            // 8. the attachment
            Attachment attachment = null;
            if (att != null)
            {
                attachment = root.AddComponent<Attachment>();
                state.Attachment = attachment;
                ItemsGame.AttType.SetValue(attachment, TypeOf(att.Kind));
                // the attach point: the attach point node, else Point and PointRotation, in the root's space
                var apNode = state.Point(ItemRoles.AttachPoint);
                Vector3 apPos = att.Point;
                Quaternion apRot = Norm(att.PointRotation);
                if (apNode != null)
                {
                    apPos = rt.InverseTransformPoint(apNode.position);
                    apRot = Quaternion.Inverse(rt.rotation) * apNode.rotation;
                }
                Vector2 foot;
                if (att.RailFootprint.HasValue) foot = att.RailFootprint.Value;
                else
                {
                    var drawn = DrawnBounds(rt, apPos, apRot, out bool anyDrawn);
                    foot = anyDrawn ? new Vector2(drawn.min.z, drawn.max.z) : new Vector2(-0.03f, 0.03f);
                }
                var ap = Attachment.AttachPoint.Default();
                ap.Shape = AttachmentShape.Rail;
                ap.RailDimensions = new Vector2(Mathf.Min(0f, foot.x), Mathf.Max(0f, foot.y));
                ap.ThreadLength = 0f;
                ap.CompatibleMounts = Mounts(mod, att.Mounts, spec.Name);
                ap.Point = new LocalPoint(apPos, apRot);
                attachment.AttachPoints = new[] { ap };
                // the mount trigger: the node's boxes, else MountTrigger, else a box around the colliders' bottom
                if (triggers.Count == 0)
                {
                    Bounds tb;
                    if (att.MountTrigger.HasValue) tb = att.MountTrigger.Value;
                    else if (anyBody) tb = new Bounds(new Vector3(bodyBounds.center.x, bodyBounds.min.y + 0.01f, bodyBounds.center.z),
                                                      new Vector3(bodyBounds.size.x + 0.01f, 0.03f, bodyBounds.size.z + 0.01f));
                    else tb = new Bounds(apPos + Vector3.up * 0.01f, new Vector3(0.03f, 0.03f, Mathf.Max(0.02f, foot.y - foot.x)));
                    var tg = new GameObject("_MountTrigger") { layer = ItemsGame.MountTriggerLayer };
                    tg.transform.SetParent(rt, false);
                    var b = tg.AddComponent<BoxCollider>();
                    b.isTrigger = true;
                    b.center = tb.center;
                    b.size = Abs(tb.size);
                    triggers.Add(b);
                }
                foreach (var t in triggers) t.gameObject.layer = ItemsGame.MountTriggerLayer;
                ItemsGame.AttTriggers.SetValue(attachment, triggers.ToArray());
            }
            else if (triggers.Count > 0) log.WarningOnce("tk-trignoatt:" + spec.Name, $"{spec.Name}: a mount trigger node on an item that is not an attachment does nothing.");

            // the item's own component
            var item = root.AddComponent<TubeKitItem>();
            item.State = state;
            item.Spec = spec;
            item.Att = attachment;
            item.Inter = inter;
            state.Behaviour = item;
            if (att != null && !string.IsNullOrEmpty(att.RailSoundsFrom)) item.RailTemplate = SceneAssets.Template(att.RailSoundsFrom);

            // pockets, quick belt slots, and storage grids take it as the game item its first grab point copies
            if (grab != null && inter != null && ItemStorage.Status.IsAvailable)
                Safe.Run(log, spec.Name + ": its storage", () => ItemStorage.Add(mod, spec, item, bodyBounds, anyBody));

            // 9. grab points, before activation where the template is loaded, else when it loads. An item with working
            // parts waits for every game item it copies, so its lasers, sights, and rings are set up before it wakes
            bool parts = AttachmentParts.Has(spec);
            if (parts) AttachmentParts.WaitDonors(mod, spec);
            if (grab != null && inter != null)
                foreach (var gs in grab.GrabPoints ?? new List<GrabPointSpec>())
                {
                    var e = SceneAssets.Template(gs.CopyFrom);
                    if (e.Done) AddGrab(mod, spec, item, gs, e, beforeActivation: true);
                    else
                    {
                        var g = gs;
                        e.WhenDone.Add(() =>
                        {
                            if (item != null) Safe.Run(mod.Log, spec.Name + ": adding the grab point " + g.Name, () => AddGrab(mod, spec, item, g, e, beforeActivation: false));
                        });
                    }
                }

            // 10. the working parts: lasers, sights, scopes (AttachmentParts.cs)
            if (parts) AttachmentParts.Add(mod, spec, root, state, made, item);
        }

        /// <summary>a light as the original mod's lights make H3VR's: Unity's light in the game's pipeline, shadows off by default</summary>
        internal static void AddLight(GameObject go, ItemLight l)
        {
            var light = go.AddComponent<Light>();
            light.type = l.Type == LightType.Point ? LightType.Point : LightType.Spot;
            light.color = new Color(l.Color.r, l.Color.g, l.Color.b, 1f);
            light.intensity = Mathf.Max(0f, l.Intensity);
            light.range = Mathf.Max(0.01f, l.Range);
            if (light.type == LightType.Spot)
            {
                light.spotAngle = Mathf.Clamp(l.SpotAngle, 1f, 179f);
                light.innerSpotAngle = Mathf.Clamp(l.InnerSpotAngle ?? light.spotAngle * 0.6f, 0f, light.spotAngle);
            }
            light.shadows = l.Shadows ? LightShadows.Soft : LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static Attachment.AttachmentType TypeOf(AttachmentKind k)
        {
            switch (k)
            {
                case AttachmentKind.LaserLight: return Attachment.AttachmentType.LaserLight;
                case AttachmentKind.Optic: return Attachment.AttachmentType.Sight;
                case AttachmentKind.Grip: return Attachment.AttachmentType.Grip;
                case AttachmentKind.Muzzle: return Attachment.AttachmentType.Muzzle;
                default: return Attachment.AttachmentType.Generic;
            }
        }

        static ExternalReference<MountTypeDef>[] Mounts(TubeMod mod, IList<string> ids, string item)
        {
            var list = new List<ExternalReference<MountTypeDef>>();
            foreach (var raw in ids ?? new List<string>())
            {
                if (string.IsNullOrEmpty(raw)) continue;
                string id = ItemMounts.Resolve(mod, raw, out var why);
                if (id == null)
                {
                    mod.Log.WarningOnce("tk-mount:" + mod.Guid + ":" + raw, $"{item}: the mount type {raw} is left out: {why}.");
                    continue;
                }
                if (SceneAssets.Lookup<MountTypeDef>(id) == null)
                {
                    mod.Log.WarningOnce("tk-mount:" + id, $"{item}: the mount type {id} is not in the game's content, so the item does not fit it.");
                    continue;
                }
                list.Add(ExternalReference<MountTypeDef>.Create(id));
            }
            if (list.Count == 0) mod.Log.WarningOnce("tk-nomount:" + item, $"{item}: none of its mount types is in the game's content, so it fits no mount.");
            return list.ToArray();
        }

        internal static Collider AddCollider(Transform parent, ItemCollider c, int index, string what, ModLog log)
        {
            if (c == null) return null;
            var go = new GameObject("_Collider" + (index == 0 ? "" : " " + index)) { layer = 0 };
            go.transform.SetParent(parent, false);
            Collider col;
            switch (c.Shape)
            {
                case ColliderShape.Sphere:
                    var s = go.AddComponent<SphereCollider>(); s.center = c.Center; s.radius = Mathf.Abs(c.Radius); col = s; break;
                case ColliderShape.Capsule:
                    var k = go.AddComponent<CapsuleCollider>(); k.center = c.Center; k.radius = Mathf.Abs(c.Radius); k.height = Mathf.Abs(c.Height);
                    k.direction = Mathf.Clamp(c.Axis, 0, 2); col = k; break;
                case ColliderShape.ConvexMesh:
                    if (c.Mesh == null || !c.Mesh.isReadable)
                    {
                        log.WarningOnce("tk-convex:" + what, $"{what}: a convex mesh collider needs a readable mesh, so it was left out.");
                        UnityEngine.Object.Destroy(go);
                        return null;
                    }
                    var m = go.AddComponent<MeshCollider>(); m.sharedMesh = c.Mesh; m.convex = true; col = m; break;
                default:
                    var b = go.AddComponent<BoxCollider>(); b.center = c.Center; b.size = Abs(c.Size); col = b; break;
            }
            if (!string.IsNullOrEmpty(c.Surface))
            {
                var def = SceneAssets.Surface(c.Surface);
                if (def == null) log.WarningOnce("tk-surface:" + c.Surface, $"{what}: the game has no surface {c.Surface}, so the game's default is used.");
                else go.AddComponent<SurfaceMaterial>().Def = def;
            }
            return col;
        }

        /// <summary>the colliders' bounds in the root's space (Unity's own bounds are empty while inactive)</summary>
        static Bounds ColliderBounds(Transform root, List<Collider> cols, out bool any)
        {
            any = false;
            var bb = new Bounds();
            foreach (var c in cols)
            {
                Bounds lb;
                switch (c)
                {
                    case BoxCollider b: lb = new Bounds(b.center, b.size); break;
                    case SphereCollider s: lb = new Bounds(s.center, Vector3.one * s.radius * 2f); break;
                    case CapsuleCollider k:
                        var sz = Vector3.one * k.radius * 2f;
                        sz[k.direction] = Mathf.Max(k.height, k.radius * 2f);
                        lb = new Bounds(k.center, sz); break;
                    case MeshCollider m when m.sharedMesh != null: lb = m.sharedMesh.bounds; break;
                    default: continue;
                }
                foreach (var p in Corners(lb))
                {
                    var q = root.InverseTransformPoint(c.transform.TransformPoint(p));
                    if (!any) { bb = new Bounds(q, Vector3.zero); any = true; }
                    else bb.Encapsulate(q);
                }
            }
            return bb;
        }

        /// <summary>the drawn meshes' bounds in the attach point's space</summary>
        static Bounds DrawnBounds(Transform root, Vector3 apPos, Quaternion apRot, out bool any)
        {
            any = false;
            var bb = new Bounds();
            var inv = Quaternion.Inverse(apRot);
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                foreach (var p in Corners(mf.sharedMesh.bounds))
                {
                    var q = inv * (root.InverseTransformPoint(mf.transform.TransformPoint(p)) - apPos);
                    if (!any) { bb = new Bounds(q, Vector3.zero); any = true; }
                    else bb.Encapsulate(q);
                }
            }
            return bb;
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) != 0 ? 1 : -1, (i & 2) != 0 ? 1 : -1, (i & 4) != 0 ? 1 : -1));
        }

        // ------------------------------------------------------------------------------------------ grab points
        static readonly string[] skipFields = { "holdingHands", "hoveringHands", "parentInteractables", "grabVolume", "useGrabVolume", "isolateInteraction", "CannotHoldObjectOnItsOwn" };

        /// <summary>every serialized field of the game's grab point, so the hand closes on it as on the game item</summary>
        static void CopyGrabPoint(GrabPoint src, GrabPoint dst)
        {
            foreach (var f in typeof(GrabPoint).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (Array.IndexOf(skipFields, f.Name) >= 0 || typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                bool serialized = (f.IsPublic && !f.IsNotSerialized) || f.GetCustomAttribute<SerializeField>() != null;
                if (!serialized) continue;
                try { f.SetValue(dst, f.GetValue(src)); } catch (Exception) { }
            }
            dst.useGrabVolume = false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void AddGrab(TubeMod mod, ItemSpec spec, TubeKitItem item, GrabPointSpec gs, TemplateEntry e, bool beforeActivation)
        {
            var log = mod.Log;
            string what = $"{spec.Name}: the grab point {gs.Name}";
            if (item == null || item.Inter == null) return;
            if (e.Prefab == null)
            {
                log.Warning($"{what} is left out, because {e.Status.Reason}. The item is held where the hand takes it.");
                return;
            }
            var all = e.Prefab.GetComponentsInChildren<GrabPoint>(true).Where(g => g != null).ToList();
            GrabPoint src = string.IsNullOrEmpty(gs.CopyGrabPoint)
                ? all.FirstOrDefault(g => g.mainPose != null) ?? all.FirstOrDefault()
                : all.FirstOrDefault(g => g.name == gs.CopyGrabPoint);
            if (src == null)
            {
                string have = all.Count == 0 ? "none" : string.Join(", ", all.Select(g => g.name).Distinct().ToArray());
                log.Warning($"{what} is left out: {e.Asked} has no grab point {gs.CopyGrabPoint ?? "at all"} (it has: {have}).");
                return;
            }
            var root = item.transform;
            var parent = item.State.Node(gs.Node) ?? root;
            int copies = 1 + Mathf.Clamp(gs.CopiesAround, 0, 64);
            var axis = gs.CopiesAxis.sqrMagnitude > 1e-8f ? gs.CopiesAxis.normalized : Vector3.up;
            Vector3 basePos = root.InverseTransformPoint(parent.TransformPoint(gs.Position));
            Quaternion baseRot = Quaternion.Inverse(root.rotation) * parent.rotation * Norm(gs.Rotation);
            var shapeValue = Enum.Parse(ItemsGame.GpShape.FieldType, gs.Shape == GrabShape.Edge ? "Edge" : "Point");
            for (int k = 0; k < copies; k++)
            {
                var around = Quaternion.AngleAxis(360f * k / copies, axis);
                var go = new GameObject(copies == 1 ? gs.Name : gs.Name + " " + (k + 1));
                go.SetActive(false);
                go.transform.SetParent(parent, false);
                go.transform.position = root.TransformPoint(around * basePos);
                go.transform.rotation = root.rotation * around * baseRot;
                var ls = parent.lossyScale;
                go.transform.localScale = new Vector3(Inv(ls.x), Inv(ls.y), Inv(ls.z));   // a grab point's own scale stays 1
                var gp = go.AddComponent<GrabPoint>();
                CopyGrabPoint(src, gp);
                if (!gs.KeepShape)
                {
                    ItemsGame.GpShape.SetValue(gp, shapeValue);
                    ItemsGame.GpShapeLength.SetValue(gp, gs.Shape == GrabShape.Edge ? Mathf.Max(0f, gs.EdgeLength) : 0f);
                    ItemsGame.GpShapeSliding.SetValue(gp, gs.Shape == GrabShape.Edge && gs.Slide);
                }
                gp.allowHandedness = gs.Hands == HandSide.Left ? Player.Handedness.Left : gs.Hands == HandSide.Right ? Player.Handedness.Right : Player.Handedness.Both;
                gp.grabDistanceMul = gs.DistanceMultiplier > 0f ? gs.DistanceMultiplier : 1f;
                // blend settings of its own (the copy above shares the game item's), and the package's hand shapes
                HandShapes.Prop(mod, spec, gp, gs.Name);
                go.SetActive(true);
                if (beforeActivation)
                {
                    // into the list only: Interactable.Awake makes itself the parent interactable, and Attachment.Awake hooks
                    // its grab enabled modifier, as for a prefab's grab points
                    var list = (List<GrabPoint>)ItemsGame.GrabPointsField.GetValue(item.Inter);
                    if (!list.Contains(gp)) list.Add(gp);
                }
                else
                {
                    item.Inter.AddGrabPoint(gp);
                    if (item.Att != null)
                    {
                        var del = (GrabPoint.GrabEnabledModifier)Delegate.CreateDelegate(typeof(GrabPoint.GrabEnabledModifier), item.Att, ItemsGame.AttGrabEnabled);
                        gp.AddGrabEnabledModifier(del);
                    }
                }
                item.Grips.Add(gp);
                if (gs.NearOnly) item.NearOnly.Add(gp);
                else if (k == 0 && item.Storable != null) ItemStorage.Prefer(item, e, src, gp);
                // a grab point copied from a game foregrip's grip aims the gun as it does (AttachmentParts.cs)
                if (k == 0 && !gs.KeepShape) { var g0 = gp; Safe.Run(log, what + ": its foregrip", () => AttachmentParts.Foregrip(mod, spec, item, src, g0, e)); }
            }
            log.Verbose($"{what}: copied from {e.Asked}/{src.name}{(copies > 1 ? $", {copies} around {axis}" : "")}{(beforeActivation ? "" : ", added after the item was switched on")}");
        }

        static float Inv(float s) => Mathf.Abs(s) < 1e-6f ? 1f : 1f / s;

        // ------------------------------------------------------------------------------------------ inert copies
        static readonly HashSet<Type> keep = new HashSet<Type> { typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer), typeof(SkinnedMeshRenderer), typeof(LODGroup) };

        /// <summary>
        /// Removes every component but the drawing ones (and colliders when asked), dependents first, so no
        /// RequireComponent is broken. The object is in an inactive hierarchy, so nothing it had has run.
        /// </summary>
        internal static void Strip(GameObject go, bool keepColliders)
        {
            var remaining = go.GetComponentsInChildren<Component>(true)
                .Where(c => c != null && !keep.Contains(c.GetType()) && !(c is RectTransform) && !(keepColliders && c is Collider)).ToList();
            for (int pass = 0; pass < 16 && remaining.Count > 0; pass++)
            {
                bool progress = false;
                foreach (var c in remaining.ToArray())
                {
                    if (RequiredByOthers(c, remaining)) continue;
                    remaining.Remove(c);
                    UnityEngine.Object.DestroyImmediate(c);
                    progress = true;
                }
                if (!progress) break;
            }
            foreach (var c in remaining) if (c != null) UnityEngine.Object.DestroyImmediate(c);
        }

        static bool RequiredByOthers(Component c, List<Component> all)
        {
            var t = c.GetType();
            foreach (var o in all)
            {
                if (o == null || o == c || o.gameObject != c.gameObject) continue;
                foreach (RequireComponent r in o.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                    if ((r.m_Type0 != null && r.m_Type0.IsAssignableFrom(t)) || (r.m_Type1 != null && r.m_Type1.IsAssignableFrom(t)) || (r.m_Type2 != null && r.m_Type2.IsAssignableFrom(t)))
                        return true;
            }
            return false;
        }

        /// <summary>a copy of any object with its renderers only, in the active scene, at the source's place</summary>
        internal static GameObject MakeInert(GameObject source)
        {
            var holder = new GameObject("TubeKit inert copy");
            holder.SetActive(false);
            try
            {
                var copy = UnityEngine.Object.Instantiate(source, holder.transform, false);
                copy.name = source.name + " (inert)";
                copy.SetActive(true);
                Strip(copy, keepColliders: false);
                copy.transform.SetParent(null, false);
                copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                copy.transform.localScale = source.transform.lossyScale;
                return copy;
            }
            finally { UnityEngine.Object.Destroy(holder); }
        }
    }
}
