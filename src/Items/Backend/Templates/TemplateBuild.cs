// The ways a template item comes into the world: a mod's code (ModItems.Build), the VendO (its spawn routine and its
// picture), and the game's own spawn calls (VendoSpawning's prefixes). A round always comes from the game's own spawn,
// served from its prefab entry. A magazine, a gun, or a glove's pickup object is made by TemplateCopy.
using System.Collections;
using System.Runtime.CompilerServices;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class TemplateBuild
    {
        /// <summary>ModItems.Build for a template item: the live item, or null with one error line</summary>
        internal static BuiltItem Build(TubeMod mod, PackageItem pi, Vector3 pos, Quaternion rot)
        {
            var t = TemplateDefs.Of(pi);
            string why = t == null ? "it was not read as a template item" : TemplateDefs.Problem(t);
            GameObject go = null;
            if (why == null)
            {
                if (t.Kind == ItemKind.Round) go = SpawnRound(t, pos, rot, out why);
                else go = TemplateCopy.SpawnNow(t, pos, rot, out why);
            }
            if (go == null)
            {
                mod.Log.Error($"{(t != null ? t.What : pi.Id)} cannot be built: {VendoBackend.Plain(why ?? "it was not made")}.");
                return null;
            }
            return TemplateCopy.Wrap(t, go);
        }

        /// <summary>a round from the game's own spawn (its prefab entry), drawn as the mod's when the model is ready</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static GameObject SpawnRound(TemplateItem t, Vector3 pos, Quaternion rot, out string why)
        {
            why = null;
            RoundTemplates.Skin(t);
            var go = Footlong.Items.SpawnItem(t.Def, pos, rot);
            if (go == null) why = "the game's spawn gave no object";
            return go;
        }

        /// <summary>the VendO's spawn routine for a template item (a round reaches it only from a mod's own call)</summary>
        internal static IEnumerator VendoSpawn(TemplateItem t, VendoSpawnRequest r)
        {
            if (t.Kind == ItemKind.Round)
            {
                string why = TemplateDefs.Problem(t);
                var go = why == null ? Safe.Run(t.Mod.Log, "spawning " + t.Pi.Id, () => SpawnRound(t, r.Position, r.Rotation, out why), null) : null;
                if (go != null) r.Done(go); else r.Fail(why ?? "the round could not be spawned");
                yield break;
            }
            yield return TemplateCopy.Spawn(t, r.Position, r.Rotation, r.MustFinishNow, (go, why) =>
            {
                if (go != null) r.Done(go); else r.Fail(why ?? "the copy was not made");
            });
        }

        /// <summary>the VendO's picture: an inert copy with the template's look and the package's model, its prefab loaded over frames</summary>
        internal static IEnumerator Picture(TemplateItem t, IconModelRequest r) => TemplateCopy.InertRoutine(t, r);

        /// <summary>true when the VendO lists the item and may spawn it</summary>
        internal static bool Available(TemplateItem t) => t != null && TemplateDefs.Problem(t) == null && t.Probe != 3;
    }
}
