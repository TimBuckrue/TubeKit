// The gloves of suite "hub" (items\gloves): a glove's hub part puts its price on the glove's definition as on every kind
// made from a template, and the RecyclR takes a glove at that price.
//   price    with the switch on: HubGloves 25, 0, 10 (the mustard left out is the template's), both of the RecyclR's flags
//            off. HubPlainGloves (no hub part) its template's (Gloves_Tactical_1), or none on a game build whose gloves
//            have no price
//   recycle  HubGloves in the RecyclR's chute: it pays the game's rule on the price at the profile's efficiency, and the
//            player's resources go up by that much. The chute senses VirtualRigidbody bodies: on a game build whose own
//            glove (the template) has none, as v200609's has a plain Rigidbody, no glove goes through it, so the part
//            checks that HubGloves have the template's kind of body and says the recycling is not checked
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using Footlong.VendOS.RecyclR;
using TubeKit;
using UnityEngine;

namespace TubeKitHubTest
{
    internal static class HubGloves
    {
        const string Template = "Gloves_Tactical_1";
        /// <summary>the template's content ID: the game's gloves are under Item/, not at the base</summary>
        const string TemplateId = Hub.Base + "Item/" + Template;

        /// <summary>HubGloves' price: its hub part's meat and metal, the template's mustard</summary>
        static int[] Want()
        {
            var tpl = Hub.Price(Hub.Def(TemplateId));
            return new[] { 25, tpl != null ? tpl[1] : 0, 10 };
        }

        internal static IEnumerator Prices(SelfTestRun run)
        {
            run.Stage("the price of gloves", 60f);
            yield return null;
            var pkg = HubTestMod.I.Gloves;
            run.Check("the gloves package was read, nothing skipped", pkg != null && pkg.Status.IsAvailable && pkg.Skipped.Count == 0,
                      pkg == null ? "not loaded" : $"{pkg.Status}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
            var d = Hub.Def("HubGloves");
            var got = Hub.Price(d);
            bool flags = d != null && d.TryGetProperty<ItemVendableDef>(out var vd) && vd != null && !vd.IgnoresRecyclerEfficiency && !vd.UseRandomMultiplier;
            run.Check($"HubGloves cost {Hub.Three(Want())} (the hub part's price, the mustard the template's)", got != null && got.SequenceEqual(Want()) && flags,
                      $"{Hub.Three(got)}, flags off {flags}");
            var tpl = Hub.Price(Hub.Def(TemplateId));
            run.Check(Template + " is found by its content ID", Hub.Def(TemplateId) != null, TemplateId);
            var plain = Hub.Price(Hub.Def("HubPlainGloves"));
            run.Log($"{Template} costs {Hub.Three(tpl)} on this game build");
            run.Check("HubPlainGloves cost their template's price, they have no hub part", Hub.Three(plain) == Hub.Three(tpl), $"{Hub.Three(plain)}, the template {Hub.Three(tpl)}");
        }

        internal static IEnumerator Recycle(SelfTestRun run, ItemSpawner s)
        {
            run.Stage("the RecyclR with gloves", 180f);
            var rec = UnityEngine.Object.FindObjectsByType<RecyclR>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x != null && x.VendOS == s.VendOS)
                      ?? UnityEngine.Object.FindObjectsByType<RecyclR>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (!run.Check("the range's VendO has a RecyclR", rec != null)) yield break;
            float eff = 0.135f;
            try
            {
                var up = Hub.Invoke(Hub.F(rec, "_recyclerEfficiencyUpgrade"), "GetAsset") as BaseUpgradeDef;
                eff = up.GetValue(FlagManager.GetFlagValue(up.Flag));
            }
            catch (Exception e) { run.Log("efficiency: " + e.Message); }
            GameObject gloves = null, game = null;
            yield return run.Spawn(Hub.Id("HubGloves"), Place(), g => gloves = g);
            yield return run.Spawn(TemplateId, Place() + Vector3.right * 0.3f, g => game = g);
            yield return run.WaitGame(0.3f);
            var body = gloves != null ? gloves.GetComponent<VirtualRigidbody>() : null;
            bool gameBody = game != null && game.GetComponent<VirtualRigidbody>() != null;
            run.Check("HubGloves spawned, with the body of the game's " + Template, gloves != null && game != null && (body != null) == gameBody
                      && (gloves.GetComponent<Rigidbody>() != null) == (game.GetComponent<Rigidbody>() != null),
                      $"{(gloves != null ? gloves.name : "nothing spawned")}: VirtualRigidbody {body != null}; {(game != null ? game.name : "no game glove")}: VirtualRigidbody {gameBody}");
            if (game != null) UnityEngine.Object.Destroy(game);
            if (body == null)
            {
                if (gloves != null && !gameBody)
                    run.Log($"the RecyclR's chute senses VirtualRigidbody bodies, and the game's {Template} has none on this build, so no glove goes through it: the recycling of gloves is not checked");
                if (gloves != null) UnityEngine.Object.Destroy(gloves);
                yield break;
            }
            var want = Want().Select(x => (int)(eff * (float)x)).ToArray();
            Currencies total = default;
            try
            {
                Hub.Invoke(rec, "UpdateItems", new List<VirtualRigidbody[]> { new[] { body } });
                total = (Currencies)Hub.F(rec, "_total");
            }
            catch (Exception e) { run.Log("the RecyclR's scan: " + e.GetType().Name + ": " + e.Message); }
            run.Check($"the RecyclR pays the game's rule for HubGloves: {Hub.Three(want)}", total.Meat == want[0] && total.Mustard == want[1] && total.Metal == want[2] && want.Sum() > 0,
                      $"{total.Meat}, {total.Mustard}, {total.Metal}");
            Hub.Wallet(0, 0, 0);
            rec.DoRecycle();
            yield return run.WaitGame(0.3f);
            var got = Hub.Wallet();
            run.Check("recycled: HubGloves are gone and the player's resources went up by that much", gloves == null && got.SequenceEqual(want),
                      $"{Hub.Three(got)}, the gloves {(gloves == null ? "gone" : "still there")}");
            if (gloves != null) UnityEngine.Object.Destroy(gloves);
        }

        static Vector3 Place()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            return (head != null ? head.position : Vector3.up * 1.6f) + fwd * 0.8f + Vector3.down * 0.4f;
        }
    }
}
