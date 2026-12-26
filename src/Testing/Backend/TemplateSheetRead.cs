// A template's prefab read into a sheet (TemplateSheetFile): every object with its place in the root's frame, its drawn
// box, and its colliders, then the kind's own part, then a gun's or magazine's sound sets by name (TemplateSheetSounds).
// Boxes, numbers, and names only: no mesh data, texture, or sound data is read.
//
// The roles and points come from the run time's own code, so a sheet names what a package's binding finds:
// FirearmTemplates.Role (every role of firearm.parts), FirearmTemplates.Point (every point of firearm.points), and
// TemplateFields.FindByName (byName: a binding by the object's name finds this object). A magazine's follower and
// spring are the properties MagazineTemplates.Edit uses, a round's live and spent objects the visual states
// RoundTemplates replaces. Each read is caught on its own: what throws is a line in the sheet's "problems".
//
// Paths: the root is "", a child "Name", a grandchild "Name/Child". A second sibling of the same name gets "#2" after its
// name in the path, so every path is unique. A binding names an object by its name, never by its path.
//
// Game side (v200596): ItemDef (MassGrams, GetProperty, TryGetProperty), ItemFirearmDef (Action, _inaccuracyMOA,
// _roundTypes, _compatibleContainers), ItemRoundContainerDef (_type, _compatibleRoundTypes, _containerType),
// ItemRoundDef (_parentType, _projectileDef, _numProjectiles, _baseProjectileVelocity, _baseProjectileSpread,
// _inaccuracyMOA, _basePressurePSI, _recoilMultiplier), ProjectileDefinition (Shape, DamageSettings,
// ProjectileOverrides), SelfLoadingFirearm (GetCyclicBolt, GetMagazineWells, FireControlGroup), CyclicBolt
// (AnimTransform, CycleLengthMeters), Recoil.recoilFactor, Magazine (RoundContainers, FollowerTransform,
// FollowerSpringTransform), Magazine.MagazineRoundContainer (Capacity, MaxVisibleRounds, Arrangement, RoundDiameter,
// FirstRoundPos, PerRoundOffset, ColumnCurvature, ColumnStraightLength), LocalPoint, Round (unfiredState, firedState),
// AttachmentMount.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Ballistics.Content;
using Footlong.Content;
using Footlong.FirearmModules;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class TemplateSheetRead
    {
        /// <summary>the sheet's kind of a game item: firearm, magazine, or round, or null for none of them</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ItemKind? KindOf(ItemDef def)
        {
            if (def == null) return null;
            if (def.HasProperty<ItemFirearmDef>()) return ItemKind.FirearmFromTemplate;
            if (def.HasProperty<ItemRoundContainerDef>()) return ItemKind.Magazine;
            if (def.HasProperty<ItemRoundDef>()) return ItemKind.Round;
            if (def.HasProperty<ItemMeleeWeaponDef>()) return ItemKind.Melee;
            if (def.HasProperty<ItemMuzzleDeviceDef>()) return ItemKind.MuzzleDevice;
            return null;
        }

        internal static string KindName(ItemKind k) => k == ItemKind.Round ? "round" : k == ItemKind.Magazine ? "magazine" : k == ItemKind.Melee ? "melee" : k == ItemKind.MuzzleDevice ? "muzzleDevice" : "firearm";

        /// <summary>
        /// null when a loaded template prefab passes the run time's own check of its kind, else why not: a magazine's and
        /// a gun's by TemplateCopy.CheckPrefab, a round's as RoundTemplates.MakePrefab checks it (a Round on the prefab).
        /// The template sheets and the content listing use it
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string PrefabProblem(ItemKind kind, string asked, ObjectHandle<GameObject> handle)
        {
            var prefab = handle?.Object;
            if (prefab == null) return "the template's prefab did not load";
            if (kind == ItemKind.Round) return prefab.GetComponent<Round>() == null ? "the template " + asked + " has no round on its prefab" : null;
            return TemplateCopy.CheckPrefab(new TemplateItem { Kind = kind, Asked = asked }, handle);
        }

        /// <summary>the sheet of a template whose prefab passed the run time's checks</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Read(TemplateSheetFile f, ItemDef def, ItemKind kind, GameObject root)
        {
            var paths = Objects(f, root);
            f.Value("mass", def.MassGrams / 1000.0);
            switch (kind)
            {
                case ItemKind.Round: Try(f, "the round's values", () => RoundPart(f, def, root, paths)); break;
                case ItemKind.Magazine: Try(f, "the magazine's values", () => MagazinePart(f, def, root, paths)); break;
                case ItemKind.Melee: Try(f, "the melee weapon's values", () => MeleePart(f, root, paths)); break;
                case ItemKind.MuzzleDevice: Try(f, "the muzzle device's values", () => MuzzleDevicePart(f, def, root, paths)); break;
                default: FirearmPart(f, def, root, paths); break;
            }
            if (kind != ItemKind.Round) Try(f, "the sounds", () => TemplateSheetSounds.Read(f, root, paths));
        }

        static void Try(TemplateSheetFile f, string what, Action a)
        {
            try { a(); }
            catch (Exception e) { f.Problem(what + " could not be read (" + e.GetType().Name + ": " + e.Message + ")"); }
        }

        // ------------------------------------------------------------------------------------------------ objects
        /// <summary>every object, root first, depth first in child order -> each transform's path</summary>
        static Dictionary<Transform, string> Objects(TemplateSheetFile f, GameObject rootGo)
        {
            var root = rootGo.transform;
            var paths = new Dictionary<Transform, string>();
            var stack = new Stack<Transform>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                string path;
                if (t == root) path = "";
                else
                {
                    string parent = paths[t.parent];
                    string seg = t.name;
                    int same = 0;
                    for (int i = 0; i < t.GetSiblingIndex(); i++) if (t.parent.GetChild(i).name == t.name) same++;
                    if (same > 0) seg += "#" + (same + 1);
                    path = parent.Length == 0 ? seg : parent + "/" + seg;
                }
                paths[t] = path;
                f.Objects.Add(Object(t, root, path, t == root ? null : paths[t.parent]));
                for (int i = t.childCount - 1; i >= 0; i--) stack.Push(t.GetChild(i));
            }
            return paths;
        }

        static SheetObject Object(Transform t, Transform root, string path, string parent)
        {
            var o = new SheetObject { Name = t.name, Path = path, Parent = parent, Active = t.gameObject.activeSelf };
            if (t != root)
            {
                o.Pos = V(root.InverseTransformPoint(t.position));
                o.Rot = Q(Quaternion.Inverse(root.rotation) * t.rotation);
                var s = Vector3.one;
                for (var x = t; x != null && x != root; x = x.parent) s = Vector3.Scale(s, x.localScale);
                o.Scale = V(s);
            }
            try { o.ByName = TemplateFields.FindByName(root, t.name) == t; } catch (Exception) { o.ByName = false; }
            var mesh = MeshOf(t);
            if (mesh != null) o.Box = new SheetBox { Center = V(mesh.bounds.center), Size = V(mesh.bounds.size) };
            var r = t.GetComponent<Renderer>();
            o.Drawn = r != null && r.enabled && ActiveUnder(t, root);
            foreach (var col in t.GetComponents<Collider>())
            {
                var c = Collider(col);
                if (c != null) o.Colliders.Add(c);
            }
            return o;
        }

        static bool ActiveUnder(Transform t, Transform root)
        {
            for (var x = t; x != null; x = x.parent)
            {
                if (!x.gameObject.activeSelf) return false;
                if (x == root) break;
            }
            return true;
        }

        /// <summary>the mesh an object draws (a mesh filter's, or a skinned renderer's), or null</summary>
        static Mesh MeshOf(Transform t)
        {
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) return mf.sharedMesh;
            var smr = t.GetComponent<SkinnedMeshRenderer>();
            return smr != null ? smr.sharedMesh : null;
        }

        static SheetCollider Collider(Collider col)
        {
            if (col == null) return null;
            var c = new SheetCollider { Trigger = col.isTrigger, Enabled = col.enabled };
            switch (col)
            {
                case BoxCollider b: c.Shape = "box"; c.Center = V(b.center); c.Size = V(b.size); break;
                case SphereCollider s: c.Shape = "sphere"; c.Center = V(s.center); c.Radius = s.radius; break;
                case CapsuleCollider k: c.Shape = "capsule"; c.Center = V(k.center); c.Radius = k.radius; c.Height = k.height; c.Axis = k.direction; break;
                case MeshCollider m:
                    c.Shape = "mesh";
                    c.Convex = m.convex;
                    if (m.sharedMesh != null) c.MeshBox = new SheetBox { Center = V(m.sharedMesh.bounds.center), Size = V(m.sharedMesh.bounds.size) };
                    break;
                default: return null;
            }
            return c;
        }

        /// <summary>the transforms' paths into the list, in the sheet's object order, each once</summary>
        static void Paths(TemplateSheetFile f, Dictionary<Transform, string> paths, List<Transform> ts, List<string> into)
        {
            var order = new List<string>();
            foreach (var o in f.Objects) order.Add(o.Path);
            var got = new List<string>();
            foreach (var t in ts) { var p = PathOf(paths, t); if (p != null && !got.Contains(p)) got.Add(p); }
            got.Sort((a, b) => order.IndexOf(a).CompareTo(order.IndexOf(b)));
            into.AddRange(got);
        }

        static string PathOf(Dictionary<Transform, string> paths, Transform t) => t != null && paths.TryGetValue(t, out var p) ? p : null;

        static SheetPoint PointAt(Transform t, Transform root, Dictionary<Transform, string> paths, bool bindable) => new SheetPoint
        {
            Path = PathOf(paths, t),
            Pos = V(root.InverseTransformPoint(t.position)),
            Rot = Q(Quaternion.Inverse(root.rotation) * t.rotation),
            Bindable = bindable,
        };

        // ------------------------------------------------------------------------------------------------ a gun
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void FirearmPart(TemplateSheetFile f, ItemDef def, GameObject root, Dictionary<Transform, string> paths)
        {
            var fs = f.Firearm = new SheetFirearm();
            var slf = root.GetComponent<SelfLoadingFirearm>();
            Try(f, "the gun's definition", () =>
            {
                var fd = def.GetProperty<ItemFirearmDef>();
                try { fs.Action = fd.Action.ToString(); } catch (Exception) { }
                fs.Calibers.AddRange(TemplateOwn.Ids((ExternalReference<RoundTypeDef>[])TemplateFields.Get(fd, "_roundTypes")));
                fs.Fits.AddRange(TemplateOwn.Ids((ExternalReference<RoundContainerTypeDef>[])TemplateFields.Get(fd, "_compatibleContainers")));
                f.Value("firearm.inaccuracyMOA", TemplateFields.Get(fd, "_inaccuracyMOA", float.NaN));
            });
            fs.Class = slf != null ? slf.GetType().Name : root.GetComponent<FirearmBase>()?.GetType().Name;
            Try(f, "the kind of action", () => fs.ActionKind = ActionTemplates.KindOf(root, def));
            if (slf == null && !ActionTemplates.Supported(fs.ActionKind))
            {
                f.Problem("the gun is " + ActionTemplates.Words(fs.ActionKind) + ", which this TubeKit version does not build on, so it has no roles or points");
                return;
            }

            // roles: what firearm.parts[].role finds
            foreach (var role in TemplateSheetFile.RoleNames)
                Try(f, "the role " + role, () =>
                {
                    var tr = FirearmTemplates.Role(root, role);
                    string p = PathOf(paths, tr);
                    if (p != null) f.Role(role, p);
                });
            // how the game moves the controls, which TubeKit for Unity draws the trigger pulled by and shows beside a part's
            // own motion: a gun's sheet always has the object, empty when it cannot be read
            fs.Motions = new List<KeyValuePair<string, List<SheetMotion>>>();
            Try(f, "the controls' motions", () => TemplateSheetMotions.Read(f, root, paths));

            // points: what firearm.points moves, then the well (read only)
            var rt = root.transform;
            foreach (var point in new[] { "muzzle", "action", "mainGrip", "foreGrip", "stock" })
                Try(f, "the point " + point, () =>
                {
                    var tr = FirearmTemplates.Point(root, point);
                    if (tr != null) f.Point(point, PointAt(tr, rt, paths, true));
                });
            Try(f, "the mounts", () =>
            {
                var names = new List<string>();
                foreach (var am in root.GetComponentsInChildren<AttachmentMount>(true))
                    if (am != null && !names.Contains(am.name)) names.Add(am.name);
                foreach (var n in names)
                {
                    var tr = FirearmTemplates.Point(root, "rail:" + n);
                    if (tr != null) f.Point("rail:" + n, PointAt(tr, rt, paths, true));
                }
            });
            // what the action and muzzle points move, from the run time's own lists, in the sheet's object order
            Try(f, "what the action point moves", () => Paths(f, paths, FirearmTemplates.ActionMoves(root, true), fs.ActionMoves));
            Try(f, "what the muzzle point moves", () => Paths(f, paths, FirearmTemplates.MuzzleMoves(root), fs.MuzzleMoves));
            // the template's muzzle mount types, the default of a package's firearm.muzzleMounts (MuzzleMounts.cs)
            Try(f, "the muzzle mount", () =>
            {
                var mount = MuzzleMounts.FirstBarrel(root, out _)?.muzzleAttachmentMount;
                var ids = new List<string>();
                foreach (var m in mount != null ? mount.Mounts ?? new AttachmentMount.Mount[0] : new AttachmentMount.Mount[0])
                {
                    string id = MuzzleMounts.TypeId(m);
                    if (id != null && !ids.Contains(id)) ids.Add(id);
                }
                fs.MuzzleMounts = ids;
            });
            // which hand may work each of the template's controls, the default of a package's firearm.hands (ControlHands.cs)
            Try(f, "the hands of the controls", () =>
            {
                var hands = new List<KeyValuePair<string, string>>();
                foreach (var kv in ControlHands.Read(root)) hands.Add(new KeyValuePair<string, string>(kv.Key, kv.Value));
                fs.Hands = hands;
            });
            Try(f, "the magazine well", () =>
            {
                var wells = root.GetComponent<FirearmBase>().GetMagazineWells();
                if (wells != null && wells.Length > 0 && wells[0] != null) f.Point("well", PointAt(wells[0].transform, rt, paths, false));
            });

            // fire modes: the definition's firing modes, then each selector position's type not listed yet (such as Safe)
            Try(f, "the fire modes", () =>
            {
                if (TemplateFields.Get<object>(def.GetProperty<ItemFirearmDef>(), "_firingModes", null) is IList modes)
                    foreach (var m in modes)
                    {
                        string ty = m?.ToString();
                        if (!string.IsNullOrEmpty(ty) && !fs.FireModes.Contains(ty)) fs.FireModes.Add(ty);
                    }
                if (slf == null) return;
                var sels = TemplateFields.Get<object>(TemplateFields.Get<object>(slf.FireControlGroup, "selectors", null), "selectors", null) as IList;
                if (sels == null) return;
                foreach (var s in sels)
                    if (TemplateFields.Get<object>(s, "selectorPositions", null) is IList ps)
                        foreach (var p in ps)
                        {
                            string ty = TemplateFields.Get<object>(p, "type", null)?.ToString();
                            if (!string.IsNullOrEmpty(ty) && !fs.FireModes.Contains(ty)) fs.FireModes.Add(ty);
                        }
            });

            // the values firearm.* changes, as the template has them
            Try(f, "the slide travel", () =>
            {
                if (slf == null) return;
                var bolt = slf.GetCyclicBolt(0);
                var at = bolt?.AnimTransform;
                if (at == null) return;
                f.Value("firearm.slideTravel", at.UseCustomAnimation ? at.FinalPose.position.magnitude : bolt.CycleLengthMeters);
            });
            Try(f, "the recoil", () =>
            {
                var recoil = root.GetComponent<Recoil>();
                f.Value("firearm.recoilFactor", recoil != null ? TemplateFields.Get(recoil, "recoilFactor", float.NaN) : float.NaN);
            });
        }

        // ------------------------------------------------------------------------------------------------ a magazine
        internal const int StackRounds = 6;

        /// <summary>a muzzle device: its muzzle and mounts as points, its thread's mount types and bore, and its suppression values</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void MuzzleDevicePart(TemplateSheetFile f, ItemDef def, GameObject root, Dictionary<Transform, string> paths)
        {
            var ms = f.MuzzleDevice = new SheetMuzzleDevice();
            var rt = root.transform;
            var dev = root.GetComponent<MuzzleDevice>();
            var att = root.GetComponent<Attachment>();
            if (def.TryGetProperty<ItemMuzzleDeviceDef>(out var md) && md != null) ms.Bore = TemplateFields.Get(md, "_boreDiameter", float.NaN);
            if (att != null && att.AttachPoints != null)
                foreach (var ap in att.AttachPoints)
                    foreach (var mt in ap.CompatibleMounts ?? new ExternalReference<MountTypeDef>[0])
                        if (!string.IsNullOrEmpty(mt.RefId) && !ms.MountTypes.Contains(mt.RefId)) ms.MountTypes.Add(mt.RefId);
            var muzzle = dev != null ? TemplateFields.Get<Transform>(dev, "muzzleTransform", null) : null;
            if (muzzle != null) f.Point("muzzle", PointAt(muzzle, rt, paths, true));
            foreach (var am in root.GetComponentsInChildren<AttachmentMount>(true))
            {
                f.Point(PackageReader.RailPoint + am.name, PointAt(am.transform, rt, paths, true));
                ms.Mounts.Add(am.name);
            }
            var props = dev != null ? TemplateFields.Get<object>(dev, "muzzleProperties", null) : null;
            if (props != null)
            {
                ms.Suppressed = TemplateFields.Get(props, "isSuppressed", false);
                f.Value("muzzleDevice.flashSuppression", TemplateFields.Get(props, "flashSuppression", float.NaN));
                f.Value("muzzleDevice.smokeSuppression", TemplateFields.Get(props, "smokeSuppression", float.NaN));
                f.Value("muzzleDevice.inaccuracyMOA", TemplateFields.Get(props, "inaccuracyMOA", float.NaN));
            }
        }

        /// <summary>a melee weapon: its blades as MeleeTemplates indexes them, its grab points and the grip point, and its blunt parts</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void MeleePart(TemplateSheetFile f, GameObject root, Dictionary<Transform, string> paths)
        {
            var ms = f.Melee = new SheetMelee();
            var rt = root.transform;
            var mw = root.GetComponent<MeleeWeapon>();
            if (mw == null) return;
            f.Value("melee.bluntDamage", TemplateFields.Get(mw, "bluntDamageMultiplier", float.NaN));
            var blades = MeleeTemplates.Blades(root);
            for (int k = 0; k < blades.Count; k++)
            {
                var b = blades[k];
                if (b == null) continue;
                var sb = new SheetBlade
                {
                    Index = k,
                    At = PointAt(b.transform, rt, paths, true),
                    Length = TemplateFields.Get(b, "length", float.NaN),
                    Width = TemplateFields.Get(b, "width", float.NaN),
                    Sharpness = TemplateFields.Get(b, "sharpness", float.NaN),
                    Point = TemplateFields.Get(b, "hasPoint", false),
                };
                foreach (var c in TemplateFields.Get<Collider[]>(b, "colliders", null) ?? new Collider[0])
                {
                    string p = c != null ? PathOf(paths, c.transform) : null;
                    if (p != null && !sb.Colliders.Contains(p)) sb.Colliders.Add(p);
                }
                ms.Blades.Add(sb);
            }
            var gps = MeleeTemplates.GrabPoints(root);
            foreach (var g in gps) { string p = PathOf(paths, g.transform); if (p != null) ms.GrabPoints.Add(p); }
            ms.GripOnRoot = MeleeTemplates.GripOnRoot(root);
            if (gps.Count > 0) f.Point("grip", PointAt(gps[0].transform, rt, paths, true));
            if (TemplateFields.Get<object>(mw, "blunts", null) is System.Collections.IList blunts)
                foreach (var bl in blunts)
                {
                    var list = new List<string>();
                    foreach (var c in TemplateFields.Get<Collider[]>(bl, "colliders", null) ?? new Collider[0])
                    {
                        string p = c != null ? PathOf(paths, c.transform) : null;
                        if (p != null && !list.Contains(p)) list.Add(p);
                    }
                    ms.Blunts.Add(list);
                }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void MagazinePart(TemplateSheetFile f, ItemDef def, GameObject root, Dictionary<Transform, string> paths)
        {
            var ms = f.Magazine = new SheetMagazine();
            var cd = def.GetProperty<ItemRoundContainerDef>();
            ms.Fit = TemplateFields.RefIdOf(TemplateFields.Get(cd, "_type"));
            ms.Calibers.AddRange(TemplateOwn.Ids((ExternalReference<RoundTypeDef>[])TemplateFields.Get(cd, "_compatibleRoundTypes")));
            ms.Container = TemplateFields.Get(cd, "_containerType")?.ToString();
            var mag = root.GetComponent<Magazine>();
            if (mag == null) return;
            ms.Follower = PathOf(paths, mag.FollowerTransform);
            ms.Spring = PathOf(paths, mag.FollowerSpringTransform);
            foreach (var d in TemplateFields.Get<Transform[]>(mag, "followerDummyRounds", null) ?? new Transform[0])
            {
                string p = PathOf(paths, d);
                if (p != null && !ms.ShownRounds.Contains(p)) ms.ShownRounds.Add(p);
            }
            var rcs = mag.RoundContainers;
            ms.Containers = rcs != null ? rcs.Length : 0;
            var rc = rcs != null && rcs.Length > 0 ? rcs[0] : null;
            if (rc == null) return;
            var rt = root.transform;
            ms.Arrangement = rc.Arrangement.ToString();
            f.Value("magazine.capacity", rc.Capacity);
            f.Value("magazine.visibleRounds", rc.MaxVisibleRounds);
            f.Value("magazine.stack.spacing", rc.RoundDiameter);
            f.Value("magazine.stack.straight", rc.ColumnStraightLength);
            f.Value("magazine.stack.curveRadius", rc.ColumnCurvature != 0f ? 1.0 / System.Math.Abs(rc.ColumnCurvature) : double.NaN);
            var po = rc.PerRoundOffset;
            ms.PerRound = new SheetPoint { Pos = V(po.position), Rot = Q(po.rotation) };
            // the first rounds of each round list, placed by the game's own Magazine.CalcRoundPoses for a list that holds
            // that many (StackRounds, or the capacity when it is less)
            for (int i = 0; i < rcs.Length; i++)
            {
                var stack = new List<SheetPoint>();
                ms.Stacks.Add(stack);
                if (rcs[i] == null) continue;
                int n = System.Math.Min(StackRounds, rcs[i].Capacity);
                if (n <= 0) continue;
                int list = i;
                Try(f, "the places of round list " + i, () =>
                {
                    var places = mag.CalcRoundPoses(list, out _, out _, out _, n);
                    var mt = mag.transform;
                    foreach (var pl in places ?? new Pose[0])
                        stack.Add(new SheetPoint
                        {
                            Pos = V(rt.InverseTransformPoint(mt.TransformPoint(pl.position))),
                            Rot = Q(Quaternion.Inverse(rt.rotation) * mt.rotation * pl.rotation),
                        });
                });
            }
            // the first round list's numbers, for the round preview: the magazine is on the root, so its frame is the root's
            Try(f, "the stack's numbers", () =>
            {
                var c = MagazineStackGame.ColumnOf(mag, 0, false);
                if (c == null) return;
                ms.Column = new SheetColumn
                {
                    Spacing = c.Spacing, Axis = c.Axis, CurveAxis = c.CurveAxis, Curvature = c.Curvature, Straight = c.Straight,
                    RoundLength = c.RoundLength, DoubleAngle = c.DoubleAngle, StartSide = c.StartSide, StraightRounds = c.StraightRounds,
                    BlendRounds = c.BlendRounds, Capacity = c.Capacity, VisibleRounds = c.VisibleRounds, FollowerMoves = c.FollowerMoves,
                    FollowerRest = c.FollowerRestPos != null ? new SheetPoint { Pos = c.FollowerRestPos, Rot = Q(Qt(c.FollowerRestRot)) } : null,
                    FollowerParent = c.FollowerParentPos != null ? new SheetPoint { Pos = c.FollowerParentPos, Rot = Q(Qt(c.FollowerParentRot)) } : null,
                    FollowerOffset = c.FollowerOffset,
                    FollowerPose = new SheetPoint { Pos = c.FollowerPosePos, Rot = Q(Qt(c.FollowerPoseRot)) },
                    FollowerByLastRound = c.FollowerByLastRound, Dummies = c.Dummies, DummyStart = c.DummyStart,
                };
            });
            var first = rc.FirstRoundPos;
            if (first != null)
            {
                // in the magazine's own frame: into the root's
                var mt = mag.transform;
                ms.TopRound = new SheetPoint
                {
                    Pos = V(rt.InverseTransformPoint(mt.TransformPoint(first.localPosition))),
                    Rot = Q(Quaternion.Inverse(rt.rotation) * mt.rotation * first.localRotation),
                };
            }
        }

        // ------------------------------------------------------------------------------------------------ a round
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void RoundPart(TemplateSheetFile f, ItemDef def, GameObject root, Dictionary<Transform, string> paths)
        {
            var rs = f.Round = new SheetRound();
            var rd = def.GetProperty<ItemRoundDef>();
            rs.Caliber = TemplateFields.RefIdOf(TemplateFields.Get(rd, "_parentType"));
            int count = TemplateFields.Get(rd, "_numProjectiles", -1);
            f.Value("round.projectiles", count >= 0 ? count : double.NaN);
            f.Value("round.velocity", TemplateFields.Get(rd, "_baseProjectileVelocity", float.NaN));
            f.Value("round.spread", TemplateFields.Get(rd, "_baseProjectileSpread", float.NaN));
            f.Value("round.inaccuracy", TemplateFields.Get(rd, "_inaccuracyMOA", float.NaN));
            rs.PressurePsi = TemplateFields.Get(rd, "_basePressurePSI", float.NaN);
            rs.RecoilMultiplier = TemplateFields.Get(rd, "_recoilMultiplier", float.NaN);
            Try(f, "the projectile", () =>
            {
                rs.Projectile = TemplateFields.RefIdOf(TemplateFields.Get(rd, "_projectileDef"));
                var p = SceneAssets.Lookup<ProjectileDefinition>(rs.Projectile);
                if (p == null) { f.Problem("the projectile " + (rs.Projectile ?? "(none)") + " is not in the game's content"); return; }
                var shape = p.Shape;
                double mm = shape.ReferenceDiameter;
                f.Value("round.projectile.mass", shape.MassKg);
                f.Value("round.projectile.diameter", mm / 1000.0);
                f.Value("round.projectile.length", shape.TotalLength * mm / 1000.0);
                rs.DamageMultiplier = p.DamageSettings.DamageMultiplier;
                rs.DragMultiplier = p.ProjectileOverrides.AirDragMultiplier;
            });
            var round = root.GetComponent<Round>();
            if (round == null) return;
            rs.LiveBox = State(round.unfiredState, root.transform, paths, rs.Live);
            rs.SpentBox = State(round.firedState, root.transform, paths, rs.Spent);
        }

        /// <summary>a visual state's objects into the list, and the box around what they draw, in the root's frame</summary>
        static SheetBox State(Round.VisualState vs, Transform root, Dictionary<Transform, string> paths, List<string> into)
        {
            bool any = false;
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            foreach (var go in vs?.gameObjects ?? new GameObject[0])
            {
                if (go == null) continue;
                string p = PathOf(paths, go.transform);
                if (p != null) into.Add(p);
                foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                {
                    var mesh = MeshOf(tr);
                    if (mesh == null) continue;
                    var b = mesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        var w = root.InverseTransformPoint(tr.TransformPoint(corner));
                        if (!any) { lo = hi = w; any = true; }
                        else { lo = Vector3.Min(lo, w); hi = Vector3.Max(hi, w); }
                    }
                }
            }
            return any ? new SheetBox { Center = V((lo + hi) * 0.5f), Size = V(hi - lo) } : null;
        }

        // ------------------------------------------------------------------------------------------------ numbers
        static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };

        static Quaternion Qt(float[] q) => new Quaternion(q[0], q[1], q[2], q[3]);

        static float[] Q(Quaternion q)
        {
            float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (n < 1e-6f) return new float[] { 0, 0, 0, 1 };
            return new[] { q.x / n, q.y / n, q.z / n, q.w / n };
        }
    }
}
