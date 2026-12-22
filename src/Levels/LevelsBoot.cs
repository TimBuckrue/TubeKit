// The Levels module's start, called once from Kit.Start: it probes the scene transition, the sandbox panel, and the
// content tables, patches them once for every mod, and sets TubeFeatures.Levels.
namespace TubeKit.Backend
{
    internal static class LevelsBoot
    {
        internal static void Boot() => LevelSystem.Boot();
    }
}
