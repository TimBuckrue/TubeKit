// The game members the template kinds set by name, checked once at start (ItemsBoot), so a game update turns the kinds
// off with one reason instead of failing at the first spawn.
using System;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;

namespace TubeKit.Backend
{
    internal static class TemplateProbe
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            var checks = new (Type type, string field)[]
            {
                (typeof(ItemDef), "_prefab"), (typeof(ItemDef), "_massGrams"), (typeof(ItemDef), "_bounds"), (typeof(ItemDef), "_icon"),
                (typeof(ItemDef), "_viewAxis"), (typeof(ItemDef), "_spawnUpAxis"),
                (typeof(ItemSpawnerDef), "_isHidden"), (typeof(ItemSpawnerDef), "_itemName"), (typeof(ItemSpawnerDef), "_relatedItems"),
                (typeof(ItemLootDef), "_incidence"), (typeof(ItemStorableDef), "allowSpawnLock"),
                (typeof(ItemRoundContainerDef), "_type"), (typeof(ItemRoundContainerDef), "_compatibleRoundTypes"),
                (typeof(ItemRoundContainerDef), "_containerType"), (typeof(ItemRoundContainerDef), "_capacity"), (typeof(ItemRoundContainerDef), "_defaultRound"),
                (typeof(ItemFirearmDef), "_inaccuracyMOA"), (typeof(ItemFirearmDef), "_roundTypes"), (typeof(ItemFirearmDef), "_compatibleContainers"),
                (typeof(ItemFirearmDef), "_defaultRounds"),
                (typeof(RoundTypeDef), "_displayName"), (typeof(RoundContainerTypeDef), "_displayName"),
                (typeof(Magazine), "_containerType"), (typeof(Magazine), "followerSpringTransform"), (typeof(Magazine), "followerDummyRounds"),
                (typeof(MagazineWell), "_compatibleContainerTypes"), (typeof(MagazineWell), "_magCatch"),
                (typeof(CyclicBolt.AnimationTransform), "transform"), (typeof(CyclicBolt.AnimationTransform), "useCustomAnimation"),
                (typeof(CyclicBolt.AnimationTransform), "middlePoses"), (typeof(CyclicBolt.AnimationTransform), "finalPose"),
                (typeof(FireControlGroup), "trigger"), (typeof(FireControlGroup), "hammer"), (typeof(FireControlGroup), "selectors"),
                (typeof(Recoil), "recoilFactor"), (typeof(FirearmBase), "audio_shot"),
                (typeof(VirtualRigidbody), "_mass"), (typeof(VirtualRigidbody), "overrideItemMass"), (typeof(VirtualRigidbody), "itemMassOverride"),
                (typeof(SurfaceMaterial), "_def"),
                (typeof(SmartAmmoSpawner), "rounds"), (typeof(SmartAmmoSpawner), "roundLookup"),
            };
            foreach (var (type, field) in checks)
                if (TemplateFields.Field(type, field) == null) return type.Name + "." + field;
            return null;
        }
    }
}
