"""tubekit_py: TubeKit's converter for content of the first game, H3VR.

It reads Unity 5.6 files as data (the first game's own files on this PC, or a first-game mod's asset bundles that
their author points it at) and writes TubeKit's converted formats: item packages (items.json format 1 with meshes,
textures, and sounds) and caches of converted files that a mod reads at run time.

It runs on RETUBED's own Python (app\\python\\python.exe), or on any Python 3.12 that has UnityPy, Pillow,
texture2ddecoder, etcpak, lz4, and brotli. It needs no numpy and installs nothing.

Parts:
    progress      the progress lines a game task reads, the parent-process watch, the lock, the exit codes
    steam         Steam's folders, libraries, and app manifests
    h3vr          finding the first game and opening its files
    safety        reading a mod's files as data only
    unity.*       the Unity 5.6 reader: files, prefab hierarchies, meshes, textures, sounds, raw script fields
    materials     the first game's materials to TubeKit's material record (the shared rule set)
    tables        first-game numbers to the game's text IDs: mounts, surfaces, categories
    cache         atomic writes, the mesh and texture stores, the manifest, the generic verify
    origin        which outputs may be shipped, and the marker file the packager checks
    items         the item package writer and its check
    itempkg       the Items module's reference validator (owned by the Items module), run on every package written
    recipe        the conversion recipe format
    modscan       a first-game mod's layout, bundles, and items, with a porting tier for each item
    scripts       a mod's own and script libraries' components, described from their fields for the hand-work list
    convert       running a recipe
    inspect_files what a mod or Unity files hold
    cli           the command line: python -m tubekit_py inspect | find-h3vr | convert | verify
"""
VERSION = "1.0.0"
PRODUCER = "tubekit_py " + VERSION
