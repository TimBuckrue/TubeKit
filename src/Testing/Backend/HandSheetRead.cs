// The hand sheet's reads in the game (HandSheets runs them, HandSheetFile writes them). Each read is caught on its own:
// what throws is one line of the run's or the item's problems, and the run goes on.
//
//   the skeleton  HandPose's rest arrays for both hands, with the game's parents checked against HandJoints
//   a hand model  a Gloves object's skinned mesh for each hand: the bind-pose vertices, normals, UV 0, bone weights,
//                 bind poses, and triangles. The game's meshes are not readable, so the vertex and index data come from
//                 the mesh's own graphics buffers (Mesh.GetVertexBuffer, GetIndexBuffer, GetBoneWeightBuffer), decoded
//                 by each attribute's format and offset. A readable mesh is read directly. When the index buffer does
//                 not read, SkinnedMeshRenderer.BakeMesh gives the triangles (its vertices are posed, so only its
//                 indices are kept). Materials: plain values only, no texture
//   an item       every GrabPoint under the prefab, in the root's frame, with its settings, its main shape, and each
//                 alternate with its blend settings and subpose links, and on a magazine the palming points of the
//                 grab point the hand takes to hold a second magazine, and on an attachment each grab point's place from
//                 its attach point. The prefab is only read, never instantiated
//
// Game side (v200596): HandPose (defaultPositionsLeft/Right, defaultRotationsLeft/Right, BoneParentIndices, Valid),
// HandPoseAsset (leftHandPose, rightHandPose), Gloves (GetRoot, GetBones, wearableDef), GloveSwitcher (defaultGloves,
// handAnimLeft, handAnimRight), HandAnimator.WearingGloves, ItemWearableDef (slot, gloveWornPrefab), GrabPoint (mainPose,
// alternatePoses and its settings), GrabPoint.AlternatePose, GrabPoint.BlendBehaviour, FirearmBase.mainGrip,
// MagazinePalming (MagPalmingInteractions), MagazinePalming.MagPalmInteraction (MagazinePalmGrabPoint, ReferencePoint,
// SecondaryMagPosition), LocalPoint (localPosition, localRotation), Attachment.AttachPoints (AttachPoint.Point).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;
using UnityEngine.Rendering;
using XRHand = Footlong.Input.XRHand;

namespace TubeKit.Backend
{
    internal static class HandSheetRead
    {
        internal static string Why(Exception e) => e.GetType().Name + ": " + e.Message;

        // ------------------------------------------------------------------------------------------------ the skeleton
        /// <summary>the rest shapes into the run. A game whose joints differ from TubeKit's is a problem line</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Skeleton(HandSheetRun run)
        {
            // the rest arrays' length is the game's joint count when it runs (HandPose.boneCount is fixed when TubeKit is built)
            int n = HandPose.defaultPositionsLeft != null ? HandPose.defaultPositionsLeft.Length : 0;
            if (n != HandJoints.Count)
            {
                run.Problem("the skeleton", $"the game's hands have {n} joints, not {HandJoints.Count}: this TubeKit does not know this game");
                return;
            }
            for (int i = 0; i < HandJoints.Count; i++)
                if (HandPose.BoneParentIndices.GetParentIndex(i) != HandJoints.Parents[i])
                    run.Problem("the skeleton", $"the game's parent of {HandJoints.Names[i]} is not TubeKit's: this TubeKit does not know this game");
            run.RestLeft = Side(HandPose.defaultPositionsLeft, HandPose.defaultRotationsLeft);
            run.RestRight = Side(HandPose.defaultPositionsRight, HandPose.defaultRotationsRight);
            if (run.RestLeft == null || run.RestRight == null) run.Problem("the skeleton", "the game's rest shapes do not have 26 joints");
        }

        static HandPoseSide Side(Vector3[] pos, Quaternion[] rot)
        {
            if (pos == null || rot == null || pos.Length != HandJoints.Count || rot.Length != HandJoints.Count) return null;
            var s = new HandPoseSide();
            for (int i = 0; i < HandJoints.Count; i++)
            {
                s.Pos[i] = V(pos[i]);
                s.Rot[i] = Q(rot[i]);
            }
            return s;
        }

        static HandPoseSide Side(HandPose p) => p != null && HandPose.Valid(p) ? Side(p.bonePositions, p.boneRotations) : null;

        // ------------------------------------------------------------------------------------------------ the player's gloves
        /// <summary>the player's glove switcher's default gloves (the bare hand), or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Gloves BareGloves(out string why)
        {
            var pick = Switcher(out why);
            if (pick == null) return null;
            var g = TemplateFields.Get<Gloves>(pick, "defaultGloves", null);
            if (g == null) why = "the player's glove switcher has no default gloves";
            return g;
        }

        /// <summary>the glove switcher that dresses the player's own hands, or null and why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static GloveSwitcher Switcher(out string why)
        {
            why = null;
            var l = Animator(XRHand.Left);
            var r = Animator(XRHand.Right);
            if (l == null && r == null) { why = "the player's hands were not found"; return null; }
            foreach (var s in UnityEngine.Object.FindObjectsByType<GloveSwitcher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var sl = TemplateFields.Get<HandAnimator>(s, "handAnimLeft", null);
                var sr = TemplateFields.Get<HandAnimator>(s, "handAnimRight", null);
                if ((l != null && sl == l) || (r != null && sr == r)) return s;
            }
            why = "the player's glove switcher was not found";
            return null;
        }

        /// <summary>
        /// the glove item each hand wears, by the game's own rule (GloveSwitcher.UpdateGlovesFromSlot): one glove slot
        /// filled dresses both hands with its glove, both filled dress the left hand from the left slot and the right
        /// from the right (the other way round on a mirrored switcher), none leaves the bare hand (null). The Gloves
        /// objects the game makes do not name their item, so the slots do. False when the slots cannot be read
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool WornItems(out ItemDef left, out ItemDef right, out string why)
        {
            left = right = null;
            var sw = Switcher(out why);
            WearableSlot sl = null, sr = null;
            if (sw != null)
            {
                sl = TemplateFields.Get<WearableSlot>(sw, "slotLeft", null);
                sr = TemplateFields.Get<WearableSlot>(sw, "slotRight", null);
            }
            var p = Singleton<Player>.I;
            if ((sl == null || sr == null) && p != null && p.wearableSlots != null)
            {
                sl = p.wearableSlots.gloveLeft;
                sr = p.wearableSlots.gloveRight;
            }
            if (sl == null || sr == null) { why = why ?? "the player's glove slots were not found"; return false; }
            var dl = SlotItem(sl);
            var dr = SlotItem(sr);
            bool mirrored = sw != null && TemplateFields.Get(sw, "mirrored", false);
            if (dl != null && dr != null)
            {
                left = mirrored ? dr : dl;
                right = mirrored ? dl : dr;
            }
            else left = right = dl ?? dr;
            why = null;
            return true;
        }

        static ItemDef SlotItem(WearableSlot slot)
        {
            if (slot == null || !slot.Occupied) return null;
            var def = slot.Storage.storable?.wearable?.Def;
            return def != null ? def.Item : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static HandAnimator Animator(XRHand h)
        {
            var p = Singleton<Player>.I;
            var ih = p != null ? p.GetInteractionHand(h) : null;
            return ih != null ? ih.animator : null;
        }

        /// <summary>true once the player's two hands wear gloves</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool HandsReady()
        {
            var l = Animator(XRHand.Left);
            var r = Animator(XRHand.Right);
            return l != null && r != null && l.WearingGloves != null && r.WearingGloves != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Gloves Worn(XRHand h)
        {
            var a = Animator(h);
            return a != null ? a.WearingGloves : null;
        }

        /// <summary>the glove item a Gloves object was made from, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ItemDef ItemOf(Gloves g)
        {
            var w = g != null ? g.wearableDef : null;
            return w != null ? w.Item : null;
        }

        /// <summary>null when the item is a glove item, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string NotAGlove(ItemDef def, string asked)
        {
            if (def == null) return "the game has no item " + asked;
            if (!def.TryGetProperty<ItemWearableDef>(out var w) || w == null || w.slot != ItemWearableDef.Slot.Gloves)
                return asked + " is not a glove item";
            if (w.gloveWornPrefab == null || string.IsNullOrEmpty(w.gloveWornPrefab.AssetGuid)) return asked + " has no hand model";
            return null;
        }

        /// <summary>every glove item of the game, in the item tables' order</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<ItemDef> AllGloves()
        {
            var list = new List<ItemDef>();
            foreach (var d in ItemDb.GetItemsWithProperty<ItemWearableDef>())
            {
                string why;
                try { why = NotAGlove(d, ""); } catch (Exception) { why = "unreadable"; }
                if (d != null && why == null && !list.Contains(d)) list.Add(d);
            }
            return list;
        }

        /// <summary>a glove item's worn prefab, loaded as the game loads it. The caller releases the handle</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static ObjectHandle<GameObject> LoadGlove(ItemDef def) => def.GetProperty<ItemWearableDef>().gloveWornPrefab.GetHandle();

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Release(ObjectHandle<GameObject> h)
        {
            try { h?.Release(); } catch (Exception) { }
        }

        // ------------------------------------------------------------------------------------------------ a hand model
        /// <summary>both hands of a Gloves object into the model. Each hand that fails is a problem line, and the other is kept</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Model(HandModelData m, Gloves left, Gloves right, HandSheetRun run, HandTextures tex)
        {
            foreach (var h in new[] { XRHand.Left, XRHand.Right })
            {
                string side = h == XRHand.Left ? "left" : "right";
                var g = (h == XRHand.Left ? left : right) ?? left ?? right;
                try
                {
                    var s = Hand(g, h, out string why, m.Id, run, tex);
                    if (s == null) { run.Problem(m.Id + " " + side + " hand", why); continue; }
                    s.Side = h == XRHand.Left ? 0 : 1;
                    string bad = HandMeshFile.Problem(s);
                    if (bad != null) { run.Problem(m.Id + " " + side + " hand", "its mesh did not read whole: " + bad); continue; }
                    if (h == XRHand.Left) m.Left = s; else m.Right = s;
                }
                catch (Exception e)
                {
                    run.Problem(m.Id + " " + side + " hand", "it could not be read (" + Why(e) + ")");
                }
            }
        }

        static HandMeshSide Hand(Gloves g, XRHand h, out string why, string model, HandSheetRun run, HandTextures tex)
        {
            why = null;
            var root = g.GetRoot(h);
            var joints = g.GetBones(h);
            if (root == null) { why = "the gloves have no root for this hand"; return null; }
            if (joints == null || joints.Length != HandJoints.Count) { why = "the gloves do not have 26 joints for this hand"; return null; }
            SkinnedMeshRenderer smr = null;
            int meshes = 0;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r != null && r.sharedMesh != null) { meshes++; if (smr == null) smr = r; }
            if (smr == null) { why = "no skinned mesh under the hand's root"; return null; }
            var mesh = smr.sharedMesh;
            var s = new HandMeshSide { Mesh = mesh.name };
            if (meshes > 1) s.Read = meshes + " meshes, the first read";

            // the mesh's bones: each one's joint, by the transform the gloves give for that joint
            var bones = smr.bones ?? new Transform[0];
            s.BoneJoints = new int[bones.Length];
            for (int k = 0; k < bones.Length; k++) s.BoneJoints[k] = bones[k] != null ? Array.IndexOf(joints, bones[k]) : -1;
            var bind = mesh.bindposes ?? new Matrix4x4[0];
            if (bind.Length != bones.Length) { why = $"the mesh has {bind.Length} bind poses for {bones.Length} bones"; return null; }
            s.BindPoses = new float[bind.Length * 16];
            for (int k = 0; k < bind.Length; k++)
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 4; c++) s.BindPoses[k * 16 + r * 4 + c] = bind[k][r, c];

            string how = Vertices(mesh, s, out why);
            if (how == null) return null;
            string idx = Indices(mesh, smr, s, out why);
            if (idx == null) return null;
            s.Read = (s.Read != null ? s.Read + ", " : "") + "vertices from " + how + ", triangles from " + idx;

            var rs = root.transform.localScale;
            if (!Unit(rs)) s.RootScale = V(rs);
            bool scaled = false;
            var js = new float[HandJoints.Count][];
            for (int i = 0; i < HandJoints.Count; i++)
            {
                var ls = joints[i] != null ? joints[i].localScale : Vector3.one;
                js[i] = V(ls);
                if (!Unit(ls)) scaled = true;
            }
            if (scaled) s.JointScales = js;
            foreach (var mat in smr.sharedMaterials) s.Materials.Add(Material(mat, model, run, tex));
            return s;
        }

        static bool Unit(Vector3 v) => Mathf.Abs(v.x - 1f) < 1e-4f && Mathf.Abs(v.y - 1f) < 1e-4f && Mathf.Abs(v.z - 1f) < 1e-4f;

        // ------------------------------------------------------------------------------------------------ vertices
        static string Vertices(Mesh mesh, HandMeshSide s, out string why) => Vertices(mesh, s, true, out why);

        /// <summary>
        /// positions, normals, UV 0, and 4 bone weights per vertex -> how they were read, or null and why not. Without
        /// weights (an item sheet's mesh, docs\ITEM_SHEET.md) the mesh's own are not read: every vertex has weight 1 on
        /// bone 0
        /// </summary>
        internal static string Vertices(Mesh mesh, HandMeshSide s, bool weights, out string why)
        {
            why = null;
            int n = mesh.vertexCount;
            if (n < 1) { why = "the mesh has no vertices"; return null; }
            if (mesh.isReadable)
            {
                var p = mesh.vertices;
                var nm = mesh.normals;
                var uv = mesh.uv;
                var bw = weights ? mesh.boneWeights : null;
                s.Positions = new float[n * 3];
                for (int i = 0; i < n; i++) { s.Positions[i * 3] = p[i].x; s.Positions[i * 3 + 1] = p[i].y; s.Positions[i * 3 + 2] = p[i].z; }
                if (nm != null && nm.Length == n)
                {
                    s.Normals = new float[n * 3];
                    for (int i = 0; i < n; i++) { s.Normals[i * 3] = nm[i].x; s.Normals[i * 3 + 1] = nm[i].y; s.Normals[i * 3 + 2] = nm[i].z; }
                }
                if (uv != null && uv.Length == n)
                {
                    s.Uvs = new float[n * 2];
                    for (int i = 0; i < n; i++) { s.Uvs[i * 2] = uv[i].x; s.Uvs[i * 2 + 1] = uv[i].y; }
                }
                if (!weights) { OneBone(s, n); return "the mesh"; }
                if (bw == null || bw.Length != n) { why = "the mesh has no bone weights"; return null; }
                s.BoneIndices = new ushort[n * 4];
                s.Weights = new float[n * 4];
                for (int i = 0; i < n; i++)
                {
                    var b = bw[i];
                    SetWeight(s, i, 0, b.boneIndex0, b.weight0);
                    SetWeight(s, i, 1, b.boneIndex1, b.weight1);
                    SetWeight(s, i, 2, b.boneIndex2, b.weight2);
                    SetWeight(s, i, 3, b.boneIndex3, b.weight3);
                }
                return "the mesh";
            }

            // the graphics buffers: each stream read once, each attribute decoded from it
            var streams = new Dictionary<int, byte[]>();
            byte[] Stream(int k)
            {
                if (!streams.TryGetValue(k, out var d)) streams[k] = d = ReadVertexStream(mesh, k);
                return d;
            }
            VertexAttributeDescriptor? pos = null, nor = null, tex = null, wgt = null, ind = null;
            foreach (var a in mesh.GetVertexAttributes())
            {
                switch (a.attribute)
                {
                    case VertexAttribute.Position: pos = a; break;
                    case VertexAttribute.Normal: nor = a; break;
                    case VertexAttribute.TexCoord0: tex = a; break;
                    case VertexAttribute.BlendWeight: wgt = a; break;
                    case VertexAttribute.BlendIndices: ind = a; break;
                }
            }
            if (pos == null) { why = "the mesh has no positions"; return null; }
            s.Positions = Decode(mesh, pos.Value, Stream(pos.Value.stream), n, 3);
            if (s.Positions == null) { why = "the mesh's positions could not be read from the graphics card"; return null; }
            if (nor != null) s.Normals = Decode(mesh, nor.Value, Stream(nor.Value.stream), n, 3);
            if (tex != null) s.Uvs = Decode(mesh, tex.Value, Stream(tex.Value.stream), n, 2);
            if (!weights) { OneBone(s, n); return "the graphics buffers"; }

            float[] w = null, ix = null;
            if (ind != null)
            {
                ix = Decode(mesh, ind.Value, Stream(ind.Value.stream), n, 4);
                w = wgt != null ? Decode(mesh, wgt.Value, Stream(wgt.Value.stream), n, 4) : null;
                if (ix != null && w == null && wgt == null)
                {
                    // one bone per vertex: no weights in the mesh, the weight is 1
                    w = new float[n * 4];
                    for (int i = 0; i < n; i++) w[i * 4] = 1f;
                }
            }
            string how = "the graphics buffers";
            if (ix == null || w == null)
            {
                // the skin's own buffer: per vertex 4 weights (float) then 4 bone indices (uint)
                if (!SkinBuffer(mesh, n, out w, out ix)) { why = "the mesh's bone weights could not be read from the graphics card"; return null; }
                how = "the graphics buffers and the skin buffer";
            }
            s.BoneIndices = new ushort[n * 4];
            s.Weights = new float[n * 4];
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 4; k++) SetWeight(s, i, k, (int)ix[i * 4 + k], w[i * 4 + k]);
            return how;
        }

        /// <summary>every vertex's first weight 1 on bone 0, the others 0</summary>
        static void OneBone(HandMeshSide s, int n)
        {
            s.BoneIndices = new ushort[n * 4];
            s.Weights = new float[n * 4];
            for (int i = 0; i < n; i++) s.Weights[i * 4] = 1f;
        }

        static void SetWeight(HandMeshSide s, int v, int k, int bone, float weight)
        {
            if (weight <= 0f || bone < 0 || bone > ushort.MaxValue) { s.BoneIndices[v * 4 + k] = 0; s.Weights[v * 4 + k] = 0f; return; }
            s.BoneIndices[v * 4 + k] = (ushort)bone;
            s.Weights[v * 4 + k] = Mathf.Min(weight, 1f);
        }

        /// <summary>a vertex stream's bytes from the graphics card, or null. The buffer's target is widened only when
        /// the first read gives nothing, and put back</summary>
        static byte[] ReadVertexStream(Mesh mesh, int stream)
        {
            var d = GetData(() => mesh.GetVertexBuffer(stream));
            if (d != null) return d;
            var old = mesh.vertexBufferTarget;
            if ((old & GraphicsBuffer.Target.Raw) != 0) return null;
            try
            {
                mesh.vertexBufferTarget = old | GraphicsBuffer.Target.Raw;
                return GetData(() => mesh.GetVertexBuffer(stream));
            }
            catch (Exception) { return null; }
            finally
            {
                try { mesh.vertexBufferTarget = old; } catch (Exception) { }
            }
        }

        /// <summary>a graphics buffer's bytes, or null when it gives none or only zeros. The buffer is disposed</summary>
        static byte[] GetData(Func<GraphicsBuffer> get)
        {
            GraphicsBuffer gb = null;
            try
            {
                gb = get();
                if (gb == null || gb.count <= 0 || gb.stride <= 0) return null;
                var data = new byte[(long)gb.count * gb.stride];
                gb.GetData(data);
                foreach (byte b in data) if (b != 0) return data;
                return null;
            }
            catch (Exception) { return null; }
            finally
            {
                try { gb?.Dispose(); } catch (Exception) { }
            }
        }

        /// <summary>one attribute of every vertex as floats (n * dim, missing components 0), or null</summary>
        static float[] Decode(Mesh mesh, VertexAttributeDescriptor a, byte[] data, int n, int dim)
        {
            if (data == null) return null;
            int stride = mesh.GetVertexBufferStride(a.stream);
            int offset = mesh.GetVertexAttributeOffset(a.attribute);
            int size = FormatSize(a.format);
            if (stride <= 0 || offset < 0 || size == 0 || (long)(n - 1) * stride + offset + size * a.dimension > data.Length) return null;
            var o = new float[n * dim];
            int d = System.Math.Min(dim, a.dimension);
            for (int i = 0; i < n; i++)
                for (int k = 0; k < d; k++) o[i * dim + k] = Component(data, i * stride + offset + k * size, a.format);
            foreach (float f in o) if (float.IsNaN(f) || float.IsInfinity(f)) return null;
            return o;
        }

        static int FormatSize(VertexAttributeFormat f)
        {
            switch (f)
            {
                case VertexAttributeFormat.Float32: case VertexAttributeFormat.UInt32: case VertexAttributeFormat.SInt32: return 4;
                case VertexAttributeFormat.Float16: case VertexAttributeFormat.UNorm16: case VertexAttributeFormat.SNorm16:
                case VertexAttributeFormat.UInt16: case VertexAttributeFormat.SInt16: return 2;
                case VertexAttributeFormat.UNorm8: case VertexAttributeFormat.SNorm8: case VertexAttributeFormat.UInt8: case VertexAttributeFormat.SInt8: return 1;
                default: return 0;
            }
        }

        static float Component(byte[] d, int at, VertexAttributeFormat f)
        {
            switch (f)
            {
                case VertexAttributeFormat.Float32: return BitConverter.ToSingle(d, at);
                case VertexAttributeFormat.Float16: return Mathf.HalfToFloat(BitConverter.ToUInt16(d, at));
                case VertexAttributeFormat.UNorm16: return BitConverter.ToUInt16(d, at) / 65535f;
                case VertexAttributeFormat.SNorm16: return Mathf.Max(BitConverter.ToInt16(d, at) / 32767f, -1f);
                case VertexAttributeFormat.UNorm8: return d[at] / 255f;
                case VertexAttributeFormat.SNorm8: return Mathf.Max((sbyte)d[at] / 127f, -1f);
                case VertexAttributeFormat.UInt8: return d[at];
                case VertexAttributeFormat.SInt8: return (sbyte)d[at];
                case VertexAttributeFormat.UInt16: return BitConverter.ToUInt16(d, at);
                case VertexAttributeFormat.SInt16: return BitConverter.ToInt16(d, at);
                case VertexAttributeFormat.UInt32: return BitConverter.ToUInt32(d, at);
                case VertexAttributeFormat.SInt32: return BitConverter.ToInt32(d, at);
            }
            return 0f;
        }

        static bool SkinBuffer(Mesh mesh, int n, out float[] w, out float[] ix)
        {
            w = ix = null;
            byte[] data = null;
            int stride = 0;
            GraphicsBuffer gb = null;
            try
            {
                gb = mesh.GetBoneWeightBuffer(SkinWeights.FourBones);
                if (gb == null || gb.count != n || gb.stride != 32) return false;
                stride = gb.stride;
                data = new byte[(long)gb.count * gb.stride];
                gb.GetData(data);
            }
            catch (Exception) { return false; }
            finally
            {
                try { gb?.Dispose(); } catch (Exception) { }
            }
            w = new float[n * 4];
            ix = new float[n * 4];
            bool any = false;
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 4; k++)
                {
                    w[i * 4 + k] = BitConverter.ToSingle(data, i * stride + k * 4);
                    ix[i * 4 + k] = BitConverter.ToUInt32(data, i * stride + 16 + k * 4);
                    if (w[i * 4 + k] > 0f) any = true;
                }
            return any;
        }

        // ------------------------------------------------------------------------------------------------ triangles
        /// <summary>
        /// each submesh's triangles (base vertex added) -> how they were read, or null and why not. The renderer is baked
        /// for its triangles only when it is a skinned one and the graphics buffers give none
        /// </summary>
        internal static string Indices(Mesh mesh, Renderer renderer, HandMeshSide s, out string why)
        {
            var smr = renderer as SkinnedMeshRenderer;
            why = null;
            int subs = mesh.subMeshCount, n = s.VertexCount;
            if (subs < 1 || subs > 64) { why = $"the mesh has {subs} submeshes"; return null; }
            for (int i = 0; i < subs; i++)
                if (mesh.GetSubMesh(i).topology != MeshTopology.Triangles) { why = "submesh " + i + " is not made of triangles"; return null; }
            if (mesh.isReadable)
            {
                for (int i = 0; i < subs; i++) s.Submeshes.Add(Checked(mesh.GetIndices(i), n));
                return Whole(s) ? "the mesh" : Fail(s, out why);
            }
            var data = ReadIndexBuffer(mesh);
            if (data != null)
            {
                bool wide = mesh.indexFormat == IndexFormat.UInt32;
                int size = wide ? 4 : 2;
                for (int i = 0; i < subs; i++)
                {
                    var d = mesh.GetSubMesh(i);
                    if ((long)(d.indexStart + d.indexCount) * size > data.Length) { s.Submeshes.Clear(); break; }
                    var a = new int[d.indexCount];
                    for (int k = 0; k < a.Length; k++)
                    {
                        int at = (d.indexStart + k) * size;
                        a[k] = (wide ? (int)BitConverter.ToUInt32(data, at) : BitConverter.ToUInt16(data, at)) + d.baseVertex;
                    }
                    s.Submeshes.Add(Checked(a, n));
                }
                if (s.Submeshes.Count == subs && Whole(s)) return "the graphics buffers";
                s.Submeshes.Clear();
            }
            if (smr == null) { why = "the triangles could not be read from the graphics card"; return null; }
            // the renderer baked: its triangles are the mesh's own (its vertices are posed, and are not kept)
            Mesh baked = null;
            try
            {
                baked = new Mesh();
                smr.BakeMesh(baked);
                if (baked.vertexCount != n || baked.subMeshCount != subs) { why = "the triangles could not be read"; return null; }
                for (int i = 0; i < subs; i++) s.Submeshes.Add(Checked(baked.GetIndices(i), n));
                return Whole(s) ? "the baked mesh" : Fail(s, out why);
            }
            catch (Exception e) { why = "the triangles could not be read (" + Why(e) + ")"; return null; }
            finally
            {
                if (baked != null) UnityEngine.Object.Destroy(baked);
            }
        }

        static byte[] ReadIndexBuffer(Mesh mesh)
        {
            var d = GetData(() => mesh.GetIndexBuffer());
            if (d != null) return d;
            var old = mesh.indexBufferTarget;
            if ((old & GraphicsBuffer.Target.Raw) != 0) return null;
            try
            {
                mesh.indexBufferTarget = old | GraphicsBuffer.Target.Raw;
                return GetData(() => mesh.GetIndexBuffer());
            }
            catch (Exception) { return null; }
            finally
            {
                try { mesh.indexBufferTarget = old; } catch (Exception) { }
            }
        }

        /// <summary>the indices, or an empty list when one is out of range or the count is not a multiple of 3</summary>
        static int[] Checked(int[] a, int n)
        {
            if (a == null || a.Length % 3 != 0) return new int[0];
            foreach (int i in a) if (i < 0 || i >= n) return new int[0];
            return a;
        }

        static bool Whole(HandMeshSide s)
        {
            int tris = 0;
            foreach (var sub in s.Submeshes) tris += sub.Length;
            return tris > 0;
        }

        static string Fail(HandMeshSide s, out string why)
        {
            s.Submeshes.Clear();
            why = "the triangles did not read whole";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ materials
        // The game's hands draw with "Shader Graphs/Footlong Standard" (the names TubeKit's own GameMaterials sets): a
        // color _BaseColor, a color map _BaseMap, a normal map _BumpMap with _BumpScale, and a packed map _PbrMap
        // (occlusion in red, roughness in green, metal in blue) with its multiplier _OccRoughMetal. It has no metallic or
        // smoothness float. Unity's own names come after them, for a glove on another shader. A value no name finds is
        // a problem line that lists the shader's properties, once per shader.
        internal static readonly string[] ColorNames = { "_BaseColor", "_Color" }, BaseMapNames = { "_BaseMap", "_MainTex" };
        static readonly string[] NormalNames = { "_BumpMap", "_NormalMap" }, NormalScaleNames = { "_BumpScale" };
        static readonly string[] PackedNames = { "_PbrMap" }, PackedScaleNames = { "_OccRoughMetal" };
        static readonly string[] MetallicNames = { "_Metallic" }, SmoothnessNames = { "_Smoothness", "_Glossiness" };
        static readonly string[] PbrChannels = { "occlusion", "roughness", "metal", null };

        /// <summary>a material's values and maps, with the property each was read from</summary>
        static HandMaterialData Material(Material m, string model, HandSheetRun run, HandTextures tex)
        {
            var o = new HandMaterialData();
            if (m == null) return o;
            o.Name = m.name;
            var sh = m.shader;
            o.Shader = sh != null ? sh.name : null;
            string what = model + " material " + (o.Name ?? "unnamed");
            try
            {
                string color = Flagged(sh, ShaderPropertyFlags.MainColor, ShaderPropertyType.Color) ?? First(m, sh, ColorNames, ShaderPropertyType.Color);
                if (color != null) { var c = m.GetColor(color); o.Color = new[] { c.r, c.g, c.b, c.a }; o.Properties.Add(Kv("color", color)); }
                string metal = First(m, sh, MetallicNames, null);
                if (metal != null) { o.Metallic = m.GetFloat(metal); o.Properties.Add(Kv("metallic", metal)); }
                string smooth = First(m, sh, SmoothnessNames, null);
                if (smooth != null) { o.Smoothness = m.GetFloat(smooth); o.Properties.Add(Kv("smoothness", smooth)); }
                string baseMap = Flagged(sh, ShaderPropertyFlags.MainTexture, ShaderPropertyType.Texture) ?? First(m, sh, BaseMapNames, ShaderPropertyType.Texture);
                var bt = baseMap != null ? m.GetTexture(baseMap) : null;
                if (baseMap != null) o.Properties.Add(Kv("baseMap", baseMap));
                o.Texture = bt != null ? bt.name : null;
                string normal = First(m, sh, NormalNames, ShaderPropertyType.Texture);
                var nt = normal != null ? m.GetTexture(normal) : null;
                if (normal != null) o.Properties.Add(Kv("normalMap", normal));
                string ns = First(m, sh, NormalScaleNames, null);
                if (ns != null) { o.NormalScale = m.GetFloat(ns); o.Properties.Add(Kv("normalScale", ns)); }
                string packed = First(m, sh, PackedNames, ShaderPropertyType.Texture);
                var pt = packed != null ? m.GetTexture(packed) : null;
                if (packed != null) { o.Properties.Add(Kv("packedMap", packed)); o.PackedChannels = (string[])PbrChannels.Clone(); }
                string ps = First(m, sh, PackedScaleNames, ShaderPropertyType.Color);
                if (ps != null) { var c = m.GetColor(ps); o.PackedScale = new[] { c.r, c.g, c.b, c.a }; o.Properties.Add(Kv("packedScale", ps)); }

                if (color == null || baseMap == null) tex?.Unknown(sh, what, "color or color map", run);
                if (metal == null && smooth == null && packed == null) tex?.Unknown(sh, what, "metal or smoothness", run);
                if (tex != null && tex.Enabled)
                {
                    o.BaseMap = tex.Save(bt, HandTextures.Kind.Color, what, run, out _);
                    o.NormalMap = tex.Save(nt, HandTextures.Kind.Normal, what, run, out o.NormalFrom);
                    o.PackedMap = tex.Save(pt, HandTextures.Kind.Packed, what, run, out _);
                }
            }
            catch (Exception e) { run.Problem(what, "its values could not be read (" + Why(e) + ")"); }
            return o;
        }

        static KeyValuePair<string, string> Kv(string k, string v) => new KeyValuePair<string, string>(k, v);

        internal static string Flagged(Shader sh, ShaderPropertyFlags flag, ShaderPropertyType type)
        {
            if (sh == null) return null;
            for (int i = 0; i < sh.GetPropertyCount(); i++)
                if ((sh.GetPropertyFlags(i) & flag) != 0 && sh.GetPropertyType(i) == type) return sh.GetPropertyName(i);
            return null;
        }

        /// <summary>the first of the names the shader has, of the type (a float or a range when type is null)</summary>
        internal static string First(Material m, Shader sh, string[] names, ShaderPropertyType? type)
        {
            foreach (var n in names)
            {
                if (!m.HasProperty(n)) continue;
                if (sh == null) return n;
                int i = sh.FindPropertyIndex(n);
                if (i < 0) continue;
                var t = sh.GetPropertyType(i);
                if (type != null ? t == type.Value : t == ShaderPropertyType.Float || t == ShaderPropertyType.Range) return n;
            }
            return null;
        }

        /// <summary>a shader's properties as one line: each name with its type</summary>
        internal static string PropertyList(Shader sh)
        {
            if (sh == null) return "no shader";
            var parts = new List<string>();
            for (int i = 0; i < sh.GetPropertyCount(); i++) parts.Add(sh.GetPropertyName(i) + " (" + sh.GetPropertyType(i) + ")");
            return parts.Count == 0 ? "none" : string.Join(", ", parts.ToArray());
        }

        // ------------------------------------------------------------------------------------------------ an item
        /// <summary>every grab point of a loaded prefab into the item file</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Item(HandItemFile f, GameObject prefab)
        {
            var root = prefab.transform;
            GrabPoint main = null;
            try { var fb = prefab.GetComponent<FirearmBase>(); main = fb != null ? fb.mainGrip : null; }
            catch (Exception e) { f.Problem("the gun's main grip could not be read (" + Why(e) + ")"); }
            var gps = prefab.GetComponentsInChildren<GrabPoint>(true);
            if (gps.Length == 0) f.Problem("the item has no grab points");
            foreach (var gp in gps)
            {
                if (gp == null) continue;
                var g = new HandGrabPointData { Name = gp.name, Path = PathOf(gp.transform, root), Active = gp.gameObject.activeSelf, Enabled = gp.enabled, MainGrip = gp == main };
                g.Pos = V(root.InverseTransformPoint(gp.transform.position));
                g.Rot = Q(Quaternion.Inverse(root.rotation) * gp.transform.rotation);
                var sc = Vector3.one;
                for (var x = gp.transform; x != null && x != root; x = x.parent) sc = Vector3.Scale(sc, x.localScale);
                g.Scale = V(sc);
                f.GrabPoints.Add(g);
                try { g.Settings = Settings(gp); }
                catch (Exception e) { f.Problem(g.Path + ": the settings could not be read (" + Why(e) + ")"); }
                try { g.Main = Shape(gp.mainPose, f, g.Path + " main shape"); }
                catch (Exception e) { f.Problem(g.Path + ": the main shape could not be read (" + Why(e) + ")"); }
                try { Alternates(gp, g, f); }
                catch (Exception e) { f.Problem(g.Path + ": the alternates could not be read (" + Why(e) + ")"); }
            }
            try { Palming(prefab, f); }
            catch (Exception e) { f.Problem("the magazine's palming could not be read (" + Why(e) + ")"); }
            try { Attach(prefab, f); }
            catch (Exception e) { f.Problem("the attachment's attach point could not be read (" + Why(e) + ")"); }
        }

        /// <summary>
        /// on an attachment, each grab point's place from its attach point (Attachment.AttachPoints[0].Point, in the root's
        /// frame), so TubeKit for Unity's Turn as the Game's puts a mod's grab point where the hand lands on the game's
        /// </summary>
        static void Attach(GameObject prefab, HandItemFile f)
        {
            var att = prefab.GetComponent<Attachment>();
            if (att == null || att.AttachPoints == null || att.AttachPoints.Length == 0) return;
            var ap = att.AttachPoints[0].Point;
            float[] apPos = ap != null ? V(ap.localPosition) : new float[] { 0, 0, 0 };
            float[] apRot = ap != null ? Q(ap.localRotation) : new float[] { 0, 0, 0, 1 };
            foreach (var g in f.GrabPoints)
            {
                HandGrabTurn.Relative(apPos, apRot, g.Pos, g.Rot, out var pos, out var rot);
                g.Attach = new HandPlace { Pos = pos, Rot = rot };
            }
        }

        /// <summary>
        /// each palming interaction of a magazine on the grab point the hand takes for it: where the component is, and its
        /// reference and secondary points per hand (MagazinePalming.MagPalmInteraction). The game puts a second magazine's
        /// reference point on the held one's secondary point
        /// </summary>
        static void Palming(GameObject prefab, HandItemFile f)
        {
            var root = prefab.transform;
            foreach (var mp in prefab.GetComponentsInChildren<MagazinePalming>(true))
            {
                if (mp == null || mp.MagPalmingInteractions == null) continue;
                var frame = new HandPlace
                {
                    Pos = V(root.InverseTransformPoint(mp.transform.position)),
                    Rot = Q(Quaternion.Inverse(root.rotation) * mp.transform.rotation),
                };
                foreach (var it in mp.MagPalmingInteractions)
                {
                    var gp = it != null ? it.MagazinePalmGrabPoint : null;
                    if (gp == null) continue;
                    string path = PathOf(gp.transform, root);
                    var g = f.GrabPoints.Find(x => x.Path == path);
                    if (g == null) { f.Problem("the palming grab point " + path + " is not one of the item's grab points"); continue; }
                    if (g.Palm != null) { f.Problem(path + ": two palming interactions use it, so the first is kept"); continue; }
                    g.Palm = new HandPalmData
                    {
                        Frame = frame,
                        ReferenceLeft = Place(it.ReferencePoint(XRHand.Left)),
                        ReferenceRight = Place(it.ReferencePoint(XRHand.Right)),
                        SecondaryLeft = Place(it.SecondaryMagPosition(XRHand.Left)),
                        SecondaryRight = Place(it.SecondaryMagPosition(XRHand.Right)),
                    };
                }
            }
        }

        static HandPlace Place(LocalPoint p) =>
            p == null ? new HandPlace() : new HandPlace { Pos = V(p.localPosition), Rot = Q(p.localRotation) };

        static void Alternates(GrabPoint gp, HandGrabPointData g, HandItemFile f)
        {
            var arr = gp.alternatePoses ?? new GrabPoint.AlternatePose[0];
            for (int i = 0; i < arr.Length; i++)
            {
                var a = arr[i];
                var o = new HandAlternateData { Subpose = a.isSubpose };
                var bb = a.blendBehaviour;
                if (bb != null)
                {
                    o.Blend = new HandBlendData
                    {
                        Id = bb.id ?? "", Enabled = bb.enabled, Hands = Hands((int)bb.handedness), Type = bb.type.ToString(), InputKey = bb.inputKey.ToString(),
                        Value = bb.value, Influence = bb.influence, Smoothing = bb.smoothing, HoldPoseInfluence = bb.holdPoseInfluence,
                        HoldPoseSmoothing = bb.holdPoseSmoothing,
                    };
                    if (bb.enableMask)
                    {
                        var m = bb.mask;
                        o.Blend.Mask = new List<string>();
                        if (m.palm) o.Blend.Mask.Add("palm");
                        if (m.thumb) o.Blend.Mask.Add("thumb");
                        if (m.index) o.Blend.Mask.Add("index");
                        if (m.middle) o.Blend.Mask.Add("middle");
                        if (m.ring) o.Blend.Mask.Add("ring");
                        if (m.pinky) o.Blend.Mask.Add("little");
                    }
                }
                foreach (int k in a.subposes ?? new int[0])
                {
                    if (k >= 0 && k < arr.Length && k != i) o.Subposes.Add(k);
                    else f.Problem(g.Path + ": alternate " + i + " names alternate " + k + " as a subpose, which it does not have");
                }
                o.Shape = Shape(a.poseAsset, f, g.Path + " alternate " + i);
                g.Alternates.Add(o);
            }
        }

        static HandShapeData Shape(HandPoseAsset asset, HandItemFile f, string what)
        {
            if (asset == null) return null;
            var s = new HandShapeData { Asset = asset.name, Left = Side(asset.leftHandPose), Right = Side(asset.rightHandPose) };
            if (s.Left == null) f.Problem(what + ": the left hand's shape is not whole");
            if (s.Right == null) f.Problem(what + ": the right hand's shape is not whole");
            return s;
        }

        static HandGrabSettings Settings(GrabPoint gp)
        {
            var s = new HandGrabSettings
            {
                Shape = TemplateFields.Get(gp, "shape")?.ToString(),
                Length = TemplateFields.Get(gp, "shapeLength", float.NaN),
                AllowFlip = TemplateFields.Get(gp, "shapeAllowFlip") as bool?,
                FlipAxis = TemplateFields.Get(gp, "shapeFlipAxis")?.ToString(),
                AllowSliding = TemplateFields.Get(gp, "shapeAllowSliding") as bool?,
                RotationRounding = TemplateFields.Get(gp, "shapeRotationRounding") as int?,
                BoxSize = V(gp.shapeBoxSize),
                BoxMargin = TemplateFields.Get(gp, "shapeBoxMargin", float.NaN),
                Hands = Hands((int)gp.allowHandedness),
                PoseMatching = gp.poseMatching.ToString(),
                HoldPoseInfluence = gp.holdPoseInfluence,
                ControllerReference = gp.ControllerReferenceTransform.ToString(),
                ControllerOffsetLeft = new HandPlace { Pos = V(gp.controllerOffsetLeft.position), Rot = Q(gp.controllerOffsetLeft.rotation) },
                ControllerOffsetRight = new HandPlace { Pos = V(gp.controllerOffsetRight.position), Rot = Q(gp.controllerOffsetRight.rotation) },
                TwoHanded = gp.twoHandGrabAllowed,
                AdvancedEaseIn = gp.advancedEaseIn,
                RotationWeighting = gp.rotationWeighting,
                GrabDistanceMul = gp.grabDistanceMul,
                UseGrabVolume = gp.useGrabVolume,
                GrabVolumeFilter = gp.grabVolumeFilter.ToString(),
                IsolateInteraction = gp.isolateInteraction,
            };
            return s;
        }

        /// <summary>a handedness as the sheet names it, by its bits: both, left, right, or none</summary>
        internal static string Hands(int v)
        {
            bool l = (v & 1) != 0, r = (v & 2) != 0;
            return l && r ? "both" : l ? "left" : r ? "right" : "none";
        }

        /// <summary>an object's path under the root, as a template sheet writes it: "" for the root, then names down,
        /// with "#2" after the name of a second sibling of the same name</summary>
        internal static string PathOf(Transform t, Transform root)
        {
            var segs = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent)
            {
                string seg = x.name;
                int same = 0;
                if (x.parent != null)
                    for (int i = 0; i < x.GetSiblingIndex(); i++) if (x.parent.GetChild(i).name == x.name) same++;
                if (same > 0) seg += "#" + (same + 1);
                segs.Add(seg);
            }
            segs.Reverse();
            return string.Join("/", segs.ToArray());
        }

        // ------------------------------------------------------------------------------------------------ numbers
        static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };

        static float[] Q(Quaternion q)
        {
            float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (n < 1e-6f || float.IsNaN(n)) return new float[] { 0, 0, 0, 1 };
            return new[] { q.x / n, q.y / n, q.z / n, q.w / n };
        }
    }
}
