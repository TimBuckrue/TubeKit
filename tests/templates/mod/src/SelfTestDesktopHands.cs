// A desktop run's hands, made ready as a headset's are before the player's restore. In a run on the desktop the
// hands' VelocityEstimator has not had its OnEnable when Player.Start restores what the hands held, so the game's own
// Interactable.Grabbed throws a NullReferenceException in GetVelocityEstimate on the first hand, and Player.RestoreState
// stops there: the second hand and the status effects are never restored. The game does this without TubeKit and
// without mods too (RETUBED's own boot self-test of saves shows it). This prefix on Player.RestoreHolding gives the
// estimators the sample arrays their OnEnable would have made, and nothing else, so a run on the desktop restores the
// player as a headset does. It is installed only for the suites named below. This file is left out of a release build.
using System;
using System.Reflection;
using Footlong;
using Footlong.Serialization;
using HarmonyLib;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class DesktopHands
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        internal static int Prepared;
        static FieldInfo vel, ang;
        static bool installed;

        /// <summary>installs the prefix when the game was started for one of these suites (-tubekit-selftest guid:suite)</summary>
        internal static void InstallFor(string guid, params string[] suites)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tubekit-selftest");
            if (i < 0 || i + 1 >= args.Length || Array.IndexOf(suites, args[i + 1].Substring(args[i + 1].IndexOf(':') + 1)) < 0 ||
                !args[i + 1].StartsWith(guid + ":", StringComparison.Ordinal)) return;
            Install(guid);
        }

        internal static void Install(string owner)
        {
            if (installed) return;
            vel = typeof(VelocityEstimator).GetField("velocitySamples", F);
            ang = typeof(VelocityEstimator).GetField("angularVelocitySamples", F);
            var m = AccessTools.Method(typeof(Player), nameof(Player.RestoreHolding), new[] { typeof(Footlong.Input.XRHand), typeof(SavedPlayerState.SavedHoldingInHand) });
            if (vel == null || ang == null || m == null)
            {
                Debug.LogWarning("[DesktopHands] the game's hands are not as this test knows them: not installed");
                return;
            }
            new Harmony(owner + ".desktophands").Patch(m, prefix: new HarmonyMethod(typeof(DesktopHands), nameof(Before)));
            installed = true;
            Debug.Log("[DesktopHands] a desktop run's hands are made ready before the player's restore");
        }

        static void Before(Player __instance)
        {
            try
            {
                Ready(__instance.LeftInteractionHand);
                Ready(__instance.RightInteractionHand);
            }
            catch (Exception e) { Debug.LogWarning("[DesktopHands] " + e.Message); }
        }

        static void Ready(InteractionHand hand)
        {
            var ve = hand != null ? hand.velocityEstimator : null;
            if (ve == null || vel.GetValue(ve) != null) return;
            vel.SetValue(ve, new Vector3[System.Math.Max(1, ve.velocityAverageFrames)]);
            ang.SetValue(ve, new Vector3[System.Math.Max(1, ve.angularVelocityAverageFrames)]);
            Prepared++;
        }
    }
}
