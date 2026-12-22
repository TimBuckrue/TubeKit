# Developing TubeKit

For work on TubeKit itself. To make a mod with TubeKit, start at [TubeKit 4 Weenies](weenies/README.md).

## Building TubeKit

TubeKit builds with the compiler and .NET that come with RETUBED.

```powershell
python tools\build.py --retubed C:\RETUBED
```

This writes `build\TubeKit.dll` and `build\TubeKit.xml`. Add `--release` for the players' build in `build\release`.

To try a build in the game, or to make the players' zip, use TubeKit's tools from the repository, with the game
closed:

```powershell
C:\RETUBED\app\python\python.exe tools\tubekit.py kit-install --retubed C:\RETUBED
C:\RETUBED\app\python\python.exe tools\tubekit.py kit-package
C:\RETUBED\app\python\python.exe tools\tubekit.py test-kit --retubed C:\RETUBED
```

`kit-install` puts TubeKit, its `python` folder, its tools, the project template, TubeKit for Unity, and the guides
with TubeKit 4 Weenies into `BepInEx\plugins\H3VR2-TubeKit`. `kit-package` makes
`dist\H3VR2-TubeKit-<version>.zip`. `test-kit` runs every module's own suite in the game on the desktop and prints one
table. See [tools/README.md](../tools/README.md).

## Tests

```powershell
$env:TUBEKIT_RETUBED = 'C:\RETUBED'
python tests\test_api.py
python tests\docs\test_docs.py
```

`test_api.py` compiles TubeKit and checks its public API against `tests\api\TubeKit.api.txt`. `test_docs.py` compiles
every code example in the docs, checks the links and the writing style, and checks that `docs\reference` matches the
code. After a change to a doc comment, run `python tools\gen_reference.py --xml build\TubeKit.xml`.

TubeKit's version is named in many places. `python tools\set_version.py 1.0.0` sets it in all of them, and
`python tools\set_version.py --check` lists any that disagree. `tests\tools\test_set_version.py` runs the check.
