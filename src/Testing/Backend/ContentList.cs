// The content listing in the game: armed only by -tubekit-content-list <folder> (tools\tubekit.py content starts the
// game with it). Once the content system is up and the Hub settled (so every mod registered its content), it lists the
// content tables once into <folder>\content.json, then quits the game (unless -tubekit-selftest-keep). Without the
// switch nothing of it runs.
//
// What it reads: Core's content tables (ContentTables.ByType: every ReferencableAsset by type, with its content ID),
// the Vendo module's shown folder names (VendoBackend.AllFolders), and the game's sound class and attachment type
// enums (the names Levels and Items accept). Where an ID comes from: a content ID's module, "footlong.*" the game, a
// TubeKit mod's content module that mod, anything else an installed mod (by its module name).
//
// Custom campaigns' loot and enemies (CampaignContentList): the game's loot assets, item sources, loot tables, Facility
// levels with their loot table and enemy groups, enemy encounters, Sosig profiles, and profile pools.
//
// Rounds, magazines, and guns (ContentArms): every RoundTypeDef (caliber) and RoundContainerTypeDef (magazine fit) in
// the tables, and per ItemDef its ItemRoundDef, ItemRoundContainerDef, and ItemFirearmDef. Their references are read as
// the IDs they hold (the private ExternalReference fields), never resolved through the game, so a missing one is a note
// in "problems", not a logged error. A magazine's own container kind comes from its definition.
//
// Gloves: each item whose ItemWearableDef is of the glove slot is "kind": "gloves", and "template" says whether a glove
// skin can be made from it: by its definition (GloveTemplates.NotAGlove), then, with the prefabs read, by its worn
// gloves (GloveTemplates.CheckWorn: a skin replaces the maps of the game's standard shader, so gloves drawn by another
// shader, such as the Slime gloves of game build v200609 on Shader Graphs/Slime, cannot be a template, and
// "templateWhy" says so).
//
// A level's spawns (ContentListSpawns): every item's size from its prefab, after the template pass, and each Sosig
// profile's shown name, family, role, and flags.
//
// Which items can be templates: each round, magazine, and gun is checked by the run time's own code. The definition by
// TemplateDefs.NotATemplate while the tables are read, then (unless -tubekit-content-no-prefabs) the prefab of every gun
// and of every item whose definition passed, loaded through the content system a few at a time and released, by
// TemplateSheetRead.PrefabProblem. The gun's class comes from that prefab too. Without the prefabs, "template" is
// written only where the definition already says no, and a gun's class only when the game had its prefab loaded.
//
// Game side (v200596): ReferencableAsset.RefId, ItemDef, SceneDef (Name), ItemSpawnerFolder, MountTypeDef and
// AttachmentFeatureDef (DisplayName), SurfaceMaterialDef, GameModeDef, AudioTailClass, AudioReverbClass,
// AudioAmbianceClass, Attachment.AttachmentType, RoundTypeDef, RoundContainerTypeDef (DisplayName, Type),
// ItemRoundDef._parentType, ItemRoundContainerDef._type, _compatibleRoundTypes, Capacity, CapacityType,
// ItemFirearmDef._roundTypes, _compatibleContainers, Action, ContentLoadManager.ExtRefRemaps and AssetsByGuid
// (LoadedObject), FirearmBase.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed class ContentList : MonoBehaviour
    {
        internal const string Arg = "-tubekit-content-list";
        internal const string FileName = "content.json";
        internal const string NoPrefabsArg = "-tubekit-content-no-prefabs";
        /// <summary>tubekit.py content --sounds: the game started with sound, and its sounds listed too (SoundList)</summary>
        internal const string SoundsArg = "-tubekit-content-sounds";
        static bool sounds;
        const int Window = 8;                  // prefabs loading at once
        const float OneLimit = 30f, AllLimit = 900f;
        static ContentList instance;
        string folder;
        bool prefabs;

        /// <summary>from SelfTestBoot: arms the listing when the command line asks for it. True when armed</summary>
        internal static bool Arm()
        {
            if (instance != null) return true;
            if (!TubeGame.HasArg(Arg)) return false;
            string folder = TubeGame.ArgValue(Arg);
            if (string.IsNullOrEmpty(folder) || folder.StartsWith("-"))
            {
                KitLog.Warning($"content listing not started: {Arg} needs a folder");
                return false;
            }
            try
            {
                folder = Path.GetFullPath(folder);
                Directory.CreateDirectory(folder);
                var old = Path.Combine(folder, FileName);
                if (File.Exists(old)) File.Delete(old);
            }
            catch (Exception e)
            {
                KitLog.Warning($"content listing not started: {folder} cannot be written ({e.Message})");
                return false;
            }
            Application.runInBackground = true;
            var go = new GameObject("TubeKit content listing");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            instance = go.AddComponent<ContentList>();
            instance.folder = folder;
            instance.prefabs = !TubeGame.HasArg(NoPrefabsArg);
            sounds = TubeGame.HasArg(SoundsArg);
            KitLog.Info("content listing armed: " + folder + (instance.prefabs ? "" : " (prefabs not read)") + (sounds ? " (sounds listed)" : ""));
            return true;
        }

        void Start() => StartCoroutine(Run());

        IEnumerator Run()
        {
            float t0 = Time.realtimeSinceStartup, since = -1f;
            // the content system up and the Hub settled for 3 s: every mod has registered by then. At most 10 minutes
            while (Time.realtimeSinceStartup - t0 < 600f)
            {
                bool ready = TubeGame.IsContentReady && Settled();
                if (ready) { if (since < 0) since = Time.realtimeSinceStartup; if (Time.realtimeSinceStartup - since >= 3f) break; }
                else since = -1f;
                // the game pauses itself when its window loses focus: a listing in the background still goes on
                try { if (!Application.isFocused && SelfTestGame.IsPaused() && !SelfTestGame.Transitioning()) SelfTestGame.ForceUnpause(); }
                catch (Exception) { }
                yield return new WaitForSecondsRealtime(0.5f);
            }
            if (!TubeGame.IsContentReady) KitLog.Warning("content listing: the content system never came up. The list holds what there is.");
            var info = TubeGame.Info;
            var file = new ContentListFile(TubeKitInfo.Version, info.RetubedVersion, info.GameBuild, info.UnityVersion);
            var checks = new List<Check>();
            ContentArms arms = null;
            try { arms = Collect(file, checks); }
            catch (Exception e)
            {
                KitLog.Error("content listing: the content tables are not as TubeKit knows them: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
            }
            if (arms != null && prefabs && checks.Count > 0) yield return Prefabs(file, arms, checks);
            // every item's size, for the boxes of placed items in a level (ContentListSpawns)
            if (prefabs) yield return ContentListSpawns.ItemBounds(file);
            if (arms != null)
            {
                try { arms.WriteTo(file); }
                catch (Exception e) { file.AddProblem("rounds, magazines, and guns could not be listed: " + e.GetType().Name + ": " + e.Message); }
            }
            string path = Path.Combine(folder, FileName);
            if (file.Write(path)) KitLog.Message($"content listing: {file.Count} IDs written to {path}");
            else KitLog.Error("content listing: " + path + " could not be written");
            if (SelfTestArgs.KeepOpen) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        static bool Settled()
        {
            try { return SelfTestGame.Settled() && SelfTestGame.InHub(); }
            catch (Exception) { return true; }
        }

        static readonly Dictionary<Type, string> Kinds = new Dictionary<Type, string>();

        [MethodImpl(MethodImplOptions.NoInlining)]
        static ContentArms Collect(ContentListFile file, List<Check> checks)
        {
            var modules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in TubeMod.All) modules[m.ContentModule] = m.Name;
            Kinds[typeof(ItemDef)] = "items";
            Kinds[typeof(SceneDef)] = "levels";
            Kinds[typeof(MountTypeDef)] = "mounts";
            Kinds[typeof(SurfaceMaterialDef)] = "surfaces";
            Kinds[typeof(AttachmentFeatureDef)] = "attachment-features";
            Kinds[typeof(GameModeDef)] = "game-modes";
            foreach (var kv in ContentTables.ByType)
            {
                if (kv.Key == null || kv.Value == null) continue;
                file.AddType(kv.Key.FullName, kv.Value.Count);
                if (!Kinds.TryGetValue(kv.Key, out var kind)) continue;
                foreach (var a in kv.Value)
                {
                    string id = IdOf(a);
                    if (id != null) file.Add(kind, id, NameOf(a), ContentListFile.SourceOf(id, modules));
                }
            }
            try { MuzzleTypes(file); }
            catch (Exception e) { file.AddProblem("which mount types are a muzzle's could not be read: " + e.GetType().Name + ": " + e.Message); }
            try
            {
                foreach (var f in VendoBackend.AllFolders())
                    file.Add("vendo-folders", f.Id, f.Name, ContentListFile.SourceOf(f.Id, modules), f.Parent ?? "");
            }
            catch (Exception e) { KitLog.Warning("content listing: the VendO's folders could not be read: " + e.Message); }
            Enums(file, "sound-classes", typeof(AudioTailClass), "tail");
            Enums(file, "sound-classes", typeof(AudioReverbClass), "reverb");
            Enums(file, "sound-classes", typeof(AudioAmbianceClass), "ambiance");
            Enums(file, "attachment-types", typeof(Attachment.AttachmentType), null);
            Enums(file, "sound-surfaces", typeof(AudioSurfaceType), null);
            try { CampaignContentList.Collect(file, id => ContentListFile.SourceOf(id, modules)); }
            catch (Exception e)
            {
                file.AddProblem("the names of campaigns' loot and enemies could not be listed: " + e.GetType().Name + ": " + e.Message);
                KitLog.Warning("content listing: the names of campaigns' loot and enemies could not be listed: " + e.Message);
            }
            // the Sosig profiles' names, families, roles, and flags, for a level's enemies (ContentListSpawns)
            try { ContentListSpawns.Profiles(file); }
            catch (Exception e) { file.AddProblem("the Sosig profiles' names and flags could not be listed: " + e.GetType().Name + ": " + e.Message); }
            try { if (sounds) SoundList.Collect(file); }
            catch (Exception e)
            {
                file.AddProblem("the game's sounds could not be listed: " + e.GetType().Name + ": " + e.Message);
                KitLog.Warning("content listing: the game's sounds could not be listed: " + e.Message);
            }
            try { return Arms(file, modules, checks); }
            catch (Exception e)
            {
                file.AddProblem("rounds, magazines, and guns could not be listed: " + e.GetType().Name + ": " + e.Message);
                KitLog.Warning("content listing: rounds, magazines, and guns could not be listed: " + e.Message);
                return null;
            }
        }

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        static FieldInfo FieldOf(Type t, string name)
        {
            try { return t.GetField(name, Any); } catch (Exception) { return null; }
        }

        /// <summary>
        /// the same reading for SelfTestArms (ArmsCatalogGame): calibers, fits, and every item's round, magazine, and gun
        /// data, without the prefab pass. The file only collects the notes
        /// </summary>
        internal static ContentArms ReadArms(ContentListFile file, Dictionary<string, string> modules) =>
            Arms(file, modules, new List<Check>());

        [MethodImpl(MethodImplOptions.NoInlining)]
        static ContentArms Arms(ContentListFile file, Dictionary<string, string> modules, List<Check> checks)
        {
            var arms = new ContentArms(Remaps(file));
            var byType = ContentTables.ByType;
            if (byType.TryGetValue(typeof(RoundTypeDef), out var cals) && cals != null)
                foreach (var a in cals)
                {
                    string id = IdOf(a);
                    if (id != null) arms.AddCaliber(id, NameOf(a), ContentListFile.SourceOf(id, modules));
                }
            else file.AddProblem("the content tables hold no calibers (RoundTypeDef)");
            if (byType.TryGetValue(typeof(RoundContainerTypeDef), out var types) && types != null)
                foreach (var a in types)
                {
                    string id = IdOf(a);
                    if (id == null) continue;
                    string container = null;
                    try { if (a is RoundContainerTypeDef t) container = t.Type.ToString(); } catch (Exception) { }
                    arms.AddFit(id, NameOf(a), ContentListFile.SourceOf(id, modules), container);
                }
            else file.AddProblem("the content tables hold no magazine fits (RoundContainerTypeDef)");

            var r = new Readers(file, checks);
            if (byType.TryGetValue(typeof(ItemDef), out var items) && items != null)
                foreach (var a in items)
                {
                    string id = IdOf(a);
                    if (id == null || !(a is ItemDef item)) continue;
                    try { r.Read(arms, item, id); }
                    catch (Exception e) { arms.Problem($"{id}: its round, magazine, or gun data could not be read ({e.GetType().Name}: {e.Message})"); }
                }
            return arms;
        }

        // ------------------------------------------------------------------------------------------------ templates
        /// <summary>an item whose prefab the listing reads: a gun (for its class), or an item whose definition passed</summary>
        sealed class Check
        {
            internal string Id, Asked;
            internal ItemDef Def;
            internal ItemKind Kind;
            internal bool DefinitionOk;
            internal object Request;
            internal float Started;
        }

        /// <summary>the definition's check, while the tables are read. Never throws</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void CheckDefinition(ContentArms arms, List<Check> checks, ItemDef item, string id)
        {
            try
            {
                var kind = TemplateSheetRead.KindOf(item);
                if (kind == null || kind.Value == ItemKind.Melee || kind.Value == ItemKind.MuzzleDevice) return;
                string asked = VendoMath.Tail(id);
                string why = TemplateDefs.NotATemplate(item, kind.Value, asked);
                if (why != null) arms.SetTemplate(id, false, why);
                if (why == null || kind.Value == ItemKind.FirearmFromTemplate)
                    checks.Add(new Check { Id = id, Asked = asked, Def = item, Kind = kind.Value, DefinitionOk = why == null });
            }
            catch (Exception e) { arms.Problem($"{id}: whether it can be a template could not be read ({e.GetType().Name}: {e.Message})"); }
        }

        /// <summary>the prefabs, a few at a time: each checked as the run time checks it, then released</summary>
        IEnumerator Prefabs(ContentListFile file, ContentArms arms, List<Check> checks)
        {
            float t0 = Time.realtimeSinceStartup;
            KitLog.Info($"content listing: reading {checks.Count} prefabs to tell which items can be templates");
            var flying = new List<Check>();
            int next = 0, read = 0;
            while ((next < checks.Count || flying.Count > 0) && Time.realtimeSinceStartup - t0 < AllLimit)
            {
                while (flying.Count < Window && next < checks.Count)
                {
                    var c = checks[next++];
                    if (Begin(c, arms)) { c.Started = Time.realtimeSinceStartup; flying.Add(c); }
                }
                for (int i = flying.Count - 1; i >= 0; i--)
                {
                    var c = flying[i];
                    bool done = Completed(c.Request);
                    if (!done && Time.realtimeSinceStartup - c.Started < OneLimit) continue;
                    flying.RemoveAt(i);
                    if (done) { Finish(c, arms, file); read++; }
                    else arms.Problem($"{c.Id}: its prefab did not load in {OneLimit:0} s, so whether it can be a template is not known");
                }
                yield return null;
            }
            foreach (var c in flying) arms.Problem($"{c.Id}: its prefab did not load in time, so whether it can be a template is not known");
            if (next < checks.Count) arms.Problem($"{checks.Count - next} prefabs were not read: the listing stopped after {AllLimit:0} s");
            file.PrefabsRead = read;
            file.PrefabSeconds = Time.realtimeSinceStartup - t0;
            KitLog.Info($"content listing: {read} prefabs read in {file.PrefabSeconds:0.0} s");
        }

        static bool Begin(Check c, ContentArms arms)
        {
            try
            {
                c.Request = c.Kind == ItemKind.Gloves ? WornAsync(c.Def) : TemplateCopy.LoadAsync(c.Def);
                if (c.Request != null) return true;
            }
            catch (Exception e) { arms.Problem($"{c.Id}: its prefab could not be loaded ({e.GetType().Name}: {e.Message})"); return false; }
            arms.Problem(c.Id + ": its prefab could not be loaded");
            return false;
        }

        /// <summary>a glove item's worn gloves, loaded as the game's GloveSwitcher loads them (ItemWearableDef.gloveWornPrefab)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static object WornAsync(ItemDef def)
        {
            var w = def.GetProperty<ItemWearableDef>();
            return w != null && w.gloveWornPrefab != null ? w.gloveWornPrefab.GetHandleAsync() : null;
        }

        /// <summary>the first shader of the worn gloves' hand meshes that is not the game's standard shader, by name, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string WornShader(GameObject worn)
        {
            foreach (var smr in worn.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var m in smr.sharedMaterials)
                {
                    string n = m != null && m.shader != null ? m.shader.name : null;
                    if (n != null && n != GloveTemplates.Shader) return n;
                }
            return null;
        }

        static bool Completed(object req)
        {
            try { return TemplateCopy.Completed(req); }
            catch (Exception) { return true; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Finish(Check c, ContentArms arms, ContentListFile file)
        {
            ObjectHandle<GameObject> handle = null;
            try
            {
                handle = TemplateCopy.HandleOf(c.Request);
                var prefab = handle?.Object;
                if (prefab == null) { arms.Problem(c.Id + ": its prefab did not load, so whether it can be a template is not known"); return; }
                if (c.Kind == ItemKind.FirearmFromTemplate)
                {
                    var gun = prefab.GetComponent<FirearmBase>();
                    if (gun != null) arms.SetClass(c.Id, gun.GetType().Name);
                    try { GunMuzzle(file, c.Id, prefab); }
                    catch (Exception e) { arms.Problem($"{c.Id}: its muzzle mount could not be read ({e.GetType().Name}: {e.Message})"); }
                }
                if (!c.DefinitionOk) return;
                if (c.Kind == ItemKind.Gloves)
                {
                    string refused = GloveTemplates.CheckWorn(prefab, c.Asked);
                    if (refused == null) return;
                    string shader = WornShader(prefab);
                    file.Field("items", c.Id, "template", false);
                    file.Field("items", c.Id, "templateWhy", shader != null
                        ? "its gloves are drawn by the shader " + shader + ", which has no maps a skin can replace"
                        : refused);
                    return;
                }
                string why = TemplateSheetRead.PrefabProblem(c.Kind, c.Asked, handle);
                if (c.Kind == ItemKind.Melee || c.Kind == ItemKind.MuzzleDevice)
                {
                    if (why == null) return;
                    file.Field("items", c.Id, "template", false);
                    file.Field("items", c.Id, "templateWhy", why);
                    return;
                }
                arms.SetTemplate(c.Id, why == null, why);
            }
            catch (Exception e) { arms.Problem($"{c.Id}: its prefab could not be checked ({e.GetType().Name}: {e.Message})"); }
            finally { TemplateCopy.Release(handle); }
        }

        /// <summary>the game's ID-to-ID remaps from module manifests (an empty table when they cannot be read)</summary>
        static IDictionary<string, string> Remaps(ContentListFile file)
        {
            try
            {
                if (FieldOf(typeof(ContentLoadManager), "ExtRefRemaps")?.GetValue(null) is Dictionary<string, string> d)
                    return new Dictionary<string, string>(d, StringComparer.Ordinal);
                file.AddProblem("ContentLoadManager.ExtRefRemaps could not be read: remapped IDs count as missing");
            }
            catch (Exception e) { file.AddProblem("ContentLoadManager.ExtRefRemaps could not be read: " + e.Message); }
            return null;
        }

        /// <summary>
        /// reads one item's round, magazine, and gun definitions as IDs. The private reference fields are looked up once.
        /// When one is missing (a game update), the definition's public list is read instead and a note says so
        /// </summary>
        sealed class Readers
        {
            readonly FieldInfo roundCaliber = FieldOf(typeof(ItemRoundDef), "_parentType");
            readonly FieldInfo magFit = FieldOf(typeof(ItemRoundContainerDef), "_type");
            readonly FieldInfo magCalibers = FieldOf(typeof(ItemRoundContainerDef), "_compatibleRoundTypes");
            readonly FieldInfo gunCalibers = FieldOf(typeof(ItemFirearmDef), "_roundTypes");
            readonly FieldInfo gunFits = FieldOf(typeof(ItemFirearmDef), "_compatibleContainers");
            readonly FieldInfo loadedObject;
            readonly IDictionary byGuid;
            readonly List<Check> checks;
            readonly ContentListFile file;

            internal Readers(ContentListFile file, List<Check> checks)
            {
                this.checks = checks;
                this.file = file;
                var missing = new List<string>();
                if (roundCaliber == null) missing.Add("ItemRoundDef._parentType");
                if (magFit == null) missing.Add("ItemRoundContainerDef._type");
                if (magCalibers == null) missing.Add("ItemRoundContainerDef._compatibleRoundTypes");
                if (gunCalibers == null) missing.Add("ItemFirearmDef._roundTypes");
                if (gunFits == null) missing.Add("ItemFirearmDef._compatibleContainers");
                if (missing.Count > 0)
                    file.AddProblem("not in this game build: " + string.Join(", ", missing.ToArray()) + ". Their public properties were read instead");
                try
                {
                    byGuid = ContentTables.ByGuid;
                    var t = typeof(ContentLoadManager).GetNestedType("AssetLoadData", Any);
                    loadedObject = t != null ? FieldOf(t, "LoadedObject") : null;
                }
                catch (Exception) { byGuid = null; }
            }

            internal void Read(ContentArms arms, ItemDef item, string id)
            {
                if (item.TryGetProperty(typeof(ItemRoundDef), out var rp) && rp is ItemRoundDef round)
                    arms.AddRound(id, roundCaliber != null ? Ref<RoundTypeDef>(roundCaliber, round) : AssetId(round.ParentType));
                if (item.TryGetProperty(typeof(ItemRoundContainerDef), out var cp) && cp is ItemRoundContainerDef mag)
                {
                    string fit = magFit != null ? Ref<RoundContainerTypeDef>(magFit, mag) : AssetId(mag.Type);
                    var cals = magCalibers != null ? Refs<RoundTypeDef>(magCalibers, mag) : AssetIds(mag.CompatibleRoundTypes);
                    double capacity = double.NaN;
                    bool byLength = false;
                    try
                    {
                        capacity = mag.Capacity;
                        byLength = mag.CapacityType == TagRoundContainerCapacityType.Length;
                    }
                    catch (Exception) { }
                    arms.AddMagazine(id, fit, cals, capacity, byLength);
                    arms.SetContainer(id, TemplateFields.Get<object>(mag, "_containerType", null)?.ToString());
                }
                if (item.TryGetProperty(typeof(ItemFirearmDef), out var fp) && fp is ItemFirearmDef gun)
                {
                    string action = null;
                    try { action = gun.Action.ToString(); } catch (Exception) { }
                    arms.AddFirearm(id, GunClass(item), action,
                        gunCalibers != null ? Refs<RoundTypeDef>(gunCalibers, gun) : AssetIds(gun.RoundTypes),
                        gunFits != null ? Refs<RoundContainerTypeDef>(gunFits, gun) : AssetIds(gun.CompatibleContainers));
                }
                CheckDefinition(arms, checks, item, id);
                if (item.TryGetProperty(typeof(ItemWearableDef), out var wp) && wp is ItemWearableDef wear && wear.slot == ItemWearableDef.Slot.Gloves
                    && file.Field("items", id, "kind", "gloves"))
                {
                    string why = GloveTemplates.NotAGlove(item, VendoMath.Tail(id));
                    file.Field("items", id, "template", why == null);
                    if (why != null) file.Field("items", id, "templateWhy", why);
                    // its worn gloves, read in the prefab pass: the shader a skin needs
                    else checks.Add(new Check { Id = id, Asked = VendoMath.Tail(id), Def = item, Kind = ItemKind.Gloves, DefinitionOk = true });
                }
                // a melee item: whether it can be a template, by its definition, then by its prefab (a MeleeWeapon, no Attachment)
                if (item.HasProperty<ItemMeleeWeaponDef>() && file.Field("items", id, "kind", "melee"))
                {
                    string why = MeleeTemplates.NotMelee(item, VendoMath.Tail(id));
                    file.Field("items", id, "template", why == null);
                    if (why != null) file.Field("items", id, "templateWhy", why);
                    else checks.Add(new Check { Id = id, Asked = VendoMath.Tail(id), Def = item, Kind = ItemKind.Melee, DefinitionOk = true });
                }
                // a muzzle device: whether it can be a template, by its definition, then by its prefab (a MuzzleDevice and an Attachment)
                if (item.HasProperty<ItemMuzzleDeviceDef>() && file.Field("items", id, "kind", "muzzleDevice"))
                {
                    string why = MuzzleDeviceTemplates.NotADevice(item, VendoMath.Tail(id));
                    file.Field("items", id, "template", why == null);
                    if (why != null) file.Field("items", id, "templateWhy", why);
                    else checks.Add(new Check { Id = id, Asked = VendoMath.Tail(id), Def = item, Kind = ItemKind.MuzzleDevice, DefinitionOk = true });
                }
            }

            static string Ref<T>(FieldInfo f, object owner) where T : class, IReferencableAsset =>
                f.GetValue(owner) is ExternalReference<T> r ? r.RefId ?? "" : "";

            static List<string> Refs<T>(FieldInfo f, object owner) where T : class, IReferencableAsset
            {
                var list = new List<string>();
                if (f.GetValue(owner) is ExternalReference<T>[] refs)
                    foreach (var r in refs) list.Add(r.RefId ?? "");
                return list;
            }

            static string AssetId(ReferencableAsset a) => IdOf(a) ?? "";

            static List<string> AssetIds(IEnumerable<ReferencableAsset> assets)
            {
                var list = new List<string>();
                if (assets != null) foreach (var a in assets) list.Add(IdOf(a) ?? "");
                return list;
            }

            /// <summary>the gun component's class name, only when the game already holds the prefab loaded. Else null</summary>
            string GunClass(ItemDef item)
            {
                try
                {
                    if (byGuid == null || loadedObject == null) return null;
                    string guid = item.Prefab?.AssetGuid;
                    if (string.IsNullOrEmpty(guid) || !byGuid.Contains(guid)) return null;
                    var data = byGuid[guid];
                    if (data == null || !(loadedObject.GetValue(data) is GameObject go) || go == null) return null;
                    var gun = go.GetComponent<FirearmBase>();
                    return gun != null ? gun.GetType().Name : null;
                }
                catch (Exception) { return null; }
            }
        }

        // ------------------------------------------------------------------------------------------------ muzzle mounts
        /// <summary>
        /// format 8's muzzle mount types, for TubeKit for Unity's checkboxes: each mount type of the probe's table
        /// (MuzzleMounts.Threads and Points), and each type a muzzle device's definition names (ItemAttachmentDef._mountTypes
        /// of an item with an ItemMuzzleDeviceDef), gets "muzzle": true and its "shape", threaded or point. The guns'
        /// prefabs add the types of their muzzle mounts (GunMuzzle)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void MuzzleTypes(ContentListFile file)
        {
            if (!ContentTables.ByType.TryGetValue(typeof(MountTypeDef), out var types) || types == null) return;
            var byId = new Dictionary<string, MountTypeDef>(StringComparer.Ordinal);
            foreach (var a in types)
            {
                string id = IdOf(a);
                if (id != null && a is MountTypeDef t) byId[id] = t;
            }
            foreach (var kv in byId)
            {
                string tail = VendoMath.Tail(kv.Key);
                if (Array.IndexOf(MuzzleMounts.Threads, tail) >= 0 || Array.IndexOf(MuzzleMounts.Points, tail) >= 0) Muzzle(file, kv.Key, MuzzleMounts.ShapeOf(kv.Key, kv.Value));
            }
            var field = FieldOf(typeof(ItemAttachmentDef), "_mountTypes");
            if (field == null || !ContentTables.ByType.TryGetValue(typeof(ItemDef), out var items) || items == null) return;
            foreach (var a in items)
            {
                if (!(a is ItemDef item) || !item.HasProperty<ItemMuzzleDeviceDef>()) continue;
                if (!item.TryGetProperty<ItemAttachmentDef>(out var ad) || ad == null || !(field.GetValue(ad) is ExternalReference<MountTypeDef>[] refs)) continue;
                foreach (var r in refs)
                    if (r.RefId != null && byId.TryGetValue(r.RefId, out var t)) Muzzle(file, r.RefId, MuzzleMounts.ShapeOf(r.RefId, t));
            }
        }

        /// <summary>a gun's muzzle mount types, as "muzzleMounts" on its item (empty for none), each marked a muzzle type</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void GunMuzzle(ContentListFile file, string id, GameObject prefab)
        {
            var mount = MuzzleMounts.FirstBarrel(prefab, out _)?.muzzleAttachmentMount;
            var ids = new List<string>();
            foreach (var m in mount != null ? mount.Mounts ?? new AttachmentMount.Mount[0] : new AttachmentMount.Mount[0])
            {
                string t = MuzzleMounts.TypeId(m);
                if (t == null || ids.Contains(t)) continue;
                ids.Add(t);
                Muzzle(file, t, m.Shape == AttachmentShape.Threaded ? AttachmentShape.Threaded : AttachmentShape.Point);
            }
            file.Field("items", id, "muzzleMounts", ids);
        }

        static void Muzzle(ContentListFile file, string id, AttachmentShape? shape)
        {
            if (!shape.HasValue || !file.Field("mounts", id, "muzzle", true)) return;
            file.Field("mounts", id, "shape", shape.Value == AttachmentShape.Threaded ? "threaded" : "point");
        }

        static void Enums(ContentListFile file, string kind, Type t, string what)
        {
            foreach (var n in Enum.GetNames(t))
                file.Add(kind, what == null ? n : what + ":" + n, what == null ? n : n + " (" + what + " class)", "game");
        }

        static string IdOf(ReferencableAsset a)
        {
            try { return a != null ? a.RefId.RefId : null; } catch (Exception) { return null; }
        }

        /// <summary>the name a person reads: a level's name, a DisplayName, else the asset's own name</summary>
        static string NameOf(ReferencableAsset a)
        {
            try
            {
                if (a is SceneDef s && !string.IsNullOrEmpty(s.Name)) return s.Name;
                var p = a.GetType().GetProperty("DisplayName", BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.PropertyType == typeof(string) && p.GetValue(a) is string d && d.Length > 0) return d;
                return a.name;
            }
            catch (Exception) { return a != null ? a.name : ""; }
        }
    }
}
