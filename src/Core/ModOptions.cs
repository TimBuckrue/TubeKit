namespace TubeKit
{
    /// <summary>Choices a mod makes once, when it registers with <see cref="TubeMod.Register"/>. All are optional.</summary>
    public sealed class ModOptions
    {
        /// <summary>
        /// The content module name in the IDs of everything the mod adds to the game, as in
        /// <c>extref://&lt;module&gt;/Item/&lt;id&gt;</c>. It must hold a dot. Null means the plugin GUID in lower case
        /// (with ".mod" added when it has no dot). Never change it after a release: vault saves refer to levels by these
        /// IDs.
        /// </summary>
        public string ContentModule { get; set; }

        /// <summary>
        /// The name of the mod's cache and data folders (<see cref="ModPaths.FolderName"/>). Null means the DLL's name
        /// without ".dll".
        /// </summary>
        public string FolderName { get; set; }

        /// <summary>Writes <see cref="ModLog.Verbose"/> lines at the Info level from the start.</summary>
        public bool Verbose { get; set; }
    }
}
