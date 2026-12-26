// COPY of src\Items\Backend\PackageReader.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// Reads and checks items.json, formats 1 to 9 (docs\ITEM_PACKAGE.md). Unity-free, with Hands\HandJoints.cs for the
// joints' names:
// the offline test compiles it on .NET, and the Python reference validator (python\tubekit_py\itempkg.py) follows the
// same rules and passes the same vectors (tests\items\vectors\). Keep the two in step: a rule changed here is changed
// there.
//
// A mistake in the top level, a material, a mesh, a sound, or a definition fails the whole package. A mistake in an item
// skips only that item, and one in a skin (format 8) only that skin. Each message is "<path>: <what>." with the path in
// JSON terms, such as "nodes[1].colliders[0].size". A field a kind does not use is ignored with a warning.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    internal static class PackageReader
    {
        internal const string FormatName = "tubekit.items";
        /// <summary>the newest format this reader knows</summary>
        internal const int ReaderVersion = 10;
        internal const string MeshFile = "meshes.bin";
        internal const string NotSupported = "This kind is not supported by this TubeKit version.";

        internal static readonly string[] Kinds = { "prop", "attachment", "round", "magazine", "firearm_from_template", "gloves", "melee", "muzzleDevice" };
        /// <summary>format 2: items made from a game item of the same kind (format 7 adds gloves, format 10 melee weapons and muzzle devices)</summary>
        internal static readonly string[] TemplateKinds = { "round", "magazine", "firearm_from_template", "gloves", "melee", "muzzleDevice" };
        /// <summary>format 10: a muzzle device, made from a game muzzle device</summary>
        internal const string MuzzleDeviceKind = "muzzleDevice";
        /// <summary>format 10: a melee weapon, made from a game melee item</summary>
        internal const string MeleeKind = "melee";
        /// <summary>format 10: the version a package with a melee weapon needs</summary>
        internal const int MeleeVersion = 10;
        internal static readonly string[] MeleeHides = { "all", "none" };
        /// <summary>format 7: a glove skin, made from a game glove</summary>
        internal const string GlovesKind = "gloves";
        /// <summary>format 7: the version a package with a glove needs</summary>
        internal const int GlovesVersion = 7;
        /// <summary>format 7: the material fields of a glove's own, in this order</summary>
        internal static readonly string[] GloveMaterialFields = { "base", "normal", "packed", "color", "normalScale" };
        /// <summary>format 7: the fields of a format 1 material a glove keeps its template's for: ignored with a warning</summary>
        internal static readonly string[] GloveMaterialIgnored = { "emissionMap", "roughness", "metal", "emission", "cutout", "twoSided", "blend", "tiling", "offset" };
        /// <summary>format 8: the version a package with skins on the game's items needs</summary>
        internal const int SkinsVersion = 8;
        /// <summary>format 8: how a skin's base map meets the game's: laid over it by its alpha, or in its place</summary>
        internal static readonly string[] SkinModes = { "overlay", "replace" };
        internal const string Overlay = "overlay", Replace = "replace";
        /// <summary>format 8: the minReader a package with a game part on a node needs (an older TubeKit cannot draw it)</summary>
        internal const int GamePartsVersion = 8;
        /// <summary>format 8: the fields of a node's game part, in this order</summary>
        internal static readonly string[] GamePartFields = { "item", "part", "colliders" };
        /// <summary>format 8: the fields of a skin's material entry, in this order</summary>
        internal static readonly string[] SkinMaterialFields = { "material", "mode", "base", "normal", "packed", "color", "normalScale" };
        /// <summary>format 8: the version a gun's muzzleMounts and muzzleThreadLength and a node's mountCover need</summary>
        internal const int MuzzleMountsVersion = 8;
        /// <summary>format 8: a mount cover's word for the gun's muzzle mount (else rail:&lt;name&gt;)</summary>
        internal const string MuzzleMount = "muzzle";
        /// <summary>format 8: the fields of a node's mount cover, in this order</summary>
        internal static readonly string[] MountCoverFields = { "mount", "whileMounted" };
        /// <summary>format 8: what a mount cover's node does while something is on its mount</summary>
        internal static readonly string[] CoverStates = { "hide", "show" };
        /// <summary>format 8: the longest muzzle thread, in meters</summary>
        internal const float MaxThreadLength = 0.1f;
        /// <summary>format 8: the version a gun's hands (which hand may work each control) need</summary>
        internal const int ControlHandsVersion = 8;
        /// <summary>format 8: the controls of firearm.hands, in this order</summary>
        internal static readonly string[] HandControls = { "magazineRelease", "slideRelease", "slideLock", "carrierRelease", "safety", "selector", "actionLock", "cylinderRelease", "ejector", "hammer" };
        /// <summary>format 8: which hand may work a control: either, the left only, the right only, or none</summary>
        internal static readonly string[] HandChoices = { "both", "left", "right", "none" };
        /// <summary>format 8: the version a bound part's own motion needs</summary>
        internal const int PartMotionVersion = 8;
        internal static readonly string[] MotionTypes = { "rotation", "linear" };
        internal static readonly string[] MotionAxes = { "x", "y", "z" };
        /// <summary>format 8: the roles that take a motion of their own, and each one's positions, in this order</summary>
        internal static readonly KeyValuePair<string, string[]>[] MotionPositions =
        {
            new KeyValuePair<string, string[]>("trigger", new[] { "rest", "pulled" }),
            new KeyValuePair<string, string[]>("hammer", new[] { "down", "back" }),
            new KeyValuePair<string, string[]>("safety", new[] { "fire", "safe" }),
            new KeyValuePair<string, string[]>("selector", new[] { "safe", "semi", "burst", "auto" }),
            new KeyValuePair<string, string[]>("slideStop", new[] { "down", "up" }),
            new KeyValuePair<string, string[]>("magazineCatch", new[] { "rest", "pressed" }),
        };
        /// <summary>the largest turn (degrees) and move (meters) of a part's own motion</summary>
        internal const float MaxMotionTurn = 360f, MaxMotionMove = 0.5f;

        /// <summary>a role's positions, or null for a role that takes no motion of its own</summary>
        internal static string[] PositionsOf(string role)
        {
            foreach (var kv in MotionPositions) if (kv.Key == role) return kv.Value;
            return null;
        }
        /// <summary>kinds named for a later format: none now</summary>
        internal static readonly string[] ReservedKinds = { };
        internal static readonly string[] DefinitionKinds = { "caliber", "magazineFit", "mountType" };
        /// <summary>format 6: the version a package with lasers, sights, scopes, mounts on items, or mount types of its own needs</summary>
        internal const int PartsVersion = 6;
        /// <summary>format 6: a node's working parts, in this order</summary>
        internal static readonly string[] PartFields = { "laser", "reflex", "scope", "mount" };
        internal static readonly string[] PartRoles =
        {
            "frame", "slide", "bolt", "barrel", "trigger", "hammer", "safety", "selector", "slideStop", "magazineCatch",
            "chargingHandle", "dustCover", "stock", "recoilSpring", "extractor",
            "boltHandle", "latch", "ejector", "breechBlock", "cylinder", "crane",
            "actionLock", "pump",
        };
        /// <summary>a gun's points, and rail:&lt;name&gt;</summary>
        internal static readonly string[] PointNames = { "muzzle", "action", "well", "mainGrip", "foreGrip", "stock" };
        internal const string RailPoint = "rail:";
        /// <summary>format 4: where a magazine's root starts into the well; the path runs from it to the well point</summary>
        internal const string WellEntryPoint = "wellEntry";
        /// <summary>the fore grip points: foreGrip, the template's own, then foreGrip2 to foreGrip9, extra holds of its kind (TubeKit 1.4.0)</summary>
        internal const string ForeGripPoint = "foreGrip";
        internal const int MostForeGrips = 9;

        /// <summary>the hold an extra fore grip point names (2 to 9), else 0: foreGrip2 is 2</summary>
        internal static int ExtraForeGrip(string point)
        {
            if (point == null || point.Length != ForeGripPoint.Length + 1 || !point.StartsWith(ForeGripPoint, StringComparison.Ordinal)) return 0;
            int n = point[point.Length - 1] - '0';
            return n >= 2 && n <= MostForeGrips ? n : 0;
        }
        /// <summary>the roles the action point places: pivot does not apply to them</summary>
        internal static readonly string[] ActionRoles = { "slide", "bolt", "barrel", "breechBlock", "cylinder", "crane" };
        internal static readonly string[] MagazineHides = { "body", "all", "none" };
        internal static readonly string[] FirearmHides = { "all", "bound" };
        internal static readonly string[] ColliderSources = { "nodes", "template" };
        /// <summary>format 1 item fields a template kind does not use: ignored with a warning, in this order</summary>
        internal static readonly string[] TemplateIgnored = { "recoilMass", "drag", "angularDrag", "gravity", "kinematic", "toggles", "grab", "attachment" };
        internal static readonly string[] Roles = { "attachPoint", "mountTrigger", "muzzle", "magazine", "ejection" };
        internal static readonly string[] SoundEvents = { "attach", "detach", "impact" };
        internal static readonly string[] Blends = { "opaque", "transparent", "additive" };
        /// <summary>format 9: the version a material's lit, vertexColors, decal, and particle need</summary>
        internal const int MaterialsVersion = 9;
        /// <summary>format 9: a material's fields of format 9, in this order, and what each is in a warning</summary>
        internal static readonly string[] MaterialNineFields = { "lit", "vertexColors", "decal", "particle" };
        internal static readonly string[] MaterialNineWhat = { "a lit transparent material", "vertex colors", "a decal's draw order", "a particle material" };
        /// <summary>format 9: the highest decal draw order (the queue 2460 + order stays below the transparent queues)</summary>
        internal const int MaxDecalOrder = 30;
        /// <summary>
        /// format 9: a magazine's top round on the template's fit, and its stack's lean (degrees, at most MaxLean either
        /// way). TubeKit 1.2.0 read at most OldMaxLean and skipped a magazine past it, so a lean past it needs TubeKit 1.2.1
        /// </summary>
        internal const int TopAndLeanVersion = 9;
        internal const float MaxLean = 45f, OldMaxLean = 20f;
        /// <summary>format 9: the fields of a material's particle object, in this order</summary>
        internal static readonly string[] ParticleLookFields = { "flipbookBlending", "cameraFade" };
        internal static readonly string[] Shapes = { "box", "sphere", "capsule", "convexMesh" };
        internal static readonly string[] GrabShapes = { "point", "edge" };
        internal static readonly string[] HandSides = { "both", "left", "right" };
        internal static readonly string[] AttachmentKinds = { "laserlight", "optic", "grip", "muzzle", "other" };
        internal static readonly string[] VendoTypes = { "firearm", "magazine", "round", "attachment", "explosive", "melee", "tool", "misc" };
        internal static readonly string[] Primitives = { "sphere", "cube", "cylinder", "quad", "capsule" };
        internal static readonly string[] LightTypes = { "spot", "point" };
        internal static readonly string[] Buttons = { "secondary", "primary", "trigger" };
        internal const string Picatinny = "extref://footlong.base/1913Rail";
        /// <summary>format 3: a hand's base</summary>
        internal static readonly string[] HandBases = { PkgHand.Game, PkgHand.Rest };
        /// <summary>format 3: the version a package with hand shapes needs</summary>
        internal const int HandsVersion = 3;
        /// <summary>format 4: the version a package with top steps or rails of a gun's own needs</summary>
        internal const int StepsAndRailsVersion = 4;
        /// <summary>format 5: the version a package with items in the Hub and the Facility needs</summary>
        internal const int HubVersion = 5;
        /// <summary>format 5: the unlock levels, and the most of one resource a player can hold, and a Facility VendO</summary>
        internal const int MinUnlockLevel = 1, MaxUnlockLevel = 30, MaxPrice = 30000, FacilityWallet = 5000;
        /// <summary>format 5: hub.chip.levels' word for every campaign level with a VendO</summary>
        internal const string AllLevels = "all";
        /// <summary>format 5: the end of a warning for a mistake in the hub block</summary>
        internal const string HubLeftOut = "The item stays out of the Hub and the Facility.";
        /// <summary>format 5: hub.price's mistake on a prop or an attachment with no price (it has no template to take one from)</summary>
        internal const string PriceRequired = "is required for a prop or an attachment, with at least one of meat, mustard, and metal.";

        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");

        /// <summary>a mistake at a JSON path</summary>
        internal sealed class Mistake : Exception
        {
            internal readonly string Path;
            internal readonly string What;
            internal Mistake(string path, string what) : base(path + ": " + what) { Path = path; What = what; }
        }

        /// <summary>
        /// Reads items.json. <paramref name="fileSize"/> gives a package file's size in bytes by its relative path, or -1
        /// when it is missing (null: files are not checked). Never throws.
        /// </summary>
        internal static PkgDoc Read(string json, Func<string, long> fileSize)
        {
            var doc = new PkgDoc();
            JValue root;
            try { root = PackageJson.Parse(json); }
            catch (JsonFormatException e) { return Fail(doc, "json", e.Message); }
            try
            {
                Top(doc, root, fileSize);
            }
            catch (Mistake m) { return Fail(doc, m.Path, m.What); }
            var items = root.Get("items");
            var usedIds = new HashSet<string>(StringComparer.Ordinal);
            for (int n = 0; n < items.Items.Count; n++)
            {
                var jv = items.Items[n];
                string key = "items[" + n + "]";
                string id = null;
                if (jv.Kind == JKind.Object)
                {
                    var idv = jv.Get("id");
                    if (idv != null && idv.Kind == JKind.String && IdChars.IsMatch(idv.String)) id = idv.String;
                }
                if (id != null && !usedIds.Add(id))
                {
                    doc.Skipped.Add(new KeyValuePair<string, string>(key, "id: another item already has the id " + id + "."));
                    continue;
                }
                try
                {
                    var it = Item(doc, jv, n, fileSize);
                    if (it != null) doc.Items.Add(it);
                }
                catch (Mistake m)
                {
                    doc.Skipped.Add(new KeyValuePair<string, string>(id ?? key, m.Path + ": " + m.What));
                }
            }
            UnusedDefinitions(doc);
            Skins(doc, root, fileSize);
            return doc;
        }

        static PkgDoc Fail(PkgDoc doc, string path, string what)
        {
            doc.Error = "items.json: " + (path == "json" ? what : path + ": " + what);
            doc.ErrorPath = path;
            doc.Items.Clear();
            doc.Skipped.Clear();
            doc.Definitions.Clear();
            doc.Skins.Clear();
            doc.SkippedSkins.Clear();
            return doc;
        }

        // ------------------------------------------------------------------------------------------ format 8: skins
        /// <summary>
        /// the skins on the game's items, each read on its own: a mistake skips only that skin. A package below version 8
        /// has them ignored with one warning
        /// </summary>
        static void Skins(PkgDoc doc, JValue root, Func<string, long> fileSize)
        {
            var sv = root.Get("skins");
            if (sv == null || sv.IsNull || sv.Kind != JKind.Array) return;
            if (doc.Version < SkinsVersion)
            {
                if (sv.Items.Count > 0) doc.Warnings.Add("skins: skins need \"version\": " + SkinsVersion + " or more, so they were ignored.");
                return;
            }
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int n = 0; n < sv.Items.Count; n++)
            {
                var jv = sv.Items[n];
                string key = "skins[" + n + "]";
                string id = null;
                if (jv.Kind == JKind.Object)
                {
                    var idv = jv.Get("id");
                    if (idv != null && idv.Kind == JKind.String && IdChars.IsMatch(idv.String)) id = idv.String;
                }
                if (id != null && !used.Add(id))
                {
                    doc.SkippedSkins.Add(new KeyValuePair<string, string>(key, "id: another skin already has the id " + id + "."));
                    continue;
                }
                try { doc.Skins.Add(Skin(doc, jv, n, fileSize)); }
                catch (Mistake m) { doc.SkippedSkins.Add(new KeyValuePair<string, string>(id ?? key, m.Path + ": " + m.What)); }
            }
        }

        static PkgSkin Skin(PkgDoc doc, JValue v, int index, Func<string, long> fileSize)
        {
            if (v.Kind != JKind.Object) throw new Mistake("skin", "must be an object.");
            var idv = v.Get("id");
            if (idv == null || idv.IsNull) throw new Mistake("id", "is required.");
            if (idv.Kind != JKind.String || !IdChars.IsMatch(idv.String)) throw new Mistake("id", "must be letters, digits, and underscores.");
            var s = new PkgSkin { Index = index, Id = idv.String, Name = ReqText(v, "name", "name") };
            var items = ReqList(v, "items", "items");
            if (items.Count == 0) throw new Mistake("items", "must name at least one game item.");
            for (int k = 0; k < items.Count; k++)
            {
                string p = "items[" + k + "]";
                var e = items[k];
                if (e == null || e.Kind != JKind.String || e.String.Trim().Length == 0 || e.String.IndexOf(' ') >= 0)
                    throw new Mistake(p, "must be a game item's ID, such as G17Gen3, or its full content ID.");
                if (s.Items.Contains(e.String)) throw new Mistake(p, "the item " + e.String + " is named twice.");
                s.Items.Add(e.String);
            }
            var mats = ReqList(v, "materials", "materials");
            if (mats.Count == 0) throw new Mistake("materials", "must have at least one entry.");
            for (int k = 0; k < mats.Count; k++)
            {
                string p = "materials[" + k + "]";
                var mv = mats[k];
                Obj(mv, p);
                var m = new PkgSkinMaterial { Material = ReqText(mv, "material", p + ".material") };
                foreach (var have in s.Materials)
                    if (have.Material == m.Material) throw new Mistake(p + ".material", "another entry already names the material " + m.Material + ".");
                m.Mode = OptEnum(mv, "mode", p + ".mode", SkinModes, Overlay);
                m.Base = OptPath(mv, "base", p + ".base", ".f45t");
                m.Normal = OptPath(mv, "normal", p + ".normal", ".f45t");
                m.Packed = OptPath(mv, "packed", p + ".packed", ".f45t");
                var cv = mv.Get("color");
                if (cv != null && !cv.IsNull) m.Color = ColorValue(cv, p + ".color", 1f);
                m.NormalScale = OptNumN(mv, "normalScale", p + ".normalScale", float.MinValue, float.MaxValue, false);
                if (m.Base == null && m.Normal == null && m.Packed == null && m.Color == null && !m.NormalScale.HasValue)
                    throw new Mistake(p, "must give at least one of base, normal, packed, color, and normalScale.");
                if (fileSize != null)
                    foreach (var kv in new[] { new KeyValuePair<string, string>("base", m.Base), new KeyValuePair<string, string>("normal", m.Normal), new KeyValuePair<string, string>("packed", m.Packed) })
                        if (kv.Value != null && fileSize(kv.Value) < 0) throw new Mistake(p + "." + kv.Key, "the file " + kv.Value + " is missing.");
                if (m.Packed != null && m.Mode == Overlay)
                {
                    doc.Warnings.Add("skin " + s.Id + ": " + p + ".packed: a packed map is used only in replace mode, so it was ignored.");
                    m.Packed = null;
                }
                s.Materials.Add(m);
            }
            return s;
        }

        // ------------------------------------------------------------------------------------------ the top level
        static void Top(PkgDoc doc, JValue root, Func<string, long> fileSize)
        {
            if (root.Kind != JKind.Object) throw new Mistake("json", "the file must hold one object.");
            var fmt = root.Get("format");
            if (fmt == null || fmt.IsNull) throw new Mistake("format", "is required.");
            if (fmt.Kind != JKind.String || fmt.String != FormatName) throw new Mistake("format", "must be \"" + FormatName + "\".");
            doc.Version = ReqInt(root, "version", "version", 1, int.MaxValue);
            doc.MinReader = OptInt(root, "minReader", "minReader", 1, int.MaxValue, 1);
            if (doc.MinReader > ReaderVersion)
                throw new Mistake("minReader", "This package needs a newer TubeKit (item package format " + doc.MinReader + ").");
            doc.Producer = OptText(root, "producer", "producer") ?? "";
            doc.Source = OptText(root, "source", "source") ?? "";
            var items = root.Get("items");
            if (items == null || items.IsNull) throw new Mistake("items", "is required.");
            if (items.Kind != JKind.Array) throw new Mistake("items", "must be a list.");

            long binSize = -2;
            var mats = OptList(root, "materials", "materials");
            for (int n = 0; n < mats.Count; n++) doc.Materials.Add(Material(doc, mats[n], "materials[" + n + "]", fileSize));
            var meshes = OptList(root, "meshes", "meshes");
            if (meshes.Count > 0 && fileSize != null) binSize = fileSize(MeshFile);
            for (int n = 0; n < meshes.Count; n++) doc.Meshes.Add(Mesh(doc, meshes[n], "meshes[" + n + "]", binSize));
            var sounds = OptList(root, "sounds", "sounds");
            for (int n = 0; n < sounds.Count; n++) doc.Sounds.Add(Sound(doc, sounds[n], "sounds[" + n + "]", fileSize));
            var defs = OptList(root, "definitions", "definitions");
            if (defs.Count > 0 && doc.MinReader < 2) throw new Mistake("minReader", "must be 2 or more in a package with definitions.");
            for (int n = 0; n < defs.Count; n++) doc.Definitions.Add(Definition(doc, defs[n], "definitions[" + n + "]"));
            if (doc.Definitions.Exists(d => d.Kind == "mountType") && doc.MinReader < PartsVersion)
                throw new Mistake("minReader", "must be " + PartsVersion + " or more in a package with a mountType definition.");
            var skins = root.Get("skins");
            if (skins != null && !skins.IsNull && doc.Version >= SkinsVersion && skins.Kind != JKind.Array) throw new Mistake("skins", "must be a list.");
            if (doc.MinReader < GamePartsVersion && HasGamePart(items))
                throw new Mistake("minReader", "must be " + GamePartsVersion + " or more in a package with a game part.");
        }

        static PkgDefinition Definition(PkgDoc doc, JValue v, string p)
        {
            Obj(v, p);
            var d = new PkgDefinition { Kind = ReqEnum(v, "kind", p + ".kind", DefinitionKinds) };
            var idv = v.Get("id");
            if (idv == null || idv.IsNull) throw new Mistake(p + ".id", "is required.");
            if (idv.Kind != JKind.String || !IdChars.IsMatch(idv.String)) throw new Mistake(p + ".id", "must be letters, digits, and underscores.");
            d.Id = idv.String;
            if (doc.Definition(d.Id) != null) throw new Mistake(p + ".id", "another definition already has the id " + d.Id + ".");
            d.Name = ReqText(v, "name", p + ".name");
            d.Template = ReqText(v, "template", p + ".template");
            d.ContentId = OptContentId(v, "contentId", p + ".contentId");
            return d;
        }

        static string OptContentId(JValue o, string key, string p)
        {
            var cid = o.Get(key);
            if (cid == null || cid.IsNull) return null;
            if (cid.Kind != JKind.String || !cid.String.StartsWith("extref://", StringComparison.Ordinal) || cid.String.Length <= 9 || cid.String.IndexOf(' ') >= 0)
                throw new Mistake(p, "must be a full content ID that starts with extref://.");
            return cid.String;
        }

        static PkgMaterial Material(PkgDoc doc, JValue v, string p, Func<string, long> fileSize)
        {
            Obj(v, p);
            var m = new PkgMaterial { Id = ReqText(v, "id", p + ".id") };
            if (doc.Material(m.Id) != null) throw new Mistake(p + ".id", "another material already has the id " + m.Id + ".");
            m.Base = OptPath(v, "base", p + ".base", ".f45t");
            m.Normal = OptPath(v, "normal", p + ".normal", ".f45t");
            m.Packed = OptPath(v, "packed", p + ".packed", ".f45t");
            m.EmissionMap = OptPath(v, "emissionMap", p + ".emissionMap", ".f45t");
            m.Color = OptColor(v, "color", p + ".color", m.Color, 1f);
            m.NormalScale = OptNum(v, "normalScale", p + ".normalScale", float.MinValue, float.MaxValue, 1f);
            m.Roughness = OptNum(v, "roughness", p + ".roughness", 0f, 1f, 0.6f);
            m.Metal = OptNum(v, "metal", p + ".metal", 0f, 1f, 0f);
            m.Emission = OptColor(v, "emission", p + ".emission", m.Emission, float.MaxValue);
            m.Cutout = OptNum(v, "cutout", p + ".cutout", 0f, 1f, 0f);
            m.TwoSided = OptBool(v, "twoSided", p + ".twoSided", false);
            m.Blend = OptEnum(v, "blend", p + ".blend", Blends, "opaque");
            m.Tiling = OptVec(v, "tiling", p + ".tiling", 2, m.Tiling);
            m.Offset = OptVec(v, "offset", p + ".offset", 2, m.Offset);
            MaterialNine(doc, v, p, m);
            if (fileSize != null)
                foreach (var f in new[] { m.Base, m.Normal, m.Packed, m.EmissionMap })
                    if (f != null && fileSize(f) < 0 && m.Broken == null) m.Broken = "material " + m.Id + ": the file " + f + " is missing.";
            return m;
        }

        /// <summary>
        /// format 9: a material's lit, vertexColors, decal, and particle. Below version 9 each is ignored with a warning.
        /// A field that does not apply to the material's kind is ignored with a warning
        /// </summary>
        static void MaterialNine(PkgDoc doc, JValue v, string p, PkgMaterial m)
        {
            if (doc.Version < MaterialsVersion)
            {
                for (int k = 0; k < MaterialNineFields.Length; k++)
                {
                    var f = v.Get(MaterialNineFields[k]);
                    if (f != null && !f.IsNull)
                        doc.Warnings.Add(p + "." + MaterialNineFields[k] + ": " + MaterialNineWhat[k] + " needs \"version\": " + MaterialsVersion + " or more, so it was ignored.");
                }
                return;
            }
            m.Lit = OptBool(v, "lit", p + ".lit", false);
            m.VertexColors = OptNum(v, "vertexColors", p + ".vertexColors", 0f, 1f, 0f);
            m.Decal = OptIntN(v, "decal", p + ".decal", 0, MaxDecalOrder);
            var pv = v.Get("particle");
            if (pv != null && !pv.IsNull)
            {
                Obj(pv, p + ".particle");
                var look = new PkgParticleLook { FlipbookBlending = OptBool(pv, "flipbookBlending", p + ".particle.flipbookBlending", false) };
                var fv = pv.Get("cameraFade");
                if (fv != null && !fv.IsNull)
                {
                    var f = Vec(fv, p + ".particle.cameraFade", 2);
                    if (f[0] < 0f || f[1] <= f[0]) throw new Mistake(p + ".particle.cameraFade", "must be [near, far] in meters, 0 or more, with far beyond near.");
                    look.CameraFade = f;
                }
                m.Particle = look;
            }
            if (m.Particle != null)
            {
                if (m.Lit) { doc.Warnings.Add(p + ".lit: a particle material is never lit, so it was ignored."); m.Lit = false; }
                if (m.Decal.HasValue) { doc.Warnings.Add(p + ".decal: a particle material has no decal draw order, so it was ignored."); m.Decal = null; }
                if (m.VertexColors > 0f) { doc.Warnings.Add(p + ".vertexColors: a particle material always takes the particles' colors, so it was ignored."); m.VertexColors = 0f; }
                return;
            }
            if (m.Lit && m.Blend != "transparent") { doc.Warnings.Add(p + ".lit: only a material of blend transparent is drawn lit transparent, so it was ignored."); m.Lit = false; }
            if (m.Decal.HasValue && m.Blend == "opaque") { doc.Warnings.Add(p + ".decal: only a transparent or additive material has a decal draw order, so it was ignored."); m.Decal = null; }
            if (m.VertexColors > 0f && m.Blend != "opaque" && !m.Lit) { doc.Warnings.Add(p + ".vertexColors: a glow takes the mesh's vertex colors as they are, so it was ignored."); m.VertexColors = 0f; }
        }

        /// <summary>the bytes a mesh's sections take</summary>
        internal static long MeshBytes(int v, int i, int flags)
        {
            long n = 12L * v;
            if ((flags & 1) != 0) n += 4L * v;
            if ((flags & 2) != 0) n += 4L * v;
            if ((flags & 4) != 0) n += 8L * v;
            if ((flags & 8) != 0) n += 8L * v;
            if ((flags & 32) != 0) n += 4L * v;
            n += (long)i * ((flags & 16) != 0 ? 4 : 2);
            return n;
        }

        static PkgMesh Mesh(PkgDoc doc, JValue v, string p, long binSize)
        {
            Obj(v, p);
            var m = new PkgMesh { Id = ReqInt(v, "id", p + ".id", 0, int.MaxValue) };
            if (doc.Mesh(m.Id) != null) throw new Mistake(p + ".id", "another mesh already has the id " + m.Id + ".");
            m.Name = OptText(v, "name", p + ".name") ?? "Mesh";
            m.Off = ReqInt(v, "off", p + ".off", 0, int.MaxValue);
            if (m.Off % 16 != 0) throw new Mistake(p + ".off", "must be a multiple of 16.");
            m.Len = ReqInt(v, "len", p + ".len", 1, int.MaxValue);
            m.V = ReqInt(v, "v", p + ".v", 1, int.MaxValue);
            m.I = ReqInt(v, "i", p + ".i", 1, int.MaxValue);
            m.Flags = ReqInt(v, "flags", p + ".flags", 0, int.MaxValue);
            if ((m.Flags & 128) != 0) throw new Mistake(p + ".flags", "128 marks a skinned mesh, which format 1 does not have.");
            if (m.Flags > 127) throw new Mistake(p + ".flags", "has flags format 1 does not know.");
            if ((m.Flags & 16) == 0 && m.V > 65536) throw new Mistake(p + ".v", "more than 65,536 vertices need 32-bit indices (flag 16).");
            var sub = ReqList(v, "sub", p + ".sub");
            if (sub.Count == 0) throw new Mistake(p + ".sub", "must have at least one submesh.");
            for (int s = 0; s < sub.Count; s++)
            {
                string sp = p + ".sub[" + s + "]";
                var e = sub[s];
                if (e.Kind != JKind.Array || e.Items.Count != 2 || !IsWhole(e.Items[0]) || !IsWhole(e.Items[1]) || e.Items[0].Number < 0 || e.Items[1].Number < 0)
                    throw new Mistake(sp, "must be [first index, index count], 2 whole numbers, 0 or more.");
                int first = (int)e.Items[0].Number, count = (int)e.Items[1].Number;
                if (count == 0 || count % 3 != 0) throw new Mistake(sp, "the index count must be a multiple of 3.");
                if ((long)first + count > m.I) throw new Mistake(sp, "reaches past the mesh's " + m.I + " indices.");
                m.Sub.Add(new[] { first, count });
            }
            var b = ReqVec(v, "bounds", p + ".bounds", 6);
            for (int k = 0; k < 3; k++)
                if (b[k + 3] < b[k]) throw new Mistake(p + ".bounds", "each max must be at least its min.");
            m.Bounds = b;
            long need = MeshBytes(m.V, m.I, m.Flags);
            if (m.Len < need) throw new Mistake(p + ".len", "is " + m.Len + " bytes, and the layout needs " + need + ".");
            if (binSize == -1) m.Broken = "mesh " + m.Id + ": the file " + MeshFile + " is missing.";
            else if (binSize >= 0 && m.Off + m.Len > binSize)
                throw new Mistake(p + ".len", "off and len reach past the end of " + MeshFile + " (" + binSize + " bytes).");
            return m;
        }

        static PkgSound Sound(PkgDoc doc, JValue v, string p, Func<string, long> fileSize)
        {
            Obj(v, p);
            var s = new PkgSound { Id = ReqText(v, "id", p + ".id") };
            if (doc.Sound(s.Id) != null) throw new Mistake(p + ".id", "another sound already has the id " + s.Id + ".");
            s.File = OptPath(v, "file", p + ".file", ".wav");
            if (s.File == null) throw new Mistake(p + ".file", "is required.");
            if (fileSize != null && fileSize(s.File) < 0) s.Broken = "sound " + s.Id + ": the file " + s.File + " is missing.";
            return s;
        }

        // ------------------------------------------------------------------------------------------ items
        /// <summary>one item; null when skipped for its kind (added to Skipped here); throws a Mistake (path in the item)</summary>
        static PkgItem Item(PkgDoc doc, JValue v, int index, Func<string, long> fileSize)
        {
            if (v.Kind != JKind.Object) throw new Mistake("item", "must be an object.");
            var idv = v.Get("id");
            if (idv == null || idv.IsNull) throw new Mistake("id", "is required.");
            if (idv.Kind != JKind.String || !IdChars.IsMatch(idv.String)) throw new Mistake("id", "must be letters, digits, and underscores.");
            var it = new PkgItem { Index = index, Id = idv.String };
            var kv = v.Get("kind");
            if (kv == null || kv.IsNull) throw new Mistake("kind", "is required.");
            if (kv.Kind != JKind.String) throw new Mistake("kind", "must be text.");
            it.Kind = kv.String;
            if (Array.IndexOf(Kinds, it.Kind) < 0)
            {
                string why = Array.IndexOf(ReservedKinds, it.Kind) >= 0
                    ? "Kind " + it.Kind + " is reserved. " + NotSupported
                    : "Kind '" + it.Kind + "' is unknown. " + NotSupported;
                doc.Skipped.Add(new KeyValuePair<string, string>(it.Id, "kind: " + why));
                return null;
            }
            bool attachment = it.Kind == "attachment";
            bool template = Array.IndexOf(TemplateKinds, it.Kind) >= 0;
            bool gloves = it.Kind == GlovesKind;
            if (gloves && doc.Version < GlovesVersion) throw new Mistake("kind", "the kind gloves needs \"version\": " + GlovesVersion + " or more.");
            if (it.Kind == MeleeKind && doc.Version < MeleeVersion) throw new Mistake("kind", "the kind melee needs \"version\": " + MeleeVersion + " or more.");
            if (it.Kind == MuzzleDeviceKind && doc.Version < MeleeVersion) throw new Mistake("kind", "the kind muzzleDevice needs \"version\": " + MeleeVersion + " or more.");
            if (template && doc.Version < 2) throw new Mistake("kind", "the kind " + it.Kind + " needs \"version\": 2 or more.");
            it.ContentId = OptContentId(v, "contentId", "contentId");
            it.Name = ReqText(v, "name", "name");
            var massv = v.Get("mass");
            it.HasMass = massv != null && !massv.IsNull;
            it.Mass = OptNum(v, "mass", "mass", 0f, float.MaxValue, 1f, true);
            if (template)
            {
                // the template supplies these: each one given is ignored with a warning
                foreach (var key in TemplateIgnored)
                {
                    var fv = v.Get(key);
                    if (fv != null && !fv.IsNull) doc.Warnings.Add(it.Id + ": " + key + ": " + Unused(it.Kind));
                }
            }
            else
            {
                var rm = v.Get("recoilMass");
                if (rm != null && !rm.IsNull) it.RecoilMass = OptNum(v, "recoilMass", "recoilMass", 0f, float.MaxValue, 1f, true);
                it.Drag = OptNum(v, "drag", "drag", 0f, float.MaxValue, 0f);
                it.AngularDrag = OptNum(v, "angularDrag", "angularDrag", 0f, float.MaxValue, 0.05f);
                it.Gravity = OptBool(v, "gravity", "gravity", true);
                it.Kinematic = OptBool(v, "kinematic", "kinematic", false);
            }

            // toggles (before the nodes, which name them)
            var tl = template ? new List<JValue>() : OptList(v, "toggles", "toggles");
            var tnames = new HashSet<string>(StringComparer.Ordinal);
            for (int k = 0; k < tl.Count; k++)
            {
                string p = "toggles[" + k + "]";
                Obj(tl[k], p);
                var t = new PkgToggle { Name = ReqText(tl[k], "name", p + ".name") };
                if (!tnames.Add(t.Name)) throw new Mistake(p + ".name", "another toggle already has the name " + t.Name + ".");
                t.Button = OptEnum(tl[k], "button", p + ".button", Buttons, "secondary");
                t.On = OptBool(tl[k], "on", p + ".on", false);
                t.WhileAttached = OptBool(tl[k], "whileAttached", p + ".whileAttached", true);
                t.MaxPress = OptNum(tl[k], "maxPress", p + ".maxPress", 0f, float.MaxValue, 0.6f, true);
                t.SoundOn = ToggleSound(doc, tl[k], "soundOn", p + ".soundOn");
                t.SoundOff = ToggleSound(doc, tl[k], "soundOff", p + ".soundOff");
                it.Toggles.Add(t);
            }

            // nodes: a glove may have none (the template's pickup object as it is)
            var nodes = gloves ? OptList(v, "nodes", "nodes") : ReqList(v, "nodes", "nodes");
            if (nodes.Count == 0 && !gloves) throw new Mistake("nodes", "must have at least one node.");
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int n = 0; n < nodes.Count; n++)
            {
                var node = Node(doc, nodes[n], "nodes[" + n + "]", fileSize);
                if (!names.Add(node.Name)) throw new Mistake("nodes[" + n + "].name", "another node already has the name " + node.Name + ".");
                it.Nodes.Add(node);
            }
            var roleSeen = new Dictionary<string, int>();
            for (int n = 0; n < it.Nodes.Count; n++)
            {
                var node = it.Nodes[n];
                string p = "nodes[" + n + "]";
                if (node.Parent != null && !names.Contains(node.Parent)) throw new Mistake(p + ".parent", "no node of the item is named " + node.Parent + ".");
                // loops: walk up at most Count steps
                var cur = node;
                for (int step = 0; cur != null && cur.Parent != null; step++)
                {
                    if (step > it.Nodes.Count) throw new Mistake(p + ".parent", "the parents make a loop.");
                    cur = Find(it.Nodes, cur.Parent);
                }
                if (node.Role != null)
                {
                    if (Array.IndexOf(Roles, node.Role) < 0)
                    {
                        doc.Warnings.Add(it.Id + ": " + p + ".role: the role " + node.Role + " is unknown and was ignored.");
                        node.Role = null;
                    }
                    else
                    {
                        if (roleSeen.ContainsKey(node.Role)) throw new Mistake(p + ".role", "another node already has the role " + node.Role + ".");
                        roleSeen[node.Role] = n;
                        if ((node.Role == "attachPoint" || node.Role == "mountTrigger") && !attachment)
                            throw new Mistake(p + ".role", "the role " + node.Role + " is only for an attachment.");
                        if (node.Role == "mountTrigger" && !node.Colliders.Exists(c => c.Shape == "box"))
                            throw new Mistake(p + ".colliders", "a mountTrigger node needs a box collider.");
                    }
                }
                if (node.ShowWhen != null && template)
                {
                    doc.Warnings.Add(it.Id + ": " + p + ".showWhen: " + Unused(it.Kind));
                    node.ShowWhen = null;
                }
                if (node.ShowWhen != null && !tnames.Contains(node.ShowWhen))
                    throw new Mistake(p + ".showWhen", "no toggle of the item is named " + node.ShowWhen + ".");
                if (node.MountCover != null && doc.Version < MuzzleMountsVersion)
                {
                    doc.Warnings.Add(it.Id + ": " + p + ".mountCover: a mount cover needs \"version\": " + MuzzleMountsVersion + " or more, so it was ignored.");
                    node.MountCover = null;
                }
                else if (node.MountCover != null && it.Kind != "firearm_from_template")
                {
                    doc.Warnings.Add(it.Id + ": " + p + ".mountCover: a mount cover is only for a gun on a template, so it was ignored.");
                    node.MountCover = null;
                }
                if (node.Mesh.HasValue)
                {
                    var mesh = doc.Mesh(node.Mesh.Value);
                    if (mesh == null) throw new Mistake(p + ".mesh", "no mesh has the id " + node.Mesh.Value + ".");
                    if (mesh.Broken != null) throw new Mistake(p + ".mesh", mesh.Broken);
                    if (node.Materials.Count != mesh.Sub.Count)
                        throw new Mistake(p + ".materials", "must name one material per submesh (" + mesh.Sub.Count + ").");
                }
                else if (node.Primitive != null)
                {
                    if (node.Materials.Count != 1) throw new Mistake(p + ".materials", "must name one material per submesh (1).");
                }
                else if (node.GamePart != null)
                {
                    if (node.Materials.Count > 0)
                    {
                        doc.Warnings.Add(it.Id + ": " + p + ".materials: a game part draws with the game's own materials, so they were ignored.");
                        node.Materials.Clear();
                    }
                }
                else if (node.Materials.Count > 0)
                    doc.Warnings.Add(it.Id + ": " + p + ".materials: a node with no mesh draws nothing, so its materials were ignored.");
                for (int k = 0; k < node.Materials.Count; k++)
                {
                    var mat = doc.Material(node.Materials[k]);
                    if (mat == null) throw new Mistake(p + ".materials[" + k + "]", "no material has the id " + node.Materials[k] + ".");
                    if (mat.Broken != null) throw new Mistake(p + ".materials[" + k + "]", mat.Broken);
                }
                for (int k = 0; k < node.Colliders.Count; k++)
                {
                    var c = node.Colliders[k];
                    if (c.Mesh.HasValue)
                    {
                        var mesh = doc.Mesh(c.Mesh.Value);
                        if (mesh == null) throw new Mistake(p + ".colliders[" + k + "].mesh", "no mesh has the id " + c.Mesh.Value + ".");
                        if (mesh.Broken != null) throw new Mistake(p + ".colliders[" + k + "].mesh", mesh.Broken);
                    }
                }
            }

            if (!template)
            {
                // grabbing: missing means the defaults, null means no hand can take it
                var gv = v.Get("grab");
                if (gv == null) it.Grab = new PkgGrab();
                else if (!gv.IsNull) it.Grab = Grab(gv, "grab", names);

                // attaching
                var av = v.Get("attachment");
                if (attachment)
                {
                    if (av == null || av.IsNull) throw new Mistake("attachment", "is required for an attachment.");
                    it.Attachment = Attachment(av, "attachment");
                    for (int k = 0; k < it.Attachment.Mounts.Count; k++)
                        OwnMountType(doc, it.Attachment.Mounts[k], "attachment.mounts[" + k + "]");
                }
                else if (av != null && !av.IsNull)
                    doc.Warnings.Add(it.Id + ": attachment: a prop has no attachment part, so it was ignored.");
            }

            // lasers, sights, scopes, and mounts on nodes (format 6), after grabbing, which a laser and a ring need. A muzzle
            // device keeps a node's mount: a rail of its own
            Parts(doc, it, names, template && it.Kind != MuzzleDeviceKind, it.Kind == MuzzleDeviceKind);

            // the kind's own object
            if (it.Kind == "round") it.Round = Round(doc, v, it);
            else if (it.Kind == "magazine") it.Magazine = Magazine(doc, v, it, names);
            else if (it.Kind == "firearm_from_template") it.Firearm = Firearm(doc, v, it, names);
            else if (gloves) it.Gloves = Gloves(doc, v, it, fileSize);
            else if (it.Kind == MeleeKind) it.Melee = Melee(doc, v, it, names);
            else if (it.Kind == MuzzleDeviceKind) it.MuzzleDevice = MuzzleDevice(doc, v, it, names);

            // hand shapes (format 3)
            var hv = v.Get("handShapes");
            if (hv != null && !hv.IsNull)
            {
                if (doc.Version < HandsVersion) doc.Warnings.Add(it.Id + ": handShapes: hand shapes need \"version\": 3 or more, so they were ignored.");
                else HandShapes(doc, hv, it, template);
            }

            // sounds
            var sv = v.Get("sounds");
            if (sv != null && !sv.IsNull)
            {
                Obj(sv, "sounds");
                foreach (var f in sv.Fields)
                {
                    string p = "sounds." + f.Key;
                    if (Array.IndexOf(SoundEvents, f.Key) < 0)
                    {
                        doc.Warnings.Add(it.Id + ": " + p + ": format 1 knows attach, detach, and impact, so it was ignored.");
                        continue;
                    }
                    if (f.Value.IsNull) continue;
                    if (f.Value.Kind != JKind.String) throw new Mistake(p, "must be a sound's id.");
                    var snd = doc.Sound(f.Value.String);
                    if (snd == null) throw new Mistake(p, "no sound has the id " + f.Value.String + ".");
                    if (snd.Broken != null) throw new Mistake(p, snd.Broken);
                    it.Sounds[f.Key] = f.Value.String;
                }
            }

            // the VendO
            var vv = v.Get("vendo");
            if (vv != null && !vv.IsNull)
            {
                Obj(vv, "vendo");
                var vd = new PkgVendo
                {
                    Name = OptText(vv, "name", "vendo.name") ?? it.Name,
                    Type = OptEnum(vv, "type", "vendo.type", VendoTypes, DefaultVendoType(it.Kind)),
                    Description = OptText(vv, "description", "vendo.description") ?? "",
                    Icon = OptPath(vv, "icon", "vendo.icon", ".png"),
                };
                if (vd.Name.Length == 0) throw new Mistake("vendo.name", "must not be empty.");
                var fl = OptList(vv, "folders", "vendo.folders");
                for (int k = 0; k < fl.Count; k++)
                {
                    string fp = "vendo.folders[" + k + "]";
                    var f = fl[k];
                    if (f.Kind != JKind.String) throw new Mistake(fp, "must be text.");
                    if (!(Prefixed(f.String, "game:") || Prefixed(f.String, "item:") || Prefixed(f.String, "own:") || Prefixed(f.String, "path:")) || f.String.IndexOf('|') >= 0)
                        throw new Mistake(fp, "must be game:<id>, item:<game item id>, own:<mod folder id>, or path:<names>.");
                    vd.Folders.Add(f.String);
                }
                var rl = OptList(vv, "related", "vendo.related");
                for (int k = 0; k < rl.Count; k++)
                {
                    string rp = "vendo.related[" + k + "]";
                    if (rl[k].Kind != JKind.String || rl[k].String.Length == 0 || rl[k].String.IndexOf(' ') >= 0)
                        throw new Mistake(rp, "must be an item ID or a full content ID.");
                    vd.Related.Add(rl[k].String);
                }
                if (vd.Icon != null && fileSize != null && fileSize(vd.Icon) < 0)
                {
                    vd.IconMissing = true;
                    doc.Warnings.Add(it.Id + ": vendo.icon: the file " + vd.Icon + " is missing, so a picture is drawn from the item.");
                }
                it.Vendo = vd;
            }

            // the Hub and the Facility (format 5): a mistake here leaves only this block out, never the item
            var hubv = v.Get("hub");
            if (hubv != null && !hubv.IsNull) it.Hub = Hub(doc, hubv, it, template);
            return it;
        }

        // ------------------------------------------------------------------------------------------ format 5: the Hub
        /// <summary>
        /// the hub block, or null when it is left out: a package below version 5, an item with no VendO part, or a
        /// mistake in the block, a prop or an attachment with no price among them (each a warning, the item read as it is)
        /// </summary>
        static PkgHub Hub(PkgDoc doc, JValue hv, PkgItem it, bool template)
        {
            if (doc.Version < HubVersion)
            {
                doc.Warnings.Add(it.Id + ": hub: the Hub and the Facility need \"version\": 5 or more, so it was ignored.");
                return null;
            }
            if (it.Vendo == null)
            {
                doc.Warnings.Add(it.Id + ": hub: an item with no vendo part is in no VendO, so it was ignored.");
                return null;
            }
            var h = new PkgHub();
            try
            {
                Obj(hv, "hub");
                var pv = hv.Get("price");
                if (pv != null && !pv.IsNull)
                {
                    Obj(pv, "hub.price");
                    h.Meat = Resource(pv, "meat");
                    h.Mustard = Resource(pv, "mustard");
                    h.Metal = Resource(pv, "metal");
                }
                // a prop or an attachment has no template to take a price from
                if (!template && !h.Meat.HasValue && !h.Mustard.HasValue && !h.Metal.HasValue)
                    throw new Mistake("hub.price", PriceRequired);
                var uv = hv.Get("unlockLevel");
                if (uv != null && !uv.IsNull)
                {
                    if (!IsWhole(uv) || uv.Number < MinUnlockLevel || uv.Number > MaxUnlockLevel)
                        throw new Mistake("hub.unlockLevel", "must be a whole number from " + MinUnlockLevel + " to " + MaxUnlockLevel + ".");
                    h.UnlockLevel = (int)uv.Number;
                }
                var cv = hv.Get("chip");
                if (cv != null && !cv.IsNull)
                {
                    Obj(cv, "hub.chip");
                    var lv = cv.Get("levels");
                    if (lv != null && !lv.IsNull)
                    {
                        if (lv.Kind != JKind.Array) throw new Mistake("hub.chip.levels", "must be a list.");
                        for (int k = 0; k < lv.Items.Count; k++)
                        {
                            var e = lv.Items[k];
                            string s = e.Kind == JKind.String ? e.String : null;
                            bool ok = s != null && (s == AllLevels || IdChars.IsMatch(s)
                                                    || (s.StartsWith("extref://", StringComparison.Ordinal) && s.Length > 9 && s.IndexOf(' ') < 0));
                            if (!ok) throw new Mistake("hub.chip.levels[" + k + "]", "must be a Facility level's asset name, its full content ID, or all.");
                            if (!h.ChipLevels.Contains(s)) h.ChipLevels.Add(s);
                        }
                    }
                    var chv = cv.Get("chance");
                    if (chv != null && !chv.IsNull)
                    {
                        if (chv.Kind != JKind.Number || !(chv.Number > 0) || chv.Number > 1) throw new Mistake("hub.chip.chance", "must be above 0 and at most 1.");
                        h.ChipChance = (float)chv.Number;
                    }
                }
            }
            catch (Mistake m)
            {
                doc.Warnings.Add(it.Id + ": " + m.Path + ": " + m.What + " " + HubLeftOut);
                return null;
            }
            foreach (var kv in new[] { new KeyValuePair<string, int?>("meat", h.Meat), new KeyValuePair<string, int?>("mustard", h.Mustard), new KeyValuePair<string, int?>("metal", h.Metal) })
                if (kv.Value.HasValue && kv.Value.Value > FacilityWallet)
                    doc.Warnings.Add(it.Id + ": hub.price." + kv.Key + ": is above " + FacilityWallet + ", more than a Facility VendO holds, so the item can be bought only in the Hub.");
            if (!h.UnlockLevel.HasValue && h.ChipLevels.Count == 0)
                doc.Warnings.Add(it.Id + ": hub: it has no unlockLevel and no chip.levels, so the item can never be bought.");
            return h;
        }

        /// <summary>hub.price.(meat, mustard, metal): a whole number from 0 to the player's largest capacity, or null</summary>
        static int? Resource(JValue pv, string key)
        {
            string p = "hub.price." + key;
            var v = pv.Get(key);
            if (v == null || v.IsNull) return null;
            if (!IsWhole(v) || v.Number < 0) throw new Mistake(p, "must be a whole number, 0 or more.");
            if (v.Number > MaxPrice) throw new Mistake(p, "is above " + MaxPrice + ", more than a player can ever hold, so the item could never be bought.");
            return (int)v.Number;
        }

        static bool Prefixed(string s, string prefix) => s.StartsWith(prefix, StringComparison.Ordinal) && s.Length > prefix.Length;

        static string DefaultVendoType(string kind)
        {
            switch (kind)
            {
                case "attachment": return "attachment";
                case "round": return "round";
                case "magazine": return "magazine";
                case "firearm_from_template": return "firearm";
                case "melee": return "melee";
                case "muzzleDevice": return "attachment";
                default: return "misc";
            }
        }

        /// <summary>the warning's text for a field a template kind does not use</summary>
        static string Unused(string kind) => kind == GlovesKind ? "a glove does not use it, so it was ignored."
                                           : kind == MeleeKind ? "a melee weapon does not use it, so it was ignored."
                                           : kind == MuzzleDeviceKind ? "a muzzle device does not use it, so it was ignored."
                                           : "format 2 does not use it on a " + kind + ", so it was ignored.";

        // ------------------------------------------------------------------------------------------ format 7: gloves
        /// <summary>
        /// a glove skin: the template, a game glove by its ID, and the material's maps and values that replace the
        /// template's. A value left out is the template's. A map's file that is missing skips the item
        /// </summary>
        // ------------------------------------------------------------------------------------------ format 10: melee
        static PkgMelee Melee(PkgDoc doc, JValue v, PkgItem it, HashSet<string> names)
        {
            var mv = v.Get("melee");
            if (mv == null || mv.IsNull) throw new Mistake("melee", "is required for a melee weapon.");
            Obj(mv, "melee");
            var m = new PkgMelee { Template = ReqText(mv, "template", "melee.template") };
            bool draws = it.Nodes.Exists(Draws);
            m.HideTemplate = OptEnum(mv, "hideTemplate", "melee.hideTemplate", MeleeHides, draws ? "all" : "none");
            m.Colliders = OptEnum(mv, "colliders", "melee.colliders", ColliderSources, null);
            bool nodeColliders = m.Colliders == "nodes" || (m.Colliders == null && it.Nodes.Exists(n => n.Colliders.Count > 0));
            m.BluntDamage = OptNumN(mv, "bluntDamage", "melee.bluntDamage", 0f, float.MaxValue, false);
            var pv = mv.Get("points");
            if (pv != null && !pv.IsNull)
            {
                Obj(pv, "melee.points");
                foreach (var kv in pv.Fields)
                {
                    string q = "melee.points." + kv.Key;
                    if (kv.Key != "grip")
                    {
                        doc.Warnings.Add(it.Id + ": " + q + ": the point " + kv.Key + " is unknown, so it was ignored.");
                        continue;
                    }
                    if (kv.Value.IsNull) continue;
                    if (kv.Value.Kind != JKind.String) throw new Mistake(q, "must be a node's name.");
                    if (!names.Contains(kv.Value.String)) throw new Mistake(q, "no node of the item is named " + kv.Value.String + ".");
                    m.Grip = kv.Value.String;
                }
            }
            var bl = OptList(mv, "blades", "melee.blades");
            var seen = new HashSet<int>();
            for (int k = 0; k < bl.Count; k++)
            {
                string q = "melee.blades[" + k + "]";
                Obj(bl[k], q);
                var b = new PkgBlade { Index = ReqInt(bl[k], "index", q + ".index", 0, int.MaxValue) };
                if (!seen.Add(b.Index)) throw new Mistake(q + ".index", "another blade already has the index " + b.Index + ".");
                b.Node = OptText(bl[k], "node", q + ".node");
                if (b.Node != null && !names.Contains(b.Node)) throw new Mistake(q + ".node", "no node of the item is named " + b.Node + ".");
                b.Length = OptNumN(bl[k], "length", q + ".length", 0f, float.MaxValue, true);
                b.Width = OptNumN(bl[k], "width", q + ".width", 0f, float.MaxValue, true);
                b.Sharpness = OptNumN(bl[k], "sharpness", q + ".sharpness", 0f, float.MaxValue, false);
                b.Colliders = OptText(bl[k], "colliders", q + ".colliders");
                if (b.Colliders != null)
                {
                    var cn = Find(it.Nodes, b.Colliders);
                    if (cn == null) throw new Mistake(q + ".colliders", "no node of the item is named " + b.Colliders + ".");
                    if (!nodeColliders)
                    {
                        doc.Warnings.Add(it.Id + ": " + q + ".colliders: the item takes its template's colliders, so it was ignored.");
                        b.Colliders = null;
                    }
                    else if (!HasColliders(it.Nodes, cn)) throw new Mistake(q + ".colliders", "the node " + b.Colliders + " and the nodes under it have no colliders.");
                }
                else if (nodeColliders) throw new Mistake(q + ".colliders", "is required while the item takes its colliders from its nodes: name the node with the blade's colliders.");
                m.Blades.Add(b);
            }
            return m;
        }

        /// <summary>true when the node or a node under it has a collider</summary>
        static bool HasColliders(List<PkgNode> nodes, PkgNode node)
        {
            foreach (var n in nodes)
            {
                if (n.Colliders.Count == 0) continue;
                for (var cur = n; cur != null; cur = cur.Parent != null ? Find(nodes, cur.Parent) : null)
                    if (cur == node) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------ format 10: muzzle devices
        static PkgMuzzleDevice MuzzleDevice(PkgDoc doc, JValue v, PkgItem it, HashSet<string> names)
        {
            var mv = v.Get("muzzleDevice");
            if (mv == null || mv.IsNull) throw new Mistake("muzzleDevice", "is required for a muzzle device.");
            Obj(mv, "muzzleDevice");
            var m = new PkgMuzzleDevice { Template = ReqText(mv, "template", "muzzleDevice.template") };
            bool draws = it.Nodes.Exists(Draws);
            m.HideTemplate = OptEnum(mv, "hideTemplate", "muzzleDevice.hideTemplate", MeleeHides, draws ? "all" : "none");
            m.Colliders = OptEnum(mv, "colliders", "muzzleDevice.colliders", ColliderSources, null);
            m.Suppressed = OptBoolN(mv, "suppressed", "muzzleDevice.suppressed");
            m.FlashSuppression = OptNumN(mv, "flashSuppression", "muzzleDevice.flashSuppression", 0f, 1f, false);
            m.SmokeSuppression = OptNumN(mv, "smokeSuppression", "muzzleDevice.smokeSuppression", 0f, 1f, false);
            m.InaccuracyMOA = OptNumN(mv, "inaccuracyMOA", "muzzleDevice.inaccuracyMOA", 0f, float.MaxValue, false);
            var pv = mv.Get("points");
            if (pv != null && !pv.IsNull)
            {
                Obj(pv, "muzzleDevice.points");
                foreach (var kv in pv.Fields)
                {
                    string q = "muzzleDevice.points." + kv.Key;
                    if (kv.Key != "muzzle" && !Prefixed(kv.Key, RailPoint))
                    {
                        doc.Warnings.Add(it.Id + ": " + q + ": the point " + kv.Key + " is unknown, so it was ignored.");
                        continue;
                    }
                    if (kv.Value.IsNull) continue;
                    if (kv.Value.Kind != JKind.String) throw new Mistake(q, "must be a node's name.");
                    if (!names.Contains(kv.Value.String)) throw new Mistake(q, "no node of the item is named " + kv.Value.String + ".");
                    m.Points[kv.Key] = kv.Value.String;
                }
            }
            return m;
        }

        static PkgGloves Gloves(PkgDoc doc, JValue v, PkgItem it, Func<string, long> fileSize)
        {
            var gv = v.Get("gloves");
            if (gv == null || gv.IsNull) throw new Mistake("gloves", "is required for a glove.");
            Obj(gv, "gloves");
            var g = new PkgGloves { Template = ReqText(gv, "template", "gloves.template") };
            var mv = Need(gv, "material", "gloves.material");
            Obj(mv, "gloves.material");
            g.Base = OptPath(mv, "base", "gloves.material.base", ".f45t");
            if (g.Base == null) throw new Mistake("gloves.material.base", "is required.");
            g.Normal = OptPath(mv, "normal", "gloves.material.normal", ".f45t");
            g.Packed = OptPath(mv, "packed", "gloves.material.packed", ".f45t");
            var cv = mv.Get("color");
            if (cv != null && !cv.IsNull) g.Color = ColorValue(cv, "gloves.material.color", 1f);
            g.NormalScale = OptNumN(mv, "normalScale", "gloves.material.normalScale", float.MinValue, float.MaxValue, false);
            if (fileSize != null)
                foreach (var kv in new[] { new KeyValuePair<string, string>("base", g.Base), new KeyValuePair<string, string>("normal", g.Normal), new KeyValuePair<string, string>("packed", g.Packed) })
                    if (kv.Value != null && fileSize(kv.Value) < 0) throw new Mistake("gloves.material." + kv.Key, "the file " + kv.Value + " is missing.");
            foreach (var key in GloveMaterialIgnored)
            {
                var fv = mv.Get(key);
                if (fv != null && !fv.IsNull) doc.Warnings.Add(it.Id + ": gloves.material." + key + ": a glove keeps its template's, so it was ignored.");
            }
            return g;
        }

        // ------------------------------------------------------------------------------------------ format 2: rounds
        static PkgRound Round(PkgDoc doc, JValue v, PkgItem it)
        {
            var rv = v.Get("round");
            if (rv == null || rv.IsNull) throw new Mistake("round", "is required for a round.");
            Obj(rv, "round");
            var r = new PkgRound { Template = ReqText(rv, "template", "round.template") };
            r.Caliber = OwnRef(doc, rv, "caliber", "round.caliber", "caliber");
            r.LiveNodes = DrawnNodes(rv, "liveNodes", "round.liveNodes", it);
            r.SpentNodes = DrawnNodes(rv, "spentNodes", "round.spentNodes", it);
            if (r.LiveNodes != null && r.SpentNodes != null)
                for (int k = 0; k < r.SpentNodes.Count; k++)
                    if (r.LiveNodes.Contains(r.SpentNodes[k]))
                        throw new Mistake("round.spentNodes[" + k + "]", "the node " + r.SpentNodes[k] + " is also in liveNodes.");
            r.Projectiles = OptIntN(rv, "projectiles", "round.projectiles", 0, int.MaxValue);
            r.Velocity = OptNumN(rv, "velocity", "round.velocity", 0f, float.MaxValue, true);
            r.VelocityScale = OptNumN(rv, "velocityScale", "round.velocityScale", 0f, float.MaxValue, true);
            if (r.Velocity.HasValue && r.VelocityScale.HasValue)
                throw new Mistake("round.velocityScale", "give velocity or velocityScale, not both.");
            r.PressureScale = OptNumN(rv, "pressureScale", "round.pressureScale", 0f, float.MaxValue, true);
            r.RecoilScale = OptNumN(rv, "recoilScale", "round.recoilScale", 0f, float.MaxValue, true);
            r.Spread = OptNumN(rv, "spread", "round.spread", 0f, float.MaxValue, false);
            // MOA added to the gun's: it may be negative
            r.Inaccuracy = OptNumN(rv, "inaccuracy", "round.inaccuracy", float.MinValue, float.MaxValue, false);
            var pv = rv.Get("projectile");
            if (pv != null && !pv.IsNull)
            {
                Obj(pv, "round.projectile");
                r.Projectile = new PkgProjectile
                {
                    Mass = OptNumN(pv, "mass", "round.projectile.mass", 0f, float.MaxValue, true),
                    Diameter = OptNumN(pv, "diameter", "round.projectile.diameter", 0f, float.MaxValue, true),
                    Length = OptNumN(pv, "length", "round.projectile.length", 0f, float.MaxValue, true),
                    DamageScale = OptNumN(pv, "damageScale", "round.projectile.damageScale", 0f, float.MaxValue, true),
                    DragScale = OptNumN(pv, "dragScale", "round.projectile.dragScale", 0f, float.MaxValue, true),
                };
            }
            r.InLoot = OptBool(rv, "inLoot", "round.inLoot", false);

            // each drawn part is one mesh and one material (TubeKit bakes the node's transform into a copy of its mesh)
            for (int n = 0; n < it.Nodes.Count; n++)
            {
                var node = it.Nodes[n];
                string p = "nodes[" + n + "]";
                if (node.Mesh.HasValue && doc.Mesh(node.Mesh.Value).Sub.Count != 1)
                    throw new Mistake(p + ".mesh", "a round's node draws a mesh of one submesh, with one material.");
            }
            return r;
        }

        /// <summary>a list of node names, each a node of the item that draws, none twice; null when missing</summary>
        static List<string> DrawnNodes(JValue o, string key, string p, PkgItem it)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            if (v.Kind != JKind.Array) throw new Mistake(p, "must be a list.");
            var list = new List<string>();
            for (int k = 0; k < v.Items.Count; k++)
            {
                var e = v.Items[k];
                string q = p + "[" + k + "]";
                if (e.Kind != JKind.String) throw new Mistake(q, "must be a node's name.");
                var node = Find(it.Nodes, e.String);
                if (node == null) throw new Mistake(q, "no node of the item is named " + e.String + ".");
                if (list.Contains(e.String)) throw new Mistake(q, "names the node " + e.String + " twice.");
                if (!node.Mesh.HasValue && node.Primitive == null) throw new Mistake(q, "the node " + e.String + " draws nothing.");
                list.Add(e.String);
            }
            return list;
        }

        /// <summary>"template" (the default), or "own:&lt;id&gt;" for a definition of the package of that kind</summary>
        static string OwnRef(PkgDoc doc, JValue o, string key, string p, string defKind)
        {
            var s = OptText(o, key, p);
            if (s == null || s == "template") return "template";
            if (!s.StartsWith("own:", StringComparison.Ordinal) || !IdChars.IsMatch(s.Substring(4)))
                throw new Mistake(p, "must be template or own:<id>.");
            string id = s.Substring(4);
            var d = doc.Definition(id);
            if (d == null || d.Kind != defKind)
                throw new Mistake(p, "no " + (defKind == "caliber" ? "caliber" : "magazine fit") + " of the package's definitions has the id " + id + ".");
            return s;
        }

        static readonly Regex GameIdChars = new Regex("^[A-Za-z0-9_.-]+$");

        /// <summary>
        /// a list of "template", "own:&lt;id&gt;" (a definition of the package of that kind), or a game ID (short, or a
        /// full content ID); null when missing. An empty list is a mistake
        /// </summary>
        static List<string> RefList(PkgDoc doc, JValue o, string key, string p, string defKind)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            if (v.Kind != JKind.Array) throw new Mistake(p, "must be a list.");
            string what = defKind == "caliber" ? "caliber" : "magazine fit";
            if (v.Items.Count == 0) throw new Mistake(p, "must name at least one " + what + ", or be left out for the template's.");
            var list = new List<string>();
            for (int k = 0; k < v.Items.Count; k++)
            {
                var e = v.Items[k];
                string q = p + "[" + k + "]";
                string s = e.Kind == JKind.String ? e.String : null;
                bool ok = s != null && (s == "template"
                                        || s.StartsWith("own:", StringComparison.Ordinal)
                                        || (s.StartsWith("extref://", StringComparison.Ordinal) && s.Length > 9 && s.IndexOf(' ') < 0)
                                        || GameIdChars.IsMatch(s));
                if (!ok) throw new Mistake(q, "must be template, own:<id>, or a game " + what + "'s ID.");
                if (s.StartsWith("own:", StringComparison.Ordinal))
                {
                    string id = s.Substring(4);
                    if (!IdChars.IsMatch(id)) throw new Mistake(q, "must be template, own:<id>, or a game " + what + "'s ID.");
                    var d = doc.Definition(id);
                    if (d == null || d.Kind != defKind) throw new Mistake(q, "no " + what + " of the package's definitions has the id " + id + ".");
                }
                list.Add(s);
            }
            return list;
        }

        /// <summary>after the items: a definition nothing of the package uses is named in a warning</summary>
        static void UnusedDefinitions(PkgDoc doc)
        {
            for (int n = 0; n < doc.Definitions.Count; n++)
            {
                var d = doc.Definitions[n];
                string own = "own:" + d.Id, p = "definitions[" + n + "]: ";
                if (d.Kind == "caliber")
                {
                    if (!doc.Items.Exists(i => i.Round != null && i.Round.Caliber == own))
                        doc.Warnings.Add(p + "no round of the package has the caliber " + d.Id + ", so nothing in the game could use it.");
                    if (!doc.Items.Exists(i => i.Firearm != null && i.Firearm.Calibers != null && i.Firearm.Calibers.Contains(own)))
                        doc.Warnings.Add(p + "no firearm_from_template of the package lists the caliber " + d.Id + " in firearm.calibers, so nothing in the game could use it.");
                }
                else if (d.Kind == "mountType")
                {
                    if (!doc.Items.Exists(i => (i.Attachment != null && i.Attachment.Mounts.Contains(own))
                                               || i.Nodes.Exists(x => x.Mount != null && x.Mount.Type == own)
                                               || (i.Firearm != null && i.Firearm.Rails.Exists(r => r.Type == own))))
                        doc.Warnings.Add(p + "no attachment, mount, or rail of the package has the mount type " + d.Id + ", so nothing in the game could use it.");
                }
                else if (!doc.Items.Exists(i => i.Magazine != null && i.Magazine.Fit == own)
                         || !doc.Items.Exists(i => i.Firearm != null && i.Firearm.Fits != null && i.Firearm.Fits.Contains(own)))
                    doc.Warnings.Add(p + "the magazine fit " + d.Id + " needs a magazine of that fit and a firearm_from_template that lists it in firearm.fits, or nothing in the game could use it.");
            }
        }

        // ------------------------------------------------------------------------------------------ format 2: magazines
        static PkgMagazine Magazine(PkgDoc doc, JValue v, PkgItem it, HashSet<string> names)
        {
            var mv = v.Get("magazine");
            if (mv == null || mv.IsNull) throw new Mistake("magazine", "is required for a magazine.");
            Obj(mv, "magazine");
            var m = new PkgMagazine { Template = ReqText(mv, "template", "magazine.template") };
            m.Fit = OwnRef(doc, mv, "fit", "magazine.fit", "magazineFit");
            m.Capacity = OptIntN(mv, "capacity", "magazine.capacity", 1, int.MaxValue);
            m.VisibleRounds = OptIntN(mv, "visibleRounds", "magazine.visibleRounds", 0, m.Capacity ?? int.MaxValue);
            m.HideTemplate = Hide(mv, "hideTemplate", "magazine.hideTemplate", MagazineHides, m.HideTemplateNames, null);
            m.Follower = OptText(mv, "follower", "magazine.follower");
            if (m.Follower != null && !names.Contains(m.Follower)) throw new Mistake("magazine.follower", "no node of the item is named " + m.Follower + ".");
            m.Spring = OptBoolN(mv, "spring", "magazine.spring");
            var sv = mv.Get("stack");
            if (sv != null && !sv.IsNull)
            {
                Obj(sv, "magazine.stack");
                var st = new PkgStack
                {
                    Spacing = OptNumN(sv, "spacing", "magazine.stack.spacing", 0f, float.MaxValue, true),
                    Straight = OptNumN(sv, "straight", "magazine.stack.straight", 0f, float.MaxValue, false),
                };
                var cv = sv.Get("curveRadius");
                if (cv != null && cv.IsNull) st.Straighten = true;
                else st.CurveRadius = OptNumN(sv, "curveRadius", "magazine.stack.curveRadius", 0f, float.MaxValue, true);
                var pr = sv.Get("perRound");
                if (pr != null && !pr.IsNull)
                {
                    Obj(pr, "magazine.stack.perRound");
                    var pp = pr.Get("pos");
                    if (pp != null && !pp.IsNull) st.PerRoundPos = Vec(pp, "magazine.stack.perRound.pos", 3);
                    var rr = pr.Get("rot");
                    if (rr != null && !rr.IsNull) st.PerRoundRot = OptRot(pr, "rot", "magazine.stack.perRound.rot", new float[] { 0, 0, 0, 1 });
                }
                var tv = sv.Get("top");
                if (tv != null && !tv.IsNull)
                {
                    Obj(tv, "magazine.stack.top");
                    var tp = tv.Get("pos");
                    if (tp != null && !tp.IsNull) st.TopPos = Vec(tp, "magazine.stack.top.pos", 3);
                    var tr = tv.Get("rot");
                    if (tr != null && !tr.IsNull) st.TopRot = OptRot(tv, "rot", "magazine.stack.top.rot", new float[] { 0, 0, 0, 1 });
                    // format 9: the top round on any fit. Before it, the template's fit kept the template's top round
                    if (doc.Version >= TopAndLeanVersion) st.TopAnyFit = true;
                    else if (m.Fit == "template")
                        doc.Warnings.Add(it.Id + ": magazine.stack.top: the template's fit keeps the template's top round, so it was ignored.");
                }
                var lv = sv.Get("lean");
                if (lv != null && !lv.IsNull)
                {
                    float lean = Num(lv, "magazine.stack.lean", -MaxLean, MaxLean, false);
                    if (doc.Version < TopAndLeanVersion) doc.Warnings.Add(it.Id + ": magazine.stack.lean: a lean needs \"version\": 9 or more, so it was ignored.");
                    else st.Lean = lean;
                }
                var ts = sv.Get("topSteps");
                if (ts != null && !ts.IsNull)
                {
                    if (ts.Kind != JKind.Array || ts.Items.Count == 0) throw new Mistake("magazine.stack.topSteps", "must be a list of 1 or more numbers above 0.");
                    var steps = new float[ts.Items.Count];
                    for (int k = 0; k < steps.Length; k++) steps[k] = Num(ts.Items[k], "magazine.stack.topSteps[" + k + "]", 0f, float.MaxValue, true);
                    if (m.Capacity.HasValue && steps.Length > m.Capacity.Value - 1)
                        throw new Mistake("magazine.stack.topSteps", "has " + steps.Length + (steps.Length == 1 ? " step" : " steps") + ", and a magazine of " + m.Capacity.Value + " has " + (m.Capacity.Value - 1) + (m.Capacity.Value == 2 ? " round" : " rounds") + " below the top one.");
                    if (doc.Version < StepsAndRailsVersion) doc.Warnings.Add(it.Id + ": magazine.stack.topSteps: top steps need \"version\": 4 or more, so they were ignored.");
                    else st.TopSteps = steps;
                }
                m.Stack = st;
            }
            m.Colliders = OptEnum(mv, "colliders", "magazine.colliders", ColliderSources, null);
            m.InLoot = OptBool(mv, "inLoot", "magazine.inLoot", false);
            m.Calibers = RefList(doc, mv, "calibers", "magazine.calibers", "caliber");
            return m;
        }

        /// <summary>one of the words, or "list" with the names added; dflt when missing</summary>
        static string Hide(JValue o, string key, string p, string[] words, List<string> names, string dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            string what = "must be " + string.Join(", ", words) + ", or a list of the template's object names.";
            if (v.Kind == JKind.String)
            {
                if (Array.IndexOf(words, v.String) < 0) throw new Mistake(p, what);
                return v.String;
            }
            if (v.Kind != JKind.Array) throw new Mistake(p, what);
            for (int k = 0; k < v.Items.Count; k++)
            {
                var e = v.Items[k];
                if (e.Kind != JKind.String || e.String.Length == 0) throw new Mistake(p + "[" + k + "]", "must be an object's name.");
                names.Add(e.String);
            }
            return "list";
        }

        // ------------------------------------------------------------------------------------------ format 2: guns
        static PkgFirearm Firearm(PkgDoc doc, JValue v, PkgItem it, HashSet<string> names)
        {
            var fv = v.Get("firearm");
            if (fv == null || fv.IsNull) throw new Mistake("firearm", "is required for a firearm_from_template.");
            Obj(fv, "firearm");
            var f = new PkgFirearm { Template = ReqText(fv, "template", "firearm.template") };
            var parts = OptList(fv, "parts", "firearm.parts");
            var bound = new HashSet<string>(StringComparer.Ordinal);
            for (int k = 0; k < parts.Count; k++)
            {
                string q = "firearm.parts[" + k + "]";
                var e = parts[k];
                Obj(e, q);
                var part = new PkgPart { Part = OptText(e, "part", q + ".part"), Role = OptText(e, "role", q + ".role") };
                if (part.Part != null && part.Role != null) throw new Mistake(q, "has part and role: give one of the two.");
                if (part.Part == null && part.Role == null) throw new Mistake(q, "needs part or role.");
                if (part.Part != null && part.Part.Length == 0) throw new Mistake(q + ".part", "must not be empty.");
                if (part.Role != null && Array.IndexOf(PartRoles, part.Role) < 0)
                {
                    doc.Warnings.Add(it.Id + ": " + q + ".role: the role " + part.Role + " is unknown, so the binding was ignored.");
                    continue;
                }
                part.Node = ReqText(e, "node", q + ".node");
                if (!names.Contains(part.Node)) throw new Mistake(q + ".node", "no node of the item is named " + part.Node + ".");
                if (!bound.Add(part.Node)) throw new Mistake(q + ".node", "another binding already names the node " + part.Node + ".");
                part.Pivot = OptBool(e, "pivot", q + ".pivot", false);
                if (part.Pivot && Array.IndexOf(ActionRoles, part.Role) >= 0)
                    doc.Warnings.Add(it.Id + ": " + q + ".pivot: the action point places the " + part.Role + ", so it was ignored.");
                part.Motion = PartMotion(doc, e, it, part, q);
                f.Parts.Add(part);
            }
            f.HideTemplate = Hide(fv, "hideTemplate", "firearm.hideTemplate", FirearmHides, f.HideTemplateNames, "all");
            f.Colliders = OptEnum(fv, "colliders", "firearm.colliders", ColliderSources, null);
            var pv = fv.Get("points");
            if (pv != null && !pv.IsNull)
            {
                Obj(pv, "firearm.points");
                foreach (var kv in pv.Fields)
                {
                    string q = "firearm.points." + kv.Key;
                    bool entry = kv.Key == WellEntryPoint;
                    if (Array.IndexOf(PointNames, kv.Key) < 0 && !Prefixed(kv.Key, RailPoint) && !entry && ExtraForeGrip(kv.Key) == 0)
                    {
                        doc.Warnings.Add(it.Id + ": " + q + ": the point " + kv.Key + " is unknown, so it was ignored.");
                        continue;
                    }
                    if (kv.Value.IsNull) continue;
                    if (entry && doc.Version < StepsAndRailsVersion)
                    {
                        doc.Warnings.Add(it.Id + ": " + q + ": the point wellEntry needs \"version\": 4 or more, so it was ignored.");
                        continue;
                    }
                    if (kv.Value.Kind != JKind.String) throw new Mistake(q, "must be a node's name.");
                    if (!names.Contains(kv.Value.String)) throw new Mistake(q, "no node of the item is named " + kv.Value.String + ".");
                    f.Points[kv.Key] = kv.Value.String;
                }
            }
            // an extra hold copies the template's fore grip: without a foreGrip point there is no first to copy
            if (!f.Points.ContainsKey(ForeGripPoint))
                foreach (var key in new List<string>(f.Points.Keys))
                    if (ExtraForeGrip(key) > 0)
                    {
                        doc.Warnings.Add(it.Id + ": firearm.points." + key + ": an extra fore grip needs firearm.points.foreGrip, so it was ignored.");
                        f.Points.Remove(key);
                    }
            Rails(doc, fv, it, f, names);
            MuzzleMounts(doc, fv, it, f);
            Hands(doc, fv, it, f);
            f.SlideTravel = OptNumN(fv, "slideTravel", "firearm.slideTravel", 0f, float.MaxValue, false);
            f.RecoilFactor = OptNumN(fv, "recoilFactor", "firearm.recoilFactor", 0f, float.MaxValue, true);
            f.InaccuracyMOA = OptNumN(fv, "inaccuracyMOA", "firearm.inaccuracyMOA", 0f, float.MaxValue, false);
            f.ShotSoundFrom = OptText(fv, "shotSoundFrom", "firearm.shotSoundFrom");
            if (f.ShotSoundFrom != null && f.ShotSoundFrom.Length == 0) throw new Mistake("firearm.shotSoundFrom", "must not be empty.");
            f.KeepTags = OptBool(fv, "keepTags", "firearm.keepTags", false);
            f.Calibers = RefList(doc, fv, "calibers", "firearm.calibers", "caliber");
            f.Fits = RefList(doc, fv, "fits", "firearm.fits", "magazineFit");
            return f;
        }

        // ------------------------------------------------------------------------------------------ format 8: own motion
        /// <summary>
        /// firearm.parts[].motion: the node's own motion in place of the template part's, a turn about the node's own
        /// axis or a move along it at each of the role's positions. A position left out is 0, one the role does not have
        /// is ignored with a warning. A motion on a role that takes none, on a part bound by name, or in a package below
        /// version 8 is ignored with a warning
        /// </summary>
        static PkgMotion PartMotion(PkgDoc doc, JValue e, PkgItem it, PkgPart part, string q)
        {
            var mv = e.Get("motion");
            if (mv == null || mv.IsNull) return null;
            string p = q + ".motion";
            Obj(mv, p);
            var m = new PkgMotion { Type = ReqEnum(mv, "type", p + ".type", MotionTypes), Axis = ReqEnum(mv, "axis", p + ".axis", MotionAxes) };
            var av = Need(mv, "at", p + ".at");
            Obj(av, p + ".at");
            var names = part.Role != null ? PositionsOf(part.Role) : null;
            float max = m.Type == "rotation" ? MaxMotionTurn : MaxMotionMove;
            var at = new float[names != null ? names.Length : 0];
            var unknown = new List<string>();
            foreach (var kv in av.Fields)
            {
                float x = Num(kv.Value, p + ".at." + kv.Key, -max, max, false);
                int i = names != null ? Array.IndexOf(names, kv.Key) : -1;
                if (i >= 0) at[i] = x;
                else unknown.Add(kv.Key);
            }
            if (names == null)
            {
                doc.Warnings.Add(it.Id + ": " + p + ": " + (part.Role != null ? "the role " + part.Role + " takes no motion of its own"
                                                                               : "only a part bound by role takes a motion of its own")
                                 + ", so it was ignored.");
                return null;
            }
            foreach (var u in unknown)
                doc.Warnings.Add(it.Id + ": " + p + ".at." + u + ": the " + part.Role + " has no position " + u + ", so it was ignored.");
            if (doc.Version < PartMotionVersion)
            {
                doc.Warnings.Add(it.Id + ": " + p + ": a part's own motion needs \"version\": " + PartMotionVersion + " or more, so it was ignored.");
                return null;
            }
            m.At = at;
            return m;
        }

        // ------------------------------------------------------------------------------------------ format 4: rails
        /// <summary>firearm.rails: rails of the gun's own, each on a node with a length and a mount type</summary>
        static void Rails(PkgDoc doc, JValue fv, PkgItem it, PkgFirearm f, HashSet<string> names)
        {
            var rv = fv.Get("rails");
            if (rv == null || rv.IsNull) return;
            if (rv.Kind != JKind.Array) throw new Mistake("firearm.rails", "must be a list.");
            var nodes = new HashSet<string>(StringComparer.Ordinal);
            var named = new HashSet<string>(StringComparer.Ordinal);
            var rails = new List<PkgRail>();
            for (int k = 0; k < rv.Items.Count; k++)
            {
                string q = "firearm.rails[" + k + "]";
                var e = rv.Items[k];
                Obj(e, q);
                var r = new PkgRail { Node = ReqText(e, "node", q + ".node") };
                if (!names.Contains(r.Node)) throw new Mistake(q + ".node", "no node of the item is named " + r.Node + ".");
                if (!nodes.Add(r.Node)) throw new Mistake(q + ".node", "another rail already sits on the node " + r.Node + ".");
                r.Name = OptText(e, "name", q + ".name");
                if (r.Name != null && r.Name.Length == 0) throw new Mistake(q + ".name", "must not be empty.");
                r.Name = r.Name ?? r.Node;
                if (!named.Add(r.Name)) throw new Mistake(q + ".name", "another rail already has the name " + r.Name + ".");
                r.Length = ReqNum(e, "length", q + ".length", 0f, float.MaxValue, false);
                r.Type = OptText(e, "type", q + ".type") ?? Picatinny;
                bool ext = r.Type.StartsWith("extref://", StringComparison.Ordinal) && r.Type.Length > 9 && r.Type.IndexOf(' ') < 0;
                bool own = r.Type.StartsWith("own:", StringComparison.Ordinal) && IdChars.IsMatch(r.Type.Substring(4));
                if (!ext && !own) throw new Mistake(q + ".type", "must be a full content ID (extref://...) or own:<id>.");
                OwnMountType(doc, r.Type, q + ".type");
                rails.Add(r);
            }
            if (rails.Count == 0) return;
            if (doc.Version < StepsAndRailsVersion) doc.Warnings.Add(it.Id + ": firearm.rails: rails of a gun's own need \"version\": 4 or more, so they were ignored.");
            else f.Rails.AddRange(rails);
        }

        // ------------------------------------------------------------------------------------------ format 8: muzzle mounts
        /// <summary>
        /// firearm.muzzleMounts, the mount types the gun's muzzle takes (null: the template's, empty: none), and
        /// firearm.muzzleThreadLength. A package below version 8 has both ignored with one warning
        /// </summary>
        static void MuzzleMounts(PkgDoc doc, JValue fv, PkgItem it, PkgFirearm f)
        {
            var mv = fv.Get("muzzleMounts");
            bool hasList = mv != null && !mv.IsNull;
            List<string> list = null;
            if (hasList)
            {
                if (mv.Kind != JKind.Array) throw new Mistake("firearm.muzzleMounts", "must be a list.");
                list = new List<string>();
                for (int k = 0; k < mv.Items.Count; k++)
                {
                    string q = "firearm.muzzleMounts[" + k + "]";
                    var e = mv.Items[k];
                    if (e.Kind != JKind.String || !MountTypeName(e.String))
                        throw new Mistake(q, "must be template, a game mount type's ID, such as MuzzleThreaded_Narrow, or its full content ID.");
                    if (list.Contains(e.String)) throw new Mistake(q, "the mount type " + e.String + " is named twice.");
                    list.Add(e.String);
                }
            }
            var len = OptNumN(fv, "muzzleThreadLength", "firearm.muzzleThreadLength", 0f, MaxThreadLength, true);
            if (!hasList && !len.HasValue) return;
            if (doc.Version < MuzzleMountsVersion)
            {
                doc.Warnings.Add(it.Id + ": firearm." + (hasList ? "muzzleMounts" : "muzzleThreadLength") + ": muzzle mounts need \"version\": "
                                 + MuzzleMountsVersion + " or more, so they were ignored.");
                return;
            }
            f.MuzzleMounts = list;
            f.MuzzleThreadLength = len;
        }

        // ------------------------------------------------------------------------------------------ format 8: hands
        /// <summary>
        /// firearm.hands: for each control the gun names, which hand may work it (both, left, right, or none). A control
        /// left out or null keeps the template's. A control TubeKit does not know is ignored with a warning, so a later
        /// format may add one. A package below version 8 has the whole object ignored with one warning
        /// </summary>
        static void Hands(PkgDoc doc, JValue fv, PkgItem it, PkgFirearm f)
        {
            var hv = fv.Get("hands");
            if (hv == null || hv.IsNull) return;
            Obj(hv, "firearm.hands");
            var hands = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in hv.Fields)
            {
                string q = "firearm.hands." + kv.Key;
                if (Array.IndexOf(HandControls, kv.Key) < 0)
                {
                    doc.Warnings.Add(it.Id + ": " + q + ": TubeKit knows no control " + kv.Key + ", so it was ignored.");
                    continue;
                }
                if (kv.Value.IsNull) continue;
                if (kv.Value.Kind != JKind.String || Array.IndexOf(HandChoices, kv.Value.String) < 0)
                    throw new Mistake(q, "must be both, left, right, or none.");
                hands[kv.Key] = kv.Value.String;
            }
            if (hands.Count == 0) return;
            if (doc.Version < ControlHandsVersion)
            {
                doc.Warnings.Add(it.Id + ": firearm.hands: the hands of a gun's controls need \"version\": " + ControlHandsVersion + " or more, so they were ignored.");
                return;
            }
            f.Hands = hands;
        }

        /// <summary>a muzzle mount's name: template, a game ID of letters, digits, and underscores, or a full content ID</summary>
        static bool MountTypeName(string s) =>
            s == "template" || IdChars.IsMatch(s) || (s.StartsWith("extref://", StringComparison.Ordinal) && s.Length > 9 && s.IndexOf(' ') < 0);

        /// <summary>format 8: a node's mount cover: the mount it follows, and whether the node hides or shows while something is on it</summary>
        static PkgMountCover MountCover(JValue v, string p)
        {
            Obj(v, p);
            var mc = new PkgMountCover { Mount = OptText(v, "mount", p + ".mount") ?? MuzzleMount };
            if (mc.Mount != MuzzleMount && !Prefixed(mc.Mount, RailPoint)) throw new Mistake(p + ".mount", "must be muzzle or rail:<name>.");
            mc.WhileMounted = OptEnum(v, "whileMounted", p + ".whileMounted", CoverStates, "hide");
            return mc;
        }

        // ------------------------------------------------------------------------------------------ format 3: hand shapes
        static void HandShapes(PkgDoc doc, JValue v, PkgItem it, bool template)
        {
            if (v.Kind != JKind.Array) throw new Mistake("handShapes", "must be a list.");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int k = 0; k < v.Items.Count; k++)
            {
                string p = "handShapes[" + k + "]";
                var e = v.Items[k];
                Obj(e, p);
                var s = new PkgHandShape { GrabPoint = ReqText(e, "grabPoint", p + ".grabPoint") };
                var shape = OptText(e, "shape", p + ".shape");
                if (shape != null)
                {
                    if (shape != PkgHandShape.Main && !GameIdChars.IsMatch(shape)) throw new Mistake(p + ".shape", "must be main or a blend ID, such as TRIGGER_PRESS.");
                    s.Shape = shape;
                }
                if (!seen.Add(s.GrabPoint + "\n" + s.Shape))
                    throw new Mistake(p, "another hand shape already shapes " + s.Shape + " of the grab point " + s.GrabPoint + ".");
                s.Left = Hand(e, "left", p + ".left");
                s.Right = Hand(e, "right", p + ".right");
                if (s.Left == null && s.Right == null) throw new Mistake(p, "needs left, right, or both.");
                // a grab point of the item's own is known here; a template's is found in the game
                if (!template && (it.Grab == null || !it.Grab.Points.Exists(g => g.Name == s.GrabPoint)))
                {
                    doc.Warnings.Add(it.Id + ": " + p + ".grabPoint: no grab point of the item is named " + s.GrabPoint + ", so the shape was ignored.");
                    continue;
                }
                it.HandShapes.Add(s);
            }
        }

        internal const string JointNamesText = "palm, thumb1 to thumb4, index1 to index5, middle1 to middle5, ring1 to ring5, or little1 to little5";

        /// <summary>one hand of a hand shape, or null when it is missing</summary>
        static PkgHand Hand(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            Obj(v, p);
            var h = new PkgHand { Base = OptEnum(v, "base", p + ".base", HandBases, PkgHand.Game) };
            var jv = v.Get("joints");
            if (jv != null && !jv.IsNull)
            {
                Obj(jv, p + ".joints");
                var found = new float[HandJoints.Count][];
                foreach (var f in jv.Fields)
                {
                    string q = p + ".joints." + f.Key;
                    int i = Array.IndexOf(HandJoints.Names, f.Key);
                    if (i == HandJoints.Wrist) throw new Mistake(q, "the wrist's change goes in wrist, as a move and a turn.");
                    if (i < 0) throw new Mistake(q, "is not a joint's name: " + JointNamesText + ".");
                    found[i] = Rot(f.Value, q);
                }
                for (int i = 0; i < HandJoints.Count; i++)
                    if (found[i] != null) h.Joints.Add(new KeyValuePair<string, float[]>(HandJoints.Names[i], found[i]));
            }
            var wv = v.Get("wrist");
            if (wv != null && !wv.IsNull)
            {
                Obj(wv, p + ".wrist");
                var mv = wv.Get("move");
                if (mv != null && !mv.IsNull) h.WristMove = Vec(mv, p + ".wrist.move", 3);
                var tv = wv.Get("turn");
                if (tv != null && !tv.IsNull) h.WristTurn = Rot(tv, p + ".wrist.turn");
            }
            return h;
        }

        static PkgNode Find(List<PkgNode> nodes, string name)
        {
            foreach (var n in nodes) if (n.Name == name) return n;
            return null;
        }

        static PkgNode Node(PkgDoc doc, JValue v, string p, Func<string, long> fileSize)
        {
            Obj(v, p);
            var n = new PkgNode { Name = ReqText(v, "name", p + ".name") };
            n.Parent = OptText(v, "parent", p + ".parent");
            if (n.Parent == n.Name) throw new Mistake(p + ".parent", "a node cannot be its own parent.");
            n.Pos = OptVec(v, "pos", p + ".pos", 3, n.Pos);
            n.Rot = OptRot(v, "rot", p + ".rot", n.Rot);
            n.Scale = OptVec(v, "scale", p + ".scale", 3, n.Scale);
            for (int k = 0; k < 3; k++) if (n.Scale[k] == 0f) throw new Mistake(p + ".scale", "must have no 0.");
            var mv = v.Get("mesh");
            if (mv != null && !mv.IsNull) n.Mesh = OptInt(v, "mesh", p + ".mesh", 0, int.MaxValue, 0);
            var ml = OptList(v, "materials", p + ".materials");
            for (int k = 0; k < ml.Count; k++)
            {
                if (ml[k].Kind != JKind.String) throw new Mistake(p + ".materials[" + k + "]", "must be a material's id.");
                n.Materials.Add(ml[k].String);
            }
            var pv = v.Get("primitive");
            if (pv != null && !pv.IsNull)
            {
                n.Primitive = Enum(pv, p + ".primitive", Primitives);
                if (n.Mesh.HasValue) throw new Mistake(p + ".primitive", "a node has a mesh or a primitive, not both.");
            }
            var gv = v.Get("gamePart");
            if (gv != null && !gv.IsNull)
            {
                if (n.Mesh.HasValue || n.Primitive != null) throw new Mistake(p + ".gamePart", "a node draws a mesh of its own, a primitive, or a game part, only one.");
                n.GamePart = GamePart(gv, p + ".gamePart");
            }
            if ((n.Mesh.HasValue || n.Primitive != null) && ml.Count == 0 && (v.Get("materials") == null || v.Get("materials").IsNull))
                throw new Mistake(p + ".materials", "is required with a mesh or a primitive.");
            n.CastShadows = OptBool(v, "castShadows", p + ".castShadows", false);
            var cl = OptList(v, "colliders", p + ".colliders");
            for (int k = 0; k < cl.Count; k++) n.Colliders.Add(Collider(cl[k], p + ".colliders[" + k + "]"));
            n.Role = OptText(v, "role", p + ".role");
            n.ShowWhen = OptText(v, "showWhen", p + ".showWhen");
            var lv = v.Get("light");
            if (lv != null && !lv.IsNull) n.Light = Light(lv, p + ".light");
            var x = v.Get("laser");
            if (x != null && !x.IsNull) n.Laser = Laser(x, p + ".laser");
            x = v.Get("reflex");
            if (x != null && !x.IsNull) n.Reflex = Reflex(x, p + ".reflex", fileSize);
            x = v.Get("scope");
            if (x != null && !x.IsNull) n.Scope = Scope(x, p + ".scope", fileSize);
            x = v.Get("mount");
            if (x != null && !x.IsNull) n.Mount = Mount(x, p + ".mount");
            x = v.Get("mountCover");
            if (x != null && !x.IsNull) n.MountCover = MountCover(x, p + ".mountCover");
            return n;
        }

        // ------------------------------------------------------------------------------------------ format 8: game parts
        /// <summary>a node's game part: a game item by ID, the path of an object in its prefab ("" the whole item), and its colliders</summary>
        static PkgGamePart GamePart(JValue v, string p)
        {
            Obj(v, p);
            var g = new PkgGamePart { Item = ReqText(v, "item", p + ".item") };
            if (g.Item.Trim().Length == 0 || g.Item.IndexOf(' ') >= 0) throw new Mistake(p + ".item", "must be a game item's ID, such as G17Gen3, or its full content ID.");
            g.Part = OptText(v, "part", p + ".part") ?? "";
            if (g.Part.StartsWith("/", StringComparison.Ordinal) || g.Part.EndsWith("/", StringComparison.Ordinal) || g.Part.Contains("//"))
                throw new Mistake(p + ".part", "must be the path of an object in the item, such as Slide/Barrel, or empty for the whole item.");
            g.Colliders = OptBool(v, "colliders", p + ".colliders", false);
            return g;
        }

        /// <summary>true when a node of an item of the file has a game part (the top level's minReader rule)</summary>
        static bool HasGamePart(JValue items)
        {
            foreach (var it in items.Items)
            {
                if (it == null || it.Kind != JKind.Object) continue;
                var nodes = it.Get("nodes");
                if (nodes == null || nodes.Kind != JKind.Array) continue;
                foreach (var n in nodes.Items)
                {
                    if (n == null || n.Kind != JKind.Object) continue;
                    var g = n.Get("gamePart");
                    if (g != null && !g.IsNull) return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------ format 6: working parts
        /// <summary>a game item's ID to copy from: text that is not empty, or the default</summary>
        static string CopyFrom(JValue o, string p, string dflt)
        {
            var s = OptText(o, "copyFrom", p + ".copyFrom");
            if (s == null) return dflt;
            if (s.Length == 0 || s.IndexOf(' ') >= 0) throw new Mistake(p + ".copyFrom", "must be a game item's ID, such as " + dflt + ".");
            return s;
        }

        static string Reticle(JValue o, string p, Func<string, long> fileSize)
        {
            var r = OptPath(o, "reticle", p + ".reticle", ".f45t");
            if (r != null && fileSize != null && fileSize(r) < 0) throw new Mistake(p + ".reticle", "the file " + r + " is missing.");
            return r;
        }

        static PkgLaser Laser(JValue v, string p)
        {
            Obj(v, p);
            var l = new PkgLaser { CopyFrom = CopyFrom(v, p, "Laser_Nstar") };
            var cv = v.Get("color");
            if (cv != null && !cv.IsNull) l.Color = ColorValue(cv, p + ".color", float.MaxValue);
            l.Range = OptNumN(v, "range", p + ".range", 0f, float.MaxValue, true);
            l.On = OptBool(v, "on", p + ".on", false);
            return l;
        }

        static PkgReflex Reflex(JValue v, string p, Func<string, long> fileSize)
        {
            Obj(v, p);
            var r = new PkgReflex { CopyFrom = CopyFrom(v, p, "Reflex_MicroT2") };
            r.Holographic = OptBoolN(v, "holographic", p + ".holographic");
            r.Distance = OptNumN(v, "distance", p + ".distance", 0f, float.MaxValue, true);
            r.Reticle = Reticle(v, p, fileSize);
            r.ReticleSize = OptNum(v, "reticleSize", p + ".reticleSize", 0f, float.MaxValue, 1f, true);
            var cl = v.Get("colors");
            if (cl != null && !cl.IsNull)
            {
                if (cl.Kind != JKind.Array) throw new Mistake(p + ".colors", "must be a list.");
                if (cl.Items.Count == 0) throw new Mistake(p + ".colors", "must have at least one color, or be left out for the game sight's.");
                r.Colors = new List<float[]>();
                for (int k = 0; k < cl.Items.Count; k++) r.Colors.Add(ColorValue(cl.Items[k], p + ".colors[" + k + "]", 1f));
            }
            var bl = v.Get("brightness");
            if (bl != null && !bl.IsNull)
            {
                if (bl.Kind != JKind.Array) throw new Mistake(p + ".brightness", "must be a list.");
                if (bl.Items.Count == 0) throw new Mistake(p + ".brightness", "must have at least one step, or be left out for the game sight's.");
                r.Brightness = new List<float>();
                for (int k = 0; k < bl.Items.Count; k++) r.Brightness.Add(Num(bl.Items[k], p + ".brightness[" + k + "]", 0f, float.MaxValue, true));
            }
            return r;
        }

        static PkgScope Scope(JValue v, string p, Func<string, long> fileSize)
        {
            Obj(v, p);
            var s = new PkgScope { CopyFrom = CopyFrom(v, p, "Scope_VRZ_1_6x24mm") };
            s.Objective = OptText(v, "objective", p + ".objective");
            s.Ring = OptText(v, "ring", p + ".ring");
            var zv = v.Get("zoom");
            if (zv != null && !zv.IsNull)
            {
                s.Zoom = Vec(zv, p + ".zoom", 2);
                if (!(s.Zoom[0] > 0f)) throw new Mistake(p + ".zoom", "the lowest zoom must be above 0.");
                if (s.Zoom[1] < s.Zoom[0]) throw new Mistake(p + ".zoom", "the highest zoom must be at least the lowest.");
            }
            s.FieldOfView = OptNumN(v, "fieldOfView", p + ".fieldOfView", float.MinValue, float.MaxValue, false);
            if (s.FieldOfView.HasValue && !(s.FieldOfView.Value > 0f && s.FieldOfView.Value < 90f)) throw new Mistake(p + ".fieldOfView", "must be above 0 and below 90.");
            s.RingTurn = OptNumN(v, "ringTurn", p + ".ringTurn", float.MinValue, float.MaxValue, false);
            if (s.RingTurn.HasValue && s.RingTurn.Value == 0f) throw new Mistake(p + ".ringTurn", "must not be 0.");
            s.Reticle = Reticle(v, p, fileSize);
            s.ReticleSize = OptNum(v, "reticleSize", p + ".reticleSize", 0f, float.MaxValue, 1f, true);
            return s;
        }

        static PkgMount Mount(JValue v, string p)
        {
            Obj(v, p);
            var m = new PkgMount { Type = OptText(v, "type", p + ".type") ?? Picatinny };
            bool ext = m.Type.StartsWith("extref://", StringComparison.Ordinal) && m.Type.Length > 9 && m.Type.IndexOf(' ') < 0;
            bool own = m.Type.StartsWith("own:", StringComparison.Ordinal) && IdChars.IsMatch(m.Type.Substring(4));
            if (!ext && !own) throw new Mistake(p + ".type", "must be a full content ID (extref://...) or own:<id>.");
            m.Length = ReqNum(v, "length", p + ".length", 0f, float.MaxValue, false);
            return m;
        }

        /// <summary>format 6: own:&lt;id&gt; names a mountType definition of the package (older formats keep it, and it fits nothing)</summary>
        static void OwnMountType(PkgDoc doc, string s, string p)
        {
            if (doc.Version < PartsVersion || s == null || !s.StartsWith("own:", StringComparison.Ordinal)) return;
            string id = s.Substring(4);
            var d = doc.Definition(id);
            if (d == null || d.Kind != "mountType") throw new Mistake(p, "no mount type of the package's definitions has the id " + id + ".");
        }

        static int PartCount(PkgNode n) => (n.Laser != null ? 1 : 0) + (n.Reflex != null ? 1 : 0) + (n.Scope != null ? 1 : 0) + (n.Mount != null ? 1 : 0);

        static void ClearParts(PkgNode n) { n.Laser = null; n.Reflex = null; n.Scope = null; n.Mount = null; }

        static string FirstPart(PkgNode n) => n.Laser != null ? "laser" : n.Reflex != null ? "reflex" : n.Scope != null ? "scope" : "mount";

        static bool Draws(PkgNode n) => n.Mesh.HasValue || n.Primitive != null;

        /// <summary>
        /// the working parts' rules, which need the whole item: one part per node, one sight per item, a lens that draws,
        /// nodes that exist, a laser on an item with a grab point, a ring on an item a hand can take, and mount types the
        /// package declares. A template kind, or a package below version 6, has them ignored with a warning
        /// </summary>
        static void Parts(PkgDoc doc, PkgItem it, HashSet<string> names, bool template, bool mountsOnly = false)
        {
            int sights = 0;
            for (int n = 0; n < it.Nodes.Count; n++)
            {
                var node = it.Nodes[n];
                string p = "nodes[" + n + "]";
                if (PartCount(node) == 0) continue;
                if (template)
                {
                    doc.Warnings.Add(it.Id + ": " + p + "." + FirstPart(node) + ": lasers, sights, scopes, and mounts are for props and attachments, so it was ignored.");
                    ClearParts(node);
                    continue;
                }
                if (mountsOnly && node.Mount == null)
                {
                    doc.Warnings.Add(it.Id + ": " + p + "." + FirstPart(node) + ": a muzzle device takes only a mount of its own, so it was ignored.");
                    ClearParts(node);
                    continue;
                }
                if (doc.Version < PartsVersion)
                {
                    doc.Warnings.Add(it.Id + ": " + p + "." + FirstPart(node) + ": lasers, sights, scopes, and mounts need \"version\": " + PartsVersion + " or more, so it was ignored.");
                    ClearParts(node);
                    continue;
                }
                if (PartCount(node) > 1) throw new Mistake(p, "a node has at most one of laser, reflex, scope, and mount.");
                string part = FirstPart(node);
                if (node.Reflex != null || node.Scope != null)
                {
                    if (++sights > 1) throw new Mistake(p + "." + part, "another node already has a sight, and an item has one.");
                    if (!Draws(node)) throw new Mistake(p + "." + part, "the node draws the lens: give it a mesh or a primitive.");
                }
                var s = node.Scope;
                if (s != null)
                {
                    if (s.Objective != null)
                    {
                        if (s.Objective == node.Name) throw new Mistake(p + ".scope.objective", "must be another node than the eyepiece.");
                        var o = Find(it.Nodes, s.Objective);
                        if (o == null) throw new Mistake(p + ".scope.objective", "no node of the item is named " + s.Objective + ".");
                        if (!Draws(o)) throw new Mistake(p + ".scope.objective", "the node " + s.Objective + " draws no lens: give it a mesh or a primitive.");
                    }
                    if (s.Ring != null)
                    {
                        if (s.Ring == node.Name) throw new Mistake(p + ".scope.ring", "must be another node than the eyepiece.");
                        if (!names.Contains(s.Ring)) throw new Mistake(p + ".scope.ring", "no node of the item is named " + s.Ring + ".");
                        if (it.Grab == null)
                        {
                            doc.Warnings.Add(it.Id + ": " + p + ".scope.ring: no hand can take the item, so there is no ring to twist, and it was ignored.");
                            s.Ring = null;
                        }
                    }
                }
                if (node.Laser != null && (it.Grab == null || it.Grab.Points.Count == 0))
                {
                    doc.Warnings.Add(it.Id + ": " + p + ".laser: the item has no grab point, and the game's laser switch reads the hand on one, so the laser was ignored.");
                    node.Laser = null;
                }
                if (node.Mount != null) OwnMountType(doc, node.Mount.Type, p + ".mount.type");
            }
        }

        static PkgLight Light(JValue v, string p)
        {
            Obj(v, p);
            var l = new PkgLight { Type = ReqEnum(v, "type", p + ".type", LightTypes) };
            l.Color = OptColor(v, "color", p + ".color", l.Color, float.MaxValue);
            l.Intensity = OptNum(v, "intensity", p + ".intensity", 0f, float.MaxValue, 1f);
            l.Range = OptNum(v, "range", p + ".range", 0f, float.MaxValue, 10f, true);
            l.SpotAngle = OptNum(v, "spotAngle", p + ".spotAngle", 0f, 179f, 30f, true);
            var iv = v.Get("innerAngle");
            if (iv != null && !iv.IsNull)
            {
                l.InnerAngle = OptNum(v, "innerAngle", p + ".innerAngle", 0f, 179f, 0f);
                if (l.InnerAngle.Value > l.SpotAngle) throw new Mistake(p + ".innerAngle", "must be at most the spot angle.");
            }
            l.Shadows = OptBool(v, "shadows", p + ".shadows", false);
            return l;
        }

        static string ToggleSound(PkgDoc doc, JValue o, string key, string p)
        {
            var s = OptText(o, key, p);
            if (s == null) return null;
            var snd = doc.Sound(s);
            if (snd == null) throw new Mistake(p, "no sound has the id " + s + ".");
            if (snd.Broken != null) throw new Mistake(p, snd.Broken);
            return s;
        }

        static PkgCollider Collider(JValue v, string p)
        {
            Obj(v, p);
            var c = new PkgCollider { Shape = ReqEnum(v, "shape", p + ".shape", Shapes) };
            c.Center = OptVec(v, "center", p + ".center", 3, c.Center);
            c.Surface = OptText(v, "surface", p + ".surface");
            if (c.Surface != null && c.Surface.Length == 0) throw new Mistake(p + ".surface", "must not be empty.");
            switch (c.Shape)
            {
                case "box":
                    c.Size = ReqVec(v, "size", p + ".size", 3);
                    for (int k = 0; k < 3; k++) if (!(c.Size[k] > 0f)) throw new Mistake(p + ".size", "must be 3 numbers above 0.");
                    break;
                case "sphere":
                    c.Radius = ReqNum(v, "radius", p + ".radius", 0f, float.MaxValue, true);
                    break;
                case "capsule":
                    c.Radius = ReqNum(v, "radius", p + ".radius", 0f, float.MaxValue, true);
                    c.Height = ReqNum(v, "height", p + ".height", 0f, float.MaxValue);
                    c.Axis = OptInt(v, "axis", p + ".axis", 0, 2, 1);
                    break;
                default:
                    var mv = v.Get("mesh");
                    if (mv == null || mv.IsNull) throw new Mistake(p + ".mesh", "is required for a convexMesh collider.");
                    c.Mesh = OptInt(v, "mesh", p + ".mesh", 0, int.MaxValue, 0);
                    break;
            }
            return c;
        }

        static PkgGrab Grab(JValue v, string p, HashSet<string> nodes)
        {
            Obj(v, p);
            var g = new PkgGrab
            {
                Distance = OptBool(v, "distance", p + ".distance", true),
                DistanceWhileKinematic = OptBool(v, "distanceWhileKinematic", p + ".distanceWhileKinematic", false),
                TwoHanded = OptBool(v, "twoHanded", p + ".twoHanded", false),
                Volume = OptBool(v, "volume", p + ".volume", true),
                PullToPalm = OptBool(v, "pullToPalm", p + ".pullToPalm", true),
            };
            var pts = OptList(v, "points", p + ".points");
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int k = 0; k < pts.Count; k++)
            {
                string q = p + ".points[" + k + "]";
                var e = pts[k];
                Obj(e, q);
                var gp = new PkgGrabPoint { Name = OptText(e, "name", q + ".name") };
                if (gp.Name == null)
                {
                    gp.Name = "Grip";
                    for (int c = 2; used.Contains(gp.Name); c++) gp.Name = "Grip" + c;
                }
                if (gp.Name.Length == 0) throw new Mistake(q + ".name", "must not be empty.");
                if (!used.Add(gp.Name)) throw new Mistake(q + ".name", "another grab point already has the name " + gp.Name + ".");
                gp.Node = OptText(e, "node", q + ".node");
                if (gp.Node != null && !nodes.Contains(gp.Node)) throw new Mistake(q + ".node", "no node of the item is named " + gp.Node + ".");
                gp.CopyFrom = ReqText(e, "copyFrom", q + ".copyFrom");
                gp.CopyPoint = OptText(e, "copyPoint", q + ".copyPoint");
                gp.Pos = OptVec(e, "pos", q + ".pos", 3, gp.Pos);
                gp.Rot = OptRot(e, "rot", q + ".rot", gp.Rot);
                gp.Shape = OptEnum(e, "shape", q + ".shape", GrabShapes, "point");
                gp.EdgeLength = OptNum(e, "edgeLength", q + ".edgeLength", 0f, float.MaxValue, 0f);
                if (gp.Shape == "edge" && !(gp.EdgeLength > 0f)) throw new Mistake(q + ".edgeLength", "must be above 0 for an edge.");
                gp.Slide = OptBool(e, "slide", q + ".slide", false);
                gp.NearOnly = OptBool(e, "nearOnly", q + ".nearOnly", false);
                gp.Hands = OptEnum(e, "hands", q + ".hands", HandSides, "both");
                gp.DistanceMultiplier = OptNum(e, "distanceMultiplier", q + ".distanceMultiplier", 0f, float.MaxValue, 1f, true);
                gp.CopiesAround = OptInt(e, "copiesAround", q + ".copiesAround", 0, 64, 0);
                gp.CopiesAxis = OptVec(e, "copiesAxis", q + ".copiesAxis", 3, gp.CopiesAxis);
                if (gp.CopiesAxis[0] == 0f && gp.CopiesAxis[1] == 0f && gp.CopiesAxis[2] == 0f) throw new Mistake(q + ".copiesAxis", "must not be all 0.");
                g.Points.Add(gp);
            }
            return g;
        }

        static PkgAttachment Attachment(JValue v, string p)
        {
            Obj(v, p);
            var a = new PkgAttachment { Kind = OptEnum(v, "kind", p + ".kind", AttachmentKinds, "other") };
            var mv = v.Get("mounts");
            if (mv == null || mv.IsNull) a.Mounts.Add(Picatinny);
            else
            {
                if (mv.Kind != JKind.Array) throw new Mistake(p + ".mounts", "must be a list.");
                if (mv.Items.Count == 0) throw new Mistake(p + ".mounts", "must name at least one mount type.");
                for (int k = 0; k < mv.Items.Count; k++)
                {
                    var m = mv.Items[k];
                    string q = p + ".mounts[" + k + "]";
                    if (m.Kind != JKind.String) throw new Mistake(q, "must be text.");
                    bool ext = m.String.StartsWith("extref://", StringComparison.Ordinal) && m.String.Length > 9 && m.String.IndexOf(' ') < 0;
                    bool own = m.String.StartsWith("own:", StringComparison.Ordinal) && IdChars.IsMatch(m.String.Substring(4));
                    if (!ext && !own) throw new Mistake(q, "must be a full content ID (extref://...) or own:<id>.");
                    a.Mounts.Add(m.String);
                }
            }
            var rf = v.Get("railFootprint");
            if (rf != null && !rf.IsNull)
            {
                a.RailFootprint = ReqVec(v, "railFootprint", p + ".railFootprint", 2);
                if (a.RailFootprint[1] < a.RailFootprint[0]) throw new Mistake(p + ".railFootprint", "from must be at most to.");
            }
            a.AllowDirectGrab = OptBool(v, "allowDirectGrab", p + ".allowDirectGrab", true);
            a.RailSoundsFrom = OptText(v, "railSoundsFrom", p + ".railSoundsFrom");
            if (a.RailSoundsFrom != null && a.RailSoundsFrom.Length == 0) throw new Mistake(p + ".railSoundsFrom", "must not be empty.");
            return a;
        }

        // ------------------------------------------------------------------------------------------ value checks
        static void Obj(JValue v, string p)
        {
            if (v == null || v.Kind != JKind.Object) throw new Mistake(p, "must be an object.");
        }

        static bool IsWhole(JValue v) => v != null && v.Kind == JKind.Number && v.IsInteger;

        static JValue Need(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) throw new Mistake(p, "is required.");
            return v;
        }

        static string ReqText(JValue o, string key, string p)
        {
            var v = Need(o, key, p);
            if (v.Kind != JKind.String) throw new Mistake(p, "must be text.");
            if (v.String.Length == 0) throw new Mistake(p, "must not be empty.");
            return v.String;
        }

        static string OptText(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            if (v.Kind != JKind.String) throw new Mistake(p, "must be text.");
            return v.String;
        }

        static int ReqInt(JValue o, string key, string p, int min, int max)
        {
            var v = Need(o, key, p);
            return Int(v, p, min, max);
        }

        static int OptInt(JValue o, string key, string p, int min, int max, int dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            return Int(v, p, min, max);
        }

        static int Int(JValue v, string p, int min, int max)
        {
            if (!IsWhole(v)) throw new Mistake(p, "must be a whole number.");
            if (v.Number < min || v.Number > max)
                throw new Mistake(p, max == int.MaxValue ? "must be " + min + " or more." : "must be from " + min + " to " + max + ".");
            return (int)v.Number;
        }

        static float ReqNum(JValue o, string key, string p, float min, float max, bool above = false)
        {
            var v = Need(o, key, p);
            return Num(v, p, min, max, above);
        }

        static float OptNum(JValue o, string key, string p, float min, float max, float dflt, bool above = false)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            return Num(v, p, min, max, above);
        }

        /// <summary>null when missing or null: the template's value</summary>
        static int? OptIntN(JValue o, string key, string p, int min, int max)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            return Int(v, p, min, max);
        }

        /// <summary>null when missing or null: the template's value</summary>
        static float? OptNumN(JValue o, string key, string p, float min, float max, bool above)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            return Num(v, p, min, max, above);
        }

        static bool? OptBoolN(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            if (v.Kind != JKind.Bool) throw new Mistake(p, "must be true or false.");
            return v.Bool;
        }

        static float Num(JValue v, string p, float min, float max, bool above)
        {
            if (v.Kind != JKind.Number) throw new Mistake(p, "must be a number.");
            double d = v.Number;
            if (d > float.MaxValue || d < -float.MaxValue) throw new Mistake(p, "is out of range.");
            if (above && !(d > min)) throw new Mistake(p, "must be above " + F(min) + ".");
            if (!above && min != float.MinValue && d < min)
                throw new Mistake(p, max == float.MaxValue ? "must be " + F(min) + " or more." : "must be from " + F(min) + " to " + F(max) + ".");
            if (max != float.MaxValue && d > max) throw new Mistake(p, "must be from " + F(min) + " to " + F(max) + ".");
            return (float)d;
        }

        static string F(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);

        static bool OptBool(JValue o, string key, string p, bool dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            if (v.Kind != JKind.Bool) throw new Mistake(p, "must be true or false.");
            return v.Bool;
        }

        static string ReqEnum(JValue o, string key, string p, string[] choices)
        {
            var v = Need(o, key, p);
            return Enum(v, p, choices);
        }

        static string OptEnum(JValue o, string key, string p, string[] choices, string dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            return Enum(v, p, choices);
        }

        static string Enum(JValue v, string p, string[] choices)
        {
            if (v.Kind != JKind.String || Array.IndexOf(choices, v.String) < 0) throw new Mistake(p, "must be one of " + Join(choices) + ".");
            return v.String;
        }

        internal static string Join(string[] a)
        {
            if (a.Length == 1) return a[0];
            if (a.Length == 2) return a[0] + " or " + a[1];
            return string.Join(", ", a, 0, a.Length - 1) + ", or " + a[a.Length - 1];
        }

        static List<JValue> ReqList(JValue o, string key, string p)
        {
            var v = Need(o, key, p);
            if (v.Kind != JKind.Array) throw new Mistake(p, "must be a list.");
            return v.Items;
        }

        static List<JValue> OptList(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return new List<JValue>();
            if (v.Kind != JKind.Array) throw new Mistake(p, "must be a list.");
            return v.Items;
        }

        static float[] Vec(JValue v, string p, int n)
        {
            if (v.Kind != JKind.Array || v.Items.Count != n) throw new Mistake(p, "must be " + n + " numbers.");
            var r = new float[n];
            for (int k = 0; k < n; k++)
            {
                var e = v.Items[k];
                if (e.Kind != JKind.Number || e.Number > float.MaxValue || e.Number < -float.MaxValue) throw new Mistake(p, "must be " + n + " numbers.");
                r[k] = (float)e.Number;
            }
            return r;
        }

        static float[] ReqVec(JValue o, string key, string p, int n) => Vec(Need(o, key, p), p, n);

        static float[] OptVec(JValue o, string key, string p, int n, float[] dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return (float[])dflt.Clone();
            return Vec(v, p, n);
        }

        static float[] OptRot(JValue o, string key, string p, float[] dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return (float[])dflt.Clone();
            return Rot(v, p);
        }

        /// <summary>a rotation: 4 numbers of length 1 within 0.01, made length 1</summary>
        static float[] Rot(JValue v, string p)
        {
            var q = Vec(v, p, 4);
            double len = Math.Sqrt(q[0] * (double)q[0] + q[1] * (double)q[1] + q[2] * (double)q[2] + q[3] * (double)q[3]);
            if (Math.Abs(len - 1.0) > 0.01) throw new Mistake(p, "must be a rotation: 4 numbers of length 1.");
            for (int k = 0; k < 4; k++) q[k] = (float)(q[k] / len);
            return q;
        }

        /// <summary>3 or 4 numbers from 0 to max; a missing alpha is 1</summary>
        static float[] OptColor(JValue o, string key, string p, float[] dflt, float max)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return (float[])dflt.Clone();
            return ColorValue(v, p, max);
        }

        /// <summary>a color value: 3 or 4 numbers from 0 to max; a missing alpha is 1</summary>
        static float[] ColorValue(JValue v, string p, float max)
        {
            if (v.Kind != JKind.Array || (v.Items.Count != 3 && v.Items.Count != 4)) throw new Mistake(p, "must be 3 or 4 numbers.");
            var c = Vec(v, p, v.Items.Count);
            for (int k = 0; k < c.Length; k++)
                if (c[k] < 0f || c[k] > max || (k == 3 && c[k] > 1f))
                    throw new Mistake(p, max == float.MaxValue ? "must be numbers, 0 or more." : "must be numbers from 0 to 1.");
            return c.Length == 4 ? c : new[] { c[0], c[1], c[2], 1f };
        }

        /// <summary>a relative path in the package with the given extension, or null</summary>
        static string OptPath(JValue o, string key, string p, string ext)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            if (v.Kind != JKind.String) throw new Mistake(p, "must be a path in the package.");
            var s = v.String;
            if (!SafePath(s)) throw new Mistake(p, "must be a path inside the package, with forward slashes.");
            if (!s.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) throw new Mistake(p, "must be a " + ext + " file.");
            return s;
        }

        internal static bool SafePath(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('\\') >= 0 || s.IndexOf(':') >= 0 || s.StartsWith("/", StringComparison.Ordinal)) return false;
            foreach (var part in s.Split('/'))
                if (part.Length == 0 || part == "." || part == "..") return false;
            foreach (char c in s) if (c < 0x20) return false;
            return true;
        }
    }
}
