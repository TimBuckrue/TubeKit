namespace TubeKit
{
    /// <summary>
    /// The identity of this TubeKit build: its plugin ID, its version, and the game and RETUBED builds it was made for.
    /// </summary>
    /// <remarks>
    /// A mod states the TubeKit it needs with
    /// <c>[BepInDependency(TubeKitInfo.Guid, "1.0.0")]</c>. BepInEx then refuses to load the mod when TubeKit is missing
    /// or older, and the Mods page shows why.
    /// </remarks>
    public static class TubeKitInfo
    {
        /// <summary>TubeKit's BepInEx plugin ID. Use it in <c>[BepInDependency]</c>.</summary>
        public const string Guid = "retubed.tubekit";

        /// <summary>TubeKit's display name on the Mods page and in the log.</summary>
        public const string Name = "TubeKit";

        /// <summary>This TubeKit's version, in semantic version form.</summary>
        public const string Version = "1.2.1";

        /// <summary>The game build this TubeKit was made and tested for, as RETUBED names it.</summary>
        public const string BuiltForGameBuild = "v200599";

        /// <summary>The oldest RETUBED release this TubeKit runs on: the first for its game build.</summary>
        public const string MinRetubed = "0.2.15";
    }
}
