// The content listing's rounds, magazines, and guns: the calibers (RoundTypeDef) and magazine fits
// (RoundContainerTypeDef) with the items that name them, and per item what it is. Plain .NET: ContentList reads the
// game's definitions and hands the IDs here as text, so the grouping and its problem notes run without the game.
//
// In content.json:
//   "calibers":      [{"id", "name", "source", "rounds": [item IDs]}]
//   "magazine-fits": [{"id", "name", "source", "container"?, "magazines": [item IDs], "guns": [item IDs]}]
//   "items" entries, when the item is one of these:
//     round     "kind": "round", "caliber"
//     magazine  "kind": "magazine", "fit", "calibers", "capacity" (rounds) or "capacityLength" (millimeters),
//               "container"? (its own container kind: Magazine, StripperClip, EnblocClip, Cylinder, Speedloader, ...)
//     gun       "kind": "firearm", "class"? (its gun component, from its prefab), "action"?, "calibers", "fits"
//     each of the three: "template"? true when TubeKit can make an item of a package from it, false with
//               "templateWhy" (the run time's reason) when it cannot. Left out when it is not known (prefabs not read)
// An ID an item names that is not in the content tables (nor remapped to one) stays in the item's fields as written and
// is noted in "problems". Nothing here throws on missing data.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal sealed class ContentArms
    {
        internal const string Calibers = "calibers", Fits = "magazine-fits";

        sealed class Def
        {
            internal string Id, Name, Source, Container;
            internal readonly SortedSet<string> Rounds = new SortedSet<string>(StringComparer.Ordinal);
            internal readonly SortedSet<string> Magazines = new SortedSet<string>(StringComparer.Ordinal);
            internal readonly SortedSet<string> Guns = new SortedSet<string>(StringComparer.Ordinal);
        }

        sealed class Arm
        {
            internal string Id;
            internal bool IsRound, IsMagazine, IsGun;
            internal string Caliber;                                  // round
            internal string Fit;                                      // magazine
            internal List<string> MagCalibers;
            internal double Capacity = double.NaN;
            internal bool CapacityByLength;
            internal string Class, Action;                            // gun
            internal string Container;                                // magazine: its own container kind
            internal bool? Template;                                  // every kind: null when not known
            internal string TemplateWhy;
            internal List<string> GunCalibers, GunFits;
        }

        readonly Dictionary<string, Def> calibers = new Dictionary<string, Def>(StringComparer.Ordinal);
        readonly Dictionary<string, Def> fits = new Dictionary<string, Def>(StringComparer.Ordinal);
        readonly Dictionary<string, Arm> arms = new Dictionary<string, Arm>(StringComparer.Ordinal);
        readonly List<string> order = new List<string>();
        readonly List<string> problems = new List<string>();
        readonly IDictionary<string, string> remaps;

        /// <summary>remaps: the game's ID-to-ID table (module manifests' remaps), or null</summary>
        internal ContentArms(IDictionary<string, string> remaps)
        {
            this.remaps = remaps;
        }

        internal void AddCaliber(string id, string name, string source)
        {
            if (string.IsNullOrEmpty(id) || calibers.ContainsKey(id)) return;
            calibers[id] = new Def { Id = id, Name = name, Source = source };
        }

        /// <summary>a magazine fit. Container: its kind (Magazine, StripperClip, EnblocClip, Cylinder, Speedloader), or null</summary>
        internal void AddFit(string id, string name, string source, string container)
        {
            if (string.IsNullOrEmpty(id) || fits.ContainsKey(id)) return;
            fits[id] = new Def { Id = id, Name = name, Source = source, Container = container };
        }

        /// <summary>a round item: the caliber its round definition names ("" or null when it names none)</summary>
        internal void AddRound(string itemId, string caliber)
        {
            var a = Of(itemId);
            if (a == null) return;
            a.IsRound = true;
            a.Caliber = caliber ?? "";
        }

        /// <summary>a magazine item (any round container): its fit, calibers, and capacity (NaN when unknown)</summary>
        internal void AddMagazine(string itemId, string fit, IEnumerable<string> magCalibers, double capacity, bool byLength)
        {
            var a = Of(itemId);
            if (a == null) return;
            a.IsMagazine = true;
            a.Fit = fit ?? "";
            a.MagCalibers = new List<string>(magCalibers ?? new string[0]);
            a.Capacity = capacity;
            a.CapacityByLength = byLength;
        }

        /// <summary>a gun item: its gun component's class (null when not read), action tag, calibers, and fits</summary>
        internal void AddFirearm(string itemId, string cls, string action, IEnumerable<string> gunCalibers, IEnumerable<string> gunFits)
        {
            var a = Of(itemId);
            if (a == null) return;
            a.IsGun = true;
            a.Class = string.IsNullOrEmpty(cls) ? null : cls;
            a.Action = string.IsNullOrEmpty(action) || action == "None" ? null : action;
            a.GunCalibers = new List<string>(gunCalibers ?? new string[0]);
            a.GunFits = new List<string>(gunFits ?? new string[0]);
        }

        /// <summary>a magazine item's own container kind (the definition's), or null</summary>
        internal void SetContainer(string itemId, string container)
        {
            if (!string.IsNullOrEmpty(itemId) && arms.TryGetValue(itemId, out var a) && !string.IsNullOrEmpty(container)) a.Container = container;
        }

        /// <summary>a gun item's class, read from its prefab</summary>
        internal void SetClass(string itemId, string cls)
        {
            if (!string.IsNullOrEmpty(itemId) && arms.TryGetValue(itemId, out var a) && !string.IsNullOrEmpty(cls)) a.Class = cls;
        }

        /// <summary>whether the item can be a template, by the run time's own checks. why: the reason when it cannot</summary>
        internal void SetTemplate(string itemId, bool ok, string why)
        {
            if (string.IsNullOrEmpty(itemId) || !arms.TryGetValue(itemId, out var a)) return;
            a.Template = ok;
            a.TemplateWhy = ok ? null : (string.IsNullOrEmpty(why) ? "the run time refuses it" : why);
        }

        internal void Problem(string text)
        {
            if (!string.IsNullOrEmpty(text)) problems.Add(text);
        }

        Arm Of(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            if (!arms.TryGetValue(itemId, out var a))
            {
                arms[itemId] = a = new Arm { Id = itemId };
                order.Add(itemId);
            }
            return a;
        }

        /// <summary>the table's ID for a reference: itself, or what the remap table sends it to. Null when neither is listed</summary>
        static string Resolve(Dictionary<string, Def> table, IDictionary<string, string> remaps, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (table.ContainsKey(id)) return id;
            return remaps != null && remaps.TryGetValue(id, out var to) && to != null && table.ContainsKey(to) ? to : null;
        }

        /// <summary>the reference as the item's field shows it (resolved, else as written), noting a miss</summary>
        string Ref(Dictionary<string, Def> table, string item, string what, string id, bool required)
        {
            if (string.IsNullOrEmpty(id))
            {
                if (required) problems.Add($"{item}: names no {what}");
                else problems.Add($"{item}: an empty {what} in its list");
                return null;
            }
            string r = Resolve(table, remaps, id);
            if (r == null)
            {
                problems.Add($"{item}: {what} {id} is not in the content tables");
                return id;
            }
            return r;
        }

        List<string> Refs(Dictionary<string, Def> table, string item, string what, List<string> ids)
        {
            var list = new List<string>();
            foreach (var id in ids)
            {
                string r = Ref(table, item, what, id, false);
                if (r != null && !list.Contains(r)) list.Add(r);
            }
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        /// <summary>
        /// every round, magazine, and gun into a catalog (SelfTestArms' picking), with the references resolved as WriteTo
        /// resolves them (an ID the tables do not hold stays as written). Notes nothing and changes nothing here
        /// </summary>
        internal void FillCatalog(ArmsCatalog catalog)
        {
            string R(Dictionary<string, Def> table, string id) => string.IsNullOrEmpty(id) ? null : Resolve(table, remaps, id) ?? id;
            void All(Dictionary<string, Def> table, List<string> ids, List<string> into)
            {
                if (ids == null) return;
                foreach (var id in ids)
                {
                    string r = R(table, id);
                    if (r != null && !into.Contains(r)) into.Add(r);
                }
            }
            foreach (var id in order)
            {
                var a = arms[id];
                var e = new ArmsCatalog.Entry { Id = id, Kind = a.IsGun ? "firearm" : a.IsMagazine ? "magazine" : "round" };
                if (a.IsRound) e.Caliber = R(calibers, a.Caliber);
                if (a.IsMagazine)
                {
                    e.Fit = R(fits, a.Fit);
                    e.Container = a.Container;
                    if (!a.CapacityByLength && !double.IsNaN(a.Capacity) && !double.IsInfinity(a.Capacity) && a.Capacity > 0) e.Capacity = a.Capacity;
                    if (!a.IsGun) All(calibers, a.MagCalibers, e.Calibers);
                }
                if (a.IsGun)
                {
                    e.Class = a.Class;
                    e.Action = a.Action;
                    All(calibers, a.GunCalibers, e.Calibers);
                    All(fits, a.GunFits, e.Fits);
                }
                catalog.Add(e);
            }
        }

        /// <summary>
        /// the two kinds, the items' fields, and the problems into the file. Items the file does not list are noted and
        /// left out of the items kind, but still counted in the calibers and fits that name them
        /// </summary>
        internal void WriteTo(ContentListFile file)
        {
            foreach (var id in order)
            {
                var a = arms[id];
                string kind = a.IsGun ? "firearm" : a.IsMagazine ? "magazine" : "round";
                string caliber = null, fit = null;
                List<string> magCalibers = null, gunCalibers = null, gunFits = null;
                if (a.IsRound)
                {
                    caliber = Ref(calibers, id, "caliber", a.Caliber, true);
                    if (caliber != null && calibers.TryGetValue(caliber, out var c)) c.Rounds.Add(id);
                }
                if (a.IsMagazine)
                {
                    fit = Ref(fits, id, "magazine fit", a.Fit, true);
                    if (fit != null && fits.TryGetValue(fit, out var f)) f.Magazines.Add(id);
                    magCalibers = Refs(calibers, id, "caliber", a.MagCalibers);
                }
                if (a.IsGun)
                {
                    gunCalibers = Refs(calibers, id, "caliber", a.GunCalibers);
                    gunFits = Refs(fits, id, "magazine fit", a.GunFits);
                    foreach (var g in gunFits)
                        if (fits.TryGetValue(g, out var f)) f.Guns.Add(id);
                }
                if (!file.Has("items", id))
                {
                    problems.Add($"{id}: is a {kind} but not in the items list");
                    continue;
                }
                file.Field("items", id, "kind", kind);
                if (a.Template.HasValue)
                {
                    file.Field("items", id, "template", a.Template.Value);
                    if (!a.Template.Value) file.Field("items", id, "templateWhy", a.TemplateWhy);
                }
                switch (kind)
                {
                    case "round":
                        if (caliber != null) file.Field("items", id, "caliber", caliber);
                        break;
                    case "magazine":
                        if (fit != null) file.Field("items", id, "fit", fit);
                        file.Field("items", id, "calibers", magCalibers);
                        if (!double.IsNaN(a.Capacity) && !double.IsInfinity(a.Capacity) && a.Capacity > 0)
                            file.Field("items", id, a.CapacityByLength ? "capacityLength" : "capacity", a.Capacity);
                        if (a.Container != null) file.Field("items", id, "container", a.Container);
                        break;
                    default:
                        if (a.Class != null) file.Field("items", id, "class", a.Class);
                        if (a.Action != null) file.Field("items", id, "action", a.Action);
                        file.Field("items", id, "calibers", gunCalibers);
                        file.Field("items", id, "fits", gunFits);
                        break;
                }
            }
            file.Kind(Calibers);
            foreach (var c in calibers.Values)
            {
                file.Add(Calibers, c.Id, c.Name, c.Source);
                file.Field(Calibers, c.Id, "rounds", c.Rounds);
            }
            file.Kind(Fits);
            foreach (var f in fits.Values)
            {
                file.Add(Fits, f.Id, f.Name, f.Source);
                if (!string.IsNullOrEmpty(f.Container)) file.Field(Fits, f.Id, "container", f.Container);
                file.Field(Fits, f.Id, "magazines", f.Magazines);
                file.Field(Fits, f.Id, "guns", f.Guns);
            }
            foreach (var p in problems) file.AddProblem(p);
        }
    }
}
