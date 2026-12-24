// Suite "templates-impacts": what an item sounds like when it lands. In the Indoor Range, each item is dropped the same
// way: 1.2 m above the floor found straight below it, 1.2 m ahead of the player past the bench, thrown down at 3 m/s.
// A probe on the item records every contact and its speed, so a silent item is told apart from one that never landed
// hard. The game's impacts are counted by the Throwable's ObjectImpacted event (raised as the game plays one), and
// TubeKit's own by its counters.
// - The control first: the game's GPistol_9mm_17rd_Magazine lands at 1 m/s or more and the game plays its impact.
// - A magazine made on a template, without an impact of its own, lands as its template: TestMag33 makes the game's
//   impact, from the template's audio profile.
// - With an impact of its own (a short clip on its spec for the whole stage): TestMag33 plays that one, the game's
//   impact muted, and keeps the template's audio profile for its holster sounds.
// - A built item that a hand holds, without an impact of its own, takes the audio profile of the game item its grab
//   point copies (the same magazine, the proven control) and makes the game's impact.
// - The same with an impact of its own: that one alone, the game's muted.
// This file is left out of a release build.
using System;
using System.Collections;
using System.Reflection;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    /// <summary>on a dropped item: each contact and its speed</summary>
    internal sealed class LandProbe : MonoBehaviour
    {
        internal int Contacts;
        internal float First = -1f, Fastest;
        internal string FirstWith = "";

        void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude;
            if (Contacts == 0)
            {
                First = v;
                FirstWith = c.collider != null ? c.collider.name : "something";
            }
            Contacts++;
            if (v > Fastest) Fastest = v;
        }
    }

    internal static class ImpactsSuite
    {
        const string Mag = "TestMag33";
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        static readonly Type TemplateImpact = KitDll.GetType("TubeKit.Backend.TemplateImpactSound");
        static readonly Type KitItem = KitDll.GetType("TubeKit.Backend.TubeKitItem");

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            run.Check("TubeKit's impact components are found", TemplateImpact != null && KitItem != null,
                      $"TemplateImpactSound {TemplateImpact != null}, TubeKitItem {KitItem != null}");
            var clip = AudioClip.Create("TubeKit test impact", 2205, 1, 44100, false);

            bool control = false;
            yield return Control(run, place, b => control = b);
            if (!control) { run.Log("the control made no sound, so nothing else here can be judged."); yield break; }
            yield return TemplateLands(run, place);
            yield return TemplateOwn(run, place, clip);
            yield return BuiltLands(run, place);
            yield return BuiltOwn(run, place, clip);
        }

        // ------------------------------------------------------------------------------------------------ the drop
        sealed class Drop
        {
            internal int Game, Contacts;
            internal float First = -1f, Fastest;
            internal string Profile = "", With = "", Why;

            public override string ToString() => Why ?? $"landed at {First:F1} m/s on {With}, {Contacts} contact(s), fastest {Fastest:F1} m/s, game impacts {Game}";
        }

        static string ProfileOf(GameObject g)
        {
            var thr = g != null ? g.GetComponent<Throwable>() : null;
            try { return thr == null ? "no Throwable" : thr._audioProfile.RefId ?? ""; } catch (Exception) { return ""; }
        }

        /// <summary>the item dropped as every item here is: its contacts, their speeds, and the game's impacts in 2.5 s</summary>
        static IEnumerator Fall(SelfTestRun run, Place place, GameObject g, float side, Drop d)
        {
            var thr = g != null ? g.GetComponent<Throwable>() : null;
            d.Profile = ProfileOf(g);
            var rb = thr != null ? thr.Rigidbody : null;
            if (rb == null && g != null) rb = g.GetComponent<Rigidbody>();
            if (thr == null || rb == null) { d.Why = thr == null ? "no Throwable" : "no rigidbody"; yield break; }
            Vector3 above = place.Front(1.2f, side, 0.3f);
            Vector3 floor = above + Vector3.down * 1.6f;
            if (Physics.Raycast(above, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore)) floor = hit.point;
            var probe = g.GetComponent<LandProbe>() ?? g.AddComponent<LandProbe>();
            IAudioImpactController.ObjectImpactedDelegate count = (s, a) => d.Game++;
            thr.ObjectImpacted += count;
            rb.isKinematic = false;
            rb.useGravity = true;
            g.transform.SetPositionAndRotation(floor + Vector3.up * 1.2f, Quaternion.Euler(10f, 30f, 20f));
            rb.position = g.transform.position;
            rb.linearVelocity = Vector3.down * 3f;
            rb.angularVelocity = Vector3.zero;
            yield return run.WaitGame(2.5f);
            thr.ObjectImpacted -= count;
            d.Contacts = probe.Contacts;
            d.First = probe.First;
            d.Fastest = probe.Fastest;
            d.With = probe.FirstWith;
        }

        /// <summary>the drop was a fair one: it touched down at 1 m/s or more, which every impact rule here plays at</summary>
        static bool Landed(SelfTestRun run, string what, Drop d) =>
            run.Check(what + " lands at 1 m/s or more", d.Why == null && d.Fastest >= 1f, d.ToString());

        static int Counter(Component c, string field)
        {
            if (c == null) return -1;
            var f = c.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f != null ? (int)f.GetValue(c) : -1;
        }

        static IEnumerator SpawnMag(SelfTestRun run, string id, Action<GameObject> done)
        {
            GameObject got = null;
            yield return Kit.SpawnFromVendo(run, Kit.Id(id), g => got = g);
            yield return run.WaitGame(0.3f);
            done(got);
        }

        // ------------------------------------------------------------------------------------------------ the control
        static IEnumerator Control(SelfTestRun run, Place place, Action<bool> done)
        {
            run.Stage("the control: the game's magazine sounds when it lands", 120f);
            GameObject game = null;
            yield return SpawnMag(run, Kit.G17Mag, g => game = g);
            if (!run.Check("the game's magazine spawned", game != null, game != null ? game.name : "none")) { done(false); yield break; }
            var d = new Drop();
            yield return Fall(run, place, game, 0f, d);
            bool landed = Landed(run, "the game's magazine", d);
            bool sounds = run.Check("the game plays the magazine's impact", d.Game > 0, d.ToString());
            UnityEngine.Object.Destroy(game);
            yield return run.WaitGame(0.3f);
            done(landed && sounds);
        }

        // ------------------------------------------------------------------------------------------------ template items
        static IEnumerator TemplateLands(SelfTestRun run, Place place)
        {
            run.Stage("a template magazine lands as its template", 120f);
            GameObject ours = null;
            yield return SpawnMag(run, Mag, g => ours = g);
            if (!run.Check("TestMag33 spawned", ours != null, ours != null ? ours.name : "none")) yield break;
            var d = new Drop();
            yield return Fall(run, place, ours, 0f, d);
            Landed(run, "TestMag33", d);
            run.Check("TestMag33 has its template's audio profile", d.Profile.EndsWith("/Audio_Object_Mag_PistolMetal", StringComparison.Ordinal), d.Profile);
            run.Check("the game plays TestMag33's impact, as its template's", d.Game > 0, d.ToString());
            run.Check("no TemplateImpactSound without an impact of its own", ours.GetComponent(TemplateImpact) == null,
                      ours.GetComponent(TemplateImpact) == null ? "none" : "it has one");
            UnityEngine.Object.Destroy(ours);
            yield return run.WaitGame(0.3f);
        }

        static IEnumerator TemplateOwn(SelfTestRun run, Place place, AudioClip clip)
        {
            run.Stage("a template magazine with an impact of its own", 120f);
            var spec = Kit.Item(Mag)?.Spec();
            if (!run.Check("TestMag33's spec", spec != null, spec != null ? "read" : "none")) yield break;
            // on the spec for the whole stage: the copy plays what its spec holds when it lands
            spec.Sounds[ItemSounds.Impact] = clip;
            GameObject ours = null;
            try
            {
                yield return SpawnMag(run, Mag, g => ours = g);
                if (!run.Check("TestMag33 spawned", ours != null, ours != null ? ours.name : "none")) yield break;
                var own = ours.GetComponent(TemplateImpact);
                run.Check("TestMag33 carries TubeKit's impact player", own != null, own != null ? "TemplateImpactSound" : "none");
                var d = new Drop();
                yield return Fall(run, place, ours, 0f, d);
                int played = Counter(own, "Impacts");
                Landed(run, "TestMag33", d);
                run.Check("its own impact plays, and the game's does not", played > 0 && d.Game == 0, $"its own {played}, {d}");
                run.Check("its audio profile, for the holster sounds, is still its template's", d.Profile.EndsWith("/Audio_Object_Mag_PistolMetal", StringComparison.Ordinal), d.Profile);
            }
            finally
            {
                spec.Sounds.Remove(ItemSounds.Impact);
                if (ours != null) UnityEngine.Object.Destroy(ours);
            }
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ built items
        static ItemSpec Block(AudioClip clip)
        {
            var spec = new ItemSpec
            {
                Name = "Impact Block",
                MassKg = 0.3f,
                Nodes =
                {
                    new ItemNode
                    {
                        Name = "Body",
                        Colliders = { new ItemCollider { Size = new Vector3(0.05f, 0.12f, 0.03f) } },
                    },
                },
                // the grip of the control, whose impact the game is proven to play
                Grab = new GrabSpec { GrabPoints = { new GrabPointSpec { Node = "Body", CopyFrom = Kit.G17Mag } } },
            };
            if (clip != null) spec.Sounds[ItemSounds.Impact] = clip;
            return spec;
        }

        static IEnumerator BuiltLands(SelfTestRun run, Place place)
        {
            run.Stage("a built item lands as the game item its grab point copies", 120f);
            var block = Kit.Mod.Items.Build(Block(null), place.Front(0.7f, 0.2f, 0f), place.Facing);
            yield return run.WaitGame(1f);
            if (!run.Check("the block is here", block != null, block != null ? block.Root.name : "none")) yield break;
            var d = new Drop();
            yield return Fall(run, place, block.Root, 0f, d);
            Landed(run, "the block", d);
            run.Check("the block has the audio profile of the magazine its grab point copies", d.Profile.EndsWith("/Audio_Object_Mag_PistolMetal", StringComparison.Ordinal), d.Profile);
            run.Check("the game plays the block's impact", d.Game > 0, d.ToString());
            block.Destroy();
            yield return run.WaitGame(0.3f);
        }

        static IEnumerator BuiltOwn(SelfTestRun run, Place place, AudioClip clip)
        {
            run.Stage("a built item with an impact of its own", 120f);
            var block = Kit.Mod.Items.Build(Block(clip), place.Front(0.7f, 0.2f, 0f), place.Facing);
            yield return run.WaitGame(1f);
            if (!run.Check("the block is here", block != null, block != null ? block.Root.name : "none")) yield break;
            var item = block.Root.GetComponent(KitItem);
            int before = Counter(item, "Impacts");
            var d = new Drop();
            yield return Fall(run, place, block.Root, 0f, d);
            int played = Counter(item, "Impacts") - before;
            Landed(run, "the block", d);
            run.Check("its own impact plays, and the game's does not", played > 0 && d.Game == 0, $"its own {played}, {d}");
            block.Destroy();
            yield return run.WaitGame(0.3f);
        }
    }
}
