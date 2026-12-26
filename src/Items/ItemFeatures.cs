namespace TubeKit
{
    /// <summary>
    /// The Items module's features for the kinds made from a game item as a template, rounds, magazines, guns, gloves,
    /// melee weapons, and muzzle devices, for skins on the game's items, and for hand shapes. Each is available when this game build has everything it needs, and unavailable with the reason
    /// otherwise. A package item of an unavailable kind is not built and not listed, with one line in the mod's log.
    /// </summary>
    public static class ItemFeatures
    {
        /// <summary>Rounds made from a game round: <see cref="ItemKind.Round"/>.</summary>
        public static readonly Feature Rounds = new Feature("Items.Rounds", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>Magazines made from a game magazine: <see cref="ItemKind.Magazine"/>.</summary>
        public static readonly Feature Magazines = new Feature("Items.Magazines", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>Guns made from a game gun: <see cref="ItemKind.FirearmFromTemplate"/>.</summary>
        public static readonly Feature Firearms = new Feature("Items.Firearms", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Glove skins made from a game glove: <see cref="ItemKind.Gloves"/>. Unavailable when this game build moved a
        /// member they need: the package's gloves are then not built or listed, with one line in the log, and the game's
        /// gloves are as they are.
        /// </summary>
        public static readonly Feature Gloves = new Feature("Items.Gloves", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Melee weapons made from a game melee item: <see cref="ItemKind.Melee"/>. Unavailable when this game build moved a
        /// member they need: the package's melee weapons are then not built or listed, with one line in the log.
        /// </summary>
        public static readonly Feature Melee = new Feature("Items.Melee", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Muzzle devices made from a game muzzle device: <see cref="ItemKind.MuzzleDevice"/>. Unavailable when this game
        /// build moved a member they need: the package's muzzle devices are then not built or listed, with one line in the log.
        /// </summary>
        public static readonly Feature MuzzleDevices = new Feature("Items.MuzzleDevices", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Skins on the game's own items, from an item package's <c>skins</c> (format 8): every copy of a game item a skin
        /// names draws with it. Unavailable when this game build moved a member they need: the game's items then look as
        /// they are, with one line in the log.
        /// </summary>
        public static readonly Feature Skins = new Feature("Items.Skins", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Hand shapes on items' grab points, from an item package's <c>handShapes</c>, and blend settings of each built
        /// item's own. Unavailable when this game build moved a member they need: items are then built with the game's
        /// hands, and a copy of an item shares its grab points' blend settings with the game item it copies.
        /// </summary>
        public static readonly Feature Hands = new Feature("Items.Hands", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Lasers on items (<see cref="ItemNode.Laser"/>), the game's own. Unavailable when this game build moved a member
        /// they need: items are then built without their lasers, with one line in the mod's log.
        /// </summary>
        public static readonly Feature Lasers = new Feature("Items.Lasers", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Reflex and holographic sights on items (<see cref="ItemNode.ReflexSight"/>), the game's own. Unavailable when this
        /// game build moved a member they need: the lens then draws the mod's own material and no reticle.
        /// </summary>
        public static readonly Feature Sights = new Feature("Items.Sights", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Magnified scopes on items (<see cref="ItemNode.Scope"/>) with their zoom rings, the game's own. Unavailable when
        /// this game build moved a member they need: the lenses then draw the mod's own materials and no picture.
        /// </summary>
        public static readonly Feature Scopes = new Feature("Items.Scopes", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Mount types of a mod's own (<see cref="ModItems.AddMountType"/>, an item package's <c>mountType</c> definitions),
        /// and mounts on items (<see cref="ItemNode.Mount"/>). Unavailable when this game build moved a member they need:
        /// an <c>own:&lt;id&gt;</c> mount then fits nothing, with one line in the mod's log.
        /// </summary>
        public static readonly Feature MountTypes = new Feature("Items.MountTypes", FeatureState.NotImplemented, TubeFeatures.NotYet);

        /// <summary>
        /// Foregrips: a grab point of an attachment copied from a game foregrip's grip aims the gun with the second hand,
        /// as that foregrip does. Unavailable when this game build moved a member it needs: the grab point is then held
        /// as a plain grip.
        /// </summary>
        public static readonly Feature Foregrips = new Feature("Items.Foregrips", FeatureState.NotImplemented, TubeFeatures.NotYet);
    }
}
