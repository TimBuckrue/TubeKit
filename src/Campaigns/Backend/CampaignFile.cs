// Reads campaigns.json, format 1 (docs\CAMPAIGNS.md). Unity-free and game-free: the offline test (tests\campaigns\)
// compiles it on .NET, and the Python reference checker (python\tubekit_py\campaignpkg.py) follows the same rules and
// writes the same messages on the same vectors (tests\campaigns\vectors\). Keep the two in step: a rule changed here is
// changed there.
//
// A mistake in the top level fails the whole file. A mistake in a campaign leaves that campaign out. A mistake in a
// loadout leaves that loadout out, and a campaign with no loadout left is left out. Every message names the campaign,
// and the stage or the loadout, as "campaign HabsGauntlet, stage 2: ...". The route rules are CampaignRules', so a
// campaign made in code gets the same checks.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    internal enum CampaignSeverity { Error, Warning, Info }

    internal sealed class CampaignMessage
    {
        internal CampaignSeverity Severity;
        internal string Text;

        internal CampaignMessage(CampaignSeverity s, string text) { Severity = s; Text = text; }

        internal string Word => Severity == CampaignSeverity.Error ? "error" : Severity == CampaignSeverity.Warning ? "warning" : "info";

        public override string ToString() => Word + ": " + Text;
    }

    internal sealed class LoadoutItemSpec
    {
        /// <summary>a game item, loot table, or loot group by its content path or full content ID, or own:&lt;id&gt;</summary>
        internal string Item;
        internal int Count = 1;
    }

    internal sealed class LoadoutSpec
    {
        internal string Id;
        /// <summary>a game loadout by asset name, or null for the campaign's own</summary>
        internal string Game;
        internal string Name, Description, Picture;
        /// <summary>the price in Money, as the game's loadouts cost. Null: the game loadout's own price, or free for an own loadout</summary>
        internal int? Price;
        internal List<LoadoutItemSpec> Items = new List<LoadoutItemSpec>();
        internal bool Randomized;
        /// <summary>the loadout's key in messages and content IDs: its id, or the game loadout's name</summary>
        internal string Key => Game ?? Id;
    }

    internal sealed class StageSpec
    {
        internal List<string> Levels = new List<string>();
        internal string Label;
        /// <summary>null: random every run</summary>
        internal int? Seed;
        internal string Extract = CampaignRules.ExtractContainer;
        /// <summary>null: the following stage (the end for the last); 0: the end; else a stage number</summary>
        internal int? Next;
        /// <summary>the key card door's stage number and card, or null</summary>
        internal int? DoorTo;
        internal string DoorCard;
        /// <summary>the stage's loot and enemies blocks (CampaignStageFile), or null: the game's own</summary>
        internal LootSpec Loot;
        internal EnemySpec Enemies;
        /// <summary>a campaign made in code: its blocks as JSON, read by CampaignRules.CheckShape</summary>
        internal string LootJson, EnemiesJson;
        internal bool HasLoot => Loot != null;
        internal bool HasEnemies => Enemies != null;
    }

    internal sealed class CampaignSpec
    {
        internal string Id, Name, Description = "", Banner;
        internal int MinPlayerLevel = 1;
        internal string Difficulty = CampaignRules.DifficultyNormal;
        /// <summary>the campaign seed the stages' seeds were baked from: a record for the creator, never read by the game</summary>
        internal int? Seed;
        internal List<LoadoutSpec> Loadouts = new List<LoadoutSpec>();
        internal List<StageSpec> Stages = new List<StageSpec>();
        /// <summary>the game build the fixed floors were set on, or null</summary>
        internal string GameBuild;
        /// <summary>false when an error leaves the campaign out</summary>
        internal bool Valid = true;
    }

    internal sealed class CampaignDoc
    {
        /// <summary>the file's error, or null</summary>
        internal string Error;
        internal int Version;
        internal string GameBuild;
        /// <summary>every campaign read, the valid ones and those an error leaves out (CampaignSpec.Valid)</summary>
        internal List<CampaignSpec> Campaigns = new List<CampaignSpec>();
        internal List<CampaignMessage> Messages = new List<CampaignMessage>();
    }

    internal static class CampaignFile
    {
        internal const string FileName = "campaigns.json";
        internal const string FormatName = "tubekit.campaigns";
        /// <summary>the newest format this reader knows</summary>
        internal const int ReaderVersion = 1;
        internal const int MaxCampaigns = 64;
        internal static readonly string[] TopKeys = { "format", "version", "minReader", "producer", "source", "gameBuild", "campaigns" };
        internal static readonly string[] CampaignKeys = { "id", "name", "description", "banner", "minPlayerLevel", "difficulty", "seed", "loadouts", "stages" };
        internal static readonly string[] LoadoutKeys = { "id", "game", "name", "description", "picture", "price", "items", "randomized" };
        internal static readonly string[] ItemKeys = { "item", "count" };
        internal static readonly string[] StageKeys = { "level", "label", "seed", "extract", "next", "keycardDoor", "loot", "enemies" };
        internal static readonly string[] DoorKeys = { "to", "card" };

        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");

        sealed class Bad : Exception
        {
            internal Bad(string text) : base(text) { }
        }

        /// <summary>
        /// Reads campaigns.json. <paramref name="fileExists"/> says whether a picture beside the file exists, by its
        /// relative path (null: pictures are not checked). Never throws.
        /// </summary>
        internal static CampaignDoc Read(string json, Func<string, bool> fileExists)
        {
            var doc = new CampaignDoc();
            JValue root;
            try { root = PackageJson.Parse(json); }
            catch (JsonFormatException e) { doc.Error = FileName + ": " + e.Message; return doc; }
            try { Top(doc, root); }
            catch (Bad b) { doc.Error = b.Message; doc.Campaigns.Clear(); doc.Messages.Clear(); return doc; }
            var list = root.Get("campaigns").Items;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                var c = Campaign(doc, list[i], i, fileExists);
                if (c == null) continue;
                if (!ids.Add(c.Id))
                {
                    doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, $"campaign {c.Id}: the id is used twice in this file, so this one is left out."));
                    continue;
                }
                c.GameBuild = doc.GameBuild;
                doc.Campaigns.Add(c);
            }
            return doc;
        }

        // ------------------------------------------------------------------------------------------------ the top
        static void Top(CampaignDoc doc, JValue root)
        {
            if (root.Kind != JKind.Object) throw new Bad(FileName + ": must be an object.");
            var f = root.Get("format");
            if (f == null || f.Kind != JKind.String || f.String != FormatName) throw new Bad(FileName + ": format must be \"" + FormatName + "\".");
            var v = root.Get("version");
            if (v == null || !Whole(v) || v.Number < 1) throw new Bad(FileName + ": version must be a whole number from 1.");
            doc.Version = (int)Math.Min(v.Number, int.MaxValue);
            var m = root.Get("minReader");
            if (m != null && (!Whole(m) || m.Number < 1)) throw new Bad(FileName + ": minReader must be a whole number from 1.");
            int min = m != null ? (int)Math.Min(m.Number, int.MaxValue) : 1;
            if (min > ReaderVersion) throw new Bad(FileName + $": it needs TubeKit's campaign reader {min}, and this TubeKit has {ReaderVersion}. Update TubeKit.");
            var g = root.Get("gameBuild");
            if (g != null && !g.IsNull)
            {
                if (g.Kind != JKind.String || g.String.Length == 0) throw new Bad(FileName + ": gameBuild must be text, such as \"v200599\".");
                doc.GameBuild = g.String;
            }
            foreach (var key in new[] { "producer", "source" })
            {
                var t = root.Get(key);
                if (t != null && t.Kind != JKind.String) throw new Bad(FileName + ": " + key + " must be text.");
            }
            var cs = root.Get("campaigns");
            if (cs == null || cs.Kind != JKind.Array) throw new Bad(FileName + ": campaigns must be a list.");
            if (cs.Items.Count > MaxCampaigns) throw new Bad(FileName + $": campaigns must be a list of at most {MaxCampaigns}.");
            Unknown(doc, root, TopKeys, FileName);
        }

        static void Unknown(CampaignDoc doc, JValue o, string[] known, string where)
        {
            foreach (var kv in o.Fields)
                if (Array.IndexOf(known, kv.Key) < 0)
                    doc.Messages.Add(new CampaignMessage(CampaignSeverity.Warning, $"{where}: {kv.Key} is not a field TubeKit reads, so it is left out."));
        }

        static bool Whole(JValue v) => v != null && v.Kind == JKind.Number && v.IsInteger;

        // ------------------------------------------------------------------------------------------------ a campaign
        static CampaignSpec Campaign(CampaignDoc doc, JValue v, int index, Func<string, bool> fileExists)
        {
            if (v.Kind != JKind.Object)
            {
                doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, $"campaigns[{index}] must be an object, so it is left out."));
                return null;
            }
            var idv = v.Get("id");
            if (idv == null || idv.Kind != JKind.String || !IdChars.IsMatch(idv.String))
            {
                doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, $"campaigns[{index}]: id must be letters, digits, and underscores, so it is left out."));
                return null;
            }
            var c = new CampaignSpec { Id = idv.String };
            string at = "campaign " + c.Id;
            var start = doc.Messages.Count;
            try
            {
                var name = v.Get("name");
                if (name == null || name.Kind != JKind.String || name.String.Trim().Length == 0) throw new Bad(at + ": name is missing.");
                c.Name = name.String;
                c.Description = OptText(v, "description", at) ?? "";
                c.Banner = OptText(v, "banner", at);
                if (c.Banner != null) Picture(doc, c.Banner, at, "banner", "TubeKit's plain banner is used", fileExists);
                var ml = v.Get("minPlayerLevel");
                if (ml != null)
                {
                    if (!Whole(ml) || ml.Number < CampaignRules.MinLevel || ml.Number > CampaignRules.MaxLevel)
                        throw new Bad(at + $": minPlayerLevel must be a whole number from {CampaignRules.MinLevel} to {CampaignRules.MaxLevel}.");
                    c.MinPlayerLevel = (int)ml.Number;
                }
                var d = v.Get("difficulty");
                if (d != null)
                {
                    if (d.Kind != JKind.String || Array.IndexOf(CampaignRules.Difficulties, d.String) < 0)
                        throw new Bad(at + ": difficulty must be easy, normal, or hard.");
                    c.Difficulty = d.String;
                }
                var s = v.Get("seed");
                if (s != null)
                {
                    if (!Whole(s) || s.Number < 0 || s.Number > CampaignRules.MaxSeed)
                        throw new Bad(at + $": seed must be a whole number from 0 to {CampaignRules.MaxSeed}.");
                    c.Seed = (int)s.Number;
                }
                Unknown(doc, v, CampaignKeys, at);
                var ls = v.Get("loadouts");
                if (ls == null || ls.Kind != JKind.Array || ls.Items.Count < 1 || ls.Items.Count > CampaignRules.MaxLoadouts)
                    throw new Bad(at + $": loadouts must be a list of 1 to {CampaignRules.MaxLoadouts}.");
                var lids = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < ls.Items.Count; i++)
                {
                    var l = Loadout(doc, ls.Items[i], i, at, fileExists);
                    if (l == null) continue;
                    if (!lids.Add(l.Key))
                    {
                        doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, $"{at}, loadout {l.Key}: it is in the list twice, so this one is left out."));
                        continue;
                    }
                    c.Loadouts.Add(l);
                }
                if (c.Loadouts.Count == 0) throw new Bad(at + ": no loadout is left.");
                var ss = v.Get("stages");
                if (ss == null || ss.Kind != JKind.Array) throw new Bad(at + $": stages must be a list of 1 to {CampaignRules.MaxStages}.");
                if (ss.Items.Count == 0) throw new Bad(at + ": stages is empty.");
                if (ss.Items.Count > CampaignRules.MaxStages) throw new Bad(at + $": stages must be a list of 1 to {CampaignRules.MaxStages}.");
                for (int i = 0; i < ss.Items.Count; i++) c.Stages.Add(Stage(doc, ss.Items[i], i + 1, ss.Items.Count, at));
            }
            catch (Bad b)
            {
                doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, b.Message));
                c.Valid = false;
                return c;
            }
            return c;
        }

        static string OptText(JValue o, string key, string at)
        {
            var t = o.Get(key);
            if (t == null || t.IsNull) return null;
            if (t.Kind != JKind.String) throw new Bad($"{at}: {key} must be text.");
            return t.String;
        }

        static void Picture(CampaignDoc doc, string file, string at, string what, string fallback, Func<string, bool> fileExists)
        {
            string lower = file.ToLowerInvariant();
            if (!(lower.EndsWith(".png") || lower.EndsWith(".jpg") || lower.EndsWith(".jpeg")))
            {
                doc.Messages.Add(new CampaignMessage(CampaignSeverity.Warning, $"{at}: {what} {file} is not a PNG or JPG file. {fallback}."));
                return;
            }
            if (file.Contains("..") || file.StartsWith("/") || file.StartsWith("\\") || file.Contains(":"))
            {
                doc.Messages.Add(new CampaignMessage(CampaignSeverity.Warning, $"{at}: {what} {file} must be a file beside campaigns.json. {fallback}."));
                return;
            }
            if (fileExists != null && !fileExists(file))
                doc.Messages.Add(new CampaignMessage(CampaignSeverity.Warning, $"{at}: {what} {file} was not found. {fallback}."));
        }

        // ------------------------------------------------------------------------------------------------ a loadout
        static LoadoutSpec Loadout(CampaignDoc doc, JValue v, int index, string campaignAt, Func<string, bool> fileExists)
        {
            if (v.Kind != JKind.Object)
            {
                doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, $"{campaignAt}: loadouts[{index}] must be an object, so it is left out."));
                return null;
            }
            var l = new LoadoutSpec();
            var g = v.Get("game");
            var idv = v.Get("id");
            string at;
            if (g != null)
            {
                if (g.Kind != JKind.String || !IdChars.IsMatch(g.String))
                {
                    doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, $"{campaignAt}: loadouts[{index}]: game must be a game loadout's asset name, so it is left out."));
                    return null;
                }
                l.Game = g.String;
                at = $"{campaignAt}, loadout {l.Game}";
            }
            else
            {
                if (idv == null || idv.Kind != JKind.String || !IdChars.IsMatch(idv.String))
                {
                    doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, $"{campaignAt}: loadouts[{index}]: id must be letters, digits, and underscores, so it is left out."));
                    return null;
                }
                l.Id = idv.String;
                at = $"{campaignAt}, loadout {l.Id}";
            }
            try
            {
                if (l.Game != null)
                {
                    foreach (var key in new[] { "id", "name", "description", "picture", "items", "randomized" })
                        if (v.Get(key) != null) doc.Messages.Add(new CampaignMessage(CampaignSeverity.Warning, $"{at}: {key} is not read for a game loadout, so it is left out."));
                }
                else
                {
                    var name = v.Get("name");
                    if (name == null || name.Kind != JKind.String || name.String.Trim().Length == 0) throw new Bad(at + ": name is missing.");
                    l.Name = name.String;
                    l.Description = OptText(v, "description", at) ?? "";
                    l.Picture = OptText(v, "picture", at);
                    if (l.Picture != null) Picture(doc, l.Picture, at, "picture", "The game's plain loadout picture is used", fileExists);
                    var r = v.Get("randomized");
                    if (r != null)
                    {
                        if (r.Kind != JKind.Bool) throw new Bad(at + ": randomized must be true or false.");
                        l.Randomized = r.Bool;
                    }
                    var items = v.Get("items");
                    if (items != null)
                    {
                        if (l.Randomized) throw new Bad(at + ": a loadout has items or randomized true, not both.");
                        if (items.Kind != JKind.Array || items.Items.Count > CampaignRules.MaxItems)
                            throw new Bad(at + $": items must be a list of at most {CampaignRules.MaxItems}.");
                        for (int i = 0; i < items.Items.Count; i++) l.Items.Add(Item(doc, items.Items[i], i, at));
                    }
                }
                var p = v.Get("price");
                if (p != null) l.Price = Price(p, at);
                Unknown(doc, v, LoadoutKeys, at);
            }
            catch (Bad b)
            {
                doc.Messages.Add(new CampaignMessage(CampaignSeverity.Error, b.Message + " The loadout is left out."));
                return null;
            }
            return l;
        }

        /// <summary>the price: a whole number of Money, as the game's loadouts cost</summary>
        static int Price(JValue p, string at)
        {
            if (p.Kind == JKind.Object && Array.Exists(CampaignRules.OtherResources, r => p.Get(r) != null))
                throw new Bad(at + ": " + CampaignRules.MoneyOnlyRule);
            if (!Whole(p) || p.Number < 0 || p.Number > int.MaxValue) throw new Bad(at + ": " + CampaignRules.PriceRule);
            return (int)p.Number;
        }

        static LoadoutItemSpec Item(CampaignDoc doc, JValue v, int index, string at)
        {
            string where = $"{at}: items[{index}]";
            if (v.Kind != JKind.Object) throw new Bad(where + " must be an object.");
            var it = v.Get("item");
            if (it == null || it.Kind != JKind.String || it.String.Trim().Length == 0) throw new Bad(where + ".item is missing.");
            var spec = new LoadoutItemSpec { Item = it.String };
            string bad = CampaignRules.ItemNameProblem(spec.Item);
            if (bad != null) throw new Bad(where + ".item " + bad);
            var n = v.Get("count");
            if (n != null)
            {
                if (!Whole(n) || n.Number < 1 || n.Number > CampaignRules.MaxCount) throw new Bad($"{where}.count must be a whole number from 1 to {CampaignRules.MaxCount}.");
                spec.Count = (int)n.Number;
            }
            Unknown(doc, v, ItemKeys, where);
            return spec;
        }

        // ------------------------------------------------------------------------------------------------ a stage
        static StageSpec Stage(CampaignDoc doc, JValue v, int number, int count, string campaignAt)
        {
            string at = $"{campaignAt}, stage {number}";
            if (v.Kind != JKind.Object) throw new Bad(at + ": must be an object.");
            var s = new StageSpec();
            var lv = v.Get("level");
            if (lv == null) throw new Bad(at + ": level is missing.");
            if (lv.Kind == JKind.String) s.Levels.Add(lv.String);
            else if (lv.Kind == JKind.Array && lv.Items.Count >= 1 && lv.Items.Count <= CampaignRules.MaxLevelChoices)
            {
                foreach (var x in lv.Items)
                {
                    if (x.Kind != JKind.String) throw new Bad(at + ": level must be a level's asset name or a list of them.");
                    if (s.Levels.Contains(x.String)) throw new Bad(at + $": {x.String} is in the level list twice.");
                    s.Levels.Add(x.String);
                }
            }
            else throw new Bad(at + $": level must be a level's asset name or a list of 1 to {CampaignRules.MaxLevelChoices}.");
            s.Label = OptText(v, "label", at);
            if (s.Label != null && (s.Label.Trim().Length == 0 || s.Label.Length > CampaignRules.MaxLabel))
                throw new Bad(at + $": label must be 1 to {CampaignRules.MaxLabel} characters.");
            var sv = v.Get("seed");
            if (sv != null && !(sv.Kind == JKind.String && sv.String == CampaignRules.RandomWord))
            {
                if (!Whole(sv) || sv.Number < 0 || sv.Number > CampaignRules.MaxSeed) throw new Bad(at + ": " + CampaignRules.SeedRule);
                s.Seed = (int)sv.Number;
            }
            var ex = v.Get("extract");
            if (ex != null)
            {
                if (ex.Kind != JKind.String || Array.IndexOf(CampaignRules.ExtractRules, ex.String) < 0)
                    throw new Bad(at + ": extract must be container, everything, or none.");
                s.Extract = ex.String;
            }
            var nx = v.Get("next");
            if (nx != null)
            {
                if (nx.Kind == JKind.String && nx.String == CampaignRules.EndWord) s.Next = 0;
                else if (Whole(nx) && nx.Number >= 1 && nx.Number <= count) s.Next = (int)nx.Number;
                else throw new Bad(at + ": " + CampaignRules.NextRule);
            }
            var door = v.Get("keycardDoor");
            if (door != null && !door.IsNull)
            {
                if (door.Kind != JKind.Object) throw new Bad(at + ": keycardDoor must be an object with to and card.");
                var to = door.Get("to");
                if (to == null || !Whole(to) || to.Number < 1 || to.Number > count) throw new Bad(at + ": " + CampaignRules.DoorToRule);
                s.DoorTo = (int)to.Number;
                var card = door.Get("card");
                if (card == null || card.Kind != JKind.String || Array.IndexOf(CampaignRules.Cards, card.String) < 0) throw new Bad(at + ": " + CampaignRules.CardRule);
                s.DoorCard = card.String;
                Unknown(doc, door, DoorKeys, at + ", keycardDoor");
            }
            foreach (var key in new[] { "loot", "enemies" })
            {
                var r = v.Get(key);
                if (r == null) continue;
                if (r.Kind != JKind.Object)
                {
                    doc.Messages.Add(new CampaignMessage(CampaignSeverity.Warning, $"{at}: {key} must be an object, so it is left out."));
                    continue;
                }
                if (key == "loot") s.Loot = CampaignStageFile.ReadLoot(r, at, doc.Messages);
                else s.Enemies = CampaignStageFile.ReadEnemies(r, at, doc.Messages);
            }
            Unknown(doc, v, StageKeys, at);
            return s;
        }
    }
}
