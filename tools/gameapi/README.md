# gameapi

gameapi lists the game's classes, fields, properties, events, and methods from the game files in your own
RETUBED install. It writes a searchable index on your PC. You and your LLM can look up what to patch without
the game's source.

It reads signatures only. It never reads method bodies and never decompiles code. It makes no network
requests.

## What you need

- A RETUBED install where the game has been built once. That is the game folder
  `C:\RETUBED\recompdata\game`.
- Nothing else. gameapi runs on the Python that comes with RETUBED.

In the commands below, `python` means the Python that comes with RETUBED:

```powershell
C:\RETUBED\app\python\python.exe
```

Run the commands from this folder.

## Build the index

```powershell
python gameapi.py --retubed C:\RETUBED
```

It takes a few seconds. The index goes to `TubeKit\gameapi\<RETUBED version>_<game build>` in your user folder.
Each version gets its own folder, so the old index is still there after an update. To choose the folder, add
`--out <folder>`. gameapi refuses to write inside the game folder.

By default it reads the game's own assemblies: `Assembly-CSharp.dll` and the assemblies whose names start with
`Footlong`. It leaves out Unity, .NET, third-party libraries, and RETUBED's own `PortTest` assemblies.

| Option | What it does |
|---|---|
| `--out <folder>` | Writes the index to this folder. |
| `--add <name>` | Also reads this assembly, such as `--add Sirenix.Serialization`. |
| `--remove <name>` | Leaves this assembly out. |
| `--all` | Reads every assembly, including Unity and .NET. The index is about 14 times larger. |
| `--generated` | Keeps compiler-generated types and members, such as closures and state machines. |
| `--root <prefix>` | Treats assemblies whose names start with this prefix as the game's own. |

To see every assembly and which ones are read by default:

```powershell
python gameapi.py assemblies --retubed C:\RETUBED
```

## What you get

| File | For |
|---|---|
| `index.md` | The start page: versions, assemblies, namespaces, and lists. |
| `ns\<Namespace>.md` | Every type in one namespace, as C# declarations. Large namespaces are split into parts. |
| `lists\` | MonoBehaviours, ScriptableObjects, enums, static singletons, and patching notes. |
| `api.jsonl` | One line per type and member, for tools and LLMs. |
| `llm.md` | How to read `api.jsonl`, every field and flag explained. |
| `manifest.json` | Versions, assemblies with their hashes, counts, and timing. |

Each type looks like this in the Markdown. This is a made-up type, not one from the game.

````markdown
## Sprinkler

`class` in `Acme.Garden`, Acme.Garden.dll
Unity: MonoBehaviour (MonoBehaviour > Behaviour > Component > UnityEngine.Object)
Unity messages: Awake, Update
Used by: [Garden](Acme.Garden.md#acme-garden-garden)

```csharp
public class Sprinkler : MonoBehaviour, IWaterSource
{
    // Fields
    public float flowRate;  // serialized
    private int zone;  // serialized, SerializeField
    private bool running;

    // Properties
    public static Sprinkler Instance { get; private set; }  // auto-property, singleton

    // Methods
    private void Awake();  // Unity message
    private void Update();  // Unity message
    public void Water(int seconds, ref float used);
    private IEnumerator Cycle();  // iterator, body in Acme.Garden.Sprinkler+<Cycle>d__7.MoveNext
}
```
````

Private and internal members are included and marked, because Harmony can patch them.
The comments mark what matters when you patch:

- `serialized`: Unity saves this field with the object.
- `Unity message`: Unity calls this method by name, such as `Awake` or `Update`.
- `async` and `iterator`: the method only starts a state machine. The real body is in `MoveNext` of the type named.
- `explicit interface implementation`, `extern`, and `generic method`: each one changes how you patch it.

## Search it

`find` lists matching declarations. `show` prints one type in full. Both use the last index you built. Add
`--index <folder>` to use another one.

```powershell
python gameapi.py find Water
python gameapi.py find Water --kind method --patch
python gameapi.py find Sprinkler --decl --kind method
python gameapi.py show Acme.Garden.Sprinkler
python gameapi.py show Sprinkler --patch
```

| Option | What it does |
|---|---|
| `--kind` | Only `type`, `field`, `property`, `event`, `ctor`, `method`, or `value`. |
| `--type <name>` | Only members of matching types. |
| `--decl` | Searches whole declarations, such as every method that takes a given type. |
| `--regex` | The text is a regular expression. |
| `--patch` | Prints a Harmony patch target for each method. |
| `--json` | Prints the raw `api.jsonl` lines. |
| `--limit <n>` | Prints at most n matches. The default is 60. |

`find Water --kind method --patch` prints:

```text
Acme.Garden.Sprinkler  (Acme.Garden)
    public void Water(int seconds, ref float used);
        patch: [HarmonyPatch(typeof(Acme.Garden.Sprinkler), "Water", new Type[] { typeof(int), typeof(float) }, new ArgumentType[] { ArgumentType.Normal, ArgumentType.Ref })]
```

You can also search `api.jsonl` with any text tool. Each line has the declaring type, the member name, and
the declaration:

```json
{"k": "method", "asm": "Acme.Garden", "type": "Acme.Garden.Sprinkler", "name": "Water", "id": "M:Acme.Garden.Sprinkler.Water(System.Int32,System.Single@)", "decl": "public void Water(int seconds, ref float used);", "access": "public", "patch": "[HarmonyPatch(...)]"}
```

## Patch targets

Each method, constructor, property accessor, and event accessor has a patch target for HarmonyX, the Harmony
that comes with BepInEx. It has one of these forms:

- `[HarmonyPatch(...)]`: put it on your patch class as written.
- `TargetMethod: <expression>`: the target cannot be an attribute, usually because a type is not public. Use it as
  `static MethodBase TargetMethod() => <expression>;` in your patch class. Some use `System.Linq`.
- `... | MoveNext: ...`: async and iterator methods have a second target for their real body. It finds the
  state machine through the method itself, so it does not depend on the state machine's name.
- `cannot patch: ...`: the method has no body to patch, such as an abstract or extern method.

Generic methods and members of generic types have a target with a comment where you fill in the type
arguments. Harmony patches one closed instance at a time.

## Point an LLM at it

Give your LLM this, with your own folders:

> The game's API is indexed in `C:\Users\<you>\TubeKit\gameapi\<version>`. Read `llm.md` in that folder first.
> To look something up, run `C:\RETUBED\app\python\python.exe <gameapi folder>\gameapi.py find <text>` or
> `... gameapi.py show <Namespace.Type>`, or search `api.jsonl` there. Add `--patch` for Harmony targets.
> The index has signatures only, so do not guess what a method does. Test every patch in the game.

`find` and `show` print only what matches, so the LLM does not have to read the whole index.

## RETUBED's own

RETUBED rebuilt the game for PC, and that put some things into the game's assemblies that the original game
does not have. gameapi labels them, so your mod does not depend on something an official PC release will
not have.

- **Added**: a type or member that is not in the original game. Some are RETUBED's own additions. Others
  come from rebuilding the game, such as event fields under new names or code Unity generated during the
  build.
- **RETUBED name**: the game's own compiler-generated code under a name RETUBED's converter made. That
  covers local functions, lambdas, closure classes and structs, and state machines. For example,
  `CG_Spin_g__Helper_5_0` is the compiler's `<Spin>g__Helper|5_0`, and `CG__c__DisplayClass5_0` is the
  compiler's `<>c__DisplayClass5_0`. The converter turns each `<` into `CG_` and each `>` and `|` into `_`, and
  drops a final `_`. The code is the game's, but the name can change between RETUBED releases, and an
  official PC release keeps the compiler's name.

Patch targets never name a compiler-generated method or type, in either spelling. They match it by shape
instead, so the same target works with RETUBED's names and with the compiler's names:

- A method by the parts both names share, such as `Spin` and `g__Helper`, and by its parameters.
- A parameter whose type is compiler-generated, such as a closure struct passed by reference, by those
  parts of its type name, by reference or not, and by the type it is nested in.
- A declaring type that is compiler-generated by `AccessTools.FirstInner` with the same kind of test.

Ordinal numbers, such as the `5_0` in `g__Helper|5_0`, are left out, because another build may number them
differently. They are kept only when two members of one type would otherwise match. A few compiler-generated
types in RETUBED's build have a twin of the same shape that only the rebuild made, and nothing but the exact
name tells them apart. Their targets use the exact name and carry the flag `unstable-target`. They show only
with `--generated`.

To know what the original game has, gameapi reads the names in the original game's own metadata. That is
`global-metadata.dat` inside the APK that RETUBED keeps in `recompdata\game\source`. It reads names only.
When that file is missing or unreadable, gameapi labels by RETUBED's naming rules instead: a `PortCompat`
namespace, a type named `__Rewind`, `PortRaw_`, or `PortBits_`, a `PortTest` assembly, and members named
`Port...`, `port...`, or `Recomp...`. The build output and `index.md` say which one was used. Use
`--original <APK or metadata file>` to point at another copy, or `--no-original` to use the naming rules only.

Every output shows the label: a comment in the Markdown and in `find` and `show`, a `retubed` field in
`api.jsonl`, the list `lists\retubed.md`, and `// RETUBED` on the lines of a diff.

The labels cannot show everything. gameapi compares names, so it cannot see a new overload of a method the
game already has, a signature or access level RETUBED changed, or a method body RETUBED repaired. A patch on a
repaired method runs on RETUBED's version of it.

## After a game update

Build a new index, then compare it with the old one:

```powershell
python gameapi.py --retubed C:\RETUBED
python gameapi.py diff <old index folder> <new index folder> --out changes.md
```

The report lists added and removed types, added and removed members, changed signatures, and changes to access,
modifiers, and attributes. Check each member your mod patches.

## What it leaves out

- Method bodies. gameapi cannot tell what a method does, who calls it, or which fields it reads.
  There is no `callers` command, because that needs the bodies.
- Inlining. The JIT may inline small methods. A patch on an inlined method does nothing where it was inlined.
- Field types for Unity serialization. A field marked `serialized` meets Unity's rules on access and
  attributes. gameapi does not check whether Unity can serialize the field's type.
- Compiler-generated types and members, unless you add `--generated`. Closure classes, backing fields, and state
  machines are folded into the members they belong to.

## Do not publish

The index is made from your own game files, for your own use. Every generated file says so at the top. Do not
publish it, commit it, or share it. This repository contains no generated output.

## For maintainers

gameapi reads .NET metadata with its own reader in pure Python (`gameapi_core\metadata.py`). It follows the
ECMA-335 standard: PE headers, metadata streams, every metadata table, signatures, constants, and custom
attribute values. This choice needs nothing but Python, so it works on every install, including installs that
never turned mods on. It has no compile step and no runtime version to match. It reads every assembly of a game
install, signatures included, in about 1.3 seconds. Its output was checked line for line against
System.Reflection.Metadata on every one of them.

| File | What it does |
|---|---|
| `gameapi.py` | The command line. |
| `gameapi_core\metadata.py` | Reads PE files, metadata tables, and signatures. |
| `gameapi_core\model.py` | Turns metadata into C# declarations, flags, and patch targets. |
| `gameapi_core\output.py` | Writes the Markdown, `api.jsonl`, and the lists. |
| `gameapi_core\query.py` | `find`, `show`, and `diff`. |
| `gameapi_core\build.py` | Finds the install's files, picks assemblies, and writes `manifest.json`. |

Run the tests with RETUBED's Python:

```powershell
C:\RETUBED\app\python\python.exe -m unittest discover -s tests -v
```

The tests compile made-up assemblies in `tests\fixtures` with the install's Roslyn compiler. They check each
member kind and the awkward cases: generics, nested types, `ref`, `out`, and `in` parameters, default values,
explicit interface implementations, operators, async and iterator methods, events, indexers, private members,
and flags enums. They compile every generated patch target against the install's `0Harmony.dll`, when mods were
turned on. Then they resolve each target to the member it was made for. The tests also build an index of the
install's own game, when it is present. Set `GAMEAPI_RETUBED` to test against another install.
