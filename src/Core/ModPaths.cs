using System.IO;

namespace TubeKit
{
    /// <summary>
    /// A mod's folders. None is created until the mod asks with <see cref="EnsureCacheFolder"/> or
    /// <see cref="EnsureDataFolder"/>.
    /// </summary>
    /// <remarks>
    /// The Mods page replaces the plugin's folder on an update, deletes it on uninstall, and moves it when the mod is
    /// turned off. Keep nothing there that the mod writes. Use <see cref="CacheFolder"/> for what the mod can make again,
    /// and <see cref="DataFolder"/> for files a player edits.
    /// </remarks>
    public sealed class ModPaths
    {
        internal ModPaths(string pluginFolder, string configFile, string folderName)
        {
            PluginFolder = pluginFolder;
            ConfigFile = configFile;
            FolderName = folderName;
            CacheFolder = Path.Combine(BepInEx.Paths.CachePath, folderName);
            DataFolder = Path.Combine(BepInEx.Paths.ConfigPath, folderName);
        }

        /// <summary>The folder of the mod's DLL. Files shipped in the mod's zip are here.</summary>
        public string PluginFolder { get; }

        /// <summary>The mod's BepInEx config file, <c>BepInEx\config\&lt;GUID&gt;.cfg</c>.</summary>
        public string ConfigFile { get; }

        /// <summary>The name of the mod's own folders below, by default the DLL's name without ".dll".</summary>
        public string FolderName { get; }

        /// <summary>
        /// <c>BepInEx\cache\&lt;FolderName&gt;</c>: data the mod can make again, such as converted content and drawn
        /// icons. It survives updates and removal of the mod.
        /// </summary>
        public string CacheFolder { get; }

        /// <summary><c>BepInEx\config\&lt;FolderName&gt;</c>: files a player may edit. It survives updates.</summary>
        public string DataFolder { get; }

        /// <summary>The full path of a file shipped beside the DLL.</summary>
        /// <param name="relative">A path relative to <see cref="PluginFolder"/>, such as "tools\convert.py".</param>
        /// <returns>The full path. The file does not have to exist.</returns>
        public string InPlugin(string relative) => Path.Combine(PluginFolder, relative ?? "");

        /// <summary>Creates <see cref="CacheFolder"/> when missing and returns it.</summary>
        /// <returns>The cache folder's full path.</returns>
        public string EnsureCacheFolder()
        {
            Directory.CreateDirectory(CacheFolder);
            return CacheFolder;
        }

        /// <summary>Creates <see cref="DataFolder"/> when missing and returns it.</summary>
        /// <returns>The data folder's full path.</returns>
        public string EnsureDataFolder()
        {
            Directory.CreateDirectory(DataFolder);
            return DataFolder;
        }
    }
}
