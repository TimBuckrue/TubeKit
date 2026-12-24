// Format 8's firearm.muzzleMounts and firearm.muzzleThreadLength, and a node's mountCover, on a gun's inactive copy
// (FirearmTemplates.Edit and ActionTemplates.Edit call Edit after the points moved and the gun's own rails were built).
//
// Which muzzle devices go on a gun is decided by the mount types of its first barrel's muzzle mount
// (Barrel.muzzleAttachmentMount, an AttachmentMount whose private mounts array holds one AttachmentMount.Mount per type).
// With a list given:
//   a template with a muzzle mount   its mounts array is replaced: one Mount per chosen type. A type the template's mount
//                                    already has keeps the template's Mount as it is (its point, thread, and the objects
//                                    it turns on and off). A new one is built as the probe of game build v200599 found the
//                                    game's: a thread is Threaded along +z, its length the package's (or the template's
//                                    first thread's, or 15.75 mm), its pitch a third of it (three turns), and a
//                                    quick-detach or adapter type is Point, both at the mount's origin
//   a template without one           a mount is built at the muzzle, a sibling of it pointing the muzzle's way, as the
//                                    game's are (an object with the AttachmentMount and one trigger capsule along +z on
//                                    the layer of the game's mount triggers), listed in the save component, and the
//                                    barrel's muzzleAttachmentMount is pointed at it
//   an empty list                    the template's mount keeps no type and its triggers are off, so nothing goes on
// All of it happens before the copy wakes. Barrel.Init, which the gun's Awake calls, takes the mount's place against the
// muzzle and subscribes to its OnAttachmentAdded and OnAttachmentRemoved, and CyclicBolt.Init to the barrel's
// OnMuzzleAttachmentsUpdated, so a mount made or changed here is the barrel's own: the shot leaves from the last
// mounted device's muzzle (Barrel.MuzzleTransform), its sound and flash come from the devices, and their mass counts.
// A barrel that cannot be suppressed by the template's data (Barrel.canBeSuppressed) is made to be when the gun takes
// a muzzle device.
//
// Which types are threads: the probe's table first, then the type's own MountTypeDef._affixmentStyle (Threaded a
// thread, Standard a point, Rail never a muzzle mount type).
//
// A mount cover (MountCover below) draws its node or not by whether something is on its mount, from when the copy wakes:
// a device mounted on another, such as a suppressor on a flash hider, leaves the mount taken by the first.
//
// Game side (v200599): FirearmBase.GetBarrels, Barrel (muzzle, muzzleAttachmentMount, canBeSuppressed), AttachmentMount
// (private mounts, Mounts, virtualRigidbody, triggerColliders, dynamic, MountedAttachments, OnAnyAttachmentChanged),
// AttachmentMount.Mount (Point, private _mountType, _shape, _threadAxis, _threadLength, _threadPitch), AttachmentShape,
// MountTypeDef._affixmentStyle, SerializableObjectRoot.Components.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using Footlong.Serialization;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class MuzzleMounts
    {
        /// <summary>a thread's length when neither the package nor the template gives one, in millimeters (the probe's most common)</summary>
        internal const float DefaultThreadMm = 15.75f;
        /// <summary>a built muzzle mount's trigger capsule: radius and length in meters, along +z, centered on the mount</summary>
        internal const float TriggerRadius = 0.02f, TriggerLength = 0.08f;
        /// <summary>the object name of a muzzle mount TubeKit builds</summary>
        internal const string MountName = "TubeKit_MuzzleMount";
        /// <summary>its ID among the save component's components</summary>
        internal const string SaveId = "TubeKit.MuzzleMount";

        /// <summary>the probe's finding (game build v200599): the game's muzzle mount types that are threads</summary>
        internal static readonly string[] Threads =
        {
            "MuzzleThreaded_Narrow", "MuzzleThreaded_Medium", "MuzzleThreaded_LargePistol", "MountType_AKMuzzleThread",
            "MountType_AK74MuzzleThread", "MuzzleThreaded_Shotgun_12Gauge", "MuzzleThreaded_Shotgun_20Gauge",
        };

        /// <summary>the probe's finding: the game's muzzle mount types that are a point (quick-detach and adapter mounts)</summary>
        internal static readonly string[] Points =
        {
            "MountType_QDMuzzle_M16Birdcage", "MountType_QDMuzzle_51T", "MountType_QDMuzzle_KM4QD", "MountType_QDMuzzle_SFQD",
            "MountType_QDMuzzle_P90FlashHider", "MountType_P90MuzzleAdapter",
        };

        /// <summary>
        /// how a mount of the type is built: Threaded or Point, or null for a rail type, which is no muzzle mount type. The
        /// probe's table first, then the type's affixment style
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static AttachmentShape? ShapeOf(string contentId, MountTypeDef type)
        {
            string tail = VendoMath.Tail(contentId);
            if (Array.IndexOf(Threads, tail) >= 0) return AttachmentShape.Threaded;
            if (Array.IndexOf(Points, tail) >= 0) return AttachmentShape.Point;
            string style = type != null ? TemplateFields.Get<object>(type, "_affixmentStyle", null)?.ToString() : null;
            if (style == "Threaded") return AttachmentShape.Threaded;
            if (style == "Rail") return null;
            return AttachmentShape.Point;
        }

        /// <summary>the gun's first barrel, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Barrel FirstBarrel(GameObject root, out int count)
        {
            count = 0;
            var fb = root != null ? root.GetComponent<FirearmBase>() : null;
            var barrels = fb != null ? fb.GetBarrels() : null;
            count = barrels != null ? barrels.Length : 0;
            return count > 0 ? barrels[0] : null;
        }

        /// <summary>
        /// the definition's mount types (ItemMountDef._mountsOnThis, from which the VendO lists the attachments related to a
        /// gun): with a list given, the game's muzzle mount types of the table taken out and the chosen ones put in, so the
        /// VendO lists the muzzle devices the gun takes. "template" keeps the template's muzzle types. Never throws
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Define(TemplateItem t, ItemDef def)
        {
            var f = t.Data.Firearm;
            if (f?.MuzzleMounts == null) return;
            try
            {
                if (!def.TryGetProperty<ItemMountDef>(out var md) || md == null)
                {
                    md = def.AddProperty<ItemMountDef>();
                    md.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                var have = TemplateOwn.Ids(TemplateFields.Get(md, "_mountsOnThis") as ExternalReference<MountTypeDef>[]);
                bool keepTemplate = f.MuzzleMounts.Contains("template");
                var ids = new List<string>();
                foreach (var id in have)
                {
                    string tail = VendoMath.Tail(id);
                    bool muzzle = Array.IndexOf(Threads, tail) >= 0 || Array.IndexOf(Points, tail) >= 0;
                    if ((!muzzle || keepTemplate) && !ids.Contains(id)) ids.Add(id);
                }
                foreach (var n in f.MuzzleMounts)
                {
                    if (n == "template") continue;
                    var type = SceneAssets.Lookup<MountTypeDef>(n) ?? SceneAssets.Lookup<MountTypeDef>(VendoMath.GameItemId(n));
                    string cid = type != null ? type.RefId.RefId : null;
                    if (cid == null || !ShapeOf(cid, type).HasValue || ids.Contains(cid)) continue;
                    ids.Add(cid);
                }
                ContentTables.SetField(md, "_mountsOnThis", TemplateOwn.Refs<MountTypeDef>(ids.ToArray()));
            }
            catch (Exception e) { KitLog.Debug($"items: {t.What}: its definition's mount types were not changed: {e.GetType().Name}: {e.Message}"); }
        }

        /// <summary>the copy's muzzle mounts and mount covers. Never throws: a failure keeps the template's, with one warning</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Edit(TemplateCopy.Copy c)
        {
            var f = c.Item.Data.Firearm;
            if (f != null && (f.MuzzleMounts != null || f.MuzzleThreadLength.HasValue))
            {
                try { Change(c, f); }
                catch (Exception e)
                {
                    c.Warn("muzzlemounts", "its muzzle takes the template's muzzle devices: changing its muzzle mount failed (" + e.GetType().Name + ": " + e.Message + ")");
                    c.Item.Mod.Log.Debug(e.ToString());
                }
            }
            try { MountCovers.Edit(c); }
            catch (Exception e)
            {
                c.Warn("mountcovers", "its mount covers are always drawn: setting them up failed (" + e.GetType().Name + ": " + e.Message + ")");
                c.Item.Mod.Log.Debug(e.ToString());
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Change(TemplateCopy.Copy c, PkgFirearm f)
        {
            var barrel = FirstBarrel(c.Root, out int count);
            if (barrel == null) { c.Warn("muzzlenobarrel", "the template has no barrel, so muzzleMounts and muzzleThreadLength are not used"); return; }
            var mount = barrel.muzzleAttachmentMount;
            var have = mount != null ? mount.Mounts ?? new AttachmentMount.Mount[0] : new AttachmentMount.Mount[0];
            float tplMm = 0f;
            foreach (var m in have) if (m != null && m.Shape == AttachmentShape.Threaded && m.ThreadLength > 0f) { tplMm = m.ThreadLength; break; }
            float mm = f.MuzzleThreadLength.HasValue ? f.MuzzleThreadLength.Value * 1000f : tplMm > 0f ? tplMm : DefaultThreadMm;

            // the length alone: the template's threads made that long
            if (f.MuzzleMounts == null)
            {
                if (mount == null) { c.Warn("muzzlenolength", "the template has no muzzle mount, so muzzleThreadLength is not used. Give muzzleMounts for one"); return; }
                foreach (var m in have) if (m != null && m.Shape == AttachmentShape.Threaded) Thread(m, mm);
                KitLog.Detail($"items: {c.Item.What}: the muzzle's threads {mm:0.##} mm long");
                return;
            }

            if (count > 1) c.Warn("muzzlebarrels", "the template has " + count + " barrels. muzzleMounts changes the first barrel's muzzle");
            // what the list stands for, as content IDs with their shape
            var tplIds = new List<string>();
            foreach (var m in have) { string id = TypeId(m); if (id != null && !tplIds.Contains(id)) tplIds.Add(id); }
            var ids = new List<string>();
            var shapes = new Dictionary<string, AttachmentShape>(StringComparer.Ordinal);
            foreach (var n in f.MuzzleMounts)
            {
                if (n == "template")
                {
                    foreach (var id in tplIds) if (!ids.Contains(id)) { ids.Add(id); shapes[id] = AttachmentShape.Point; }
                    continue;
                }
                var type = SceneAssets.Lookup<MountTypeDef>(n) ?? SceneAssets.Lookup<MountTypeDef>(VendoMath.GameItemId(n));
                if (type == null) { c.Warn("muzzletype:" + n, "the game has no mount type " + n + ", so its muzzle does not take it"); continue; }
                string cid = type.RefId.RefId ?? n;
                var shape = ShapeOf(cid, type);
                if (!shape.HasValue) { c.Warn("muzzletype:" + n, n + " is a rail's mount type, not a muzzle's, so its muzzle does not take it"); continue; }
                if (ids.Contains(cid)) continue;
                ids.Add(cid);
                shapes[cid] = shape.Value;
            }
            if (ids.Count == 0 && f.MuzzleMounts.Count > 0)
            {
                c.Warn("muzzlenone", "none of its muzzle mount types is in the game, so its muzzle takes the template's muzzle devices");
                return;
            }

            // the mounts: the template's own where it has the type, else one built
            var mounts = new List<AttachmentMount.Mount>();
            foreach (var id in ids)
            {
                AttachmentMount.Mount keep = null;
                foreach (var m in have) if (m != null && TypeId(m) == id) { keep = m; break; }
                if (keep != null)
                {
                    if (f.MuzzleThreadLength.HasValue && keep.Shape == AttachmentShape.Threaded) Thread(keep, mm);
                    mounts.Add(keep);
                }
                else mounts.Add(New(id, shapes[id], mm));
            }
            if (mount == null)
            {
                if (mounts.Count == 0) { KitLog.Detail($"items: {c.Item.What}: no muzzle mount, as the template"); return; }
                mount = Build(c, barrel);
                if (mount == null) return;
            }
            ContentTables.SetField(mount, "mounts", mounts.ToArray());
            if (mounts.Count == 0)
            {
                foreach (var col in mount.triggerColliders ?? new Collider[0]) if (col != null) col.enabled = false;
            }
            else if (!barrel.canBeSuppressed) barrel.canBeSuppressed = true;
            KitLog.Detail($"items: {c.Item.What}: its muzzle takes {(ids.Count == 0 ? "no muzzle device" : string.Join(", ", ids.ConvertAll(VendoMath.Tail).ToArray()))}");
        }

        /// <summary>a mount's type as a content ID, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string TypeId(AttachmentMount.Mount m)
        {
            if (m == null) return null;
            var r = TemplateFields.Get(m, "_mountType");
            string id = r is ExternalReference<MountTypeDef> er ? er.RefId : null;
            return string.IsNullOrEmpty(id) ? null : id;
        }

        static void Thread(AttachmentMount.Mount m, float mm)
        {
            ContentTables.SetField(m, "_threadLength", mm);
            ContentTables.SetField(m, "_threadPitch", mm / 3f);
        }

        /// <summary>one mount of a type, as the game's muzzle mounts have them: at the origin, a thread along +z of three turns, or a point</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static AttachmentMount.Mount New(string id, AttachmentShape shape, float mm)
        {
            var m = new AttachmentMount.Mount { Point = new LocalPoint(Vector3.zero, Quaternion.identity) };
            ContentTables.SetField(m, "_mountType", ExternalReference<MountTypeDef>.Create(id));
            ContentTables.SetField(m, "_shape", shape);
            if (shape == AttachmentShape.Threaded)
            {
                ContentTables.SetField(m, "_threadAxis", Vector3.forward);
                Thread(m, mm);
            }
            return m;
        }

        /// <summary>
        /// a muzzle mount for a template that has none: a sibling of the muzzle at its place and turn, with a trigger capsule
        /// along +z on the layer of the game's mount triggers, the gun's body as its body, listed in the save component, and
        /// the barrel's mount from now on. Null with a warning when the barrel has no muzzle or the gun no body
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static AttachmentMount Build(TemplateCopy.Copy c, Barrel barrel)
        {
            var muzzle = barrel.muzzle;
            var body = c.Root.GetComponent<VirtualRigidbody>();
            if (muzzle == null || body == null)
            {
                c.Warn("muzzlebuild", muzzle == null ? "the template's barrel has no muzzle, so muzzleMounts is not used" : "the template has no body, so muzzleMounts is not used");
                return null;
            }
            var root = c.Root.transform;
            var parent = muzzle.parent != null ? muzzle.parent : root;
            var go = new GameObject(MountName) { layer = TriggerLayer(c.Root) };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(muzzle.position, muzzle.rotation);
            var cap = go.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            cap.direction = 2;
            cap.radius = TriggerRadius;
            cap.height = TriggerLength;
            cap.center = Vector3.zero;
            var mt = go.AddComponent<AttachmentMount>();
            mt.virtualRigidbody = body;
            mt.triggerColliders = new Collider[] { cap };
            mt.dynamic = parent != root;
            barrel.muzzleAttachmentMount = mt;
            var sor = c.Root.GetComponent<SerializableObjectRoot>();
            if (sor != null)
            {
                var list = new List<SerializableObjectRoot.ObjectEntry>(sor.Components ?? new SerializableObjectRoot.ObjectEntry[0]);
                list.Add(new SerializableObjectRoot.ObjectEntry { Id = SaveId, Target = mt });
                sor.Components = list.ToArray();
            }
            KitLog.Detail($"items: {c.Item.What}: a muzzle mount built at {muzzle.name}{(mt.dynamic ? ", moving with " + parent.name : "")}");
            return mt;
        }

        /// <summary>the layer of the template's mount triggers (its muzzle mount's first), else the game's TriggerSocket layer</summary>
        static int TriggerLayer(GameObject root)
        {
            foreach (var am in root.GetComponentsInChildren<AttachmentMount>(true))
                foreach (var col in am.triggerColliders ?? new Collider[0])
                    if (col != null && col.isTrigger) return col.gameObject.layer;
            int named = LayerMask.NameToLayer("TriggerSocket");
            return named >= 0 ? named : ItemsGame.MountTriggerLayer;
        }
    }

    /// <summary>format 8's mount covers on a gun's copy</summary>
    internal static class MountCovers
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Edit(TemplateCopy.Copy c)
        {
            foreach (var n in c.Item.Data.Nodes)
            {
                if (n.MountCover == null || !c.Nodes.TryGetValue(n.Name, out var node)) continue;
                var mc = n.MountCover;
                var mount = MountOf(c.Root, mc.Mount);
                if (mount == null)
                {
                    c.Warn("cover:" + n.Name, (mc.Mount == PackageReader.MuzzleMount ? "the gun has no muzzle mount" : "the gun has no mount " + mc.Mount.Substring(PackageReader.RailPoint.Length))
                                              + ", so the mount cover on " + n.Name + " is always drawn");
                    continue;
                }
                var renderers = node.GetComponentsInChildren<Renderer>(true);
                bool show = mc.WhileMounted == "show";
                // as it is with nothing on: a picture's copy stays so, a live one follows the mount from when it wakes
                MountCover.Draw(renderers, !show);
                if (c.Inert) continue;
                var live = node.gameObject.AddComponent<MountCover>();
                live.Mount = mount;
                live.Renderers = renderers;
                live.ShowWhileMounted = show;
                KitLog.Detail($"items: {c.Item.What}: {n.Name} {(live.ShowWhileMounted ? "shows" : "hides")} while something is on {mount.name}");
            }
        }

        /// <summary>the mount a cover follows: the first barrel's muzzle mount, or the first mount of the object name</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static AttachmentMount MountOf(GameObject root, string which)
        {
            if (which == PackageReader.MuzzleMount) return MuzzleMounts.FirstBarrel(root, out _)?.muzzleAttachmentMount;
            if (which == null || !which.StartsWith(PackageReader.RailPoint, StringComparison.Ordinal)) return null;
            string name = which.Substring(PackageReader.RailPoint.Length);
            foreach (var am in root.GetComponentsInChildren<AttachmentMount>(true)) if (am != null && am.name == name) return am;
            return null;
        }
    }

    /// <summary>
    /// a node of a gun drawn or not by whether something is on a mount: set when it wakes and on each change of the mount's
    /// attachments (AttachmentMount.OnAnyAttachmentChanged), nothing in between. Only the node's renderers change
    /// (Renderer.forceRenderingOff), its colliders stay. Never throws into the game
    /// </summary>
    internal sealed class MountCover : MonoBehaviour
    {
        internal AttachmentMount Mount;
        internal Renderer[] Renderers;
        internal bool ShowWhileMounted;
        /// <summary>for the tests: whether the node is drawn now</summary>
        internal bool Drawn { get; private set; } = true;
        Action changed;
        AttachmentMount hookedTo;

        // every entry from Unity is caught here too: a member the game no longer has fails when the method is compiled,
        // before its own catch can run
        void OnEnable()
        {
            try { Hook(); } catch (Exception) { }
            try { Apply(); } catch (Exception) { }
        }

        void Start()
        {
            try { Apply(); } catch (Exception) { }
        }

        void OnDisable()
        {
            try { Unhook(); } catch (Exception) { }
        }

        void OnDestroy()
        {
            try { Unhook(); } catch (Exception) { }
        }

        void Hook()
        {
            if (hookedTo != null || Mount == null) return;
            try
            {
                if (changed == null) changed = Apply;
                Mount.OnAnyAttachmentChanged += changed;
                hookedTo = Mount;
            }
            catch (Exception) { hookedTo = null; }
        }

        void Unhook()
        {
            try { if (hookedTo != null && changed != null) hookedTo.OnAnyAttachmentChanged -= changed; }
            catch (Exception) { }
            hookedTo = null;
        }

        /// <summary>true while something is on the mount</summary>
        internal bool Taken()
        {
            if (Mount == null || Mount.MountedAttachments == null) return false;
            foreach (var a in Mount.MountedAttachments) if (a != null) return true;
            return false;
        }

        internal void Apply()
        {
            try
            {
                Drawn = Taken() == ShowWhileMounted;
                Draw(Renderers, Drawn);
            }
            catch (Exception) { }
        }

        internal static void Draw(Renderer[] renderers, bool drawn)
        {
            foreach (var r in renderers ?? new Renderer[0]) if (r != null) r.forceRenderingOff = !drawn;
        }
    }
}
