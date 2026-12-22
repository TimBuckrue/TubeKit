using System.Globalization;

namespace TubeKit
{
    /// <summary>
    /// How a gun takes the top round of its seated magazine, from <see cref="SelfTestArms.Feed"/>: where the slide or
    /// bolt picks the round up, and whether a closed slide takes one by itself when the gun is moved. Plain values, read
    /// on any thread.
    /// </summary>
    /// <remarks>
    /// On the game's own guns a round leaves the magazine only when the slide is racked: <see cref="TakenAtRest"/> is
    /// false, and <see cref="PickUp"/> is between 0 and 1, so a slow rack shows the round riding from the magazine into
    /// the chamber. A <see cref="PickUp"/> of 0 means the top round sits outside the slide's travel: the round jumps into
    /// the chamber as the slide closes, and a closed slide takes it as soon as a hand moves the gun.
    /// </remarks>
    public sealed class FeedReport
    {
        internal FeedReport() { }

        /// <summary>True when the gun held a seated magazine for the call.</summary>
        public bool Seated { get; internal set; }

        /// <summary>The rounds in the magazine before the call. -1 when the gun holds no magazine.</summary>
        public int RoundsBefore { get; internal set; } = -1;

        /// <summary>The rounds in the magazine after the call. -1 when the gun holds no magazine.</summary>
        public int RoundsAfter { get; internal set; } = -1;

        /// <summary>True when a round was in the chamber, or on the bolt's face, before the call.</summary>
        public bool LoadedBefore { get; internal set; }

        /// <summary>
        /// True when the closed slide or bolt took a round out of the magazine while the gun was moved as a hand moves it,
        /// with the slide never racked. False on the game's own guns.
        /// </summary>
        public bool TakenAtRest { get; internal set; }

        /// <summary>
        /// Where the slide or bolt picks up the top round as it goes forward, from 0 (closed) to 1 (all the way back).
        /// Between 0 and 1 on the game's own guns. 0 when the round sits outside the slide's travel. -1 when it is not
        /// known.
        /// </summary>
        public float PickUp { get; internal set; } = -1f;

        /// <summary>
        /// Where the round has left the magazine's lips as the slide goes forward, from 0 to 1, at or below
        /// <see cref="PickUp"/>. -1 when it is not known.
        /// </summary>
        public float Clear { get; internal set; } = -1f;

        /// <summary>True when a slow rack shows the round between the magazine and the chamber: <see cref="PickUp"/> above 0 and below 1.</summary>
        public bool FeedsInView => PickUp > 0f && PickUp < 1f;

        /// <summary>
        /// Null when the gun could be measured. Otherwise why not, in sentences: a call outside a self-test run, an object
        /// that is not a gun, no seated magazine, an empty magazine, a loaded chamber, or a slide that is not closed.
        /// </summary>
        public string Problem { get; internal set; }

        /// <summary>The numbers on one line, for a check's detail.</summary>
        public override string ToString()
        {
            var c = CultureInfo.InvariantCulture;
            string s = $"seated {Seated}, {RoundsBefore} rounds before and {RoundsAfter} after, " +
                       (TakenAtRest ? "a round taken with the slide closed" : "no round taken with the slide closed") +
                       $", picked up at {PickUp.ToString("F3", c)} of the travel, clear at {Clear.ToString("F3", c)}";
            return Problem == null ? s : s + ". " + Problem;
        }
    }
}
