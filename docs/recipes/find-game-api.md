# Find a game class or method with gameapi

TubeKit's docs name only what TubeKit wraps. For anything else, look in your own game files. gameapi lists the game's
classes, fields, properties, events, and methods, signatures only, and prints a Harmony patch target for each method.
It runs on RETUBED's Python, makes no network requests, and never reads method bodies.

The names below (`Acme.Garden.Sprinkler`, `Water`) are made up. Use the words of your own task.

## 1. Build the index

Once per RETUBED and game build. It takes a few seconds.

```powershell
$R = 'C:\RETUBED'
$py = "$R\app\python\python.exe"
$gameapi = "$R\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\gameapi\gameapi.py"
& $py $gameapi --retubed $R
```

The index goes to `TubeKit\gameapi\<RETUBED version>_<game build>` in your user folder.

## 2. Search by a word of the task

```powershell
& $py $gameapi find Sprinkler
& $py $gameapi find Water --kind method
& $py $gameapi find Sprinkler --decl --kind method
```

`find` prints each match as a C# declaration. `--decl` searches whole declarations, such as every method that takes a
given type. `--regex` takes a regular expression.

## 3. Read the whole class

```powershell
& $py $gameapi show Acme.Garden.Sprinkler
```

Comments mark what matters for a patch: `serialized`, `Unity message`, `async` and `iterator` (the real body is in
`MoveNext`), private and internal members.

## 4. Get the patch target

```powershell
& $py $gameapi find Water --kind method --patch
```

```text
Acme.Garden.Sprinkler  (Acme.Garden)
    public void Water(int seconds, ref float used);
        patch: [HarmonyPatch(typeof(Acme.Garden.Sprinkler), "Water", new Type[] { typeof(int), typeof(float) }, new ArgumentType[] { ArgumentType.Normal, ArgumentType.Ref })]
```

Use the type name, method name, and parameter types in a patch applied through `mod.TryPatch`, as
[game-patch.md](game-patch.md) shows.

Other forms of the target:

- `TargetMethod: <expression>` when the target cannot be an attribute, such as a method of a type that is not public.
- `... | MoveNext: ...` for an iterator or async method: a second target for its real body.
- For a local function or lambda under a name RETUBED's converter made, labeled as a RETUBED name, a target that finds
  it by shape (`m.Name.Contains(...)` with the parameter types). Such names change between builds. See
  [Targets the compiler made](game-patch.md#targets-the-compiler-made).

Methods the compiler made are hidden unless you build the index with `--generated`.

## Things RETUBED added

gameapi labels what the original game does not have: RETUBED's own additions, and members under names RETUBED's
converter made. A mod that patches only unlabeled members is more likely to work on an official PC release.

## 5. Point your LLM at it

Give your LLM this, with your own folders:

> The game's API is indexed in `C:\Users\<you>\TubeKit\gameapi\<version>`. Read `llm.md` in that folder first. To look
> something up, run `C:\RETUBED\app\python\python.exe <gameapi.py> find <text>` or `... show <Namespace.Type>`, or
> search `api.jsonl` there. Add `--patch` for Harmony targets. The index has signatures only, so do not guess what a
> method does. Test every patch in the game.

## After a game update

```powershell
& $py $gameapi --retubed $R
& $py $gameapi diff <old index folder> <new index folder> --out changes.md
```

Check each member your mod patches in `changes.md`.

## Rules

- The index is made from your own game files. Never publish it, commit it, or share it.
- It shows what exists, not what it does. Try every patch in the game.
- Before you patch, check the [reference](../reference/README.md). When TubeKit has a call for the task, use it.

The full manual is [GAMEAPI.md](../GAMEAPI.md).
