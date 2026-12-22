using System.Globalization;

namespace TubeKit
{
    /// <summary>
    /// What came out of a gun and what it holds after <see cref="SelfTestArms.Cycle"/> or <see cref="SelfTestArms.Unload"/>.
    /// Plain values, read on any thread.
    /// </summary>
    public sealed class ActionReport
    {
        internal ActionReport() { }

        /// <summary>The spent cases that left the gun during the call.</summary>
        public int CasesOut { get; internal set; }

        /// <summary>The live rounds that left the gun during the call, such as a round a bolt drew out unfired.</summary>
        public int LiveRoundsOut { get; internal set; }

        /// <summary>
        /// True when the chamber the hammer strikes next holds a live round at the end: barrel 0's chamber, or a
        /// revolver's chamber in line with its barrel.
        /// </summary>
        public bool Chambered { get; internal set; }

        /// <summary>True when the action is open at the end.</summary>
        public bool Open { get; internal set; }

        /// <summary>The live rounds the gun holds at the end, as <see cref="SelfTestArms.LiveRounds"/> counts them. -1 when not known.</summary>
        public int LiveRoundsLeft { get; internal set; } = -1;

        /// <summary>Null when the call did what it was asked. Otherwise what went wrong, in sentences.</summary>
        public string Problem { get; internal set; }

        /// <summary>The numbers on one line, for a check's detail.</summary>
        public override string ToString()
        {
            string s = string.Format(CultureInfo.InvariantCulture, "{0} cases out, {1} live rounds out, {2}, {3} live rounds left, {4}",
                                     CasesOut, LiveRoundsOut, Chambered ? "a round chambered" : "the chamber empty", LiveRoundsLeft, Open ? "open" : "closed");
            return Problem == null ? s : s + ". " + Problem;
        }
    }
}
