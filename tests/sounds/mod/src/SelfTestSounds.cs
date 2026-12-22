// Suite "sounds": replacing the game's sounds, in the game, with sound on (the game's sound banks load only then).
//
// It never names a game sound: it finds one by firing the game's G17Gen3 and the test mod's pistol on the G17Gen3 with
// the sound names switch on (config\retubed.tubekit.cfg), and takes a sound both played. Then it checks, each in a
// stage of its own: the sounds.json files TubeKit read by itself (beside the DLL and in items\), with their reasons; a
// replacement kept to the mod's pistol (the G17Gen3 keeps the game's sound); the handle the game's caller gets (paused,
// stopped, Stopped raised); a sounds.json read at run time naming the sound by its ID, in layer mode; two mods replacing
// the same sound (the later wins, then priority, then switched off and removed); mute on one item; the other mod switched
// off; and the game's own sound back after every replacement is removed. Each check says what it saw.
//
// What it cannot check: how the replacement sounds. Run it with --sound and listen: the mod's pistol beeps high where
// the G17Gen3 plays the game's sound. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FMODUnity;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitSoundsTest
{
    public partial class SoundsTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("sounds", SoundsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
        }
    }

    internal static class SoundsSuite
    {
        const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        const string G17 = "G17Gen3", G17Mag = "GPistol_9mm_17rd_Magazine", Round9 = "Round_9x19mm_FMJ_115gr";
        const string Base = "extref://footlong.base/";
        const string OtherGuid = "tubekit.test.sounds.other";

        static TubeMod Mod => SoundsTestMod.I.Mod;
        static string PistolId => SoundsTestMod.I.Package.Item("SoundPistol")?.ContentId;
        static string Folder => Mod.Paths.PluginFolder;
        static string Beep(string name) => Path.Combine(Folder, "items", "sounds", name);

        internal static IEnumerator Run(SelfTestRun run)
        {
            // ---------------------------------------------------------------------------------------- start
            run.Stage("start", 60f);
            run.Check("the Sounds feature is available", TubeFeatures.Sounds.IsAvailable, TubeFeatures.Sounds.ToString());
            if (!run.Check("the sound names switch in TubeKit's config turned recording on", TubeSounds.Recording,
                           "the staged BepInEx\\config\\retubed.tubekit.cfg does not say [Sounds] LogSoundNames = true. test-kit stages " +
                           "tests\\sounds\\mod\\config through tubekit.json's \"suiteConfig\"; tubekit.py test needs --config tests\\sounds\\mod\\config. " +
                           "The suite turns recording on in code and goes on"))
                TubeSounds.Recording = true;
            var auto = Mod.Sounds.All;
            run.Check("TubeKit read items/sounds.json by itself: 2 replacements", auto.Count == 2 && auto.All(h => h.Source.StartsWith("items/sounds.json replace[")),
                      string.Join(" | ", auto.Select(h => h.Source + ": " + h.Status)));
            var missingFile = auto.FirstOrDefault(h => h.Source.EndsWith("replace[1]"));
            run.Check("a replacement whose file is missing is unavailable at once, its reason naming the file",
                      missingFile != null && missingFile.Status.State == FeatureState.Unavailable && missingFile.Status.Reason.Contains("not_there.wav"),
                      missingFile != null ? missingFile.Status.ToString() : "none");
            var other = TubeMod.All.FirstOrDefault(m => m.Guid == OtherGuid);
            run.Check("the second mod is there", other != null);
            if (other == null) yield break;
            var otherAuto = other.Sounds.All;
            run.Check("TubeKit read the second mod's sounds.json beside its DLL by itself", otherAuto.Count == 1 && otherAuto[0].Source == "sounds.json replace[0]",
                      string.Join(" | ", otherAuto.Select(h => h.Source + ": " + h.Status)));
            run.Check("PistolId is known", PistolId != null);

            // ---------------------------------------------------------------------------------------- the names
            run.Stage("the game's sound system", 120f);
            float t0 = Time.realtimeSinceStartup;
            while (TubeSounds.AllNames().Count == 0 && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            int names = TubeSounds.AllNames().Count;
            if (!run.Check("the game's sound banks are loaded (run this suite with --sound)", names > 0, names + " sounds")) yield break;
            run.Log("the game's sound banks hold " + names + " sounds");
            var noName = auto.FirstOrDefault(h => h.Source.EndsWith("replace[0]"));
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 40f && (noName.Status.State == FeatureState.Waiting || otherAuto[0].Status.State == FeatureState.Waiting))
                yield return null;
            run.Check("a sound name the game does not have is unavailable, its reason naming it",
                      noName.Status.State == FeatureState.Unavailable && noName.Status.Reason.Contains("no sound named event:/TubeKit/Test/NoSuchSound"), noName.Status.ToString());
            run.Check("a sound ID the game does not have is unavailable, its reason naming it",
                      otherAuto[0].Status.State == FeatureState.Unavailable && otherAuto[0].Status.Reason.Contains("no sound with the ID"), otherAuto[0].Status.ToString());

            // ---------------------------------------------------------------------------------------- hearing
            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.Stage("hearing the pistols", 300f);
            TubeSounds.ClearHeard();
            yield return Shoot(run, G17, "control: the G17Gen3");
            var onG17 = HeardOn(G17);
            var allDuringG17 = TubeSounds.Heard.ToList();
            TubeSounds.ClearHeard();
            yield return Shoot(run, PistolId, "the mod's pistol");
            var onPistol = HeardOn(PistolId);
            if (onPistol.Count == 0 || onG17.Count == 0)
            {
                // what was heard at all, with the item each was put on: tells "nothing heard" from "the item not found"
                run.Log("recording is " + (TubeSounds.Recording ? "on" : "off") + "; everything heard during the mod's pistol (" + TubeSounds.Heard.Count + "): " +
                        string.Join(" | ", TubeSounds.Heard.Select(h => h.Sound + " on " + (h.Item ?? "no item"))));
                run.Log("everything heard during the G17Gen3 (" + allDuringG17.Count + "): " +
                        string.Join(" | ", allDuringG17.Select(h => h.Sound + " on " + (h.Item ?? "no item"))));
                run.Log("the item IDs looked for: G17Gen3 and " + (PistolId ?? "(no pistol ID)"));
            }
            run.Log("heard on the G17Gen3: " + string.Join(", ", onG17.Select(h => h.Sound)));
            run.Log("heard on the mod's pistol: " + string.Join(", ", onPistol.Select(h => h.Sound)));
            run.Check("sounds were heard on the G17Gen3, by its ID", onG17.Count > 0, onG17.Count + " sounds");
            run.Check("sounds were heard on the mod's pistol, by its content ID", onPistol.Count > 0, onPistol.Count + " sounds");
            var shared = onG17.Select(h => h.Sound).Intersect(onPistol.Select(h => h.Sound)).OrderBy(s => s, StringComparer.Ordinal).ToList();
            if (!run.Check("both pistols played a sound in common", shared.Count > 0)) yield break;
            string sound = shared[0];
            string soundId = onG17.First(h => h.Sound == sound).Id;
            run.Log("the suite replaces " + sound + " " + soundId);
            run.Check("the sound's ID is in braces", soundId.StartsWith("{") && soundId.EndsWith("}"), soundId);

            // ---------------------------------------------------------------------------------------- one item only
            run.Stage("only on the mod's pistol", 300f);
            var def = new SoundReplacementDefinition { Sound = sound };
            def.Files.Add(Beep("beep_high.wav"));
            def.Items.Add("own:SoundPistol");
            var mine = Mod.Sounds.Replace(def);
            yield return Ready(run, mine, "the pistol's replacement");
            string by = null;
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("the G17Gen3 keeps the game's sound", by == null, by ?? "the game's");
            yield return ShootAndHear(run, PistolId, sound, PistolId, x => by = x);
            run.Check("the mod's pistol plays the replacement", by == Mod.Name, by ?? "the game's");
            run.Check("the replacement counts its plays", mine.TimesPlayed > 0, mine.TimesPlayed.ToString());

            // ---------------------------------------------------------------------------------------- the handle
            run.Stage("the handle the game's caller gets", 120f);
            yield return Handle(run, sound, soundId);

            // ---------------------------------------------------------------------------------------- a file at run time
            run.Stage("a sounds.json by the sound's ID, layered", 180f);
            mine.Remove();
            run.Check("a removed replacement is off", mine.Status.State == FeatureState.Off, mine.Status.ToString());
            string scratch = Path.Combine(Folder, "selftest_sounds");
            Directory.CreateDirectory(scratch);
            File.Copy(Beep("beep_low.wav"), Path.Combine(scratch, "low.wav"), true);
            File.WriteAllText(Path.Combine(scratch, "sounds.json"),
                "{\"format\": \"tubekit.sounds\", \"version\": 1, \"replace\": [{\"sound\": \"" + soundId + "\", \"files\": [\"low.wav\"], \"items\": [\"G17Gen3\"], \"mode\": \"layer\"}]}");
            var loaded = Mod.Sounds.LoadFile(Path.Combine(scratch, "sounds.json"));
            run.Check("the file gives one replacement", loaded.Count == 1, loaded.Count.ToString());
            if (loaded.Count == 1)
            {
                yield return Ready(run, loaded[0], "the file's replacement");
                run.Check("reading the file again gives the same replacement", ReferenceEquals(Mod.Sounds.LoadFile(Path.Combine(scratch, "sounds.json"))[0], loaded[0]));
                yield return ShootAndHear(run, G17, sound, G17, x => by = x);
                run.Check("the G17Gen3 plays the layer, named by the sound's ID", by == Mod.Name, by ?? "the game's");
                run.Check("the layer counts its plays", loaded[0].TimesPlayed > 0, loaded[0].TimesPlayed.ToString());
                loaded[0].Remove();
            }

            // ---------------------------------------------------------------------------------------- two mods
            run.Stage("two mods replace the same sound", 300f);
            var mineAll = Mod.Sounds.Replace(sound, Beep("beep_high.wav"));
            var theirs = other.Sounds.Replace(sound, Beep("beep_low.wav"));
            yield return Ready(run, mineAll, "this mod's replacement");
            yield return Ready(run, theirs, "the other mod's replacement");
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("the one registered later wins", by == other.Name, by ?? "the game's");
            var minePriority = new SoundReplacementDefinition { Sound = sound, Priority = 1 };
            minePriority.Files.Add(Beep("beep_high.wav"));
            var mine1 = Mod.Sounds.Replace(minePriority);
            yield return Ready(run, mine1, "this mod's replacement with priority 1");
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("a higher priority wins over later", by == Mod.Name, by ?? "the game's");
            mine1.Enabled = false;
            yield return null;
            run.Check("a replacement switched off is off", mine1.Status.State == FeatureState.Off, mine1.Status.ToString());
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("switched off, the other mod's wins again", by == other.Name, by ?? "the game's");
            theirs.Remove();
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("the other mod's removed, this mod's plays", by == Mod.Name, by ?? "the game's");

            // ---------------------------------------------------------------------------------------- mute on one item
            run.Stage("mute on one item", 180f);
            var muteDef = new SoundReplacementDefinition { Sound = sound, Mode = SoundReplaceMode.Mute };
            muteDef.Items.Add(G17);
            var mute = Mod.Sounds.Replace(muteDef);
            yield return Ready(run, mute, "the mute");
            int before = mute.TimesPlayed;
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("the item's mute wins over everywhere", mute.TimesPlayed > before, $"{before} then {mute.TimesPlayed}");
            mute.Remove();

            // ---------------------------------------------------------------------------------------- the mod off
            run.Stage("a mod switched off", 180f);
            var high = new SoundReplacementDefinition { Sound = sound, Priority = 10 };
            high.Files.Add(Beep("beep_low.wav"));
            var theirs2 = other.Sounds.Replace(high);
            yield return Ready(run, theirs2, "the other mod's replacement with priority 10");
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("the other mod's priority 10 wins", by == other.Name, by ?? "the game's");
            other.Disable("the sounds test switched it off");
            yield return null;
            yield return null;
            run.Check("its replacement is off with the mod", theirs2.Status.State == FeatureState.Off, theirs2.Status.ToString());
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("with the other mod off, this mod's plays", by == Mod.Name, by ?? "the game's");

            // ---------------------------------------------------------------------------------------- back
            run.Stage("the game's own sound back", 120f);
            foreach (var h in Mod.Sounds.All) h.Remove();
            yield return ShootAndHear(run, G17, sound, G17, x => by = x);
            run.Check("with every replacement removed, the game's own sound plays", by == null, by ?? "the game's");

            // ---------------------------------------------------------------------------------------- the mix
            run.Stage("the mix", 30f);
            var game = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.SoundGame");
            bool made = game != null && game.GetField("groupsMade", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is bool b1 && b1;
            bool underBus = game != null && game.GetField("parentIsBus", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is bool b2 && b2;
            run.Check("TubeKit's sound groups were made", made);
            run.Log("TubeKit's sound groups are under " + (underBus ? "the game's master bus" : "the core master group, with the master volume applied by TubeKit"));
            try { Directory.Delete(scratch, true); } catch (Exception) { }
        }

        /// <summary>the sounds heard on one item, by a replacement's name for it</summary>
        static List<HeardSound> HeardOn(string item)
        {
            string name = item.StartsWith(Base, StringComparison.Ordinal) ? item.Substring(Base.Length) : item;
            return TubeSounds.Heard.Where(h => h.Item == name).ToList();
        }

        static IEnumerator Ready(SelfTestRun run, SoundReplacement h, string what)
        {
            float t0 = Time.realtimeSinceStartup;
            while (h.Status.State == FeatureState.Waiting && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            run.Check(what + " is available", h.Status.IsAvailable, h.Status.ToString());
        }

        /// <summary>one shot from a fresh gun, then who played the sound on the item: a mod's name, or null for the game</summary>
        static IEnumerator ShootAndHear(SelfTestRun run, string gun, string sound, string item, Action<string> done)
        {
            TubeSounds.ClearHeard();
            yield return Shoot(run, gun, gun == G17 ? "the G17Gen3" : "the mod's pistol");
            var h = HeardOn(item).FirstOrDefault(x => x.Sound == sound);
            run.Check("the sound was heard on " + (gun == G17 ? "the G17Gen3" : "the mod's pistol"), h != null);
            done(h?.ReplacedBy);
        }

        /// <summary>a gun with a G17 magazine, made ready and fired once, then removed</summary>
        static IEnumerator Shoot(SelfTestRun run, string gunId, string label)
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var at = head != null ? head.position : Vector3.up * 1.6f;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            var rot = Quaternion.LookRotation(fwd, Vector3.up);
            GameObject gun = null, mag = null;
            string id = gunId.StartsWith("extref://", StringComparison.Ordinal) ? gunId : Base + gunId;
            yield return run.Spawn(id, at + fwd * 0.9f - Vector3.up * 0.25f, g => gun = g, 60f);
            yield return run.Spawn(Base + G17Mag, at + fwd * 0.7f + Vector3.up * 0.05f, m => mag = m, 60f);
            if (!run.Check(label + ": the gun and the magazine spawned", gun != null && mag != null))
            {
                if (gun != null) UnityEngine.Object.Destroy(gun);
                if (mag != null) UnityEngine.Object.Destroy(mag);
                yield break;
            }
            gun.transform.SetPositionAndRotation(at + fwd * 0.9f - Vector3.up * 0.25f, rot);
            run.Arms.Steady(gun);
            yield return run.WaitGame(0.3f);
            bool seated = false, chambered = false;
            run.Arms.Fill(mag, Base + Round9, 5);
            yield return run.Arms.Insert(gun, mag, ok => seated = ok);
            yield return run.Arms.Chamber(gun, ok => chambered = ok);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, _ => { });
            ShotReport r = null;
            yield return run.Arms.Fire(gun, 1, x => r = x);
            run.Check(label + ": fired", seated && chambered && r != null && r.ShotsFired >= 1, $"seated {seated}, chambered {chambered}, {r}");
            yield return run.WaitGame(0.5f);
            UnityEngine.Object.Destroy(gun);
            if (mag != null) UnityEngine.Object.Destroy(mag);
            yield return run.WaitGame(0.2f);
        }

        /// <summary>
        /// the game's own entry called as the game calls it: a replacement hands back TubeKit's handle, which pauses,
        /// stops, and raises Stopped at the next frame, and the game's sound elsewhere hands back the game's
        /// </summary>
        static IEnumerator Handle(SelfTestRun run, string sound, string soundId)
        {
            var def = new SoundReplacementDefinition { Sound = sound, Loop = SoundLoop.Loop };
            def.Files.Add(Beep("hum_loop.wav"));
            def.Items.Add("own:SoundPistol");
            var h = Mod.Sounds.Replace(def);
            yield return Ready(run, h, "the looping replacement");
            GameObject pistol = null, g17 = null;
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var at = head != null ? head.position + head.forward : Vector3.up;
            yield return run.Spawn(PistolId, at, x => pistol = x, 60f);
            yield return run.Spawn(Base + G17, at + Vector3.right * 0.3f, x => g17 = x, 60f);
            var audio = Singleton<global::Audio>.I;
            if (!run.Check("the pistols and the game's audio are there", pistol != null && g17 != null && audio != null)) yield break;
            var e = new EventReference { Guid = new FMOD.GUID(Guid.Parse(soundId)) };
            var mineSound = audio.PlaySound(e, new SoundParams { Transform = pistol.transform, SkipDistanceDelay = true });
            string type = mineSound != null ? mineSound.GetType().FullName : "null";
            run.Check("on the mod's pistol the caller gets TubeKit's handle", type.StartsWith("TubeKit.", StringComparison.Ordinal), type);
            run.Check("it is playing", mineSound != null && mineSound.State == SoundState.Playing, mineSound != null ? mineSound.State.ToString() : "");
            bool stopped = false;
            if (mineSound != null)
            {
                mineSound.Stopped += () => stopped = true;
                yield return run.WaitGame(1.5f);
                run.Check("a looping replacement still plays after its file's length", mineSound.State == SoundState.Playing, mineSound.State.ToString());
                mineSound.SetPaused(true);
                run.Check("it pauses", mineSound.State == SoundState.Paused, mineSound.State.ToString());
                mineSound.SetPaused(false);
                mineSound.Stop();
                yield return null;
                yield return null;
                run.Check("it stops, and Stopped is raised", mineSound.State == SoundState.Finished && stopped, $"{mineSound.State}, Stopped {stopped}");
            }
            var gameSound = audio.PlaySound(e, new SoundParams { Transform = g17.transform, SkipDistanceDelay = true });
            string gameType = gameSound != null ? gameSound.GetType().FullName : "null";
            run.Check("on the G17Gen3 the caller gets the game's own handle", !gameType.StartsWith("TubeKit.", StringComparison.Ordinal), gameType);
            gameSound?.Stop();
            h.Remove();
            UnityEngine.Object.Destroy(pistol);
            UnityEngine.Object.Destroy(g17);
            yield return run.WaitGame(0.2f);
        }
    }
}
