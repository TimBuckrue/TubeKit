// The backup copy: when a load left items out because their mod is not
// installed, the game drops them at its next save of the profile. Before that first write, TubeKit copies the profile's
// save folder, as it is then, to <data folder>\TubeKit\Backups\<date and time>\SaveData\Profile<N>\, and logs where.
// One copy for each load that left something out, taken at the first profile write after it. Never pruned.
//
// A Load from the vault page is not counted: the game never writes a vault entry again, and loading one changes no
// profile file. TubeKit's own files for the profile (stage 4) go into the same copy.
//
// Game side (v200596): VersionedJsonSaveComponent (its ISaveComponent.SaveToFile, FilePath),
// VaultListItemSpawnerPage.LoadObject, RecompPaths.PersistentDataPath.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using HarmonyLib;

namespace TubeKit.Backend
{
    internal static class SaveBackups
    {
        internal static Feature Status = new Feature("Items.SaveBackups", FeatureState.NotImplemented, TubeFeatures.NotYet);
        /// <summary>the backup folders made this session, newest last: for the tests and the log</summary>
        internal static readonly List<string> Made = new List<string>();
        static bool pending;
        static string pendingWhat;
        [ThreadStatic] static int vaultLoad;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Items.SaveBackups");
            try
            {
                var write = AccessTools.Method(typeof(VersionedJsonSaveComponent), "Footlong.Save.ISaveComponent.SaveToFile", Type.EmptyTypes);
                if (write == null) throw new MissingMethodException("VersionedJsonSaveComponent", "ISaveComponent.SaveToFile");
                h.Patch(write, prefix: new HarmonyMethod(typeof(SaveBackups), nameof(BeforeWrite)));
                var load = AccessTools.Method(typeof(VaultListItemSpawnerPage), nameof(VaultListItemSpawnerPage.LoadObject),
                                              new[] { typeof(CompoundObjectState), typeof(Footlong.Content.Currencies) });
                if (load != null)
                    h.Patch(load, prefix: new HarmonyMethod(typeof(SaveBackups), nameof(BeforeVaultLoad)),
                            finalizer: new HarmonyMethod(typeof(SaveBackups), nameof(AfterVaultLoad)));
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Items.SaveBackups is off: " + Status.Reason + ". A save written after a mod was removed is not copied first.");
            }
        }

        /// <summary>a load left these items out: the next profile write is preceded by a copy</summary>
        internal static void LeftOut(IList<string> ids)
        {
            if (vaultLoad > 0 || ids == null || ids.Count == 0) return;
            pending = true;
            pendingWhat = string.Join(", ", ids);
        }

        static void BeforeVaultLoad() => vaultLoad++;

        static Exception AfterVaultLoad(Exception __exception)
        {
            if (vaultLoad > 0) vaultLoad--;
            return __exception;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeWrite(VersionedJsonSaveComponent __instance)
        {
            if (!pending) return;
            try
            {
                string file = ((ISaveComponent)__instance).FilePath;
                string profile = ProfileFolder(file, out string rel);
                if (profile == null) return;   // a global file: wait for a profile's
                pending = false;
                string made = Copy(profile, rel);
                Made.Add(made);
                KitLog.Info($"items: a load left out {pendingWhat}, which the game drops at this save. The profile as it was is copied to {made}");
            }
            catch (Exception e)
            {
                pending = false;
                KitLog.Warning("TubeKit could not copy the save before the game wrote it: " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>the profile folder (...\SaveData\ProfileN) a save file is in, inside the game's data folder, or null</summary>
        internal static string ProfileFolder(string file, out string relative)
        {
            relative = null;
            if (string.IsNullOrEmpty(file)) return null;
            string root = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
            string full = Path.GetFullPath(file);
            string saves = Path.Combine(root, "SaveData") + Path.DirectorySeparatorChar;
            if (!full.StartsWith(saves, StringComparison.OrdinalIgnoreCase)) return null;
            string first = full.Substring(saves.Length).Split('\\', '/')[0];
            if (!Regex.IsMatch(first, @"^Profile\d+$")) return null;
            relative = Path.Combine("SaveData", first);
            return Path.Combine(root, relative);
        }

        /// <summary>
        /// copies the folder to a new TubeKit\Backups\(date and time)\(relative path), and returns that folder. TubeKit's
        /// own files for the same profile (TubeKit\Saves\(relative path), stage 4) go into the same copy at their own
        /// relative path, so the copy put back over the data folder restores both
        /// </summary>
        internal static string Copy(string folder, string relative)
        {
            string root = Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Backups");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string dest = Path.Combine(root, stamp);
            for (int n = 2; Directory.Exists(dest); n++) dest = Path.Combine(root, stamp + "-" + n);
            CopyTree(folder, Path.Combine(dest, relative));
            string companions = Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves", relative);
            if (Directory.Exists(companions)) CopyTree(companions, Path.Combine(dest, "TubeKit", "Saves", relative));
            return dest;
        }

        static void CopyTree(string folder, string to)
        {
            Directory.CreateDirectory(to);
            if (!Directory.Exists(folder)) return;
            foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, f.Substring(folder.Length).TrimStart('\\', '/'));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(f, target, false);
            }
        }
    }
}
