// Counters of the editor's costly work for the level checks and the spawns' drawings: how often the whole level's
// check runs, the check cache is thrown away, the navigation's collider signature is worked out and its mesh built, the
// game content list's file is looked at, the mod's items are read from the profiles, and a scene is searched for its
// TubeKit Level. Plain integers, counted always, read by the development project's cost measurement (SpawnCost.cs).
namespace TubeKit.Unity.Editor
{
    internal static class EditorCost
    {
        internal static int LevelPasses, CacheBumps, NavSignatures, NavBuilds, ContentFileChecks, OwnItemReads, FindLevels;

        internal static void Reset()
        {
            LevelPasses = CacheBumps = NavSignatures = NavBuilds = ContentFileChecks = OwnItemReads = FindLevels = 0;
        }
    }
}
