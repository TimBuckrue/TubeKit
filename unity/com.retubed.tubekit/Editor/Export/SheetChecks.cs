// The checks that need the template's sheet (docs\TEMPLATE_SHEET.md): warnings
// only, run by ItemPass after its own checks. With no sheet of the item's template in the project's sheet folder, or a
// sheet that does not read, none of them runs and nothing is said.
//
// - TemplateSheets: the project's sheets, UserSettings\TubeKit\templates, read again when a file changes.
// - SheetMath: a sheet's places as Unity's types.
// - ItemPass.SheetChecks: a part, a role, a rail, or a point the template does not have, a hidden name it does not
//   have, a gun template of another class, a round far from its template's size, a magazine whose model does not
//   reach the template's body, and a top round moved far from the template's on the template's fit.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>The template sheets of the project, by template ID. A sheet is the author's own and is never shipped.</summary>
    internal static class TemplateSheets
    {
        const string OverrideKey = "TubeKit.SheetFolder";
        internal const string SelfLoading = "SelfLoadingFirearm";
        /// <summary>What a gun's template may be, in words.</summary>
        internal const string GunTemplates = "a self-loading gun, a pump gun, a bolt action, a break action, a rolling block, or a revolver";

        /// <summary>
        /// TubeKit's kind of a game gun's action, from its sheet's kind, else its class and its action tag: selfLoading,
        /// pump, boltAction, breakAction, rollingBlock, revolver, another word for a kind TubeKit does not build on
        /// (fallingBlock, trapdoor, airgun), or null when it is not known.
        /// </summary>
        internal static string GunKind(string cls, string action, string sheetKind)
        {
            if (!string.IsNullOrEmpty(sheetKind)) return sheetKind;
            switch (cls)
            {
                case SelfLoading: return action == "PumpAction" ? "pump" : "selfLoading";
                case "BoltActionFirearm": return "boltAction";
                case "Revolver": return "revolver";
                case "BreachLoadingFirearm":
                    switch (action)
                    {
                        case "BreakAction": return "breakAction";
                        case "RollingBlock": return "rollingBlock";
                        case "FallingBlock": return "fallingBlock";
                        case "Trapdoor": return "trapdoor";
                        case "CompressedAir": return "airgun";
                        default: return null;
                    }
                default: return string.IsNullOrEmpty(cls) ? null : cls;
            }
        }

        /// <summary>True for the kinds TubeKit builds a gun on.</summary>
        internal static bool GunKindTaken(string kind) =>
            kind == "selfLoading" || kind == "pump" || kind == "boltAction" || kind == "breakAction" || kind == "rollingBlock" || kind == "revolver";

        /// <summary>True for the kinds that do not load themselves, which have no slide travel to draw.</summary>
        internal static bool Manual(string kind) => kind == "boltAction" || kind == "breakAction" || kind == "rollingBlock" || kind == "revolver";

        /// <summary>The kind in words, such as "a falling block".</summary>
        internal static string KindWords(string kind)
        {
            switch (kind)
            {
                case "selfLoading": return "a self-loading gun";
                case "pump": return "a pump gun";
                case "boltAction": return "a bolt action";
                case "breakAction": return "a break action";
                case "rollingBlock": return "a rolling block";
                case "revolver": return "a revolver";
                case "fallingBlock": return "a falling block";
                case "trapdoor": return "a trapdoor rifle";
                case "airgun": return "an air gun";
                case "slidingBarrel": return "a derringer with a sliding barrel";
                default: return "a " + kind;
            }
        }

        /// <summary>Why a game gun of the class, the action tag, and the sheet's kind cannot be a template, or null when it can or it is not known.</summary>
        internal static string GunRefused(string cls, string action, string sheetKind)
        {
            string kind = GunKind(cls, action, sheetKind);
            if (kind == null || GunKindTaken(kind)) return null;
            return "is " + KindWords(kind) + (string.IsNullOrEmpty(cls) || kind == cls ? "" : " (" + cls + ")") + ". A gun's template must be " + GunTemplates;
        }

        sealed class Entry
        {
            internal string File;
            internal DateTime Stamp;
            internal double LookedAt;
            internal TemplateSheetResult Result;
        }

        static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        /// <summary>UserSettings\TubeKit\templates in the project, where `tubekit.py templates` writes in a Unity project.</summary>
        internal static string DefaultFolder => Path.Combine(TubeKitSettings.ProjectFolder, "UserSettings", "TubeKit", "templates");

        /// <summary>Another folder for this session, for tests and screenshots. Empty: the project's own.</summary>
        internal static string FolderOverride
        {
            get { return SessionState.GetString(OverrideKey, ""); }
            set
            {
                SessionState.SetString(OverrideKey, value ?? "");
                Changed();
            }
        }

        internal static string Folder
        {
            get
            {
                string o = FolderOverride;
                return string.IsNullOrEmpty(o) ? DefaultFolder : o;
            }
        }

        /// <summary>A template field's value as the ID a sheet is named by: trimmed, the last part of a full content ID.</summary>
        internal static string IdOf(string template)
        {
            string t = (template ?? "").Trim();
            if (t.StartsWith("extref://", StringComparison.Ordinal)) t = t.Substring(t.LastIndexOf('/') + 1);
            if (t.Length == 0 || t.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "";
            return t;
        }

        /// <summary>The sheet file of a template, or null when the value names none.</summary>
        internal static string FileOf(string template)
        {
            string id = IdOf(template);
            return id.Length == 0 ? null : Path.Combine(Folder, id + TemplateSheet.Suffix);
        }

        /// <summary>What the template's sheet reads as, or null when there is no sheet file. Read again when the file changed.</summary>
        internal static TemplateSheetResult Read(string template)
        {
            string file = FileOf(template);
            if (file == null) return null;
            double now = EditorApplication.timeSinceStartup;
            if (cache.TryGetValue(file, out var e) && now - e.LookedAt < 1.0) return e.Result;
            DateTime stamp;
            try { stamp = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue; }
            catch (Exception) { stamp = DateTime.MinValue; }
            if (e != null && e.Stamp == stamp)
            {
                e.LookedAt = now;
                return e.Result;
            }
            if (e != null) ExportCache.Bump();          // a sheet changed: the cached checks are stale
            e = new Entry { File = file, Stamp = stamp, LookedAt = now };
            e.Result = stamp == DateTime.MinValue ? null : TemplateSheetReader.ReadFile(file);
            cache[file] = e;
            return e.Result;
        }

        /// <summary>The template's sheet when it reads and is of the kind (firearm, magazine, or round). Else null.</summary>
        internal static TemplateSheet Get(string template, string kind)
        {
            var r = Read(template);
            if (r == null || r.Sheet == null) return null;
            return kind == null || r.Sheet.Kind == kind ? r.Sheet : null;
        }

        /// <summary>Forgets every sheet read, after sheets were made or the folder changed.</summary>
        internal static void Changed()
        {
            cache.Clear();
            ExportCache.Bump();
        }

        /// <summary>The kind word of a sheet for a kind's component.</summary>
        internal static string KindOf(Component c) => c is TubeKitRound ? "round" : c is TubeKitMagazine ? "magazine" : c is TubeKitFirearm ? "firearm" : c is TubeKitMelee ? "melee" : c is TubeKitMuzzleDevice ? "muzzleDevice" : null;

        /// <summary>The template a kind's component names.</summary>
        internal static string TemplateOf(Component c) =>
            c is TubeKitRound r ? r.template : c is TubeKitMagazine m ? m.template : c is TubeKitFirearm f ? f.template : c is TubeKitGloves g ? g.template : c is TubeKitMelee me ? me.template : c is TubeKitMuzzleDevice md ? md.template : null;
    }

    /// <summary>A sheet's numbers as Unity's types, and what a sheet says about a binding.</summary>
    internal static class SheetMath
    {
        internal static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;

        internal static Quaternion Q(float[] a)
        {
            if (a == null || a.Length < 4) return Quaternion.identity;
            var q = new Quaternion(a[0], a[1], a[2], a[3]);
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m > 1e-6f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
        }

        /// <summary>An object's place in the template root's frame.</summary>
        internal static Matrix4x4 Place(TemplateSheetObject o) => Matrix4x4.TRS(V(o.Pos), Q(o.Rot), o.Scale != null ? V(o.Scale) : Vector3.one);

        internal static Matrix4x4 Place(TemplateSheetPoint p) => Matrix4x4.TRS(V(p.Pos), Q(p.Rot), Vector3.one);

        /// <summary>A box of a frame, as the axis-aligned box around its corners in the frame m maps to.</summary>
        internal static Bounds Around(Matrix4x4 m, TemplateSheetBox box)
        {
            var c = V(box.Center);
            var e = V(box.Size) * 0.5f;
            var b = new Bounds(m.MultiplyPoint3x4(c), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(m.MultiplyPoint3x4(c + Vector3.Scale(e, new Vector3((i & 1) != 0 ? 1 : -1, (i & 2) != 0 ? 1 : -1, (i & 4) != 0 ? 1 : -1))));
            return b;
        }

        /// <summary>The distance between two boxes: 0 when they touch or overlap.</summary>
        internal static float Gap(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
            float dy = Mathf.Max(0f, Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y));
            float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>The package's name of a part role, such as slideStop.</summary>
        internal static string RoleName(PartRole role)
        {
            int k = (int)role;
            return k >= 0 && k < PackageReader.PartRoles.Length ? PackageReader.PartRoles[k] : null;
        }

        /// <summary>A role in words, such as "slide stop".</summary>
        internal static string RoleWords(PartRole role) => ObjectNames.NicifyVariableName(role.ToString()).ToLowerInvariant();

        /// <summary>The object of the sheet a binding finds, as the game finds it: by role, or the first object of a name.</summary>
        internal static TemplateSheetObject Bound(TemplateSheet sheet, PartRole role, string objectName)
        {
            if (sheet == null) return null;
            if (role == PartRole.ObjectName) return ByName(sheet, objectName);
            string name = RoleName(role);
            foreach (var kv in sheet.Roles) if (kv.Key == name) return sheet.ObjectAt(kv.Value);
            return null;
        }

        /// <summary>The object a search by name finds: the one marked byName, else the first of the name.</summary>
        internal static TemplateSheetObject ByName(TemplateSheet sheet, string name)
        {
            string n = (name ?? "").Trim();
            if (sheet == null || n.Length == 0) return null;
            TemplateSheetObject first = null;
            foreach (var o in sheet.Objects)
            {
                if (o.Name != n) continue;
                if (o.ByName) return o;
                if (first == null) first = o;
            }
            return first;
        }

        /// <summary>The sheet's name of a gun's point, such as muzzle or rail:_TopRail. Null for a point that is not a gun's.</summary>
        internal static string PointKey(PointRole role, string railName)
        {
            switch (role)
            {
                case PointRole.Rail: return PackageReader.RailPoint + (railName ?? "").Trim();
                case PointRole.Muzzle:
                case PointRole.Action:
                case PointRole.MainGrip:
                case PointRole.ForeGrip:
                case PointRole.Stock: return ItemPass.PointName(role);
                default: return null;
            }
        }

        /// <summary>True when path is the object at under, or below it.</summary>
        internal static bool Under(string path, string under) =>
            under != null && path != null && (path == under || (under.Length == 0 ? path.Length > 0 : path.StartsWith(under + "/", StringComparison.Ordinal)));

        internal static string Mm(float meters) => (meters * 1000f).ToString("0.#", CultureInfo.InvariantCulture);
    }

    internal sealed partial class ItemPass
    {
        /// <summary>The checks that need the template's sheet. Warnings only. Nothing without a sheet.</summary>
        void SheetChecks()
        {
            if (KindComponent == null) return;
            var sheet = TemplateSheets.Get(TemplateSheets.TemplateOf(KindComponent), TemplateSheets.KindOf(KindComponent));
            if (sheet == null) return;
            try
            {
                if (gun != null) SheetFirearm(sheet);
                else if (magazine != null) SheetMagazine(sheet);
                else if (round != null) SheetRound(sheet);
                else if (melee != null) SheetMelee(sheet);
                else if (device != null) SheetMuzzleDevice(sheet);
            }
            catch (Exception e)
            {
                // a sheet never stops a check: the rest of the item's checks stand
                Debug.LogException(e);
            }
        }

        void SheetHidden(TemplateSheet sheet, List<string> names)
        {
            if (names == null) return;
            foreach (var raw in names)
            {
                string n = (raw ?? "").Trim();
                if (n.Length > 0 && SheetMath.ByName(sheet, n) == null)
                    Warn("The template " + sheet.Id + " has no object " + n + " to hide. Choose one of its objects in Hide Template Names.", KindComponent);
            }
        }

        void SheetFirearm(TemplateSheet sheet)
        {
            var sf = sheet.Firearm;
            string refused = sf != null ? TemplateSheets.GunRefused(sf.Class, sf.Action, sf.Kind) : null;
            if (refused != null)
                Warn("The template " + sheet.Id + " " + refused + ". Choose another template.", KindComponent);
            string kind = sf != null ? TemplateSheets.GunKind(sf.Class, sf.Action, sf.Kind) : null;
            SheetMuzzle(sheet);                     // format 8 (ItemPassMuzzle.cs)
            SheetControlHands(sheet);               // format 8 (ItemPassControlHands.cs)
            if (gun.slideTravel.set && TemplateSheets.Manual(kind))
            {
                var i = Warn("The template " + sheet.Id + " is " + TemplateSheets.KindWords(kind) + ", which has no slide travel to draw, so Slide Travel is not used. Turn Slide Travel off.", gun);
                var g = gun;
                i.FixLabel = "Turn Slide Travel off";
                i.Fix = () => ExportFix.Change("Turn Slide Travel off", g, () => g.slideTravel.set = false);
            }

            foreach (var tp in writtenParts)
            {
                if (tp == null) continue;
                if (SheetMath.Bound(sheet, tp.role, tp.objectName) != null) continue;
                if (tp.role == PartRole.ObjectName)
                    Warn(Who(tp.gameObject) + " is bound to the object " + (tp.objectName ?? "").Trim() + ", which the template " + sheet.Id
                         + " does not have, so it is drawn on the frame. Choose one of the template's objects.", tp);
                else
                    Warn(Who(tp.gameObject) + " is bound to the " + SheetMath.RoleWords(tp.role) + ", which the template " + sheet.Id
                         + " does not have, so it is drawn on the frame. Choose a part the template has, or bind it by Object Name.", tp);
            }

            foreach (var kv in writtenPoints)
            {
                var p = kv.Value;
                if (p == null || sheet.Point(kv.Key) != null || kv.Key == PackageReader.WellEntryPoint) continue;
                // an extra hold is the template's fore grip copied: it needs the template to have one
                if (PackageReader.ExtraForeGrip(kv.Key) > 0)
                {
                    if (sheet.Point(PackageReader.ForeGripPoint) == null)
                        Warn(Who(p.gameObject) + " is Fore Grip Hold " + p.hold + ", and the template " + sheet.Id + " has no fore grip to copy, so it adds no hold.", p);
                    continue;
                }
                if (p.role == PointRole.Rail)
                    Warn(Who(p.gameObject) + " is the rail " + (p.railName ?? "").Trim() + ", which the template " + sheet.Id
                         + " does not have, so it moves nothing. Choose one of the template's rails, or turn on Own Rail for a rail of the gun's own.", p);
                else
                    Warn(Who(p.gameObject) + " is the " + ObjectNames.NicifyVariableName(p.role.ToString()).ToLowerInvariant() + " point, which the template "
                         + sheet.Id + " does not have, so it moves nothing. Remove it, or choose another role.", p);
            }

            // format 4: a rail of the gun's own the template already has, by name or at its place
            foreach (var kv in writtenRails)
            {
                var p = kv.Value;
                if (p == null) continue;
                if (sheet.Point(PackageReader.RailPoint + kv.Key) != null)
                {
                    Warn(Who(p.gameObject) + " is a rail of the gun's own named " + kv.Key + ", and the template " + sheet.Id + " has a mount of that name, so the game leaves the rail out. "
                         + "Give it another Rail Name, or turn Own Rail off to move the template's.", p);
                    continue;
                }
                var at = Root.transform.InverseTransformPoint(p.transform.position);
                foreach (var tp in sheet.Points)
                {
                    if (!tp.Key.StartsWith(PackageReader.RailPoint, StringComparison.Ordinal) || tp.Value == null) continue;
                    float d = (SheetMath.V(tp.Value.Pos) - at).magnitude;
                    if (d > 0.015f) continue;
                    string name = tp.Key.Substring(PackageReader.RailPoint.Length);
                    Warn(Who(p.gameObject) + " is a rail of the gun's own " + SheetMath.Mm(d) + " mm from the template's mount " + name + ". Turn Own Rail off and set Rail Name to "
                         + name + " to move the template's rather than add a second one.", p);
                    break;
                }
            }

            if (gun.hideTemplate == FirearmHide.Listed) SheetHidden(sheet, gun.hideTemplateNames);
        }

        void SheetMagazine(TemplateSheet sheet)
        {
            var sm = sheet.Magazine;
            if (magazine.follower != null && sm != null && sm.Follower == null)
                Warn("The template " + sheet.Id + " has no follower, so the follower node stays where it is.", magazine);
            if (magazine.hideTemplate == MagazineHide.Listed) SheetHidden(sheet, magazine.hideTemplateNames);
            SheetTopRound(sheet);
            SheetLean(sheet);
            if (!anyDrawn) return;

            // the body: what the template draws but the follower, the spring, and what is under them
            bool any = false;
            var body = new Bounds();
            foreach (var o in sheet.Objects)
            {
                if (!o.Drawn || o.Box == null) continue;
                if (sm != null && (SheetMath.Under(o.Path, sm.Follower) || SheetMath.Under(o.Path, sm.Spring))) continue;
                if (sm != null && sm.ShownRounds.Exists(r => SheetMath.Under(o.Path, r))) continue;
                var b = SheetMath.Around(SheetMath.Place(o), o.Box);
                if (!any) { body = b; any = true; }
                else body.Encapsulate(b);
            }
            if (!any) return;
            float gap = SheetMath.Gap(drawnBounds, body);
            if (gap > 0.005f)
                Warn("The model is " + SheetMath.Mm(gap) + " mm from the body of the template " + sheet.Id
                     + ", so it does not sit in the well. Build it where the template's magazine is: the root is the point that meets the well.", Root);
        }

        /// <summary>the top round moved far on the template's fit: every gun of that fit feeds it from there, the game's too</summary>
        internal const float FarTopMeters = 0.005f, FarTopDegrees = 10f;

        void SheetTopRound(TemplateSheet sheet)
        {
            var s = magazine.stack;
            var top = sheet.Magazine?.TopRound;
            if (!magazine.ownStack || s == null || top == null || (!s.topPosition.set && !s.topRotation.set) || RoundPreview.OwnFit(magazine, sheet)) return;
            float move = s.topPosition.set ? Vector3.Distance(s.topPosition.value, SheetMath.V(top.Pos)) : 0f;
            float turn = s.topRotation.set ? Quaternion.Angle(Quaternion.Normalize(s.topRotation.value), SheetMath.Q(top.Rot)) : 0f;
            if (move <= FarTopMeters && turn <= FarTopDegrees) return;
            FarTop(move, turn);
        }

        /// <summary>a Lean the game leaves out, because the stack runs along the top round</summary>
        void SheetLean(TemplateSheet sheet)
        {
            var s = magazine.stack;
            if (!magazine.ownStack || s == null || !s.lean.set || s.lean.value == 0f || Mathf.Abs(s.lean.value) > PackageReader.MaxLean) return;
            var plan = RoundPreview.Plan(magazine, sheet);
            if (plan.Notes.Contains(RoundPreview.LeanAlongNote)) Warn(LeanAlong, magazine);
        }

        void FarTop(float move, float turn)
        {
            int deg = Mathf.RoundToInt(turn);
            string far = move >= 0.0001f && deg > 0 ? SheetMath.Mm(move) + " mm and " + deg + " degrees"
                       : deg > 0 ? deg + " degrees" : SheetMath.Mm(move) + " mm";
            Warn("The top round is " + far + " from the template's, and every gun of the template's fit feeds it from there, "
                 + "so it may show through a game gun's slide. Give the magazine a fit of its own if only your guns take it.", magazine);
        }

        void SheetRound(TemplateSheet sheet)
        {
            var box = sheet.Round != null ? sheet.Round.LiveBox : null;
            if (box == null || !anyDrawn) return;
            var want = SheetMath.V(box.Size);
            var have = drawnBounds.size;
            float wantLength = want.z, haveLength = have.z;
            float wantAcross = Mathf.Max(want.x, want.y), haveAcross = Mathf.Max(have.x, have.y);
            if (Far(haveLength, wantLength) || Far(haveAcross, wantAcross))
                Warn("The round is " + SheetMath.Mm(haveLength) + " mm long and " + SheetMath.Mm(haveAcross) + " mm across, and the live round of the template "
                     + sheet.Id + " is " + SheetMath.Mm(wantLength) + " mm by " + SheetMath.Mm(wantAcross)
                     + " mm. Check the model's scale and that +z points to the bullet, or choose a template of its size.", Root);

            // where it sits: the case head at the root, the bore along z. A model built off the case head is drawn off it
            // in every magazine and chamber, through the gun's walls. 2 mm is a fifth of a 9 mm round's width, about the
            // wall of a pistol's grip, and the Round starter sits within 0.1 mm of the template's 9 mm round
            var center = SheetMath.V(box.Center);
            var wantMin = center - want * 0.5f;
            var shift = new Vector3(center.x - drawnBounds.center.x, center.y - drawnBounds.center.y, wantMin.z - drawnBounds.min.z);
            if (Mathf.Abs(shift.x) > OffTolerance || Mathf.Abs(shift.y) > OffTolerance || Mathf.Abs(shift.z) > OffTolerance)
            {
                var i = Warn("The round's model is " + SheetMath.Mm(shift.magnitude) + " mm off the live round of the template " + sheet.Id
                             + ": its case head is at z " + SheetMath.Mm(drawnBounds.min.z) + " mm and its middle at x " + SheetMath.Mm(drawnBounds.center.x)
                             + ", y " + SheetMath.Mm(drawnBounds.center.y) + " mm, and the template's case head is at z " + SheetMath.Mm(wantMin.z)
                             + " mm on the bore. The game draws the round where it puts the template's, so it shows through the magazine and the gun. "
                             + "Put the case head at the root, the bullet toward +z.", Root);
                var root = Root;
                i.FixLabel = "Move the model onto the template's round";
                i.Fix = () =>
                {
                    var children = new List<UnityEngine.Object>();
                    foreach (Transform c in root.transform) children.Add(c);
                    ExportFix.Change("Move the model onto the template's round", children, () =>
                    {
                        foreach (Transform c in root.transform) c.localPosition += shift;
                    });
                };
            }
        }

        /// <summary>The most a round's model may sit off its template's live round, in meters (see SheetRound).</summary>
        const float OffTolerance = 0.002f;

        /// <summary>A size more than a third away from the template's.</summary>
        static bool Far(float have, float want) => want > 1e-5f && (have > want * 1.33f || have < want * 0.75f);
    }
}
