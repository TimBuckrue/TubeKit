// Which kind of place the player is in now: the Hub, a Facility run, or a sandbox level (every other level, a challenge
// range's and a mod's among them). The settings rows' AllowedIn and the wrist buttons' ShowIn read it. The self-test can
// set the place for a stage (SelfTestRun.SetPlaceForTest), so a suite checks a Facility run's rules without one.
//
// Game members used (v200596): Singleton<Facility>.I and Facility.Run.
using System;
using System.Runtime.CompilerServices;

namespace TubeKit.Backend
{
    internal static class Places
    {
        /// <summary>set by the self-test only: the place to report instead of the real one (null: the real one)</summary>
        internal static int? Override;

        /// <summary>Hub, Sandbox, or Facility (WristMenuRules' values)</summary>
        internal static int Now()
        {
            if (Override.HasValue) return Override.Value;
            bool hub = Lifecycle.Current != null && Lifecycle.Current.IsHub;
            return WristMenuRules.PlaceOf(hub, !hub && InFacilityRun());
        }

        /// <summary>a Facility run is on and its level is up</summary>
        internal static bool InFacilityRun()
        {
            try { return FacilityRunning(); }
            catch (Exception) { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool FacilityRunning() => Footlong.Singleton<Footlong.Facility>.I != null && Footlong.Facility.Run != null;
    }
}
