// What goes with what, for SelfTestArms.MagazineFor, RoundFor, GunFor, HasMode, Capacity, and BaseVelocity: a catalog
// of the game's rounds, magazines, and guns read from the content listing's form (content.json's "items" with the fields
// ContentArms writes: kind, caliber, fit, calibers, fits, capacity, container, class, action), and the picking rules.
// Plain .NET: ArmsCatalogGame fills it in the game, and tests\testing\test_pick.py runs it on .NET with a made-up list.
//
// Fields only the catalog adds (ArmsCatalogGame reads them from the definitions' public properties):
//   gun       "listedCapacity" (the rounds the game lists it with), "defaultRounds" [item IDs], "modes" [firing modes]
//   magazine  "defaultRound" (an item ID)
//   round     "projectiles", "baseVelocity" (m/s)
//
// The rules, each preferring the items a caller names (a mod's package, in its order) and then the game's own:
//   a magazine for a gun   its fit is one the gun takes, it is a magazine (not a clip or a cylinder), and it holds a
//                          round the gun chambers. The game's: the capacity the gun is listed with first, then the
//                          plainest (the shortest ID), then by ID
//   a round for a gun      a round the gun chambers and its magazine (as above) holds: preferred, the gun's default
//                          rounds, the magazine's default round, then the plainest of the shared calibers. No blanks.
//                          A gun that takes no box magazine (a pump gun's tube, a break action, a revolver fed by
//                          speedloaders, a bolt action fed by stripper clips): a round it chambers, by the same order
//   a round for a magazine the same, for the magazine alone
//   a gun for a magazine   a self-loading gun that takes its fit and chambers a round it holds, the plainest first
//   a gun for a round      a self-loading gun that chambers it and takes a magazine that holds it: those whose default
//                          rounds hold it first, then the plainest
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal sealed class ArmsCatalog
    {
        internal const string GameModule = "extref://footlong.base/";

        internal sealed class Entry
        {
            internal string Id, Kind;                                 // kind: round, magazine, firearm
            internal string Caliber;                                  // round
            internal string Fit, Container, DefaultRound;             // magazine
            internal double Capacity = double.NaN;                    // magazine: rounds, NaN when not known or by length
            internal string Class, Action;                            // gun
            internal double ListedCapacity = double.NaN;              // gun
            internal readonly List<string> Calibers = new List<string>();   // magazine: it holds, gun: it chambers
            internal readonly List<string> Fits = new List<string>();       // gun
            internal readonly List<string> DefaultRounds = new List<string>();
            internal readonly List<string> Modes = new List<string>();
            internal int Projectiles = -1;                            // round: -1 when not known
            internal double BaseVelocity = double.NaN;                // round

            internal bool IsGun => Kind == "firearm";
            internal bool IsMagazine => Kind == "magazine";
            internal bool IsRound => Kind == "round";
        }

        readonly Dictionary<string, Entry> byId = new Dictionary<string, Entry>(StringComparer.Ordinal);
        readonly List<Entry> all = new List<Entry>();

        internal int Count => all.Count;

        internal void Add(Entry e)
        {
            if (e == null || string.IsNullOrEmpty(e.Id) || byId.ContainsKey(e.Id)) return;
            byId[e.Id] = e;
            all.Add(e);
        }

        /// <summary>the catalog of a content listing's text (content.json's form). Throws JsonFormatException on bad JSON</summary>
        internal static ArmsCatalog FromJson(string text)
        {
            var c = new ArmsCatalog();
            var doc = PackageJson.Parse(text);
            var items = doc.Get("kinds")?.Get("items");
            if (items == null || items.Kind != JKind.Array) return c;
            foreach (var row in items.Items)
            {
                if (row.Kind != JKind.Object) continue;
                string kind = Text(row.Get("kind"));
                if (kind != "round" && kind != "magazine" && kind != "firearm") continue;
                var e = new Entry { Id = Text(row.Get("id")), Kind = kind };
                e.Caliber = Text(row.Get("caliber"));
                e.Fit = Text(row.Get("fit"));
                e.Container = Text(row.Get("container"));
                e.DefaultRound = Text(row.Get("defaultRound"));
                e.Capacity = Num(row.Get("capacity"));
                e.ListedCapacity = Num(row.Get("listedCapacity"));
                e.Class = Text(row.Get("class"));
                e.Action = Text(row.Get("action"));
                e.BaseVelocity = Num(row.Get("baseVelocity"));
                double p = Num(row.Get("projectiles"));
                e.Projectiles = double.IsNaN(p) ? -1 : (int)p;
                Texts(row.Get("calibers"), e.Calibers);
                Texts(row.Get("fits"), e.Fits);
                Texts(row.Get("defaultRounds"), e.DefaultRounds);
                Texts(row.Get("modes"), e.Modes);
                c.Add(e);
            }
            return c;
        }

        static string Text(JValue v) => v != null && v.Kind == JKind.String && v.String.Length > 0 ? v.String : null;

        static double Num(JValue v) => v != null && v.Kind == JKind.Number ? v.Number : double.NaN;

        static void Texts(JValue v, List<string> into)
        {
            if (v == null || v.Kind != JKind.Array) return;
            foreach (var x in v.Items)
                if (x.Kind == JKind.String && x.String.Length > 0 && !into.Contains(x.String)) into.Add(x.String);
        }

        // ------------------------------------------------------------------------------------------------ IDs
        /// <summary>
        /// the entry of an ID: a full content ID, a game item's short ID (extref://footlong.base/ before it), or else the
        /// one item whose ID ends with "/" and it. Null with why when there is none, or more than one
        /// </summary>
        internal Entry Find(string id, out string why)
        {
            why = null;
            string s = (id ?? "").Trim();
            if (s.Length == 0) { why = "no item ID was given"; return null; }
            if (byId.TryGetValue(s, out var e)) return e;
            if (!s.StartsWith("extref://", StringComparison.Ordinal))
            {
                if (byId.TryGetValue(GameModule + s, out e)) return e;
                Entry only = null;
                int n = 0;
                foreach (var x in all)
                    if (x.Id.EndsWith("/" + s, StringComparison.Ordinal)) { only = x; n++; }
                if (n == 1) return only;
                if (n > 1) { why = $"{s} names {n} items: give its full content ID"; return null; }
            }
            why = $"{s} is not a round, a magazine, or a gun of the game's item list";
            return null;
        }

        /// <summary>the entries of the preferred IDs that exist, in their order</summary>
        List<Entry> Preferred(IEnumerable<string> ids, Func<Entry, bool> kind)
        {
            var list = new List<Entry>();
            if (ids == null) return list;
            foreach (var id in ids)
                if (id != null && byId.TryGetValue(id, out var e) && kind(e) && !list.Contains(e)) list.Add(e);
            return list;
        }

        static bool IsGame(Entry e) => e.Id.StartsWith("extref://footlong.", StringComparison.Ordinal);

        /// <summary>the game's own first, then the plainest (the shortest ID), then by ID</summary>
        static int Plain(Entry a, Entry b)
        {
            int g = (IsGame(a) ? 0 : 1).CompareTo(IsGame(b) ? 0 : 1);
            if (g != 0) return g;
            int l = a.Id.Length.CompareTo(b.Id.Length);
            return l != 0 ? l : string.CompareOrdinal(a.Id, b.Id);
        }

        /// <summary>preferred first (in their order), then the others sorted, each once</summary>
        static List<Entry> Ordered(List<Entry> preferred, List<Entry> others, Comparison<Entry> sort)
        {
            var rest = new List<Entry>();
            foreach (var e in others) if (!preferred.Contains(e) && !rest.Contains(e)) rest.Add(e);
            rest.Sort(sort);
            var list = new List<Entry>(preferred);
            list.AddRange(rest);
            return list;
        }

        // ------------------------------------------------------------------------------------------------ what fits
        static bool Takes(Entry gun, Entry mag) => mag.Fit != null && gun.Fits.Contains(mag.Fit);

        static bool Holds(Entry mag, Entry round) => round.Caliber != null && mag.Calibers.Contains(round.Caliber);

        static bool Chambers(Entry gun, Entry round) => round.Caliber != null && gun.Calibers.Contains(round.Caliber);

        /// <summary>a magazine of its own: not a clip, a cylinder, or a speedloader</summary>
        static bool IsBoxMagazine(Entry mag) => mag.Container == null || mag.Container == "Magazine";

        /// <summary>
        /// whether a box magazine of a fit the gun takes is listed, of any caliber. A gun whose fits hold only clips,
        /// cylinders, or speedloaders (a revolver, a bolt action fed by stripper clips) is loaded with loose rounds
        /// </summary>
        bool TakesBoxMagazine(Entry gun) => gun.Fits.Count > 0 && all.Exists(m => m.IsMagazine && IsBoxMagazine(m) && Takes(gun, m));

        static readonly string[] ManualActions =
        {
            "BreakAction", "BoltAction", "PumpAction", "LeverAction", "RollingBlock", "FallingBlock", "OpenBreach",
            "SingleActionRevolver", "DoubleActionRevolver", "Preloaded", "FlintLock", "WheelLock",
        };

        /// <summary>
        /// a gun whose action loads itself, the only kind SelfTestArms fires: by its class when it is known (read from a
        /// loaded prefab), else by its action tag, else by its firing modes (semi-automatic, burst, or automatic) with no
        /// manual action tag. A self-test reads no prefabs, so a game gun's class is mostly not known there
        /// </summary>
        static bool SelfLoading(Entry gun)
        {
            if (gun.Class != null) return gun.Class == "SelfLoadingFirearm";
            if (gun.Action == "Automatic") return true;
            if (gun.Action != null && Array.IndexOf(ManualActions, gun.Action) >= 0) return false;
            return gun.Modes.Contains("SemiAuto") || gun.Modes.Contains("Burst") || gun.Modes.Contains("FullAuto");
        }

        /// <summary>a caliber or a fit of the game's own (a mod's own lives under the mod's content module)</summary>
        static bool GameRef(string id) => id != null && id.StartsWith("extref://footlong.", StringComparison.Ordinal);

        static bool Live(Entry round) => round.Projectiles != 0;

        List<Entry> OfKind(Func<Entry, bool> kind)
        {
            var list = new List<Entry>();
            foreach (var e in all) if (kind(e)) list.Add(e);
            return list;
        }

        // ------------------------------------------------------------------------------------------------ the rules
        /// <summary>a magazine the gun takes, holding the round when one is given. Null with why</summary>
        internal Entry MagazineFor(Entry gun, IEnumerable<string> preferred, Entry round, out string why)
        {
            why = null;
            if (gun == null || !gun.IsGun) { why = (gun != null ? gun.Id : "the item") + " is not a gun"; return null; }
            if (round != null && !Chambers(gun, round)) { why = $"{gun.Id} does not chamber {round.Id}"; return null; }
            var rounds = OfKind(e => e.IsRound && Live(e) && Chambers(gun, e));
            bool Fits(Entry m) => m.IsMagazine && IsBoxMagazine(m) && Takes(gun, m)
                                 && (round != null ? Holds(m, round) : rounds.Exists(r => Holds(m, r)));
            double listed = gun.ListedCapacity;
            var list = Ordered(Preferred(preferred, Fits), OfKind(Fits), (a, b) =>
            {
                int g = (IsGame(a) ? 0 : 1).CompareTo(IsGame(b) ? 0 : 1);
                if (g != 0) return g;
                if (!double.IsNaN(listed))
                {
                    double da = double.IsNaN(a.Capacity) ? double.MaxValue : Math.Abs(a.Capacity - listed);
                    double db = double.IsNaN(b.Capacity) ? double.MaxValue : Math.Abs(b.Capacity - listed);
                    int c = da.CompareTo(db);
                    if (c != 0) return c;
                }
                return Plain(a, b);
            });
            if (list.Count > 0) return list[0];
            why = gun.Fits.Count == 0 ? $"{gun.Id} takes no magazine fit"
                : !TakesBoxMagazine(gun) ? $"the fits {gun.Id} takes ({string.Join(", ", gun.Fits.ToArray())}) hold only clips, cylinders, or speedloaders, no box magazine"
                : round != null ? $"no magazine of the fits {gun.Id} takes holds {round.Id}"
                : $"no magazine of the fits {gun.Id} takes ({string.Join(", ", gun.Fits.ToArray())}) holds a round it chambers";
            return null;
        }

        /// <summary>a round for a gun (and the magazine MagazineFor gives it) or for a magazine. No blanks. Null with why</summary>
        internal Entry RoundFor(Entry item, IEnumerable<string> preferred, out string why)
        {
            why = null;
            if (item == null || (!item.IsGun && !item.IsMagazine)) { why = (item != null ? item.Id : "the item") + " is not a gun or a magazine"; return null; }
            Entry gun = item.IsGun ? item : null, mag = item.IsMagazine ? item : null;
            // a gun with no box magazine (a pump gun's tube, a revolver, a bolt action fed by clips) takes loose rounds
            bool loose = gun != null && !TakesBoxMagazine(gun);
            if (gun != null && !loose)
            {
                mag = MagazineFor(gun, preferred, null, out why);
                if (mag == null) return null;
            }
            bool Fits(Entry r) => r.IsRound && Live(r) && (loose || Holds(mag, r)) && (gun == null || Chambers(gun, r));
            var candidates = new List<Entry>(Preferred(preferred, Fits));
            void Add(string id)
            {
                if (id != null && byId.TryGetValue(id, out var r) && Fits(r) && !candidates.Contains(r)) candidates.Add(r);
            }
            if (gun != null) foreach (var id in gun.DefaultRounds) Add(id);
            if (mag != null) Add(mag.DefaultRound);
            var rest = OfKind(Fits);
            rest.Sort(Plain);
            foreach (var r in rest) Add(r.Id);
            if (candidates.Count > 0) return candidates[0];
            why = loose ? $"no round that {gun.Id} chambers is in the game's item list"
                        : $"no round that {mag.Id} holds" + (gun != null ? $" and {gun.Id} chambers" : "") + " is in the game's item list";
            return null;
        }

        /// <summary>a self-loading gun for a magazine or a round. Null with why</summary>
        internal Entry GunFor(Entry item, IEnumerable<string> preferred, out string why)
        {
            why = null;
            if (item == null || (!item.IsMagazine && !item.IsRound)) { why = (item != null ? item.Id : "the item") + " is not a magazine or a round"; return null; }
            Func<Entry, bool> fits;
            if (item.IsMagazine)
                fits = g => g.IsGun && SelfLoading(g) && Takes(g, item)
                            && all.Exists(r => r.IsRound && Live(r) && Holds(item, r) && Chambers(g, r));
            else
                fits = g => g.IsGun && SelfLoading(g) && Chambers(g, item) && MagazineFor(g, preferred, item, out _) != null;
            var list = Ordered(Preferred(preferred, fits), OfKind(fits), (a, b) =>
            {
                if (item.IsRound)
                {
                    int d = (a.DefaultRounds.Contains(item.Id) ? 0 : 1).CompareTo(b.DefaultRounds.Contains(item.Id) ? 0 : 1);
                    if (d != 0) return d;
                }
                return Plain(a, b);
            });
            if (list.Count > 0) return list[0];
            why = GunMiss(item);
            return null;
        }

        /// <summary>why no gun was found: at which step the guns of the caliber or the fit dropped out</summary>
        string GunMiss(Entry item)
        {
            if (item.IsRound)
            {
                if (item.Caliber == null) return $"{item.Id} names no caliber the game's item list could read";
                var guns = OfKind(g => g.IsGun && Chambers(g, item));
                if (guns.Count == 0)
                    return GameRef(item.Caliber) ? $"no gun of the game or the package chambers {item.Id} (caliber {item.Caliber})"
                                                 : $"the package has no gun for the caliber {item.Caliber} of {item.Id}, a caliber of a mod's own";
                var loading = guns.FindAll(SelfLoading);
                if (loading.Count == 0) return $"{guns.Count} gun(s) chamber {item.Id} (caliber {item.Caliber}), and none of them loads itself";
                return $"{loading.Count} self-loading gun(s) chamber {item.Id} (caliber {item.Caliber}), and none takes a magazine that holds it";
            }
            if (item.Fit == null) return $"{item.Id} names no magazine fit the game's item list could read";
            var takers = OfKind(g => g.IsGun && Takes(g, item));
            if (takers.Count == 0)
                return GameRef(item.Fit) ? $"no gun of the game or the package takes {item.Id} (fit {item.Fit})"
                                         : $"the package has no gun for the magazine fit {item.Fit} of {item.Id}, a fit of a mod's own";
            var self = takers.FindAll(SelfLoading);
            if (self.Count == 0) return $"{takers.Count} gun(s) take {item.Id} (fit {item.Fit}), and none of them loads itself";
            return $"{self.Count} self-loading gun(s) take {item.Id} (fit {item.Fit}), and none chambers a round it holds";
        }

        /// <summary>
        /// a package item made from a template whose caliber or fit the listing could not read: the template's, as the
        /// package leaves it (Caliber or Fit "template"). Changes nothing when the item has its own
        /// </summary>
        internal void FromTemplate(Entry item, Entry template)
        {
            if (item == null || template == null || item.Kind != template.Kind) return;
            if (item.IsRound && item.Caliber == null) item.Caliber = template.Caliber;
            if (item.IsMagazine)
            {
                if (item.Fit == null) item.Fit = template.Fit;
                if (item.Calibers.Count == 0) item.Calibers.AddRange(template.Calibers);
                if (item.Container == null) item.Container = template.Container;
            }
        }

        /// <summary>
        /// whether the gun's definition lists the firing mode: "semi" (or a gun whose one mode is manual), "burst", or
        /// "auto". "safe" is not listed by the definitions: false with why
        /// </summary>
        internal bool HasMode(Entry gun, string mode, out string why)
        {
            why = null;
            if (gun == null || !gun.IsGun) { why = (gun != null ? gun.Id : "the item") + " is not a gun"; return false; }
            if (gun.Modes.Count == 0) { why = gun.Id + " lists no firing modes"; return false; }
            switch (mode)
            {
                case "semi": return gun.Modes.Contains("SemiAuto") || gun.Modes.Contains("Manual");
                case "burst": return gun.Modes.Contains("Burst");
                case "auto": return gun.Modes.Contains("FullAuto");
                default: why = "the game's item definitions do not say whether a gun has a safety"; return false;
            }
        }

        /// <summary>the rounds a magazine holds by its definition. -1 with why when not known</summary>
        internal int Capacity(Entry mag, out string why)
        {
            why = null;
            if (mag == null || !mag.IsMagazine) { why = (mag != null ? mag.Id : "the item") + " is not a magazine"; return -1; }
            if (double.IsNaN(mag.Capacity) || mag.Capacity <= 0) { why = mag.Id + " lists no capacity in rounds"; return -1; }
            return (int)Math.Round(mag.Capacity, MidpointRounding.AwayFromZero);
        }

        /// <summary>a round's base muzzle velocity in m/s, before a barrel changes it. 0 with why when not known</summary>
        internal float BaseVelocity(Entry round, out string why)
        {
            why = null;
            if (round == null || !round.IsRound) { why = (round != null ? round.Id : "the item") + " is not a round"; return 0f; }
            if (double.IsNaN(round.BaseVelocity) || round.BaseVelocity <= 0) { why = round.Id + " lists no base velocity"; return 0f; }
            return (float)round.BaseVelocity;
        }
    }
}
