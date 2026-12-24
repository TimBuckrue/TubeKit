"""The one list of what a level's particle system carries: each module and field, with its kind and its rule.

The Python reader (particles.py) reads by it. tools\\gen_particles.py writes the rest from it: the C# reader's table
(src\\Levels\\Features\\Particles\\ParticlesSpec.cs), the game's code that sets each field on a ParticleSystem
(ParticlesApply.Game.cs), TubeKit for Unity's code that reads each field from one (Editor\\Levels\\Features\\
ParticlesExport.cs), and the Unity round trip test of every field (ParticlesRoundTripTests.cs). Change a field here, then
run python tools\\gen_particles.py. tests\\levels\\test_levels.py fails when the written files differ.

Names are Unity's: a module is the ParticleSystem property (main, emission, shape, ...), plus renderer for the
ParticleSystemRenderer, and a field is the module's property. Enum values are the Unity enum's member names. Angles of
rotation fields are in radians, as Unity's API has them.

A field is (module, name, kind, rule):
    ("bool",)
    ("num", lo, hi)              lo or hi None: no limit
    ("int", lo, hi, clamp)       clamp: TubeKit for Unity sets a value outside to the nearest with a warning; else an error
    ("enum", unity_type, allowed, fallback)   fallback: what TubeKit for Unity exports for a value not allowed, with a
                                              warning, or None: such a value is refused (an error)
    ("vec2",) ("vec3",)
    ("curve", lo[, hi])          a MinMaxCurve. lo: its values are at least this, or None. hi: Unity keeps its values and
                                 multiplier at most this (a value of 0 to 1), so they are at most this
    ("gradient",)                a MinMaxGradient
    ("mesh", needs)              a mesh of items.json. needs: (field, value) of the same module that makes it required
    ("material", required)       a particle material of items.json
    ("streams",) ("bursts",) ("subEmitters",)   handled by name
"""

INT_MAX = 2147483647

# the modules, in the order they are read, written, and applied. Optional ones are there only when enabled
MODULES = ["main", "emission", "shape", "velocityOverLifetime", "limitVelocityOverLifetime", "inheritVelocity",
           "lifetimeByEmitterSpeed", "forceOverLifetime", "colorOverLifetime", "colorBySpeed", "sizeOverLifetime",
           "sizeBySpeed", "rotationOverLifetime", "rotationBySpeed", "noise", "collision", "subEmitters",
           "textureSheetAnimation", "trails", "renderer"]
# a system has these always
REQUIRED = ["main", "renderer"]
# the modules the game cannot carry: a system with one is left out with the reason
REFUSED = {
    "lights": "the game does not draw particle lights: each would be a real light",
    "trigger": "a level runs no scripts",
    "externalForces": "force fields are not part of a level",
    "customData": "the game's particle shader does not read custom data",
}
# fields whose x, y, and z curves Unity needs in one mode
SAME_MODE = [("velocityOverLifetime", ["x", "y", "z"]), ("velocityOverLifetime", ["orbitalX", "orbitalY", "orbitalZ"]),
             ("velocityOverLifetime", ["orbitalOffsetX", "orbitalOffsetY", "orbitalOffsetZ"]), ("forceOverLifetime", ["x", "y", "z"])]

# the limits: per system, and per level
MAX_PARTICLES = 1000
MAX_LEVEL_PARTICLES = 10000
MAX_SYSTEMS = 64
MAX_TRAILS = 16
MAX_COLLISION = 16
MAX_SUB_EMITTERS = 32
MAX_KEYS = 64
MAX_GRADIENT_KEYS = 8
MAX_BURSTS = 32
# a warning above this largest live particle area (max particles x start size squared, in square meters)
MAX_AREA = 300.0

SPACE = ("enum", "ParticleSystemSimulationSpace", ["Local", "World"], "Local")
MULTI = ("enum", "ParticleSystemShapeMultiModeValue", ["Random", "Loop", "PingPong", "BurstSpread"], None)
SHAPES = ["Sphere", "Hemisphere", "Cone", "ConeVolume", "Box", "BoxShell", "BoxEdge", "Circle", "SingleSidedEdge", "Donut",
          "Rectangle", "Mesh"]
STREAMS = ["Position", "Normal", "Tangent", "Color", "UV", "UV2", "UV3", "UV4", "AnimBlend", "AnimFrame", "Center", "VertexID",
           "SizeX", "SizeXY", "SizeXYZ", "Rotation", "Rotation3D", "RotationSpeed", "RotationSpeed3D", "Velocity", "Speed",
           "AgePercent", "InvStartLifetime", "StableRandomX", "StableRandomXY", "StableRandomXYZ", "StableRandomXYZW",
           "VaryingRandomX", "VaryingRandomXY", "VaryingRandomXYZ", "VaryingRandomXYZW", "NoiseSumX", "NoiseSumXY",
           "NoiseSumXYZ", "NoiseImpulseX", "NoiseImpulseXY", "NoiseImpulseXYZ", "MeshIndex", "ParticleIndex",
           "ColorPackedAsTwoFloats", "MeshAxisOfRotation", "NextTrailCenter", "PreviousTrailCenter", "PercentageAlongTrail",
           "TrailWidth"]
SUB_TYPES = ["Birth", "Collision", "Death"]
SUB_INHERIT = ["Color", "Size", "Rotation", "Lifetime", "Duration"]
GRADIENT_MODES = ["Blend", "Fixed", "PerceptualBlend"]


def _xyz(prefix, kind, suffix=""):
    return [(prefix + a + suffix, kind) for a in ("X", "Y", "Z")]


FIELDS = {
    "main": [
        ("duration", ("num", 0.05, 100000.0)),
        ("loop", ("bool",)),
        ("prewarm", ("bool",)),
        ("startDelay", ("curve", 0.0)),
        ("startLifetime", ("curve", 0.0)),
        ("startSpeed", ("curve", None)),
        ("startSize3D", ("bool",)),
        ("startSize", ("curve", 0.0)),
        *_xyz("startSize", ("curve", 0.0)),
        ("startRotation3D", ("bool",)),
        ("startRotation", ("curve", None)),
        *_xyz("startRotation", ("curve", None)),
        ("flipRotation", ("num", 0.0, 1.0)),
        ("startColor", ("gradient",)),
        ("gravityModifier", ("curve", None)),
        ("simulationSpace", SPACE),
        ("simulationSpeed", ("num", 0.0, 100.0)),
        ("scalingMode", ("enum", "ParticleSystemScalingMode", ["Hierarchy", "Local", "Shape"], None)),
        ("playOnAwake", ("bool",)),
        ("maxParticles", ("int", 0, MAX_PARTICLES, False)),
        ("emitterVelocityMode", ("enum", "ParticleSystemEmitterVelocityMode", ["Transform", "Rigidbody"], "Transform")),
        ("cullingMode", ("enum", "ParticleSystemCullingMode", ["Automatic", "PauseAndCatchup", "Pause", "AlwaysSimulate"], None)),
        ("ringBufferMode", ("enum", "ParticleSystemRingBufferMode", ["Disabled", "PauseUntilReplaced", "LoopUntilReplaced"], None)),
        ("ringBufferLoopRange", ("vec2",)),
        # on the ParticleSystem itself
        ("useAutoRandomSeed", ("bool",)),
        ("randomSeed", ("int", 0, INT_MAX, True)),
    ],
    "emission": [
        ("rateOverTime", ("curve", 0.0)),
        ("rateOverDistance", ("curve", 0.0)),
        ("bursts", ("bursts",)),
    ],
    "shape": [
        ("shapeType", ("enum", "ParticleSystemShapeType", SHAPES, None)),
        ("angle", ("num", 0.0, 90.0)),
        ("radius", ("num", 0.0, None)),
        ("radiusThickness", ("num", 0.0, 1.0)),
        ("radiusMode", MULTI),
        ("radiusSpread", ("num", 0.0, 1.0)),
        ("radiusSpeed", ("curve", None)),
        ("arc", ("num", 0.0, 360.0)),
        ("arcMode", MULTI),
        ("arcSpread", ("num", 0.0, 1.0)),
        ("arcSpeed", ("curve", None)),
        ("length", ("num", 0.0, None)),
        ("boxThickness", ("vec3",)),
        ("donutRadius", ("num", 0.0, None)),
        ("meshShapeType", ("enum", "ParticleSystemMeshShapeType", ["Vertex", "Edge", "Triangle"], None)),
        ("mesh", ("mesh", ("shapeType", "Mesh"))),
        ("meshSpawnMode", MULTI),
        ("meshSpawnSpread", ("num", 0.0, 1.0)),
        ("meshSpawnSpeed", ("curve", None)),
        ("useMeshColors", ("bool",)),
        ("normalOffset", ("num", None, None)),
        ("position", ("vec3",)),
        ("rotation", ("vec3",)),
        ("scale", ("vec3",)),
        ("alignToDirection", ("bool",)),
        ("randomDirectionAmount", ("num", 0.0, 1.0)),
        ("sphericalDirectionAmount", ("num", 0.0, 1.0)),
        ("randomPositionAmount", ("num", 0.0, None)),
    ],
    "velocityOverLifetime": [
        ("x", ("curve", None)), ("y", ("curve", None)), ("z", ("curve", None)),
        *_xyz("orbital", ("curve", None)),
        *_xyz("orbitalOffset", ("curve", None)),
        ("radial", ("curve", None)),
        ("speedModifier", ("curve", None)),
        ("space", SPACE),
    ],
    "limitVelocityOverLifetime": [
        ("separateAxes", ("bool",)),
        ("limit", ("curve", 0.0)),
        *_xyz("limit", ("curve", 0.0)),
        ("space", SPACE),
        ("dampen", ("num", 0.0, 1.0)),
        ("drag", ("curve", 0.0)),
        ("multiplyDragByParticleSize", ("bool",)),
        ("multiplyDragByParticleVelocity", ("bool",)),
    ],
    "inheritVelocity": [
        ("mode", ("enum", "ParticleSystemInheritVelocityMode", ["Initial", "Current"], None)),
        ("curve", ("curve", None)),
    ],
    "lifetimeByEmitterSpeed": [
        ("curve", ("curve", 0.0)),
        ("range", ("vec2",)),
    ],
    "forceOverLifetime": [
        ("x", ("curve", None)), ("y", ("curve", None)), ("z", ("curve", None)),
        ("space", SPACE),
        ("randomized", ("bool",)),
    ],
    "colorOverLifetime": [
        ("color", ("gradient",)),
    ],
    "colorBySpeed": [
        ("color", ("gradient",)),
        ("range", ("vec2",)),
    ],
    "sizeOverLifetime": [
        ("separateAxes", ("bool",)),
        ("size", ("curve", 0.0)),
        ("x", ("curve", 0.0)), ("y", ("curve", 0.0)), ("z", ("curve", 0.0)),
    ],
    "sizeBySpeed": [
        ("separateAxes", ("bool",)),
        ("size", ("curve", 0.0)),
        ("x", ("curve", 0.0)), ("y", ("curve", 0.0)), ("z", ("curve", 0.0)),
        ("range", ("vec2",)),
    ],
    "rotationOverLifetime": [
        ("separateAxes", ("bool",)),
        ("x", ("curve", None)), ("y", ("curve", None)), ("z", ("curve", None)),
    ],
    "rotationBySpeed": [
        ("separateAxes", ("bool",)),
        ("x", ("curve", None)), ("y", ("curve", None)), ("z", ("curve", None)),
        ("range", ("vec2",)),
    ],
    "noise": [
        ("separateAxes", ("bool",)),
        ("strength", ("curve", None)),
        *_xyz("strength", ("curve", None)),
        ("frequency", ("num", 0.0, None)),
        ("scrollSpeed", ("curve", None)),
        ("damping", ("bool",)),
        ("octaveCount", ("int", 1, 2, True)),
        ("octaveMultiplier", ("num", 0.0, 1.0)),
        ("octaveScale", ("num", 1.0, 4.0)),
        ("quality", ("enum", "ParticleSystemNoiseQuality", ["Low", "Medium"], "Medium")),
        ("remapEnabled", ("bool",)),
        ("remap", ("curve", None)),
        *_xyz("remap", ("curve", None)),
        ("positionAmount", ("curve", None)),
        ("rotationAmount", ("curve", None)),
        ("sizeAmount", ("curve", None)),
    ],
    "collision": [
        ("dampen", ("curve", 0.0, 1.0)),
        ("bounce", ("curve", 0.0)),
        ("lifetimeLoss", ("curve", 0.0, 1.0)),
        ("minKillSpeed", ("num", 0.0, None)),
        ("maxKillSpeed", ("num", 0.0, None)),
        ("radiusScale", ("num", 0.0, None)),
        ("quality", ("enum", "ParticleSystemCollisionQuality", ["Medium", "Low"], "Medium")),
        ("voxelSize", ("num", 0.0, None)),
        ("maxCollisionShapes", ("int", 0, 64, True)),
        ("colliderForce", ("num", 0.0, None)),
        ("multiplyColliderForceByCollisionAngle", ("bool",)),
        ("multiplyColliderForceByParticleSpeed", ("bool",)),
        ("multiplyColliderForceByParticleSize", ("bool",)),
    ],
    "subEmitters": [
        ("list", ("subEmitters",)),
    ],
    "textureSheetAnimation": [
        ("numTilesX", ("int", 1, 1024, True)),
        ("numTilesY", ("int", 1, 1024, True)),
        ("animation", ("enum", "ParticleSystemAnimationType", ["WholeSheet", "SingleRow"], None)),
        ("rowMode", ("enum", "ParticleSystemAnimationRowMode", ["Custom", "Random", "MeshIndex"], None)),
        ("rowIndex", ("int", 0, 1023, True)),
        # fractions of the sheet: Unity keeps both and their multiplier below 1
        ("frameOverTime", ("curve", 0.0, 1.0)),
        ("startFrame", ("curve", 0.0, 1.0)),
        ("cycleCount", ("int", 1, 100000, True)),
        ("timeMode", ("enum", "ParticleSystemAnimationTimeMode", ["Lifetime", "Speed", "FPS"], None)),
        ("fps", ("num", 0.0, None)),
        ("speedRange", ("vec2",)),
    ],
    "trails": [
        ("mode", ("enum", "ParticleSystemTrailMode", ["PerParticle", "Ribbon"], None)),
        ("ratio", ("num", 0.0, 1.0)),
        # a fraction of the particle's lifetime: Unity keeps it and its multiplier at most 1
        ("lifetime", ("curve", 0.0, 1.0)),
        ("minVertexDistance", ("num", 0.0, None)),
        ("textureMode", ("enum", "ParticleSystemTrailTextureMode", ["Stretch", "Tile", "DistributePerSegment", "RepeatPerSegment", "Static"], None)),
        ("textureScale", ("vec2",)),
        ("worldSpace", ("bool",)),
        ("dieWithParticles", ("bool",)),
        ("sizeAffectsWidth", ("bool",)),
        ("sizeAffectsLifetime", ("bool",)),
        ("inheritParticleColor", ("bool",)),
        ("colorOverLifetime", ("gradient",)),
        ("widthOverTrail", ("curve", 0.0)),
        ("colorOverTrail", ("gradient",)),
        ("ribbonCount", ("int", 1, 256, True)),
        ("splitSubEmitterRibbons", ("bool",)),
        ("attachRibbonsToTransform", ("bool",)),
    ],
    "renderer": [
        ("renderMode", ("enum", "ParticleSystemRenderMode", ["Billboard", "Stretch", "HorizontalBillboard", "VerticalBillboard", "Mesh"], None)),
        ("cameraVelocityScale", ("num", None, None)),
        ("velocityScale", ("num", None, None)),
        ("lengthScale", ("num", None, None)),
        ("normalDirection", ("num", 0.0, 1.0)),
        ("sortMode", ("enum", "ParticleSystemSortMode", ["None", "Distance", "OldestInFront", "YoungestInFront", "Depth", "DistanceReverse", "DepthReverse"], None)),
        ("sortingFudge", ("num", None, None)),
        ("minParticleSize", ("num", 0.0, None)),
        ("maxParticleSize", ("num", 0.0, None)),
        ("alignment", ("enum", "ParticleSystemRenderSpace", ["View", "World", "Local", "Facing", "Velocity"], None)),
        ("flip", ("vec3",)),
        ("allowRoll", ("bool",)),
        ("pivot", ("vec3",)),
        ("freeformStretching", ("bool",)),
        ("rotateWithStretchDirection", ("bool",)),
        ("mesh", ("mesh", ("renderMode", "Mesh"))),
        ("material", ("material", True)),
        ("trailMaterial", ("material", False)),
        ("activeVertexStreams", ("streams",)),
    ],
}

# fields set on the ParticleSystem, not on its main module
ON_SYSTEM = {"useAutoRandomSeed", "randomSeed"}


def fields(module):
    return FIELDS[module]


def all_fields():
    """every (module, name, kind) in order"""
    return [(m, n, k) for m in MODULES for n, k in FIELDS[m]]
