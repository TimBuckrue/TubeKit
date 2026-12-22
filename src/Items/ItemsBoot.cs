// The Items module's start, called once from Kit.Start: it probes every game member the module uses (ItemsGame.Probe),
// installs its one set of patches, and sets TubeFeatures.Items. Owner: the Items module.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal static class ItemsBoot
    {
        internal static void Boot()
        {
            // saves that name items not installed now load without them: on whether or not TubeKit's items are
            try { SaveGuards.Boot(); }
            catch (Exception e) { KitLog.Warning("TubeKit's restore guards could not be installed: " + e.Message); }
            try { SaveBackups.Boot(); }
            catch (Exception e) { KitLog.Warning("TubeKit's save backups could not be installed: " + e.Message); }
            // no chip and no upload in the game's own files names a mod item: on whether or not the vault part is
            try { HubSaves.Boot(); }
            catch (Exception e) { KitLog.Warning("TubeKit's guards of chips and uploads could not be installed: " + e.Message); }
            // mod items in the vault (the full pass, the JSON wrapper, TubeKit's own save files, the vault's lines): only
            // when TubeKit's config says so (SaveSwitch.cs)
            try { SaveSwitch.BootAtStart(); }
            catch (Exception e) { KitLog.Warning("TubeKit's saving of mod items could not be installed: " + e.Message); }
            string missing;
            try { missing = ItemsGame.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                TubeFeatures.Items.SetUnavailable("this game build has no " + missing + ", which TubeKit's items need");
                KitLog.Warning("TubeKit's items are off: " + TubeFeatures.Items.Reason + ". Mods' items, attachments, and item packages are not built.");
                foreach (var f in new[] { ItemFeatures.Rounds, ItemFeatures.Magazines, ItemFeatures.Firearms, ItemFeatures.Hands }) f.SetUnavailable(TubeFeatures.Items.Reason);
                AttachmentParts.Off(TubeFeatures.Items.Reason);
                return;
            }
            SceneAssets.Hook();
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += _ => GameMaterials.Forget();
            string patches;
            try { patches = ItemsGame.InstallPatches(); }
            catch (Exception e) { patches = e.GetType().Name + ": " + e.Message; }
            if (patches != null)
                KitLog.Warning("TubeKit's items work without near-only grab points and the pull into the palm on a distance grab: " + patches);
            TubeFeatures.Items.SetAvailable();
            try { ItemStorage.Boot(); }
            catch (Exception e) { KitLog.Warning("TubeKit's items cannot be put into the player's storage: " + e.Message); }
            HandShapes.Boot();
            AttachmentParts.Boot();
            BootTemplates();
        }

        /// <summary>
        /// the template kinds: their game members probed, the save guards installed each as its own feature, and the
        /// three kinds' features set. A round needs the guard that keeps its ID out of saves
        /// </summary>
        static void BootTemplates()
        {
            string missing;
            try { missing = TemplateCopy.Probe() ?? RoundTemplates.Probe() ?? TemplateProbe.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                string why = "this game build has no " + missing + ", which TubeKit's template items need";
                ItemFeatures.Rounds.SetUnavailable(why);
                ItemFeatures.Magazines.SetUnavailable(why);
                ItemFeatures.Firearms.SetUnavailable(why);
                KitLog.Warning("TubeKit's rounds, magazines, and guns made from game items are off: " + why + ".");
                return;
            }
            try { TemplateGuards.Install(); }
            catch (Exception e) { KitLog.Warning("TubeKit's save guards for template items could not be installed: " + e.Message); }
            if (TemplateGuards.RoundSaves.IsAvailable) ItemFeatures.Rounds.SetAvailable();
            else ItemFeatures.Rounds.SetUnavailable("a save could hold a mod round's ID, because " + TemplateGuards.RoundSaves.Name + " is off: " + TemplateGuards.RoundSaves.Reason);
            ItemFeatures.Magazines.SetAvailable();
            ItemFeatures.Firearms.SetAvailable();
            TemplateDefs.Hook();
        }
    }

    /// <summary>shared helpers of the Items module</summary>
    internal static class ItemsModule
    {
        static readonly HashSet<string> once = new HashSet<string>();

        internal static string Reason() => "TubeKit's items are off on this game build (" + TubeFeatures.Items.Reason + ")";

        /// <summary>true the first time for this key in the session</summary>
        internal static bool Once(string key)
        {
            lock (once) return once.Add(key);
        }
    }
}
