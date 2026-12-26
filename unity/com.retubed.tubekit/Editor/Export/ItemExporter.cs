// SEAM. Owner: the Export helper. Keep each signature, replace each body.
//
// Item prefabs to an item package. ItemPass walks each prefab and fills the package (section 3 of the design),
// OriginMarker carries a converted mod's origin into it, and the game's own reader checks the result.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed class ExportOptions
    {
        /// <summary>items.json "source": where the items come from, for the log.</summary>
        internal string Source = "";
        /// <summary>The profile's "converted items are my own work".</summary>
        internal bool ConvertedItemsAreMine;
        /// <summary>
        /// The profile the package is built for: its calibers and magazine fits of the mod's own become the package's
        /// definitions, and its TubeKit Version is checked against what the items need. Null: the first profile of the
        /// project that lists one of the items, if any.
        /// </summary>
        internal TubeKitModProfile Profile;
        /// <summary>The definitions, when they come from somewhere else than a profile (the import's round trip). Wins over Profile.</summary>
        internal List<TubeKitDefinition> Definitions;
        /// <summary>The level scenes of the mod (TubeKitModProfile.levels): written into levels.json beside items.json.</summary>
        internal IList<UnityEngine.Object> Levels;
        /// <summary>format 6: the mount types, when they come from somewhere else than a profile (the import's round trip). Wins over Profile.</summary>
        internal List<TubeKitMountType> MountTypes;
    }

    internal sealed class ExportResult
    {
        internal PackageBuild Build;
        internal IssueList Issues = new IssueList();
        /// <summary>The IDs of the items that were written, in order.</summary>
        internal readonly List<string> ItemIds = new List<string>();
        /// <summary>What TubeKit's reader made of the package: null when the build stopped before the check.</summary>
        internal PkgDoc Checked;
        /// <summary>What TubeKit's LevelReader made of levels.json: null when the mod has no levels or the build stopped before.</summary>
        internal LvlDoc CheckedLevels;
        /// <summary>The IDs of the levels that were written, in order.</summary>
        internal readonly List<string> LevelIds = new List<string>();
        /// <summary>The folder it was written to, or null when nothing was written.</summary>
        internal string Folder;
        internal bool Ok { get { return Issues != null && !Issues.HasErrors; } }
    }

    internal static class ItemExporter
    {
        /// <summary>items.json "producer".</summary>
        internal const string Producer = "TubeKit for Unity 1.4.0";
        /// <summary>The oldest TubeKit that reads rounds, magazines, guns, and definitions.</summary>
        internal const string TemplateKindsVersion = "1.0.0";
        /// <summary>The oldest TubeKit that reads hand shapes: package format 3.</summary>
        internal const string HandShapesVersion = "1.0.0";
        /// <summary>The oldest TubeKit that reads package format 4: top steps, a gun's own rails, and the well's entry.</summary>
        internal const string FormatFourVersion = "1.0.0";
        /// <summary>The oldest TubeKit that reads package format 5: items in the Hub and the Facility.</summary>
        internal const string FormatFiveVersion = "1.0.0";
        /// <summary>The oldest TubeKit that reads package format 6: lasers, sights, scopes, mounts, and mount types of a mod's own.</summary>
        internal const string FormatSixVersion = "1.0.0";
        /// <summary>The TubeKit that builds guns on bolt actions, break actions, rolling blocks, and revolvers.</summary>
        internal const string ActionsVersion = "1.0.0";
        /// <summary>The oldest TubeKit that reads package format 7: glove skins (TubeKit Gloves).</summary>
        internal const string GlovesVersion = "1.1.0";
        /// <summary>The oldest TubeKit that reads package format 8's skins on the game's items (TubeKit Skin).</summary>
        internal const string SkinsVersion = "1.2.0";
        /// <summary>The oldest TubeKit that reads package format 8's game parts on nodes (TubeKit Game Part).</summary>
        internal const string GamePartsVersion = "1.2.0";
        /// <summary>The oldest TubeKit that reads package format 8's muzzle mounts and mount covers.</summary>
        internal const string MuzzleVersion = "1.2.0";
        /// <summary>The oldest TubeKit that reads package format 8's hands of a gun's controls.</summary>
        internal const string HandsVersion = "1.2.0";
        /// <summary>The oldest TubeKit that moves a part by its own motion (format 8).</summary>
        internal const string MotionVersion = "1.2.0";
        /// <summary>The oldest TubeKit that reads package format 9's materials: lit transparent, vertex colors, decals, and particles.</summary>
        internal const string MaterialsVersion = "1.2.0";
        /// <summary>A magazine's lean past 20 degrees: TubeKit 1.2.0 skipped such a magazine.</summary>
        internal const string WideLeanVersion = "1.2.1";
        /// <summary>The oldest TubeKit that reads package format 10's muzzle devices.</summary>
        internal const string MuzzleDeviceVersion = "1.4.0";
        /// <summary>The oldest TubeKit that reads package format 10's melee weapons.</summary>
        internal const string MeleeVersion = "1.4.0";
        /// <summary>The oldest TubeKit that knows the part roles Action Lock and Pump and the hand of a Carrier Release.</summary>
        internal const string LockAndPumpVersion = "1.4.0";
        /// <summary>The oldest TubeKit that adds extra fore grips, firearm.points.foreGrip2 to foreGrip9.</summary>
        internal const string ForeGripsVersion = "1.4.0";
        /// <summary>The oldest TubeKit that sells props and attachments in the Hub and the Facility (format 5's hub part on them).</summary>
        internal const string HubPartsVersion = "1.0.0";
        /// <summary>The part roles of those kinds, which older TubeKits do not know.</summary>
        static readonly string[] ActionRoleNames = { "boltHandle", "latch", "ejector", "breechBlock", "cylinder", "crane" };
        /// <summary>The oldest TubeKit that has VendO main page buttons with Sandbox Only.</summary>
        internal const string VendoButtonsVersion = "1.0.0";

        /// <summary>
        /// The warning for a package of format 2 or 3 when the profile's TubeKit Version is older than both need: what the
        /// package has (rounds, magazines, guns, or definitions, and hand shapes) and what an older TubeKit does with it.
        /// </summary>
        internal static string OlderFormatTwoOrThree(PkgDoc doc)
        {
            bool kinds = doc.Definitions.Count > 0, hands = false;
            foreach (var it in doc.Items)
            {
                if (TemplateModel.IsTemplateKind(it.Kind)) kinds = true;
                if (it.HandShapes.Count > 0) hands = true;
            }
            if (hands && !kinds)
                return "The mod has hand shapes, which need TubeKit " + HandShapesVersion + " or newer. Set TubeKit Version to "
                       + HandShapesVersion + ", or an older TubeKit leaves the game's hands on its items.";
            return "The mod has rounds, magazines, guns, or definitions" + (hands ? ", and hand shapes," : "") + " which need TubeKit "
                   + TemplateKindsVersion + " or newer. Set TubeKit Version to " + TemplateKindsVersion + ", or an older TubeKit skips them.";
        }

        /// <summary>
        /// The editor's own checks of one item, fast enough for an inspector: names, roles, colliders, materials,
        /// grab points, toggles, and the fields of the root. Writes nothing.
        /// </summary>
        internal static IssueList Validate(GameObject itemRoot)
        {
            if (itemRoot == null)
            {
                var none = new IssueList();
                none.Error("No item is selected. Select the root of an item prefab.");
                return none;
            }
            return ExportCache.Get(itemRoot, () =>
            {
                var issues = new IssueList();
                // format 8: a skin on the game's items is a prefab of its own, not an item
                if (itemRoot.GetComponent<TubeKitSkin>() != null)
                {
                    try { new SkinPass(itemRoot, issues, null).Run(); }
                    catch (Exception e)
                    {
                        issues.Error("The check stopped on an unexpected problem: " + Trim(e.Message) + ". See the Console for details.", itemRoot);
                        Debug.LogException(e);
                    }
                    return issues;
                }
                // the mod's own calibers and fits, from the profile that lists the item: unknown when none does
                var shared = new ExportShared();
                var profile = ProfileLookup.For(itemRoot);
                if (profile != null)
                {
                    shared.Definitions = new DefinitionSet(profile.definitions ?? new List<TubeKitDefinition>(), profile);
                    shared.Definitions.MountTypes = profile.mountTypes ?? new List<TubeKitMountType>();
                }
                try { new ItemPass(itemRoot, issues, null, shared, 0).Run(); }
                catch (Exception e)
                {
                    issues.Error("The check stopped on an unexpected problem: " + Trim(e.Message) + ". See the Console for details.", itemRoot);
                    Debug.LogException(e);
                }
                return issues;
            });
        }

        /// <summary>
        /// Builds the package in memory and runs the game's own checks on it (PackageBuild.Check). Every problem is in
        /// the result's Issues, with the object to select.
        /// </summary>
        internal static ExportResult Build(IEnumerable<GameObject> itemRoots, ExportOptions options)
        {
            options = options ?? new ExportOptions();
            var r = new ExportResult();
            try
            {
                var build = new PackageBuild(r.Issues);
                r.Build = build;
                var doc = build.Doc;
                doc.Version = 1;
                doc.MinReader = 1;
                doc.Producer = Producer;
                doc.Source = options.Source ?? "";

                var roots = itemRoots != null ? new List<GameObject>(itemRoots) : new List<GameObject>();
                bool levels = options.Levels != null && options.Levels.Count > 0;
                if (roots.Count == 0 && !levels)
                {
                    r.Issues.Error("There are no items to export. Add item prefabs to the profile.");
                    return r;
                }
                var shared = new ExportShared();
                var profile = options.Profile != null ? options.Profile : options.Definitions == null ? ProfileLookup.For(roots) : null;
                var defs = options.Definitions ?? (profile != null ? profile.definitions : null) ?? new List<TubeKitDefinition>();
                UnityEngine.Object defsContext = options.Definitions == null ? profile : null;
                shared.Definitions = new DefinitionSet(defs, defsContext) { NoProfile = profile == null && options.Definitions == null };
                DefinitionPass.Add(doc, defs, defsContext, r.Issues);
                // format 6: without a profile or a list the mount types are not known, and own:<id> mount types are not checked here
                var mountTypes = options.MountTypes ?? (options.Definitions == null && profile != null ? profile.mountTypes ?? new List<TubeKitMountType>() : null);
                shared.Definitions.MountTypes = mountTypes;
                MountTypePass.Add(doc, mountTypes, defs, defsContext, r.Issues);
                var passes = new List<ItemPass>();
                var origins = new List<OriginMarker.Entry>();
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var done = new HashSet<GameObject>();
                var skinIds = new HashSet<string>(StringComparer.Ordinal);
                var skinPasses = new List<SkinPass>();
                int skins = 0;
                foreach (var root in roots)
                {
                    if (root == null)
                    {
                        r.Issues.Error("An item in the list is missing. Set the prefab, or remove the empty entry.");
                        continue;
                    }
                    if (!done.Add(root))
                    {
                        r.Issues.Warning(root.name + " is in the list more than once, so it is exported once. Remove the other entries.", root);
                        continue;
                    }
                    // format 8: a skin on the game's items goes into the package's skins list
                    if (root.GetComponent<TubeKitSkin>() != null)
                    {
                        var sp = new SkinPass(root, r.Issues, build);
                        try { sp.Run(); }
                        catch (Exception e)
                        {
                            r.Issues.Error("The export of this skin stopped on an unexpected problem: " + Trim(e.Message) + ". See the Console for details.", root, sp.Id);
                            Debug.LogException(e);
                            continue;
                        }
                        if (sp.Pkg == null) continue;
                        if (sp.Pkg.Id.Length > 0 && !skinIds.Add(sp.Pkg.Id))
                            r.Issues.Error("Another skin already has the ID " + sp.Pkg.Id + ". Give each skin a unique ID.", sp.Skin, sp.Id);
                        sp.Pkg.Index = doc.Skins.Count;
                        doc.Skins.Add(sp.Pkg);
                        skinPasses.Add(sp);
                        skins++;
                        continue;
                    }
                    var pass = new ItemPass(root, r.Issues, build, shared, doc.Items.Count);
                    try { pass.Run(); }
                    catch (Exception e)
                    {
                        pass.Error("The export of this item stopped on an unexpected problem: " + Trim(e.Message) + ". See the Console for details.", root);
                        Debug.LogException(e);
                    }
                    if (pass.Pkg == null) continue;
                    string id = pass.Item.id ?? "";
                    if (id.Length > 0 && !ids.Add(id))
                        pass.Error("Another item already has the ID " + id + ". Give each item a unique ID.", pass.Item);
                    pass.Pkg.Index = doc.Items.Count;
                    doc.Items.Add(pass.Pkg);
                    passes.Add(pass);
                    r.ItemIds.Add(pass.Pkg.Id);
                    if (pass.Item.importedFrom != null)
                        origins.Add(new OriginMarker.Entry { ItemId = pass.Id, Root = root, Record = pass.Item.importedFrom });
                }
                if (passes.Count == 0 && skins == 0 && !levels) return r;

                // format 2 only for what needs it: a package of props and attachments is written as before
                TemplateModel.SetVersion(doc);
                DefinitionPass.Unused(doc, defsContext, r.Issues);
                // the newest need first: one warning, its fix sets the version that covers everything older too
                string manual = ManualGun(doc);
                bool soldPart = SellsPropOrAttachment(doc);
                string glove = FirstGlove(doc);
                string gamePart = FirstGamePart(doc);
                string lockOrPump = FirstLockOrPump(doc);
                string extraGrips = FirstExtraForeGrips(doc);
                if (profile != null)
                {
                    var firstMelee = doc.Items.Find(i => i.Kind == PackageReader.MeleeKind);
                    var firstDevice = doc.Items.Find(i => i.Kind == PackageReader.MuzzleDeviceKind);
                    if (firstDevice != null && OlderThan(profile.tubeKitVersion, MuzzleDeviceVersion))
                        VersionWarning(r.Issues, profile, MuzzleDeviceVersion, MuzzleDeviceVersionText(firstDevice.Id));
                    else if (firstMelee != null && OlderThan(profile.tubeKitVersion, MeleeVersion))
                        VersionWarning(r.Issues, profile, MeleeVersion, MeleeVersionText(firstMelee.Id));
                    else if (extraGrips != null && OlderThan(profile.tubeKitVersion, ForeGripsVersion))
                        VersionWarning(r.Issues, profile, ForeGripsVersion, ForeGripsText(extraGrips));
                    else if (lockOrPump != null && OlderThan(profile.tubeKitVersion, LockAndPumpVersion))
                        VersionWarning(r.Issues, profile, LockAndPumpVersion, LockAndPumpText(lockOrPump));
                    else if (gamePart != null && OlderThan(profile.tubeKitVersion, GamePartsVersion))
                        VersionWarning(r.Issues, profile, GamePartsVersion, "The item " + gamePart + " draws a game part, which needs TubeKit " + GamePartsVersion
                                       + " or newer. Set TubeKit Version to " + GamePartsVersion + ", or an older TubeKit refuses the whole package.");
                    else if (FirstMuzzle(doc) != null && OlderThan(profile.tubeKitVersion, MuzzleVersion))
                        VersionWarning(r.Issues, profile, MuzzleVersion, "The gun " + FirstMuzzle(doc) + " chooses its muzzle mounts or has a mount cover, which need TubeKit " + MuzzleVersion
                                       + " or newer. Set TubeKit Version to " + MuzzleVersion + ", or an older TubeKit gives it the template's muzzle and always draws its covers.");
                    else if (FirstHands(doc) != null && OlderThan(profile.tubeKitVersion, HandsVersion))
                        VersionWarning(r.Issues, profile, HandsVersion, "The gun " + FirstHands(doc) + " says which hand works its controls, which needs TubeKit " + HandsVersion
                                       + " or newer. Set TubeKit Version to " + HandsVersion + ", or an older TubeKit lets its controls work as the template's do.");
                    else if (FirstMotion(doc) != null && OlderThan(profile.tubeKitVersion, MotionVersion))
                        VersionWarning(r.Issues, profile, MotionVersion, "The gun " + FirstMotion(doc) + " has a part with its own motion, which needs TubeKit " + MotionVersion
                                       + " or newer. Set TubeKit Version to " + MotionVersion + ", or an older TubeKit moves the part as the template's moves.");
                    else if (doc.Skins.Count > 0 && OlderThan(profile.tubeKitVersion, SkinsVersion))
                        VersionWarning(r.Issues, profile, SkinsVersion, "The skin " + doc.Skins[0].Id + " needs TubeKit " + SkinsVersion
                                       + " or newer. Set TubeKit Version to " + SkinsVersion + ", or an older TubeKit ignores it.");
                    else if (glove != null && OlderThan(profile.tubeKitVersion, GlovesVersion))
                        VersionWarning(r.Issues, profile, GlovesVersion, "The glove " + glove + " needs TubeKit " + GlovesVersion
                                       + " or newer. Set TubeKit Version to " + GlovesVersion + ", or an older TubeKit skips it.");
                    else if (manual != null && OlderThan(profile.tubeKitVersion, ActionsVersion))
                        VersionWarning(r.Issues, profile, ActionsVersion, "The gun " + manual + " is built on a gun that does not load itself, which needs TubeKit " + ActionsVersion
                                       + " or newer. Set TubeKit Version to " + ActionsVersion + ", or an older TubeKit leaves the gun out.");
                    else if (doc.Version >= PackageReader.PartsVersion && OlderThan(profile.tubeKitVersion, FormatSixVersion))
                        VersionWarning(r.Issues, profile, FormatSixVersion, "The mod has lasers, sights, scopes, mounts, or mount types of its own, which need TubeKit " + FormatSixVersion
                                       + " or newer. Set TubeKit Version to " + FormatSixVersion + ", or an older TubeKit ignores them or skips the package.");
                    else if (soldPart && OlderThan(profile.tubeKitVersion, HubPartsVersion))
                        VersionWarning(r.Issues, profile, HubPartsVersion, "The mod has props or attachments in the Hub and the Facility, which need TubeKit " + HubPartsVersion
                                       + " or newer. Set TubeKit Version to " + HubPartsVersion + ", or an older TubeKit keeps them sandbox only.");
                    else if (doc.Version >= PackageReader.HubVersion && OlderThan(profile.tubeKitVersion, FormatFiveVersion))
                        VersionWarning(r.Issues, profile, FormatFiveVersion, "The mod has items in the Hub and the Facility, which need TubeKit " + FormatFiveVersion
                                       + " or newer. Set TubeKit Version to " + FormatFiveVersion + ", or an older TubeKit keeps them sandbox only.");
                    else if (doc.Version >= PackageReader.StepsAndRailsVersion && OlderThan(profile.tubeKitVersion, FormatFourVersion))
                        VersionWarning(r.Issues, profile, FormatFourVersion, "The mod has Top Steps, rails of a gun's own, or a well entry, which need TubeKit " + FormatFourVersion
                                       + " or newer. Set TubeKit Version to " + FormatFourVersion + ", or an older TubeKit ignores them.");
                    else if (doc.Version >= 2 && OlderThan(profile.tubeKitVersion, TemplateKindsVersion))
                        VersionWarning(r.Issues, profile, OlderThan(TemplateKindsVersion, HandShapesVersion) ? HandShapesVersion : TemplateKindsVersion, OlderFormatTwoOrThree(doc));
                }

                OriginMarker.Add(build, origins, options.ConvertedItemsAreMine, r.Issues);

                // the level scenes: their meshes and materials go into items.json with the items' (Editor\Levels)
                var levelPasses = levels ? LevelExporter.Add(build, shared, options.Levels, r.Issues) : null;
                if (levelPasses != null && levelPasses.Count > 0 && profile != null && OlderThan(profile.tubeKitVersion, LevelExporter.LevelsVersion))
                    VersionWarning(r.Issues, profile, LevelExporter.LevelsVersion, "The mod has levels, which need TubeKit " + LevelExporter.LevelsVersion + " or newer. Set TubeKit Version to " + LevelExporter.LevelsVersion + ", or an older TubeKit leaves them out.");
                else if (levelPasses != null) LevelExporter.FeatureVersions(levelPasses, profile, r.Issues);

                // format 9: a level's materials may need it too
                TemplateModel.RaiseForMaterials(doc);
                MaterialChecks(doc, shared, profile, r.Issues);
                TopLeanChecks(doc, profile, r.Issues);
                LitTransparentNote(build, r.Issues);

                // the game's own checks
                var seen = build.Check(out _);
                r.Checked = seen;
                GameChecks(seen, doc, passes, shared, r.Issues);
                SkinChecks(seen, skinPasses, r.Issues);
                r.CheckedLevels = LevelExporter.Finish(build, seen, levelPasses, r.Issues);
                if (levelPasses != null) foreach (var lp in levelPasses) r.LevelIds.Add(lp.Lvl.Id);
            }
            catch (Exception e)
            {
                r.Issues.Error("The export stopped on an unexpected problem: " + Trim(e.Message) + ". See the Console for details.");
                Debug.LogException(e);
            }
            return r;
        }

        /// <summary>
        /// format 9: the profile's TubeKit Version against the materials of format 9, once, unless an older need's warning
        /// already asks for this version or a newer one
        /// </summary>
        static void MaterialChecks(PkgDoc doc, ExportShared shared, TubeKitModProfile profile, IssueList issues)
        {
            if (profile == null || !OlderThan(profile.tubeKitVersion, MaterialsVersion)) return;
            var m = doc.Materials.Find(TemplateModel.NeedsFormatNine);
            if (m == null) return;
            foreach (var i in issues)
                if (i != null && i.Path == "tubeKitVersion" && i.Message != null && i.Message.Contains("Set TubeKit Version to " + MaterialsVersion)) return;
            string what = m.Particle != null ? "is a particle material" : m.Lit ? "is lit transparent" : m.Decal.HasValue ? "is a decal" : "uses vertex colors";
            string older = m.Particle != null ? "draws it as a plain glow" : m.Lit ? "draws it as an unlit glow" : m.Decal.HasValue ? "draws it in the order of other transparent surfaces" : "leaves the vertex colors out";
            var tk = issues.Warning("The material " + m.Id + " " + what + ", which needs TubeKit " + MaterialsVersion + " or newer. Set TubeKit Version to "
                                    + MaterialsVersion + ", or an older TubeKit " + older + ".", profile);
            tk.Path = "tubeKitVersion";
            VersionFix(tk, profile, MaterialsVersion);
        }

        /// <summary>
        /// format 9: the profile's TubeKit Version against a magazine's top round on the template's fit or its stack's lean,
        /// once, unless another warning already asks for this version or a newer one
        /// </summary>
        static void TopLeanChecks(PkgDoc doc, TubeKitModProfile profile, IssueList issues)
        {
            if (profile == null) return;
            // a lean past TubeKit 1.2.0's limit needs 1.2.1, and asking for it answers the 1.2.0 need below too
            var wide = doc.Items.Find(i => i.Magazine?.Stack?.Lean != null && Math.Abs(i.Magazine.Stack.Lean.Value) > PackageReader.OldMaxLean);
            if (wide != null && OlderThan(profile.tubeKitVersion, WideLeanVersion))
            {
                var w = issues.Warning(WideLeanVersionText(wide.Id), profile);
                w.Path = "tubeKitVersion";
                VersionFix(w, profile, WideLeanVersion);
                return;
            }
            if (!OlderThan(profile.tubeKitVersion, MaterialsVersion)) return;
            var it = doc.Items.Find(TemplateModel.NeedsTopOrLean);
            if (it == null) return;
            foreach (var i in issues)
                if (i != null && i.Path == "tubeKitVersion" && i.Message != null && i.Message.Contains("Set TubeKit Version to " + MaterialsVersion)) return;
            var tk = issues.Warning(TopLeanVersionText(it.Id), profile);
            tk.Path = "tubeKitVersion";
            VersionFix(tk, profile, MaterialsVersion);
        }

        internal static string WideLeanVersionText(string id) =>
            "The magazine " + id + " leans its stack more than 20 degrees, which needs TubeKit " + WideLeanVersion + " or newer. Set TubeKit Version to "
            + WideLeanVersion + ", or an older TubeKit leaves the magazine out.";

        internal static string TopLeanVersionText(string id) =>
            "The magazine " + id + " moves its top round or leans its stack, which needs TubeKit " + MaterialsVersion + " or newer. Set TubeKit Version to "
            + MaterialsVersion + ", or an older TubeKit draws the template's stack.";

        /// <summary>
        /// format 9: once per project, the first export with a URP Lit or Simple Lit material of Surface Type Transparent says
        /// that the game now draws it lit, where exports of TubeKit 1.1.1 and older drew an unlit glow
        /// </summary>
        static void LitTransparentNote(PackageBuild build, IssueList issues)
        {
            var mats = MaterialBridge.LitFromUrp(build);
            if (mats.Count == 0) return;
            string key = "TubeKit.LitTransparentNote." + UnityEditor.PlayerSettings.productGUID;
            if (UnityEditor.EditorPrefs.GetBool(key, false)) return;
            UnityEditor.EditorPrefs.SetBool(key, true);
            var names = new List<string>();
            foreach (var m in mats) if (m != null && !names.Contains(m.name)) names.Add(m.name);
            issues.Info("The game now draws a transparent URP Lit or Simple Lit material lit, as Unity shows it. TubeKit 1.1.1 and older drew it as an unlit glow. This changes "
                        + (names.Count == 1 ? "the material " + names[0] : "the materials " + JoinNames(names)) + ". For a glow, use URP Unlit.", mats[0]);
        }

        static string JoinNames(List<string> n)
        {
            if (n.Count <= 2) return string.Join(" and ", n);
            return string.Join(", ", n.GetRange(0, n.Count - 1)) + ", and " + n[n.Count - 1];
        }

        /// <summary>format 7: the ID of the package's first glove, or null.</summary>
        internal static string FirstGlove(PkgDoc doc)
        {
            foreach (var it in doc.Items) if (it.Kind == PackageReader.GlovesKind) return it.Id;
            return null;
        }

        /// <summary>format 8: the ID of the package's first item with a game part on a node, or null.</summary>
        /// <summary>The first item with format 8's muzzle mounts or a mount cover, or null.</summary>
        internal static string FirstMuzzle(PkgDoc doc)
        {
            foreach (var it in doc.Items) if (TemplateModel.NeedsMuzzle(it)) return it.Id;
            return null;
        }

        /// <summary>The first gun with format 8's hands, or null.</summary>
        internal static string FirstHands(PkgDoc doc)
        {
            foreach (var it in doc.Items) if (TemplateModel.NeedsHands(it)) return it.Id;
            return null;
        }

        /// <summary>The first gun with a part bound as Action Lock or Pump, or a hand for its Carrier Release, or null.</summary>
        internal static string FirstLockOrPump(PkgDoc doc)
        {
            foreach (var it in doc.Items)
            {
                var f = it.Firearm;
                if (f == null) continue;
                if (f.Hands != null && f.Hands.ContainsKey("carrierRelease")) return it.Id;
                foreach (var part in f.Parts) if (part.Role == "actionLock" || part.Role == "pump") return it.Id;
            }
            return null;
        }

        internal static string MuzzleDeviceVersionText(string id) =>
            "The muzzle device " + id + " needs TubeKit " + MuzzleDeviceVersion + " or newer. Set TubeKit Version to " + MuzzleDeviceVersion + ", or an older TubeKit skips it.";

        /// <summary>the first gun with an extra fore grip, or null</summary>
        static string FirstExtraForeGrips(PkgDoc doc)
        {
            foreach (var it in doc.Items)
                if (it.Firearm != null)
                    foreach (var k in it.Firearm.Points.Keys)
                        if (PackageReader.ExtraForeGrip(k) > 0) return it.Id;
            return null;
        }

        internal static string ForeGripsText(string id) =>
            "The gun " + id + " has more than one Fore Grip point, which needs TubeKit " + ForeGripsVersion + " or newer. Set TubeKit Version to "
            + ForeGripsVersion + ", or an older TubeKit uses only Hold 1.";

        internal static string MeleeVersionText(string id) =>
            "The melee weapon " + id + " needs TubeKit " + MeleeVersion + " or newer. Set TubeKit Version to " + MeleeVersion + ", or an older TubeKit skips it.";

        internal static string LockAndPumpText(string id) =>
            "The gun " + id + " binds an Action Lock or a Pump part, or says which hand works its Carrier Release, which needs TubeKit " + LockAndPumpVersion
            + " or newer. Set TubeKit Version to " + LockAndPumpVersion + ", or an older TubeKit draws those parts fixed to the frame and lets the carrier release work as the template's does.";

        /// <summary>The first gun with a part of its own motion, or null.</summary>
        internal static string FirstMotion(PkgDoc doc)
        {
            foreach (var it in doc.Items) if (TemplateModel.NeedsMotion(it)) return it.Id;
            return null;
        }

        internal static string FirstGamePart(PkgDoc doc)
        {
            foreach (var it in doc.Items) if (it.Nodes.Exists(n => n.GamePart != null)) return it.Id;
            return null;
        }

        /// <summary>A warning on the profile's TubeKit Version, with the button that sets it to version.</summary>
        internal static void VersionWarning(IssueList issues, TubeKitModProfile profile, string version, string message)
        {
            var tk = issues.Warning(message, profile);
            tk.Path = "tubeKitVersion";
            VersionFix(tk, profile, version);
        }

        /// <summary>The button Set TubeKit Version to version on an issue about the profile's TubeKit Version.</summary>
        internal static void VersionFix(Issue issue, TubeKitModProfile profile, string version)
        {
            if (issue == null || profile == null || string.IsNullOrEmpty(version)) return;
            issue.FixLabel = "Set TubeKit Version to " + version;
            issue.Fix = () => ExportFix.Change("Set TubeKit Version", profile, () => profile.tubeKitVersion = version);
        }

        static readonly System.Text.RegularExpressions.Regex SetVersionRx = new System.Text.RegularExpressions.Regex(@"Set TubeKit Version to (\d+\.\d+\.\d+)");

        /// <summary>
        /// The button on every warning about the profile's TubeKit Version that names the version to set and has no
        /// button yet, such as those of VendO buttons and sound replacements
        /// </summary>
        internal static void VersionFixes(IssueList issues, TubeKitModProfile profile)
        {
            if (issues == null || profile == null) return;
            foreach (var i in issues)
            {
                if (i == null || i.Fix != null || i.Level != IssueLevel.Warning || i.Path != "tubeKitVersion") continue;
                var m = SetVersionRx.Match(i.Message ?? "");
                if (m.Success) VersionFix(i, profile, m.Groups[1].Value);
            }
        }

        /// <summary>True when the package sells a prop or an attachment in the Hub and the Facility.</summary>
        static bool SellsPropOrAttachment(PkgDoc doc) => doc.Items.Exists(it => it.Hub != null && !TemplateModel.IsTemplateKind(it.Kind));

        /// <summary>
        /// The ID of the first gun built on a bolt action, a break action, a rolling block, or a revolver: by its sheet's
        /// kind, else by a part role of those kinds. Null when there is none.
        /// </summary>
        static string ManualGun(PkgDoc doc)
        {
            foreach (var it in doc.Items)
            {
                if (it.Firearm == null) continue;
                var sheet = TemplateSheets.Get(it.Firearm.Template, "firearm");
                var sf = sheet != null ? sheet.Firearm : null;
                if (sf != null && TemplateSheets.Manual(TemplateSheets.GunKind(sf.Class, sf.Action, sf.Kind))) return it.Id;
                foreach (var part in it.Firearm.Parts)
                    if (part.Role != null && Array.IndexOf(ActionRoleNames, part.Role) >= 0) return it.Id;
            }
            return null;
        }

        /// <summary>Build, then write the package into folder when there are no errors.</summary>
        internal static ExportResult Export(IEnumerable<GameObject> itemRoots, string folder, ExportOptions options)
        {
            var r = Build(itemRoots, options);
            if (!r.Ok || r.Build == null) return r;
            if (string.IsNullOrEmpty(folder))
            {
                r.Issues.Error("No folder was given to write the package to.");
                return r;
            }
            try
            {
                r.Build.WriteTo(folder);
                r.Folder = folder;
            }
            catch (Exception e)
            {
                r.Issues.Error("The package could not be written to " + folder + ": " + Trim(e.Message) + ". Close anything that uses the folder and try again.");
                Debug.LogException(e);
            }
            return r;
        }

        /// <summary>True when version (three numbers) is older than than. False when either is not three numbers: the profile's own check names a bad version.</summary>
        internal static bool OlderThan(string version, string than)
        {
            int[] Parse(string v)
            {
                var parts = (v ?? "").Trim().Split('.');
                if (parts.Length != 3) return null;
                var n = new int[3];
                for (int k = 0; k < 3; k++)
                    if (!int.TryParse(parts[k], NumberStyles.None, CultureInfo.InvariantCulture, out n[k])) return null;
                return n;
            }
            var a = Parse(version);
            var b = Parse(than);
            if (a == null || b == null) return false;
            for (int k = 0; k < 3; k++)
                if (a[k] != b[k]) return a[k] < b[k];
            return false;
        }

        static string Trim(string message)
        {
            return (message ?? "").Trim().TrimEnd('.');
        }

        // ------------------------------------------------------------------------------------------ the game's checks
        static readonly Regex TopPath = new Regex(@"^(materials|meshes|sounds)\[(\d+)\]");

        /// <summary>
        /// The reader's Error, Skipped, and Warnings as issues, each with the object to select. An item that already has
        /// errors from the editor's checks gets no second message from the reader: it says the same thing.
        /// </summary>
        static void GameChecks(PkgDoc seen, PkgDoc doc, List<ItemPass> passes, ExportShared shared, IssueList issues)
        {
            if (seen == null) return;
            if (seen.Error != null)
            {
                var i = issues.Error("The game cannot read the package. " + seen.Error, TopContext(seen.ErrorPath, doc, shared));
                i.Path = seen.ErrorPath;
            }
            foreach (var kv in seen.Skipped)
            {
                int idx = -1;
                if (kv.Key.StartsWith("items[", StringComparison.Ordinal))
                {
                    int end = kv.Key.IndexOf(']');
                    if (end > 6) int.TryParse(kv.Key.Substring(6, end - 6), NumberStyles.Integer, CultureInfo.InvariantCulture, out idx);
                }
                else idx = passes.FindIndex(p => p.Pkg.Id == kv.Key);
                var pass = idx >= 0 && idx < passes.Count ? passes[idx] : null;
                if (pass != null && pass.Errors > 0) continue;
                string path = PathOf(kv.Value);
                var i = issues.Error("The game skips this item. " + kv.Value, pass != null ? pass.Resolve(path) : null, pass != null ? pass.Id : kv.Key);
                if (idx >= 0) i.Path = "items[" + idx + "]" + (path != null ? "." + path : "");
            }
            foreach (var w in seen.Warnings)
            {
                // the definitions nothing uses: said once already, with the profile (DefinitionPass.Unused)
                if (w.StartsWith("definitions[", StringComparison.Ordinal)) continue;
                // a part's pivot the action point overrides: said once already, with the part (ItemPass.DoFirearm)
                if (w.IndexOf(".pivot: ", StringComparison.Ordinal) > 0 && w.IndexOf("firearm.parts[", StringComparison.Ordinal) >= 0) continue;
                ItemPass pass = null;
                int idx = -1;
                for (int k = 0; k < passes.Count; k++)
                {
                    string pre = passes[k].Pkg.Id + ": ";
                    if (w.StartsWith(pre, StringComparison.Ordinal) && (pass == null || pre.Length > pass.Pkg.Id.Length + 2)) { pass = passes[k]; idx = k; }
                }
                string rest = pass != null ? w.Substring(pass.Pkg.Id.Length + 2) : w;
                string path = PathOf(rest);
                // format 9: a material's field that does not apply, on the material
                var context = pass != null ? pass.Resolve(path) : TopContext(path, doc, shared);
                var i = issues.Warning("The game's check: " + rest, context, pass?.Id);
                if (idx >= 0) i.Path = "items[" + idx + "]" + (path != null ? "." + path : "");
            }
        }

        /// <summary>format 8: a skin the reader skips, as an error on its TubeKit Skin, unless the editor's checks already found one</summary>
        static void SkinChecks(PkgDoc seen, List<SkinPass> passes, IssueList issues)
        {
            if (seen == null) return;
            foreach (var kv in seen.SkippedSkins)
            {
                var pass = passes.Find(p => p.Pkg.Id == kv.Key);
                if (pass == null && kv.Key.StartsWith("skins[", StringComparison.Ordinal))
                {
                    int end = kv.Key.IndexOf(']');
                    if (end > 6 && int.TryParse(kv.Key.Substring(6, end - 6), NumberStyles.Integer, CultureInfo.InvariantCulture, out int k) && k < passes.Count) pass = passes[k];
                }
                if (pass != null && pass.Errors > 0) continue;
                issues.Error("The game skips this skin. " + kv.Value, pass != null ? pass.Skin : null, pass != null ? pass.Id : kv.Key);
            }
        }

        /// <summary>the JSON path at the start of a reader message, such as nodes[1].mesh in "nodes[1].mesh: ..."</summary>
        static string PathOf(string message)
        {
            if (string.IsNullOrEmpty(message)) return null;
            int c = message.IndexOf(": ", StringComparison.Ordinal);
            if (c <= 0) return null;
            string p = message.Substring(0, c);
            return p.IndexOf(' ') >= 0 ? null : p;
        }

        static UnityEngine.Object TopContext(string path, PkgDoc doc, ExportShared shared)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var m = TopPath.Match(path);
            if (!m.Success) return null;
            int k = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            switch (m.Groups[1].Value)
            {
                case "materials":
                    if (k < doc.Materials.Count && doc.Materials[k].Id != null && shared.MaterialById.TryGetValue(doc.Materials[k].Id, out var mat)) return mat;
                    return null;
                case "meshes":
                    if (k < doc.Meshes.Count && shared.MeshContext.TryGetValue(doc.Meshes[k].Id, out var mesh)) return mesh;
                    return null;
                default:
                    if (k < doc.Sounds.Count && doc.Sounds[k].Id != null && shared.SoundContext.TryGetValue(doc.Sounds[k].Id, out var clip)) return clip;
                    return null;
            }
        }
    }
}
