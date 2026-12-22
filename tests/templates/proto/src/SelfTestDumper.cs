// Writes what a definition or a prefab copy holds, as JSON: serialized fields by reflection, the object tree with
// every component, and the main values of Unity's own components. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong.Content;
using UnityEngine;

namespace TubeKitTemplateProto
{
    internal static class Dumper
    {
        public const int MaxDepth = 6;     // a component's own fields are depth 1; CyclicBolt.Breech fields sit at depth 5
        public const int MaxList = 64;

        static readonly HashSet<Type> stopTypes = new HashSet<Type>
        {
            typeof(object), typeof(UnityEngine.Object), typeof(Component), typeof(Behaviour), typeof(MonoBehaviour), typeof(ScriptableObject),
        };

        /// <summary>the fields Unity serializes: public and not [NonSerialized], or marked [SerializeField] or [SerializeReference]; base types first</summary>
        public static List<FieldInfo> SerializedFieldsOf(Type t)
        {
            var chain = new List<Type>();
            for (var x = t; x != null && !stopTypes.Contains(x); x = x.BaseType) chain.Add(x);
            chain.Reverse();
            var list = new List<FieldInfo>();
            foreach (var x in chain)
                foreach (var f in x.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (f.IsNotSerialized) continue;
                    bool marked = f.IsDefined(typeof(SerializeField), true) || f.IsDefined(typeof(SerializeReference), true);
                    if (!f.IsPublic && !marked) continue;
                    if (f.Name.Contains("<") && !marked) continue;
                    list.Add(f);
                }
            return list;
        }

        public static J Fields(object o, Transform root, int depth = 1, HashSet<object> seen = null)
        {
            seen = seen ?? new HashSet<object>(RefEq<object>.I);
            var j = new J();
            if (o == null) return j;
            if (!o.GetType().IsValueType) seen.Add(o);
            foreach (var f in SerializedFieldsOf(o.GetType()))
            {
                object v;
                try { v = f.GetValue(o); }
                catch (Exception e) { j[f.Name] = "(unreadable: " + e.GetType().Name + ")"; continue; }
                try { j[f.Name] = Value(v, root, depth, seen); }
                catch (Exception e) { j[f.Name] = "(error: " + e.GetType().Name + ": " + e.Message + ")"; }
            }
            return j;
        }

        static bool IsExternalRef(Type t) => !t.IsArray && t.Name.StartsWith("ExternalReference") && t.Namespace == "Footlong.Content";

        public static object Value(object v, Transform root, int depth, HashSet<object> seen)
        {
            if (v == null) return null;
            var t = v.GetType();
            if (v is UnityEngine.Object uo)
            {
                if (uo == null) return "(missing " + t.Name + ")";
                if (uo is Transform tr) return Paths.Of(tr, root);
                if (uo is GameObject go) return Paths.Of(go.transform, root);
                if (uo is Component c) return t.Name + " @ " + Paths.Of(c.transform, root);
                return t.Name + ":" + uo.name;
            }
            if (v is string s) return s;
            if (v is bool || v is float || v is double || v is int || v is long || v is short || v is byte || v is uint || v is ulong || v is ushort || v is sbyte) return v;
            if (v is char ch) return ch.ToString();
            if (v is Enum) return v.ToString();
            if (v is Vector3 v3) return Json.V(v3);
            if (v is Vector2 v2) return new object[] { v2.x, v2.y };
            if (v is Vector4 v4) return new object[] { v4.x, v4.y, v4.z, v4.w };
            if (v is Vector3Int vi) return new object[] { vi.x, vi.y, vi.z };
            if (v is Quaternion q) return new J { ["q"] = Json.Q(q), ["euler"] = Json.V(q.eulerAngles) };
            if (v is Color col) return new object[] { col.r, col.g, col.b, col.a };
            if (v is Color32 c32) return new object[] { c32.r, c32.g, c32.b, c32.a };
            if (v is Bounds b) return new J { ["center"] = Json.V(b.center), ["size"] = Json.V(b.size) };
            if (v is Pose p) return new J { ["pos"] = Json.V(p.position), ["rot"] = Json.Q(p.rotation), ["euler"] = Json.V(p.rotation.eulerAngles) };
            if (v is Rect r) return new object[] { r.x, r.y, r.width, r.height };
            if (v is LayerMask lm) return lm.value;
            if (v is AnimationCurve ac)
            {
                var keys = ac.keys;
                return new J { ["keys"] = keys.Length, ["points"] = keys.Take(16).Select(k => (object)new object[] { k.time, k.value }).ToList() };
            }
            if (v is Gradient) return "(Gradient)";
            if (v is Matrix4x4) return "(Matrix4x4)";
            if (v is Delegate) return "(delegate)";
            if (IsExternalRef(t))
            {
                var id = t.GetProperty("RefId")?.GetValue(v) as string;
                return new J { ["ref"] = id };
            }
            if (v is InternalReference ir) return new J { ["guid"] = ir.AssetGuid, ["sub"] = ir.SubAssetName, ["subType"] = ir.SubAssetType };
            if (v is IDictionary dict) return "(dictionary of " + dict.Count + ")";
            if (v is byte[] bytes) return "(bytes " + bytes.Length + ")";
            if (v is IList list)
            {
                if (depth >= MaxDepth) return "(depth limit) list of " + list.Count;
                var items = new List<object>();
                for (int i = 0; i < list.Count && i < MaxList; i++)
                {
                    object item;
                    try { item = Value(list[i], root, depth + 1, seen); }
                    catch (Exception e) { item = "(error: " + e.GetType().Name + ")"; }
                    items.Add(item);
                }
                if (list.Count > MaxList) return new J { ["count"] = list.Count, ["first"] = items };
                return items;
            }
            if (depth >= MaxDepth) return "(depth limit) " + t.Name;
            if (!t.IsValueType)
            {
                if (seen.Contains(v)) return "(cycle) " + t.Name;
            }
            if (t.IsSerializable || (t.Namespace ?? "").StartsWith("Footlong") || (t.Namespace ?? "").StartsWith("Unity"))
            {
                var j = Fields(v, root, depth + 1, seen);
                j.Insert(0, new KeyValuePair<string, object>("$type", t.FullName));
                return j;
            }
            return "(" + t.Name + ") " + v;
        }

        // ------------------------------------------------------------------------------------------------ definitions
        public static J ItemDef(ItemDef d)
        {
            var j = new J();
            if (d == null) return j;
            j["id"] = d.RefId.RefId;
            j["assetName"] = d.name;
            j["fields"] = Fields(d, null);
            var props = j.Arr("properties");
            foreach (var p in d.GetAllProperties())
            {
                if (p == null) { props.Add(null); continue; }
                props.Add(new J { ["type"] = p.GetType().FullName, ["assetName"] = p.name, ["fields"] = Fields(p, null) });
            }
            return j;
        }

        // ------------------------------------------------------------------------------------------------ prefabs
        public static J Prefab(GameObject root)
        {
            var j = new J();
            var objs = j.Arr("objects");
            var counts = new Dictionary<string, int>();
            Walk(root.transform, root.transform, objs, counts);
            j["componentCounts"] = counts.OrderByDescending(kv => kv.Value).Select(kv => (object)new J { ["type"] = kv.Key, ["count"] = kv.Value }).ToList();
            j["objectCount"] = objs.Count;
            return j;
        }

        static void Walk(Transform t, Transform root, List<object> objs, Dictionary<string, int> counts)
        {
            var go = t.gameObject;
            var o = new J
            {
                ["path"] = Paths.Of(t, root),
                ["layer"] = go.layer,
                ["layerName"] = LayerMask.LayerToName(go.layer),
                ["tag"] = SafeTag(go),
                ["activeSelf"] = go.activeSelf,
                ["localPos"] = Json.V(t.localPosition),
                ["localRot"] = Json.Q(t.localRotation),
                ["localEuler"] = Json.V(t.localEulerAngles),
                ["localScale"] = Json.V(t.localScale),
                ["posInRoot"] = Json.V(root.InverseTransformPoint(t.position)),
            };
            var comps = o.Arr("components");
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null) { comps.Add("(missing script)"); continue; }
                if (c is Transform) continue;
                string tn = c.GetType().FullName;
                counts[tn] = counts.TryGetValue(tn, out var n) ? n + 1 : 1;
                J cj;
                try { cj = Component(c, root); }
                catch (Exception e) { cj = new J { ["type"] = tn, ["error"] = e.GetType().Name + ": " + e.Message }; }
                comps.Add(cj);
            }
            objs.Add(o);
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), root, objs, counts);
        }

        static string SafeTag(GameObject go)
        {
            try { return go.tag; } catch (Exception) { return "?"; }
        }

        public static J MeshInfo(Mesh m)
        {
            if (m == null) return null;
            long idx = 0;
            for (int i = 0; i < m.subMeshCount; i++)
                if (m.GetTopology(i) == MeshTopology.Triangles) idx += m.GetIndexCount(i);
            return new J
            {
                ["name"] = m.name, ["vertices"] = m.vertexCount, ["triangles"] = idx / 3, ["submeshes"] = m.subMeshCount,
                ["bounds"] = new J { ["center"] = Json.V(m.bounds.center), ["size"] = Json.V(m.bounds.size) }, ["readable"] = m.isReadable,
                ["blendShapes"] = m.blendShapeCount,
            };
        }

        static List<object> Mats(Renderer r) => r.sharedMaterials.Select(m => (object)(m == null ? null : new J { ["name"] = m.name, ["shader"] = m.shader != null ? m.shader.name : null, ["queue"] = m.renderQueue })).ToList();

        static J Component(Component c, Transform root)
        {
            var j = new J { ["type"] = c.GetType().FullName };
            if (c is Behaviour bh) j["enabled"] = bh.enabled;
            switch (c)
            {
                case MeshFilter mf:
                    j["mesh"] = MeshInfo(mf.sharedMesh);
                    break;
                case SkinnedMeshRenderer smr:
                    j["enabled"] = smr.enabled;
                    j["mesh"] = MeshInfo(smr.sharedMesh);
                    j["materials"] = Mats(smr);
                    j["bones"] = smr.bones != null ? smr.bones.Length : 0;
                    j["rootBone"] = Paths.Of(smr.rootBone, root);
                    j["shadows"] = smr.shadowCastingMode.ToString();
                    j["receiveShadows"] = smr.receiveShadows;
                    break;
                case Renderer rr:
                    j["enabled"] = rr.enabled;
                    j["materials"] = Mats(rr);
                    j["shadows"] = rr.shadowCastingMode.ToString();
                    j["receiveShadows"] = rr.receiveShadows;
                    break;
                case LODGroup lg:
                    j["lods"] = lg.GetLODs().Select(l => (object)new J { ["height"] = l.screenRelativeTransitionHeight, ["renderers"] = l.renderers.Select(x => (object)(x == null ? null : Paths.Of(x.transform, root))).ToList() }).ToList();
                    break;
                case Collider col:
                    j["enabled"] = col.enabled;
                    j["isTrigger"] = col.isTrigger;
                    j["material"] = col.sharedMaterial != null ? col.sharedMaterial.name : null;
                    if (col is BoxCollider bc) { j["center"] = Json.V(bc.center); j["size"] = Json.V(bc.size); }
                    else if (col is SphereCollider sc) { j["center"] = Json.V(sc.center); j["radius"] = sc.radius; }
                    else if (col is CapsuleCollider cc) { j["center"] = Json.V(cc.center); j["radius"] = cc.radius; j["height"] = cc.height; j["direction"] = cc.direction; }
                    else if (col is MeshCollider mc) { j["mesh"] = MeshInfo(mc.sharedMesh); j["convex"] = mc.convex; }
                    break;
                case Rigidbody rb:
                    j["mass"] = rb.mass; j["linearDamping"] = rb.linearDamping; j["angularDamping"] = rb.angularDamping;
                    j["useGravity"] = rb.useGravity; j["isKinematic"] = rb.isKinematic; j["interpolation"] = rb.interpolation.ToString();
                    j["collisionDetection"] = rb.collisionDetectionMode.ToString(); j["centerOfMass"] = Json.V(rb.centerOfMass);
                    j["constraints"] = rb.constraints.ToString();
                    break;
                case Joint jt:
                    j["connectedBody"] = jt.connectedBody != null ? Paths.Of(jt.connectedBody.transform, root) : null;
                    j["anchor"] = Json.V(jt.anchor); j["axis"] = Json.V(jt.axis); j["connectedAnchor"] = Json.V(jt.connectedAnchor);
                    j["autoConfigure"] = jt.autoConfigureConnectedAnchor;
                    if (jt is HingeJoint hj) { j["useLimits"] = hj.useLimits; j["limits"] = new object[] { hj.limits.min, hj.limits.max }; j["useSpring"] = hj.useSpring; j["useMotor"] = hj.useMotor; }
                    break;
                case Light l:
                    j["lightType"] = l.type.ToString(); j["range"] = l.range; j["intensity"] = l.intensity; j["color"] = new object[] { l.color.r, l.color.g, l.color.b };
                    j["spotAngle"] = l.spotAngle; j["shadows"] = l.shadows.ToString();
                    break;
                case AudioSource a:
                    j["clip"] = a.clip != null ? a.clip.name : null; j["volume"] = a.volume; j["pitch"] = a.pitch; j["spatialBlend"] = a.spatialBlend;
                    j["loop"] = a.loop; j["playOnAwake"] = a.playOnAwake; j["minDistance"] = a.minDistance; j["maxDistance"] = a.maxDistance;
                    break;
                case ParticleSystem ps:
                    var main = ps.main;
                    j["duration"] = main.duration; j["loop"] = main.loop; j["startLifetime"] = main.startLifetime.constant; j["startSpeed"] = main.startSpeed.constant;
                    j["startSize"] = main.startSize.constant; j["maxParticles"] = main.maxParticles; j["playOnAwake"] = main.playOnAwake;
                    j["simulationSpace"] = main.simulationSpace.ToString();
                    break;
            }
            if ((c.GetType().Namespace ?? "").StartsWith("Footlong"))
                j["fields"] = Fields(c, root);
            return j;
        }
    }
}
