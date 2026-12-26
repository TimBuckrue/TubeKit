// Owner: the Import helper. One item of a package to a prefab: the export's mapping read backwards, so an
// export of the prefab writes the item again. A value at the format's default becomes the component's default.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.Editor
{
    internal static partial class ItemPrefab
    {
        /// <summary>
        /// Makes or replaces the prefab at path. An existing prefab keeps its root GameObject and its TubeKit Item, so
        /// references to them hold. Null, with an error, when it cannot be saved.
        /// </summary>
        internal static GameObject Save(PkgItem it, string path, ImportRun run, IssueList issues)
        {
            bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            GameObject root = null;
            try
            {
                root = existed ? PrefabUtility.LoadPrefabContents(path) : new GameObject();
                if (existed) Clear(root);
                root.name = System.IO.Path.GetFileNameWithoutExtension(path);
                Fill(root, it, run, issues);
                var saved = PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
                if (!ok || saved == null)
                {
                    issues.Error("The prefab " + path + " could not be saved. Check that the file can be written.", null, it.Id);
                    return null;
                }
                return saved;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                issues.Error("The prefab " + path + " could not be made (" + e.GetType().Name + ": " + e.Message.TrimEnd('.') + ").", null, it.Id);
                return null;
            }
            finally
            {
                if (root != null)
                {
                    if (existed) PrefabUtility.UnloadPrefabContents(root);
                    else Object.DestroyImmediate(root);
                }
            }
        }

        /// <summary>An earlier import's root, emptied: no children, and no component but its Transform and TubeKit Item.</summary>
        static void Clear(GameObject root)
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);
            for (int pass = 0; pass < 4; pass++)
            {
                bool any = false;
                foreach (var c in root.GetComponents<Component>())
                    if (c != null && !(c is Transform) && !(c is TubeKitItem)) { Object.DestroyImmediate(c); any = true; }
                if (!any) break;
            }
            root.SetActive(true);
            root.tag = "Untagged";
        }

        static void Fill(GameObject root, PkgItem it, ImportRun run, IssueList issues)
        {
            // the root's own transform is not part of the item
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            var item = root.GetComponent<TubeKitItem>();
            if (item == null) item = root.AddComponent<TubeKitItem>();
            SetItem(item, it, run);

            foreach (var t in it.Toggles)
            {
                var tg = root.AddComponent<TubeKitToggle>();
                tg.toggleName = t.Name;
                tg.button = t.Button == "primary" ? ToggleButton.Primary : t.Button == "trigger" ? ToggleButton.Trigger : ToggleButton.Secondary;
                tg.startsOn = t.On;
                tg.worksWhileAttached = t.WhileAttached;
                tg.maxPress = t.MaxPress;
                tg.soundOn = run.ClipOf(t.SoundOn);
                tg.soundOff = run.ClipOf(t.SoundOff);
            }

            // the nodes: each made under the root first, in the package's order, then moved under its parent, so the
            // children of every parent keep the package's order and nothing is ever left outside the prefab
            var gos = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (var n in it.Nodes)
            {
                var go = new GameObject(n.Name);
                go.transform.SetParent(root.transform, false);
                gos[n.Name] = go;
            }
            foreach (var n in it.Nodes)
            {
                var go = gos[n.Name];
                if (n.Parent != null) go.transform.SetParent(gos[n.Parent].transform, false);
                go.transform.localPosition = V3(n.Pos);
                go.transform.localRotation = Q(n.Rot);
                go.transform.localScale = V3(n.Scale);
                Node(go, it, n, run, issues);
            }
            // format 6: lasers, sights, scopes, and mounts, once every node exists (ItemPrefabParts.cs)
            AttachmentParts(it, gos, run);

            // the grab points: a child of their node (or of the root), named as the point
            if (it.Grab != null)
                foreach (var g in it.Grab.Points)
                {
                    var parent = g.Node != null && gos.TryGetValue(g.Node, out var pg) ? pg.transform : root.transform;
                    var go = new GameObject(g.Name);
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = V3(g.Pos);
                    go.transform.localRotation = Q(g.Rot);
                    go.transform.localScale = Vector3.one;
                    var gp = go.AddComponent<TubeKitGrabPoint>();
                    gp.pointName = "";                      // empty: the GameObject's name
                    gp.copyFrom = g.CopyFrom ?? "";
                    gp.copyPoint = g.CopyPoint ?? "";
                    gp.shape = g.Shape == "edge" ? GrabShape.Edge : GrabShape.Point;
                    gp.edgeLength = g.EdgeLength;
                    gp.slide = g.Slide;
                    gp.nearOnly = g.NearOnly;
                    gp.hands = g.Hands == "left" ? GrabHands.Left : g.Hands == "right" ? GrabHands.Right : GrabHands.Both;
                    gp.distanceMultiplier = g.DistanceMultiplier;
                    gp.copiesAround = g.CopiesAround;
                    gp.copiesAxis = V3(g.CopiesAxis);
                }

            // a round, a magazine, or a gun: its component on the root, a gun's parts and points on the nodes
            TemplateKind(root, it, gos);
            // format 7: a glove's component, its maps the textures this import made
            Gloves(root, it, run);
            Melee(root, it, gos);
            MuzzleDevice(root, it, gos);

            // hand shapes: on their grab points, or a child of their own for a template's grab point (ItemPrefabHands.cs)
            HandShapes(root, it, issues);
        }

        static void SetItem(TubeKitItem item, PkgItem it, ImportRun run)
        {
            item.id = it.Id;
            item.displayName = it.Name;
            // a round, a magazine, a gun, or a glove is told by its own component (TemplateKind, Gloves): its Kind stays Prop
            bool template = TemplateModel.IsTemplateKind(it.Kind);
            item.kind = it.Kind == "attachment" ? ItemKind.Attachment : ItemKind.Prop;
            item.contentId = it.ContentId ?? "";
            item.mass = template ? 1f : it.Mass;
            item.overrideRecoilMass = it.RecoilMass.HasValue;
            item.recoilMass = it.RecoilMass ?? 1f;
            item.drag = it.Drag;
            item.angularDrag = it.AngularDrag;
            item.gravity = it.Gravity;
            item.kinematic = it.Kinematic;

            var g = it.Grab ?? new PkgGrab();
            item.grabbable = it.Grab != null || template;           // a template kind has the template's grab
            item.distanceGrab = g.Distance;
            item.distanceGrabWhileKinematic = g.DistanceWhileKinematic;
            item.twoHanded = g.TwoHanded;
            item.hoverVolume = g.Volume;
            item.pullToPalm = g.PullToPalm;

            // every collider that names a surface carries it on its own node
            item.defaultSurface = "";

            item.attachSound = run.ClipOf(Sound(it, "attach"));
            item.detachSound = run.ClipOf(Sound(it, "detach"));
            item.impactSound = run.ClipOf(Sound(it, "impact"));

            var a = new AttachmentSettings();
            if (it.Attachment != null)
            {
                var pa = it.Attachment;
                switch (pa.Kind)
                {
                    case "laserlight": a.kind = AttachmentKind.LaserLight; break;
                    case "optic": a.kind = AttachmentKind.Optic; break;
                    case "grip": a.kind = AttachmentKind.Grip; break;
                    case "muzzle": a.kind = AttachmentKind.Muzzle; break;
                    default: a.kind = AttachmentKind.Other; break;
                }
                // the reader gives the Picatinny rail when mounts is missing: the component's empty list says the same
                bool onlyPicatinny = pa.Mounts.Count == 1 && pa.Mounts[0] == PackageReader.Picatinny;
                a.mounts = onlyPicatinny ? new List<string>() : new List<string>(pa.Mounts);
                a.autoRailFootprint = pa.RailFootprint == null;
                if (pa.RailFootprint != null)
                {
                    a.railFrom = pa.RailFootprint[0];
                    a.railTo = pa.RailFootprint[1];
                }
                a.allowDirectGrab = pa.AllowDirectGrab;
                a.railSoundsFrom = pa.RailSoundsFrom ?? "";
            }
            item.attachment = a;

            var v = new VendoSettings();
            if (it.Vendo == null) v.listed = false;
            else
            {
                var pv = it.Vendo;
                v.listed = true;
                v.name = pv.Name == it.Name ? "" : pv.Name ?? "";
                string auto = AutoVendoType(it.Kind);
                v.type = pv.Type == null || pv.Type == auto ? VendoType.Auto : VendoTypeOf(pv.Type);
                v.folders = new List<string>(pv.Folders);
                v.related = new List<string>(pv.Related);
                v.description = pv.Description ?? "";
                v.icon = run.IconOf(it.Id);
            }
            item.vendo = v;
            item.hub = HubOf(it.Hub);

            item.importedFrom = run.Record;
        }

        /// <summary>format 5: the hub block as the item's Hub settings. "all" sets every level with a VendO</summary>
        internal static HubSettings HubOf(PkgHub h)
        {
            var s = new HubSettings();
            if (h == null) return s;
            s.inHubAndFacility = true;
            if (h.Meat.HasValue) s.meat = new OptionalInt(h.Meat.Value);
            if (h.Mustard.HasValue) s.mustard = new OptionalInt(h.Mustard.Value);
            if (h.Metal.HasValue) s.metal = new OptionalInt(h.Metal.Value);
            s.unlockByLevel = h.UnlockLevel.HasValue;
            s.unlockLevel = h.UnlockLevel ?? 2;
            ChipLevel mask = 0;
            foreach (var l in h.ChipLevels)
                foreach (var kv in ItemPass.ChipLevelNames)
                    if (l == HubMath.All || HubMath.AssetName(l) == kv.Value) mask |= kv.Key;
            s.chipLevels = mask;
            s.chipChance = h.ChipChance;
            return s;
        }

        static string Sound(PkgItem it, string evt) => it.Sounds.TryGetValue(evt, out var s) ? s : null;

        static VendoType VendoTypeOf(string t)
        {
            switch (t)
            {
                case "firearm": return VendoType.Firearm;
                case "magazine": return VendoType.Magazine;
                case "round": return VendoType.Round;
                case "attachment": return VendoType.Attachment;
                case "explosive": return VendoType.Explosive;
                case "melee": return VendoType.Melee;
                case "tool": return VendoType.Tool;
                case "misc": return VendoType.Misc;
                default: return VendoType.Auto;
            }
        }

        static void Node(GameObject go, PkgItem it, PkgNode n, ImportRun run, IssueList issues)
        {
            // what it draws: a mesh of the package, or one of Unity's built-in meshes, with one material per submesh
            if (n.Mesh.HasValue || n.Primitive != null)
            {
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = n.Mesh.HasValue ? run.MeshOf(n.Mesh.Value) : BuiltinMesh(n.Primitive);
                var mr = go.AddComponent<MeshRenderer>();
                var mats = new Material[n.Materials.Count];
                for (int k = 0; k < mats.Length; k++) mats[k] = run.MaterialOf(n.Materials[k]);
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = n.CastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            // format 8: a part of a game item, by reference
            else if (n.GamePart != null)
            {
                var gp = go.AddComponent<TubeKitGamePart>();
                gp.item = n.GamePart.Item ?? "";
                gp.part = n.GamePart.Part ?? "";
                gp.colliders = n.GamePart.Colliders;
            }
            // format 8: a part drawn or not by whether something is on a mount of the gun
            if (n.MountCover != null)
            {
                var mc = go.AddComponent<TubeKitMountCover>();
                bool rail = n.MountCover.Mount != null && n.MountCover.Mount.StartsWith(PackageReader.RailPoint, System.StringComparison.Ordinal);
                mc.mount = rail ? CoverMount.Rail : CoverMount.Muzzle;
                mc.railName = rail ? n.MountCover.Mount.Substring(PackageReader.RailPoint.Length) : "";
                mc.whileMounted = n.MountCover.WhileMounted == "show" ? WhileMounted.Show : WhileMounted.Hide;
            }

            // colliders: a mount sensor's are its trigger
            bool trigger = n.Role == "mountTrigger";
            string surface = null;
            bool mixed = false;
            for (int k = 0; k < n.Colliders.Count; k++)
            {
                var c = n.Colliders[k];
                Collider col;
                switch (c.Shape)
                {
                    case "sphere":
                        var s = go.AddComponent<SphereCollider>();
                        s.center = V3(c.Center);
                        s.radius = c.Radius;
                        col = s;
                        break;
                    case "capsule":
                        var cap = go.AddComponent<CapsuleCollider>();
                        cap.center = V3(c.Center);
                        cap.radius = c.Radius;
                        cap.height = c.Height;
                        cap.direction = c.Axis;
                        col = cap;
                        break;
                    case "convexMesh":
                        var mc = go.AddComponent<MeshCollider>();
                        mc.sharedMesh = c.Mesh.HasValue ? run.MeshOf(c.Mesh.Value) : null;
                        mc.convex = true;
                        col = mc;
                        break;
                    default:
                        var b = go.AddComponent<BoxCollider>();
                        b.center = V3(c.Center);
                        b.size = V3(c.Size);
                        col = b;
                        break;
                }
                col.isTrigger = trigger;
                if (k > 0 && c.Surface != n.Colliders[0].Surface) mixed = true;
                if (surface == null && c.Surface != null) surface = c.Surface;
            }
            if (surface != null) go.AddComponent<TubeKitSurface>().surface = surface;
            if (mixed)
                issues.Warning("Node " + n.Name + " has colliders with different surfaces, and a node keeps one. All of its colliders now use "
                               + (surface ?? "the game's default") + ".", null, it.Id);

            if (n.Light != null)
            {
                var l = n.Light;
                var light = go.AddComponent<Light>();
                light.type = l.Type == "point" ? LightType.Point : LightType.Spot;
                light.useColorTemperature = false;                      // the export reads the color as it is
                light.color = new Color(l.Color[0], l.Color[1], l.Color[2], l.Color.Length > 3 ? l.Color[3] : 1f);
                light.intensity = l.Intensity;
                light.range = l.Range;
                light.spotAngle = l.SpotAngle;
                light.innerSpotAngle = l.InnerAngle ?? l.SpotAngle * 0.6f;
                light.shadows = l.Shadows ? LightShadows.Soft : LightShadows.None;
                light.lightmapBakeType = LightmapBakeType.Realtime;     // an item moves: never baked into the author's scene
            }

            string role = n.Role;
            if (role == "muzzle" && it.Kind == TemplateModel.FirearmKind)
            {
                // on a gun a TubeKit Point of role Muzzle is the gun's muzzle (firearm.points), so the node role has no place
                issues.Warning("Node " + n.Name + " has the role muzzle, which a gun does not use, so it was left out. A gun's muzzle is its Muzzle point.", null, it.Id);
                role = null;
            }
            switch (role)
            {
                case "attachPoint": go.AddComponent<TubeKitAttachPoint>(); break;
                case "mountTrigger": go.AddComponent<TubeKitMountSensor>(); break;
                case "muzzle": go.AddComponent<TubeKitPoint>().role = PointRole.Muzzle; break;
                case "magazine": go.AddComponent<TubeKitPoint>().role = PointRole.Magazine; break;
                case "ejection": go.AddComponent<TubeKitPoint>().role = PointRole.Ejection; break;
            }

            if (n.ShowWhen != null) go.AddComponent<TubeKitShowWhen>().toggleName = n.ShowWhen;
        }

        static readonly Dictionary<string, Mesh> builtin = new Dictionary<string, Mesh>(StringComparer.Ordinal);

        /// <summary>
        /// The editor's own mesh of a package primitive, the one GameObject.CreatePrimitive gives (New-Sphere, New-Cylinder,
        /// and New-Capsule for the shapes Unity replaced), as the game takes it (Primitives.Mesh). Not Sphere.fbx and the
        /// other old shapes of other sizes.
        /// </summary>
        internal static Mesh BuiltinMesh(string primitive)
        {
            if (primitive != null && builtin.TryGetValue(primitive, out var have) && have != null) return have;
            PrimitiveType type;
            switch (primitive)
            {
                case "sphere": type = PrimitiveType.Sphere; break;
                case "cylinder": type = PrimitiveType.Cylinder; break;
                case "quad": type = PrimitiveType.Quad; break;
                case "capsule": type = PrimitiveType.Capsule; break;
                default: type = PrimitiveType.Cube; break;
            }
            Mesh m = null;
            try
            {
                var tmp = GameObject.CreatePrimitive(type);
                m = tmp.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(tmp);
            }
            catch (Exception) { m = null; }
            if (m == null)
                try { m = Resources.GetBuiltinResource<Mesh>(type == PrimitiveType.Cube || type == PrimitiveType.Quad ? type + ".fbx" : "New-" + type + ".fbx"); }
                catch (Exception) { }
            if (primitive != null) builtin[primitive] = m;
            return m;
        }

        static Vector3 V3(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
        static Quaternion Q(float[] a) => a != null && a.Length >= 4 ? new Quaternion(a[0], a[1], a[2], a[3]) : Quaternion.identity;
    }
}
