// Suite "rig": how the game draws the player's hands, read in the Hub. For each hand the 26 bones Gloves.GetBones
// gives against the rest shape (HandPose.default*) and against the skinned mesh's bind poses; every renderer of every
// Gloves object in the scene and of the wrist menu's glove proxies; each skinned mesh with what of its vertex data code
// can reach (counts and yes or no only: no vertex data is written); the glove items in the item tables and the one
// worn; the default gloves an empty glove slot binds; the colliders on the hands.
// Files: rig_results.json (findings), rig_bones.json, rig_renderers.json, rig_gloves.json, rig_colliders.json.
// Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using UnityEngine.Rendering;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitHandProbe
{
    internal static class RigSuite
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            var rep = new Report(run, "rig_results.json");
            var st = new Steps(rep);
            current = rep;
            run.Stage("letting the Hub settle", 60f);
            yield return Wait.Real(2f);
            rep.Root["scene"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            rep.Root["paused"] = Pause.IsPaused;
            var cam = Hands.HeadCamera();
            int mask = cam != null ? cam.cullingMask : ~0;
            rep.Root["headCamera"] = cam != null ? new J { ["path"] = Paths.Full(cam.transform), ["cullingMask"] = mask, ["layers"] = Layers(mask) } : null;
            rep.Check("the head camera is found (TubeKit's pictures copy its culling mask)", cam != null, cam != null ? Paths.Full(cam.transform) : "none");

            var probes = new Dictionary<int, J>();

            run.Stage("the bones of each hand", 120f);
            var bones = new J();
            foreach (var h in Hands.Both)
            {
                var hj = bones.Obj(h.ToString());
                st.Do("the bones of the " + h + " hand", () => HandBones(rep, h, hj));
                yield return null;
            }
            Report.WriteFile(run, "rig_bones.json", bones);
            rep.Save();

            run.Stage("every renderer that draws a hand", 300f);
            var rend = new J();
            st.Do("the renderers of the hands", () => Renderers(rep, rend, mask, probes));
            rend["meshAccess"] = probes.Values.ToList();
            Report.WriteFile(run, "rig_renderers.json", rend);
            rep.Save();
            yield return null;

            run.Stage("the glove items and the gloves worn", 300f);
            var gl = new J();
            yield return st.Co("the glove items", GloveItems(rep, st, gl));
            Report.WriteFile(run, "rig_gloves.json", gl);
            rep.Save();

            run.Stage("the colliders on the hands", 120f);
            var col = new J();
            st.Do("the colliders on the hands", () => Colliders(rep, col));
            Report.WriteFile(run, "rig_colliders.json", col);
            current = null;
            rep.Close();
        }

        public static List<object> Layers(int mask)
        {
            var l = new List<object>();
            for (int i = 0; i < 32; i++)
                if ((mask & (1 << i)) != 0) l.Add(i + " " + LayerMask.LayerToName(i));
            return l;
        }

        // ---------------------------------------------------------------------------------------------- bones
        static void HandBones(Report rep, XRHand h, J j)
        {
            var anim = Hands.Animator(h);
            rep.Check(h + " hand: the player's HandAnimator is found", anim != null, anim != null ? Paths.Full(anim.transform) : "Player.GetInteractionHand(" + h + ").animator is null");
            if (anim == null) return;
            j["animator"] = new J
            {
                ["path"] = Paths.Full(anim.transform), ["activeInHierarchy"] = anim.gameObject.activeInHierarchy, ["enabled"] = anim.enabled,
                ["hand"] = anim.hand.ToString(), ["mimicPlayer"] = anim.MimicPlayer, ["grabbing"] = anim.GrabbingPoint != null ? Paths.Full(anim.GrabbingPoint.transform) : null,
                ["worldPos"] = Json.V(anim.transform.position), ["worldRot"] = Json.Q(anim.transform.rotation), ["lossyScale"] = Json.V(anim.transform.lossyScale),
                ["handCollider"] = anim.handCollider != null ? Paths.Full(anim.handCollider.transform) : null,
            };
            var gl = anim.WearingGloves;
            rep.Check(h + " hand: the HandAnimator wears gloves", gl != null, gl != null ? gl.GetType().Name + " " + gl.name : "WearingGloves is null");
            if (gl == null) return;
            var root = gl.GetRoot(h);
            j["gloves"] = new J
            {
                ["type"] = gl.GetType().FullName, ["object"] = Paths.Full(gl.transform), ["wearableDef"] = gl.wearableDef != null && gl.wearableDef.Item != null ? Items.Id(gl.wearableDef.Item) : null,
                ["root"] = root != null ? Paths.Full(root.transform) : null, ["rootParentIsAnimator"] = root != null && root.transform.parent == anim.transform,
                ["rootLocalPos"] = root != null ? Json.V(root.transform.localPosition) : null, ["rootLocalRot"] = root != null ? Json.Q(root.transform.localRotation) : null,
                ["rootLocalScale"] = root != null ? Json.V(root.transform.localScale) : null,
                ["rootActive"] = root != null && root.activeInHierarchy, ["rootLayer"] = root != null ? root.layer + " " + LayerMask.LayerToName(root.layer) : null,
            };
            var bones = gl.GetBones(h);
            rep.Check(h + " hand: Gloves.GetBones gives 26 bones", bones != null && bones.Length == 26, (bones?.Length ?? -1) + " bones");
            if (bones == null) return;

            // the skinned mesh of this hand, for the bind poses
            var smr = root != null ? root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault() : null;
            if (smr == null) smr = gl.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.bones != null && bones.Any(b => b != null && s.bones.Contains(b)));
            Matrix4x4[] bind = null;
            Transform[] smrBones = null;
            if (smr != null)
            {
                smrBones = smr.bones;
                try { bind = smr.sharedMesh != null ? smr.sharedMesh.bindposes : null; } catch (Exception e) { j["bindPosesError"] = e.GetType().Name + ": " + e.Message; }
            }
            j["skinnedMesh"] = smr != null ? Paths.Full(smr.transform) : null;
            j["bindPoses"] = bind?.Length ?? -1;

            var restP = Hands.RestPositions(h);
            var restR = Hands.RestRotations(h);
            var list = j.Arr("bones");
            float maxPos = 0f, maxAng = 0f, maxPosFingers = 0f, maxAngFingers = 0f, maxBindPos = 0f, maxBindAng = 0f;
            string maxPosBone = null, maxAngBone = null, maxBindPosBone = null, maxBindAngBone = null;
            int parentsAsExpected = 0;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                int pi = Hands.Parent(i);
                var e = new J { ["i"] = i, ["bone"] = Hands.BoneName(i) };
                list.Add(e);
                if (b == null) { e["missing"] = true; continue; }
                Transform expected = pi >= 0 && pi < bones.Length ? bones[pi] : (root != null ? root.transform : null);
                bool parentOk = b.parent == expected;
                if (parentOk) parentsAsExpected++;
                e["name"] = b.name;
                e["parent"] = b.parent != null ? b.parent.name : null;
                e["expectedParent"] = pi >= 0 ? Hands.BoneName(pi) + " (" + (expected != null ? expected.name : "null") + ")" : "the glove root (" + (expected != null ? expected.name : "null") + ")";
                e["parentAsExpected"] = parentOk;
                e["children"] = b.childCount;
                e["localPos"] = Json.V(b.localPosition);
                e["localRot"] = Json.Q(b.localRotation);
                e["localEuler"] = Json.V(b.localEulerAngles);
                e["localScale"] = Json.V(b.localScale);
                e["lossyScale"] = Json.V(b.lossyScale);
                e["layer"] = b.gameObject.layer;
                e["restPos"] = Json.V(restP[i]);
                e["restRot"] = Json.Q(restR[i]);
                float dp = (b.localPosition - restP[i]).magnitude * 1000f;
                float da = Hands.Angle(b.localRotation, restR[i]);
                e["restPosDiffMm"] = Json.R3(dp);
                e["restAngleDiffDeg"] = Json.R3(da);
                e["restLengthMm"] = Json.R3(restP[i].magnitude * 1000f);
                e["drawnLengthMm"] = Json.R3(b.localPosition.magnitude * 1000f);
                if (i != HandPose.BoneIndices.Wrist)
                {
                    if (dp > maxPos) { maxPos = dp; maxPosBone = Hands.BoneName(i); }
                    if (da > maxAng) { maxAng = da; maxAngBone = Hands.BoneName(i); }
                    if (i >= 2) { maxPosFingers = Mathf.Max(maxPosFingers, dp); maxAngFingers = Mathf.Max(maxAngFingers, da); }
                }
                // the rest as the mesh was bound: the bone's pose relative to its parent bone, from the bind poses
                int k = smrBones != null ? Array.IndexOf(smrBones, b) : -1;
                e["skinIndex"] = k;
                if (bind != null && k >= 0 && k < bind.Length)
                {
                    int kp = pi >= 0 && smrBones != null ? Array.IndexOf(smrBones, bones[pi]) : -1;
                    Matrix4x4 local = kp >= 0 && kp < bind.Length ? bind[kp] * bind[k].inverse : bind[k].inverse;
                    Vector3 bp = local.GetColumn(3);
                    Quaternion br = local.rotation;
                    e["bindLocalPos"] = Json.V(bp);
                    e["bindLocalRot"] = Json.Q(br);
                    e["bindLocalScale"] = Json.V(local.lossyScale);
                    e["bindRelativeTo"] = kp >= 0 ? "parent bone" : "mesh space";
                    if (kp >= 0)
                    {
                        float bdp = (bp - restP[i]).magnitude * 1000f, bda = Hands.Angle(br, restR[i]);
                        e["bindVsRestPosMm"] = Json.R3(bdp);
                        e["bindVsRestAngleDeg"] = Json.R3(bda);
                        if (bdp > maxBindPos) { maxBindPos = bdp; maxBindPosBone = Hands.BoneName(i); }
                        if (bda > maxBindAng) { maxBindAng = bda; maxBindAngBone = Hands.BoneName(i); }
                    }
                }
            }
            j["parentsAsExpected"] = parentsAsExpected;
            j["maxRestPosDiffMm"] = Json.R3(maxPos);
            j["maxRestPosDiffBone"] = maxPosBone;
            j["maxRestAngleDiffDeg"] = Json.R3(maxAng);
            j["maxRestAngleDiffBone"] = maxAngBone;
            j["maxBindVsRestPosMm"] = Json.R3(maxBindPos);
            j["maxBindVsRestPosBone"] = maxBindPosBone;
            j["maxBindVsRestAngleDeg"] = Json.R3(maxBindAng);
            j["maxBindVsRestAngleBone"] = maxBindAngBone;
            rep.Check(h + " hand: every bone's parent is the one HandPose.BoneParentIndices names", parentsAsExpected == bones.Length, parentsAsExpected + " of " + bones.Length);
            rep.Fact(h + " hand: drawn bones against the rest arrays (wrist left out)",
                $"largest offset {maxPos:F2} mm at {maxPosBone}, largest angle {maxAng:F2} deg at {maxAngBone}; fingers only {maxPosFingers:F2} mm, {maxAngFingers:F2} deg");
            rep.Fact(h + " hand: the mesh's bind poses against the rest arrays",
                bind == null ? "no bind poses read" : $"largest offset {maxBindPos:F2} mm at {maxBindPosBone}, largest angle {maxBindAng:F2} deg at {maxBindAngBone}");

            // the free pose the game copies from hand tracking every frame, on the desktop
            try
            {
                var free = Singleton<Footlong.Input>.I != null ? Singleton<Footlong.Input>.I.GetHandTracking(h) : null;
                j["handTracking"] = Hands.Pose(free);
                if (free != null && HandPose.Valid(free))
                {
                    float fp = 0f, fa = 0f;
                    for (int i = 0; i < 26; i++)
                    {
                        if (i == HandPose.BoneIndices.Wrist) continue;
                        fp = Mathf.Max(fp, (free.bonePositions[i] - restP[i]).magnitude * 1000f);
                        fa = Mathf.Max(fa, Hands.Angle(free.boneRotations[i], restR[i]));
                    }
                    rep.Fact(h + " hand: the desktop's hand tracking pose against the rest arrays", $"largest offset {fp:F2} mm, largest angle {fa:F2} deg, wrist at {Json.R3(free.bonePositions[1].x)}, {Json.R3(free.bonePositions[1].y)}, {Json.R3(free.bonePositions[1].z)}");
                }
            }
            catch (Exception e) { j["handTrackingError"] = e.GetType().Name + ": " + e.Message; }
        }

        // ---------------------------------------------------------------------------------------------- renderers
        static void Renderers(Report rep, J j, int camMask, Dictionary<int, J> probes)
        {
            var la = Hands.Animator(XRHand.Left);
            var ra = Hands.Animator(XRHand.Right);
            var sw = Hands.Switcher(out var switchers);
            var defaultGloves = sw != null ? R.Get(sw, "defaultGloves") as Gloves : null;
            j["switchers"] = switchers.Select(s => (object)new J
            {
                ["path"] = Paths.Full(s.transform), ["isThePlayers"] = s == sw,
                ["defaultGloves"] = (R.Get(s, "defaultGloves") as Gloves) is Gloves dg && dg != null ? Paths.Full(dg.transform) : null,
                ["matchPlayerGloveSlot"] = R.Get(s, "matchPlayerGloveSlot"), ["mirrored"] = R.Get(s, "mirrored"),
                ["handAnimLeft"] = (R.Get(s, "handAnimLeft") as HandAnimator) is HandAnimator l && l != null ? Paths.Full(l.transform) : null,
                ["handAnimRight"] = (R.Get(s, "handAnimRight") as HandAnimator) is HandAnimator r && r != null ? Paths.Full(r.transform) : null,
            }).ToList();
            rep.Check("the player's GloveSwitcher is found", sw != null, switchers.Count + " switchers in the scene");
            rep.Check("the player's GloveSwitcher has default gloves (what an empty glove slot binds)", defaultGloves != null,
                defaultGloves != null ? defaultGloves.GetType().Name + " " + Paths.Full(defaultGloves.transform) : "none");
            j["defaultGloves"] = defaultGloves != null ? Paths.Full(defaultGloves.transform) : null;
            bool wearingDefault = la != null && ra != null && la.WearingGloves == defaultGloves && ra.WearingGloves == defaultGloves && defaultGloves != null;
            rep.Fact("the hands wear the default gloves now", wearingDefault ? "yes, both" : "no: left " + Name(la?.WearingGloves) + ", right " + Name(ra?.WearingGloves));

            var all = UnityEngine.Object.FindObjectsByType<Gloves>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            rep.Fact("Gloves objects in the scene", all.Length + ": " + string.Join(", ", all.Select(g => g.GetType().Name + " " + g.name)));
            var gl = j.Arr("gloves");
            foreach (var g in all)
            {
                var gj = new J
                {
                    ["type"] = g.GetType().FullName, ["object"] = Paths.Full(g.transform), ["activeInHierarchy"] = g.gameObject.activeInHierarchy,
                    ["isDefault"] = g == defaultGloves,
                    ["wornLeft"] = la != null && la.WearingGloves == g, ["wornRight"] = ra != null && ra.WearingGloves == g,
                    ["boundLeft"] = g.boundAnimatorLeft != null ? Paths.Full(g.boundAnimatorLeft.transform) : null,
                    ["boundRight"] = g.boundAnimatorRight != null ? Paths.Full(g.boundAnimatorRight.transform) : null,
                    ["wearableDef"] = g.wearableDef != null && g.wearableDef.Item != null ? Items.Id(g.wearableDef.Item) : null,
                    ["fields"] = Dumper.Fields(g, g.transform),
                };
                var seen = new HashSet<Renderer>();
                var rl = gj.Arr("renderers");
                foreach (var h in Hands.Both)
                {
                    var root = g.GetRoot(h);
                    gj[h + "Root"] = root != null ? new J { ["path"] = Paths.Full(root.transform), ["activeSelf"] = root.activeSelf, ["activeInHierarchy"] = root.activeInHierarchy, ["layer"] = root.layer + " " + LayerMask.LayerToName(root.layer) } : null;
                    if (root != null)
                        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                            if (seen.Add(r)) rl.Add(RendererInfo(r, camMask, probes, h + " root"));
                }
                foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                    if (seen.Add(r)) rl.Add(RendererInfo(r, camMask, probes, "under the Gloves object"));
                gl.Add(gj);
                rep.Fact("Gloves " + g.name + " (" + g.GetType().Name + ")", rl.Count + " renderers" + (g == defaultGloves ? ", the default gloves" : "") +
                    ((la != null && la.WearingGloves == g) || (ra != null && ra.WearingGloves == g) ? ", worn now" : ""));
            }
            if (defaultGloves != null)
                rep.Fact("the bare hand (no glove item worn) is the default gloves", defaultGloves.GetType().Name + " " + Paths.Full(defaultGloves.transform) +
                    ": see its renderers in rig_renderers.json, gloves[] with isDefault true");

            // the wrist menu's glove proxies: what the wrist menu draws for the gloves
            var wm = j.Arr("wristMenuGloveSwitchers");
            foreach (var w in UnityEngine.Object.FindObjectsByType<WristMenuGloveSwitcher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var wj = new J { ["path"] = Paths.Full(w.transform) };
                var rl = wj.Arr("renderers");
                foreach (var name in new[] { "defaultGloveL", "defaultGloveR", "currentGloveL", "currentGloveR" })
                {
                    var go = R.Get(w, name) as GameObject;
                    wj[name] = go != null ? Paths.Full(go.transform) : null;
                    if (go != null) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) rl.Add(RendererInfo(r, camMask, probes, name));
                }
                wm.Add(wj);
            }
            rep.Fact("wrist menu glove switchers", wm.Count.ToString());
        }

        static string Name(Gloves g) => g == null ? "none" : g.GetType().Name + " " + g.name;

        public static J RendererInfo(Renderer r, int camMask, Dictionary<int, J> probes, string where)
        {
            var go = r.gameObject;
            var j = new J
            {
                ["where"] = where, ["path"] = Paths.Full(r.transform), ["type"] = r.GetType().Name,
                ["activeSelf"] = go.activeSelf, ["activeInHierarchy"] = go.activeInHierarchy, ["enabled"] = r.enabled, ["isVisible"] = r.isVisible,
                ["forceRenderingOff"] = r.forceRenderingOff, ["layer"] = go.layer, ["layerName"] = LayerMask.LayerToName(go.layer),
                ["inHeadCameraMask"] = (camMask & (1 << go.layer)) != 0, ["renderingLayerMask"] = (long)r.renderingLayerMask,
                ["shadows"] = r.shadowCastingMode.ToString(), ["bounds"] = new J { ["center"] = Json.V(r.bounds.center), ["size"] = Json.V(r.bounds.size) },
                ["materials"] = r.sharedMaterials.Select(m => (object)(m == null ? null : new J { ["name"] = m.name, ["shader"] = m.shader != null ? m.shader.name : null, ["queue"] = m.renderQueue })).ToList(),
            };
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr)
            {
                mesh = smr.sharedMesh;
                j["rootBone"] = smr.rootBone != null ? Paths.Full(smr.rootBone) : null;
                j["updateWhenOffscreen"] = smr.updateWhenOffscreen;
                j["quality"] = smr.quality.ToString();
                j["localBounds"] = new J { ["center"] = Json.V(smr.localBounds.center), ["size"] = Json.V(smr.localBounds.size) };
                var bones = smr.bones;
                j["boneCount"] = bones?.Length ?? 0;
                j["bones"] = bones?.Select(b => (object)(b != null ? b.name : null)).ToList();
                j["mesh"] = MeshInfo(mesh);
                if (mesh != null)
                {
                    int id = mesh.GetInstanceID();
                    if (!probes.ContainsKey(id)) probes[id] = MeshAccess(smr, mesh);
                    j["meshAccess"] = "see meshAccess[] for " + mesh.name;
                }
            }
            else if (r is MeshRenderer)
            {
                var mf = r.GetComponent<MeshFilter>();
                mesh = mf != null ? mf.sharedMesh : null;
                j["mesh"] = MeshInfo(mesh);
            }
            return j;
        }

        public static J MeshInfo(Mesh m)
        {
            if (m == null) return null;
            var j = new J { ["name"] = m.name, ["vertices"] = m.vertexCount, ["submeshCount"] = m.subMeshCount, ["isReadable"] = m.isReadable, ["blendShapes"] = m.blendShapeCount };
            long idx = 0;
            var subs = j.Arr("submeshes");
            for (int i = 0; i < m.subMeshCount; i++)
            {
                try
                {
                    var d = m.GetSubMesh(i);
                    if (d.topology == MeshTopology.Triangles) idx += d.indexCount;
                    subs.Add(new J { ["topology"] = d.topology.ToString(), ["indexStart"] = d.indexStart, ["indexCount"] = d.indexCount, ["baseVertex"] = d.baseVertex, ["firstVertex"] = d.firstVertex, ["vertexCount"] = d.vertexCount });
                }
                catch (Exception e) { subs.Add("(" + e.GetType().Name + ": " + e.Message + ")"); }
            }
            j["triangles"] = idx / 3;
            j["bounds"] = new J { ["center"] = Json.V(m.bounds.center), ["size"] = Json.V(m.bounds.size) };
            try { j["indexFormat"] = m.indexFormat.ToString(); } catch (Exception) { }
            try
            {
                j["attributes"] = m.GetVertexAttributes().Select(a => (object)(a.attribute + " " + a.format + " x" + a.dimension + " stream " + a.stream)).ToList();
            }
            catch (Exception e) { j["attributes"] = "(" + e.GetType().Name + ": " + e.Message + ")"; }
            try
            {
                var bp = m.bindposes;
                j["bindPoseCount"] = bp?.Length ?? 0;
                j["bindPoses"] = bp?.Select(x => (object)Json.M(x)).ToList();
            }
            catch (Exception e) { j["bindPoses"] = "(" + e.GetType().Name + ": " + e.Message + ")"; }
            return j;
        }

        // ---------------------------------------------------------------------------------------------- mesh access
        /// <summary>the game's error lines while a part runs: reading a mesh that is not readable logs instead of throwing</summary>
        sealed class LogCatch : IDisposable
        {
            public readonly List<object> Lines = new List<object>();
            public LogCatch() { Application.logMessageReceived += On; }
            void On(string m, string s, LogType t) { if (t != LogType.Log && Lines.Count < 10) Lines.Add(t + ": " + m); }
            public void Dispose() { Application.logMessageReceived -= On; }
        }

        static string Err(Exception e) => e.GetType().Name + ": " + e.Message;

        /// <summary>
        /// whether the mesh's vertex data can be had, each way: Mesh.vertices, SkinnedMeshRenderer.BakeMesh, the vertex
        /// buffers through the graphics buffer calls, the bone weight buffer, and the skinned output buffer. Counts and yes
        /// or no only. The vertex buffer target is changed only when reading without the change failed, and put back
        /// </summary>
        public static J MeshAccess(SkinnedMeshRenderer smr, Mesh m)
        {
            var j = new J { ["mesh"] = m.name, ["renderer"] = Paths.Full(smr.transform), ["isReadable"] = m.isReadable, ["vertexCount"] = m.vertexCount };
            var ways = new List<string>();

            var a = j.Obj("meshVertices");
            if (!m.isReadable) { a["tried"] = false; a["why"] = "the mesh is not readable"; }
            else
            {
                using (var lc = new LogCatch())
                {
                    try { var v = m.vertices; a["ok"] = v != null && v.Length > 0; a["count"] = v?.Length ?? 0; if (v != null && v.Length > 0) ways.Add("Mesh.vertices"); }
                    catch (Exception e) { a["ok"] = false; a["error"] = Err(e); }
                    try { var bw = m.GetAllBoneWeights(); a["boneWeights"] = bw.Length; a["boneWeightsOk"] = bw.Length > 0; }
                    catch (Exception e) { a["boneWeightsOk"] = false; a["boneWeightsError"] = Err(e); }
                    try { var bpv = m.GetBonesPerVertex(); a["bonesPerVertex"] = bpv.Length; }
                    catch (Exception e) { a["bonesPerVertexError"] = Err(e); }
                    a["gameLog"] = lc.Lines;
                }
            }

            foreach (bool useScale in new[] { false, true })
            {
                var b = j.Obj(useScale ? "bakeMeshWithScale" : "bakeMesh");
                Mesh baked = null;
                using (var lc = new LogCatch())
                {
                    try
                    {
                        baked = new Mesh();
                        smr.BakeMesh(baked, useScale);
                        b["ok"] = baked.vertexCount > 0;
                        b["count"] = baked.vertexCount;
                        b["isReadable"] = baked.isReadable;
                        b["submeshes"] = baked.subMeshCount;
                        if (baked.vertexCount > 0 && !useScale) ways.Add("BakeMesh");
                        try { var bw = baked.GetAllBoneWeights(); b["boneWeights"] = bw.Length; b["boneWeightsOk"] = bw.Length > 0; }
                        catch (Exception e) { b["boneWeightsOk"] = false; b["boneWeightsError"] = Err(e); }
                    }
                    catch (Exception e) { b["ok"] = false; b["error"] = Err(e); }
                    finally { if (baked != null) UnityEngine.Object.Destroy(baked); }
                    b["gameLog"] = lc.Lines;
                }
            }

            var g = j.Obj("graphicsBuffers");
            g["vertexBufferCount"] = m.vertexBufferCount;
            g["vertexBufferTarget"] = m.vertexBufferTarget.ToString();
            bool anyOk = false;
            var streams = g.Arr("streams");
            for (int s = 0; s < m.vertexBufferCount; s++)
            {
                var sj = ReadStream(m, s);
                anyOk |= sj["ok"] is bool ok && ok;
                streams.Add(sj);
            }
            if (!anyOk && m.vertexBufferCount > 0)
            {
                var old = m.vertexBufferTarget;
                g["retriedWithRawTarget"] = true;
                using (var lc = new LogCatch())
                {
                    try
                    {
                        m.vertexBufferTarget = old | GraphicsBuffer.Target.Raw;
                        g["targetAfterChange"] = m.vertexBufferTarget.ToString();
                        var raw = g.Arr("streamsRawTarget");
                        for (int s = 0; s < m.vertexBufferCount; s++)
                        {
                            var sj = ReadStream(m, s);
                            anyOk |= sj["ok"] is bool ok && ok;
                            raw.Add(sj);
                        }
                    }
                    catch (Exception e) { g["rawTargetError"] = Err(e); }
                    finally
                    {
                        try { m.vertexBufferTarget = old; } catch (Exception e) { g["targetRestoreError"] = Err(e); }
                        g["targetRestored"] = m.vertexBufferTarget.ToString();
                    }
                    g["gameLog"] = lc.Lines;
                }
            }
            if (anyOk) ways.Add("vertex GraphicsBuffer");

            var w = j.Obj("boneWeightBuffer");
            using (var lc = new LogCatch())
            {
                GraphicsBuffer bw = null;
                try
                {
                    bw = m.GetBoneWeightBuffer(SkinWeights.FourBones);
                    if (bw == null) { w["ok"] = false; w["why"] = "null: no bone weights on the GPU"; }
                    else
                    {
                        w["count"] = bw.count; w["stride"] = bw.stride; w["target"] = bw.target.ToString();
                        var data = new byte[(long)bw.count * bw.stride];
                        bw.GetData(data);
                        w["ok"] = data.Any(x => x != 0);
                        if (w["ok"] is bool ok && ok) ways.Add("bone weight GraphicsBuffer");
                    }
                }
                catch (Exception e) { w["ok"] = false; w["error"] = Err(e); }
                finally { bw?.Dispose(); }
                w["gameLog"] = lc.Lines;
            }

            var sk = j.Obj("skinnedOutputBuffer");
            using (var lc = new LogCatch())
            {
                GraphicsBuffer sb = null;
                try
                {
                    sk["rendererVertexBufferTarget"] = smr.vertexBufferTarget.ToString();
                    sb = smr.GetVertexBuffer();
                    if (sb == null) { sk["ok"] = false; sk["why"] = "null: not skinned on the GPU yet, or the renderer is not drawn"; }
                    else
                    {
                        sk["count"] = sb.count; sk["stride"] = sb.stride; sk["target"] = sb.target.ToString();
                        var data = new byte[(long)sb.count * sb.stride];
                        sb.GetData(data);
                        sk["ok"] = data.Any(x => x != 0);
                        if (sk["ok"] is bool ok && ok) ways.Add("skinned output GraphicsBuffer");
                    }
                }
                catch (Exception e) { sk["ok"] = false; sk["error"] = Err(e); }
                finally { sb?.Dispose(); }
                sk["gameLog"] = lc.Lines;
            }

            j["waysThatWorked"] = ways.Cast<object>().ToList();
            var rep = current;
            rep?.Check("mesh " + m.name + ": vertex data can be had by code", ways.Count > 0, ways.Count > 0 ? string.Join(", ", ways) + "; " + m.vertexCount + " vertices, readable " + m.isReadable : "no way worked; readable " + m.isReadable);
            return j;
        }

        static J ReadStream(Mesh m, int s)
        {
            var j = new J { ["stream"] = s };
            using (var lc = new LogCatch())
            {
                GraphicsBuffer gb = null;
                try
                {
                    j["stride"] = m.GetVertexBufferStride(s);
                    gb = m.GetVertexBuffer(s);
                    if (gb == null) { j["ok"] = false; j["why"] = "null"; }
                    else
                    {
                        j["count"] = gb.count; j["bufferStride"] = gb.stride; j["target"] = gb.target.ToString();
                        var data = new byte[(long)gb.count * gb.stride];
                        gb.GetData(data);
                        j["ok"] = data.Any(x => x != 0);
                        try
                        {
                            var req = AsyncGPUReadback.Request(gb);
                            req.WaitForCompletion();
                            j["asyncReadbackOk"] = !req.hasError;
                            j["asyncReadbackBytes"] = req.hasError ? 0 : req.layerDataSize;
                        }
                        catch (Exception e) { j["asyncReadbackError"] = Err(e); }
                    }
                }
                catch (Exception e) { j["ok"] = false; j["error"] = Err(e); }
                finally { gb?.Dispose(); }
                j["gameLog"] = lc.Lines;
            }
            return j;
        }

        /// <summary>the report the mesh access checks go to, set while a suite reads renderers</summary>
        static Report current;
        internal static void SetCurrent(Report r) => current = r;

        // ---------------------------------------------------------------------------------------------- glove items
        static IEnumerator GloveItems(Report rep, Steps st, J j)
        {
            var p = Hands.Player;
            var worn = j.Obj("worn");
            st.Do("the glove slots", () =>
            {
                var ws = p != null ? p.wearableSlots : null;
                foreach (var h in Hands.Both)
                {
                    var slot = ws == null ? null : (h == XRHand.Left ? ws.gloveLeft : ws.gloveRight);
                    string id = null;
                    if (slot != null && slot.Occupied)
                    {
                        var def = slot.Storage.storable?.wearable?.Def;
                        id = def != null && def.Item != null ? Items.Id(def.Item) : "(occupied, no definition)";
                    }
                    worn[h + "Slot"] = slot != null ? new J { ["path"] = Paths.Full(slot.transform), ["occupied"] = slot.Occupied, ["item"] = id } : null;
                    var anim = Hands.Animator(h);
                    var gl = anim != null ? anim.WearingGloves : null;
                    worn[h + "Gloves"] = gl != null ? gl.GetType().Name + " " + Paths.Full(gl.transform) + (gl.wearableDef != null && gl.wearableDef.Item != null ? " from " + Items.Id(gl.wearableDef.Item) : " (no glove item)") : null;
                    rep.Fact(h + " glove slot", slot == null ? "not found" : slot.Occupied ? "holds " + id : "empty");
                }
            });
            yield return null;

            var items = j.Arr("gloveItems");
            List<ItemDef> defs = null;
            st.Do("the wearables in the item tables", () => defs = ItemDb.GetItemsWithProperty<ItemWearableDef>().ToList());
            if (defs == null) yield break;
            int gloves = 0;
            foreach (var d in defs)
            {
                ItemWearableDef w = null;
                try { w = d.GetProperty<ItemWearableDef>(); } catch (Exception) { }
                if (w == null || w.slot != ItemWearableDef.Slot.Gloves) continue;
                gloves++;
                var e = new J { ["id"] = Items.Id(d), ["asset"] = d.name, ["shownName"] = Items.ShownName(d), ["wearMode"] = w.wearMode.ToString() };
                items.Add(e);
                st.Do("the glove prefab of " + d.name, () => GlovePrefab(w, e));
                yield return null;
            }
            j["wearables"] = defs.Count;
            rep.Check("the item tables list glove items (wearables in the Gloves slot)", gloves > 0, gloves + " of " + defs.Count + " wearables");
            rep.Fact("glove items", string.Join(", ", items.Cast<J>().Select(x => (string)x["id"])));
        }

        static void GlovePrefab(ItemWearableDef w, J e)
        {
            var r = w.gloveWornPrefab;
            e["glovePrefab"] = r != null ? new J { ["guid"] = r.AssetGuid, ["sub"] = r.SubAssetName } : null;
            if (r == null || string.IsNullOrEmpty(r.AssetGuid)) { e["prefab"] = "(none)"; return; }
            ObjectHandle<GameObject> h = null;
            try
            {
                h = r.GetHandle();
                var go = h?.Object;
                if (go == null) { e["prefab"] = "(did not load)"; return; }
                var g = go.GetComponent<Gloves>();
                e["prefabName"] = go.name;
                e["glovesType"] = g != null ? g.GetType().FullName : "(no Gloves component)";
                if (g == null) return;
                foreach (var hand in Hands.Both)
                {
                    var root = g.GetRoot(hand);
                    var bones = g.GetBones(hand);
                    var hj = e.Obj(hand.ToString());
                    hj["root"] = root != null ? Paths.Of(root.transform, go.transform) : null;
                    hj["bones"] = bones?.Length ?? -1;
                    hj["boneNames"] = bones?.Select(b => (object)(b != null ? b.name : null)).ToList();
                    hj["meshes"] = root == null ? null : root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s => (object)new J
                    {
                        ["path"] = Paths.Of(s.transform, go.transform), ["mesh"] = s.sharedMesh != null ? s.sharedMesh.name : null,
                        ["vertices"] = s.sharedMesh != null ? s.sharedMesh.vertexCount : 0, ["isReadable"] = s.sharedMesh != null && s.sharedMesh.isReadable,
                        ["boneCount"] = s.bones?.Length ?? 0,
                        ["materials"] = s.sharedMaterials.Select(m => (object)(m != null ? m.name + " / " + (m.shader != null ? m.shader.name : "?") : null)).ToList(),
                    }).ToList();
                    if (bones != null && bones.Length == 26)
                    {
                        float mp = 0f, ma = 0f;
                        var rp = Hands.RestPositions(hand);
                        var rr = Hands.RestRotations(hand);
                        for (int i = 2; i < 26; i++)
                            if (bones[i] != null)
                            {
                                mp = Mathf.Max(mp, (bones[i].localPosition - rp[i]).magnitude * 1000f);
                                ma = Mathf.Max(ma, Hands.Angle(bones[i].localRotation, rr[i]));
                            }
                        hj["prefabFingersVsRestMaxMm"] = Json.R3(mp);
                        hj["prefabFingersVsRestMaxDeg"] = Json.R3(ma);
                    }
                }
            }
            finally { h?.Release(); }
        }

        // ---------------------------------------------------------------------------------------------- colliders
        static void Colliders(Report rep, J j)
        {
            var p = Hands.Player;
            foreach (var h in Hands.Both)
            {
                var hj = j.Obj(h.ToString());
                var seen = new HashSet<Collider>();
                var list = hj.Arr("colliders");
                void Add(Component under, string where)
                {
                    if (under == null) return;
                    foreach (var c in under.GetComponentsInChildren<Collider>(true))
                        if (seen.Add(c)) list.Add(ColliderInfo(c, where));
                }
                var ih = Hands.Interaction(h);
                var anim = Hands.Animator(h);
                Add(ih, "InteractionHand");
                Add(anim != null ? anim.handCollider : null, "HandCollider");
                if (anim != null && anim.WearingGloves != null && anim.WearingGloves.GetRoot(h) != null) Add(anim.WearingGloves.GetRoot(h).transform, "glove root");
                var hb = R.Get(p, h == XRHand.Left ? "_hitboxHandLeft" : "_hitboxHandRight") as Component;
                Add(hb, "player hitbox");
                hj["handCollider"] = anim != null && anim.handCollider != null ? new J
                {
                    ["path"] = Paths.Full(anim.handCollider.transform), ["collisionMask"] = anim.handCollider.collisionMask.value,
                    ["fields"] = Dumper.Fields(anim.handCollider, anim.handCollider.transform),
                } : null;
                hj["hitbox"] = hb != null ? Paths.Full(hb.transform) : null;
                rep.Fact(h + " hand colliders", list.Count + ": " + string.Join("; ", list.Cast<J>().Select(c => c["where"] + " " + c["type"] + " layer " + c["layerName"] + (true.Equals(c["isTrigger"]) ? " trigger" : ""))));
            }
        }

        static J ColliderInfo(Collider c, string where)
        {
            var j = new J
            {
                ["where"] = where, ["path"] = Paths.Full(c.transform), ["type"] = c.GetType().Name, ["enabled"] = c.enabled, ["isTrigger"] = c.isTrigger,
                ["layer"] = c.gameObject.layer, ["layerName"] = LayerMask.LayerToName(c.gameObject.layer), ["activeInHierarchy"] = c.gameObject.activeInHierarchy,
                ["lossyScale"] = Json.V(c.transform.lossyScale), ["material"] = c.sharedMaterial != null ? c.sharedMaterial.name : null,
                ["body"] = c.attachedRigidbody != null ? Paths.Full(c.attachedRigidbody.transform) : null,
                ["worldBoundsSize"] = Json.V(c.bounds.size),
            };
            if (c is BoxCollider bc) { j["center"] = Json.V(bc.center); j["size"] = Json.V(bc.size); }
            else if (c is SphereCollider sc) { j["center"] = Json.V(sc.center); j["radius"] = sc.radius; }
            else if (c is CapsuleCollider cc) { j["center"] = Json.V(cc.center); j["radius"] = cc.radius; j["height"] = cc.height; j["direction"] = cc.direction; }
            else if (c is MeshCollider mc) { j["mesh"] = mc.sharedMesh != null ? mc.sharedMesh.name : null; j["convex"] = mc.convex; }
            return j;
        }
    }
}
