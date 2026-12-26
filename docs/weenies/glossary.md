# Glossary

Every word these pages use that you may not know, in one plain sentence each.

| Word | What it means |
| --- | --- |
| Action point | The chamber of a gun. Moving it moves what feeds the chamber with it. |
| Ambient light | Light from every side, on the level and on everything in it. |
| Attach point | The point of an attachment that sits on the mount. |
| Attachment | An item that goes on a mount, such as a flashlight on a gun's rail. |
| Baked lighting | Light Unity computes ahead into lightmaps and probes, with the shadows of its lamps. The game shows it as Unity baked it. |
| BepInEx | The program that loads mods into the game. RETUBED downloads it when you turn mods on. |
| Bolt | The part that closes the chamber behind the round. A bolt action's is worked by hand. |
| Bolt action | A rifle worked by turning its bolt up, drawing it back, pushing it forward, and turning it down between shots. |
| Break action | A gun whose barrels swing down on a hinge to load and to take the cases out. |
| Breech block | A rolling block's block, which closes the chamber. |
| Build folder | The folder where TubeKit writes your mod at each build: `TubeKitBuild\<Assembly Name>` in your project. |
| C# | The programming language mods are written in. |
| Caliber | The kind of round a gun and a magazine take. |
| Campaign | A route through Facility levels, picked on the Hub's Facility panel. The game has its own, and a mod can add custom campaigns. |
| `campaigns.json` | The file in your mod that describes its custom campaigns. Your code reads it with one line. |
| Chamber | The place in a gun where the round sits when it is fired. |
| Chip | How an item turns up, by chance, in a VendO of a Facility run. |
| Collider | The shape the game feels for an object: what hands find and bullets hit. |
| Component | A part of a GameObject with settings of its own, such as a collider or a TubeKit Item. |
| ConfiguR | The VendO's settings app, drawn CONFIGUR on its button. TubeKit's code and reference call it ConfiguR. Mods can add pages to it. |
| Console window | The window BepInEx opens beside the game. It shows the log as the game runs. |
| Content ID | The full ID of an item, folder, or level in the game, such as `extref://yourname.railkit/Item/Crate`. |
| Content listing | The pages `tubekit.py content` writes about your own game: the IDs of its items, levels, surfaces, sound classes, and Facility content. |
| Copy of a prefab | A prefab placed in a scene, which Unity calls a prefab instance. Its name is blue in the Hierarchy. Changes to it stay on the copy until **Apply to Prefab**. |
| Course | A dynamic shooting course: a level with **TubeKit Course**, listed in the game's Dynamic Shooting picker and scored by the game's own runner. |
| Course target | A target of a course, placed with a TubeKit Spawn of the kind **Course Target**: paper, steel, a spinner, and more. |
| Crane | The arm a revolver's cylinder swings out on. |
| Cylinder | A revolver's turning drum of chambers. |
| Decal | A picture laid on the level's surfaces, such as a sign or a stain, made with a URP Decal Projector. |
| Definitions | The profile's list of calibers and magazine fits of the mod's own, which its items name as `own:<ID>`. |
| Display name | The name the game shows for an item. |
| `.dll` | A file of compiled code. A plugin is one. |
| Double action | A revolver's trigger pull that turns the cylinder and drops the hammer by itself. Single action needs the hammer thumbed back first. |
| Draw distance | How far the player sees in a level, in meters. |
| Ejector | The part that pushes or throws the cases out: a revolver's rod, a break action's or a rolling block's ejector. |
| Emission | The glow of a material, as on a lamp's lens. |
| Encounter | A group of enemies a Facility room or hall spawns. |
| Enemy Navigation | Where the game's enemies can walk in a level, built from its colliders when it loads. |
| Extract rule | What a stage lets the player take home: what is in the container, everything they carry, or no way home at all. |
| Eye relief | How far from the eye a scope's picture is seen whole. The game brings a scope to that distance when you shoulder the gun. |
| The Facility | The game's campaign of levels you fight through, started from a panel in the Hub. |
| Facility level | One of the seven levels of the Facility, such as Upper Reach or the Habs. The game generates a new floor of it from a seed. |
| Follower | The plate in a magazine that pushes the rounds up. |
| Fore-end | The grip under a pump gun's barrel that the hand slides to work it. |
| Foregrip | A grip under a gun's barrel for the second hand, which aims the gun. A grab point copied from a game foregrip makes one. |
| Free play | The Facility panel's mode for one level at a time, with free loadouts and nothing kept. |
| Game build | The version of the game itself, such as v200609. A mod made for one game build may need an update after the next. |
| Game content list | The IDs of the game's items, folders, surfaces, and mount types, read from your own game into your Unity project. |
| GameObject | One object in Unity: a model, a light, an empty point, or a group of them. |
| Game part | A part of a game item, such as a slide, drawn by a node of a mod's item. The mod holds only the reference, and the game supplies the part. See [Use a game part in your item](item-game-part.md). |
| Glove skin | Gloves of a mod's own look: a game glove's mesh drawn with the mod's texture. See [A glove skin](item-glove-skin.md). |
| Grab point | A place a hand holds an item. A prop or an attachment gets one from a TubeKit Grab Point. A gun, a magazine, or a round keeps its template's. |
| Grip | The field of TubeKit Hand Shapes that names the grab point its hands are for. On a gun it is one of the template's grab points, such as `_MainGrip`. |
| GUID | A mod's ID for BepInEx, such as `yourname.railkit`. It never changes once the mod is released. |
| H3VR | The first game, Hot Dogs, Horseshoes and Hand Grenades, on PC. Its mods do not run in H3VR2. |
| H3VR2 | The game RETUBED runs, first made for the Quest. |
| Hammer | The part that strikes the round when the trigger lets it go. A bolt action's is its cocking piece. |
| Hand sheet | The game's hand, read from your own game by **Read Hands**, so Unity can draw it. |
| Hierarchy | Unity's list, on the left, of what is in the open scene. |
| Holographic sight | A reflex sight drawn as the game's holographic sights are. **Holographic** on TubeKit Reflex Sight. |
| The Hub | The game's home level, where the game starts. |
| ID | The short name the game and saves know a thing by. On an item: letters, digits, and underscores, such as `Crate`. |
| Indoor Range | One of the game's sandbox levels, with a VendO and targets. TubeKit's tests run there. |
| Inspector | Unity's panel, on the right, with the settings of what you selected. |
| InVentO | The game's inventory of the items a player keeps. |
| Item sheet | One game item read from your own game by **Read Item**: its meshes, its materials by name, and pictures of its textures, so Unity can draw it. It stays on your PC. |
| Item package | Your items written as data, `items\items.json` and its files, which TubeKit reads in the game to build them. |
| Key card door | A door of a Facility level's extraction room, opened by a key card such as L2. In a custom campaign it leads to a later stage. |
| Kind of action | How a gun loads and fires, which its template decides: self-loading, pump, bolt action, break action, rolling block, or revolver. |
| Laser | A **TubeKit Laser** on a part: the game's own laser, with a beam and a dot, switched with B or Y. |
| Latch | A break action's top lever, or a revolver's cylinder latch. |
| Level scene | A Unity scene with a **TubeKit Level** in it: one level of your mod. |
| `levels.json` | The file TubeKit for Unity writes for your levels, beside `items.json`. You never write it by hand. |
| Library | A mod other mods use, such as TubeKit. Players install it once. |
| Light probe | A point that holds baked light for moving things: hands, items, and enemies take the light of the probes near them. |
| Lightmap | A texture of baked light that lies on the level's surfaces. |
| Loadout | What the player starts a Facility run with, found in the first level's container. |
| `LogOutput.log` | BepInEx's log of the last start of the game, in `C:\RETUBED\recompdata\mods\BepInEx`. Every mod writes its lines there. |
| Loot table | The game's list of what a Facility level's VendOs and rooms can hold, by weight. |
| Magazine fit | The kind of magazine a gun takes. |
| Material | How a surface looks: its color, texture, and shine. |
| Meat, Mustard, Metal | The three resources the VendOs of the Hub and the Facility charge for items. |
| MeatKit | The Unity kit for making mods for the first game, H3VR. |
| Mod | A file that adds something to the game or changes it. |
| Model | A file of shapes made in a modeling program, such as an `.fbx` or `.obj` file, that Unity imports. |
| Mods page | The page of the RETUBED window where players turn mods on and off, install them from the **Mod browser** or from a file with **Install from PC**, and uninstall them. |
| Money | What a Facility campaign's loadouts are paid with. |
| Mount | A place on a gun that takes an attachment, such as a Picatinny rail. |
| Mount sensor | The box around an attachment's foot that finds a mount. |
| Mount type | A kind of mount, such as the Picatinny rail. An attachment fits the mount types its **Mounts** lists. |
| Mount type of your own | A mount type your mod declares in the profile's **Mount Types**, written `own:<ID>`. Only your items fit it. |
| Muzzle point | Where the shots leave a gun, and where muzzle devices go. |
| Normal map | A texture that gives a flat surface small bumps and dents in the light. |
| Picatinny rail | The rail on most of the game's guns that attachments click onto, with a slot every 10 mm. Its content ID is `extref://footlong.base/1913Rail`. |
| Player Start | The marker of where the player stands when a level loads. |
| Plugin | One mod in the form BepInEx loads: a `.dll` file. |
| Point light, spot light | A lamp of a level: light around it, or in a cone, out to its range. The game draws at most 32 at once, its own among them. |
| Prefab | A GameObject saved as a file, with everything on it. Each item of your mod is one. |
| Profile | The file that holds one mod: its name, author, version, and its items. |
| Project | A folder Unity works in. Its `Assets` folder holds everything you make. |
| Project window | Unity's panel, at the bottom, with the files of your project. |
| Prop | An item to pick up, carry, and throw. |
| Pump gun | A gun worked by sliding its fore-end back and forward between shots, such as the Model37 shotgun. |
| Quad | Unity's flat square shape, one side only. A lens is one. |
| RecyclR | The game's machine that takes an item back and pays out part of its price. |
| Reflection probe | A point the game renders the level from, so shiny surfaces near it mirror what is around them. |
| Reflex sight | A sight that draws its reticle far ahead, so it stays on the aim point as the head moves. A **TubeKit Reflex Sight** on the lens. |
| Repopulation | Enemies coming back into a Facility level after a while. |
| Reticle | The mark a sight shows on the aim point, such as a dot or a ring. |
| RETUBED | The PC VR rebuild of H3VR2. Its window starts the game and has the Mods page. |
| Revolver | A handgun whose rounds sit in a cylinder that turns with every shot and swings out to load. |
| Riser | An attachment that carries a mount of its own, so other attachments go on top of it. |
| Role | Which part of the template a part of yours moves as, such as **Slide** or **Cylinder**. Each kind of action has its own roles. |
| Rolling block | A rifle whose block rolls back about a pin to open the chamber, with the hammer cocked first. |
| Sandbox level | A level for trying items out, such as the Indoor Range, picked in the Hub's sandbox panel. Its VendO lists mod items. A mod can add sandbox levels of its own. |
| Scene | The space you place objects in to look at them. |
| Scene view | Unity's view, in the middle, of the scene in 3D. |
| Scope | A magnified sight. A **TubeKit Scope** on its eyepiece, the lens toward the eye. |
| Seed | The number a floor is generated from. The same seed gives the same floor, on one game build. |
| Self-loading gun | A gun that loads the next round itself as it fires, such as a pistol with a slide or the M4A1. |
| Self-test | A test of your mod that runs in the game on the desktop, without a headset. **Test in Game** runs one. |
| Signal | A name a TubeKit Trigger sends and a TubeKit On Signal listens for, such as `door open`. |
| Skin | A mod's look for one of the game's own items, on every copy of it. The player picks one on the **Skins** page of the wrist menu's **RETUBED** tab. See [A gun skin](item-gun-skin.md). |
| Slide | The part of a pistol that runs back and forward as it fires. A pump gun's fore-end and carrier have the same role. |
| Sosig | One of the game's enemies. A Sosig profile is one kind, such as a Greydog. |
| Sound name | The game's name for one of its sounds, starting with `event:/`. The game's sound system calls a sound an event. |
| Sound names switch | `LogSoundNames` in TubeKit's settings file, `retubed.tubekit.cfg`. On, the game writes each sound's name into `LogOutput.log` as it plays. |
| `sounds.json` | The file in your mod that says which of the game's sounds to replace, and with which files. TubeKit reads it by itself. |
| Spawn | To make an item appear in the level, such as with the VendO's **Spawn** button. |
| SPAWNR | The VendO's item spawner app, the first button on its screen. It lists items in folders and spawns them. |
| Stage | One level of a custom campaign, with its own rules. |
| Starter | An item TubeKit makes for you to start from, such as **GameObject > TubeKit > Prop**. |
| Suite | One named set of a self-test's checks. A mod made in Unity has the suite `items`. |
| Sun | A level's one Light of type Directional: light from one direction over the whole level. |
| Surface | What a collider is made of for the game, such as steel, which decides how bullets and impacts treat it. |
| Template | The game's own gun, magazine, round, or glove that yours is made from. The game's code runs it with your look and numbers. |
| Template sheet | Where a template's parts and points are, read from your own game by **Make Sheets**. |
| Template's | What a value left off says. The item keeps the template's number for it. |
| Terrain layer | A texture painted on a Unity terrain. The game draws the first one and takes the others for surfaces and Tint From Layers. |
| Texture | A picture a material uses, such as a color map or a normal map. |
| Tools and Toys | A folder of SPAWNR. Your items go there unless you choose another folder. |
| TubeKit | The library these pages are about, with its tools and TubeKit for Unity. |
| TubeKit for Unity | TubeKit's part for the Unity editor: the TubeKit menu, the TubeKit window, and the components. |
| TubeKit Level | The component that makes a scene a level: its name, picture, sky, light, fog, and sound. |
| TubeKit Part | The component that makes a part of your model move as a part of the template, by its role. |
| TubeKit Point | The component that moves a point of the template, such as the muzzle, to an empty child of yours. |
| TubeKit window | TubeKit's window in Unity, where you build, check, and test a mod. See [A tour of the TubeKit window](start-tubekit-window.md). |
| Unity | The program games and their items are made in. TubeKit uses version 6000.3.3f1. |
| Unity Hub | The program that installs Unity's versions and opens your projects. |
| Unlock level | The player level from which the VendOs of the Hub and the Facility sell an item. |
| URP | Unity's Universal Render Pipeline: the way of drawing the game uses. **Set Up Project** sets it in your project. |
| UV layout | Where each part of a texture lands on a model. A glove's is drawn as lines by **Write UV Layout**, to paint over. |
| VendO | The game's vending machine. Its screen starts on VENDOS, a page of app buttons: SPAWNR, HIFIVR, CONFIGUR, WIENRPEDIA, and RECYCLR. |
| VendO Place | The marker of where a level's VendO stands. |
| WAV, OGG | Two kinds of sound file a mod can ship. WAV is plain and large, OGG is smaller. |
| Well | The opening in a gun that a magazine goes into. |
| Wrist menu | The menu on the player's wrist. Its RETUBED tab shows the mods' settings pages. |
| Zip | One file that holds other files, packed. Players install mods as zips on the Mods page. |
| Zone | The box, sphere, or capsule of a TubeKit Trigger that sends when the player enters or leaves it. |
| Zoom ring | The part of a scope a hand twists to change the zoom. |

## Next

- [The index](README.md): every page.
- [What TubeKit is](start-what-is-tubekit.md): where to start.
