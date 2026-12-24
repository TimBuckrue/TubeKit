// The game's part of the level feature "motion" (MotionFeature.cs reads the fields). Its steps:
//   BeforeNodes  the level's LevelMotion is offered to the other features (Provide), for every level
//   AfterNodes   the player binds to the built nodes: moving parts with colliders get their kinematic bodies, every
//                part takes its pose at the clip's start, the moving parts leave the enemies' navigation (it builds at
//                200, after this), their sweep widens the bullets' box, and hidden nodes are switched off
//                and the level's own sounds are opened in the game's sound system (read from BeforeNodes on)
//   AfterFadeIn  the clock starts: motions that start when the level loads begin to play, and sounds that play on load
//   Leaving      the clock stops
// The player itself is MotionPlayer.Game.cs, the game members it names are in MotionGame.Game.cs.
namespace TubeKit.Backend
{
    internal sealed partial class MotionFeature
    {
        internal override string Probe() => MotionGame.Probe();

        /// <summary>the files of a level's sounds may take a while to read</summary>
        internal override float StepSeconds => LevelMotion.SoundReadSeconds + 15f;

        static System.Collections.IEnumerator BindAll(LevelContext c)
        {
            var m = c.Find<LevelMotion>();
            if (m == null) yield break;
            m.Bind();
            yield return m.BindSounds();
        }

        internal override void Steps(LevelSteps s)
        {
            s.Add(LevelPhase.BeforeNodes, c =>
            {
                var m = new LevelMotion(c);
                c.Provide(m);
                m.StartSounds();
            });
            s.Add(LevelPhase.AfterNodes, BindAll);
            s.Add(LevelPhase.AfterFadeIn, c => c.Find<LevelMotion>()?.Begin());
            s.Add(LevelPhase.Leaving, c => c.Find<LevelMotion>()?.End());
        }
    }
}
