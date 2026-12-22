// The names the TubeKit window gives a profile's steps, and the words of the content list's refresh. The steps
// themselves are ModBuild.Begin's.
namespace TubeKit.Unity.Editor
{
    internal static class StepTools
    {
        /// <summary>A step by the name of the button that runs it: every message about a step uses this name.</summary>
        internal static string StepName(ModStep step)
        {
            switch (step)
            {
                case ModStep.Export: return "Export";
                case ModStep.Build: return "Build";
                case ModStep.Install: return "Build and Install";
                case ModStep.Package: return "Make Zip";
                default: return "Test in Game";
            }
        }
    }

    /// <summary>
    /// The refresh of the game content list: the content command (ContentList.RefreshArgs) with the prefabs read, as the
    /// window runs it. The game waits for the Hub, reads the content tables, reads the prefabs of the rounds, magazines,
    /// and guns (251 prefabs in 1.7 s on game build v200596), and quits. The self-tests' records put the Hub about
    /// 15 to 20 s after the start, so a refresh takes about half a minute. The runner stops the game at 900 s.
    /// </summary>
    internal static class ContentRefresh
    {
        internal const string Title = "Refresh Game Content List";
        internal const string Text = "The game starts on the desktop with its sound on, lists its content and its sounds, reads the prefabs of its rounds, magazines, and guns, and closes. It takes about half a minute, at most 15 minutes.";
        internal const int Usual = 30, LongAfter = 45;

        /// <summary>The window's line while it runs, with the seconds so far.</summary>
        internal static string Running(int seconds)
        {
            return seconds < LongAfter
                ? "Refreshing the content list, " + seconds + " s of about " + Usual
                : "Refreshing the content list, " + seconds + " s. It stops at 15 minutes.";
        }
    }
}
