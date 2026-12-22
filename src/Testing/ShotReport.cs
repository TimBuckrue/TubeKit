using System;
using System.Collections.Generic;
using System.Globalization;

namespace TubeKit
{
    /// <summary>A firing mode for <see cref="SelfTestArms.Selector"/>.</summary>
    public enum SelfTestFireMode
    {
        /// <summary>The safety on.</summary>
        Safe = 0,

        /// <summary>One shot a pull. On a gun with no selector, its only firing mode.</summary>
        Semi = 1,

        /// <summary>A burst a pull.</summary>
        Burst = 2,

        /// <summary>Shots for as long as the trigger is held.</summary>
        Auto = 3,
    }

    /// <summary>
    /// What a gun did in <see cref="SelfTestArms.Fire"/> or <see cref="SelfTestArms.FireAutomatic"/>: the shots, their
    /// speed, the cases, the magazine, and the bolt. Plain values, read on any thread.
    /// </summary>
    /// <remarks>
    /// <see cref="Problem"/> is null when every pull was made and measured. A pull that does not fire is not a problem:
    /// compare <see cref="ShotsFired"/> and <see cref="DryPulls"/> with <see cref="ShotsAsked"/>. A gun fired until its magazine is empty fires
    /// fewer shots than the pulls asked for, and that is how a test finds the hold-open.
    /// </remarks>
    public sealed class ShotReport
    {
        internal readonly List<float> Velocities = new List<float>();
        internal readonly List<float> Peaks = new List<float>();

        internal ShotReport() { }

        /// <summary>The trigger pulls asked for. 0 for <see cref="SelfTestArms.FireAutomatic"/>, which holds one pull.</summary>
        public int ShotsAsked { get; internal set; }

        /// <summary>
        /// The shots: the pulls (or, held automatic, the firings) after which a projectile left the gun. A hammer that
        /// falls on an empty or spent chamber is not a shot, and a blank is not either.
        /// </summary>
        public int ShotsFired { get; internal set; }

        /// <summary>
        /// The pulls after which no projectile left: the gun was empty, or did not fire. For
        /// <see cref="SelfTestArms.FireAutomatic"/>, 1 when the held pull fired nothing, else 0.
        /// </summary>
        public int DryPulls { get; internal set; }

        /// <summary>The muzzle velocity of each projectile, in meters a second, in the order fired. A shotgun shell gives one per pellet.</summary>
        public IReadOnlyList<float> MuzzleVelocities => Velocities;

        /// <summary>The mean of <see cref="MuzzleVelocities"/>, in meters a second. 0 when none was measured.</summary>
        public float MeanVelocity => Backend.ArmsMath.Mean(Velocities);

        /// <summary>The spent cases the gun ejected.</summary>
        public int CasesEjected { get; internal set; }

        /// <summary>The rounds left in the gun's magazine at the end. -1 when the gun holds no magazine.</summary>
        public int RoundsLeft { get; internal set; } = -1;

        /// <summary>
        /// The bolt's or slide's travel after each shot at its farthest, from 0 (closed) to 1 (all the way back), one
        /// per shot fired. Empty when the gun has no bolt the test can read.
        /// </summary>
        public IReadOnlyList<float> BoltPeaks => Peaks;

        /// <summary>The mean of <see cref="BoltPeaks"/>, from 0 to 1. -1 when no peak was measured.</summary>
        public float BoltPeakTravel => Peaks.Count == 0 ? -1f : Backend.ArmsMath.Mean(Peaks);

        /// <summary>True when the action is held open at the end, as after the last round of a magazine that holds it.</summary>
        public bool BoltHeldOpen { get; internal set; }

        /// <summary>
        /// The rate of fire in rounds a minute, from the time between shots. Only <see cref="SelfTestArms.FireAutomatic"/>
        /// sets it, and only for two shots or more. Otherwise 0.
        /// </summary>
        public float RoundsPerMinute { get; internal set; }

        /// <summary>How far the gun moved during the call, in meters. Near 0 for a gun held by <see cref="SelfTestArms.Steady"/>.</summary>
        public float MovedMeters { get; internal set; }

        /// <summary>
        /// The farthest the gun was from where it started at any moment of the call, in meters, measured every frame and,
        /// for a gun held by <see cref="SelfTestArms.Steady"/>, every physics step. A few millimeters at most for a held
        /// gun.
        /// </summary>
        public float MaxDriftMeters { get; internal set; }

        /// <summary>
        /// Null when every pull was made and measured. Otherwise what went wrong, in sentences: a call outside a self-test
        /// run, an object that is not a gun, a hook this game build does not allow, or the time limit.
        /// </summary>
        public string Problem { get; internal set; }

        /// <summary>The numbers on one line, for a check's detail.</summary>
        public override string ToString()
        {
            var c = CultureInfo.InvariantCulture;
            string s = $"{ShotsFired} of {ShotsAsked} shots, {DryPulls} dry, {MeanVelocity.ToString("F1", c)} m/s mean of {Velocities.Count}, " +
                       $"{CasesEjected} cases, {RoundsLeft} left, bolt {BoltPeakTravel.ToString("F3", c)}, " +
                       (BoltHeldOpen ? "held open" : "closed");
            if (RoundsPerMinute > 0f) s += $", {RoundsPerMinute.ToString("F0", c)} rounds a minute";
            s += $", moved {(MovedMeters * 1000f).ToString("F0", c)} mm, drift at most {(MaxDriftMeters * 1000f).ToString("F1", c)} mm";
            return Problem == null ? s : s + ". " + Problem;
        }
    }
}
