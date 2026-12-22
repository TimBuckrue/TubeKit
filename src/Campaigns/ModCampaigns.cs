using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>A mod's custom Facility campaigns. Reach it as <c>mod.Campaigns</c>.</summary>
    /// <remarks>
    /// <para>
    /// A campaign is a row on the Hub's Facility panel, after the game's own campaign, which never moves or changes. Its
    /// runs follow the game's campaign rules with the creator's route, and it is listed in free play too, each stage as a
    /// level. TubeKit lists campaigns when the game's content system is up and after every time it initializes.
    /// </para>
    /// <para>
    /// A mistake leaves the campaign off the panel, with its <see cref="CampaignHandle.Status"/> and one line in the mod's
    /// log. A warning keeps it. When a game update breaks one of the game methods campaigns need, every custom campaign
    /// is off with one warning (<see cref="TubeFeatures.Campaigns"/>), and the rest of TubeKit and the game's own
    /// campaign work as before.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// var gauntlet = new CampaignDefinition { Id = "HabsGauntlet", Name = "Habs Gauntlet", BannerFile = "habs_gauntlet.png" };
    /// var breacher = new CampaignLoadout { Id = "Breacher", Name = "Breacher", Price = 1500 };
    /// breacher.Items.Add(LoadoutItem.Game("Item/Belt_Civ_Machinist"));
    /// breacher.Items.Add(LoadoutItem.Own("Hot9Mag", 2));
    /// gauntlet.Loadouts.Add(breacher);
    /// gauntlet.Loadouts.Add(CampaignLoadout.Game("FLoadout_0_Scavenger"));
    /// gauntlet.Stages.Add(new CampaignStage { Level = FacilityLevels.UpperReach, Seed = 1804289383,
    ///                                         KeycardDoor = new KeycardDoor { To = 3, Card = Keycard.L2 } });
    /// gauntlet.Stages.Add(new CampaignStage { Level = FacilityLevels.Habs, Extract = ExtractRule.None });
    /// gauntlet.Stages.Add(new CampaignStage { Level = FacilityLevels.Habs, Extract = ExtractRule.Everything });
    /// mod.Campaigns.Add(gauntlet);
    /// </code>
    /// </example>
    public sealed class ModCampaigns
    {
        readonly TubeMod mod;
        readonly List<CampaignHandle> campaigns = new List<CampaignHandle>();

        internal ModCampaigns(TubeMod mod) { this.mod = mod; }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>The campaigns added so far, in order.</summary>
        public IReadOnlyList<CampaignHandle> All
        {
            get { lock (campaigns) return campaigns.ToArray(); }
        }

        /// <summary>
        /// Adds a campaign made in code. Adding one with an ID this mod already used returns that campaign. TubeKit reads
        /// the definition here, once: change it before adding.
        /// </summary>
        /// <param name="definition">The campaign.</param>
        /// <returns>The campaign. Never null.</returns>
        public CampaignHandle Add(CampaignDefinition definition)
        {
            definition = definition ?? new CampaignDefinition();
            lock (campaigns)
                foreach (var c in campaigns)
                    if (c.Definition.Id == definition.Id) return c;
            var spec = CampaignConvert.ToSpec(definition);
            var msgs = new List<CampaignMessage>();
            CampaignRules.CheckShape(spec, msgs);
            return Register(definition, spec, mod.Paths.PluginFolder, msgs);
        }

        /// <summary>
        /// Reads a campaigns.json file (docs\CAMPAIGNS.md) and adds each campaign in it, in the file's order. Pictures are
        /// beside the file. Each mistake is one line in the mod's log. A campaign whose ID this mod already added is
        /// skipped.
        /// </summary>
        /// <param name="path">The file, relative to the mod's folder, such as "items/campaigns.json".</param>
        /// <returns>The campaigns read, those a mistake leaves out included. Empty when the file cannot be read.</returns>
        public IReadOnlyList<CampaignHandle> LoadFile(string path = CampaignFile.FileName)
        {
            var added = new List<CampaignHandle>();
            string full = Path.IsPathRooted(path ?? "") ? path : mod.Paths.InPlugin(path ?? CampaignFile.FileName);
            string folder = Path.GetDirectoryName(full) ?? mod.Paths.PluginFolder;
            string text;
            try { text = File.ReadAllText(full); }
            catch (Exception e)
            {
                mod.Log.Error($"{path}: the campaigns cannot be read ({e.GetType().Name}: {e.Message}).");
                return added;
            }
            var doc = CampaignFile.Read(text, rel => File.Exists(Path.Combine(folder, rel)));
            if (doc.Error != null)
            {
                mod.Log.Error(doc.Error + " No campaign of this file is added.");
                return added;
            }
            foreach (var spec in doc.Campaigns)
            {
                var msgs = new List<CampaignMessage>();
                foreach (var m in doc.Messages)
                    if (m.Text.StartsWith("campaign " + spec.Id + ":", StringComparison.Ordinal)
                        || m.Text.StartsWith("campaign " + spec.Id + ",", StringComparison.Ordinal))
                        msgs.Add(m);
                bool taken;
                lock (campaigns) taken = campaigns.Exists(c => c.Definition.Id == spec.Id);
                if (taken)
                {
                    mod.Log.Warning($"campaign {spec.Id}: the mod already added a campaign with this id, so the one in {path} is skipped.");
                    continue;
                }
                added.Add(Register(CampaignConvert.ToDefinition(spec), spec, folder, msgs));
            }
            foreach (var m in doc.Messages)
                if (m.Text.StartsWith(CampaignFile.FileName + ":", StringComparison.Ordinal))
                    (m.Severity == CampaignSeverity.Error ? (Action<string>)mod.Log.Error : mod.Log.Warning)(m.Text);
            return added;
        }

        CampaignHandle Register(CampaignDefinition definition, CampaignSpec spec, string folder, List<CampaignMessage> msgs)
        {
            var handle = new CampaignHandle(mod, definition, mod.ContentId("FacilityCampaign", definition.Id ?? ""));
            lock (campaigns) campaigns.Add(handle);
            CampaignSystem.Add(mod, handle, spec, folder, msgs);
            return handle;
        }
    }
}
