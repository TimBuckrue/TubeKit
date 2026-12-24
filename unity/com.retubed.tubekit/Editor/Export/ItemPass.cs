// One item prefab, walked once: the editor's checks and, when a package is being built,
// the item's part of it. Validate runs it without a PackageBuild: the same checks, and nothing is added to a package.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    /// <summary>What the items of one package share: material IDs, and the objects behind the package's IDs.</summary>
    internal sealed class ExportShared
    {
        internal readonly Dictionary<Material, string> MaterialIds = new Dictionary<Material, string>();
        internal readonly Dictionary<string, Material> MaterialById = new Dictionary<string, Material>(StringComparer.Ordinal);
        internal readonly Dictionary<Material, bool> Supported = new Dictionary<Material, bool>();
        internal readonly Dictionary<int, UnityEngine.Object> MeshContext = new Dictionary<int, UnityEngine.Object>();
        internal readonly Dictionary<string, UnityEngine.Object> SoundContext = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
        /// <summary>The calibers and magazine fits of the mod's own that own:&lt;id&gt; references name. Not known: not checked.</summary>
        internal DefinitionSet Definitions = new DefinitionSet(null, null);
    }

    internal sealed partial class ItemPass
    {
        internal sealed class Node
        {
            internal GameObject Go;
            internal string Name;
            internal Node Parent;
            /// <summary>the extra node for a root that holds a mesh, a collider, a light, or a role</summary>
            internal bool IsRoot;
            /// <summary>the node's space to the item's space (the root's own transform left out)</summary>
            internal Matrix4x4 ToItem = Matrix4x4.identity;
            internal string Role;
            /// <summary>the components behind Pkg.Colliders, in the same order</summary>
            internal readonly List<Collider> Colliders = new List<Collider>();
            internal Light Light;
            internal MeshRenderer Renderer;
            internal PkgNode Pkg;
        }

        internal sealed class Grip
        {
            internal GameObject Go;
            internal TubeKitGrabPoint Point;
            internal Node Node;
            internal Matrix4x4 ToItem = Matrix4x4.identity;
        }

        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");
        const float ScaleTolerance = 1e-4f;

        internal readonly GameObject Root;
        internal readonly TubeKitItem Item;
        /// <summary>the item's ID for messages: its ID, else the root's name</summary>
        internal readonly string Id;
        internal readonly List<Node> Nodes = new List<Node>();
        internal readonly List<Grip> Grips = new List<Grip>();
        /// <summary>the grab points written, in the order of Pkg.Grab.Points</summary>
        internal readonly List<Grip> WrittenGrips = new List<Grip>();
        internal readonly List<TubeKitToggle> Toggles = new List<TubeKitToggle>();
        internal PkgItem Pkg;
        /// <summary>the errors this item has from the editor's checks</summary>
        internal int Errors;

        readonly IssueList issues;
        readonly PackageBuild build;
        readonly ExportShared shared;
        readonly int index;
        bool attachment;
        readonly HashSet<string> toggleNames = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> ignored = new List<string>();
        long triangles;
        bool anyDrawn, anyCollider, anySensorBox;
        Bounds drawnBounds, colliderBounds, sensorBounds;
        readonly HashSet<Texture> bigTextures = new HashSet<Texture>();

        internal ItemPass(GameObject root, IssueList issues, PackageBuild build, ExportShared shared, int index)
        {
            Root = root;
            this.issues = issues;
            this.build = build;
            this.shared = shared ?? new ExportShared();
            this.index = index;
            Item = root != null ? root.GetComponent<TubeKitItem>() : null;
            Id = Item != null && !string.IsNullOrEmpty(Item.id) ? Item.id : root != null ? root.name : null;
        }

        // ------------------------------------------------------------------------------------------ issues
        internal Issue Error(string message, UnityEngine.Object context)
        {
            Errors++;
            return issues.Error(message, context, Id);
        }

        Issue Warn(string message, UnityEngine.Object context) { return issues.Warning(message, context, Id); }

        Issue Note(string message, UnityEngine.Object context) { return issues.Info(message, context, Id); }

        string Who(GameObject go) { return ExportText.Who(go, Root); }

        // ------------------------------------------------------------------------------------------ the pass
        internal void Run()
        {
            if (Root == null) { Error("An item in the list is missing. Remove the empty entry.", null); return; }
            if (Item == null)
            {
                Error(Root.name + " has no TubeKit Item on its root. Add one, or pick the item's root.", Root);
                return;
            }
            string kind = FindKind();
            attachment = kind == "attachment";
            if (template)
                Pkg = new PkgItem
                {
                    // the template supplies the mass unless the kind's component sets it, and every other physics value
                    Index = index,
                    Id = Item.id ?? "",
                    Kind = kind,
                    Name = Item.displayName ?? "",
                    Mass = TemplateMass.set ? TemplateMass.value : 1f,
                    HasMass = TemplateMass.set,
                };
            else
                Pkg = new PkgItem
                {
                    Index = index,
                    Id = Item.id ?? "",
                    Kind = kind,
                    Name = Item.displayName ?? "",
                    Mass = Item.mass,
                    HasMass = true,
                    RecoilMass = Item.overrideRecoilMass ? Item.recoilMass : (float?)null,
                    Drag = Item.drag,
                    AngularDrag = Item.angularDrag,
                    Gravity = Item.gravity,
                    Kinematic = Item.kinematic,
                };
            string cid = (Item.contentId ?? "").Trim();
            if (cid.Length > 0) Pkg.ContentId = cid;

            CheckFields(cid);
            bool rootHolds = RootHolds();
            CheckRootScale(rootHolds);
            if (Root.GetComponent<TubeKitGrabPoint>() != null)
                Error("The root has a TubeKit Grab Point. Put grab points on empty children of the nodes they hang on.", Root.GetComponent<TubeKitGrabPoint>());
            if (Root.GetComponent<TubeKitShowWhen>() != null)
                Error("The root has a TubeKit Show When, which would hide only its own parts. Put it on a child node.", Root.GetComponent<TubeKitShowWhen>());
            if (Root.GetComponent<TubeKitPart>() != null)
                Error("The root has a TubeKit Part. The root is the template's root and is not drawn as a part. Put the part on a child node.", Root.GetComponent<TubeKitPart>());

            // the tree
            if (rootHolds) Nodes.Add(new Node { Go = Root, Name = Root.name, IsRoot = true });
            Walk(Root.transform, null, Matrix4x4.identity);
            CheckNodeNames();

            // toggles first: nodes name them
            DoToggles();
            foreach (var n in Nodes) DoNode(n);
            CheckRoles();
            DoGrab();
            DoAttachment();
            DoTemplateKind();
            DoMountCovers();                        // format 8 (ItemPassMuzzle.cs)
            DoParts();                              // format 6: lasers, sights, scopes, and mounts (ItemPassParts.cs)
            DoHandShapes();
            DoSounds();
            DoVendo();
            DoHub();
            NoteIgnored();
            AuthorChecks();
            SheetChecks();
        }

        bool RootHolds()
        {
            var r = Root;
            return r.GetComponent<MeshRenderer>() != null || r.GetComponent<SkinnedMeshRenderer>() != null
                   || (r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null)
                   || r.GetComponent<Collider>() != null || r.GetComponent<Light>() != null
                   || r.GetComponent<TubeKitAttachPoint>() != null || r.GetComponent<TubeKitMountSensor>() != null
                   || r.GetComponent<TubeKitPoint>() != null || r.GetComponent<TubeKitGamePart>() != null;
        }

        void Walk(Transform t, Node parent, Matrix4x4 parentToItem)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                var go = c.gameObject;
                // a reference item is the author's own view: left out with all under it, said once, tagged or not
                var reference = go.GetComponent<TubeKitReference>();
                if (reference != null)
                {
                    Note(ReferenceItem.LeftOutLine(reference), reference);
                    continue;
                }
                if (!go.activeSelf || go.CompareTag("EditorOnly")) continue;
                var toItem = parentToItem * Matrix4x4.TRS(c.localPosition, c.localRotation, c.localScale);
                if (go.GetComponent<TubeKitItem>() != null)
                {
                    Error(Who(go) + " has a TubeKit Item of its own. A prefab holds one item. Make it a prefab of its own, or remove the component.", go);
                    continue;
                }
                var hs = go.GetComponent<TubeKitHandShapes>();
                if (hs != null) handComponents.Add(hs);
                var gp = go.GetComponent<TubeKitGrabPoint>();
                if (gp != null)
                {
                    Grips.Add(new Grip { Go = go, Point = gp, Node = parent, ToItem = toItem });
                    continue;
                }
                if (IsHandHolder(go)) continue;          // holds hand shapes only: not a node (ItemPassHands.cs)
                if (go.GetComponent<TubeKitToggle>() != null)
                    Warn(Who(go) + " has a TubeKit Toggle, which works only on the item's root. Move it to the root.", go.GetComponent<TubeKitToggle>());
                KindOnChild(go);
                var node = new Node { Go = go, Name = go.name, Parent = parent, ToItem = toItem };
                Nodes.Add(node);
                Walk(c, node, toItem);
            }
        }

        // ------------------------------------------------------------------------------------------ the root's fields
        void CheckFields(string cid)
        {
            var item = Item;
            string id = item.id ?? "";
            if (id.Length == 0)
            {
                var i = Error("The item has no ID. Set one with letters, digits, and underscores, and keep it between releases.", item);
                i.FixLabel = "Make an ID from the name";
                i.Fix = () => ExportFix.Change("Set item ID", item, () =>
                    item.id = ExportText.MakeId(string.IsNullOrWhiteSpace(item.displayName) ? item.gameObject.name : item.displayName));
            }
            else if (!IdChars.IsMatch(id))
            {
                var i = Error("The ID " + id + " may hold only letters, digits, and underscores. Change it.", item);
                i.FixLabel = "Fix the ID";
                i.Fix = () => ExportFix.Change("Fix item ID", item, () => item.id = ExportText.MakeId(item.id));
            }
            if (string.IsNullOrWhiteSpace(item.displayName))
            {
                var i = Error("The item has no display name. Set the name the game shows.", item);
                i.FixLabel = "Use the GameObject's name";
                i.Fix = () => ExportFix.Change("Set display name", item, () => item.displayName = item.gameObject.name);
            }
            if (cid.Length > 0 && (!cid.StartsWith("extref://", StringComparison.Ordinal) || cid.Length <= 9 || cid.IndexOf(' ') >= 0))
                Error("The content ID " + cid + " must be a full content ID that starts with extref://. Leave it empty for the default.", item);
            if (template)
            {
                // TubeKit Item's physics values are the template's: only the kind's own Mass is read
                if (TemplateMass.set && !(TemplateMass.value > 0f)) Error("The " + KindLabel + "'s Mass must be above 0 kilograms. Turn it off for the template's.", KindComponent);
                return;
            }
            if (!(item.mass > 0f)) Error("The mass must be above 0 kilograms.", item);
            if (item.overrideRecoilMass && !(item.recoilMass > 0f)) Error("The recoil mass must be above 0 kilograms.", item);
            if (!(item.drag >= 0f)) Error("The drag must be 0 or more.", item);
            if (!(item.angularDrag >= 0f)) Error("The angular drag must be 0 or more.", item);
        }

        void CheckRootScale(bool rootHolds)
        {
            var t = Root.transform;
            var s = t.localScale;
            if (Mathf.Abs(s.x - 1f) <= ScaleTolerance && Mathf.Abs(s.y - 1f) <= ScaleTolerance && Mathf.Abs(s.z - 1f) <= ScaleTolerance) return;
            bool uniform = Mathf.Abs(s.x - s.y) <= ScaleTolerance && Mathf.Abs(s.x - s.z) <= ScaleTolerance && Mathf.Abs(s.x) > 1e-6f;
            if (!uniform)
            {
                Error("The root has a scale of " + ExportText.Vec(s) + ". The root's scale must be 1. Set it to 1 and scale its children instead.", t);
                return;
            }
            if (rootHolds)
            {
                Error("The root has a scale of " + ExportText.Num(s.x) + ". The root's scale must be 1. Move the root's mesh, colliders, and light to a child, then set the root's scale to 1 and scale the child.", t);
                return;
            }
            var i = Error("The root has a scale of " + ExportText.Num(s.x) + ". The root's scale must be 1. Use the fix to move the scale into its children.", t);
            i.FixLabel = "Move the scale into the children";
            i.Fix = () =>
            {
                var targets = new List<UnityEngine.Object> { t };
                for (int k = 0; k < t.childCount; k++) targets.Add(t.GetChild(k));
                ExportFix.Change("Move scale into children", targets, () =>
                {
                    float f = t.localScale.x;
                    for (int k = 0; k < t.childCount; k++)
                    {
                        var c = t.GetChild(k);
                        c.localPosition *= f;
                        c.localScale *= f;
                    }
                    t.localScale = Vector3.one;
                });
            };
        }

        void CheckNodeNames()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var later = new List<GameObject>();
            var dupNames = new List<string>();
            foreach (var n in Nodes)
            {
                if (string.IsNullOrEmpty(n.Name)) { later.Add(n.Go); continue; }
                if (!seen.Add(n.Name))
                {
                    later.Add(n.Go);
                    if (!dupNames.Contains(n.Name)) dupNames.Add(n.Name);
                }
            }
            if (later.Count == 0) return;
            string msg = dupNames.Count == 0
                ? "A node has no name. Every node needs a name that is unique in the item."
                : "More than one node is named " + ExportText.List(dupNames) + ". Node names must be unique in the item.";
            var i = Error(msg, later[0]);
            var others = new List<GameObject>();
            foreach (var n in Nodes) if (!later.Contains(n.Go)) others.Add(n.Go);
            var renamed = later.ToArray();
            i.FixLabel = "Make names unique";
            i.Fix = () => ExportFix.Change("Make node names unique", renamed, () =>
            {
                var taken = new HashSet<string>(StringComparer.Ordinal);
                foreach (var o in others) if (o != null) taken.Add(o.name);
                foreach (var go in renamed)
                {
                    if (go == null) continue;
                    string b = string.IsNullOrEmpty(go.name) ? "Node" : go.name, name = b;
                    for (int k = 2; taken.Contains(name); k++) name = b + " " + k;
                    go.name = name;
                    taken.Add(name);
                }
            });
        }

        // ------------------------------------------------------------------------------------------ toggles
        void DoToggles()
        {
            foreach (var t in Root.GetComponents<TubeKitToggle>())
            {
                if (t == null) continue;
                if (template)
                {
                    Warn("A " + KindLabel + " has no toggles, so the TubeKit Toggle " + (t.toggleName ?? "") + " is left out. Remove it.", t);
                    continue;
                }
                Toggles.Add(t);
                string name = t.toggleName ?? "";
                if (name.Length == 0) { Error("A TubeKit Toggle on the root has no name. Set its Toggle Name.", t); continue; }
                if (!toggleNames.Add(name)) { Error("More than one toggle is named " + name + ". Give each toggle a unique name.", t); continue; }
                if (!(t.maxPress > 0f)) Error("The toggle " + name + " has a Max Press of 0. Set it above 0 seconds.", t);
                if (attachment && t.button == ToggleButton.Primary)
                    Warn("The toggle " + name + " uses the Primary button. On an attachment, Primary also takes a held attachment off its mount. Use Secondary or Trigger.", t);
                Pkg.Toggles.Add(new PkgToggle
                {
                    Name = name,
                    Button = t.button == ToggleButton.Primary ? "primary" : t.button == ToggleButton.Trigger ? "trigger" : "secondary",
                    On = t.startsOn,
                    WhileAttached = t.worksWhileAttached,
                    MaxPress = t.maxPress,
                    SoundOn = Sound(t.soundOn, t),
                    SoundOff = Sound(t.soundOff, t),
                });
            }
        }

        string Sound(AudioClip clip, UnityEngine.Object context)
        {
            if (clip == null || build == null) return null;
            string id = build.AddSound(clip, context);
            if (id != null) shared.SoundContext[id] = clip;
            return id;
        }

        // ------------------------------------------------------------------------------------------ a node
        void DoNode(Node node)
        {
            var go = node.Go;
            var n = new PkgNode { Name = node.Name, Parent = node.Parent?.Name };
            node.Pkg = n;
            Pkg.Nodes.Add(n);
            if (!node.IsRoot)
            {
                var t = go.transform;
                n.Pos = V3(t.localPosition);
                n.Rot = Rot(t.localRotation);
                n.Scale = V3(t.localScale);
                if (t.localScale.x == 0f || t.localScale.y == 0f || t.localScale.z == 0f)
                    Error(Who(go) + " has a scale of 0 on an axis. Give every axis a scale other than 0.", t);
                var sw = go.GetComponent<TubeKitShowWhen>();
                if (sw != null && template)
                    Warn(Who(go) + " has a TubeKit Show When, which a " + KindLabel + " does not use, so it is always shown. Remove it.", sw);
                else if (sw != null)
                {
                    string tn = sw.toggleName ?? "";
                    if (tn.Length == 0) Error(Who(go) + " has a TubeKit Show When with no toggle name. Set the name of a TubeKit Toggle on the root.", sw);
                    else if (!toggleNames.Contains(tn))
                        Error(Who(go) + " is shown when the toggle " + tn + " is on, and the item has no toggle of that name. Add a TubeKit Toggle named " + tn + " to the root, or change the name.", sw);
                    else n.ShowWhen = tn;
                }
            }
            DoRole(node);
            if (!DoGamePart(node)) DoMesh(node);
            DoColliders(node);
            DoLight(node);
        }

        void DoRole(Node node)
        {
            var go = node.Go;
            var ap = go.GetComponent<TubeKitAttachPoint>();
            var ms = go.GetComponent<TubeKitMountSensor>();
            // a gun's points are firearm.points, not node roles: a node may hold several of them
            TubeKitPoint pt = null;
            int points = 0;
            foreach (var p in go.GetComponents<TubeKitPoint>())
            {
                if (p == null || TakeGunPoint(node, p)) continue;
                pt = p;
                points++;
            }
            int count = (ap != null ? 1 : 0) + (ms != null ? 1 : 0) + points;
            if (count == 0) return;
            if (count > 1)
            {
                Error(Who(go) + " has more than one of TubeKit Attach Point, Mount Sensor, and Point. A node has one role. Keep one.", go);
                return;
            }
            if ((ap != null || ms != null) && !attachment)
            {
                Error(Who(go) + " has a TubeKit " + (ap != null ? "Attach Point" : "Mount Sensor") + ", which is only for an attachment. Set the item's kind to Attachment, or remove the component.",
                      ap != null ? (UnityEngine.Object)ap : ms);
                return;
            }
            string role = ap != null ? "attachPoint" : ms != null ? "mountTrigger"
                : pt.role == PointRole.Magazine ? "magazine" : pt.role == PointRole.Ejection ? "ejection" : "muzzle";
            node.Role = role;
            node.Pkg.Role = role;
        }

        static string RoleName(string role)
        {
            switch (role)
            {
                case "attachPoint": return "attach point";
                case "mountTrigger": return "mount sensor";
                case "muzzle": return "muzzle point";
                case "magazine": return "magazine point";
                default: return "ejection point";
            }
        }

        void CheckRoles()
        {
            var seen = new Dictionary<string, Node>(StringComparer.Ordinal);
            foreach (var n in Nodes)
            {
                if (n.Role == null) continue;
                if (seen.TryGetValue(n.Role, out var first))
                {
                    Error(Who(first.Go) + " and " + Who(n.Go) + " are both the " + RoleName(n.Role) + ". An item has one. Remove the component from one of them.", n.Go);
                    n.Pkg.Role = null;
                    n.Role = null;
                }
                else seen[n.Role] = n;
            }
        }

        // ------------------------------------------------------------------------------------------ mesh and materials
        void DoMesh(Node node)
        {
            var go = node.Go;
            var smr = go.GetComponent<SkinnedMeshRenderer>();
            if (smr != null)
            {
                Error(Who(go) + " has a Skinned Mesh Renderer, which TubeKit cannot export. Use a Mesh Filter and a Mesh Renderer.", smr);
                return;
            }
            var mr = go.GetComponent<MeshRenderer>();
            var mf = go.GetComponent<MeshFilter>();
            if (mr == null)
            {
                if (mf != null && mf.sharedMesh != null)
                    Warn(Who(go) + " has a mesh but no Mesh Renderer, so it draws nothing. Add a Mesh Renderer, or remove the Mesh Filter.", mf);
                return;
            }
            if (!mr.enabled)
            {
                Note(Who(go) + " has a disabled Mesh Renderer, so its mesh is left out. Enable it to export the mesh.", mr);
                return;
            }
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null)
            {
                Error(Who(go) + " has a Mesh Renderer but no mesh. Set the mesh on its Mesh Filter, or remove the Mesh Renderer.", mr);
                return;
            }
            string prim = PrimitiveOf(mesh);
            int need = prim != null ? 1 : mesh.subMeshCount;
            if (need < 1)
            {
                Error(Who(go) + " has the mesh " + mesh.name + ", which has no submeshes. Use another mesh.", mf);
                return;
            }
            var mats = mr.sharedMaterials;
            bool ok = true;
            if (mats.Length != need)
            {
                Error(Who(go) + " has " + ExportText.Plural(mats.Length, "material", "materials") + " for " + ExportText.Plural(need, "submesh", "submeshes")
                      + ". Give its Mesh Renderer exactly " + need + ".", mr);
                ok = false;
            }
            for (int k = 0; k < mats.Length; k++)
            {
                if (mats[k] == null)
                {
                    Error(Who(go) + " has an empty material slot (Element " + k + "). Set a material in it.", mr);
                    ok = false;
                }
                else if (!IsSupported(mats[k])) ok = false;
            }
            if (!ok) return;

            node.Renderer = mr;
            for (int s = 0; s < mesh.subMeshCount; s++)
                if (mesh.GetTopology(s) == MeshTopology.Triangles) triangles += mesh.GetIndexCount(s) / 3;
            Encapsulate(ref drawnBounds, ref anyDrawn, node.ToItem, mesh.bounds);
            foreach (var m in mats) CheckTextures(m);

            var n = node.Pkg;
            n.CastShadows = mr.shadowCastingMode != ShadowCastingMode.Off;
            if (build == null) return;
            if (prim != null) n.Primitive = prim;
            else
            {
                int id = build.AddMesh(mesh, go);
                if (id < 0) { Errors++; return; }
                n.Mesh = id;
                shared.MeshContext[id] = mesh;
            }
            foreach (var m in mats) n.Materials.Add(MaterialId(m, go));
            // a normal map needs tangents: when the mesh carries none, the game computes them (flag 64)
            if (n.Mesh.HasValue)
            {
                var layout = build.Doc.Mesh(n.Mesh.Value);
                const int Normals = 1, Tangents = 2, Uv0 = 4, ComputeTangents = 64;
                if (layout != null && (layout.Flags & Tangents) == 0 && (layout.Flags & Normals) != 0 && (layout.Flags & Uv0) != 0)
                    foreach (var id in n.Materials)
                    {
                        var d = build.Doc.Material(id);
                        if (d != null && !string.IsNullOrEmpty(d.Normal)) { layout.Flags |= ComputeTangents; break; }
                    }
            }
            // format 9: vertex colors need a mesh that has them
            string noColors = MaterialBridge.VertexColorsWithout(build.Doc, n.Mesh, n.Materials);
            if (noColors != null)
                Warn(Who(go) + " has no vertex colors, so Vertex Colors on the material " + noColors + " has nothing to tint with. Use a mesh with vertex colors, or set Vertex Colors to 0.", mr);
        }

        bool IsSupported(Material m)
        {
            if (shared.Supported.TryGetValue(m, out bool ok))
            {
                if (!ok) Errors++;
                return ok;
            }
            ok = m.shader != null && MaterialBridge.IsSupported(m.shader);
            shared.Supported[m] = ok;
            if (!ok)
                Error("The material " + m.name + " uses the shader " + (m.shader != null ? m.shader.name : "(none)") + ", which TubeKit cannot export. Change it to URP Lit, Simple Lit, or Unlit, or to "
                      + MaterialBridge.PreviewShader + ".", m);
            return ok;
        }

        string MaterialId(Material m, UnityEngine.Object context)
        {
            if (shared.MaterialIds.TryGetValue(m, out var id)) return id;
            string b = string.IsNullOrEmpty(m.name) ? "Material" : m.name;
            id = b;
            for (int k = 2; shared.MaterialById.ContainsKey(id); k++) id = b + " " + k;
            shared.MaterialIds[m] = id;
            shared.MaterialById[id] = m;
            var d = MaterialBridge.Export(m, id, build, m);
            if (d != null)
            {
                d.Id = id;
                if (!build.Doc.Materials.Contains(d) && build.Doc.Material(id) == null) build.Doc.Materials.Add(d);
            }
            return id;
        }

        void CheckTextures(Material m)
        {
            int[] ids;
            try { ids = m.GetTexturePropertyNameIDs(); }
            catch (Exception) { return; }
            foreach (int pid in ids)
            {
                var tex = m.GetTexture(pid);
                if (tex == null || (tex.width <= 4096 && tex.height <= 4096) || !bigTextures.Add(tex)) continue;
                Warn("The texture " + tex.name + " of the material " + m.name + " is " + tex.width + " x " + tex.height + ", above 4096 pixels on a side. Use a texture of 4096 or less.", tex);
            }
        }

        static readonly PrimitiveType[] primitiveTypes = { PrimitiveType.Sphere, PrimitiveType.Cube, PrimitiveType.Cylinder, PrimitiveType.Quad, PrimitiveType.Capsule };
        static Mesh[] editorShapes, oldShapes;

        /// <summary>
        /// the package name of one of the editor's own built-in meshes, those GameObject.CreatePrimitive gives (the cube,
        /// the quad, and New-Sphere, New-Cylinder, and New-Capsule), which the game draws at the same size. Null for any
        /// other mesh: Unity's older Sphere.fbx, Cylinder.fbx, Capsule.fbx, and Plane.fbx are shapes of other sizes,
        /// reached only from code or an old project, and are exported as the meshes they are, as a model's are
        /// </summary>
        internal static string PrimitiveOf(Mesh mesh)
        {
            if (mesh == null) return null;
            if (editorShapes == null)
            {
                editorShapes = new Mesh[primitiveTypes.Length];
                oldShapes = new Mesh[primitiveTypes.Length];
                for (int k = 0; k < primitiveTypes.Length; k++)
                {
                    editorShapes[k] = ItemPrefab.BuiltinMesh(primitiveTypes[k].ToString().ToLowerInvariant());
                    try { oldShapes[k] = Resources.GetBuiltinResource<Mesh>(primitiveTypes[k] + ".fbx"); }
                    catch (Exception) { oldShapes[k] = null; }
                }
            }
            for (int k = 0; k < primitiveTypes.Length; k++)
                if (editorShapes[k] != null && editorShapes[k] == mesh) return primitiveTypes[k].ToString().ToLowerInvariant();
            for (int k = 0; k < primitiveTypes.Length; k++)
                if (oldShapes[k] != null && oldShapes[k] == mesh) return null;
            // the editor's meshes reached another way: Unity's default resources, by name, at the editor's size
            if (AssetDatabase.GetAssetPath(mesh) == "Library/unity default resources")
                for (int k = 0; k < primitiveTypes.Length; k++)
                    if (mesh.name == primitiveTypes[k].ToString() && EditorSize(primitiveTypes[k], mesh.bounds.size))
                        return primitiveTypes[k].ToString().ToLowerInvariant();
            return null;
        }

        /// <summary>whether a mesh has the size of the editor's shape: 1 across, and 2 long along y for a cylinder or a capsule</summary>
        static bool EditorSize(PrimitiveType type, Vector3 size)
        {
            var want = type == PrimitiveType.Cylinder || type == PrimitiveType.Capsule ? new Vector3(1f, 2f, 1f)
                     : type == PrimitiveType.Quad ? new Vector3(1f, 1f, 0f) : Vector3.one;
            for (int i = 0; i < 3; i++) if (Mathf.Abs(size[i] - want[i]) > 0.01f) return false;
            return true;
        }

        // ------------------------------------------------------------------------------------------ colliders
        void DoColliders(Node node)
        {
            var go = node.Go;
            bool sensor = node.Role == "mountTrigger";
            bool surfaceRead = false;
            string surface = null;
            foreach (var col in go.GetComponents<Collider>())
            {
                if (col == null) continue;
                string kind = ObjectNames.NicifyVariableName(col.GetType().Name);
                if (col is WheelCollider || col is TerrainCollider)
                {
                    Error(Who(go) + " has a " + kind + ", which TubeKit cannot export. Use a box, sphere, capsule, or convex mesh collider.", col);
                    continue;
                }
                if (col is MeshCollider mc0 && !mc0.convex)
                {
                    Error(Who(go) + " has a Mesh Collider that is not convex, which TubeKit cannot export. Turn on Convex, or use box, sphere, and capsule colliders.", col);
                    continue;
                }
                if (!(col is BoxCollider || col is SphereCollider || col is CapsuleCollider || col is MeshCollider))
                {
                    Error(Who(go) + " has a " + kind + ", which TubeKit cannot export. Use a box, sphere, capsule, or convex mesh collider.", col);
                    continue;
                }
                if (!col.enabled)
                {
                    Note(Who(go) + " has a disabled " + kind + ", so it is left out. Enable it to export it.", col);
                    continue;
                }
                if (sensor && !(col is BoxCollider))
                {
                    Warn("The mount sensor " + Who(go) + " has a " + kind + ", and only box colliders find a mount, so it is left out. Use a Box Collider.", col);
                    continue;
                }
                if (!sensor && col.isTrigger)
                {
                    Warn(Who(go) + " has a " + kind + " marked Is Trigger, so it is left out. Only a mount sensor's colliders are triggers. Turn off Is Trigger, or remove it.", col);
                    continue;
                }
                if (!sensor && !surfaceRead) { surface = Surface(go); surfaceRead = true; }
                var c = new PkgCollider { Surface = sensor ? null : surface };
                Bounds local;
                switch (col)
                {
                    case BoxCollider b:
                    {
                        var size = new Vector3(Mathf.Abs(b.size.x), Mathf.Abs(b.size.y), Mathf.Abs(b.size.z));
                        if (!(size.x > 0f && size.y > 0f && size.z > 0f))
                        {
                            Error(Who(go) + " has a Box Collider with a size of 0 on an axis. Give it a size above 0 on every axis.", col);
                            continue;
                        }
                        c.Shape = "box";
                        c.Center = V3(b.center);
                        c.Size = V3(size);
                        local = new Bounds(b.center, size);
                        break;
                    }
                    case SphereCollider s:
                    {
                        float r = Mathf.Abs(s.radius);
                        if (!(r > 0f)) { Error(Who(go) + " has a Sphere Collider with a radius of 0. Set its radius above 0.", col); continue; }
                        c.Shape = "sphere";
                        c.Center = V3(s.center);
                        c.Radius = r;
                        local = new Bounds(s.center, Vector3.one * 2f * r);
                        break;
                    }
                    case CapsuleCollider k:
                    {
                        float r = Mathf.Abs(k.radius);
                        if (!(r > 0f)) { Error(Who(go) + " has a Capsule Collider with a radius of 0. Set its radius above 0.", col); continue; }
                        c.Shape = "capsule";
                        c.Center = V3(k.center);
                        c.Radius = r;
                        c.Height = Mathf.Abs(k.height);
                        c.Axis = Mathf.Clamp(k.direction, 0, 2);
                        var sz = Vector3.one * 2f * r;
                        sz[c.Axis] = Mathf.Max(c.Height, 2f * r);
                        local = new Bounds(k.center, sz);
                        break;
                    }
                    default:
                    {
                        var m = ((MeshCollider)col).sharedMesh;
                        if (m == null) { Error(Who(go) + " has a Mesh Collider with no mesh. Set its mesh, or remove it.", col); continue; }
                        c.Shape = "convexMesh";
                        local = m.bounds;
                        if (build != null)
                        {
                            int id = build.AddMesh(m, col);
                            if (id < 0) { Errors++; continue; }
                            c.Mesh = id;
                            shared.MeshContext[id] = m;
                        }
                        break;
                    }
                }
                node.Colliders.Add(col);
                node.Pkg.Colliders.Add(c);
                if (sensor)
                {
                    bool any = anySensorBox;
                    Encapsulate(ref sensorBounds, ref any, node.ToItem, local);
                    anySensorBox = true;
                }
                else Encapsulate(ref colliderBounds, ref anyCollider, node.ToItem, local);
            }
            if (sensor && !node.Pkg.Colliders.Exists(x => x.Shape == "box"))
                Error("The mount sensor " + Who(go) + " has no box collider. Add a Box Collider to it, sized to the part that touches the rail.", go);
        }

        string Surface(GameObject go)
        {
            var s = go.GetComponent<TubeKitSurface>();
            if (s != null)
            {
                string own = (s.surface ?? "").Trim();
                if (own.Length > 0) return own;
                Warn(Who(go) + " has a TubeKit Surface with no surface ID, so the item's default surface is used. Set one, such as MildSteel_10mm.", s);
            }
            string d = (Item.defaultSurface ?? "").Trim();
            return d.Length > 0 ? d : null;
        }

        // ------------------------------------------------------------------------------------------ lights
        void DoLight(Node node)
        {
            var go = node.Go;
            var l = go.GetComponent<Light>();
            if (l == null) return;
            if (l.type != LightType.Spot && l.type != LightType.Point)
            {
                Error(Who(go) + " has a " + l.type + " light, which TubeKit cannot export. Change its type to Spot or Point.", l);
                return;
            }
            bool spot = l.type == LightType.Spot;
            if (!(l.range > 0f)) { Error("The light on " + Who(go) + " has a range of 0. Set its range above 0.", l); return; }
            if (l.intensity < 0f) { Error("The light on " + Who(go) + " has an intensity below 0. Set it to 0 or more.", l); return; }
            if (spot && !(l.spotAngle > 0f && l.spotAngle <= 179f)) { Error("The light on " + Who(go) + " needs a spot angle above 0 and at most 179.", l); return; }
            var color = l.color;
            if (GraphicsSettings.lightsUseColorTemperature && l.useColorTemperature)
                color *= Mathf.CorrelatedColorTemperatureToRGB(l.colorTemperature);
            var pl = new PkgLight
            {
                Type = spot ? "spot" : "point",
                Color = new[] { Mathf.Max(0f, color.r), Mathf.Max(0f, color.g), Mathf.Max(0f, color.b), 1f },
                Intensity = l.intensity,
                Range = l.range,
                Shadows = l.shadows != LightShadows.None,
            };
            if (spot)   // a point light keeps the model's default spot angle: Unity's spotAngle is never read for it
            {
                pl.SpotAngle = l.spotAngle;
                // the format's default is 0.6 of the spot angle: written as null, as the importer reads it back
                float inner = Mathf.Clamp(l.innerSpotAngle, 0f, l.spotAngle);
                pl.InnerAngle = Mathf.Abs(inner - 0.6f * l.spotAngle) <= 0.01f ? (float?)null : inner;
            }
            node.Light = l;
            node.Pkg.Light = pl;
            if (!l.enabled)
                Note("The light on " + Who(go) + " is off in the editor, and it shines in the game. Switch it with a toggle and a TubeKit Show When on its node.", l);
        }

        // ------------------------------------------------------------------------------------------ grabbing
        /// <summary>
        /// TubeKit Grab Points on a template item are left out (GunGrips). The fixes: each to TubeKit Hand Shapes, and on a
        /// gun with one of them, that one to a TubeKit Point of a grip role the gun has no point of yet, Fore Grip first.
        /// </summary>
        void GripsOnTemplate()
        {
            var kind = KindComponent;
            var i = Warn(GunGrips.CheckText(kind, KindLabel, Who(Grips[0].Go), Grips.Count > 1), Grips[0].Point);
            var points = new List<TubeKitGrabPoint>();
            foreach (var g in Grips) points.Add(g.Point);
            if (kind is TubeKitGloves)
            {
                i.FixLabel = GunGrips.RemoveLabel;
                i.Fix = () => { foreach (var p in points) GunGrips.Remove(p); };
                return;
            }
            i.FixLabel = GunGrips.HandShapesLabel;
            i.Fix = () => GunGrips.AllToHandShapes(points);
            var roles = GunGrips.Roles(kind);
            if (points.Count == 1 && roles.Count > 0)
            {
                var role = roles[0];
                i.Fix2Label = GunGrips.PointLabel(role);
                i.Fix2 = () => GunGrips.ToPoint(points[0], role);
            }
        }

        void DoGrab()
        {
            if (template)
            {
                // the template's grab points are used
                Pkg.Grab = null;
                if (Grips.Count > 0) GripsOnTemplate();
                return;
            }
            bool grabbable = Item.grabbable;
            if (grabbable)
                Pkg.Grab = new PkgGrab
                {
                    Distance = Item.distanceGrab,
                    DistanceWhileKinematic = Item.distanceGrabWhileKinematic,
                    TwoHanded = Item.twoHanded,
                    Volume = Item.hoverVolume,
                    PullToPalm = Item.pullToPalm,
                };
            else
            {
                Pkg.Grab = null;
                if (Grips.Count > 0)
                    Warn("The item is not grabbable, so its grab points are left out. Turn on Grabbable, or remove them.", Grips[0].Go);
            }
            var names = new HashSet<string>(StringComparer.Ordinal);
            var later = new List<Grip>();
            string dupName = null;
            foreach (var g in Grips)
            {
                var go = g.Go;
                var gp = g.Point;
                string who = Who(go);
                bool ok = true;
                if (go.GetComponent<MeshFilter>() != null || go.GetComponent<Renderer>() != null || go.GetComponent<Collider>() != null || go.GetComponent<Light>() != null)
                {
                    Error("The grab point " + who + " has a mesh, collider, or light. A grab point is an empty object. Move them to a node.", go);
                    ok = false;
                }
                if (go.transform.childCount > 0)
                {
                    Error("The grab point " + who + " has children. A grab point is an empty object. Move them to a node.", go);
                    ok = false;
                }
                if (go.GetComponent<TubeKitAttachPoint>() != null || go.GetComponent<TubeKitMountSensor>() != null || go.GetComponent<TubeKitPoint>() != null)
                {
                    Error("The grab point " + who + " also has a role. Put the role on a node of its own.", go);
                    ok = false;
                }
                var t = go.transform;
                var s = t.localScale;
                if (Mathf.Abs(s.x - 1f) > ScaleTolerance || Mathf.Abs(s.y - 1f) > ScaleTolerance || Mathf.Abs(s.z - 1f) > ScaleTolerance)
                {
                    var i = Error("The grab point " + who + " has a scale of " + ExportText.Vec(s) + ". A grab point's scale must be 1.", t);
                    i.FixLabel = "Set the scale to 1";
                    i.Fix = () => ExportFix.Change("Set grab point scale", t, () => t.localScale = Vector3.one);
                    ok = false;
                }
                if (!grabbable) continue;
                string copyFrom = (gp.copyFrom ?? "").Trim();
                if (copyFrom.Length == 0)
                {
                    Error("The grab point " + who + " copies no game item. Set Copy From to a game item's ID, such as Laser_Nstar.", gp);
                    ok = false;
                }
                if (gp.shape == GrabShape.Edge && !(gp.edgeLength > 0f))
                {
                    Error("The grab point " + who + " is an edge with a length of 0. Set Edge Length above 0, or make it a point.", gp);
                    ok = false;
                }
                if (gp.copiesAxis.x == 0f && gp.copiesAxis.y == 0f && gp.copiesAxis.z == 0f)
                {
                    Error("The grab point " + who + " has a Copies Axis of (0, 0, 0). Set an axis, such as (0, 1, 0).", gp);
                    ok = false;
                }
                if (!(gp.distanceMultiplier > 0f))
                {
                    Error("The grab point " + who + " has a Distance Multiplier of 0. Set it above 0.", gp);
                    ok = false;
                }
                if (gp.copiesAround < 0 || gp.copiesAround > 64)
                {
                    Error("The grab point " + who + " has " + gp.copiesAround + " copies around. Set from 0 to 64.", gp);
                    ok = false;
                }
                string name = string.IsNullOrEmpty((gp.pointName ?? "").Trim()) ? go.name : gp.pointName;
                if (string.IsNullOrEmpty(name))
                {
                    Error("The grab point " + who + " has no name. Set its Point Name.", gp);
                    ok = false;
                }
                else if (!names.Add(name))
                {
                    later.Add(g);
                    dupName = dupName ?? name;
                    ok = false;
                }
                if (!ok) continue;
                Pkg.Grab.Points.Add(new PkgGrabPoint
                {
                    Name = name,
                    Node = g.Node?.Name,
                    CopyFrom = copyFrom,
                    CopyPoint = string.IsNullOrEmpty((gp.copyPoint ?? "").Trim()) ? null : gp.copyPoint.Trim(),
                    Pos = V3(t.localPosition),
                    Rot = Rot(t.localRotation),
                    Shape = gp.shape == GrabShape.Edge ? "edge" : "point",
                    EdgeLength = gp.shape == GrabShape.Edge ? gp.edgeLength : 0f,
                    Slide = gp.slide,
                    NearOnly = gp.nearOnly,
                    Hands = gp.hands == GrabHands.Left ? "left" : gp.hands == GrabHands.Right ? "right" : "both",
                    DistanceMultiplier = gp.distanceMultiplier,
                    CopiesAround = gp.copiesAround,
                    CopiesAxis = V3(gp.copiesAxis),
                });
                WrittenGrips.Add(g);
            }
            if (later.Count > 0)
            {
                var i = Error("More than one grab point is named " + dupName + ". Give each grab point a unique Point Name.", later[0].Point);
                var all = Grips.ToArray();
                var fixList = new List<TubeKitGrabPoint>();
                foreach (var g in later) fixList.Add(g.Point);
                var targets = new List<UnityEngine.Object>();
                foreach (var p in fixList) targets.Add(p);
                i.FixLabel = "Make names unique";
                i.Fix = () => ExportFix.Change("Make grab point names unique", targets, () =>
                {
                    var taken = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var g in all)
                        if (g.Point != null && !fixList.Contains(g.Point))
                            taken.Add(string.IsNullOrEmpty((g.Point.pointName ?? "").Trim()) ? g.Go.name : g.Point.pointName);
                    foreach (var p in fixList)
                    {
                        if (p == null) continue;
                        string b = string.IsNullOrEmpty((p.pointName ?? "").Trim()) ? p.gameObject.name : p.pointName, name = b;
                        for (int k = 2; taken.Contains(name); k++) name = b + " " + k;
                        p.pointName = name;
                        taken.Add(name);
                    }
                });
            }
        }

        // ------------------------------------------------------------------------------------------ attaching
        void DoAttachment()
        {
            if (!attachment) return;
            var a = Item.attachment ?? new AttachmentSettings();
            var pa = new PkgAttachment
            {
                Kind = a.kind == AttachmentKind.LaserLight ? "laserlight" : a.kind == AttachmentKind.Optic ? "optic" : a.kind == AttachmentKind.Grip ? "grip"
                     : a.kind == AttachmentKind.Muzzle ? "muzzle" : "other",
                AllowDirectGrab = a.allowDirectGrab,
            };
            var mounts = a.mounts ?? new List<string>();
            for (int k = 0; k < mounts.Count; k++)
            {
                string m = (mounts[k] ?? "").Trim();
                if (m.Length == 0) { Error("Mount " + (k + 1) + " in the attachment settings is empty. Fill it in, or remove it.", Item); continue; }
                bool ext = m.StartsWith("extref://", StringComparison.Ordinal) && m.Length > 9 && m.IndexOf(' ') < 0;
                bool own = m.StartsWith("own:", StringComparison.Ordinal) && IdChars.IsMatch(m.Substring(4));
                if (!ext && !own)
                {
                    Error("The mount " + m + " is not a mount type ID. Use a full content ID, such as " + PackageReader.Picatinny + ", or own:<id>.", Item);
                    continue;
                }
                // format 6: a mount type of the mod's own, from the profile's Mount Types
                if (own && MountTypeRefs.Check(this, shared.Definitions, m.Substring(4), "Mount " + (k + 1) + " in the attachment settings", Item) != null) continue;
                pa.Mounts.Add(m);
            }
            if (!a.autoRailFootprint)
            {
                if (a.railFrom > a.railTo) Error("The rail footprint starts after it ends. Set From to at most To.", Item);
                pa.RailFootprint = new[] { a.railFrom, a.railTo };
            }
            string rs = (a.railSoundsFrom ?? "").Trim();
            pa.RailSoundsFrom = rs.Length > 0 ? rs : null;
            Pkg.Attachment = pa;

            bool hasPoint = false, hasSensor = false;
            foreach (var n in Nodes)
            {
                if (n.Role == "attachPoint") hasPoint = true;
                if (n.Role == "mountTrigger") hasSensor = true;
            }
            if (!hasPoint)
                Warn("The attachment has no attach point, so its root's origin sits on the mount. Add an empty child with a TubeKit Attach Point where it meets the rail, y out of the rail and z along it.", Root);
            if (!hasSensor)
                Warn("The attachment has no mount sensor, so the game puts a trigger box at the bottom of its colliders. Add a child with a TubeKit Mount Sensor and a Box Collider where it touches the rail.", Root);
        }

        // ------------------------------------------------------------------------------------------ sounds and the VendO
        void DoSounds()
        {
            if (attachment)
            {
                Put("attach", Sound(Item.attachSound, Item));
                Put("detach", Sound(Item.detachSound, Item));
            }
            else if (Item.attachSound != null || Item.detachSound != null)
                Warn("Attach and detach sounds are for an attachment, so they are left out of this " + KindLabel + ". Remove them" + (template ? "." : ", or set the kind to Attachment."), Item);
            Put("impact", Sound(Item.impactSound, Item));
        }

        void Put(string key, string sound)
        {
            if (sound != null) Pkg.Sounds[key] = sound;
        }

        void DoVendo()
        {
            var v = Item.vendo;
            if (v == null || !v.listed) { Pkg.Vendo = null; return; }
            string name = (v.name ?? "").Trim();
            var pv = new PkgVendo
            {
                Name = name.Length > 0 ? v.name : null,
                Type = v.type == VendoType.Auto ? null : v.type.ToString().ToLowerInvariant(),
                Description = v.description ?? "",
            };
            var folders = v.folders ?? new List<string>();
            for (int k = 0; k < folders.Count; k++)
            {
                string f = (folders[k] ?? "").Trim();
                if (f.Length == 0) { Error("VendO folder " + (k + 1) + " is empty. Fill it in, or remove it.", Item); continue; }
                if (!(Prefixed(f, "game:") || Prefixed(f, "item:") || Prefixed(f, "own:") || Prefixed(f, "path:")) || f.IndexOf('|') >= 0)
                {
                    Error("The VendO folder " + f + " must be game:<folder ID>, item:<game item ID>, own:<mod folder ID>, or path:<names>.", Item);
                    continue;
                }
                pv.Folders.Add(f);
            }
            var related = v.related ?? new List<string>();
            for (int k = 0; k < related.Count; k++)
            {
                string r = (related[k] ?? "").Trim();
                if (r.Length == 0) { Error("Related item " + (k + 1) + " in the VendO settings is empty. Fill it in, or remove it.", Item); continue; }
                if (r.IndexOf(' ') >= 0) { Error("The related item " + r + " has a space. Use an item ID or a full content ID.", Item); continue; }
                pv.Related.Add(r);
            }
            if (v.icon != null)
            {
                if (v.icon.width != 1024 || v.icon.height != 512)
                    Error("The VendO picture " + v.icon.name + " is " + v.icon.width + " x " + v.icon.height + ". Use a 1024 x 512 picture, or take one with the VendO picture camera.", v.icon);
                else if (build != null)
                {
                    pv.Icon = build.AddIcon(Item.id, v.icon, Item);
                    if (pv.Icon == null) Errors++;
                }
            }
            Pkg.Vendo = pv;
        }

        /// <summary>The asset names of the chip levels, in the campaign's order.</summary>
        internal static readonly KeyValuePair<ChipLevel, string>[] ChipLevelNames =
        {
            new KeyValuePair<ChipLevel, string>(ChipLevel.UpperReach, "FLevel_Bunker1_UpperReach"),
            new KeyValuePair<ChipLevel, string>(ChipLevel.InfectedReach, "FLevel_Bunker1_InfectedReach"),
            new KeyValuePair<ChipLevel, string>(ChipLevel.Offices, "FLevel_Bunker2_Offices"),
            new KeyValuePair<ChipLevel, string>(ChipLevel.Warehouses, "FLevel_Bunker3_Warehouses"),
            new KeyValuePair<ChipLevel, string>(ChipLevel.Habs, "FLevel_Bunker4_Habs"),
            new KeyValuePair<ChipLevel, string>(ChipLevel.Stilts, "FLevel_Bunker5_Stilts"),
        };

        /// <summary>
        /// format 5: the item in the Hub and the Facility. A round, a magazine, or a gun takes each price left off from
        /// its template. A prop or an attachment has none: it needs one price on at least, and each left off is 0
        /// </summary>
        void DoHub()
        {
            var item = Item;
            var h = item.hub;
            Pkg.Hub = null;
            if (h == null || !h.inHubAndFacility) return;
            if (Pkg.Vendo == null)
            {
                var i = Error("In The Hub And Facility needs the VendO part. Turn on Listed in the VendO settings, or turn In The Hub And Facility off.", item);
                i.FixLabel = "Turn on Listed";
                i.Fix = () => ExportFix.Change("List in the VendO", item, () => item.vendo.listed = true);
                return;
            }
            if (!template && !h.meat.set && !h.mustard.set && !h.metal.set)
            {
                var i = Error("A prop or an attachment in the Hub and the Facility needs a price. Turn on Meat, Mustard, or Metal and set it. A price left off is 0.", item);
                i.FixLabel = "Turn on the three prices";
                i.Fix = () => ExportFix.Change("Turn on the prices", item, () =>
                {
                    item.hub.meat.set = true;
                    item.hub.mustard.set = true;
                    item.hub.metal.set = true;
                });
            }
            var ph = new PkgHub();
            foreach (var kv in new[] { new KeyValuePair<string, OptionalInt>("Meat", h.meat), new KeyValuePair<string, OptionalInt>("Mustard", h.mustard), new KeyValuePair<string, OptionalInt>("Metal", h.metal) })
            {
                if (!kv.Value.set) continue;
                int n = kv.Value.value;
                string which = kv.Key;
                if (n < 0)
                {
                    var i = Error(which + " is " + n + ". A price is 0 or more.", item);
                    i.FixLabel = "Set it to 0";
                    i.Fix = () => ExportFix.Change("Set the price to 0", item, () => SetPrice(item.hub, which, 0));
                }
                else if (n > PackageReader.MaxPrice)
                {
                    var i = Error(which + " is " + n + ", more than a player can ever hold (" + PackageReader.MaxPrice + "). Lower it.", item);
                    i.FixLabel = "Lower it to " + PackageReader.MaxPrice;
                    i.Fix = () => ExportFix.Change("Lower the price", item, () => SetPrice(item.hub, which, PackageReader.MaxPrice));
                }
                else if (n > PackageReader.FacilityWallet) Warn(which + " is " + n + ", more than a Facility VendO holds (" + PackageReader.FacilityWallet + "), so the item can be bought only in the Hub.", item);
            }
            if (h.meat.set) ph.Meat = h.meat.value;
            if (h.mustard.set) ph.Mustard = h.mustard.value;
            if (h.metal.set) ph.Metal = h.metal.value;
            if (h.unlockByLevel)
            {
                if (h.unlockLevel < PackageReader.MinUnlockLevel || h.unlockLevel > PackageReader.MaxUnlockLevel)
                    Error("Unlock Level is " + h.unlockLevel + ". Use a level from " + PackageReader.MinUnlockLevel + " to " + PackageReader.MaxUnlockLevel + ".", Item);
                ph.UnlockLevel = h.unlockLevel;
            }
            // every level with a VendO is "all", which is what the game's campaign has
            bool every = true;
            foreach (var kv in ChipLevelNames) every &= (h.chipLevels & kv.Key) != 0;
            if (every) ph.ChipLevels.Add(HubMath.All);
            else
                foreach (var kv in ChipLevelNames)
                    if ((h.chipLevels & kv.Key) != 0) ph.ChipLevels.Add(kv.Value);
            if (ph.ChipLevels.Count > 0)
            {
                if (!(h.chipChance > 0f) || h.chipChance > 1f) Error("Chip Chance is " + h.chipChance + ". Use a chance above 0 and at most 1.", Item);
                ph.ChipChance = h.chipChance;
            }
            if (!ph.UnlockLevel.HasValue && ph.ChipLevels.Count == 0)
                Warn("In The Hub And Facility has no unlock level and no chip levels, so the item can never be bought.", Item);
            Pkg.Hub = ph;
        }

        /// <summary>one of the three prices, by its name in a message, set on</summary>
        static void SetPrice(HubSettings h, string which, int value)
        {
            var v = new OptionalInt(value);
            if (which == "Meat") h.meat = v;
            else if (which == "Mustard") h.mustard = v;
            else h.metal = v;
        }

        static bool Prefixed(string s, string prefix) { return s.StartsWith(prefix, StringComparison.Ordinal) && s.Length > prefix.Length; }

        // ------------------------------------------------------------------------------------------ what is left out
        void NoteIgnored()
        {
            var seen = new HashSet<GameObject>();
            bool layers = false;
            void Scan(GameObject go)
            {
                if (go == null || !seen.Add(go)) return;
                if (go.layer != 0) layers = true;
                foreach (var c in go.GetComponents<Component>())
                {
                    string what;
                    if (c == null) what = "a missing script";
                    else if (c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer || c is Collider || c is Light) continue;
                    else if (c is ParticleSystemRenderer) continue;   // named with its Particle System
                    else if (c.GetType().Namespace == "TubeKit.Unity") continue;
                    else if (c is Rigidbody) what = "the Rigidbody (the item's mass and drag are on TubeKit Item)";
                    else if (c is MonoBehaviour) what = "the script " + c.GetType().Name;
                    else what = ObjectNames.NicifyVariableName(c.GetType().Name);
                    if (!ignored.Contains(what)) ignored.Add(what);
                }
            }
            Scan(Root);
            foreach (var n in Nodes) Scan(n.Go);
            foreach (var g in Grips) Scan(g.Go);
            if (layers) ignored.Add("layers");
            if (ignored.Count > 0)
                Note("Left out of the package, as the game does not use them: " + ExportText.List(ignored) + ".", Root);
        }

        // ------------------------------------------------------------------------------------------ help for the author
        void AuthorChecks()
        {
            // a round, a magazine, or a gun has the template's colliders unless its nodes have some, and the template
            // draws unless it is hidden: only a round must draw (DoRound)
            if (template)
            {
                if (anyCollider) CollidersSize();
                if (triangles > 100000)
                    Warn("The item has " + triangles.ToString("#,0", CultureInfo.InvariantCulture) + " triangles. Keep a hand-held item well under 100,000, or the game slows down.", Root);
                return;
            }
            if (!anyCollider)
                Warn("The item has no colliders, so it falls through the floor and hands cannot find it. Add a box, sphere, capsule, or convex mesh collider to a node.", Root);
            else CollidersSize();
            if (!anyDrawn)
                Warn("The item draws nothing. Add a Mesh Filter and a Mesh Renderer to a node.", Root);
            if (triangles > 100000)
                Warn("The item has " + triangles.ToString("#,0", CultureInfo.InvariantCulture) + " triangles. Keep a hand-held item well under 100,000, or the game slows down.", Root);

            if (!attachment) return;
            Node ap = null;
            foreach (var n in Nodes) if (n.Role == "attachPoint") ap = n;
            if (ap == null) return;
            Vector3 apPos = ap.ToItem.MultiplyPoint3x4(Vector3.zero);
            Vector3 apUp = ap.ToItem.MultiplyVector(Vector3.up).normalized;
            if (anySensorBox)
            {
                float d = Mathf.Sqrt(sensorBounds.SqrDistance(apPos));
                if (d > 0.05f)
                    Warn("The mount sensor is " + ExportText.Num(d * 100f) + " cm from the attach point. Put it around the attach point, where the item touches the rail.", ap.Go);
            }
            if (anyDrawn && Vector3.Dot(drawnBounds.center - apPos, apUp) < -0.002f)
                Warn("The attach point's y axis points away from the item, so the item would sit inside the gun. Turn the attach point so its y axis points up into the item.", ap.Go);
        }

        void CollidersSize()
        {
            var size = colliderBounds.size;
            float big = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (big > 5f)
                Warn("The item's colliders are " + ExportText.Num(big) + " m across, far larger than a hand-held item. Check the model's units and the scale.", Root);
            else if (big < 0.005f)
                Warn("The item's colliders are " + ExportText.Num(big * 1000f) + " mm across, far smaller than a hand-held item. Check the model's units and the scale.", Root);
        }

        static void Encapsulate(ref Bounds into, ref bool any, Matrix4x4 m, Bounds local)
        {
            var c = local.center;
            var e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(c + Vector3.Scale(e, new Vector3((i & 1) != 0 ? 1 : -1, (i & 2) != 0 ? 1 : -1, (i & 4) != 0 ? 1 : -1)));
                if (!any) { into = new Bounds(p, Vector3.zero); any = true; }
                else into.Encapsulate(p);
            }
        }

        // ------------------------------------------------------------------------------------------ values
        static float[] V3(Vector3 v) { return new[] { v.x, v.y, v.z }; }

        static float[] Rot(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (m < 1e-6f) return new[] { 0f, 0f, 0f, 1f };
            return new[] { q.x / m, q.y / m, q.z / m, q.w / m };
        }

        // ------------------------------------------------------------------------------------------ package paths
        static readonly Regex NodePath = new Regex(@"^nodes\[(\d+)\](?:\.(colliders|materials)\[(\d+)\]|\.(light))?");
        static readonly Regex GripPath = new Regex(@"^grab\.points\[(\d+)\]");
        static readonly Regex TogglePath = new Regex(@"^toggles\[(\d+)\]");

        /// <summary>The object behind a path in this item, such as nodes[2].colliders[0].size. The root when none is closer.</summary>
        internal UnityEngine.Object Resolve(string path)
        {
            if (string.IsNullOrEmpty(path)) return Root;
            var m = NodePath.Match(path);
            if (m.Success)
            {
                int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (n < 0 || n >= Nodes.Count) return Root;
                var node = Nodes[n];
                if (m.Groups[2].Success)
                {
                    int k = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (m.Groups[2].Value == "colliders" && k < node.Colliders.Count) return node.Colliders[k];
                    if (m.Groups[2].Value == "materials" && node.Renderer != null) return node.Renderer;
                }
                if (m.Groups[4].Success && node.Light != null) return node.Light;
                var part = ResolvePart(node, path);             // format 6 (ItemPassParts.cs)
                if (part != null) return part;
                return node.Go;
            }
            m = GripPath.Match(path);
            if (m.Success)
            {
                int k = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                return k < WrittenGrips.Count ? (UnityEngine.Object)WrittenGrips[k].Point : Root;
            }
            m = TogglePath.Match(path);
            if (m.Success)
            {
                int k = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (k < Pkg.Toggles.Count)
                    foreach (var t in Toggles)
                        if (t != null && t.toggleName == Pkg.Toggles[k].Name) return t;
            }
            var kindContext = ResolveKind(path);
            if (kindContext != null) return kindContext;
            var handContext = ResolveHands(path);
            if (handContext != null) return handContext;
            return path.StartsWith("attachment", StringComparison.Ordinal) || path.StartsWith("vendo", StringComparison.Ordinal) || path.StartsWith("hub", StringComparison.Ordinal)
                   || path.StartsWith("sounds", StringComparison.Ordinal) || path.StartsWith("grab", StringComparison.Ordinal)
                ? (UnityEngine.Object)Item : Root;
        }
    }
}
