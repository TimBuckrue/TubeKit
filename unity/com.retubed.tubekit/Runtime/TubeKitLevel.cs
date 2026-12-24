// A sandbox level made as a scene: its name and picture in the Hub's panel, and its sky, light, fog, and sound. Data
// only: the exporter (Editor\Levels) reads it and writes levels.json. One per scene. Every active GameObject of the scene
// that draws, collides, or shines is the level.
// Unity needs each component in a file of its own name. A level feature adds its fields in a partial file of its own,
// such as TubeKitLevel.Navigation.cs.
// The values named Game Default were named Base Scene before 1.2.0. Their numbers are kept, so older scenes open as
// they were saved.
using UnityEngine;

namespace TubeKit.Unity
{
    public enum LevelSky
    {
        [Tooltip("TubeKit's default sky: one light blue.")]
        GameDefault = 0,
        [Tooltip("One color over the whole sky.")]
        Color = 1,
        [Tooltip("The skybox of the Lighting window's Environment, any skybox material. TubeKit draws it into a cubemap when the level is built, and the game shows it.")]
        Skybox = 2,
    }

    public enum LevelAmbient
    {
        [Tooltip("TubeKit's default ambient light: a neutral gray from every side.")]
        GameDefault = 0,
        [Tooltip("One color of light from every side, on the level, the player's hands, and every item.")]
        Color = 1,
        [Tooltip("The Environment Lighting of the Lighting window (from the skybox, a gradient, or a color), as Unity computes it.")]
        Environment = 2,
    }

    public enum LevelFog
    {
        [Tooltip("No fog setting of the level's own: the game's stays.")]
        GameDefault = 0,
        [Tooltip("No fog.")]
        None = 1,
        [Tooltip("Fog of a color and a density. Far things fade into it.")]
        Fog = 2,
    }

    /// <summary>A sandbox level made as a scene: the level's name, picture, sky, light, fog, and sound.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Level")]
    public sealed partial class TubeKitLevel : MonoBehaviour
    {
        [Tooltip("Letters, digits, and underscores, unique in the mod. Keep it between releases: vault scenes saved in the level name it.")]
        public string id = "";

        [Tooltip("The level's name in the Hub's sandbox panel.")]
        public string displayName = "";

        [Tooltip("The text on the level's own page in the panel.")]
        [TextArea(2, 5)] public string description = "";

        [Tooltip("The short text under the name in the panel's grid. The game's levels say Sandbox Scene.")]
        public string gridDescription = "Sandbox Scene";

        [Tooltip("The picture in the panel: a PNG or JPG, about twice as wide as high, such as 512 x 256. Take Picture makes one from the Scene view.")]
        public Texture2D picture;

        [Tooltip("Only to keep the content ID of an earlier release. Empty: extref://<the mod's GUID>/Scene/<ID>.")]
        public string contentId = "";

        [Tooltip("Only to keep the scene ID of an earlier release: 32 hex digits. Empty: one made from the content ID.")]
        public string sceneGuid = "";

        [Tooltip("The sky.")]
        public LevelSky sky = LevelSky.Color;

        [Tooltip("The sky's color.")]
        public Color skyColor = new Color(0.45f, 0.62f, 0.85f, 1f);

        [Tooltip("The light from every side, on the level and on everything in it.")]
        public LevelAmbient ambient = LevelAmbient.Color;

        [Tooltip("The ambient light's color.")]
        public Color ambientColor = new Color(0.5f, 0.5f, 0.55f, 1f);

        [Tooltip("The ambient light's strength, 0 to 8. 1 is the color as it is.")]
        [Range(0f, 8f)] public float ambientIntensity = 1f;

        [Tooltip("The fog.")]
        public LevelFog fog = LevelFog.None;

        [Tooltip("The fog's color.")]
        public Color fogColor = new Color(0.75f, 0.8f, 0.85f, 1f);

        [Tooltip("How thick the fog is, 0 to 1. 0.005 hides things about 250 m away. 0.05 hides them at about 25 m.")]
        [Range(0f, 0.1f)] public float fogDensity = 0.005f;

        [Tooltip("The game surface of every collider without a TubeKit Surface of its own, such as Concrete_Solid. Bullet holes, impacts, and their sounds follow it.")]
        public string defaultSurface = "Concrete_Solid";

        [Tooltip("The head camera's far clip in meters: what is farther is not drawn. 0 keeps the game's.")]
        public float drawDistance = 1000f;

        [Tooltip("Adds Return To Hub to the pause menu.")]
        public bool returnToHub = true;

        [Tooltip("The tail after a gunshot, one of the game's tail classes, such as OutsideForest. Empty: OutsideOpen.")]
        public string soundTail = "";

        [Tooltip("The reverb, one of the game's reverb classes, such as Forest. Empty: None, no reverb.")]
        public string soundReverb = "";

        [Tooltip("The ambience, one of the game's ambience classes, such as Forest1, or None for silence. Empty: None.")]
        public string soundAmbience = "";
    }
}
