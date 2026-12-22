// One mod: its identity, its items, and how it is built. One profile makes one zip for RETUBED's Mods page.
// The editor side (Editor\Profile) turns it into a TubeKit project (tubekit.json, the item package, and the plugin's
// source) and runs TubeKit's tools on it.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    public enum ModCodeMode
    {
        [Tooltip("TubeKit writes the plugin. It lists every item in the VendO. No code needed.")]
        Generated = 0,
        [Tooltip("Your own plugin source, in a folder outside Assets. It loads the item package itself.")]
        OwnSource = 1,
    }

    public enum VendoButtonOpens
    {
        [Tooltip("The page of one of the mod's items in the item spawner.")]
        Item = 0,
        [Tooltip("A folder in the item spawner.")]
        Folder = 1,
    }

    /// <summary>A button on the VendO's main page, after the game's own. Generated code adds it with mod.Vendo.AddButton.</summary>
    [Serializable]
    public sealed class TubeKitVendoButton
    {
        [Tooltip("The button's own ID, such as Crates. Letters, digits, and underscores. Unique in the mod.")]
        public string id = "";

        [Tooltip("The button's name, such as CRATES. It is written on the button when there is no picture.")]
        public string name = "";

        [Tooltip("The button's color.")]
        public Color color = new Color(0.25f, 0.33f, 0.42f, 1f);

        [Tooltip("A PNG or JPG of 1024 x 256 with the name drawn in it, on a clear background. Empty: the name is written on the button.")]
        public Texture2D picture;

        [Tooltip("What a press opens in the item spawner.")]
        public VendoButtonOpens opens = VendoButtonOpens.Item;

        [Tooltip("For Item: one of the profile's items, listed in the VendO.")]
        public GameObject item;

        [Tooltip("For Folder: game:<folder ID>, item:<game item ID>, own:<mod folder ID>, or path:<names>, as an item's VendO folders.")]
        public string folder = "";

        [Tooltip("On: the button shows only on the VendOs of sandbox levels. Off: it shows on every VendO.")]
        public bool sandboxOnly = true;
    }

    public enum TubeKitSoundMode
    {
        [Tooltip("Your sounds play in place of the game's.")]
        Replace = 0,
        [Tooltip("Your sounds play together with the game's.")]
        Layer = 1,
        [Tooltip("Nothing plays: the game's sound is silent where this fits.")]
        Mute = 2,
    }

    public enum TubeKitSoundLoop
    {
        [Tooltip("Loops when the game's sound loops, and plays once when it plays once.")]
        Auto = 0,
        [Tooltip("Always loops, until the game stops its sound.")]
        Loop = 1,
        [Tooltip("Always plays once.")]
        Once = 2,
    }

    /// <summary>One of the game's sounds replaced by sounds of the mod's own. The build writes it into items\sounds.json.</summary>
    [Serializable]
    public sealed class TubeKitSoundReplacement
    {
        [Tooltip("The game's sound: its name, starting with event:/, as the sound names switch writes it in the log, or its ID in braces. The search button lists the game content list's sounds.")]
        public string sound = "";

        [Tooltip("Your sounds. One is picked at random each time the game's sound plays. A .wav or .ogg file is shipped as it is. Any other clip is turned into a WAV file, which needs its Load Type set to Decompress On Load.")]
        public List<AudioClip> clips = new List<AudioClip>();

        [Tooltip("Only on these items, separated by commas: own:<ID> for one of the profile's items, a game item's ID such as G17Gen3, or a content ID. Empty: on every item, and where no item is involved.")]
        public string items = "";

        [Tooltip("Only in these levels, separated by commas, such as Sandbox_IndoorRange. Empty: every level.")]
        public string levels = "";

        [Tooltip("Only for impacts on these surfaces, separated by commas, such as Metal. Empty: every surface.")]
        public string surfaces = "";

        [Tooltip("Only for this voice line, by its key as the sound names switch writes it. Empty: every line.")]
        public string line = "";

        public TubeKitSoundMode mode = TubeKitSoundMode.Replace;

        [Tooltip("Whether your sound loops.")]
        public TubeKitSoundLoop loop = TubeKitSoundLoop.Auto;

        [Tooltip("The lowest and highest volume, 0 to 4, where 1 is the file as it is. Each play picks one between them. The same twice: a fixed volume.")]
        public Vector2 volume = new Vector2(1f, 1f);

        [Tooltip("The lowest and highest pitch, 0.25 to 4, where 1 is the file as it is. Each play picks one between them.")]
        public Vector2 pitch = new Vector2(1f, 1f);

        [Tooltip("Which of two replacements of the same sound wins when both fit the same way: the higher number.")]
        public int priority;
    }

    [CreateAssetMenu(menuName = "TubeKit/Mod Profile", fileName = "Mod Profile", order = 200)]
    public sealed class TubeKitModProfile : ScriptableObject
    {
        [Tooltip("The plugin's GUID, such as yourname.fieldkit. Permanent once released.")]
        public string guid = "yourname.mymod";

        [Tooltip("The mod's name on the Mods page.")]
        public string modName = "My Mod";

        [Tooltip("Three numbers, such as 1.0.0.")]
        public string version = "1.0.0";

        public string author = "yourname";

        [Tooltip("One sentence. The Mods page shows it.")]
        [TextArea(2, 4)] public string description = "";

        public string website = "";

        [Tooltip("Your GitHub repository as owner/repo, such as yourname/MyMod. RETUBED offers players each newer release there: tag it v1.2.3 and attach the zip Make Zip made. Empty: no updates from GitHub.")]
        public string github = "";

        [Tooltip("The oldest RETUBED the mod works with, such as 0.2.20. RETUBED installs no update of the mod that needs a newer one. Empty: any RETUBED with mods.")]
        public string retubedVersion = "";

        [Tooltip("The first part of the zip's name and of its plugins folder. Empty: the author.")]
        public string zipNamespace = "";

        [Tooltip("The DLL's name without .dll. Empty: made from the mod's name.")]
        public string assemblyName = "";

        [Tooltip("The oldest TubeKit the mod runs on.")]
        public string tubeKitVersion = "1.0.0";

        [Tooltip("Shipped as README.md. Empty: a short one is written.")]
        public TextAsset readme;

        [Tooltip("Shipped as LICENSE. Empty: none is shipped.")]
        public TextAsset license;

        [Tooltip("The item prefabs of the mod: each has a TubeKit Item on its root.")]
        public List<GameObject> items = new List<GameObject>();

        [Tooltip("The sandbox levels of the mod: scenes, each with one TubeKit Level. TubeKit > Create > Level makes one.")]
        public List<UnityEngine.Object> levels = new List<UnityEngine.Object>();

        [Tooltip("Calibers and magazine fits of the mod's own, each made from one of the game's. Its rounds, magazines, and guns name one as own:<ID>.")]
        public List<TubeKitDefinition> definitions = new List<TubeKitDefinition>();

        [Tooltip("Mount types of the mod's own, each made from one of the game's. Its attachments, mounts, and guns' own rails name one as own:<ID>.")]
        public List<TubeKitMountType> mountTypes = new List<TubeKitMountType>();

        [Tooltip("Buttons on the VendO's main page, after the game's own, in this order. Generated code only.")]
        public List<TubeKitVendoButton> vendoButtons = new List<TubeKitVendoButton>();

        [Tooltip("The game's sounds replaced by sounds of your own, everywhere or only on some items. Generated code and Own Source alike: TubeKit reads them by itself.")]
        public List<TubeKitSoundReplacement> soundReplacements = new List<TubeKitSoundReplacement>();

        [Tooltip("Where the items come from, for the log. Such as: Field Kit 2.0 by yourname.")]
        public string source = "";

        public ModCodeMode code = ModCodeMode.Generated;

        [Tooltip("For Own Source: the folder of your .cs files, from the project's folder, outside Assets. Such as ModSource/FieldKit.")]
        public string sourceFolder = "";

        [Tooltip("For Own Source: the self-test suite Test in Game runs. Empty: the mod's only suite.")]
        public string testSuite = "";

        [Tooltip("Files shipped beside the DLL, such as asset bundles: paths from the project's folder.")]
        public List<string> extraFiles = new List<string>();

        [Tooltip("On: converted items in this mod are your own work, and may be shipped in the zip.")]
        public bool convertedItemsAreMine;
    }
}
