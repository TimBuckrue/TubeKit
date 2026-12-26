// Two item package documents compared field by field. Unity-free: the offline tests and the importer's round-trip
// check use it. Only what items.json holds is compared: the reader's own notes (Error, Skipped, Warnings, Broken,
// IconMissing, and an item's Index) are not.
using System;
using System.Collections.Generic;
using System.Globalization;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    internal static class PkgCompare
    {
        /// <summary>
        /// One line per difference, each starting with a JSON-style path such as "items[0].nodes[1].pos[2]". Numbers
        /// within tolerance of each other count as equal. Empty when the documents hold the same package.
        /// </summary>
        internal static List<string> Diff(PkgDoc a, PkgDoc b, float tolerance)
        {
            var d = new Differ(tolerance);
            if (a == null || b == null)
            {
                if (a != b) d.Out.Add("document: " + (a == null ? "null" : "a document") + " and " + (b == null ? "null" : "a document"));
                return d.Out;
            }
            d.Int("version", a.Version, b.Version);
            d.Int("minReader", a.MinReader, b.MinReader);
            d.Text("producer", a.Producer ?? "", b.Producer ?? "");
            d.Text("source", a.Source ?? "", b.Source ?? "");
            d.Each("materials", a.Materials, b.Materials, d.Material);
            d.Each("meshes", a.Meshes, b.Meshes, d.Mesh);
            d.Each("sounds", a.Sounds, b.Sounds, d.Sound);
            d.Each("definitions", a.Definitions, b.Definitions, d.Definition);
            d.Each("items", a.Items, b.Items, d.Item);
            d.Each("skins", a.Skins, b.Skins, d.Skin);
            return d.Out;
        }

        sealed class Differ
        {
            internal readonly List<string> Out = new List<string>();
            readonly float tol;

            internal Differ(float tolerance) { tol = Math.Max(0f, tolerance); }

            static string F(double x) => x.ToString("R", CultureInfo.InvariantCulture);
            static string Q(string s) => s == null ? "null" : "\"" + s + "\"";

            internal void Text(string p, string x, string y)
            {
                if (!string.Equals(x, y, StringComparison.Ordinal)) Out.Add(p + ": " + Q(x) + " and " + Q(y));
            }

            internal void Int(string p, long x, long y)
            {
                if (x != y) Out.Add(p + ": " + x + " and " + y);
            }

            internal void IntOpt(string p, int? x, int? y)
            {
                if (x.HasValue != y.HasValue || (x.HasValue && x.Value != y.Value))
                    Out.Add(p + ": " + (x.HasValue ? x.Value.ToString() : "null") + " and " + (y.HasValue ? y.Value.ToString() : "null"));
            }

            internal void Bool(string p, bool x, bool y)
            {
                if (x != y) Out.Add(p + ": " + (x ? "true" : "false") + " and " + (y ? "true" : "false"));
            }

            bool Close(float x, float y)
            {
                if (float.IsNaN(x) || float.IsNaN(y)) return float.IsNaN(x) && float.IsNaN(y);
                if (x == y) return true;
                return Math.Abs((double)x - y) <= tol;
            }

            internal void Num(string p, float x, float y)
            {
                if (!Close(x, y)) Out.Add(p + ": " + F(x) + " and " + F(y));
            }

            internal void NumOpt(string p, float? x, float? y)
            {
                if (x.HasValue != y.HasValue) Out.Add(p + ": " + (x.HasValue ? F(x.Value) : "null") + " and " + (y.HasValue ? F(y.Value) : "null"));
                else if (x.HasValue) Num(p, x.Value, y.Value);
            }

            internal void Vec(string p, float[] x, float[] y)
            {
                if (x == null || y == null)
                {
                    if (x != y) Out.Add(p + ": " + (x == null ? "null" : x.Length + " numbers") + " and " + (y == null ? "null" : y.Length + " numbers"));
                    return;
                }
                if (x.Length != y.Length) { Out.Add(p + ": " + x.Length + " numbers and " + y.Length); return; }
                for (int k = 0; k < x.Length; k++) Num(p + "[" + k + "]", x[k], y[k]);
            }

            internal void Strings(string p, List<string> x, List<string> y)
            {
                if (x.Count != y.Count) { Out.Add(p + ": " + x.Count + " entries and " + y.Count); return; }
                for (int k = 0; k < x.Count; k++) Text(p + "[" + k + "]", x[k], y[k]);
            }

            internal void Each<T>(string p, List<T> x, List<T> y, Action<string, T, T> each) where T : class
            {
                if (x.Count != y.Count) Out.Add(p + ": " + x.Count + " entries and " + y.Count);
                int n = Math.Min(x.Count, y.Count);
                for (int k = 0; k < n; k++)
                {
                    string q = p + "[" + k + "]";
                    if (x[k] == null || y[k] == null) { if (x[k] != y[k]) Out.Add(q + ": one is null"); continue; }
                    each(q, x[k], y[k]);
                }
            }

            /// <summary>null on both sides, or both present: false when the caller is done with p</summary>
            bool Both(string p, object x, object y)
            {
                if (x == null && y == null) return false;
                if (x == null || y == null) { Out.Add(p + ": " + (x == null ? "null" : "present") + " and " + (y == null ? "null" : "present")); return false; }
                return true;
            }

            internal void Material(string p, PkgMaterial x, PkgMaterial y)
            {
                Text(p + ".id", x.Id, y.Id);
                Text(p + ".base", x.Base, y.Base);
                Text(p + ".normal", x.Normal, y.Normal);
                Text(p + ".packed", x.Packed, y.Packed);
                Text(p + ".emissionMap", x.EmissionMap, y.EmissionMap);
                Vec(p + ".color", x.Color, y.Color);
                Num(p + ".normalScale", x.NormalScale, y.NormalScale);
                Num(p + ".roughness", x.Roughness, y.Roughness);
                Num(p + ".metal", x.Metal, y.Metal);
                Vec(p + ".emission", x.Emission, y.Emission);
                Num(p + ".cutout", x.Cutout, y.Cutout);
                Bool(p + ".twoSided", x.TwoSided, y.TwoSided);
                Text(p + ".blend", x.Blend, y.Blend);
                Vec(p + ".tiling", x.Tiling, y.Tiling);
                Vec(p + ".offset", x.Offset, y.Offset);
                // format 9
                Bool(p + ".lit", x.Lit, y.Lit);
                Num(p + ".vertexColors", x.VertexColors, y.VertexColors);
                IntOpt(p + ".decal", x.Decal, y.Decal);
                if (Both(p + ".particle", x.Particle, y.Particle))
                {
                    Bool(p + ".particle.flipbookBlending", x.Particle.FlipbookBlending, y.Particle.FlipbookBlending);
                    Vec(p + ".particle.cameraFade", x.Particle.CameraFade, y.Particle.CameraFade);
                }
            }

            internal void Mesh(string p, PkgMesh x, PkgMesh y)
            {
                Int(p + ".id", x.Id, y.Id);
                Text(p + ".name", x.Name, y.Name);
                Int(p + ".off", x.Off, y.Off);
                Int(p + ".len", x.Len, y.Len);
                Int(p + ".v", x.V, y.V);
                Int(p + ".i", x.I, y.I);
                Int(p + ".flags", x.Flags, y.Flags);
                if (x.Sub.Count != y.Sub.Count) Out.Add(p + ".sub: " + x.Sub.Count + " entries and " + y.Sub.Count);
                else
                    for (int k = 0; k < x.Sub.Count; k++)
                    {
                        var s = x.Sub[k];
                        var t = y.Sub[k];
                        bool same = s != null && t != null && s.Length == t.Length;
                        if (same) for (int j = 0; j < s.Length; j++) if (s[j] != t[j]) same = false;
                        if (!same) Out.Add(p + ".sub[" + k + "]: [" + Join(s) + "] and [" + Join(t) + "]");
                    }
                Vec(p + ".bounds", x.Bounds, y.Bounds);
            }

            static string Join(int[] a) => a == null ? "null" : string.Join(", ", a);

            internal void Sound(string p, PkgSound x, PkgSound y)
            {
                Text(p + ".id", x.Id, y.Id);
                Text(p + ".file", x.File, y.File);
            }

            internal void Item(string p, PkgItem x, PkgItem y)
            {
                Text(p + ".id", x.Id, y.Id);
                Text(p + ".contentId", x.ContentId, y.ContentId);
                Text(p + ".kind", x.Kind, y.Kind);
                Text(p + ".name", x.Name, y.Name);
                Num(p + ".mass", x.Mass, y.Mass);
                NumOpt(p + ".recoilMass", x.RecoilMass, y.RecoilMass);
                Num(p + ".drag", x.Drag, y.Drag);
                Num(p + ".angularDrag", x.AngularDrag, y.AngularDrag);
                Bool(p + ".gravity", x.Gravity, y.Gravity);
                Bool(p + ".kinematic", x.Kinematic, y.Kinematic);
                Each(p + ".nodes", x.Nodes, y.Nodes, Node);
                Each(p + ".toggles", x.Toggles, y.Toggles, Toggle);
                if (Both(p + ".grab", x.Grab, y.Grab)) Grab(p + ".grab", x.Grab, y.Grab);
                if (Both(p + ".attachment", x.Attachment, y.Attachment)) Attachment(p + ".attachment", x.Attachment, y.Attachment);
                var keys = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var k in x.Sounds.Keys) keys.Add(k);
                foreach (var k in y.Sounds.Keys) keys.Add(k);
                foreach (var k in keys)
                {
                    x.Sounds.TryGetValue(k, out var sx);
                    y.Sounds.TryGetValue(k, out var sy);
                    Text(p + ".sounds." + k, sx, sy);
                }
                if (Both(p + ".vendo", x.Vendo, y.Vendo)) Vendo(p + ".vendo", x.Vendo, y.Vendo);
                if (Both(p + ".hub", x.Hub, y.Hub)) Hub(p + ".hub", x.Hub, y.Hub);
                if (Array.IndexOf(PackageReader.TemplateKinds, x.Kind) >= 0 && x.Kind == y.Kind) Bool(p + ".hasMass", x.HasMass, y.HasMass);
                if (Both(p + ".round", x.Round, y.Round)) Round(p + ".round", x.Round, y.Round);
                if (Both(p + ".magazine", x.Magazine, y.Magazine)) Magazine(p + ".magazine", x.Magazine, y.Magazine);
                if (Both(p + ".firearm", x.Firearm, y.Firearm)) Firearm(p + ".firearm", x.Firearm, y.Firearm);
                if (Both(p + ".gloves", x.Gloves, y.Gloves)) Gloves(p + ".gloves", x.Gloves, y.Gloves);
                if (Both(p + ".melee", x.Melee, y.Melee)) Melee(p + ".melee", x.Melee, y.Melee);
                if (Both(p + ".muzzleDevice", x.MuzzleDevice, y.MuzzleDevice)) MuzzleDevice(p + ".muzzleDevice", x.MuzzleDevice, y.MuzzleDevice);
                Each(p + ".handShapes", x.HandShapes, y.HandShapes, HandShape);
            }

            void HandShape(string p, PkgHandShape x, PkgHandShape y)
            {
                Text(p + ".grabPoint", x.GrabPoint, y.GrabPoint);
                Text(p + ".shape", x.Shape, y.Shape);
                if (Both(p + ".left", x.Left, y.Left)) Hand(p + ".left", x.Left, y.Left);
                if (Both(p + ".right", x.Right, y.Right)) Hand(p + ".right", x.Right, y.Right);
            }

            /// <summary>a hand's joints by name, so two writers' orders of the same joints are the same hand</summary>
            void Hand(string p, PkgHand x, PkgHand y)
            {
                Text(p + ".base", x.Base, y.Base);
                var keys = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var kv in x.Joints) keys.Add(kv.Key);
                foreach (var kv in y.Joints) keys.Add(kv.Key);
                foreach (var k in keys) Vec(p + ".joints." + k, Joint(x, k), Joint(y, k));
                Vec(p + ".wrist.move", x.WristMove, y.WristMove);
                Vec(p + ".wrist.turn", x.WristTurn, y.WristTurn);
            }

            static float[] Joint(PkgHand h, string name)
            {
                foreach (var kv in h.Joints) if (kv.Key == name) return kv.Value;
                return null;
            }

            internal void Definition(string p, PkgDefinition x, PkgDefinition y)
            {
                Text(p + ".kind", x.Kind, y.Kind);
                Text(p + ".id", x.Id, y.Id);
                Text(p + ".name", x.Name, y.Name);
                Text(p + ".template", x.Template, y.Template);
                Text(p + ".contentId", x.ContentId, y.ContentId);
            }

            void BoolOpt(string p, bool? x, bool? y)
            {
                if (x != y) Out.Add(p + ": " + (x.HasValue ? (x.Value ? "true" : "false") : "null") + " and " + (y.HasValue ? (y.Value ? "true" : "false") : "null"));
            }

            void NamesOpt(string p, List<string> x, List<string> y)
            {
                if (Both(p, x, y)) Strings(p, x, y);
            }

            /// <summary>format 8: a skin's ID, name, items, and materials</summary>
            internal void Skin(string p, PkgSkin x, PkgSkin y)
            {
                Text(p + ".id", x.Id, y.Id);
                Text(p + ".name", x.Name, y.Name);
                Strings(p + ".items", x.Items, y.Items);
                Each(p + ".materials", x.Materials, y.Materials, SkinMaterial);
            }

            void SkinMaterial(string p, PkgSkinMaterial x, PkgSkinMaterial y)
            {
                Text(p + ".material", x.Material, y.Material);
                Text(p + ".mode", x.Mode, y.Mode);
                Text(p + ".base", x.Base, y.Base);
                Text(p + ".normal", x.Normal, y.Normal);
                Text(p + ".packed", x.Packed, y.Packed);
                Vec(p + ".color", x.Color, y.Color);
                NumOpt(p + ".normalScale", x.NormalScale, y.NormalScale);
            }

            /// <summary>format 7: a glove's template and material</summary>
            void Gloves(string p, PkgGloves x, PkgGloves y)
            {
                Text(p + ".template", x.Template, y.Template);
                Text(p + ".material.base", x.Base, y.Base);
                Text(p + ".material.normal", x.Normal, y.Normal);
                Text(p + ".material.packed", x.Packed, y.Packed);
                Vec(p + ".material.color", x.Color, y.Color);
                NumOpt(p + ".material.normalScale", x.NormalScale, y.NormalScale);
            }

            /// <summary>format 10: a melee weapon's template, values, grip, and blades</summary>
            void Melee(string p, PkgMelee x, PkgMelee y)
            {
                Text(p + ".template", x.Template, y.Template);
                Text(p + ".hideTemplate", x.HideTemplate, y.HideTemplate);
                Text(p + ".colliders", x.Colliders, y.Colliders);
                NumOpt(p + ".bluntDamage", x.BluntDamage, y.BluntDamage);
                Text(p + ".points.grip", x.Grip, y.Grip);
                Each(p + ".blades", x.Blades, y.Blades, (q, a, b) =>
                {
                    IntOpt(q + ".index", a.Index, b.Index);
                    Text(q + ".node", a.Node, b.Node);
                    NumOpt(q + ".length", a.Length, b.Length);
                    NumOpt(q + ".width", a.Width, b.Width);
                    NumOpt(q + ".sharpness", a.Sharpness, b.Sharpness);
                    Text(q + ".colliders", a.Colliders, b.Colliders);
                });
            }

            /// <summary>format 10: a muzzle device's template, values, and points by name</summary>
            void MuzzleDevice(string p, PkgMuzzleDevice x, PkgMuzzleDevice y)
            {
                Text(p + ".template", x.Template, y.Template);
                Text(p + ".hideTemplate", x.HideTemplate, y.HideTemplate);
                Text(p + ".colliders", x.Colliders, y.Colliders);
                BoolOpt(p + ".suppressed", x.Suppressed, y.Suppressed);
                NumOpt(p + ".flashSuppression", x.FlashSuppression, y.FlashSuppression);
                NumOpt(p + ".smokeSuppression", x.SmokeSuppression, y.SmokeSuppression);
                NumOpt(p + ".inaccuracyMOA", x.InaccuracyMOA, y.InaccuracyMOA);
                var keys = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var k in x.Points.Keys) keys.Add(k);
                foreach (var k in y.Points.Keys) keys.Add(k);
                foreach (var k in keys)
                {
                    x.Points.TryGetValue(k, out var a);
                    y.Points.TryGetValue(k, out var b);
                    Text(p + ".points." + k, a, b);
                }
            }

            void Round(string p, PkgRound x, PkgRound y)
            {
                Text(p + ".template", x.Template, y.Template);
                Text(p + ".caliber", x.Caliber, y.Caliber);
                NamesOpt(p + ".liveNodes", x.LiveNodes, y.LiveNodes);
                NamesOpt(p + ".spentNodes", x.SpentNodes, y.SpentNodes);
                IntOpt(p + ".projectiles", x.Projectiles, y.Projectiles);
                NumOpt(p + ".velocity", x.Velocity, y.Velocity);
                NumOpt(p + ".velocityScale", x.VelocityScale, y.VelocityScale);
                NumOpt(p + ".pressureScale", x.PressureScale, y.PressureScale);
                NumOpt(p + ".recoilScale", x.RecoilScale, y.RecoilScale);
                NumOpt(p + ".spread", x.Spread, y.Spread);
                NumOpt(p + ".inaccuracy", x.Inaccuracy, y.Inaccuracy);
                if (Both(p + ".projectile", x.Projectile, y.Projectile))
                {
                    string q = p + ".projectile";
                    NumOpt(q + ".mass", x.Projectile.Mass, y.Projectile.Mass);
                    NumOpt(q + ".diameter", x.Projectile.Diameter, y.Projectile.Diameter);
                    NumOpt(q + ".length", x.Projectile.Length, y.Projectile.Length);
                    NumOpt(q + ".damageScale", x.Projectile.DamageScale, y.Projectile.DamageScale);
                    NumOpt(q + ".dragScale", x.Projectile.DragScale, y.Projectile.DragScale);
                }
                Bool(p + ".inLoot", x.InLoot, y.InLoot);
            }

            void Magazine(string p, PkgMagazine x, PkgMagazine y)
            {
                Text(p + ".template", x.Template, y.Template);
                Text(p + ".fit", x.Fit, y.Fit);
                IntOpt(p + ".capacity", x.Capacity, y.Capacity);
                IntOpt(p + ".visibleRounds", x.VisibleRounds, y.VisibleRounds);
                Text(p + ".hideTemplate", x.HideTemplate, y.HideTemplate);
                Strings(p + ".hideTemplate", x.HideTemplateNames, y.HideTemplateNames);
                Text(p + ".follower", x.Follower, y.Follower);
                BoolOpt(p + ".spring", x.Spring, y.Spring);
                if (Both(p + ".stack", x.Stack, y.Stack))
                {
                    string q = p + ".stack";
                    NumOpt(q + ".spacing", x.Stack.Spacing, y.Stack.Spacing);
                    NumOpt(q + ".straight", x.Stack.Straight, y.Stack.Straight);
                    NumOpt(q + ".curveRadius", x.Stack.CurveRadius, y.Stack.CurveRadius);
                    Bool(q + ".curveRadius null", x.Stack.Straighten, y.Stack.Straighten);
                    Vec(q + ".perRound.pos", x.Stack.PerRoundPos, y.Stack.PerRoundPos);
                    Vec(q + ".perRound.rot", x.Stack.PerRoundRot, y.Stack.PerRoundRot);
                    Vec(q + ".top.pos", x.Stack.TopPos, y.Stack.TopPos);
                    Vec(q + ".top.rot", x.Stack.TopRot, y.Stack.TopRot);
                    Vec(q + ".topSteps", x.Stack.TopSteps, y.Stack.TopSteps);
                    NumOpt(q + ".lean", x.Stack.Lean, y.Stack.Lean);
                }
                Text(p + ".colliders", x.Colliders, y.Colliders);
                Bool(p + ".inLoot", x.InLoot, y.InLoot);
                NamesOpt(p + ".calibers", x.Calibers, y.Calibers);
            }

            void Firearm(string p, PkgFirearm x, PkgFirearm y)
            {
                Text(p + ".template", x.Template, y.Template);
                Each(p + ".parts", x.Parts, y.Parts, Part);
                Text(p + ".hideTemplate", x.HideTemplate, y.HideTemplate);
                Strings(p + ".hideTemplate", x.HideTemplateNames, y.HideTemplateNames);
                Text(p + ".colliders", x.Colliders, y.Colliders);
                var keys = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var k in x.Points.Keys) keys.Add(k);
                foreach (var k in y.Points.Keys) keys.Add(k);
                foreach (var k in keys)
                {
                    x.Points.TryGetValue(k, out var nx);
                    y.Points.TryGetValue(k, out var ny);
                    Text(p + ".points." + k, nx, ny);
                }
                Each(p + ".rails", x.Rails, y.Rails, (q, a, b) =>
                {
                    Text(q + ".name", a.Name, b.Name);
                    Text(q + ".node", a.Node, b.Node);
                    Num(q + ".length", a.Length, b.Length);
                    Text(q + ".type", a.Type, b.Type);
                });
                NumOpt(p + ".slideTravel", x.SlideTravel, y.SlideTravel);
                NumOpt(p + ".recoilFactor", x.RecoilFactor, y.RecoilFactor);
                NumOpt(p + ".inaccuracyMOA", x.InaccuracyMOA, y.InaccuracyMOA);
                Text(p + ".shotSoundFrom", x.ShotSoundFrom, y.ShotSoundFrom);
                Bool(p + ".keepTags", x.KeepTags, y.KeepTags);
                NamesOpt(p + ".calibers", x.Calibers, y.Calibers);
                NamesOpt(p + ".fits", x.Fits, y.Fits);
                NamesOpt(p + ".muzzleMounts", x.MuzzleMounts, y.MuzzleMounts);
                NumOpt(p + ".muzzleThreadLength", x.MuzzleThreadLength, y.MuzzleThreadLength);
                foreach (var c in PackageReader.HandControls)
                {
                    string a = null, b = null;
                    if (x.Hands != null) x.Hands.TryGetValue(c, out a);
                    if (y.Hands != null) y.Hands.TryGetValue(c, out b);
                    Text(p + ".hands." + c, a, b);
                }
            }

            void Part(string p, PkgPart x, PkgPart y)
            {
                Text(p + ".part", x.Part, y.Part);
                Text(p + ".role", x.Role, y.Role);
                Text(p + ".node", x.Node, y.Node);
                Bool(p + ".pivot", x.Pivot, y.Pivot);
                if (Both(p + ".motion", x.Motion, y.Motion))
                {
                    Text(p + ".motion.type", x.Motion.Type, y.Motion.Type);
                    Text(p + ".motion.axis", x.Motion.Axis, y.Motion.Axis);
                    Vec(p + ".motion.at", x.Motion.At, y.Motion.At);
                }
            }

            void Node(string p, PkgNode x, PkgNode y)
            {
                Text(p + ".name", x.Name, y.Name);
                Text(p + ".parent", x.Parent, y.Parent);
                Vec(p + ".pos", x.Pos, y.Pos);
                Vec(p + ".rot", x.Rot, y.Rot);
                Vec(p + ".scale", x.Scale, y.Scale);
                IntOpt(p + ".mesh", x.Mesh, y.Mesh);
                Text(p + ".primitive", x.Primitive, y.Primitive);
                if (Both(p + ".gamePart", x.GamePart, y.GamePart))
                {
                    Text(p + ".gamePart.item", x.GamePart.Item, y.GamePart.Item);
                    Text(p + ".gamePart.part", x.GamePart.Part, y.GamePart.Part);
                    Bool(p + ".gamePart.colliders", x.GamePart.Colliders, y.GamePart.Colliders);
                }
                if (Both(p + ".mountCover", x.MountCover, y.MountCover))
                {
                    Text(p + ".mountCover.mount", x.MountCover.Mount, y.MountCover.Mount);
                    Text(p + ".mountCover.whileMounted", x.MountCover.WhileMounted, y.MountCover.WhileMounted);
                }
                Strings(p + ".materials", x.Materials, y.Materials);
                Bool(p + ".castShadows", x.CastShadows, y.CastShadows);
                Each(p + ".colliders", x.Colliders, y.Colliders, Collider);
                if (Both(p + ".light", x.Light, y.Light)) Light(p + ".light", x.Light, y.Light);
                if (Both(p + ".laser", x.Laser, y.Laser)) Laser(p + ".laser", x.Laser, y.Laser);
                if (Both(p + ".reflex", x.Reflex, y.Reflex)) Reflex(p + ".reflex", x.Reflex, y.Reflex);
                if (Both(p + ".scope", x.Scope, y.Scope)) Scope(p + ".scope", x.Scope, y.Scope);
                if (Both(p + ".mount", x.Mount, y.Mount))
                {
                    Text(p + ".mount.type", x.Mount.Type, y.Mount.Type);
                    Num(p + ".mount.length", x.Mount.Length, y.Mount.Length);
                }
                Text(p + ".showWhen", x.ShowWhen, y.ShowWhen);
                Text(p + ".role", x.Role, y.Role);
            }

            // ---- format 6: a node's working part
            void Laser(string p, PkgLaser x, PkgLaser y)
            {
                Text(p + ".copyFrom", x.CopyFrom, y.CopyFrom);
                Vec(p + ".color", x.Color, y.Color);
                NumOpt(p + ".range", x.Range, y.Range);
                Bool(p + ".on", x.On, y.On);
            }

            void Reflex(string p, PkgReflex x, PkgReflex y)
            {
                Text(p + ".copyFrom", x.CopyFrom, y.CopyFrom);
                BoolOpt(p + ".holographic", x.Holographic, y.Holographic);
                NumOpt(p + ".distance", x.Distance, y.Distance);
                Text(p + ".reticle", x.Reticle, y.Reticle);
                Num(p + ".reticleSize", x.ReticleSize, y.ReticleSize);
                if (Both(p + ".colors", x.Colors, y.Colors))
                {
                    if (x.Colors.Count != y.Colors.Count) Out.Add(p + ".colors: " + x.Colors.Count + " entries and " + y.Colors.Count);
                    else for (int k = 0; k < x.Colors.Count; k++) Vec(p + ".colors[" + k + "]", x.Colors[k], y.Colors[k]);
                }
                if (Both(p + ".brightness", x.Brightness, y.Brightness))
                {
                    if (x.Brightness.Count != y.Brightness.Count) Out.Add(p + ".brightness: " + x.Brightness.Count + " entries and " + y.Brightness.Count);
                    else for (int k = 0; k < x.Brightness.Count; k++) Num(p + ".brightness[" + k + "]", x.Brightness[k], y.Brightness[k]);
                }
            }

            void Scope(string p, PkgScope x, PkgScope y)
            {
                Text(p + ".copyFrom", x.CopyFrom, y.CopyFrom);
                Text(p + ".objective", x.Objective, y.Objective);
                Text(p + ".ring", x.Ring, y.Ring);
                Vec(p + ".zoom", x.Zoom, y.Zoom);
                NumOpt(p + ".fieldOfView", x.FieldOfView, y.FieldOfView);
                NumOpt(p + ".ringTurn", x.RingTurn, y.RingTurn);
                Text(p + ".reticle", x.Reticle, y.Reticle);
                Num(p + ".reticleSize", x.ReticleSize, y.ReticleSize);
            }

            void Collider(string p, PkgCollider x, PkgCollider y)
            {
                Text(p + ".shape", x.Shape, y.Shape);
                Vec(p + ".center", x.Center, y.Center);
                Vec(p + ".size", x.Size, y.Size);
                Num(p + ".radius", x.Radius, y.Radius);
                Num(p + ".height", x.Height, y.Height);
                Int(p + ".axis", x.Axis, y.Axis);
                IntOpt(p + ".mesh", x.Mesh, y.Mesh);
                Text(p + ".surface", x.Surface, y.Surface);
            }

            void Light(string p, PkgLight x, PkgLight y)
            {
                Text(p + ".type", x.Type, y.Type);
                Vec(p + ".color", x.Color, y.Color);
                Num(p + ".intensity", x.Intensity, y.Intensity);
                Num(p + ".range", x.Range, y.Range);
                Num(p + ".spotAngle", x.SpotAngle, y.SpotAngle);
                NumOpt(p + ".innerAngle", x.InnerAngle, y.InnerAngle);
                Bool(p + ".shadows", x.Shadows, y.Shadows);
            }

            void Toggle(string p, PkgToggle x, PkgToggle y)
            {
                Text(p + ".name", x.Name, y.Name);
                Text(p + ".button", x.Button, y.Button);
                Bool(p + ".on", x.On, y.On);
                Bool(p + ".whileAttached", x.WhileAttached, y.WhileAttached);
                Num(p + ".maxPress", x.MaxPress, y.MaxPress);
                Text(p + ".soundOn", x.SoundOn, y.SoundOn);
                Text(p + ".soundOff", x.SoundOff, y.SoundOff);
            }

            void Grab(string p, PkgGrab x, PkgGrab y)
            {
                Bool(p + ".distance", x.Distance, y.Distance);
                Bool(p + ".distanceWhileKinematic", x.DistanceWhileKinematic, y.DistanceWhileKinematic);
                Bool(p + ".twoHanded", x.TwoHanded, y.TwoHanded);
                Bool(p + ".volume", x.Volume, y.Volume);
                Bool(p + ".pullToPalm", x.PullToPalm, y.PullToPalm);
                Each(p + ".points", x.Points, y.Points, GrabPoint);
            }

            void GrabPoint(string p, PkgGrabPoint x, PkgGrabPoint y)
            {
                Text(p + ".name", x.Name, y.Name);
                Text(p + ".node", x.Node, y.Node);
                Text(p + ".copyFrom", x.CopyFrom, y.CopyFrom);
                Text(p + ".copyPoint", x.CopyPoint, y.CopyPoint);
                Vec(p + ".pos", x.Pos, y.Pos);
                Vec(p + ".rot", x.Rot, y.Rot);
                Text(p + ".shape", x.Shape, y.Shape);
                Num(p + ".edgeLength", x.EdgeLength, y.EdgeLength);
                Bool(p + ".slide", x.Slide, y.Slide);
                Bool(p + ".nearOnly", x.NearOnly, y.NearOnly);
                Text(p + ".hands", x.Hands, y.Hands);
                Num(p + ".distanceMultiplier", x.DistanceMultiplier, y.DistanceMultiplier);
                Int(p + ".copiesAround", x.CopiesAround, y.CopiesAround);
                Vec(p + ".copiesAxis", x.CopiesAxis, y.CopiesAxis);
            }

            void Attachment(string p, PkgAttachment x, PkgAttachment y)
            {
                Text(p + ".kind", x.Kind, y.Kind);
                Strings(p + ".mounts", x.Mounts, y.Mounts);
                Vec(p + ".railFootprint", x.RailFootprint, y.RailFootprint);
                Bool(p + ".allowDirectGrab", x.AllowDirectGrab, y.AllowDirectGrab);
                Text(p + ".railSoundsFrom", x.RailSoundsFrom, y.RailSoundsFrom);
            }

            void Vendo(string p, PkgVendo x, PkgVendo y)
            {
                Text(p + ".name", x.Name, y.Name);
                Text(p + ".type", x.Type, y.Type);
                Strings(p + ".folders", x.Folders, y.Folders);
                Strings(p + ".related", x.Related, y.Related);
                Text(p + ".description", x.Description ?? "", y.Description ?? "");
                Text(p + ".icon", x.Icon, y.Icon);
            }

            static List<string> Levels(List<string> list)
            {
                var set = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var l in list)
                {
                    if (l == HubMath.All)
                    {
                        foreach (var c in HubMath.CampaignLevels) if (c != HubMath.NoVendoLevel) set.Add(c);
                    }
                    else set.Add(HubMath.AssetName(l));
                }
                return new List<string>(set);
            }

            void Hub(string p, PkgHub x, PkgHub y)
            {
                IntOpt(p + ".price.meat", x.Meat, y.Meat);
                IntOpt(p + ".price.mustard", x.Mustard, y.Mustard);
                IntOpt(p + ".price.metal", x.Metal, y.Metal);
                IntOpt(p + ".unlockLevel", x.UnlockLevel, y.UnlockLevel);
                // the levels as the game takes them: asset names, "all" for the campaign's levels with a VendO, in any order
                Strings(p + ".chip.levels", Levels(x.ChipLevels), Levels(y.ChipLevels));
                if (x.ChipLevels.Count > 0 || y.ChipLevels.Count > 0) Num(p + ".chip.chance", x.ChipChance, y.ChipChance);
            }
        }
    }
}
