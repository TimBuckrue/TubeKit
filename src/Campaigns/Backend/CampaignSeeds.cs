// Stage seeds from a campaign seed: the creator's convenience. A creator's tool (python -m tubekit_py.campaignpkg bake,
// and TubeKit for Unity later) bakes the campaign seed into every stage's own seed and writes the stages' numbers into
// campaigns.json. The game reads only the stages' seeds, so inserting, removing, or moving a stage later never changes a
// floor already chosen. The campaign seed stays in the file as a record and is never read by the run.
//
// Stage N's seed is SplitMix64 of the campaign seed and N, cut to 0 to 2147483646, the range of the game's own stage
// seeds. Unity-free and game-free: python\tubekit_py\campaignpkg.py does the same on the same vectors.
using System;

namespace TubeKit.Backend
{
    internal static class CampaignSeeds
    {
        /// <summary>stage <paramref name="number"/>'s seed (1 for the first) from a campaign seed</summary>
        internal static int StageSeed(int campaignSeed, int number)
        {
            ulong z = unchecked((ulong)(uint)campaignSeed * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)number * 0xD1B54A32D192ED03UL);
            return (int)(Mix(z) % ((ulong)CampaignRules.MaxSeed + 1UL));
        }

        /// <summary>the seeds of stages 1 to <paramref name="count"/></summary>
        internal static int[] Bake(int campaignSeed, int count)
        {
            var seeds = new int[Math.Max(0, count)];
            for (int i = 0; i < seeds.Length; i++) seeds[i] = StageSeed(campaignSeed, i + 1);
            return seeds;
        }

        /// <summary>
        /// the campaign's stages given seeds from its campaign seed: every stage, or with <paramref name="onlyRandom"/> only
        /// the stages left random. The campaign keeps the seed as its record
        /// </summary>
        internal static void BakeInto(CampaignSpec c, int campaignSeed, bool onlyRandom)
        {
            c.Seed = campaignSeed;
            for (int i = 0; i < c.Stages.Count; i++)
                if (!onlyRandom || !c.Stages[i].Seed.HasValue) c.Stages[i].Seed = StageSeed(campaignSeed, i + 1);
        }

        internal static ulong Mix(ulong z)
        {
            unchecked
            {
                z += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
