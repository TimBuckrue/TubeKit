"""The level feature "surface": decals, and later terrain.

It follows src\\Levels\\Features\\Surface\\SurfaceFeature.cs. A decal has no field of its own in levels.json: it is an
ordinary mesh node with a lit transparent material that has a decal draw order (item package format 9), so there is
nothing to read here yet.
"""

NAME = "surface"
ORDER = 500
