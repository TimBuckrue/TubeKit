# Replace the game's sounds

A gun of the mod's own gets a shot of its own, three files picked at random, while every other gun keeps the game's.
Impacts on metal get a clank of the mod's, and a button sound goes silent in one level. Half of it is a `sounds.json`
that TubeKit reads by itself, half is code, to show both. The reference is [SOUNDS.md](../SOUNDS.md).

The names below, `event:/Example/...`, are made up. Find the real ones with the sound names switch (`[Sounds]
LogSoundNames = true` in `BepInEx\config\retubed.tubekit.cfg`) or `tubekit.py content --sounds`. See
[Find a sound's name](../SOUNDS.md#find-a-sounds-name).

## The files

```text
MyMod\
  tubekit.json            "items": "items"
  src\MyMod.cs
  items\
    items.json            the mod's pistol, MyPistol, on a game template (gun-from-template.md)
    sounds.json           read by TubeKit when the mod registers
    sounds\shot1.wav
    sounds\shot2.wav
    sounds\shot3.wav
    sounds\clank.wav
```

`items\sounds.json`:

```json
{
  "format": "tubekit.sounds",
  "version": 1,
  "replace": [
    {
      "sound": "event:/Example/Pistol/Shot",
      "files": ["sounds/shot1.wav", "sounds/shot2.wav", "sounds/shot3.wav"],
      "items": ["own:MyPistol"],
      "volume": [0.9, 1.0],
      "pitch": [0.97, 1.03]
    }
  ]
}
```

## The code

`src\MyMod.cs`:

```csharp
// compile: file
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.mymod", "My Mod", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.5.0")]
public class MyMod : BaseUnityPlugin
{
    void Awake()
    {
        // TubeKit reads items\sounds.json here, by itself
        var mod = TubeMod.Register(this);
        var package = mod.Items.LoadPackage("items");
        mod.Vendo.AddPackage(package);

        // impacts on metal clank. An impact is played at a point, on no item, so it is scoped by its surface
        var clank = new SoundReplacementDefinition { Sound = "event:/Example/Impacts/Light" };
        clank.Files.Add("items/sounds/clank.wav");
        clank.Surfaces.Add("Metal");
        mod.Sounds.Replace(clank);

        // silent in one level
        var click = new SoundReplacementDefinition { Sound = "event:/Example/UI/Click", Mode = SoundReplaceMode.Mute };
        click.Levels.Add("Sandbox_IndoorRange");
        var muted = mod.Sounds.Replace(click);

        // each replacement says whether it works once the game's sound system is up
        muted.Status.Changed += f => mod.Log.Info("the click: " + f);
    }
}
```

## What you see in the game

- The mod's pistol fires with one of the three shots, a little different each time. The game's G17 next to it fires
  with the game's shot.
- Things that hit metal clank. Other surfaces sound as before.
- The click is silent in the Indoor Range, and the game's own everywhere else.
- `LogOutput.log` has `items/sounds.json: 1 of 1 sound replacements registered.` under the mod's name.

## Notes

- Check the file before you build: `tubekit.py sounds items\sounds.json` gives every message TubeKit would give.
- A name the game does not have is one warning in the mod's log, once the game's sound system has been up for 20
  seconds, and the game's sound plays.
- `own:MyPistol` fits the mod's pistol by its content ID, the one its package gives it.
- `mod.Sounds.Replace` takes full paths too, and `Clips` takes sounds made in code.
- `SoundReplacement.Enabled = false` gives the game's sound back until it is set again. `Remove()` takes it out for good.
- A replacement is louder or softer with the game's sound effects setting, and paused with the game. It has none of
  the room's echo and a simpler sense of direction than the game's own sounds. See
  [How a replacement plays](../SOUNDS.md#how-a-replacement-plays).
- Music and ambience cannot be replaced. See [What cannot be replaced](../SOUNDS.md#what-cannot-be-replaced).
