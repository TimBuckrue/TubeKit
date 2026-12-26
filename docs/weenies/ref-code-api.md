# The code API by task

Which part of TubeKit's API reference answers which task, for a mod written in C#.

Every call starts from your mod's handle, `mod`, which `TubeMod.Register(this)` gives you in your plugin's `Awake`. Each
part of the API is a property of it, such as `mod.Settings` or `mod.Levels`. The
[API reference](../reference/README.md) has every type and member, with its rules and an example. The
[recipes](../recipes/README.md) have one complete mod file per task.

| I want to | Start with | The reference | A tutorial or recipe |
| --- | --- | --- | --- |
| Register my mod, log, and find my files | `TubeMod.Register`, `mod.Log`, `mod.Paths` | [Core](../reference/core.md#tubemod) | [Your first code mod](code-first-mod.md) |
| Know whether a TubeKit feature works on this game build | `TubeFeatures`, `Feature` | [Core](../reference/core.md#tubefeatures) | [After a game update](fix-after-game-update.md) |
| Add a settings page to the wrist menu | `mod.Settings.AddPage` | [Settings](../reference/settings.md#modsettingsaddpage) | [Settings on the wrist menu](code-wrist-menu.md) |
| Put a settings page in ConfiguR too | `SettingsPageOptions.OnConfiguR` | [Settings](../reference/settings.md#settingspageoptionsonconfigur) | [A page in ConfiguR too](code-settings-page.md) |
| Add a button to the wrist menu | `mod.WristMenu.AddButton` | [Wrist menu](../reference/wristmenu.md#modwristmenu) | [Settings on the wrist menu](code-wrist-menu.md) |
| Put an item in the VendO | `mod.Vendo.Add`, `VendoItemDefinition` | [Vendo](../reference/vendo.md#modvendo) | [A VendO item in code](code-vendo-item.md) |
| Make a VendO folder or a button on its main page | `mod.Vendo.AddFolder`, `mod.Vendo.AddButton` | [Vendo](../reference/vendo.md#modvendo) | [VendO folders](code-vendo-folders.md), [VendO buttons](code-vendo-buttons.md) |
| Sell an item in the Hub and the Facility | `VendoItemDefinition.Hub`, `HubOptions` | [Vendo](../reference/vendo.md#huboptions) | [hub-item.md](../recipes/hub-item.md) |
| Build an item while the game runs | `mod.Items.Build`, `ItemSpec` | [Items](../reference/items.md#itemspec) | [Items built in code](code-runtime-item.md) |
| Load items made in Unity or by the converter | `mod.Items.LoadPackage`, `mod.Vendo.AddPackage` | [Items](../reference/items.md#moditemsloadpackage) | [Code with a Unity mod](code-with-unity.md) |
| Add a sandbox level in code | `mod.Levels.Add`, `LevelDefinition` | [Levels](../reference/levels.md#leveldefinition) | [A sandbox level](code-sandbox-level.md) |
| Add levels made in Unity | `mod.Levels.AddPackage` | [Levels](../reference/levels.md#modlevelsaddpackage) | [Your first level](level-first.md) |
| Add a custom Facility campaign | `mod.Campaigns.LoadFile`, `mod.Campaigns.Add` | [Campaigns](../reference/campaigns.md#modcampaigns) | [Your first campaign](campaign-first.md) |
| Give a campaign stage its own loot or enemies | `CampaignStage.Loot`, `CampaignStage.Enemies` | [Campaigns](../reference/campaigns.md#stageloot) | [A stage's loot](campaign-loot.md) |
| Replace a game sound | `mod.Sounds.Replace`, `mod.Sounds.LoadFile` | [Sounds](../reference/sounds.md#modsounds) | [Replace a game sound](sound-replace.md) |
| Load my own asset bundles and shaders | `mod.Bundles.Load` | [Bundles](../reference/bundles.md#modbundles) | [Asset bundles and shaders](code-bundles.md) |
| Do slow work once, with progress | `mod.Tasks.Start`, `TaskDefinition` | [Tasks](../reference/tasks.md#modtasks) | [Work at first start](code-first-start-task.md) |
| Read converted textures, meshes, and sounds | `mod.Import` | [Import](../reference/import.md#modimport) | [Convert on the player's PC](code-convert-on-player-pc.md) |
| Test my mod on the desktop | `mod.SelfTest.Suite`, `SelfTestRun` | [Testing](../reference/testing.md#selftestrun) | [A self-test in code](test-self-test.md) |
| Fire a gun or show a hand in a test | `run.Arms`, `run.Hands` | [Testing](../reference/testing.md#selftestarms) | [Fire a gun in a test](test-fire-a-gun.md), [Check a hand shape in a test](test-hand-shape.md) |
| Patch the game where TubeKit has no call | `mod.TryPatch`, HarmonyX | [Core](../reference/core.md#tubemodtrypatch) | [When TubeKit has no call for it](code-game-patch.md) |

## Next

- [Your first code mod](code-first-mod.md): where every code page starts.
- [LLM.md](../LLM.md): the rules and pitfalls of TubeKit's API in one file.
