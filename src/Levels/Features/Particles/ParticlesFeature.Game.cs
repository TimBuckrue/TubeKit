// The game's part of the level feature "particles" (ParticlesFeature.cs reads the field): after the level's nodes, while
// the view is black, each node with a particle system gets a ParticleSystem, stopped and cleared, with every field its
// JSON carries (ParticlesApply.Game.cs, written from the one list of fields), on the game's own particle shader (item
// package format 9's particle materials). Then the sub emitters are joined, every system at once. What TubeKit sets
// whatever the JSON says: collision only with the level's colliders (the Environment layer) and no messages, no shadows,
// no light probes, no trails' lighting data, a stop action of none. When the view fades in, each system with Play On
// Awake plays.
//
// LevelParticles, offered in BeforeNodes, plays or stops a node's system: the motion feature's signals call it.
//
// Materials, textures, and meshes are the level's own (LevelContext.Material, Mesh), made once for the nodes and the
// features and tracked by the level, so they go after the Hub has loaded. The ParticleSystems are components of the level's nodes and go with the scene.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal sealed partial class ParticlesFeature
    {
        /// <summary>the game's Environment layer: a level's colliders are on it, and particles collide with nothing else</summary>
        const int EnvironmentLayer = 3;

        internal override void Steps(LevelSteps s)
        {
            s.Add(LevelPhase.BeforeNodes, c =>
            {
                var player = new LevelParticles();
                c.Provide(player);
                OnSignal(c, player);
            });
            s.Add(LevelPhase.AfterNodes, Build);
            s.Add(LevelPhase.AfterFadeIn, c => c.Find<LevelParticles>()?.PlayOnAwake(c.Log));
        }

        /// <summary>
        /// The action words playParticles and stopParticles of a TubeKit On Signal: the motion feature carries out the
        /// level's listeners and hands them here with the listener's node. Asked in BeforeNodes, as the motion feature
        /// (Order 150) provides its service there. The systems are made in AfterNodes, before any signal arrives
        /// </summary>
        static void OnSignal(LevelContext c, LevelParticles player)
        {
            var motion = c.Find<LevelMotion>();
            if (motion == null) return;
            Action<GameObject, int, string, bool> act = (go, node, signal, on) =>
            {
                if (!player.Play(node, on))
                    c.Log.Warning($"the signal {signal} {(on ? "plays" : "stops")} the particle system of {(go != null ? go.name : "node " + node)}, but it has none.");
            };
            motion.AddAction(DoPlayParticles, (go, node, signal) => act(go, node, signal, true));
            motion.AddAction(DoStopParticles, (go, node, signal) => act(go, node, signal, false));
        }

        static void Build(LevelContext c)
        {
            var level = c.Package;
            if (level == null) return;
            var player = c.Find<LevelParticles>();
            var b = new ParticlesBuild(c);
            var made = new Dictionary<int, ParticleSystem>();
            int count = 0;
            for (int i = 0; i < level.Nodes.Count; i++)
            {
                var part = level.Nodes[i].Parts.Get<ParticlesPart>();
                var go = part != null ? c.Node(i) : null;
                if (go == null) continue;
                try
                {
                    var ps = Make(go, part, b);
                    if (ps == null) continue;
                    made[i] = ps;
                    // the file's Play On Awake, true for a system that does not say: the built system's own may not keep it
                    var pa = part.Json.Get("main")?.Get("playOnAwake");
                    if (player != null && (pa == null || pa.IsNull || pa.Bool)) player.Awake.Add(ps);
                    count++;
                }
                catch (Exception e)
                {
                    c.Log.Warning($"the particle system of {go.name} could not be built ({e.GetType().Name}: {e.Message}), so it is left out.");
                    var ps = go.GetComponent<ParticleSystem>();
                    if (ps != null) UnityEngine.Object.Destroy(ps);
                }
            }
            // sub emitters, once every system stands
            foreach (var kv in made)
            {
                var list = level.Nodes[kv.Key].Parts.Get<ParticlesPart>().Json.Get("subEmitters");
                if (list == null || list.IsNull) continue;
                var subs = kv.Value.subEmitters;
                foreach (var e in list.Items)
                {
                    int node = (int)e.Get("node").Number;
                    if (!made.TryGetValue(node, out var sub)) continue;
                    var props = ParticleSystemSubEmitterProperties.InheritNothing;
                    var inherit = e.Get("inherit");
                    if (inherit != null && !inherit.IsNull)
                        foreach (var x in inherit.Items) props |= (ParticleSystemSubEmitterProperties)Enum.Parse(typeof(ParticleSystemSubEmitterProperties), "Inherit" + x.String);
                    var type = (ParticleSystemSubEmitterType)Enum.Parse(typeof(ParticleSystemSubEmitterType), e.Get("type").String);
                    var pv = e.Get("probability");
                    subs.AddSubEmitter(sub, type, props, pv != null && !pv.IsNull ? (float)pv.Number : 1f);
                    if (player != null) player.SubEmitters.Add(sub);
                }
            }
            if (player != null) player.Systems = made;
            if (count > 0) c.Log.Verbose($"{count} particle system(s) built");
        }

        static ParticleSystem Make(GameObject go, ParticlesPart part, ParticlesBuild b)
        {
            var ps = go.AddComponent<ParticleSystem>();
            if (ps == null) return null;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            ParticlesApply.Fields(ps, r, part.Json, b);
            // what a level's particle system always is, whatever its JSON says
            var main = ps.main;
            main.stopAction = ParticleSystemStopAction.None;
            var col = ps.collision;
            if (col.enabled)
            {
                col.type = ParticleSystemCollisionType.World;
                col.mode = ParticleSystemCollisionMode.Collision3D;
                col.collidesWith = 1 << EnvironmentLayer;
                col.enableDynamicColliders = false;
                col.sendCollisionMessages = false;
            }
            var tex = ps.textureSheetAnimation;
            if (tex.enabled) tex.mode = ParticleSystemAnimationMode.Grid;
            var trails = ps.trails;
            if (trails.enabled) trails.generateLightingData = false;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return ps;
        }
    }

    /// <summary>
    /// The particle systems of a level, by node: plays and stops them. Offered with LevelContext.Provide in BeforeNodes, its
    /// systems set in AfterNodes. The motion feature's signals call Play.
    /// </summary>
    internal sealed class LevelParticles
    {
        internal Dictionary<int, ParticleSystem> Systems = new Dictionary<int, ParticleSystem>();
        /// <summary>the systems another system starts as its sub emitters: their parent plays them, never Play On Awake</summary>
        internal readonly HashSet<ParticleSystem> SubEmitters = new HashSet<ParticleSystem>();
        /// <summary>the systems the level's file has Play On Awake on</summary>
        internal readonly HashSet<ParticleSystem> Awake = new HashSet<ParticleSystem>();

        /// <summary>plays (with its children) or stops emitting the particle system of the node. False when the node has none</summary>
        internal bool Play(int node, bool on)
        {
            if (!Systems.TryGetValue(node, out var ps) || ps == null) return false;
            if (on) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            return true;
        }

        /// <summary>
        /// plays each system with Play On Awake, as Unity does when a scene starts. A sub emitter is left to its parent,
        /// which plays it with its children. One log line names a system that still does not play
        /// </summary>
        internal void PlayOnAwake(LevelLog log)
        {
            foreach (var ps in Systems.Values)
            {
                // a system that is another's sub emitter is left to it. A system that has sub emitters plays as any other
                if (ps == null || !Awake.Contains(ps) || SubEmitters.Contains(ps) || ps.isPlaying) continue;
                ps.Play(true);
                if (!ps.isPlaying) log?.Warning($"the particle system of {ps.name} did not start playing.");
            }
        }
    }

    /// <summary>
    /// the materials and meshes of a level's particle systems: the level's own, by their IDs (LevelContext.Material and
    /// Mesh), made once for the nodes and the features and tracked by the level. A texture a node and a particle system
    /// both use is imported once
    /// </summary>
    internal sealed class ParticlesBuild
    {
        readonly LevelContext c;
        readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);

        internal ParticlesBuild(LevelContext c) { this.c = c; }

        internal Material Material(JValue v)
        {
            string id = v.String;
            var mat = c.Material(id);
            if (mat == null && told.Add(id)) c.Log.Warning($"the particle material {id} could not be made, so its particles draw with none.");
            return mat;
        }

        /// <summary>a mesh of items.json, readable, as a shape's mesh must be</summary>
        internal Mesh Mesh(JValue v) => c.Mesh((int)v.Number, true);
    }

    /// <summary>the values of levels.json made into Unity's types, for ParticlesApply.Game.cs</summary>
    internal static partial class ParticlesApply
    {
        static bool Bool(JValue v) => v.Bool;
        static float Num(JValue v) => (float)v.Number;
        static int Int(JValue v) => (int)v.Number;
        static T E<T>(JValue v) where T : struct => (T)Enum.Parse(typeof(T), v.String);
        static Vector2 V2(JValue v) => new Vector2((float)v.Items[0].Number, (float)v.Items[1].Number);
        static Vector3 V3(JValue v) => new Vector3((float)v.Items[0].Number, (float)v.Items[1].Number, (float)v.Items[2].Number);
        static Color C4(JValue v) => new Color((float)v.Items[0].Number, (float)v.Items[1].Number, (float)v.Items[2].Number, (float)v.Items[3].Number);

        internal static ParticleSystem.MinMaxCurve Curve(JValue v)
        {
            JValue x;
            if ((x = v.Get("c")) != null && !x.IsNull) return new ParticleSystem.MinMaxCurve((float)x.Number);
            if ((x = v.Get("c2")) != null && !x.IsNull) return new ParticleSystem.MinMaxCurve((float)x.Items[0].Number, (float)x.Items[1].Number);
            var mv = v.Get("x");
            float mult = mv != null && !mv.IsNull ? (float)mv.Number : 1f;
            if ((x = v.Get("k")) != null && !x.IsNull) return new ParticleSystem.MinMaxCurve(mult, Keys(x));
            x = v.Get("k2");
            return new ParticleSystem.MinMaxCurve(mult, Keys(x.Items[0]), Keys(x.Items[1]));
        }

        static AnimationCurve Keys(JValue list)
        {
            var keys = new Keyframe[list.Items.Count];
            for (int k = 0; k < keys.Length; k++)
            {
                var a = list.Items[k].Items;
                keys[k] = new Keyframe((float)a[0].Number, (float)a[1].Number, (float)a[2].Number, (float)a[3].Number, (float)a[4].Number, (float)a[5].Number)
                {
                    weightedMode = (WeightedMode)(int)a[6].Number,
                };
            }
            return new AnimationCurve(keys);
        }

        internal static ParticleSystem.MinMaxGradient Gradient(JValue v)
        {
            JValue x;
            if ((x = v.Get("color")) != null && !x.IsNull) return new ParticleSystem.MinMaxGradient(C4(x));
            if ((x = v.Get("color2")) != null && !x.IsNull) return new ParticleSystem.MinMaxGradient(C4(x.Items[0]), C4(x.Items[1]));
            if ((x = v.Get("gradient")) != null && !x.IsNull) return new ParticleSystem.MinMaxGradient(G(x));
            if ((x = v.Get("gradient2")) != null && !x.IsNull) return new ParticleSystem.MinMaxGradient(G(x.Items[0]), G(x.Items[1]));
            x = v.Get("random");
            return new ParticleSystem.MinMaxGradient(G(x)) { mode = ParticleSystemGradientMode.RandomColor };
        }

        static Gradient G(JValue v)
        {
            var g = new Gradient();
            var mv = v.Get("mode");
            g.mode = mv == null || mv.IsNull ? GradientMode.Blend : (GradientMode)Enum.Parse(typeof(GradientMode), mv.String);
            var cs = v.Get("colors").Items;
            var al = v.Get("alphas").Items;
            var ck = new GradientColorKey[cs.Count];
            for (int k = 0; k < ck.Length; k++)
            {
                var a = cs[k].Items;
                ck[k] = new GradientColorKey(new Color((float)a[1].Number, (float)a[2].Number, (float)a[3].Number), (float)a[0].Number);
            }
            var ak = new GradientAlphaKey[al.Count];
            for (int k = 0; k < ak.Length; k++) ak[k] = new GradientAlphaKey((float)al[k].Items[1].Number, (float)al[k].Items[0].Number);
            g.SetKeys(ck, ak);
            return g;
        }

        static ParticleSystem.Burst[] Bursts(JValue v)
        {
            var list = new ParticleSystem.Burst[v.Items.Count];
            for (int k = 0; k < list.Length; k++)
            {
                var e = v.Items[k];
                var cy = e.Get("cycles");
                var iv = e.Get("interval");
                var pr = e.Get("probability");
                list[k] = new ParticleSystem.Burst((float)e.Get("time").Number, Curve(e.Get("count")), cy != null && !cy.IsNull ? (int)cy.Number : 1,
                                                   iv != null && !iv.IsNull ? (float)iv.Number : 0.01f)
                {
                    probability = pr != null && !pr.IsNull ? (float)pr.Number : 1f,
                };
            }
            return list;
        }

        static List<ParticleSystemVertexStream> Streams(JValue v)
        {
            var list = new List<ParticleSystemVertexStream>();
            foreach (var s in v.Items) list.Add((ParticleSystemVertexStream)Enum.Parse(typeof(ParticleSystemVertexStream), s.String));
            return list;
        }
    }
}
