<!-- kind: tutorial -->
# Your first mod, start to finish

A crate made in Unity, built, installed, and spawned from the VendO in the game.

![The crate on the VendO's tray in the Indoor Range, as it appears after Spawn](img/start-first-mod-crate-spawned.jpg)

## What you will make

A wooden crate you can pick up and throw, added to your mod **Rail Kit**. You make it in Unity, build the mod, install
it into RETUBED, and take the crate from the VendO, the game's machine that hands out items. Every item you make later
goes the same way.

## What you need

- [Make a Unity project for your mod](start-unity-project.md), done once. The project is open in Unity, and the
  TubeKit window shows **Rail Kit**.
- For steps 13 to 21: your headset and its VR app running, as for playing. Without a headset, see
  [Check it worked](#check-it-worked) for a test on the desktop.

## Steps

### Make the crate

1. Look at the TubeKit window's profile row, at its top.

   It shows **Rail Kit**. New items go into the mod shown there. When the TubeKit window is closed, choose
   **TubeKit > TubeKit Window** in Unity's menu to open it.

2. Click an empty part of the Hierarchy, below its last line.

   Nothing is selected, and the Inspector is empty. TubeKit makes the next item around what is selected, so this
   step makes it of Unity's shapes instead.

3. Choose **GameObject > TubeKit > Prop** in Unity's menu.

   A brown box appears in the Scene view. The Hierarchy has a new line, **Prop**, in blue. In the Project window, the
   folder `Assets > Rail Kit > Items` opens with a new prefab, **Prop**, selected, and the Inspector shows it. The
   TubeKit window lists a new row under **Items**: `Prop   Prop`. A prop is an item to pick up, carry, and throw.

   The blue **Prop** in the Hierarchy is a copy of the prefab placed in the scene, for you to look at. TubeKit builds
   your mod from the prefab in the Project window, never from the copy.

4. In the Project window, right-click the **Prop** prefab, choose **Rename**, type `Crate`, and press Enter.

   The prefab is named **Crate**. The name of the file is for you. The game uses the ID of step 6.

5. Click the **Crate** prefab in the Project window.

   The Inspector shows **Crate** and its components. A component is a part of an object with settings of its own.
   The one you work with is **TubeKit Item**, with its groups **Identity**, **Physics**, **Grab**, **Sounds**,
   **VendO**, and **Hub and Facility**.

   Change the prefab here, with the prefab selected in the Project window. A change made with the blue copy in the
   Hierarchy selected stays on the copy. The TubeKit window then says "The scene copy of Crate has changes its prefab
   does not have." Press **Apply to Prefab** on that line to put the change into your mod.

   ![The TubeKit Item inspector of the crate, with the ID field marked 1, the Display Name field marked 2, and the VendO group marked 3](img/start-first-mod-crate-inspector.png)

6. In the **Identity** group, click the **ID** field (1 in the picture), select its text, type `Crate`, and press
   Enter.

   The line under **Content ID** says `extref://yourname.railkit/Item/Crate`. The ID is the name the game, its saves,
   and other mods know the item by: letters, digits, and underscores. Keep it the same in every version of your mod
   you release.

7. Set **Display Name** (2 in the picture) to `Crate` the same way.

   The display name is what the game shows. The row in the TubeKit window's **Items** says `Crate   Crate`, with a
   green check mark before it.

8. Scroll the Inspector down to the **VendO** group (3 in the picture).

   The line under **Folders** says "Listed in Tools and Toys in sandbox levels." The VendO of a sandbox level will
   list the crate in its folder **Tools and Toys**. Leave the group as it is.

### Build and install the mod

9. Close the game, if it runs. RETUBED's own window may stay open.

   Installing changes files the game uses, so TubeKit refuses while the game runs.

   ![The TubeKit window's build row: the arrow beside the big button marked 1, the big button marked 2, and the Output marked 3](img/start-first-mod-build-install.png)

10. In the TubeKit window, press the small arrow beside the big button (1 in the picture), and choose
    **Build and Install**.

    The big button (2 in the picture) says **Build and Install**. It keeps this choice until you choose another.

11. Press **Build and Install**.

    The Output (3 in the picture) fills with lines. While the build runs, a line under the buttons says how long it
    has run, such as `Build and Install, 6 s`.

12. Wait until the line under the buttons says `Last build`, the date and time, the seconds it took, and
    `installed.`

    The Output ends like this, with your own folders in it:

    ```text
    Wrote the TubeKit project in C:\RailKit\TubeKitBuild\RailKit
    > tubekit.py build --install
    RailKit: built the developer build C:\RailKit\TubeKitBuild\RailKit\build\RailKit.dll (0 errors, 0 warnings, against TubeKit at C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\TubeKit.dll)
    RailKit: installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\RailKit. Start the game from RETUBED to try it.
    Done.
    ```

    Your mod is built into `RailKit.dll` and installed in RETUBED's plugins folder, with the crate and the three
    sample items. RETUBED's Mods page lists it as **Rail Kit**.

### Take the crate in the game

13. In RETUBED, press **Play**, put on your headset, and wait for the Hub.

    The game starts with your mod.

14. In the Hub, open the sandbox panel and pick **Indoor Range**.

    The Indoor Range loads. It is a sandbox level, a level for trying items out, and its VendO lists mod items. The
    Hub's own VendO does not.

15. Go to the VendO, the vending machine with a screen, and look at its screen.

    The screen says **VENDOS** at the top and shows five app buttons, each drawn as its name: **SPAWNR**,
    **HIFIVR**, **CONFIGUR**, **WIENRPEDIA**, and **RECYCLR**.

    ![The VendO's first page, VENDOS, with its five app buttons and SPAWNR marked 1](img/start-first-mod-vendo-first-page.jpg)

16. Press **SPAWNR** (1 in the picture).

    SPAWNR, the VendO's item spawner, opens on its folders: tiles named **Attachments**, **Explosives**,
    **Firearms**, **Melee Weapons**, **Props**, **Round Containers**, **Rounds**, **Sosig**, **Tools and Toys**, and
    **Wearables**. The game's items follow under them.

    ![SPAWNR open on its folder tiles, with the Tools and Toys tile marked 1](img/start-first-mod-spawnr-folders.jpg)

17. Press **Tools and Toys** (1 in the picture).

    The folder opens. Its own folders come first, then its items, each a tile with its picture and its name. The
    game's items come before a mod's.

18. Scroll the list down to its end.

    The last tiles are your mod's: **Box**, one of the sample items, and **Crate**, with a picture of your crate that
    TubeKit drew in the game.

    ![The end of the folder Tools and Toys, with the Crate's tile marked 1](img/start-first-mod-crate-tile.jpg)

19. Press the **Crate** tile (1 in the picture).

    The crate's page opens, with its picture and its name, and the path `Tools and Toys/Crate` under the picture.

    ![The crate's page in SPAWNR, with the page marked 1 and the Spawn button marked 2](img/start-first-mod-crate-in-vendo.jpg)

20. Press **Spawn** (2 in the picture), at the right end of the green bar under the crate's picture.

    The crate appears on the VendO's tray, below its screen, as in the picture at the top of this page.

21. Pick it up, carry it, and throw it.

    It falls, rolls, and comes to rest like the game's own items.

## Check it worked

- The crate appears on the VendO's tray when you press **Spawn**.
- `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` has your mod's line, with four items: the crate and the three
  samples.

  ```text
  [Info   :  Rail Kit] Rail Kit 1.0.0: 4 of 4 items in the VendO in sandbox levels.
  ```

**No headset?** Close the game and press **Test in Game** in the TubeKit window. The game starts in a window on the
desktop, without sound, loads the Indoor Range, spawns every item from the VendO, and checks it. It changes nothing in
your own game. When it ends, the line under the buttons says how many checks passed and failed, the Output lists them,
and pictures of your items as the game draws them show under the line. Click the crate's picture to open it.
[Testing in the game](../UNITY.md#testing-in-the-game) in TubeKit for Unity's manual lists every check.

## If it did not work

| You see | Do this |
| --- | --- |
| The Output says `The game from C:\RETUBED is running (process N). Close it, then install again.` | Close the game, then press **Build and Install** again. |
| The Output says `Build and Install stopped: 1 error. Fix them and try again.` | The **Problems** list in the TubeKit window says what is wrong. Click the line to select what it is about, or press the button on the line that fixes it. Then press **Build and Install** again. |
| The VendO in the Hub has no crate | The Hub's VendO lists no mod items. Go to the Indoor Range, as step 14 says. |
| The VendO lists **Prop**, not **Crate** | Steps 6 and 7 were made with the blue copy in the Hierarchy selected. Press **Apply to Prefab** on the TubeKit window's line about the scene copy, and build again. |

## Next

- [A tour of the TubeKit window](start-tubekit-window.md): every button and line of the window you build from.
- [Where everything goes](start-where-files-go.md): the build folder, the installed mod, and the logs.
- [An item prefab](../UNITY.md#an-item-prefab) in TubeKit for Unity's manual: what each part of an item becomes in
  the game.
