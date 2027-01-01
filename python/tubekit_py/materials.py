"""The first game's materials (Alloy, Unity's Standard and legacy shaders, NatureManufacture's trees, and common mod
shaders) mapped onto the game's "Shader Graphs/Footlong Standard". One rule set with two outputs:

    classify(...)       the scenery record the original mod's level cache has always held (templates PBR, PBR_N, PBR_EMIT,
                        PBR_N_EMIT, CUT_PBR_N, CUT_ROUGH, an ORM multiplier, cull, cutoff), unchanged
    item_material(...)  the material record of an item package (items.json format 1),
                        the same record ModItems.GameMaterial(MaterialDescription) turns into a material in the game

Footlong Standard's packed map ("_PbrMap") holds occlusion in red, roughness in green, and metal in blue (ORM).

What the rules carry, each learned on the original mod's levels (its notes, revisions 1.1, 1.2, 2.5, and 3.7):
- Alloy's packed map (_SpecTex: R metal, G occlusion, B specularity, A roughness) is re-packed to ORM. For an item
  the material's sliders (_Occlusion, _Roughness, _Metal) are multiplied in, as Alloy does: many mods keep a white
  roughness channel and set the roughness with the slider alone.
- Normal maps: the first game's DXT5 normal maps keep y in RGB and x in alpha, the layout the game's own use. They are
  kept as they are.
- An opaque material whose color map is DXT5 gets a copy with alpha 1: its alpha held smoothness or masks.
- Metal: the game's shader takes a metal's whole color from reflections, which converted content does not get. Dark,
  mostly metal surfaces drew black. Such a material keeps its color and roughness with metal off (painted steel). This
  applies to a mostly-metal packed map and to a metal value above 0.5, in scenery only. An item keeps its metal
  (keep_metal): it is lit like the game's own guns, and without its metal a gun's steel and brass draw as flat paint.
- Roughness without a map stays within 0.05 and 0.95: a roughness of 1 drew black.
- Alloy's second occlusion map is on UV1, which the shader cannot sample beside a tiled color map: its mean darkens
  the color instead.
- Cutout: alpha test with the material's cutoff, drawn from both sides for leaves and Alloy's two-sided variants.
- Particle and additive shaders (glows, lens flares) have no counterpart on the standard shader: an item leaves them
  out and lists them for hand work.
- Any other shader: reported, with a plain material from its main texture and color."""
from PIL import Image, ImageOps, ImageStat

from .unity import textures as T

TEMPLATES = ("PBR", "PBR_N", "PBR_EMIT", "PBR_N_EMIT", "CUT_PBR_N", "CUT_ROUGH")
EFFECT_SHADERS = ("Alloy/Particles", "Particles/", "Legacy Shaders/Particles", "Mobile/Particles", "FX/")


def props(mt):
    sp = mt["m_SavedProperties"]
    return ({k: v for k, v in sp["m_TexEnvs"]}, {k: v for k, v in sp["m_Floats"]}, {k: v for k, v in sp["m_Colors"]})


def rgba(c, default=(1, 1, 1, 1)):
    if not c:
        return list(default)
    return [round(c["r"], 5), round(c["g"], 5), round(c["b"], 5), round(c["a"], 5)]


def st(texenv):
    if not texenv:
        return [1, 1, 0, 0]
    s, o = texenv["m_Scale"], texenv["m_Offset"]
    return [round(s["x"], 6), round(s["y"], 6), round(o["x"], 6), round(o["y"], 6)]


def is_effect(shader):
    return shader.startswith(EFFECT_SHADERS)


class Reader:
    """a material's textures through a TextureStore: (level, store)"""

    def __init__(self, level, store):
        self.level, self.store = level, store

    def obj(self, mat_obj, texenv):
        return self.level.res(texenv["m_Texture"], mat_obj.assets_file) if texenv else None

    def add(self, mat_obj, texenv, linear, convert=None):
        o = self.obj(mat_obj, texenv)
        return self.store.add(o, linear, convert) if o is not None else -1

    def small(self, mat_obj, texenv):
        o = self.obj(mat_obj, texenv)
        if o is None or o.type.name != "Texture2D":
            return None
        img = T.level0_image(o.read())
        img.thumbnail((64, 64))
        return img

    def albedo_luminance(self, mat_obj, texenv, color):
        img = self.small(mat_obj, texenv)
        m = [1.0, 1.0, 1.0] if img is None else [v / 255.0 for v in ImageStat.Stat(img.convert("RGB")).mean]
        c = [m[i] * color[i] for i in range(3)]
        return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]

    def channel_mean(self, mat_obj, texenv, ch):
        img = self.small(mat_obj, texenv)
        return 0.0 if img is None else ImageStat.Stat(img.convert("RGBA")).mean[ch] / 255.0


def classify(level, mat_obj, store, bake_hook=None, extended=False, keep_metal=False):
    """the scenery record of a material. store: a TextureStore. bake_hook(record, mat_obj, fields, tex, floats,
    colors) is called for Alloy's blend shaders (terrain), which a mod bakes itself. extended adds Unity Standard's
    metallic map (items use it, the original mod's levels never did)."""
    rd = Reader(level, store)
    mt = level.tt(mat_obj)
    shader = level.shader_name(mat_obj)
    kw = set((mt.get("m_ShaderKeywords") or "").split())
    tags = dict(mt.get("stringTagMap") or [])
    tex, fl, col = props(mt)
    e = dict(name=mt["m_Name"], shader=shader, template="PBR", base=-1, st=[1, 1, 0, 0], color=[1, 1, 1, 1],
             normal=-1, bump=1.0, pbr=-1, orm=[1.0, 0.9, 0.0], cutoff=0.5, cull=2, emission=[0, 0, 0],
             emissionIntensity=0.0, fallback=False, notes="",
             specOff="_SPECULARHIGHLIGHTS_OFF" in kw and "_GLOSSYREFLECTIONS_OFF" in kw)
    cutout = ("_ALPHATEST_ON" in kw or tags.get("RenderType") == "TransparentCutout"
              or mt.get("m_CustomRenderQueue", -1) == 2450)

    def base_from(name):
        t = tex.get(name)
        e["base"] = rd.add(mat_obj, t, False)
        e["st"] = st(t)

    def normal_from(name, scale_key="_BumpScale"):
        t = tex.get(name)
        if t is None:
            return
        scale = fl.get(scale_key, 1.0)
        if scale <= 0:
            return
        e["normal"] = rd.add(mat_obj, t, True)
        e["bump"] = round(scale, 4)

    if shader.startswith("Alloy/Vertex Blend") or shader.startswith("Alloy/Weighted Blend"):
        e["template"] = "PBR"
        e["orm"] = [1.0, 0.92, 0.0]
        e["kind"] = "bake"
        if bake_hook:
            bake_hook(e, mat_obj, mt, tex, fl, col)
        return e

    if shader.startswith("Alloy/"):
        base_from("_MainTex")
        e["color"] = rgba(col.get("_Color"))
        normal_from("_BumpMap")
        spec = tex.get("_SpecTex")
        rough = fl.get("_Roughness", 0.7)
        metal = fl.get("_Metal", fl.get("_Metallic", 0.0))
        if spec and rd.obj(mat_obj, spec) is not None:
            mode = "alloy_spec"
            if keep_metal:
                # Alloy multiplies its map by the material's sliders. An item's record has no multiplier beside a
                # map, so they go into the converted map: occlusion strength, roughness, and metal, in thousandths
                mul = [int(round(1000 * min(1.0, max(0.0, fl.get(k, 1.0))))) for k in ("_Occlusion", "_Roughness", "_Metal")]
                if mul != [1000, 1000, 1000]:
                    mode += "+x%d_%d_%d" % tuple(mul)
            e["pbr"] = rd.add(mat_obj, spec, True, mode)
            e["orm"] = [1.0, 1.0, 1.0]
            lum = rd.albedo_luminance(mat_obj, tex.get("_MainTex"), e["color"])
            sp_mean = rd.channel_mean(mat_obj, spec, 0)
            if sp_mean > 0.5 and not keep_metal:
                e["orm"] = [1.0, 1.0, 0.0]
                e["notes"] = "metal (albedo %.2f, metal %.2f): metal off so it is not black in URP" % (lum, sp_mean)
        else:
            e["orm"] = [1.0, round(min(0.95, max(0.05, rough)), 4), round(min(1.0, max(0.0, metal)), 4)]
        ao = tex.get("_Ao2Map")
        if "_AO2_ON" in kw and ao is not None:
            ao_obj = rd.obj(mat_obj, ao)
            if ao_obj is not None:
                img = T.level0_image(ao_obj.read()).convert("L")
                img.thumbnail((64, 64))
                m = ImageStat.Stat(img).mean[0] / 255.0
                f = 1.0 - fl.get("_Ao2Occlusion", 1.0) * (1.0 - m)
                e["color"] = [round(e["color"][i] * f, 5) for i in range(3)] + [e["color"][3]]
                e["notes"] = "UV1 occlusion map folded into the color (mean %.2f)" % m
        if "_EMISSION" in kw or fl.get("_Emission", 0) > 0.5:
            ec = col.get("_EmissionColor")
            if ec and (ec["r"] + ec["g"] + ec["b"]) > 0:
                e["emission"] = [round(ec["r"], 4), round(ec["g"], 4), round(ec["b"], 4)]
                e["emissionIntensity"] = round(fl.get("_EmissionWeight", 1.0), 4)
                em = tex.get("_EmissionMap")
                if em is not None and rd.obj(mat_obj, em) is not None:
                    e["emissionMap"] = rd.add(mat_obj, em, False)
        if "Transmission" in shader or "TwoSided" in shader:
            cutout = True
            e["cull"] = 0
        if "_Cull" in fl:
            e["cull"] = int(fl["_Cull"])
        if "Particles" in shader:
            e["fallback"] = True
            e["notes"] = "particle shader: not mapped"
    elif shader.startswith("NatureManufacture Shaders/Tree Bark"):
        base_from("_MainTex")
        e["color"] = rgba(col.get("_Color"))
        normal_from("_BumpMap")
        pm = tex.get("_MetalicRAOGSmothnessA")
        if pm and rd.obj(mat_obj, pm) is not None:
            e["pbr"] = rd.add(mat_obj, pm, True, "nm_bark")
            e["orm"] = [1.0, 1.0, 1.0]
    elif shader.startswith("NatureManufacture Shaders/Tree_Leaves"):
        base_from("_MainTex")
        e["color"] = rgba(col.get("_Color"))
        normal_from("_BumpMap")
        pm = tex.get("_AmbientOcclusionGSmoothnessA")
        if pm and rd.obj(mat_obj, pm) is not None:
            e["pbr"] = rd.add(mat_obj, pm, True, "nm_leaves")
            e["orm"] = [1.0, 1.0, 0.0]
        cutout = True
        e["cull"] = 0
        e["cutoff"] = round(fl.get("_Cutoff", 0.5), 4)
    elif shader.startswith("NatureManufacture Shaders/Cross"):
        base_from("_MainTex")
        e["color"] = rgba(col.get("_Color"))
        normal_from("_BumpMap")
        sm = fl.get("_Smooothness", fl.get("_Glossiness", 0.1))
        e["orm"] = [1.0, round(1.0 - min(1.0, max(0.0, sm)), 4), 0.0]
        cutout = True
        e["cull"] = 0
        e["cutoff"] = round(fl.get("_MaskClipValue", fl.get("_Cutoff", 0.5)), 4)
    elif shader in ("Standard", "Standard (Specular setup)", "Legacy Shaders/Diffuse", "Legacy Shaders/Bumped Diffuse"):
        base_from("_MainTex")
        e["color"] = rgba(col.get("_Color"))
        normal_from("_BumpMap")
        e["orm"] = [1.0, round(1.0 - fl.get("_Glossiness", 0.3), 4), round(fl.get("_Metallic", 0.0), 4)]
        mg = tex.get("_MetallicGlossMap")
        if extended and shader == "Standard" and mg and rd.obj(mat_obj, mg) is not None and fl.get("_SmoothnessTextureChannel", 0) == 0:
            e["pbr"] = rd.add(mat_obj, mg, True, "std_metallic")
            e["orm"] = [1.0, 1.0, 1.0]
            if rd.channel_mean(mat_obj, mg, 0) > 0.5 and not keep_metal:
                e["orm"] = [1.0, 1.0, 0.0]
                e["notes"] = "metal map mostly metal: metal off so it is not black in URP"
        if extended and shader == "Standard (Specular setup)":
            e["notes"] = "specular setup: metal 0, roughness from its smoothness"
    else:
        e["fallback"] = True
        e["notes"] = "unmapped shader %s" % shader
        e["color"] = rgba(col.get("_Color"), (0.6, 0.6, 0.6, 1))
        if extended and tex.get("_MainTex") is not None:
            base_from("_MainTex")
    if shader.startswith("NatureManufacture Shaders/"):
        e["wind"] = {k: (round(v, 6) if isinstance(v, (int, float)) else [round(v[c], 6) for c in "rgba"])
                     for k, v in list(fl.items()) + list(col.items()) if k.startswith("_Wind")}
    if cutout:
        e["cutoff"] = round(e["cutoff"] if e["cutoff"] != 0.5 else fl.get("_Cutoff", 0.5), 4)
        e["template"] = "CUT_PBR_N" if e["normal"] >= 0 else "CUT_ROUGH"
        if e["template"] == "CUT_ROUGH":
            e["pbr"] = -1
    else:
        emit = e["emissionIntensity"] > 0
        e["template"] = ("PBR_N" if e["normal"] >= 0 else "PBR") + ("_EMIT" if emit else "")
        if e["base"] >= 0 and tex.get("_MainTex") is not None:
            ent = store.get(e["base"])
            if ent.get("obj") is not None and int(ent["obj"].read().m_TextureFormat) in (T.DXT5, T.DXT5C):
                e["base"] = rd.add(mat_obj, tex.get("_MainTex"), False, "opaque_alpha")
    if e["pbr"] < 0 and e["orm"][2] > 0.5 and not keep_metal:
        e["notes"] = "metal %.2f: metal off so it is not black in URP" % e["orm"][2]
        e["orm"][2] = 0.0
    e["kind"] = "cutout" if cutout else "opaque"
    return e


def effect_material(level, mat_obj, store, mat_id=None):
    """an effect material (a glow, a light cone, a lens flare) as an unlit blended material: (record, notes)"""
    shader = level.shader_name(mat_obj)
    mt = level.tt(mat_obj)
    tex, fl, col = props(mt)
    rd = Reader(level, store)
    t = tex.get("_MainTex")
    base = rd.add(mat_obj, t, False) if t is not None else -1
    c = col.get("_TintColor")
    scale = 2.0 if c is not None else 1.0         # the tint shaders double the tint, as the original mod's glows found
    c = c or col.get("_Color")
    if c:
        rgb = [v * scale for v in rgba(c)[:3]]
        top = max(1.0, max(rgb))                  # kept within 0 to 1 with its hue
        color = [round(v / top, 5) for v in rgb] + [round(rgba(c)[3], 5)]
    else:
        color = [1, 1, 1, 1]
    s = st(t)
    rec = {"id": mat_id or mt["m_Name"], "base": base if base >= 0 else None, "normal": None, "packed": None,
           "emissionMap": None, "color": color, "normalScale": 1.0, "roughness": 0.6, "metal": 0.0,
           "emission": [0, 0, 0], "cutout": 0.0, "twoSided": True,
           "blend": "additive" if "Additive" in shader else "transparent",
           "tiling": [s[0], s[1]], "offset": [s[2], s[3]]}
    return rec, [f"material {mt['m_Name']}: the effect shader {shader} is drawn as an unlit {rec['blend']} glow"]


def item_material(level, mat_obj, store, mat_id=None):
    """the item package record of a material (texture fields hold TextureStore ids until the writer names the files):
    (record, notes), or (None, notes) when the material has no counterpart.

    The record holds: base, normal, packed, emissionMap, color, normalScale, roughness,
    metal (used only without a packed map), emission, cutout, twoSided, blend, tiling, offset."""
    shader = level.shader_name(mat_obj)
    if is_effect(shader):
        return effect_material(level, mat_obj, store, mat_id)
    e = classify(level, mat_obj, store, extended=True, keep_metal=True)
    if e.get("kind") == "bake":
        return None, [f"material {e['name']} uses the blend shader {shader}, which a level bakes, not an item"]
    packed = e["pbr"]
    if packed >= 0:
        rough, metal = 0.6, 0.0       # not used: the map gives both
    else:
        rough, metal = e["orm"][1], e["orm"][2]
    cut = e["kind"] == "cutout"
    emit = e["emissionIntensity"] > 0 and not cut
    emission = [round(c * e["emissionIntensity"], 4) for c in e["emission"]] if emit else [0, 0, 0]
    rec = {
        "id": mat_id or e["name"],
        "base": e["base"] if e["base"] >= 0 else None,
        "normal": e["normal"] if e["normal"] >= 0 else None,
        "packed": packed if packed >= 0 else None,
        "emissionMap": e.get("emissionMap") if emit and e.get("emissionMap", -1) >= 0 else None,
        "color": [round(min(1.0, max(0.0, c)), 5) for c in e["color"]],
        "normalScale": round(e["bump"], 4) if e["normal"] >= 0 else 1.0,
        "roughness": round(min(1.0, max(0.0, rough)), 4),
        "metal": round(min(1.0, max(0.0, metal)), 4),
        "emission": emission,
        "cutout": round(min(1.0, max(0.0, e["cutoff"])), 4) if cut else 0.0,
        "twoSided": e["cull"] == 0,
        "blend": "opaque",
        "tiling": [e["st"][0], e["st"][1]],
        "offset": [e["st"][2], e["st"][3]],
    }
    notes = []
    if e["fallback"]:
        notes.append(f"material {e['name']}: {e['notes'] or 'not mapped'}, a plain material is used")
    elif e["notes"]:
        notes.append(f"material {e['name']}: {e['notes']}")
    if cut and e["emissionIntensity"] > 0:
        notes.append(f"material {e['name']}: cutout and emission together: the emission is left out, as the game has no such variant")
    return rec, notes


# ---------------------------------------------------------------- texture conversions
def convert_packed(img, mode):
    """a packed map (RGBA PIL image, Unity's row order) to ORM (R occlusion, G roughness, B metal). A mode ending in
    "+nometal" clears the metal channel, one ending in "+x<occlusion>_<roughness>_<metal>" applies Alloy's sliders."""
    base, _, flag = mode.partition("+")
    r, g, b, a = img.convert("RGBA").split()
    zero = Image.new("L", img.size, 0)
    full = Image.new("L", img.size, 255)
    if base == "alloy_spec":          # Alloy: R metal, G occlusion, B specularity, A roughness
        o, ro, m = g, a, r
    elif base == "nm_bark":           # NatureManufacture bark: R metal, G occlusion, A smoothness
        o, ro, m = g, ImageOps.invert(a), r
    elif base == "nm_leaves":         # NatureManufacture leaves: G occlusion, A smoothness
        o, ro, m = g, ImageOps.invert(a), zero
    elif base == "std_metallic":      # Unity Standard: R metal, A smoothness
        o, ro, m = full, ImageOps.invert(a), r
    else:
        raise ValueError("unknown packed map conversion " + mode)
    if flag == "nometal":
        m = zero
    elif flag.startswith("x"):        # Alloy's sliders: occlusion strength, roughness, metal, in thousandths
        so, sr, sm = (int(v) / 1000.0 for v in flag[1:].split("_"))
        o = o.point(lambda v: int(round(255 - so * (255 - v))))
        ro = ro.point(lambda v: int(round(v * sr)))
        m = m.point(lambda v: int(round(v * sm)))
    return Image.merge("RGB", (o, ro, m))


def convert_texture(tex, convert):
    """(Unity format, width, height, mips, data) of a Texture2D after a conversion (None keeps it as it is)"""
    if not convert:
        return T.convert_texture2d(tex)
    if convert == "opaque_alpha":
        fmt, w, h, mips, data = T.convert_texture2d(tex)
        if fmt == T.DXT5:
            data = T.dxt5_opaque(data)
        return fmt, w, h, mips, data
    img = T.level0_image(tex)
    orm = convert_packed(img, convert).convert("RGBA")
    data, mips = T.build_chain(orm, T.DXT1)
    return T.DXT1, orm.size[0], orm.size[1], mips, data
