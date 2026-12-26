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
            // the switch on TubeKit's own page on the wrist menu, for players who never open the config file
            try { SavesPage.Build(); }
            catch (Exception e) { KitLog.Warning("TubeKit's own settings page could not be made: " + e.Message); }
            string missing;
            try { missing = ItemsGame.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                TubeFeatures.Items.SetUnavailable("this game build has no " + missing + ", which TubeKit's items need");
                KitLog.Warning("TubeKit's items are off: " + TubeFeatures.Items.Reason + ". Mods' items, attachments, and item packages are not built.");
                foreach (var f in new[] { ItemFeatures.Rounds, ItemFeatures.Magazines, ItemFeatures.Firearms, ItemFeatures.Gloves, ItemFeatures.Melee, ItemFeatures.MuzzleDevices, ItemFeatures.Hands, ItemFeatures.Skins }) f.SetUnavailable(TubeFeatures.Items.Reason);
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
            BootSkins();
        }

        /// <summary>skins on the game's items: the spawn method probed. The patch waits for the first game item with a skin</summary>
        static void BootSkins()
        {
            string missing;
            try { missing = SkinApply.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                ItemFeatures.Skins.SetUnavailable("this game build has no " + missing + ", which TubeKit's skins need");
                KitLog.Warning("TubeKit's skins are off: " + ItemFeatures.Skins.Reason + ". Mods' skins are not put on the game's items, and the game's items look as they are.");
                return;
            }
            ItemFeatures.Skins.SetAvailable();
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
                ItemFeatures.Gloves.SetUnavailable(why);
                ItemFeatures.Melee.SetUnavailable(why);
                ItemFeatures.MuzzleDevices.SetUnavailable(why);
                KitLog.Warning("TubeKit's rounds, magazines, guns, gloves, melee weapons, and muzzle devices made from game items are off: " + why + ".");
                return;
            }
            try { TemplateGuards.Install(); }
            catch (Exception e) { KitLog.Warning("TubeKit's save guards for template items could not be installed: " + e.Message); }
            if (TemplateGuards.RoundSaves.IsAvailable) ItemFeatures.Rounds.SetAvailable();
            else ItemFeatures.Rounds.SetUnavailable("a save could hold a mod round's ID, because " + TemplateGuards.RoundSaves.Name + " is off: " + TemplateGuards.RoundSaves.Reason);
            ItemFeatures.Magazines.SetAvailable();
            ItemFeatures.Firearms.SetAvailable();
            BootGloves();
            BootMelee();
            BootMuzzleDevices();
            TemplateDefs.Hook();
        }

        /// <summary>melee weapons: their game members probed</summary>
        static void BootMelee()
        {
            string missing;
            try { missing = MeleeTemplates.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                ItemFeatures.Melee.SetUnavailable("this game build has no " + missing + ", which TubeKit's melee weapons need");
                KitLog.Warning("TubeKit's melee weapons are off: " + ItemFeatures.Melee.Reason + ". Mods' melee weapons are not built.");
                return;
            }
            ItemFeatures.Melee.SetAvailable();
        }

        /// <summary>muzzle devices: their game members probed</summary>
        static void BootMuzzleDevices()
        {
            string missing;
            try { missing = MuzzleDeviceTemplates.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                ItemFeatures.MuzzleDevices.SetUnavailable("this game build has no " + missing + ", which TubeKit's muzzle devices need");
                KitLog.Warning("TubeKit's muzzle devices are off: " + ItemFeatures.MuzzleDevices.Reason + ". Mods' muzzle devices are not built.");
                return;
            }
            ItemFeatures.MuzzleDevices.SetAvailable();
        }

        /// <summary>glove skins: their game members probed, then the hook that wears a mod glove again after a scene load</summary>
        static void BootGloves()
        {
            string missing;
            try { missing = GloveTemplates.Probe(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                ItemFeatures.Gloves.SetUnavailable("this game build has no " + missing + ", which TubeKit's gloves need");
                KitLog.Warning("TubeKit's gloves are off: " + ItemFeatures.Gloves.Reason + ". Mods' gloves are not built, and the game's gloves are as they are.");
                return;
            }
            ItemFeatures.Gloves.SetAvailable();
            try { GloveSaves.Boot(); }
            catch (Exception e) { GloveSaves.Off(e.GetType().Name + ": " + e.Message); }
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
