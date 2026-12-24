// Every game member the level feature "motion" uses, each in a method of its own, never inlined, so a game build that
// lacks one turns the feature off with one log line (MotionFeature.Probe) and never fails a level.
//
// Game side (v200599):
// - Footlong.Ballistics.IGetHit: a bullet calls OnHit on every IGetHit of the hit collider's own GameObject. When that
//   GameObject has none, the game draws its default impact effect (a hole and sparks) at the hit point in the world,
//   where it stays while the part moves on. So every collider GameObject of a moving part gets TubeKit's own MotionHit,
//   and its surface (Footlong.SurfaceMaterial) keeps its impact sound with its effect (disableProjectileImpactVFX) off.
// - Footlong.MovingPlatform (allowTeleport): the teleport arc lands relative to a body that carries it, as on the game's
//   own moving platforms.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Ballistics;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class MotionGame
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            if (typeof(IGetHit) == null || typeof(HitSummary) == null) return "the game has no bullet hit callback";
            if (typeof(SurfaceMaterial).GetField("disableProjectileImpactVFX") == null) return "the game's surfaces have no switch for their impact effect";
            return null;
        }

        // What one action or watch needs, each probed on its own: a missing one turns off that part alone, with one
        // warning, and the doors, lifts, and signals of the level work on (LevelMotion asks these once per level).

        /// <summary>null when the game marks moving platforms as TubeKit does, else what is missing (the teleport arc then does not land on a moving part)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string ProbePlatform() => typeof(MovingPlatform).GetField("allowTeleport") == null ? "Footlong.MovingPlatform.allowTeleport" : null;

        /// <summary>null when the player can be moved as the level's start moves them (Player.Teleport with a place, a facing, and keepVelocity), else what is missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string ProbeTeleport() =>
            typeof(Player).GetMethod("Teleport", new[] { typeof(Vector3), typeof(Vector3), typeof(bool) }) == null ? "Footlong.Player.Teleport(position, forward, keepVelocity)" : null;

        /// <summary>null when the hands' poke points are there, else what is missing (A hand touches it then never sends)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string ProbePokes() => typeof(UiInteractorsManager).GetField("UIObjectsNear_Left") == null || typeof(UiInteractorsManager).GetField("UIObjectsNear_Right") == null
            ? "UiInteractorsManager.UIObjectsNear_Left and _Right" : null;

        /// <summary>moves the player to a place, facing the way given (its height left out)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Teleport(Vector3 at, Vector3 forward)
        {
            var p = Singleton<Player>.I;
            if (p == null) return false;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            p.Teleport(at, forward.normalized, false);
            return true;
        }

        /// <summary>
        /// the poke points of the player's hands, where the game's own buttons feel a press. Read whether their objects are
        /// switched on or not, as the game's buttons read them: they follow the hands either way
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Pokes(List<Vector3> into)
        {
            var p = Singleton<Player>.I;
            var ui = p != null ? p.UiInteractorsManager : null;
            if (ui == null) return;
            foreach (var side in new[] { ui.UIObjectsNear_Left, ui.UIObjectsNear_Right })
                if (side != null && side.Length > 0 && side[0] != null) into.Add(side[0].transform.position);
        }

        /// <summary>
        /// puts TubeKit's hit receiver on a collider GameObject (a moving part's, so the game draws no default hole in the
        /// air, or a part with a shot trigger's). effectsOff: its surface's impact effect off, its impact sound on (a
        /// moving part)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Shootable(GameObject go, LevelMotion owner, int node, bool effectsOff)
        {
            var hit = go.GetComponent<MotionHit>();
            if (hit == null) hit = go.AddComponent<MotionHit>();
            hit.Owner = owner;
            hit.Node = node;
            if (!effectsOff) return;
            foreach (var s in go.GetComponents<SurfaceMaterial>())
                if (s != null) s.disableProjectileImpactVFX = true;
        }

        /// <summary>marks a moving body as the game marks its moving platforms: the teleport arc lands on it</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Platform(GameObject go)
        {
            var m = go.GetComponent<MovingPlatform>();
            if (m == null) m = go.AddComponent<MovingPlatform>();
            m.allowTeleport = true;
        }
    }

    /// <summary>
    /// TubeKit's bullet receiver on each collider GameObject of a moving part: the game calls it once per hit, on the hit
    /// collider's own GameObject. It tells the level's motion player, which counts the hit (and, with signals, sends what
    /// "It is shot" says)
    /// </summary>
    internal sealed class MotionHit : MonoBehaviour, IGetHit
    {
        internal LevelMotion Owner;
        internal int Node = -1;

        void IGetHit.OnHit(in HitSummary hit)
        {
            if (Owner == null) return;
            Vector3 point = transform.position, normal = Vector3.zero, velocity = Vector3.zero;
            float energy = 0f, mass = 0f;
            try
            {
                point = hit.AveragePoint;
                normal = hit.AverageNormal;
                velocity = hit.AverageVelocity;
                energy = hit.TotalEnergy;
                mass = hit.TotalMass;
            }
            catch (Exception) { }
            Owner.Hit(this, new LevelHit(point, normal, velocity, energy, mass));
        }

        void IGetHit.OnExit(in HitSummary hit) { }
    }
}
