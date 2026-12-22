// The working parts of an item, each the game's own component copied from a game item and set up on the mod's nodes
// before the item is switched on: lasers (LaserAttachment with the game laser's beam and dot), reflex and holographic
// sights (ReflexSight with the game sight's lens material and reticles), magnified scopes (Scope with the game scope's
// lens material, reticles, and zoom ring), and foregrips (Grip, from a grab point copied from a game foregrip). Nothing
// of the game's rendering is rebuilt: the game's scope camera, its lens shaders, and its laser updates draw them.
//
// Each part is a feature of its own (ItemFeatures.Lasers, Sights, Scopes, Foregrips), probed once at start: a game build
// without a member it needs turns that one part off with one line, and items are built without it.
//
// Game side (v200599): LaserAttachment (private laserGrabPoint, laserLine, laserEnd, laserRange, laserMask, _audio,
// laserEnabled; SavedState.Enabled, RestoreState), ReflexSight (private _virtualRigidbody, _lensRenderer,
// _projectionDistance, _holographic, _reticles, _defaultReticleIndex, _reticleColors, _defaultReticleColorIndex,
// _reticleIntensities, _defaultReticleIntensityIndex, _zeroUnit, _zeroIncrement, _zeroDecimalPlaces; OnReticleChanged,
// SetReticleIntensity, IntensitySetting), ReflexSightReticle (_displayName, _reticleFOV, _isSDF, _reticleTexture,
// _FOVScale), Scope (virtualRigidbody, lensRendererOcular, lensRendererObjective, ocularDiameter, objectiveDiameter,
// baseMagnification, baseFOV, projectionDistance, eyeReliefAlignmentMargin, cameraOffsetOcular, cameraOffsetObjective,
// cameraCullDistanceOcular, cameraCullDistanceObjective, private _isFiberOptic, _reticles, _defaultReticleIndex,
// _reticleColors, _defaultReticleColorIndex, _reticleIntensities, _defaultReticleIntensityIndex, _zeroUnit, _zeroType,
// _zeroIncrement, _zeroDecimalPlaces, _linkedMenuLabel; Magnification, OnReticleChanged, AutoSetupFromTransforms,
// GetCameraFOV), ScopeReticle (_displayName, _firstFocalPlane, _reticle1, _reticle1FOV, _reticle2, _reticle2FOV),
// ScopeMagnificationWheel (private scope, magnificationCurve, wheelTransform, axis, rotation, grabPoints, posNrm), Grip
// (grabPoint, allowTwoHandGrip, type, private resetOffsetWhenOneHanded), HideInProxyRenderer, ReferencableAsset.RefId,
// ExternalReference.Create, ExternalReference<T>.Create.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class AttachmentParts
    {
        const BindingFlags Any = ItemsGame.Any;

        // LaserAttachment
        static FieldInfo laGrab, laLine, laEnd, laRange, laMask, laAudio, laEnabled;
        // ReflexSight
        static FieldInfo rsVrb, rsLens, rsDist, rsHolo, rsReticles, rsDefReticle, rsColors, rsDefColor, rsInts, rsDefInt, rsZeroUnit, rsZeroInc, rsZeroDec;
        // ReflexSightReticle
        static FieldInfo rrName, rrFov, rrSdf, rrTex, rrScale;
        // Scope
        static FieldInfo scFiber, scReticles, scDefReticle, scColors, scDefColor, scInts, scDefInt, scZeroUnit, scZeroType, scZeroInc, scZeroDec;
        // ScopeReticle
        static FieldInfo srName, srFfp, srTex1, srFov1, srTex2, srFov2;
        // ScopeMagnificationWheel
        static FieldInfo whScope, whCurve, whWheel, whAxis, whRot, whGrabs, whPos;
        // Grip
        static FieldInfo grReset;

        /// <summary>names of the game's lens shaders' texture and keyword the own reticles set</summary>
        static readonly int MainTex = Shader.PropertyToID("_MainTex"), Reticle1Tex = Shader.PropertyToID("_Reticle1Tex"), Reticle2Tex = Shader.PropertyToID("_Reticle2Tex");

        // ------------------------------------------------------------------------------------------ start
        internal static void Off(string why)
        {
            foreach (var f in new[] { ItemFeatures.Lasers, ItemFeatures.Sights, ItemFeatures.Scopes, ItemFeatures.Foregrips, ItemFeatures.MountTypes }) f.SetUnavailable(why);
        }

        internal static void Boot()
        {
            Set(ItemFeatures.Lasers, "lasers on items", ProbeLasers);
            Set(ItemFeatures.Sights, "reflex and holographic sights on items", ProbeSights);
            Set(ItemFeatures.Scopes, "scopes on items", ProbeScopes);
            Set(ItemFeatures.Foregrips, "foregrips on items", ProbeForegrips);
            Set(ItemFeatures.MountTypes, "mount types of a mod's own and mounts on items", ItemMounts.Probe);
        }

        static void Set(Feature f, string what, Func<string> probe)
        {
            string missing;
            try { missing = probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing == null) { f.SetAvailable(); return; }
            f.SetUnavailable("this game build has no " + missing + ", which TubeKit's " + what + " need");
            KitLog.Warning("TubeKit's " + what + " are off: " + f.Reason + ". Items are built without them.");
        }

        static FieldInfo F(Type t, string name)
        {
            for (var x = t; x != null; x = x.BaseType)
            {
                var f = x.GetField(name, Any);
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>the first of the names whose field is missing, or null</summary>
        static string Missing(Type t, params string[] names)
        {
            foreach (var n in names) if (F(t, n) == null) return t.Name + "." + n;
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string ProbeLasers()
        {
            var t = typeof(LaserAttachment);
            var m = Missing(t, "laserGrabPoint", "laserLine", "laserEnd", "laserRange", "laserMask", "_audio", "laserEnabled");
            if (m != null) return m;
            laGrab = F(t, "laserGrabPoint"); laLine = F(t, "laserLine"); laEnd = F(t, "laserEnd"); laRange = F(t, "laserRange");
            laMask = F(t, "laserMask"); laAudio = F(t, "_audio"); laEnabled = F(t, "laserEnabled");
            if (laGrab.FieldType != typeof(GrabPoint) || laLine.FieldType != typeof(LineRenderer) || laEnd.FieldType != typeof(MeshRenderer)) return "LaserAttachment's parts of the types TubeKit knows";
            if (typeof(LaserAttachment.SavedState).GetField("Enabled") == null) return "LaserAttachment.SavedState.Enabled";
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string ProbeSights()
        {
            var t = typeof(ReflexSight);
            var m = Missing(t, "_virtualRigidbody", "_lensRenderer", "_projectionDistance", "_holographic", "_reticles", "_defaultReticleIndex", "_reticleColors",
                            "_defaultReticleColorIndex", "_reticleIntensities", "_defaultReticleIntensityIndex", "_zeroUnit", "_zeroIncrement", "_zeroDecimalPlaces")
                    ?? Missing(typeof(ReflexSightReticle), "_displayName", "_reticleFOV", "_isSDF", "_reticleTexture", "_FOVScale");
            if (m != null) return m;
            rsVrb = F(t, "_virtualRigidbody"); rsLens = F(t, "_lensRenderer"); rsDist = F(t, "_projectionDistance"); rsHolo = F(t, "_holographic");
            rsReticles = F(t, "_reticles"); rsDefReticle = F(t, "_defaultReticleIndex"); rsColors = F(t, "_reticleColors"); rsDefColor = F(t, "_defaultReticleColorIndex");
            rsInts = F(t, "_reticleIntensities"); rsDefInt = F(t, "_defaultReticleIntensityIndex"); rsZeroUnit = F(t, "_zeroUnit"); rsZeroInc = F(t, "_zeroIncrement");
            rsZeroDec = F(t, "_zeroDecimalPlaces");
            var r = typeof(ReflexSightReticle);
            rrName = F(r, "_displayName"); rrFov = F(r, "_reticleFOV"); rrSdf = F(r, "_isSDF"); rrTex = F(r, "_reticleTexture"); rrScale = F(r, "_FOVScale");
            if (rsLens.FieldType != typeof(MeshRenderer) || rsReticles.FieldType != typeof(ExternalReference<ReflexSightReticle>[])) return "ReflexSight's lens and reticles of the types TubeKit knows";
            if (typeof(ReflexSight).GetField("OnReticleChanged") == null) return "ReflexSight.OnReticleChanged";
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string ProbeScopes()
        {
            var t = typeof(Scope);
            var m = Missing(t, "virtualRigidbody", "lensRendererOcular", "lensRendererObjective", "ocularDiameter", "objectiveDiameter", "baseMagnification", "baseFOV",
                            "projectionDistance", "eyeReliefAlignmentMargin", "_isFiberOptic", "_reticles", "_defaultReticleIndex", "_reticleColors", "_defaultReticleColorIndex",
                            "_reticleIntensities", "_defaultReticleIntensityIndex", "_zeroUnit", "_zeroType", "_zeroIncrement", "_zeroDecimalPlaces")
                    ?? Missing(typeof(ScopeReticle), "_displayName", "_firstFocalPlane", "_reticle1", "_reticle1FOV", "_reticle2", "_reticle2FOV")
                    ?? Missing(typeof(ScopeMagnificationWheel), "scope", "magnificationCurve", "wheelTransform", "axis", "rotation", "grabPoints", "posNrm");
            if (m != null) return m;
            scFiber = F(t, "_isFiberOptic"); scReticles = F(t, "_reticles"); scDefReticle = F(t, "_defaultReticleIndex"); scColors = F(t, "_reticleColors");
            scDefColor = F(t, "_defaultReticleColorIndex"); scInts = F(t, "_reticleIntensities"); scDefInt = F(t, "_defaultReticleIntensityIndex");
            scZeroUnit = F(t, "_zeroUnit"); scZeroType = F(t, "_zeroType"); scZeroInc = F(t, "_zeroIncrement"); scZeroDec = F(t, "_zeroDecimalPlaces");
            var r = typeof(ScopeReticle);
            srName = F(r, "_displayName"); srFfp = F(r, "_firstFocalPlane"); srTex1 = F(r, "_reticle1"); srFov1 = F(r, "_reticle1FOV"); srTex2 = F(r, "_reticle2"); srFov2 = F(r, "_reticle2FOV");
            var w = typeof(ScopeMagnificationWheel);
            whScope = F(w, "scope"); whCurve = F(w, "magnificationCurve"); whWheel = F(w, "wheelTransform"); whAxis = F(w, "axis"); whRot = F(w, "rotation");
            whGrabs = F(w, "grabPoints"); whPos = F(w, "posNrm");
            if (whGrabs.FieldType != typeof(GrabPoint[]) || whCurve.FieldType != typeof(AnimationCurve) || scReticles.FieldType != typeof(ExternalReference<ScopeReticle>[]))
                return "the scope's zoom ring and reticles of the types TubeKit knows";
            if (typeof(Scope).GetMethod("AutoSetupFromTransforms") == null || typeof(Scope).GetMethod("GetCameraFOV") == null) return "Scope.AutoSetupFromTransforms";
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string ProbeForegrips()
        {
            var t = typeof(Grip);
            if (t.GetField("grabPoint") == null || t.GetField("allowTwoHandGrip") == null || t.GetField("type") == null) return "Grip.grabPoint";
            grReset = F(t, "resetOffsetWhenOneHanded");
            if (!Enum.IsDefined(typeof(Grip.GripType), "MainGrip")) return "Grip.GripType.MainGrip";
            return null;
        }

        // ------------------------------------------------------------------------------------------ what a spec needs
        internal static bool Has(ItemSpec spec) => (spec?.Nodes ?? new List<ItemNode>()).Any(n => n != null && (n.Laser != null || n.ReflexSight != null || n.Scope != null || n.Mount != null));

        /// <summary>the game items the spec's working parts copy (for a spawn that waits for them)</summary>
        internal static IEnumerable<string> Donors(ItemSpec spec)
        {
            foreach (var n in spec?.Nodes ?? new List<ItemNode>())
            {
                if (n == null) continue;
                if (n.Laser != null && !string.IsNullOrEmpty(n.Laser.CopyFrom)) yield return n.Laser.CopyFrom;
                if (n.ReflexSight != null && !string.IsNullOrEmpty(n.ReflexSight.CopyFrom)) yield return n.ReflexSight.CopyFrom;
                if (n.Scope != null && !string.IsNullOrEmpty(n.Scope.CopyFrom)) yield return n.Scope.CopyFrom;
            }
        }

        /// <summary>the spec's mistakes in its working parts, each a sentence (ItemBuilder.Check)</summary>
        internal static void Check(ItemSpec spec, HashSet<string> names)
        {
            int sights = 0;
            foreach (var n in spec.Nodes ?? new List<ItemNode>())
            {
                if (n == null) continue;
                int parts = (n.Laser != null ? 1 : 0) + (n.ReflexSight != null ? 1 : 0) + (n.Scope != null ? 1 : 0) + (n.Mount != null ? 1 : 0);
                if (parts > 1) throw new ItemBuilder.SpecException($"node {n.Name} has more than one of a laser, a sight, a scope, and a mount");
                if (n.ReflexSight != null || n.Scope != null)
                {
                    if (++sights > 1) throw new ItemBuilder.SpecException("the item has more than one sight");
                    if (n.Mesh == null) throw new ItemBuilder.SpecException($"node {n.Name} is a sight's lens and draws no mesh");
                }
                if (n.Laser != null)
                {
                    if (n.Laser.Range.HasValue && !(n.Laser.Range.Value > 0f)) throw new ItemBuilder.SpecException($"the laser on node {n.Name} needs a range above 0");
                }
                var r = n.ReflexSight;
                if (r != null)
                {
                    if (r.Distance.HasValue && !(r.Distance.Value > 0f)) throw new ItemBuilder.SpecException($"the sight on node {n.Name} needs a distance above 0");
                    if (r.Reticle != null && !(r.ReticleSize > 0f)) throw new ItemBuilder.SpecException($"the sight on node {n.Name} needs a reticle size above 0");
                    if (r.Colors != null && r.Colors.Count == 0) throw new ItemBuilder.SpecException($"the sight on node {n.Name} has an empty list of colors");
                    if (r.Brightness != null && (r.Brightness.Count == 0 || r.Brightness.Any(b => !(b > 0f)))) throw new ItemBuilder.SpecException($"the sight on node {n.Name} needs brightness steps above 0");
                }
                var s = n.Scope;
                if (s != null)
                {
                    if (s.MinZoom.HasValue && !(s.MinZoom.Value > 0f)) throw new ItemBuilder.SpecException($"the scope on node {n.Name} needs a lowest zoom above 0");
                    if (s.MaxZoom.HasValue && !s.MinZoom.HasValue) throw new ItemBuilder.SpecException($"the scope on node {n.Name} has a highest zoom and no lowest zoom");
                    if (s.MaxZoom.HasValue && s.MaxZoom.Value < s.MinZoom.Value) throw new ItemBuilder.SpecException($"the scope on node {n.Name} has a highest zoom below its lowest");
                    if (s.FieldOfView.HasValue && !(s.FieldOfView.Value > 0f && s.FieldOfView.Value < 90f)) throw new ItemBuilder.SpecException($"the scope on node {n.Name} needs a field of view above 0 and below 90 degrees");
                    if (s.RingTurn.HasValue && s.RingTurn.Value == 0f) throw new ItemBuilder.SpecException($"the scope on node {n.Name} needs a ring turn that is not 0");
                    if (s.Reticle != null && !(s.ReticleSize > 0f)) throw new ItemBuilder.SpecException($"the scope on node {n.Name} needs a reticle size above 0");
                    if (s.Objective != null && (!names.Contains(s.Objective) || s.Objective == n.Name))
                        throw new ItemBuilder.SpecException($"the scope on node {n.Name} names the objective {s.Objective}, which is not another node of the item");
                    if (s.Objective != null && spec.Nodes.First(x => x != null && x.Name == s.Objective).Mesh == null)
                        throw new ItemBuilder.SpecException($"the scope's objective node {s.Objective} draws no mesh");
                    if (s.Ring != null && (!names.Contains(s.Ring) || s.Ring == n.Name))
                        throw new ItemBuilder.SpecException($"the scope on node {n.Name} names the ring {s.Ring}, which is not another node of the item");
                }
                if (n.Mount != null && !(n.Mount.Length >= 0f)) throw new ItemBuilder.SpecException($"the mount on node {n.Name} needs a length of 0 or more");
                if (n.Mount != null && string.IsNullOrEmpty(n.Mount.Type)) throw new ItemBuilder.SpecException($"the mount on node {n.Name} names no mount type");
            }
        }

        /// <summary>finishes the loads of the game items the parts and the grab points copy, so they are set up before the item wakes</summary>
        internal static void WaitDonors(TubeMod mod, ItemSpec spec)
        {
            var ids = new List<string>(Donors(spec));
            foreach (var g in spec.Grab?.GrabPoints ?? new List<GrabPointSpec>()) if (!string.IsNullOrEmpty(g?.CopyFrom)) ids.Add(g.CopyFrom);
            foreach (var id in ids.Distinct())
            {
                var e = SceneAssets.Template(id);
                if (!e.Done) Safe.Run(mod.Log, "loading the game item " + id, () => SceneAssets.WaitNow(e));
            }
        }

        // ------------------------------------------------------------------------------------------ the build
        /// <summary>every working part of the spec on the live item, before it wakes. Each failure leaves out that part with one warning</summary>
        internal static void Add(TubeMod mod, ItemSpec spec, GameObject root, ItemState state, Dictionary<ItemNode, GameObject> made, TubeKitItem item)
        {
            foreach (var kv in made)
            {
                var n = kv.Key;
                var go = kv.Value;
                if (n.Laser != null) Part(mod, spec, n, "laser", ItemFeatures.Lasers, () => AddLaser(mod, spec, n, go, root, state, item));
                if (n.ReflexSight != null) Part(mod, spec, n, "sight", ItemFeatures.Sights, () => AddReflex(mod, spec, n, go, root, state));
                if (n.Scope != null) Part(mod, spec, n, "scope", ItemFeatures.Scopes, () => AddScope(mod, spec, n, go, root, state, item));
            }
        }

        static void Part(TubeMod mod, ItemSpec spec, ItemNode n, string what, Feature f, Func<string> add)
        {
            string head = $"{spec.Name}: the {what} on node {n.Name}";
            if (!f.IsAvailable)
            {
                mod.Log.WarningOnce("tk-part-off:" + f.Name + ":" + spec.Name, $"{head} is left out, because {f.Reason}.");
                return;
            }
            string why = null;
            bool ran = Safe.Run(mod.Log, head, () => { why = add(); });
            if (!ran) why = "setting it up failed (see the line before)";
            if (why != null) mod.Log.WarningOnce("tk-part:" + spec.Name + ":" + n.Name + ":" + why, $"{head} is left out: {why}.");
        }

        /// <summary>the donor's component of that type, or null with the reason</summary>
        static T Donor<T>(string itemId, string kind, out string why) where T : Component
        {
            why = null;
            var e = SceneAssets.Template(itemId);
            if (!e.Done) SceneAssets.WaitNow(e);
            if (e.Prefab == null) { why = e.Status.Reason ?? ("the game item " + itemId + " did not load"); return null; }
            var c = e.Prefab.GetComponentsInChildren<T>(true).FirstOrDefault(x => x != null);
            if (c == null) why = "the game item " + itemId + " has no " + kind + " to copy";
            return c;
        }

        // ---- the laser
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string AddLaser(TubeMod mod, ItemSpec spec, ItemNode n, GameObject node, GameObject root, ItemState state, TubeKitItem item)
        {
            var l = n.Laser;
            var donor = Donor<LaserAttachment>(l.CopyFrom, "laser", out var why);
            if (donor == null) return why;
            var grip = item.Grips.FirstOrDefault(g => g != null && !item.Rings.Contains(g));
            if (grip == null) return "the item has no grab point, and the game's laser switch reads the hand on one";
            var srcLine = (LineRenderer)laLine.GetValue(donor);
            var srcEnd = (MeshRenderer)laEnd.GetValue(donor);
            if (srcLine == null || srcEnd == null) return "the game laser " + l.CopyFrom + " has no beam or no dot";
            var srcDotMesh = srcEnd.GetComponent<MeshFilter>()?.sharedMesh;
            if (srcDotMesh == null) return "the game laser " + l.CopyFrom + "'s dot has no mesh";
            // the beam: a line with the game laser's settings, on the node's origin along its z axis, at a world scale of 1
            // (only the line and the dot are made: nothing else of the game laser comes along)
            var line = new GameObject("_LaserBeam");
            line.transform.SetParent(node.transform, false);
            line.transform.localScale = Inverse(node.transform.lossyScale);
            var lr = line.AddComponent<LineRenderer>();
            CopyLine(srcLine, lr);
            // the dot is placed in the world every physics step: under the item's root, which is not scaled
            var dot = new GameObject("_LaserDot");
            dot.transform.SetParent(root.transform, false);
            dot.transform.localScale = srcEnd.transform.localScale;
            dot.AddComponent<MeshFilter>().sharedMesh = srcDotMesh;
            var end = dot.AddComponent<MeshRenderer>();
            end.sharedMaterials = srcEnd.sharedMaterials;
            end.shadowCastingMode = srcEnd.shadowCastingMode;
            end.receiveShadows = srcEnd.receiveShadows;
            end.enabled = false;
            // a pocket's picture shows the beam and the dot as it shows the game laser's: hidden only where the game's are
            if (srcLine.GetComponentInParent<HideInProxyRenderer>(true) != null) line.AddComponent<HideInProxyRenderer>();
            if (srcEnd.GetComponentInParent<HideInProxyRenderer>(true) != null) dot.AddComponent<HideInProxyRenderer>();
            if (l.Color.HasValue) Tint(lr, end, l.Color.Value);
            // the game's laser on its own object under the node, set up before it wakes
            var holder = new GameObject("_Laser");
            holder.SetActive(false);
            holder.transform.SetParent(node.transform, false);
            var la = holder.AddComponent<LaserAttachment>();
            laGrab.SetValue(la, grip);
            laLine.SetValue(la, lr);
            laEnd.SetValue(la, end);
            laRange.SetValue(la, l.Range ?? (float)laRange.GetValue(donor));
            laMask.SetValue(la, laMask.GetValue(donor));
            laAudio.SetValue(la, laAudio.GetValue(donor));
            holder.SetActive(true);
            state.Lasers.Add(la);
            if (l.On) state.LasersOnAtStart.Add(la);
            mod.Log.Verbose($"{spec.Name}: a laser on {n.Name}, copied from {l.CopyFrom}, switched by the grab point {grip.name}");
            return null;
        }

        /// <summary>the game laser's line settings on the mod's line, drawn in its own space from its origin along z</summary>
        static void CopyLine(LineRenderer src, LineRenderer dst)
        {
            dst.sharedMaterials = src.sharedMaterials;
            dst.widthCurve = src.widthCurve;
            dst.widthMultiplier = src.widthMultiplier;
            dst.colorGradient = src.colorGradient;
            dst.numCornerVertices = src.numCornerVertices;
            dst.numCapVertices = src.numCapVertices;
            dst.alignment = src.alignment;
            dst.textureMode = src.textureMode;
            dst.shadowCastingMode = src.shadowCastingMode;
            dst.receiveShadows = src.receiveShadows;
            dst.generateLightingData = src.generateLightingData;
            dst.lightProbeUsage = src.lightProbeUsage;
            dst.reflectionProbeUsage = src.reflectionProbeUsage;
            dst.sortingLayerID = src.sortingLayerID;
            dst.sortingOrder = src.sortingOrder;
            dst.loop = false;
            dst.useWorldSpace = false;
            dst.positionCount = 2;
            dst.SetPosition(0, Vector3.zero);
            dst.SetPosition(1, new Vector3(0f, 0f, 0.1f));
            dst.enabled = false;
        }

        static Vector3 Inverse(Vector3 s) => new Vector3(Inv(s.x), Inv(s.y), Inv(s.z));
        static float Inv(float v) => Mathf.Abs(v) < 1e-6f ? 1f : 1f / v;

        static readonly string[] colorProps = { "_BaseColor", "_Color", "_TintColor", "_MainColor", "_EmissionColor" };

        /// <summary>
        /// the beam's and the dot's color: each color of their materials (copies) takes the mod's hue at the game laser's
        /// brightness, unless the mod's color goes above 1, and the line's vertex colors take it too
        /// </summary>
        static void Tint(LineRenderer line, MeshRenderer dot, Color c)
        {
            foreach (var r in new Renderer[] { line, dot })
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = SceneAssets.Track(new Material(mats[i]) { name = mats[i].name + " (TubeKit)" });
                    foreach (var p in colorProps)
                    {
                        if (!m.HasProperty(p)) continue;
                        var old = m.GetColor(p);
                        float bright = Mathf.Max(old.r, Mathf.Max(old.g, old.b));
                        float own = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        if (bright <= 0f) continue;                   // a color the game left black (no glow) stays black
                        float k = own > 1f || own <= 0f ? 1f : bright / own;
                        m.SetColor(p, new Color(c.r * k, c.g * k, c.b * k, old.a));
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            var g = line.colorGradient;
            var keys = g.colorKeys;
            for (int i = 0; i < keys.Length; i++) keys[i].color = new Color(Mathf.Min(1f, c.r), Mathf.Min(1f, c.g), Mathf.Min(1f, c.b));
            g.colorKeys = keys;
            line.colorGradient = g;
        }

        // ---- the reflex sight
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string AddReflex(TubeMod mod, ItemSpec spec, ItemNode n, GameObject node, GameObject root, ItemState state)
        {
            var r = n.ReflexSight;
            if (Gone(r.Reticle)) return "its reticle picture was destroyed, as it was made in another scene. Make the spec in the scene the item is built in";
            var donor = Donor<ReflexSight>(r.CopyFrom, "reflex or holographic sight", out var why);
            if (donor == null) return why;
            var srcLens = (MeshRenderer)rsLens.GetValue(donor);
            if (srcLens == null || srcLens.sharedMaterial == null) return "the game sight " + r.CopyFrom + " has no lens material";
            var lens = Lens(node, mod, spec.Name + "/" + n.Name, out why);
            if (lens == null) return why;
            lens.sharedMaterials = Enumerable.Repeat(srcLens.sharedMaterial, Mathf.Max(1, lens.sharedMaterials.Length)).ToArray();
            lens.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var reticles = (ExternalReference<ReflexSightReticle>[])rsReticles.GetValue(donor) ?? new ExternalReference<ReflexSightReticle>[0];
            var first = r.Reticle != null ? reticles.Select(x => x.TryGetAsset(out var a) ? a : null).FirstOrDefault(a => a != null) : null;
            if (r.Reticle != null && first == null) return "the game sight " + r.CopyFrom + " has no reticle whose loading the mod's reticle can share";
            var rs = root.AddComponent<ReflexSight>();
            rsVrb.SetValue(rs, root.GetComponent<VirtualRigidbody>());
            rsLens.SetValue(rs, lens);
            rsDist.SetValue(rs, r.Distance ?? (float)rsDist.GetValue(donor));
            rsHolo.SetValue(rs, r.Holographic ?? (bool)rsHolo.GetValue(donor));
            foreach (var f in new[] { rsZeroUnit, rsZeroInc, rsZeroDec }) f.SetValue(rs, f.GetValue(donor));
            if (r.Reticle != null)
            {
                var own = OwnReflexReticle(mod, spec.Name, first, r.Reticle, r.ReticleSize);
                rsReticles.SetValue(rs, new[] { ExternalReference<ReflexSightReticle>.Create(own.RefId.RefId) });
                rsDefReticle.SetValue(rs, 0);
                var tex = r.Reticle;
                rs.OnReticleChanged += i => Safe.Run(mod.Log, spec.Name + ": the sight's reticle", () => OwnTexture(lens, tex, MainTex, "USE_SDF", null));
            }
            else
            {
                rsReticles.SetValue(rs, reticles);
                rsDefReticle.SetValue(rs, rsDefReticle.GetValue(donor));
            }
            if (r.Colors != null)
            {
                rsColors.SetValue(rs, r.Colors.Select(c => new Color(c.r, c.g, c.b, 1f)).ToArray());
                rsDefColor.SetValue(rs, 0);
            }
            else
            {
                rsColors.SetValue(rs, ((Color[])rsColors.GetValue(donor) ?? new Color[0]).ToArray());
                rsDefColor.SetValue(rs, rsDefColor.GetValue(donor));
            }
            if (r.Brightness != null)
            {
                rsInts.SetValue(rs, r.Brightness.Select(b => new ReflexSight.IntensitySetting { Name = "", Intensity = b }).ToArray());
                rsDefInt.SetValue(rs, r.Brightness.Count / 2);
            }
            else
            {
                rsInts.SetValue(rs, ((ReflexSight.IntensitySetting[])rsInts.GetValue(donor) ?? new ReflexSight.IntensitySetting[0]).ToArray());
                rsDefInt.SetValue(rs, rsDefInt.GetValue(donor));
            }
            state.Reflex = rs;
            state.SightLens = lens;
            mod.Log.Verbose($"{spec.Name}: a {((bool)rsHolo.GetValue(rs) ? "holographic" : "reflex")} sight on {n.Name}, copied from {r.CopyFrom}{(r.Reticle != null ? ", with the mod's reticle" : "")}");
            return null;
        }

        /// <summary>a picture the spec named that Unity has destroyed since (it went with the scene it was made in)</summary>
        static bool Gone(UnityEngine.Object o) => !ReferenceEquals(o, null) && o == null;

        /// <summary>after the game set a reticle: the mod's picture in its place, drawn as a picture (not a distance field)</summary>
        static void OwnTexture(Renderer lens, Texture2D tex, int prop, string keywordOff, int? secondProp)
        {
            var m = lens != null ? lens.sharedMaterial : null;
            if (m == null || tex == null) return;
            m.SetTexture(prop, tex);
            if (secondProp.HasValue) m.SetTexture(secondProp.Value, Texture2D.blackTexture);
            if (keywordOff != null) m.DisableKeyword(keywordOff);
        }

        // ---- the lens: the node's renderer, or a child that draws its mesh at a world scale of 1
        /// <summary>
        /// The renderer the game's sight reads its lens from. The game's lens shaders measure the lens in its own space, in
        /// meters, so a scaled node draws its lens from a child of scale 1 whose mesh has the node's scale in it (a copy
        /// of the mesh, which must be readable). Null with the reason when it cannot be made.
        /// </summary>
        static MeshRenderer Lens(GameObject node, TubeMod mod, string what, out string why)
        {
            why = null;
            var mr = node.GetComponent<MeshRenderer>();
            var mf = node.GetComponent<MeshFilter>();
            if (mr == null || mf == null || mf.sharedMesh == null) { why = "its node draws no mesh"; return null; }
            var s = node.transform.lossyScale;
            if (Mathf.Abs(s.x - 1f) < 1e-4f && Mathf.Abs(s.y - 1f) < 1e-4f && Mathf.Abs(s.z - 1f) < 1e-4f) return mr;
            var src = mf.sharedMesh;
            Mesh baked;
            if (src.isReadable) baked = Scaled(src, s);
            else if (src == Primitives.Mesh(PrimitiveType.Quad)) baked = Quad(s);
            else { why = "its node is scaled and its mesh cannot be read, so the lens cannot be made at a scale of 1. Give the lens node a scale of 1, or a readable mesh"; return null; }
            SceneAssets.Track(baked);
            var child = new GameObject("_Lens");
            child.transform.SetParent(node.transform, false);
            child.transform.localScale = Inverse(s);
            child.AddComponent<MeshFilter>().sharedMesh = baked;
            var lens = child.AddComponent<MeshRenderer>();
            lens.sharedMaterials = mr.sharedMaterials;
            lens.shadowCastingMode = mr.shadowCastingMode;
            // the item is not awake yet: the node's own renderer goes at once, so it never draws beside the lens
            UnityEngine.Object.DestroyImmediate(mr);
            UnityEngine.Object.DestroyImmediate(mf);
            return lens;
        }

        static Mesh Scaled(Mesh src, Vector3 s)
        {
            var m = UnityEngine.Object.Instantiate(src);
            m.name = src.name + " (lens)";
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = Vector3.Scale(v[i], s);
            m.vertices = v;
            var inv = Inverse(s);
            var nr = m.normals;
            if (nr != null && nr.Length == v.Length)
            {
                for (int i = 0; i < nr.Length; i++) nr[i] = Vector3.Scale(nr[i], inv).normalized;
                m.normals = nr;
            }
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Unity's quad (1 by 1 in x and y, facing -z) at a scale, made in code</summary>
        static Mesh Quad(Vector3 s)
        {
            float x = 0.5f * Mathf.Abs(s.x), y = 0.5f * Mathf.Abs(s.y);
            var m = new Mesh { name = "TubeKit lens quad" };
            m.vertices = new[] { new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f), new Vector3(-x, y, 0f), new Vector3(x, y, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.triangles = new[] { 0, 3, 1, 3, 0, 2 };
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        /// <summary>the lens's width in millimeters: the smaller of its mesh's width and height</summary>
        static float DiameterMm(MeshRenderer lens)
        {
            var mf = lens.GetComponent<MeshFilter>();
            var b = mf.sharedMesh.bounds.size;
            return Mathf.Min(b.x, b.y) * 1000f;
        }

        // ---- the scope
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string AddScope(TubeMod mod, ItemSpec spec, ItemNode n, GameObject node, GameObject root, ItemState state, TubeKitItem item)
        {
            var s = n.Scope;
            if (Gone(s.Reticle)) return "its reticle picture was destroyed, as it was made in another scene. Make the spec in the scene the item is built in";
            var donor = Donor<Scope>(s.CopyFrom, "scope", out var why);
            if (donor == null) return why;
            var srcLens = donor.lensRendererOcular != null ? donor.lensRendererOcular : donor.lensRendererObjective;
            if (srcLens == null || srcLens.sharedMaterial == null) return "the game scope " + s.CopyFrom + " has no lens material";
            var ocular = Lens(node, mod, spec.Name + "/" + n.Name, out why);
            if (ocular == null) return why;
            MeshRenderer objective = null;
            if (s.Objective != null)
            {
                var on = state.Node(s.Objective);
                objective = on != null ? Lens(on.gameObject, mod, spec.Name + "/" + s.Objective, out why) : null;
                if (objective == null) return "its objective " + s.Objective + ": " + (why ?? "the node is missing");
            }
            foreach (var lens in new[] { ocular, objective })
            {
                if (lens == null) continue;
                lens.sharedMaterials = Enumerable.Repeat(srcLens.sharedMaterial, Mathf.Max(1, lens.sharedMaterials.Length)).ToArray();
                lens.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // the zoom range: the mod's, else the game scope's ring's, else its fixed zoom
            var dWheel = donor.GetComponentsInChildren<ScopeMagnificationWheel>(true).FirstOrDefault(w => w != null && (Scope)whScope.GetValue(w) == donor);
            AnimationCurve curve;
            if (s.MinZoom.HasValue) curve = AnimationCurve.Linear(0f, s.MinZoom.Value, 1f, s.MaxZoom ?? s.MinZoom.Value);
            else if (dWheel != null && whCurve.GetValue(dWheel) is AnimationCurve dc && dc.length > 0) curve = new AnimationCurve(dc.keys);
            else curve = AnimationCurve.Constant(0f, 1f, donor.baseMagnification);
            float min = curve.Evaluate(0f), max = curve.Evaluate(1f);
            var reticles = (ExternalReference<ScopeReticle>[])scReticles.GetValue(donor) ?? new ExternalReference<ScopeReticle>[0];
            var first = s.Reticle != null ? reticles.Select(x => x.TryGetAsset(out var a) ? a : null).FirstOrDefault(a => a != null) : null;
            if (s.Reticle != null && first == null) return "the game scope " + s.CopyFrom + " has no reticle whose loading the mod's reticle can share";
            var sc = root.AddComponent<Scope>();
            sc.virtualRigidbody = root.GetComponent<VirtualRigidbody>();
            sc.lensRendererOcular = ocular;
            sc.lensRendererObjective = objective;
            sc.ocularDiameter = DiameterMm(ocular);
            sc.objectiveDiameter = objective != null ? DiameterMm(objective) : sc.ocularDiameter;
            sc.baseMagnification = min;
            sc.baseFOV = s.FieldOfView ?? Scope.GetCameraFOV(donor.baseFOV, donor.baseMagnification, min);
            sc.projectionDistance = donor.projectionDistance;
            sc.eyeReliefAlignmentMargin = donor.eyeReliefAlignmentMargin;
            scFiber.SetValue(sc, false);
            foreach (var f in new[] { scZeroUnit, scZeroType, scZeroInc, scZeroDec }) f.SetValue(sc, f.GetValue(donor));
            if (s.Reticle != null)
            {
                var own = OwnScopeReticle(mod, spec.Name, first, s.Reticle, s.ReticleSize);
                scReticles.SetValue(sc, new[] { ExternalReference<ScopeReticle>.Create(own.RefId.RefId) });
                scDefReticle.SetValue(sc, 0);
                var tex = s.Reticle;
                sc.OnReticleChanged += i => Safe.Run(mod.Log, spec.Name + ": the scope's reticle", () =>
                {
                    OwnTexture(ocular, tex, Reticle1Tex, null, Reticle2Tex);
                    if (objective != null) OwnTexture(objective, tex, Reticle1Tex, null, Reticle2Tex);
                });
            }
            else
            {
                scReticles.SetValue(sc, reticles);
                scDefReticle.SetValue(sc, scDefReticle.GetValue(donor));
            }
            scColors.SetValue(sc, ((Color[])scColors.GetValue(donor) ?? new Color[0]).ToArray());
            scDefColor.SetValue(sc, scDefColor.GetValue(donor));
            scInts.SetValue(sc, ((Scope.IntensitySetting[])scInts.GetValue(donor) ?? new Scope.IntensitySetting[0]).ToArray());
            scDefInt.SetValue(sc, scDefInt.GetValue(donor));
            state.Scope = sc;
            state.SightLens = ocular;
            state.ZoomMin = min;
            state.ZoomMax = max;
            // the zoom ring: the game's wheel on the mod's ring node, held by a grab point copied from the game scope's ring
            if (s.Ring != null)
            {
                var ring = state.Node(s.Ring);
                if (dWheel == null) mod.Log.Warning($"{spec.Name}: the zoom ring {s.Ring} is left out, because the game scope {s.CopyFrom} has no zoom ring to copy. Copy a scope with one, such as Scope_VRZ_1_6x24mm.");
                else if (ring == null || item.Inter == null) mod.Log.Warning($"{spec.Name}: the zoom ring {s.Ring} is left out, because the item cannot be held.");
                else Ring(mod, spec, s, ring, dWheel, sc, curve, state, item);
            }
            else if (max > min + 1e-4f)
                mod.Log.Verbose($"{spec.Name}: the scope zooms from {min:0.##}x to {max:0.##}x by code only, as it has no ring");
            mod.Log.Verbose($"{spec.Name}: a scope on {n.Name}, copied from {s.CopyFrom}, {min:0.##}x to {max:0.##}x, eyepiece {sc.ocularDiameter:0.#} mm{(objective != null ? ", objective " + sc.objectiveDiameter.ToString("0.#") + " mm" : "")}");
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Ring(TubeMod mod, ItemSpec spec, ItemScope s, Transform ring, ScopeMagnificationWheel dWheel, Scope sc, AnimationCurve curve, ItemState state, TubeKitItem item)
        {
            var dRing = (Transform)whWheel.GetValue(dWheel);
            var dGrabs = (GrabPoint[])whGrabs.GetValue(dWheel) ?? new GrabPoint[0];
            var dGrab = dGrabs.FirstOrDefault(g => g != null);
            var holder = new GameObject("_ZoomRing");
            holder.SetActive(false);
            holder.transform.SetParent(ring, false);
            var wheel = holder.AddComponent<ScopeMagnificationWheel>();
            whScope.SetValue(wheel, sc);
            whCurve.SetValue(wheel, curve);
            whWheel.SetValue(wheel, ring);
            whAxis.SetValue(wheel, Vector3.forward);
            whRot.SetValue(wheel, s.RingTurn ?? (float)whRot.GetValue(dWheel));
            whGrabs.SetValue(wheel, new GrabPoint[0]);
            state.Wheel = wheel;
            if (dGrab != null && dRing != null)
            {
                // the hold sits on the mod's ring as it sits on the game's: turned from the game ring's axis to z, at the
                // mod's ring's radius when its mesh shows one
                var dAxis = (Vector3)whAxis.GetValue(dWheel);
                var turn = Quaternion.FromToRotation(dAxis.sqrMagnitude > 1e-8f ? dAxis.normalized : Vector3.forward, Vector3.forward);
                var pos = turn * dRing.InverseTransformPoint(dGrab.transform.position);
                var rot = turn * (Quaternion.Inverse(dRing.rotation) * dGrab.transform.rotation);
                var mf = ring.GetComponent<MeshFilter>();
                float dRadius = new Vector2(pos.x, pos.y).magnitude;
                if (mf != null && mf.sharedMesh != null && dRadius > 1e-4f)
                {
                    var ext = Vector3.Scale(mf.sharedMesh.bounds.extents, ring.lossyScale);
                    float radius = Mathf.Max(Mathf.Abs(ext.x), Mathf.Abs(ext.y));
                    if (radius > 1e-4f) { pos.x *= radius / dRadius; pos.y *= radius / dRadius; }
                }
                var ls = ring.lossyScale;
                var gs = new GrabPointSpec
                {
                    Name = "ZoomRing",
                    Node = s.Ring,
                    Position = Vector3.Scale(pos, Inverse(ls)),
                    Rotation = rot,
                    CopyFrom = s.CopyFrom,
                    CopyGrabPoint = dGrab.name,
                    NearOnly = true,
                    KeepShape = true,
                };
                int before = item.Grips.Count;
                ItemBuilder.AddGrab(mod, spec, item, gs, SceneAssets.Template(s.CopyFrom), beforeActivation: true);
                var made = item.Grips.Skip(before).Where(g => g != null).ToArray();
                item.Rings.AddRange(made);
                whGrabs.SetValue(wheel, made);
                if (made.Length == 0) mod.Log.Warning($"{spec.Name}: the zoom ring {s.Ring} has no hold, so only the mod's code turns it.");
            }
            else mod.Log.Warning($"{spec.Name}: the zoom ring {s.Ring} has no hold, because the game scope {s.CopyFrom}'s ring has none, so only the mod's code turns it.");
            holder.SetActive(true);
        }

        // ---- the foregrip
        /// <summary>
        /// a grab point of an attachment copied from a game foregrip's grip: a Grip of the same kind on the item's root (the
        /// game's guns find grips on an attachment's body), so the second hand on it aims the gun. Main grips are not copied
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Foregrip(TubeMod mod, ItemSpec spec, TubeKitItem item, GrabPoint src, GrabPoint gp, TemplateEntry e)
        {
            if (spec.Attachment == null || !ItemFeatures.Foregrips.IsAvailable || item == null || e?.Prefab == null) return;
            if (item.GetComponent<Grip>() != null) return;
            var dg = e.Prefab.GetComponentsInChildren<Grip>(true).FirstOrDefault(g => g != null && g.grabPoint == src);
            if (dg == null || dg.type == Grip.GripType.MainGrip) return;
            var grip = item.gameObject.AddComponent<Grip>();
            grip.grabPoint = gp;
            grip.allowTwoHandGrip = dg.allowTwoHandGrip;
            grip.type = dg.type;
            if (grReset != null) grReset.SetValue(grip, grReset.GetValue(dg));
            item.State.Foregrip = grip;
            mod.Log.Verbose($"{spec.Name}: the grab point {gp.name} is a foregrip ({dg.type}), as {e.Asked}'s");
        }

        // ------------------------------------------------------------------------------------------ after it wakes
        /// <summary>the lasers that start on are switched on, and the scope measures its body to keep its camera clear of it</summary>
        internal static void AfterWake(TubeMod mod, ItemState state)
        {
            if (state == null) return;
            foreach (var la in state.LasersOnAtStart) if (la != null) Safe.Run(mod.Log, "switching a laser on", () => SetOne(la, true));
            state.LasersOnAtStart.Clear();
            if (state.Scope != null) Safe.Run(mod.Log, "measuring the scope", () => Measure(state.Scope));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Measure(Component c)
        {
            var sc = c as Scope;
            if (sc != null) sc.AutoSetupFromTransforms();
        }

        // ------------------------------------------------------------------------------------------ BuiltItem's calls
        internal static bool LaserOn(ItemState s) => s != null && Safe.Run(null, "reading a laser", () => s.Lasers.Any(l => l != null && IsOn(l)), false);

        internal static bool SetLaser(ItemState s, bool on)
        {
            if (s == null || s.Lasers.Count == 0) return false;
            foreach (var l in s.Lasers) if (l != null) Safe.Run(s.Mod?.Log, "switching a laser", () => SetOne(l, on));
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool IsOn(Component c) => c is LaserAttachment la && laEnabled != null && (bool)laEnabled.GetValue(la);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SetOne(Component c, bool on)
        {
            if (!(c is LaserAttachment la) || IsOn(la) == on) return;
            ((Footlong.Serialization.ISavableState)la).RestoreState(null, new LaserAttachment.SavedState { Enabled = on });
        }

        internal static float? Zoom(ItemState s) => s?.Scope == null ? (float?)null : Safe.Run<float?>(null, "reading a scope's zoom", () => ZoomNow(s.Scope), null);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static float? ZoomNow(Component c) => c is Scope sc ? sc.Magnification : (float?)null;

        internal static bool SetZoom(ItemState s, float zoom)
        {
            if (s?.Scope == null) return false;
            return Safe.Run(s.Mod?.Log, "setting a scope's zoom", () => ZoomTo(s, zoom));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ZoomTo(ItemState s, float zoom)
        {
            var sc = (Scope)s.Scope;
            float z = Mathf.Clamp(zoom, Mathf.Min(s.ZoomMin, s.ZoomMax), Mathf.Max(s.ZoomMin, s.ZoomMax));
            if (s.Wheel is ScopeMagnificationWheel w)
            {
                // the ring's place for that zoom (the curve rises from 0 to 1), which the ring then turns to and applies
                var curve = (AnimationCurve)whCurve.GetValue(w);
                float lo = 0f, hi = 1f;
                for (int i = 0; i < 40; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (curve.Evaluate(mid) < z) lo = mid; else hi = mid;
                }
                whPos.SetValue(w, (lo + hi) * 0.5f);
            }
            sc.Magnification = z;
        }

        // ------------------------------------------------------------------------------------------ the mod's own reticles
        sealed class OwnReticle
        {
            internal ReferencableAsset Asset;
            internal string Id;
        }

        static readonly Dictionary<string, OwnReticle> reticles = new Dictionary<string, OwnReticle>(StringComparer.Ordinal);

        /// <summary>
        /// a reticle asset of the mod's own, resolvable by its content ID (not listed by type), that shares the loading of
        /// a game reticle and has the mod's size: the mod's picture replaces the game's on the lens once the game set it.
        /// Made once per picture and size, while the picture lives
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static ReflexSightReticle OwnReflexReticle(TubeMod mod, string item, ReflexSightReticle game, Texture2D tex, float size)
        {
            string key = mod.Guid + "|reflex|" + tex.GetInstanceID() + "|" + size.ToString("R");
            if (reticles.TryGetValue(key, out var have) && have.Asset is ReflexSightReticle a && a != null) { Resolve(have); return a; }
            var r = ScriptableObject.CreateInstance<ReflexSightReticle>();
            r.name = "TubeKit reticle of " + item;
            r.hideFlags = HideFlags.DontUnloadUnusedAsset;
            rrName.SetValue(r, item);
            rrFov.SetValue(r, size);
            rrSdf.SetValue(r, false);
            rrScale.SetValue(r, 1f);
            rrTex.SetValue(r, rrTex.GetValue(game));
            return (ReflexSightReticle)Register(mod, key, r, tex);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static ScopeReticle OwnScopeReticle(TubeMod mod, string item, ScopeReticle game, Texture2D tex, float size)
        {
            string key = mod.Guid + "|scope|" + tex.GetInstanceID() + "|" + size.ToString("R");
            if (reticles.TryGetValue(key, out var have) && have.Asset is ScopeReticle a && a != null) { Resolve(have); return a; }
            var r = ScriptableObject.CreateInstance<ScopeReticle>();
            r.name = "TubeKit reticle of " + item;
            r.hideFlags = HideFlags.DontUnloadUnusedAsset;
            srName.SetValue(r, item);
            srFfp.SetValue(r, false);
            srFov1.SetValue(r, size);
            srFov2.SetValue(r, size);
            srTex1.SetValue(r, srTex1.GetValue(game));
            srTex2.SetValue(r, srTex2.GetValue(game));
            return (ScopeReticle)Register(mod, key, r, tex);
        }

        static ReferencableAsset Register(TubeMod mod, string key, ReferencableAsset r, Texture2D tex)
        {
            // stale entries (a scene's pictures went) are taken out of the game's table first
            foreach (var k in reticles.Keys.ToArray())
            {
                var o = reticles[k];
                if (o.Asset != null) continue;
                Safe.Run(null, "forgetting an old reticle", () => { if (ContentTables.ByExtRef.TryGetValue(o.Id, out var x) && x == null) ContentTables.ByExtRef.Remove(o.Id); });
                reticles.Remove(k);
            }
            string id = mod.ContentId("Reticle", "R" + (uint)tex.GetInstanceID() + "_" + reticles.Count);
            r.RefId = ExternalReference.Create(id);
            SceneAssets.Track(r);
            var own = new OwnReticle { Asset = r, Id = id };
            reticles[key] = own;
            Resolve(own);
            return r;
        }

        static void Resolve(OwnReticle o) => ContentTables.AddRef(o.Asset, o.Id);
    }
}
