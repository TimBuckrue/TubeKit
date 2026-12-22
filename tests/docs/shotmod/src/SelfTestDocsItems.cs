// Suite "docs-items": the Rail Kit's attachments on a game rifle (start-what-is-tubekit.md, item-rail-light.md,
// item-rail-attachment.md, and the item pages of format 6: see "the item pages" below for their pictures, made from the
// package items\parts). In the Indoor Range a game M4A1 is held level at chest height, 1.4 m in front of the
// VendO (the room the player starts in, lit), its barrel toward a wall 1.5 to 5 m away so the light's beam lands on it.
//   rail_light_on_rail        the whole rifle from its right side, level, the Rail Light on its top rail switched on, the
//                             rifle about two thirds of the frame's width
//   rail_light_on_rail_close  the light from behind and to the right, along the barrel: the lit lens and the beam's spot
//   rail_cover_on_rail        the Rail Cover on the rifle's rear top rail, from its right side
// Each picture has a key and a fill light of its own, tuned until the subject reads (Docs.Frame), and checks that the
// subject spans a sensible share of the frame and is neither dark nor washed out. The game's rifle is spawned in the
// game, never copied. Left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsItems
    {
        const string Rifle = "extref://footlong.base/M4A1";

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("loading the Indoor Range", 480f);
            yield return run.WaitForHub();
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();

            run.Stage("a rifle with the Rail Light", 180f);
            var s = Docs.RangeSpawner();
            var screen = s != null ? s.VendOS.GetComponent<RectTransform>() : null;
            if (!run.Check("the range has a VendO to stand the rifle in front of", screen != null)) yield break;
            var outward = Vector3.ProjectOnPlane(-screen.forward, Vector3.up).normalized;
            var spot = screen.position + outward * 1.4f;
            float? floor = Docs.FloorUnder(spot);
            if (!run.Check("there is a floor in front of the VendO", floor != null, $"nothing under {spot}")) yield break;
            spot.y = floor.Value + 1.2f;
            var aim = Aim(spot, outward);
            var pose = Quaternion.LookRotation(aim, Vector3.up);
            // TUBEKIT_DOCS_ONLY=sights: the reflex sight's and the scope's pictures only, for work on them
            if (Environment.GetEnvironmentVariable("TUBEKIT_DOCS_ONLY") == "sights")
            {
                var side = Vector3.Cross(Vector3.up, aim).normalized;
                yield return ReflexPicture(run, spot, side);
                yield return ScopePictures(run, spot, side);
                run.ClearEverything();
                yield break;
            }
            GameObject gun = null, light = null;
            yield return run.Spawn(Rifle, spot, g => gun = g, 60f);
            if (!run.Check("a game M4A1 spawned", gun != null)) yield break;
            // held as TubeKit's own gun suites hold one (tests\templates): put in place, then the game's own kinematic
            // switch on its body through run.Arms.Steady, which also puts it back if anything moves it. Run 3 pinned it by
            // setting its Unity pose every step, which the game's own body (VirtualRigidbody) ignored: it fell, light and all
            Docs.Put(gun, spot, pose);
            run.Check("the rifle is held still by the game's own switch", run.Arms.Steady(gun));
            yield return run.WaitGame(0.3f);
            var mount = TopRail(gun, front: true);
            if (!run.Check("the rifle has a top rail", mount != null, mount != null ? mount.name : "no 1913 rail on its top")) yield break;
            // spawned at the rail itself, so it has no fall behind it when it is put on
            yield return run.Spawn(Docs.Id("RailLight"), mount.transform.position + mount.transform.up * 0.02f, g => light = g, 60f);
            if (!run.Check("the Rail Kit's Rail Light spawned", light != null)) yield break;

            var lit = Docs.Built(light);
            string held = null;
            yield return PutOn(run, light, mount, w => held = w);
            if (!run.Check("the Rail Light stays on the rail: its attach point on the rail line a second later", held == null, held ?? ""))
            { yield return Failed(run, gun, "rail_light"); yield break; }
            bool on = lit != null && lit.SetToggle("Light", true);
            yield return run.WaitGame(0.5f);
            run.Check("the Rail Light is switched on", on && lit.IsOn("Light"), lit == null ? "TubeKit built no item for it" : $"on {lit.IsOn("Light")}");
            var beam = light.GetComponentsInChildren<Light>(false).FirstOrDefault();
            run.Check("its beam shines", beam != null && beam.isActiveAndEnabled && beam.intensity > 0f, beam == null ? "no light shown" : $"intensity {beam.intensity}");
            run.Check("the rifle stays where it was put", Vector3.Distance(gun.transform.position, spot) < 0.01f, $"{Vector3.Distance(gun.transform.position, spot):F3} m away");

            var right = gun.transform.right;
            // the check render measures the subject's own pixels: run 2's good framing of the rifle measured 41 %
            yield return Docs.Frame(run, "rail_light_on_rail", new[] { gun, light }, right,
                                    new Docs.Look { Elevation = 0f, WidthShare = 0.7f, MinShare = 0.35f, MaxShare = 0.9f });
            if (!OnRail(light, mount, out string off)) run.Check("the Rail Light was still on the rail for the picture", false, off);
            // from the front and to the right, so the lit lens shows (the light's own body is black metal)
            yield return Docs.Frame(run, "rail_light_on_rail_close", new[] { light }, right + gun.transform.forward * 1.1f,
                                    new Docs.Look { Elevation = 8f, WidthShare = 0.3f, MinShare = 0.15f, MaxShare = 0.6f, MinBrightness = 40f });

            run.Stage("the Rail Cover on the rail", 120f);
            try { lit.Destroy(); } catch (Exception) { UnityEngine.Object.Destroy(light); }
            yield return null;
            GameObject cover = null;
            var rear = TopRail(gun, front: false) ?? mount;
            yield return run.Spawn(Docs.Id("RailCover"), rear.transform.position + rear.transform.up * 0.02f, g => cover = g, 60f);
            string coverHeld = cover == null ? "not spawned" : null;
            if (cover != null) yield return PutOn(run, cover, rear, w => coverHeld = w);
            if (run.Check("the Rail Cover stays on the rifle's top rail", coverHeld == null, coverHeld ?? ""))
                yield return Docs.Frame(run, "rail_cover_on_rail", new[] { cover }, right,
                                        new Docs.Look { Elevation = 10f, WidthShare = 0.3f, MinShare = 0.15f, MaxShare = 0.6f });
            else yield return Failed(run, gun, "rail_cover");
            Remove(cover);
            yield return null;

            // the item pages' attachments (items\parts): each on the rifle, one at a time, then the scope on a rifle of its own
            yield return PartPages(run, gun, rear, right, spot);
            run.ClearEverything();
        }

        // ------------------------------------------------------------------------------------------------ the item pages
        // item-rail-laser.md, item-foregrip.md, item-mount-on-item.md, item-mount-type.md, item-reflex-sight.md, item-scope.md
        //   rail_laser_on_rail       the Rail Laser on the rifle's bottom rail, switched on, the rifle and the beam to the wall
        //                            from the right, a little above
        //   rail_laser_dot           the laser's dot on the wall, close
        //   foregrip_on_rail         the Foregrip on the rifle's bottom rail, from the right
        //   riser_with_cover         the Riser on the rifle's rear top rail and the Rail Cover on the Riser's own mount
        //   dovetail_block_on_riser  the Dovetail Riser on the rear top rail and the Dovetail Block on its mount; the rifle's own
        //                            rail refuses the block (a check)
        //   reflex_sight_through     the Reflex Sight on a Rail Kit rifle turned down the range's longest clear line, seen from
        //                            12 cm behind its lens along its line
        //   scope_1x, scope_6x       the Scope on a Rail Kit rifle held up to an eye at standing height and turned down the range,
        //                            at its lowest and highest zoom (the game's scope camera draws while the head looks through it)
        // The items are the format 6 package items\parts, read in Awake (LoadParts), built with mod.Items.Build.
        internal static ItemPackage Parts;

        /// <summary>items\parts beside the DLL, read in Awake as the package's mount type Dovetail is made then. One log line when it is not read</summary>
        internal static void LoadParts(RailKitPlugin plugin)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(plugin.Info.Location) ?? "";
                Parts = plugin.Mod.Items.LoadPackage(System.IO.Path.Combine(dir, "items", "parts"));
                if (!Parts.Status.IsAvailable) plugin.Mod.Log.Warning("Rail Kit cannot read the item pages' attachments (items\\parts): " + Parts.Status.Reason);
            }
            catch (Exception e) { plugin.Mod.Log.Warning("Rail Kit's items\\parts: " + e.Message); }
        }

        static BuiltItem BuildPart(SelfTestRun run, string id, Vector3 at, Quaternion rot)
        {
            var it = Parts != null && Parts.Status.IsAvailable ? Parts.Item(id) : null;
            if (!run.Check($"the item pages' {id} is in items\\parts", it != null, Parts == null ? "items\\parts was not read" : Parts.Status.Reason ?? "")) return null;
            BuiltItem b = null;
            try { b = Docs.Mod.Items.Build(it, at, rot); }
            catch (Exception e) { run.Log("building " + id + ": " + e.Message); }
            run.Check($"TubeKit built the {id}", b != null && b.Root != null);
            return b != null && b.Root != null ? b : null;
        }

        static void Remove(GameObject go)
        {
            if (go == null) return;
            var b = Docs.Built(go);
            try { if (b != null) b.Destroy(); else UnityEngine.Object.Destroy(go); }
            catch (Exception) { UnityEngine.Object.Destroy(go); }
        }

        static void Remove(BuiltItem b)
        {
            if (b == null) return;
            try { b.Destroy(); } catch (Exception) { if (b.Root != null) UnityEngine.Object.Destroy(b.Root); }
        }

        /// <summary>the mount an item carries (a riser's): the first under its root</summary>
        static AttachmentMount OwnMount(BuiltItem b) => b != null && b.Root != null ? b.Root.GetComponentsInChildren<AttachmentMount>(true).FirstOrDefault() : null;

        /// <summary>a bottom rail of the gun, the front one (on the handguard): its y points down</summary>
        static AttachmentMount BottomRail(GameObject gun)
        {
            return gun.GetComponentsInChildren<AttachmentMount>(true)
                .Where(m => m.Mounts.Any(x => x.IsRail) && Vector3.Dot(m.transform.up, Vector3.up) < -0.8f)
                .OrderByDescending(m => Vector3.Dot(m.transform.position - gun.transform.position, gun.transform.forward)).FirstOrDefault();
        }

        static IEnumerator PartPages(SelfTestRun run, GameObject gun, AttachmentMount rear, Vector3 right, Vector3 spot)
        {
            run.Stage("the item pages' attachments", 60f);
            foreach (var f in new[] { ItemFeatures.Lasers, ItemFeatures.Sights, ItemFeatures.Scopes, ItemFeatures.Foregrips, ItemFeatures.MountTypes })
                run.Check(f.Name + " works on this game build", f.IsAvailable, f.ToString());
            run.Check("items\\parts was read: seven attachments, nothing skipped", Parts != null && Parts.Status.IsAvailable && Parts.Items.Count == 7 && Parts.Skipped.Count == 0,
                      Parts == null ? "not read" : $"{Parts.Status}; {Parts.Items.Count} items; {Parts.Skipped.Count} skipped");
            var bottom = BottomRail(gun);
            run.Check("the rifle has a bottom rail", bottom != null);
            var up = Vector3.up * 0.25f;

            // ---- the laser
            if (bottom != null)
            {
                run.Stage("the Rail Laser on the bottom rail", 180f);
                var laser = BuildPart(run, "RailLaser", spot + up, Quaternion.identity);
                if (laser != null)
                {
                    string held = null;
                    yield return PutOn(run, laser.Root, bottom, w => held = w);
                    if (run.Check("the Rail Laser stays on the bottom rail", held == null, held ?? ""))
                    {
                        bool on = laser.SetLaser(true);
                        yield return run.WaitGame(0.5f);
                        run.Check("the Rail Laser is switched on", on && laser.IsLaserOn, $"SetLaser {on}, on {laser.IsLaserOn}");
                        var beam = laser.Node("Laser");
                        var skip = CompoundRoot(gun);
                        var hit = beam == null ? default(RaycastHit) : Physics.RaycastAll(beam.position, beam.forward, 60f, ~0, QueryTriggerInteraction.Ignore)
                            .Where(h => h.collider != null && !h.collider.transform.IsChildOf(skip) && !h.collider.transform.IsChildOf(laser.Root.transform))
                            .OrderBy(h => h.distance).FirstOrDefault();
                        bool lands = hit.collider != null && hit.distance > 1f && hit.distance < 8f;
                        run.Check("its beam points where the rifle points and lands on the wall ahead", beam != null && lands && Vector3.Angle(beam.forward, gun.transform.forward) < 1f,
                                  beam == null ? "no node Laser" : $"{Vector3.Angle(beam.forward, gun.transform.forward):F2} degrees from the rifle's forward, meets {(hit.collider != null ? hit.collider.name + " at " + hit.distance.ToString("F2") + " m" : "nothing")}");
                        // framed on the rifle and the laser's body, never on the beam: the beam's line runs to the wall, and with it
                        // in the subject (trial 1) the frame spanned 3 m, the camera stood 6 m away behind the VendO, and the rifle
                        // was hidden. From the right and a little behind, the beam runs away from the camera toward the wall
                        var body = new[] { gun, laser.Node("Body")?.gameObject, laser.Node("Emitter")?.gameObject }.Where(g => g != null).ToArray();
                        yield return Docs.Frame(run, "rail_laser_on_rail", body, right - gun.transform.forward * 0.4f,
                                                new Docs.Look { Elevation = 12f, WidthShare = 0.7f, MinShare = 0.35f, MaxShare = 0.9f });
                        if (lands)
                        {
                            var dot = hit.point;
                            yield return run.Picture("rail_laser_dot", dot + hit.normal * 0.9f + right * 0.25f + Vector3.up * 0.1f, dot, 30f);
                            Docs.Bright(run, "rail_laser_dot");
                        }
                    }
                    else yield return Failed(run, gun, "rail_laser");
                    Remove(laser);
                    yield return null;
                }

                // ---- the foregrip
                run.Stage("the Foregrip on the bottom rail", 120f);
                var fore = BuildPart(run, "Foregrip", spot + up, Quaternion.identity);
                if (fore != null)
                {
                    string held = null;
                    yield return PutOn(run, fore.Root, bottom, w => held = w);
                    if (run.Check("the Foregrip stays on the bottom rail", held == null, held ?? ""))
                    {
                        run.Check("its grab point is a foregrip of the game's kind", fore.Root.GetComponent<Grip>() != null);
                        // a post 10 cm tall and 3 cm wide: the frame is filled by its height first (85 % at most), so it spans about
                        // a sixteenth of the width when the rifle's handguard shares the frame (trial 3: 6 % of the width, the grip clear under the rail)
                        yield return Docs.Frame(run, "foregrip_on_rail", new[] { fore.Root }, right,
                                                new Docs.Look { Elevation = 5f, WidthShare = 0.12f, MinShare = 0.04f, MaxShare = 0.6f });
                    }
                    else yield return Failed(run, gun, "foregrip");
                    Remove(fore);
                    yield return null;
                }
            }

            // ---- the riser with the Rail Cover on its mount
            run.Stage("the Riser and the Rail Cover", 180f);
            var riser = BuildPart(run, "Riser", spot + up, Quaternion.identity);
            if (riser != null)
            {
                string held = null;
                yield return PutOn(run, riser.Root, rear, w => held = w);
                var own = OwnMount(riser);
                if (run.Check("the Riser stays on the rear top rail and carries a mount of its own", held == null && own != null && own.transform.IsChildOf(riser.Node("Mount")),
                              held ?? (own == null ? "no mount on the Riser" : own.name)))
                {
                    GameObject cover = null;
                    yield return run.Spawn(Docs.Id("RailCover"), own.transform.position + own.transform.up * 0.02f, g => cover = g, 60f);
                    string coverHeld = cover == null ? "not spawned" : null;
                    // at the front end of the riser's 4 cm rail, so the cover stands 2 cm past the riser and the two read as a stack
                    // of two blocks (both are the Rail Attachment starter, the same size and color). Level with the rail, close
                    if (cover != null) yield return PutOn(run, cover, own, w => coverHeld = w, 0.02f);
                    if (run.Check("the Rail Cover stays on the Riser's mount, at its front end", coverHeld == null, coverHeld ?? ""))
                        yield return Docs.Frame(run, "riser_with_cover", new[] { riser.Root, cover }, right,
                                                new Docs.Look { Elevation = 0f, WidthShare = 0.45f, MinShare = 0.25f, MaxShare = 0.75f, Apart = new[] { riser.Root, cover } });
                    else yield return Failed(run, gun, "riser_with_cover");
                    Remove(cover);
                }
                else yield return Failed(run, gun, "riser");
                Remove(riser);
                yield return null;
            }

            // ---- a mount type of the mod's own
            run.Stage("the Dovetail Riser and the Dovetail Block", 180f);
            var dovetail = BuildPart(run, "DovetailRiser", spot + up, Quaternion.identity);
            var block = BuildPart(run, "DovetailBlock", spot + up * 1.6f, Quaternion.identity);
            if (dovetail != null && block != null)
            {
                string held = null, blockHeld = null;
                yield return PutOn(run, dovetail.Root, rear, w => held = w);
                var own = OwnMount(dovetail);
                if (run.Check("the Dovetail Riser stays on the rear top rail and carries its Dovetail mount", held == null && own != null, held ?? (own == null ? "no mount on it" : own.name)))
                {
                    // at the rear end of the dovetail, the other way from the Rail Cover on the Riser, framed wider so the
                    // rifle's own rail ahead of it, which refuses the block, is in view too. From the right and a little
                    // behind, as the laser's picture: the two blocks are dark, and from a little ahead a dark doorway stood
                    // behind them, out of focus, with nothing to tell them from it
                    yield return PutOn(run, block.Root, own, w => blockHeld = w, -0.02f);
                    if (run.Check("the Dovetail Block goes on the Dovetail mount, at its rear end", blockHeld == null, blockHeld ?? ""))
                        yield return Docs.Frame(run, "dovetail_block_on_riser", new[] { dovetail.Root, block.Root }, right - gun.transform.forward * 0.4f,
                                                new Docs.Look { Elevation = 8f, WidthShare = 0.25f, MinShare = 0.12f, MaxShare = 0.5f, Apart = new[] { dovetail.Root, block.Root } });
                    else yield return Failed(run, gun, "dovetail_block");
                    var att = block.Root.GetComponent<Attachment>();
                    if (att != null && att.Attached) try { att.Detach(false); } catch (Exception) { }
                    yield return null;
                    var front = TopRail(gun, front: true);
                    run.Check("the rifle's own rail refuses the Dovetail Block", front != null && !Attach(run, block.Root, front),
                              front == null ? "no front top rail" : att != null && att.Attached ? "it went on " + front.name : "");
                }
                else yield return Failed(run, gun, "dovetail_riser");
            }
            Remove(block);
            Remove(dovetail);
            yield return null;

            // ---- the reflex sight, on a Rail Kit rifle pointed down the longest clear line of the range
            yield return ReflexPicture(run, spot, right);

            // ---- the scope, on a Rail Kit rifle held up to an eye at standing height: the first rifle is held where it stands
            yield return ScopePictures(run, spot, right);
        }

        /// <summary>the level direction with the longest clear line from a point, of 36 around it, and its length (80 m at most)</summary>
        static Vector3 LongestLine(Vector3 from, out float longest)
        {
            var best = Vector3.forward;
            longest = -1f;
            for (int i = 0; i < 36; i++)
            {
                var dir = Quaternion.AngleAxis(i * 10f, Vector3.up) * Vector3.forward;
                float d = Physics.Raycast(from, dir, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 80f;
                if (d > longest) { longest = d; best = dir; }
            }
            return best;
        }

        /// <summary>
        /// reflex_sight_through: the Reflex Sight on the rear top rail of a Rail Kit rifle (the first rifle is held still
        /// where it stands), turned down the longest clear line from where it stands, so the reticle sits on something far.
        /// The Rail Kit rifle and not the game's M4A1: at rail height the M4A1's front sight post stands in a reflex sight's
        /// line and covers the reticle. The Rail Kit rifle is flat on top from its receiver to the end of its handguard
        /// </summary>
        static IEnumerator ReflexPicture(SelfTestRun run, Vector3 spot, Vector3 right)
        {
            run.Stage("the Reflex Sight", 180f);
            var at = spot + right * 0.7f;
            var best = LongestLine(at + Vector3.up * 0.08f, out float longest);
            run.Check("a clear line of 10 m or more from the rifle", longest >= 10f, $"{longest:F1} m");
            GameObject gun = null;
            yield return run.Spawn(Docs.Id("Rifle"), at, g => gun = g, 60f);
            if (!run.Check("a Rail Kit rifle spawned for the reflex sight", gun != null)) yield break;
            var pose = Quaternion.LookRotation(best, Vector3.up);
            Pin(gun, at, pose);
            yield return run.WaitGame(0.3f);
            Pin(gun, at, pose);
            var rear = TopRail(gun, front: false);
            var sight = BuildPart(run, "ReflexSight", at + Vector3.up * 0.25f, Quaternion.identity);
            if (sight == null || !run.Check("the rifle has a rear top rail", rear != null)) { Remove(sight); UnityEngine.Object.Destroy(gun); yield break; }
            string held = null;
            yield return PutOn(run, sight.Root, rear, w => held = w);
            Pin(gun, at, pose);
            var lens = sight.Node("Lens");
            if (run.Check("the Reflex Sight stays on the rear top rail, its line along the rifle", held == null && lens != null && Vector3.Angle(lens.forward, gun.transform.forward) < 1f,
                          held ?? (lens == null ? "no node Lens" : $"{Vector3.Angle(lens.forward, gun.transform.forward):F2} degrees")))
            {
                run.Check("the game's reflex sight is on it", sight.Root.GetComponentInChildren<ReflexSight>(true) != null);
                yield return run.WaitGame(0.3f);
                Pin(gun, at, pose);
                yield return null;
                yield return run.Picture("reflex_sight_through", lens.position - lens.forward * 0.12f, lens.position + lens.forward * 10f, 20f);
                Docs.Bright(run, "reflex_sight_through");
            }
            else yield return Failed(run, gun, "reflex_sight");
            Remove(sight);
            UnityEngine.Object.Destroy(gun);
            yield return null;
        }

        /// <summary>
        /// scope_1x, scope_6x: the Scope on the rear top rail of a Rail Kit rifle, held up to an eye at standing height
        /// (1.6 m over the floor) and turned down the range's longest clear line from there. The player's head is put at
        /// that eye for the pictures and put back after them: on the desktop it rests at the floor, and the game's scope
        /// camera draws only while the head looks through the eyepiece
        /// </summary>
        static IEnumerator ScopePictures(SelfTestRun run, Vector3 spot, Vector3 right)
        {
            run.Stage("the Scope through its eyepiece", 300f);
            var player = Singleton<Footlong.Player>.I;
            var head = player != null ? player.Head : null;
            if (!run.Check("the player's head is there", head != null)) yield break;
            var at = spot + right * 0.7f;
            float? floor = Docs.FloorUnder(at);
            var eye = new Vector3(at.x, (floor ?? spot.y - 1.2f) + 1.6f, at.z);
            var down = LongestLine(eye, out float longest);
            run.Check("a clear line of 10 m or more from the eye", longest >= 10f, $"{longest:F1} m");
            var look = Quaternion.LookRotation(down, Vector3.up);
            GameObject gun = null;
            yield return run.Spawn(Docs.Id("Rifle"), eye + down * 0.3f + Vector3.down * 0.1f, g => gun = g, 60f);
            if (!run.Check("a Rail Kit rifle spawned for the scope", gun != null)) yield break;
            Pin(gun, eye + down * 0.3f + Vector3.down * 0.1f, look);
            yield return run.WaitGame(0.3f);
            Pin(gun, eye + down * 0.3f + Vector3.down * 0.1f, look);
            var rear = TopRail(gun, front: false);
            var scope = BuildPart(run, "Scope", eye + Vector3.up * 0.25f, Quaternion.identity);
            if (scope == null || !run.Check("the rifle has a rear top rail", rear != null)) { Remove(scope); UnityEngine.Object.Destroy(gun); yield break; }
            string held = null;
            yield return PutOn(run, scope.Root, rear, w => held = w);
            var sc = scope.Root.GetComponentInChildren<Footlong.Scope>(true);
            if (!run.Check("the Scope stays on the rail with the game's scope on it", held == null && sc != null && sc.lensRendererOcular != null, held ?? (sc == null ? "no game scope on it" : sc.lensRendererOcular == null ? "no eyepiece" : "")))
            { Remove(scope); UnityEngine.Object.Destroy(gun); yield break; }
            var ocular = sc.lensRendererOcular.transform;
            float relief = sc.GetEyeReliefOcular();
            var headPos = head.localPosition;
            var headRot = head.localRotation;
            // the camera the game's scope takes the eye from (Scope_MainCamera): the head's own, or one beside it
            var mainCam = Scope_MainCamera.instance != null ? Scope_MainCamera.instance.transform : null;
            bool camApart = mainCam != null && mainCam != head && !mainCam.IsChildOf(head);
            Vector3 camPos = mainCam != null ? mainCam.localPosition : Vector3.zero;
            Quaternion camRot = mainCam != null ? mainCam.localRotation : Quaternion.identity;
            run.Log($"the scope's eye camera: {(mainCam != null ? mainCam.name : "none")}, {(camApart ? "apart from the head" : "the head's own")}, at {(mainCam != null ? mainCam.position.ToString("F2") : "")}, the head {head.name} at {head.position.ToString("F2")}");
            foreach (var (zoom, name) in new[] { (1f, "scope_1x"), (6f, "scope_6x") })
            {
                bool set = scope.SetZoom(zoom);
                for (int i = 0; i < 30; i++)
                {
                    head.SetPositionAndRotation(eye, look);
                    if (camApart) mainCam.SetPositionAndRotation(eye, look);
                    PlaceGun(gun, ocular, eye + down * relief, look);
                    yield return null;
                }
                head.SetPositionAndRotation(eye, look);
                if (camApart) mainCam.SetPositionAndRotation(eye, look);
                yield return new WaitForEndOfFrame();
                var sight = Scope_ScopeCamera.instance != null ? Scope_ScopeCamera.instance.transform : null;
                if (sight != null)
                {
                    bool met = Physics.Raycast(sight.position, sight.forward, out var ahead, 80f, ~0, QueryTriggerInteraction.Ignore);
                    var sightCam = sight.GetComponent<Camera>();
                    var srt = sightCam != null ? sightCam.targetTexture : null;
                    string mid = "no target texture";
                    if (srt != null)
                    {
                        var was = RenderTexture.active;
                        var t2 = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                        RenderTexture.active = srt;
                        t2.ReadPixels(new Rect(srt.width / 2, srt.height / 2, 1, 1), 0, 0, false);
                        RenderTexture.active = was;
                        mid = $"{srt.name} {srt.width} x {srt.height}, its middle {(Color32)t2.GetPixel(0, 0)}";
                        UnityEngine.Object.Destroy(t2);
                    }
                    run.Log($"{name}: the scope camera draws into {mid}, layers {(sightCam != null ? sightCam.cullingMask : 0):X}, clear {(sightCam != null ? sightCam.clearFlags.ToString() : "")}, far {(sightCam != null ? sightCam.farClipPlane : 0f):F0} m, field of view {(sightCam != null ? sightCam.fieldOfView : 0f):F1}");
                    run.Log($"{name}: the game's scope camera at {sight.position.ToString("F2")} looking {sight.forward.ToString("F2")}, {(sightCam != null && sightCam.enabled ? "on" : "off")}, near {(sightCam != null ? sightCam.nearClipPlane : 0f):F2} m, "
                            + (met ? $"{ahead.collider.name} {ahead.distance:F2} m ahead" : "nothing ahead") + $"; the eye camera at {(mainCam != null ? mainCam.position.ToString("F2") : "")}; the eyepiece at {ocular.position.ToString("F2")} facing {ocular.forward.ToString("F2")}");
                }
                run.Check($"the game's scope takes its eye from the eye point for {name}", mainCam != null && Vector3.Distance(mainCam.position, eye) < 0.01f,
                          mainCam == null ? "no Scope_MainCamera" : $"{Vector3.Distance(mainCam.position, eye) * 100f:F1} cm from it");
                run.Check($"the head is at the eye for {name}", Vector3.Distance(head.position, eye) < 0.01f && Vector3.Angle(head.forward, down) < 1f,
                          $"{Vector3.Distance(head.position, eye) * 100f:F1} cm from it, {Vector3.Angle(head.forward, down):F1} degrees off the line");
                run.Check($"the Scope zooms to {zoom:F0}x, and the game's scope camera draws it while the head looks through it",
                          set && scope.Zoom.HasValue && Mathf.Abs(scope.Zoom.Value - zoom) < 0.01f && sc.IsRendering,
                          $"SetZoom {set}, zoom {scope.Zoom}, rendering {sc.IsRendering}, eye relief {relief * 1000f:F0} mm");
                // the game puts the head back where its tracking has it at the start of every frame: held at the eye for the
                // picture's frames too, or the eyepiece is black in it (the eye has left the scope's line by then)
                var hold = new[] { true };
                RailKitPlugin.I.StartCoroutine(HoldAt(head, camApart ? mainCam : null, eye, look, hold));
                yield return run.Picture(name, eye, eye + down * 5f, 40f);
                hold[0] = false;
                Docs.Bright(run, name);
            }
            head.localPosition = headPos;
            head.localRotation = headRot;
            if (camApart) { mainCam.localPosition = camPos; mainCam.localRotation = camRot; }
            Remove(scope);
            UnityEngine.Object.Destroy(gun);
            yield return null;
        }

        /// <summary>keeps the head (and the scope's eye camera, when it is apart from it) at a pose every frame until hold[0] is false</summary>
        static IEnumerator HoldAt(Transform head, Transform cam, Vector3 pos, Quaternion rot, bool[] hold)
        {
            while (hold[0] && head != null)
            {
                head.SetPositionAndRotation(pos, rot);
                if (cam != null) cam.SetPositionAndRotation(pos, rot);
                yield return null;
            }
        }

        // ---- holding a gun still by its compound body, as TubeKit's attachments suite does (tests\items\mod\SelfTestAttachments.cs)
        /// <summary>the object that carries the gun and its attachments: the compound body's, else the gun's own</summary>
        static Transform CompoundRoot(GameObject gun)
        {
            var vrb = gun != null ? gun.GetComponent<VirtualRigidbody>() : null;
            return vrb != null && vrb.IsCompound && vrb.parent != null ? vrb.parent.transform : gun.transform;
        }

        /// <summary>holds the gun still at a pose: its compound body's object is moved, kinematic, so its attachments go with it</summary>
        static void Pin(GameObject gun, Vector3 pos, Quaternion rot)
        {
            if (gun == null) return;
            var mover = CompoundRoot(gun);
            var relRot = Quaternion.Inverse(mover.rotation) * gun.transform.rotation;
            var relPos = mover.InverseTransformPoint(gun.transform.position);
            var mRot = rot * Quaternion.Inverse(relRot);
            var mPos = pos - mRot * Vector3.Scale(relPos, mover.lossyScale);
            var rb = mover.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = true; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            mover.SetPositionAndRotation(mPos, mRot);
            if (rb != null) { rb.position = mPos; rb.rotation = mRot; }
            Physics.SyncTransforms();
        }

        /// <summary>moves the gun so a part of it, with a rotation, lands at a pose in the world</summary>
        static void PlaceGun(GameObject gun, Transform part, Vector3 pos, Quaternion rot)
        {
            var g = gun.transform;
            var relRot = Quaternion.Inverse(g.rotation) * part.rotation;
            var relPos = g.InverseTransformPoint(part.position);
            var gunRot = rot * Quaternion.Inverse(relRot);
            var gunPos = pos - gunRot * Vector3.Scale(relPos, g.lossyScale);
            Pin(gun, gunPos, gunRot);
        }

        /// <summary>the level direction from the spot toward a wall 1.5 to 5 m away, nearest 3 m, so a light's beam lands where a picture sees it</summary>
        static Vector3 Aim(Vector3 spot, Vector3 fallback)
        {
            Vector3 best = fallback;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                var dir = Quaternion.AngleAxis(i * 22.5f, Vector3.up) * fallback;
                if (!Physics.Raycast(spot, dir, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.distance < 1.5f || hit.distance > 5f) continue;
                float score = Mathf.Abs(hit.distance - 3f);
                if (score < bestScore) { bestScore = score; best = dir; }
            }
            return best;
        }

        /// <summary>
        /// puts an attachment on a mount and checks it there by position a second later, not by a flag: its attach point
        /// within 1 cm of the mount's rail line. Up to three tries, each from rest. done gets null, or why not with what
        /// happened in that second
        /// </summary>
        static IEnumerator PutOn(SelfTestRun run, GameObject item, AttachmentMount mount, Action<string> done, float along = 0f)
        {
            string why = null;
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                var rb = item.GetComponent<Rigidbody>();
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                bool tried = Attach(run, item, mount, along);
                var att = item.GetComponent<Attachment>();
                var trail = new System.Collections.Generic.List<string>();
                for (int k = 0; k < 4; k++)
                {
                    yield return run.WaitGame(0.25f);
                    OnRail(item, mount, out string at);
                    trail.Add($"{(k + 1) * 0.25f:F2} s: {(att != null && att.Attached ? "attached" : "loose")}, {at}");
                }
                if (OnRail(item, mount, out string now)) { run.Log($"on {mount.name} at try {attempt}: " + string.Join("; ", trail)); done(null); yield break; }
                why = $"try {attempt}: TryAttach {tried}, then " + string.Join("; ", trail);
                run.Log(why);
                if (att != null && att.Attached) try { att.Detach(false); } catch (Exception) { }
                yield return null;
            }
            done(why);
        }

        /// <summary>whether the item's attach point lies on the mount's rail line, within 1 cm, by world positions</summary>
        static bool OnRail(GameObject item, AttachmentMount mount, out string where)
        {
            var att = item.GetComponent<Attachment>();
            var point = att != null && att.AttachPoints != null && att.AttachPoints.Length > 0 ? att.AttachPoints[0].Point : null;
            var p = point != null ? point.WorldPosition(att.transform) : item.transform.position;
            Rail(mount, out var at, out var turn);
            var local = Quaternion.Inverse(turn) * (p - at);
            float off = new Vector2(local.x, local.y).magnitude;
            where = $"{off * 100f:F1} cm off the rail line, {local.z * 100f:F1} cm along it";
            return off < 0.01f;
        }

        /// <summary>a picture of the rifle from its right when a check failed, named failed_&lt;what&gt;</summary>
        static IEnumerator Failed(SelfTestRun run, GameObject gun, string what)
        {
            if (gun == null) yield break;
            var c = gun.transform.position;
            yield return run.Picture("failed_" + what, c + gun.transform.right * 1.6f + Vector3.up * 0.4f, c, 45f);
        }

        /// <summary>a top rail of the gun: the front one (on the handguard) or the rear one (on the receiver)</summary>
        static AttachmentMount TopRail(GameObject gun, bool front)
        {
            var mounts = gun.GetComponentsInChildren<AttachmentMount>(true)
                .Where(m => m.Mounts.Any(x => x.IsRail) && Vector3.Dot(m.transform.up, Vector3.up) > 0.8f).ToList();
            if (mounts.Count == 0) return null;
            var named = mounts.FirstOrDefault(m => m.name.Contains(front ? "HandguardRailTop" : "ReceiverRailTop"));
            if (named != null) return named;
            float Along(AttachmentMount m) => Vector3.Dot(m.transform.position - gun.transform.position, gun.transform.forward);
            return front ? mounts.OrderByDescending(Along).First() : mounts.OrderBy(Along).First();
        }

        /// <summary>
        /// puts an attachment on a mount as TubeKit's rail suite does (tests\templates, PutOn): its attach point brought onto
        /// the mount's own point, turned as it, then the game's own fit and attach
        /// </summary>
        static bool Attach(SelfTestRun run, GameObject item, AttachmentMount mount, float along = 0f)
        {
            var att = item != null ? item.GetComponent<Attachment>() : null;
            if (att == null || att.AttachPoints == null || att.AttachPoints.Length == 0) { run.Log("no Attachment with an attach point on " + (item != null ? item.name : "nothing")); return false; }
            var p = att.AttachPoints[0].Point;
            Rail(mount, out var at, out var turn);
            var rot = turn * Quaternion.Inverse(p.localRotation);
            // along: meters from the rail's middle along its z, so the game fits it to that slot
            at += turn * Vector3.forward * along;
            Docs.Put(item, at - rot * p.localPosition, rot);
            try
            {
                if (!mount.TryFit(att, out _, out _, out _, out _, out _, out _, out _, out _)) { run.Log($"the rail {mount.name} does not take {item.name}"); return false; }
                return att.TryAttach(mount) && att.Attached && att.AttachedMount == mount;
            }
            catch (Exception e) { run.Log("TryAttach: " + e.Message); return false; }
        }

        /// <summary>the mount's own point and turn in the world (a rail's middle, +z along it, +y out of it)</summary>
        static void Rail(AttachmentMount mount, out Vector3 at, out Quaternion turn)
        {
            var mp = mount.Mounts != null && mount.Mounts.Length > 0 ? mount.Mounts[0].Point : null;
            at = mp != null ? mp.WorldPosition(mount.transform) : mount.transform.position;
            turn = mp != null ? mp.WorldRotation(mount.transform) : mount.transform.rotation;
        }
    }
}
