# An item in the Hub and the Facility

A magazine of the mod's own sold in the Hub's VendO from player level 6, and on a chip in the VendOs of the Facility's
first two stages. The magazine is made from the game's 17-round pistol magazine in an item package, as in
[gun-from-template.md](gun-from-template.md). Its price can be in the package's `hub` part (format 5, see
[ITEM_PACKAGE.md](../ITEM_PACKAGE.md#the-hub-and-the-facility)) or set in code before the package is listed, as here.

## The package

`items\items.json`, beside the DLL:

```json
{
  "format": "tubekit.items",
  "version": 5,
  "materials": [{ "id": "Gray", "color": [0.3, 0.3, 0.32] }],
  "items": [
    {
      "id": "Hot9Mag",
      "kind": "magazine",
      "name": "Hot 9 Magazine",
      "nodes": [{ "name": "Body", "primitive": "cube", "materials": ["Gray"], "scale": [0.024, 0.124, 0.034] }],
      "magazine": { "template": "GPistol_9mm_17rd_Magazine" },
      "vendo": { "folders": ["item:GPistol_9mm_17rd_Magazine"] },
      "hub": { "price": { "meat": 60, "mustard": 15, "metal": 70 }, "unlockLevel": 6 }
    }
  ]
}
```

## The code

`src\HotNine.cs`:

```csharp
// compile: file
using BepInEx;
using TubeKit;

[BepInPlugin("yourname.hotnine", "Hot Nine", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class HotNine : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);
        ItemPackage pack = mod.Items.LoadPackage("items");

        // The package's hub part, changed in code before the package is listed: a chip in the first two stages too.
        PackageItem mag = pack.Item("Hot9Mag");
        if (mag != null && mag.Vendo != null)
            mag.Vendo.Hub = new HubOptions
            {
                Price = new ResourcePrice { Meat = 60, Mustard = 15, Metal = 70 },
                UnlockLevel = 6,
                Chip = new ChipOptions
                {
                    Levels = { FacilityLevels.UpperReach, FacilityLevels.InfectedReach, FacilityLevels.Offices },
                    Chance = 0.3f,
                },
            };

        mod.Vendo.AddPackage(pack);
    }
}
```

## What you see

In a sandbox level, the magazine is in the VendO beside the game's pistol magazine, free, as every item is there. In
the Hub, from level 6, the VendO lists it at 60 Meat, 15 Mustard, and 70 Metal, and the level-up panel of level 6 shows
it. In a Facility run of Upper Reach, Infected Reach, or Offices, three of ten VendOs carry it on a chip, and it can be
bought there with the run's wallet. A chip taken back to the Hub uploads it with the ChipR, and from then on the Hub's
VendO sells it at any level. The RecyclR pays back the game's share of the price: 8, 2, 9 at the start.

## Notes

- **Saves come first.** The Hub and the Facility sell mod items only while the player's TubeKit keeps them in saves:
  **Mod Items in Hub and Facility** on the **TubeKit** page of the wrist menu's **RETUBED** tab, or `[Saves] ModItemsInVault = true`
  in `BepInEx\config\retubed.tubekit.cfg`, from the next start of the game. With it off the item stays sandbox only,
  costs its template's price, and one line in the mod's log says why.
- **What can be sold.** Every kind: rounds, magazines, and guns made from a game item, and props and attachments. A
  prop or an attachment has no template, so its `Hub` needs a `Price` with at least one resource, and each one left
  null is 0. Without one its `Hub` is ignored with one log line: `Hub.Price: is required for a prop or an attachment,
  with at least one of Meat, Mustard, and Metal.`
- **Kept with the player.** A bought prop or attachment is kept in the hands, pockets, quick belt, InVentO, vault, and
  on a gun's rail, across a level change, a Facility run, and a restart, in TubeKit's own files, as the magazine is.
  The RecyclR pays the game's share of its price, on a gun too. One the mod builds in its own code is not kept.
- **The price.** Each resource left null is the template's. 0, 0, 0 is free. Above 500 of a resource needs a capacity
  upgrade before a new player can pay it, and above 5000 is more than a Facility VendO holds. The game's guns cost
  between 60, 0, 150 and 510, 0, 2610, with Metal four to five times the Meat. Magazines are about 50, 0, 50.
- **The unlock level.** 1 is from the start. The game's own rewards start at level 2.
- **The chip.** A roll of TubeKit's own per item and VendO, seeded from the run: the same seed gives the same chips,
  and the game's own chips and odds are the same with and without the mod. `FacilityLevels.All` names every campaign
  level with a VendO. The Bridge has none.
- **Uploads.** A mod item uploaded with the ChipR is kept in TubeKit's own record, never in the game's save, and stays
  there while the mod is missing, so it comes back with the mod.
- **In Unity.** TubeKit Item's Hub and Facility group writes the same part. See [UNITY.md](../UNITY.md#the-hub-and-the-facility).
