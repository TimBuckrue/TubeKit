# The game's API, from your own game files

TubeKit's docs describe TubeKit only. They never list the game's classes or paste its code. When a mod needs something
TubeKit does not wrap, the modder looks it up in their own copy of the game with gameapi, a tool that comes with
TubeKit in `tools\gameapi`.

## What it does

- Reads the game's assemblies in your RETUBED install: `Assembly-CSharp.dll` and the `Footlong*` assemblies.
- Writes an index on your PC: Markdown pages per namespace, lists of MonoBehaviours, ScriptableObjects, enums, and
  singletons, and `api.jsonl` with one line per type and member for tools and LLMs.
- Prints a Harmony patch target for each method.
- Compares two indexes after a game update.

It reads signatures only. It never reads method bodies, never decompiles, and makes no network requests. It runs on the
Python that comes with RETUBED.

## The commands

```powershell
$R = 'C:\RETUBED'
$py = "$R\app\python\python.exe"
$gameapi = "$R\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\gameapi\gameapi.py"

& $py $gameapi --retubed $R                               # build the index
& $py $gameapi find Water                                 # declarations that match
& $py $gameapi find Water --kind method --patch           # methods, with Harmony targets
& $py $gameapi show Acme.Garden.Sprinkler                 # one type in full
& $py $gameapi diff <old index> <new index> --out changes.md
& $py $gameapi assemblies --retubed $R                    # which assemblies are read
```

`Acme.Garden.Sprinkler` and `Water` are made-up names. The index goes to `TubeKit\gameapi\<RETUBED version>_<game
build>` in your user folder, one folder per version.

## Labels for what RETUBED added

RETUBED rebuilt the game for PC, and that put some things into the game's assemblies that the original game does not
have. gameapi labels them in every output:

- **Added:** a type or member the original game does not have. An official PC release will not have it either.
- **RETUBED name:** the game's own local function, lambda, or other method the compiler made, under a name RETUBED's
  converter gave it. The name can change between RETUBED releases. Its patch target finds the method by shape instead,
  as [game-patch.md](recipes/game-patch.md#targets-the-compiler-made) explains.

## For an LLM

The index folder has `llm.md`, which explains every field of `api.jsonl`. Tell the LLM where the index is, to read
`llm.md` first, to use `find` and `show` instead of reading the whole index, and that the index has signatures only.
[find-game-api.md](recipes/find-game-api.md) has the exact words.

## Rules

- The index comes from your game files. Do not publish it, commit it, or share it. Every generated file says so.
- Look in TubeKit's [reference](reference/README.md) first. A game patch is the last resort, and goes through
  `mod.TryPatch` as [game-patch.md](recipes/game-patch.md) shows.
- A method may be inlined by the JIT. A patch on an inlined method does nothing where it was inlined. Test every patch in
  the game.

## The full manual

Every option, the output files, the patch target forms, and what gameapi leaves out are in
[tools/gameapi/README.md](../tools/gameapi/README.md).
