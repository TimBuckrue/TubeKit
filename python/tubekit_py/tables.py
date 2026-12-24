"""The first game's numbers and names, mapped to the game's text IDs. Data only, one line per entry, so a new mapping
is one line. Names of the first game's enums come from its class metadata (names, never code).

A recipe overrides any of these per item."""

# FistVR.FVRFireArmAttachementMountType -> the game's mount type content IDs. Only Picatinny has a counterpart. The
# others are bespoke to a first-game gun: an attachment on one converts as a prop, with a hand-work note.
MOUNT_TYPES = {
    0: "Picatinny", 1: "Handgun", 2: "Suppressor", 3: "MAS4956Scope", 4: "Russian", 5: "SVTScope", 6: "M16HandleMount",
    7: "M1GarandScope", 8: "M1CarbineScope", 9: "MP5RailMount", 10: "MP5Foregrip", 11: "MP5KForegrip",
    12: "PythonScopeMount", 13: "M203", 14: "GP25", 15: "AKFore", 16: "FamasTopRail", 17: "Mini14TopRail",
    18: "R1022TopRail", 19: "MLokRail", 20: "RMR", 30: "Stock", 40: "Bayonet_M9", 41: "Bayonet_SVT40",
    42: "Bayonet_M1Garand", 43: "Bayonet_AKM", 44: "Bayonet_M4", 45: "Bayonet_MAS4956", 46: "Bayonet_M1897",
    47: "Bayonet_BrownBess", 60: "Scope_KAR", 61: "Scope_LeeEnfield", 62: "Scope_M1903", 63: "Scope_Mosin",
    64: "Scope_Model8Scope", 65: "Scope_AR18", 80: "Bespoke_LAM",
}
MOUNTS = {
    "Picatinny": "extref://footlong.base/1913Rail",
}

# FistVR.FVRObject.ObjectCategory names by number
OBJECT_CATEGORIES = {
    0: "Uncategorized", 1: "Firearm", 2: "Magazine", 3: "Clip", 4: "Cartridge", 5: "Attachment", 6: "SpeedLoader",
    7: "Thrown", 8: "CartridgeBox", 9: "Accessory", 10: "MeleeWeapon", 11: "Key", 12: "RailHat", 13: "EmplacedWeapon",
    14: "ItemBox", 20: "Explosive", 21: "BoomskeeExplosive", 25: "Powerup", 30: "Target", 31: "Prop", 32: "Furniture",
    40: "Tool", 41: "Toy", 42: "Firework", 43: "Ornament", 44: "NVG", 45: "LocomotionTool", 46: "FireSource",
    47: "UtilityPanel", 48: "LightSource", 49: "Tripod", 50: "Loot", 51: "VFX", 52: "Banger", 53: "BeltSegment",
    54: "RangeFinder", 55: "Backpack", 99: "Misc",
}

# FistVR.ItemSpawnerID.EItemCategory and ESubCategory names by number (a VendO folder is chosen from them)
SPAWNER_CATEGORIES = {
    0: "Pistol", 1: "Shotgun", 2: "SMG_Rifle", 3: "Support", 4: "Attachment", 5: "Melee", 6: "Misc", 7: "Magazine",
    8: "Clip", 9: "MeatFortress", 10: "Speedloader", 11: "Cartridge", 12: "Props", 40: "Attachment2Temp",
}
SPAWNER_SUBCATEGORIES = {
    0: "None", 1: "AutomaticPistol", 2: "Revolver", 3: "MachinePistol", 4: "BreakActionShotgun", 5: "TubeFedShotgun",
    6: "MagazineFedShotgun", 7: "SMG", 8: "PDW", 9: "LeverActionRifle", 10: "Carbine", 11: "AssaultRifle",
    12: "BattleRifle", 13: "BoltActionRifle", 14: "AntiMaterial", 15: "Grenade", 16: "Machinegun", 17: "Ordnance",
    18: "IronSight", 19: "ReflexSight", 20: "Magnifier_Scope", 21: "Suppressor", 22: "Laser_Light", 23: "RailAdapter",
    24: "Decorative", 25: "Tactical", 26: "Improvised", 27: "Thrown", 28: "Utility", 29: "Target", 30: "Horseshoe",
    31: "TippyToy", 32: "Firework", 33: "BreechloadingHandgun", 34: "LeverActionHandgun", 35: "LeverActionShotgun",
    36: "Garage", 37: "PowerTools", 38: "Medieval", 39: "GoofyMelee", 40: "FarmTools", 41: "Shields",
    42: "BoltActionPistol", 43: "Foregrip", 44: "Stock", 45: "Backpack", 46: "Bayonet", 47: "UnderBarrelWeapon",
    48: "BangerJunk", 49: "RailHat", 50: "MuzzleLoadedPistol", 51: "Derringer", 52: "BreechloadingRifle",
    53: "MuzzleLoadedRifle", 54: "Bipods", 55: "MuzzleBrakes", 56: "MuzzleAdapters", 57: "Sosigguns",
    58: "GrenadeLaunchers", 59: "RocketMissileLaunchers", 60: "LocomotionGuns", 61: "RemoteExplosives", 62: "Exotic",
    63: "Barrier", 64: "SteelTarget", 65: "DestructibleTarget", 66: "Prop", 67: "Furniture", 68: "Primitive",
    69: "HeadMounted", 70: "Signals", 71: "Controls", 72: "Widgets", 80: "Sosiggrenade", 81: "Sosigmelee",
    100: "MF_Scout", 101: "MF_Soldier", 102: "MF_Pyro", 103: "MF_Demo", 104: "MF_Heavy", 105: "MF_Engineer",
    106: "MF_Medic", 107: "MF_Sniper", 108: "MF_Spy", 109: "MF_Generic",
}

# The Vendo module's table from the first game's spawner categories to this game's VendO folders
# (h3vr_spawner_folders.json): beside this package when TubeKit ships it, else in the repository's src\Vendo.
SPAWNER_FOLDERS_FILE = "h3vr_spawner_folders.json"
_spawner_folders = None


def spawner_folders():
    """the Vendo module's spawner table as a dict, or {} when it is not found"""
    global _spawner_folders
    if _spawner_folders is None:
        import json
        import os
        here = os.path.dirname(os.path.abspath(__file__))
        _spawner_folders = {}
        for p in (os.path.join(here, "data", SPAWNER_FOLDERS_FILE),
                  os.path.join(here, "..", "..", "src", "Vendo", SPAWNER_FOLDERS_FILE)):
            if os.path.isfile(p):
                try:
                    with open(p, encoding="utf-8") as f:
                        d = json.load(f)
                    if d.get("format") == "tubekit.h3vr_spawner_folders":
                        _spawner_folders = d
                        break
                except (OSError, ValueError):
                    continue
    return _spawner_folders


def folders_for_spawner(info):
    """VendO folders for a first-game spawner entry ({category, subcategory} numbers, or {path}), best first, or
    None when the table has nothing for it. In the forms item package format 1 knows (game:, item:, own:, path:)."""
    t = spawner_folders()
    if not t or not info:
        return None
    cands = []
    sub = info.get("subcategory")
    cat = info.get("category")
    if isinstance(sub, int):
        cands.append((t.get("subcategories") or {}).get(SPAWNER_SUBCATEGORIES.get(sub, "")))
    if isinstance(cat, int):
        cands.append((t.get("categories") or {}).get(SPAWNER_CATEGORIES.get(cat, "")))
    path = info.get("path")
    if isinstance(path, str) and path:
        parts = path.replace("\\", "/").split("/")
        for p in parts[1:-1]:
            cands.append((t.get("subcategories") or {}).get(p))
        cands.append((t.get("pages") or {}).get(parts[0]))
    for c in cands:
        if c and c.get("folders"):
            out = [f for f in c["folders"] if isinstance(f, str)
                   and all(p.split(":", 1)[0] in ("game", "item", "own", "path") for p in f.split("|"))]
            if out:
                return out
    return None

# what kind of attachment an interface class is, by words in its class name (first match wins)
ATTACHMENT_KINDS = (
    (("LaserLight", "Flashlight", "TacticalFlashlight", "Laser", "Light"), "laserlight"),
    (("Reflex", "Scope", "Sight", "Optic", "Magnifier", "Holo", "RedDot", "PIP"), "optic"),
    (("Foregrip", "Grip", "Bipod"), "grip"),
    (("Suppressor", "Muzzle", "Brake", "Compensator", "Silencer"), "muzzle"),
)

# the VendO's item type and folders, by object category, for items whose recipe gives none. Folders use the forms
# of VendoFolderRef: game:<folder id>, item:<game item id> (every folder that item is in), own:<mod folder id>.
VENDO_BY_CATEGORY = {
    "Attachment": ("attachment", ["game:Attachments"]),
    "RailHat": ("attachment", ["game:Attachments"]),
    "Target": ("misc", ["game:ToolsAndToys"]),
    "Prop": ("misc", ["game:ToolsAndToys"]),
    "Furniture": ("misc", ["game:ToolsAndToys"]),
    "Toy": ("misc", ["game:ToolsAndToys"]),
    "Tool": ("tool", ["game:ToolsAndToys"]),
    "LightSource": ("tool", ["game:ToolsAndToys"]),
    "MeleeWeapon": ("melee", ["game:ToolsAndToys"]),
}
VENDO_BY_ATTACHMENT_KIND = {
    "laserlight": ["item:Laser_Nstar", "game:Attachments"],
}
VENDO_DEFAULT = ("misc", ["game:ToolsAndToys"])

# the first game's physical material names (PMat: its PMaterialDefinition and MatDef) -> the game's surfaces.
# (definition, mat def), either may be None for "any". From the original mod's table for its levels.
SURFACES = {
    ("PMat_Steel", "Armor_Thin"): "ArmorSteel500_9_5mm",
    ("PMat_Steel", None): "MildSteel_10mm",
    ("PMat_Granite", "Solid_Concrete"): "Concrete_Solid",
    ("PMat_Granite", None): "Concrete_Solid",
    (None, "Solid_Concrete"): "Concrete_Solid",
    ("PMat_Wood", "Wall_WoodThin"): "WoodSpruce_48mm",
    ("PMat_Wood", "Wall_WoodThick"): "WoodSpruce_96mm",
    (None, "Wall_WoodThick"): "WoodSpruce_96mm",
    ("PMat_Wood", "Melee_Wood"): "WoodSpruce_48mm",
    ("PMat_Wood", None): "WoodSpruce_Solid",
    ("PMat_Dirt", "Ground_Grass"): "Sand_Solid",
    ("PMat_Dirt", "Ground_Dirt"): "Sand_Solid",
    ("PMat_Dirt", None): "Sand_Solid",
    ("PMat_Air", None): "Air",
    (None, "Metal_Sheet"): "MildSteel_10mm",
    ("PMat_SodaCanFull", None): "MildSteel_10mm",
}
DEFAULT_SURFACE = "MildSteel_10mm"


def surface_for(pmat):
    """the game's surface for a (definition, mat def) pair, or None"""
    if pmat is None:
        return None
    for k in (tuple(pmat), (pmat[0], None), (None, pmat[1])):
        if k in SURFACES:
            return SURFACES[k]
    return None


def mount_for(type_number):
    """(the first game's mount name, the game's mount content ID or None)"""
    name = MOUNT_TYPES.get(type_number, str(type_number))
    return name, MOUNTS.get(name)


def attachment_kind(interface_class):
    """'laserlight', 'optic', 'grip', 'muzzle', or 'other', from the interface's class name"""
    if not interface_class:
        return "other"
    for words, kind in ATTACHMENT_KINDS:
        if any(w.lower() in interface_class.lower() for w in words):
            return kind
    return "other"


def vendo_for(category_number, attachment_kind_name=None):
    """(VendO item type, folders) for an object category"""
    cat = OBJECT_CATEGORIES.get(category_number, "Misc")
    t, folders = VENDO_BY_CATEGORY.get(cat, VENDO_DEFAULT)
    if attachment_kind_name in VENDO_BY_ATTACHMENT_KIND:
        folders = VENDO_BY_ATTACHMENT_KIND[attachment_kind_name]
    return t, list(folders)


# ----------------------------------------------------------------------------- rounds, magazines, and guns
# The tables of item package format 2. Each holds only IDs an author could type
# and plain numbers. A recipe or the choices file overrides any choice made from them (tubekit_py.arms).

# FistVR.FireArmRoundType: number -> (the first game's name, the game's caliber ID or None). A number that is not here
# is a caliber a mod added: its caliber is found by size (CALIBER_SIZES).
FIRST_CALIBERS = {
    0: ("a22_LR", "RoundType_22LR"), 1: ("a22_250", None), 2: ("a300_Winchester_Magnum", "RoundType_300WinchesterMagnum"),
    3: ("a3006_Springfield", "RoundType_3006Springfield"), 4: ("a308_Winchester", "RoundType_308Winchester"),
    5: ("a357_Magnum", "RoundType_357Magnum"), 6: ("a40_SW", "RoundType_40SW"), 7: ("a44_Magnum", "RoundType_44Magnum"),
    8: ("a45_ACP", "RoundType_45ACP"), 9: ("a45_Colt", "RoundType_45LongColt"), 10: ("a45_70_Govt", "RoundType_45-70Govt"),
    11: ("a50_BMG", "RoundType_50BMG"), 12: ("a545_39_Soviet", "RoundType_545x39mm"),
    13: ("a556_45_Nato", "RoundType_556x45mm"), 14: ("a762_25_Tokarev", "RoundType_762x25mm"),
    15: ("a762_39_Soviet", "RoundType_762x39mm"), 16: ("a762_51_Nato", "RoundType_762x51mm"),
    17: ("a762_54_Mosin", "RoundType_762x54mmR"), 18: ("a9_19_Parabellum", "RoundType_9x19mmParabellum"),
    19: ("a127_108_AntiMaterial", "RoundType_12_7x108mm"), 20: ("a145_114_AntiMaterial", None),
    21: ("a12g_Shotgun", "RoundType_12Gauge_2_75Inch"), 22: ("a20g_Shotgun", "RoundType_20Gauge_2_75Inch"),
    23: ("a40_46_Grenade", "RoundType_40x46mmGrenade"), 24: ("a380_ACP", "RoundType_380ACP"),
    27: ("a9_18_Makarov", "RoundType_9x18mmMakarov"), 28: ("a25_ACP", "RoundType_25ACP"),
    29: ("a50_Remington_BP", "RoundType_50RemingtonBlackPowder"), 30: ("a46x30mm", "RoundType_46x30mm"),
    31: ("a57x28mm", "RoundType_57x28mm"), 32: ("aRPG7Rocket", "RoundType_RPG7Rocket"), 34: ("a32ACP", "RoundType_32ACP"),
    35: ("a41Volcanic", "RoundType_41Volcanic"), 36: ("a38Special", "RoundType_38Special"),
    37: ("a8mmBergmann", "RoundType_8mmBergmann"), 39: ("a106_25mmR", "RoundType_106x25mmR"),
    40: ("a35Remington", "RoundType_35Remington"), 41: ("a762x38mmR", "RoundType_762x38mmR"),
    42: ("a763x25mmMauser", "RoundType_763x25mmMauser"), 43: ("a792x57mmMauser", "RoundType_792x57mmMauser"),
    44: ("a30Carbine", "RoundType_30Carbine"), 45: ("a75x54mmFrench", "RoundType_75x54mmFrench"),
    46: ("a455Webley", "RoundType_455Webley"), 47: ("a792x33mmKurz", "RoundType_792x33mmKurz"),
    48: ("a303British", "RoundType_303British"), 49: ("a50ActionExpress", "RoundType_50AE"),
    50: ("a338Lapua", "RoundType_338Lapua"), 51: ("a500SW", "RoundType_500SW"), 52: ("a58x42mm", "RoundType_58x42mm"),
    53: ("a23x75mmR", "RoundType_23x75mmR"), 54: ("a22WinchesterMagnum", "RoundType_22WinchesterMagnum"),
    55: ("a9x39mm", "RoundType_9x39mm"), 56: ("a65x52mmCarcano", "RoundType_65x52Carcano"),
    57: ("a455WebleyAuto", "RoundType_455Auto"), 58: ("a408Cheytac", "RoundType_408Cheyenne"),
    59: ("a454Casull", "RoundType_454Casull"), 60: ("a300Blackout", "RoundType_300Blackout"),
    61: ("a10mmAuto", "RoundType_10mmAuto"), 62: ("a8x22mmNambu", "RoundType_8x22mmNambu"),
    63: ("a47x33mm", "RoundType_47x33mm"), 66: ("a765x25mmBorchardt", "RoundType_765x25mmBorchardt"),
    67: ("a44_40Winchester", "RoundType_44-40Winchester"), 68: ("a40mmCaseless", "RoundType_40mmCaseless"),
    69: ("a38Rimfire", "RoundType_38Rimfire"), 73: ("a12GaugeBelted", "RoundType_12Gauge_Belted"),
    74: ("aM72Rocket", "RoundType_M72Rocket"), 75: ("a40x53mmGrenade", "RoundType_40x53mmGrenade"),
    76: ("a8mmRoth", "RoundType_8mmRothSteyr"), 81: ("a577_450_MH", "RoundType_577_450MartiniHenry"),
    82: ("a38ACP", "RoundType_38ACP"), 83: ("a9mmSteyr", "RoundType_9x23mmSteyr"), 84: ("a8mmLebel", "RoundType_8x50mmR"),
    85: ("a7_5Swiss", "RoundType_75x55mmSwiss"), 86: ("a13_2mmTuF", "RoundType_13_2mmTUF"),
    87: ("a41_Short", "RoundType_41Short"), 90: ("a762x42mm", "RoundType_762x42mmR"),
    91: ("a12gaugeShort", "RoundType_12Gauge_Short"), 92: ("a280British", "RoundType_280British"),
    93: ("a45_110Sharps", "RoundType_45-110Sharps"), 94: ("a20x82mm", "RoundType_20x82mm"),
    95: ("a44Rimfire", "RoundType_44HenryRimfire"), 97: ("a22Short", "RoundType_22Short"),
    130: ("a357Sig", "RoundType_357Sig"), 137: ("a410", "RoundType_410Bore"), 139: ("a38Tround", "RoundType_38Tround"),
    140: ("a16Gauge", "RoundType_16Gauge"), 144: ("a60mmMortar", "RoundType_60mmMortar"),
    145: ("a22Hornet", "RoundType_22Hornet"), 146: ("a22Long", "RoundType_22Long"),
    147: ("a35x32mm", "RoundType_35x32mmGrenade"), 148: ("a177Pellet", "RoundType_177Pellet"),
    149: ("a84mmCG", "RoundType_84mm"), 150: ("a65CBJ", "RoundType_6_5x25mmCBJ"), 152: ("a6_5Swedish", "RoundType_65x55mm"),
    153: ("a545x18mm", "RoundType_545x18mm"), 156: ("a762x36mm", "RoundType_762x36mm"),
    158: ("a46Lead", "RoundType_46LeadBall"), 159: ("a9mmBelgian", "RoundType_9mmBelgianNagant"),
    160: ("acal55boys", "RoundType_55Boys"), 998: ("a50_Imaginary", "RoundType_50Imaginary"),
}

# the game's calibers by size: ID -> (bullet diameter, case length, case head diameter), in millimeters, as published
# for the real cartridges. A first-game caliber with no line in FIRST_CALIBERS is matched to the nearest of these.
CALIBER_SIZES = {
    "RoundType_22LR": (5.7, 15.6, 6.9), "RoundType_22Short": (5.7, 10.7, 6.9), "RoundType_22WinchesterMagnum": (5.7, 26.8, 7.5),
    "RoundType_22Hornet": (5.7, 35.6, 8.9), "RoundType_25ACP": (6.4, 15.6, 7.7), "RoundType_32ACP": (7.9, 17.3, 9.1),
    "RoundType_380ACP": (9.0, 17.3, 9.5), "RoundType_9x18mmMakarov": (9.3, 18.0, 9.95),
    "RoundType_9x19mmParabellum": (9.0, 19.2, 9.96), "RoundType_9x23mmSteyr": (9.0, 23.0, 9.96),
    "RoundType_38Special": (9.1, 29.3, 11.2), "RoundType_357Magnum": (9.1, 33.0, 11.2), "RoundType_357Sig": (9.0, 21.9, 10.8),
    "RoundType_40SW": (10.2, 21.6, 10.8), "RoundType_10mmAuto": (10.2, 25.2, 10.8), "RoundType_45ACP": (11.5, 22.8, 12.2),
    "RoundType_44Magnum": (10.9, 32.6, 13.1), "RoundType_500SW": (12.7, 41.3, 14.1), "RoundType_50AE": (12.7, 32.6, 14.0),
    "RoundType_762x25mm": (7.9, 25.0, 9.9), "RoundType_57x28mm": (5.7, 28.9, 8.0), "RoundType_46x30mm": (4.7, 30.5, 8.0),
    "RoundType_545x18mm": (5.6, 17.9, 7.6), "RoundType_30Carbine": (7.8, 33.0, 9.0), "RoundType_300Blackout": (7.8, 34.7, 9.6),
    "RoundType_762x39mm": (7.9, 38.7, 11.35), "RoundType_545x39mm": (5.6, 39.4, 10.0), "RoundType_556x45mm": (5.7, 44.7, 9.6),
    "RoundType_6mmARC": (6.2, 38.3, 11.2), "RoundType_6_5mmGrendel": (6.7, 38.7, 11.2), "RoundType_6_8mmSPC": (7.0, 42.6, 10.7),
    "RoundType_65Creedmoor": (6.7, 48.8, 12.0), "RoundType_58x42mm": (6.0, 42.0, 10.5), "RoundType_9x39mm": (9.2, 38.7, 11.35),
    "RoundType_762x51mm": (7.8, 51.2, 12.0), "RoundType_308Winchester": (7.8, 51.2, 12.0),
    "RoundType_762x54mmR": (7.9, 53.6, 14.4), "RoundType_3006Springfield": (7.8, 63.3, 12.0),
    "RoundType_303British": (7.9, 56.4, 13.5), "RoundType_792x57mmMauser": (8.2, 57.0, 11.95),
    "RoundType_792x33mmKurz": (8.2, 33.0, 11.9), "RoundType_65x55mm": (6.7, 55.0, 12.2), "RoundType_65x52Carcano": (6.8, 52.5, 11.4),
    "RoundType_75x54mmFrench": (7.8, 54.0, 12.25), "RoundType_75x55mmSwiss": (7.8, 55.6, 12.6),
    "RoundType_8x50mmR": (8.3, 50.5, 16.0), "RoundType_300WinchesterMagnum": (7.8, 66.5, 13.0),
    "RoundType_338Lapua": (8.6, 69.2, 14.9), "RoundType_408Cheyenne": (10.4, 77.0, 16.3), "RoundType_50BMG": (12.9, 99.0, 20.4),
    "RoundType_12_7x108mm": (12.9, 108.0, 21.75), "RoundType_45-70Govt": (11.6, 53.5, 15.2),
    "RoundType_577_450MartiniHenry": (11.6, 59.9, 16.9),
}

# a game round of each caliber, used as a round's template: the first load of the list that is a plain ball load
ROUND_TEMPLATES = {
    "RoundType_9x19mmParabellum": "Round_9x19mm_FMJ_115gr", "RoundType_45ACP": "Round_45ACP_FMJ_M1911",
    "RoundType_40SW": "Round_40SW_FMJ_180gr", "RoundType_357Sig": "Round_357SIG_FMJ_125gr",
    "RoundType_380ACP": "Round_380ACP_FMJ_95gr", "RoundType_32ACP": "Round_32ACP_FMJ_71gr",
    "RoundType_38Special": "Round_38Special_FMJ_130gr", "RoundType_357Magnum": "Round_357Magnum_JSP_158gr",
    "RoundType_500SW": "Round_500SW_JHP_350gr", "RoundType_22LR": "Round_22LR_CPRN_40gr",
    "RoundType_22Short": "Round_22Short_LRN", "RoundType_22WinchesterMagnum": "Round_22WMR_FMJ_40gr",
    "RoundType_22Hornet": "Round_22Hornet_FMJ_M65", "RoundType_57x28mm": "Round_57x28_FMJ_SS192",
    "RoundType_556x45mm": "Round_556x45mm_FMJ_M193", "RoundType_545x39mm": "Round_545x39mm_FMJ_7N6_PS",
    "RoundType_762x39mm": "Round_762x39mm_FMJ_PS", "RoundType_762x51mm": "Round_762x51mm_FMJ_M80",
    "RoundType_762x54mmR": "Round_762x54mmR_FMJ_PS", "RoundType_338Lapua": "Round_338LapuaMagnum_FMJ_250gr",
    "RoundType_50BMG": "Round_50BMG_FMJ_M33", "RoundType_45-70Govt": "Round_45_70Govt_LRNFP",
    "RoundType_8x50mmR": "Round_8x50mmR_FMJ_BalleM", "RoundType_455Webley": "Round_455Webley_LRN_MkII",
    "RoundType_577_450MartiniHenry": "Round_577_450MartiniHenry_LRN_Mk2", "RoundType_12Gauge_2_75Inch": "Round_12GA_2_75_00Buck",
    "RoundType_20Gauge_2_75Inch": "Round_20GA_2_75_00Buck", "RoundType_16Gauge": "Round_16GA_2_75_No1Buck",
}

# FistVR.FireArmMagazineType: number -> (the first game's name, the game's magazine fit ID). A number that is not
# here (a family a mod added) gets a fit of the package's own, made from the fit of its gun's template.
FIRST_MAGAZINES = {
    11: ("mRuger_1022", "RC_Magazine_R1022"), 30: ("mGlock_40SW", "RC_Magazine_GPistol_40SW_FullSize"),
    39: ("mGlock_9mm", "RC_Magazine_GPistol_9mm_FullSize"), 40: ("mColtSingle_45acp", "RC_Magazine_M1911"),
    86: ("mHPoint380", "RC_Magazine_HPoint380"), 90: ("mNatoStanag_556", "RC_Magazine_STANAGM16"),
    120: ("mAKM_762_39mm", "RC_Magazine_AK"), 140: ("mAK74U_545_39mm", "RC_Magazine_AK74"),
    202: ("mMk17_762x51mm", "RC_Magazine_SCARH"), 220: ("mP90_57x28mm", "RC_Magazine_P90"),
}

# the game's magazines by fit, used as a magazine's template: (fit ID, magazine ID, capacity). The one nearest the
# first-game magazine's capacity is chosen.
FIT_MAGAZINES = (
    ("RC_Magazine_GPistol_9mm_FullSize", "GPistol_9mm_17rd_Magazine", 17),
    ("RC_Magazine_GPistol_40SW_FullSize", "GPistol_40SW_15rd_Magazine", 15),
    ("RC_Magazine_M1911", "M1911A1_7rd_Magazine", 7), ("RC_Magazine_M1911", "M1911_8rd_Magazine", 8),
    ("RC_Magazine_HPoint380", "HPoint380_Magazine_8rd", 8), ("RC_Magazine_HPoint380", "HPoint380_Magazine_10rd", 10),
    ("RC_Magazine_PPC", "PPC_Magazine", 7),
    ("RC_Magazine_R1022", "R1022_Magazine_10rd", 10), ("RC_Magazine_R1022", "R1022_Magazine_25rd", 25),
    ("RC_Magazine_STANAGM16", "Magazine_PM_10rd", 10), ("RC_Magazine_STANAGM16", "Magazine_PM_20rd", 20),
    ("RC_Magazine_STANAGM16", "Magazine_PM_30rd", 30), ("RC_Magazine_STANAGM16", "Magazine_PM_40rd", 40),
    ("RC_Magazine_AK", "AKMagazine_762x39_Stamped10rd", 10), ("RC_Magazine_AK", "AKMagazine_762x39_Stamped20rd", 20),
    ("RC_Magazine_AK", "AKMagazine_762x39_Stamped30rd", 30), ("RC_Magazine_AK", "AKMagazine_762x39_Stamped40rd", 40),
    ("RC_Magazine_AK74", "AK74Magazine_545x39_Molot10rd", 10),
    ("RC_Magazine_AK74", "AK74Magazine_545x39_Polyamide20rd", 20),
    ("RC_Magazine_AK74", "AK74Magazine_545x39_Polymer30rd", 30),
    ("RC_Magazine_SCARH", "SCARH_Magazine10rd", 10), ("RC_Magazine_SCARH", "SCARH_Magazine20rd", 20),
    ("RC_Magazine_P90", "P90Magazine", 50),
    ("RC_Magazine_SterlingSMG", "SterlingShortMagazine", 10), ("RC_Magazine_SterlingSMG", "SterlingStandardMagazine", 34),
    ("RC_Magazine_VZ61Skorpion", "Vz61Skorpion_Magazine_10rd", 10),
    ("RC_Magazine_VZ61Skorpion", "Vz61Skorpion_Magazine_20rd", 20),
    ("RC_Magazine_VZ68Skorpion", "Vz68Skorpion_Magazine_20rd", 20),
    ("RC_Magazine_VZ68Skorpion", "Vz68Skorpion_Magazine_30rd", 30),
    ("RC_Magazine_USAS12", "USAS12_BoxMagazine", 10),
    ("RC_Magazine_M24A2", "Magazine_M24A2", 10),
)

# the game's guns that a converted gun can be built on, best first within a family.
# family: handgun (the first game's Handgun), rifle and smg (ClosedBoltWeapon by size), openbolt (OpenBoltReceiver),
# all self-loading, and pump (TubeFedShotgun), boltaction (BoltActionRifle), breakaction (BreakActionWeapon,
# Derringer), rollingblock (RollingBlock), and revolver (Revolver, SingleActionRevolver), chosen by caliber and size.
# modes: what its selector offers. lacks: roles of firearm.parts it has no part for, or has as another part (the G17's
# "hammer" is a striker that rides in the slide, its "safety" the trigger's blade): a first-game part of such a role
# stays on the frame. rails: its Picatinny or pistol rails by object name and place (top, under, left, right).
# The rails are known only for the guns whose structure was read: other guns get no rail points.
GUN_TEMPLATES = (
    dict(id="G17Gen3", family="handgun", size="pistol", calibers=["RoundType_9x19mmParabellum"],
         fit="RC_Magazine_GPistol_9mm_FullSize", modes=["semi"],
         lacks=["hammer", "safety", "selector", "bolt", "chargingHandle", "dustCover", "stock"],
         rails={"_RailMount": "under"}),
    dict(id="G22Gen3", family="handgun", size="pistol", calibers=["RoundType_40SW"], fit="RC_Magazine_GPistol_40SW_FullSize",
         modes=["semi"], lacks=["hammer", "safety", "selector", "bolt", "chargingHandle", "dustCover", "stock"]),
    dict(id="G31Gen3", family="handgun", size="pistol", calibers=["RoundType_357Sig"], fit="RC_Magazine_GPistol_40SW_FullSize",
         modes=["semi"], lacks=["hammer", "safety", "selector", "bolt", "chargingHandle", "dustCover", "stock"]),
    dict(id="M1911A1", family="handgun", size="pistol", calibers=["RoundType_45ACP"], fit="RC_Magazine_M1911",
         modes=["semi"], lacks=["selector", "bolt", "chargingHandle", "dustCover", "stock"]),
    dict(id="HPoint380", family="handgun", size="pistol", calibers=["RoundType_380ACP"], fit="RC_Magazine_HPoint380",
         modes=["semi"], lacks=["selector", "bolt", "chargingHandle", "dustCover", "stock"]),
    dict(id="PPC", family="handgun", size="pocket", calibers=["RoundType_32ACP"], fit="RC_Magazine_PPC",
         modes=["semi"], lacks=["selector", "bolt", "chargingHandle", "dustCover", "stock"]),
    dict(id="Vz61Skorpion", family="handgun", size="compact", calibers=["RoundType_32ACP"], fit="RC_Magazine_VZ61Skorpion",
         modes=["semi", "auto"], lacks=["bolt", "dustCover"]),
    dict(id="M4A1", family="rifle", size="carbine", calibers=["RoundType_556x45mm"], fit="RC_Magazine_STANAGM16",
         modes=["semi", "auto"], lacks=["barrel"],
         rails={"_TopRail": "top", "_HandguardRailTop": "top", "_HandguardRailBottom": "under",
                "_HandguardRailLeft": "left", "_HandguardRailRight": "right"}),
    dict(id="SCARL", family="rifle", size="carbine", calibers=["RoundType_556x45mm"], fit="RC_Magazine_STANAGM16",
         modes=["semi", "auto"], lacks=["barrel"]),
    dict(id="SCARH", family="rifle", size="fullsize", calibers=["RoundType_308Winchester", "RoundType_762x51mm"],
         fit="RC_Magazine_SCARH", modes=["semi", "auto"], lacks=["barrel"]),
    dict(id="AKM", family="rifle", size="fullsize", calibers=["RoundType_762x39mm"], fit="RC_Magazine_AK",
         modes=["semi", "auto"], lacks=["barrel", "dustCover", "slideStop"]),
    dict(id="AK74", family="rifle", size="fullsize", calibers=["RoundType_545x39mm"], fit="RC_Magazine_AK74",
         modes=["semi", "auto"], lacks=["barrel", "dustCover", "slideStop"]),
    dict(id="R1022Classic", family="rifle", size="carbine", calibers=["RoundType_22LR", "RoundType_22Short"],
         fit="RC_Magazine_R1022", modes=["semi"], lacks=["barrel", "chargingHandle", "dustCover", "selector"],
         rails={"_RailMount": "top"}),
    dict(id="S2000", family="rifle", size="carbine", calibers=["RoundType_9x19mmParabellum"],
         fit="RC_Magazine_GPistol_9mm_FullSize", modes=["semi"], lacks=["barrel", "dustCover", "selector"]),
    dict(id="USAS12", family="rifle", size="fullsize",
         calibers=["RoundType_12Gauge_2_75Inch", "RoundType_12Gauge_1_75Inch", "RoundType_12Gauge_Short"],
         fit="RC_Magazine_USAS12", modes=["semi", "auto"], lacks=["barrel"]),
    dict(id="Vz68Skorpion", family="smg", size="compact", calibers=["RoundType_9x19mmParabellum"],
         fit="RC_Magazine_VZ68Skorpion", modes=["semi", "auto"], lacks=["dustCover"]),
    dict(id="P90_USG", family="smg", size="compact", calibers=["RoundType_57x28mm"], fit="RC_Magazine_P90",
         modes=["semi", "auto"], lacks=["dustCover"]),
    dict(id="SterlingMk4", family="openbolt", size="compact", calibers=["RoundType_9x19mmParabellum"],
         fit="RC_Magazine_SterlingSMG", modes=["semi", "auto"], lacks=["slideStop", "dustCover", "hammer"]),
    # variants of the guns above, after them, so a tie goes to the plain gun
    dict(id="Modern1911", family="handgun", size="pistol", calibers=["RoundType_45ACP"], fit="RC_Magazine_M1911",
         modes=["semi"], lacks=["selector", "bolt", "chargingHandle", "dustCover", "stock"]),
    dict(id="HPoint380Tactical", family="handgun", size="pistol", calibers=["RoundType_380ACP"], fit="RC_Magazine_HPoint380",
         modes=["semi"], lacks=["selector", "bolt", "chargingHandle", "dustCover", "stock"]),
    dict(id="SCARL_CQC", family="rifle", size="carbine", calibers=["RoundType_556x45mm"], fit="RC_Magazine_STANAGM16",
         modes=["semi", "auto"], lacks=["barrel"]),
    dict(id="SCARH_CQC", family="rifle", size="carbine", calibers=["RoundType_308Winchester", "RoundType_762x51mm"],
         fit="RC_Magazine_SCARH", modes=["semi", "auto"], lacks=["barrel"]),
    dict(id="R1022Tactical", family="rifle", size="carbine", calibers=["RoundType_22LR", "RoundType_22Short"],
         fit="RC_Magazine_R1022", modes=["semi"], lacks=["barrel", "chargingHandle", "dustCover", "selector"]),
    dict(id="P90_Tactical", family="smg", size="compact", calibers=["RoundType_57x28mm"], fit="RC_Magazine_P90",
         modes=["semi", "auto"], lacks=["dustCover"]),
    dict(id="SterlingMk7", family="openbolt", size="pocket", calibers=["RoundType_9x19mmParabellum"],
         fit="RC_Magazine_SterlingSMG", modes=["semi", "auto"], lacks=["slideStop", "dustCover", "hammer"]),
    dict(id="SterlingMk5", family="openbolt", size="compact", calibers=["RoundType_9x19mmParabellum"],
         fit="RC_Magazine_SterlingSMG", modes=["semi", "auto"], lacks=["slideStop", "dustCover", "hammer"]),
    # self-loading guns the converter never chooses on its own: an author may name them with "template"
    dict(id="M1911A1Longflopper", family="other", size="fullsize", calibers=["RoundType_45ACP"], fit="RC_Magazine_M1911",
         modes=["semi"], lacks=["selector", "bolt", "chargingHandle", "dustCover", "stock"]),
    dict(id="Mod_GravityGun", family="other", size="fullsize",
         calibers=["RoundType_12Gauge_2_75Inch", "RoundType_12Gauge_1_75Inch", "RoundType_12Gauge_Short"],
         fit="RC_Magazine_USAS12", modes=["semi", "auto"], lacks=["barrel"]),
    # guns that do not load themselves: the converter chooses one of these for a first-game gun of the same action
    # (FIRST_GUN_CLASSES), by its caliber and size. A pump gun is a self-loading gun worked by its fore-end
    dict(id="Model37", family="pump", size="fullsize", calibers=["RoundType_12Gauge_2_75Inch"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="Model37_Extended", family="pump", size="fullsize", calibers=["RoundType_12Gauge_2_75Inch"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="Model37_Stakeout", family="pump", size="fullsize", calibers=["RoundType_12Gauge_2_75Inch"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="M24A1", family="boltaction", size="fullsize", calibers=["RoundType_308Winchester", "RoundType_762x51mm"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="M24A2", family="boltaction", size="fullsize", calibers=["RoundType_308Winchester", "RoundType_762x51mm"],
         fit="RC_Magazine_M24A2", modes=["semi"], lacks=[]),
    dict(id="Mosin9130", family="boltaction", size="fullsize", calibers=["RoundType_762x54mmR"], fit=None, modes=["semi"], lacks=[]),
    dict(id="ThrowbackSingleShotgun_12Gauge", family="breakaction", size="fullsize",
         calibers=["RoundType_12Gauge_2_75Inch", "RoundType_12Gauge_1_75Inch", "RoundType_12Gauge_3Inch", "RoundType_12Gauge_3_5Inch", "RoundType_12Gauge_Short"], fit=None, modes=["semi"], lacks=[]),
    dict(id="CoachGun12g", family="breakaction", size="carbine",
         calibers=["RoundType_12Gauge_2_75Inch", "RoundType_12Gauge_1_75Inch", "RoundType_12Gauge_3Inch", "RoundType_12Gauge_3_5Inch", "RoundType_12Gauge_Short"], fit=None, modes=["semi"], lacks=[]),
    dict(id="ThrowbackSingleShotgun_20Gauge", family="breakaction", size="fullsize", calibers=["RoundType_20Gauge_2_75Inch"],
         fit=None, modes=["semi"], lacks=[]),
    dict(id="ContenderG2", family="breakaction", size="pistol", calibers=["RoundType_45-70Govt"], fit=None, modes=["semi"], lacks=[]),
    dict(id="ContenderG2_223", family="breakaction", size="pistol", calibers=["RoundType_556x45mm"], fit=None, modes=["semi"], lacks=[]),
    dict(id="ContenderG2_22LR", family="breakaction", size="pistol", calibers=["RoundType_22LR"], fit=None, modes=["semi"], lacks=[]),
    dict(id="Model6Derringer", family="breakaction", size="pocket", calibers=["RoundType_357Magnum", "RoundType_38Special"],
         fit=None, modes=["semi"], lacks=[]),
    dict(id="DoubleDownDerringer", family="breakaction", size="pocket", calibers=["RoundType_9x19mmParabellum"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="RollingBlockRifle8x50", family="rollingblock", size="fullsize", calibers=["RoundType_8x50mmR"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="RollingBlockCreedmoor", family="rollingblock", size="fullsize", calibers=["RoundType_45-70Govt"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="RollingBlock1867Pistol", family="rollingblock", size="pistol", calibers=["RoundType_50RemingtonBlackPowder"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="PythonRevolver", family="revolver", size="pistol", calibers=["RoundType_357Magnum", "RoundType_38Special"], fit=None,
         modes=["semi"], lacks=[]),
    dict(id="Model442Revolver", family="revolver", size="pocket", calibers=["RoundType_38Special"], fit=None, modes=["semi"], lacks=[]),
)
# the roles each template gun has a part for that is drawn and moves as a first-game part of that role does: a
# hammer that is a striker inside the slide, or a safety that is the trigger's blade, does not count. Without
# a sheet of the gun (--sheets), the converter prefers a template that has every role a gun's parts need.
GUN_ROLES = {
    "AK74": ["bolt", "hammer", "magazineCatch", "recoilSpring", "selector", "slide", "stock", "trigger"],
    "AKM": ["bolt", "hammer", "magazineCatch", "recoilSpring", "selector", "slide", "stock", "trigger"],
    "G17Gen3": ["barrel", "extractor", "magazineCatch", "recoilSpring", "slide", "slideStop", "trigger"],
    "G22Gen3": ["barrel", "extractor", "magazineCatch", "recoilSpring", "slide", "slideStop", "trigger"],
    "G31Gen3": ["barrel", "extractor", "magazineCatch", "recoilSpring", "slide", "slideStop", "trigger"],
    "HPoint380": ["magazineCatch", "safety", "selector", "slide", "slideStop", "trigger"],
    "HPoint380Tactical": ["magazineCatch", "safety", "selector", "slide", "slideStop", "trigger"],
    "M1911A1": ["barrel", "hammer", "magazineCatch", "safety", "selector", "slide", "slideStop", "trigger"],
    "M1911A1Longflopper": ["barrel", "hammer", "magazineCatch", "safety", "selector", "slide", "slideStop", "trigger"],
    "M4A1": ["bolt", "chargingHandle", "dustCover", "hammer", "magazineCatch", "selector", "slide", "slideStop", "stock", "trigger"],
    "Mod_GravityGun": ["stock"],
    "Model37": ["bolt", "hammer", "safety", "selector", "slide", "stock", "trigger"],
    "Model37_Extended": ["bolt", "hammer", "safety", "selector", "slide", "stock", "trigger"],
    "Model37_Stakeout": ["bolt", "hammer", "safety", "selector", "slide", "trigger"],
    "Modern1911": ["barrel", "hammer", "magazineCatch", "safety", "selector", "slide", "slideStop", "trigger"],
    "P90_Tactical": ["chargingHandle", "magazineCatch", "selector", "slide", "stock", "trigger"],
    "P90_USG": ["chargingHandle", "magazineCatch", "selector", "slide", "stock", "trigger"],
    "PPC": ["hammer", "magazineCatch", "safety", "selector", "slide", "trigger"],
    "R1022Classic": ["magazineCatch", "safety", "selector", "slide", "slideStop", "stock", "trigger"],
    "R1022Tactical": ["magazineCatch", "safety", "selector", "slide", "slideStop", "stock", "trigger"],
    "S2000": ["magazineCatch", "safety", "selector", "slide", "stock", "trigger"],
    "SCARH": ["bolt", "hammer", "magazineCatch", "recoilSpring", "selector", "slide", "slideStop", "stock", "trigger"],
    "SCARH_CQC": ["bolt", "hammer", "magazineCatch", "recoilSpring", "selector", "slide", "slideStop", "stock", "trigger"],
    "SCARL": ["bolt", "hammer", "magazineCatch", "recoilSpring", "selector", "slide", "slideStop", "stock", "trigger"],
    "SCARL_CQC": ["bolt", "hammer", "magazineCatch", "recoilSpring", "selector", "slide", "slideStop", "stock", "trigger"],
    "SterlingMk4": ["magazineCatch", "recoilSpring", "selector", "slide", "stock", "trigger"],
    "SterlingMk5": ["magazineCatch", "recoilSpring", "selector", "slide", "stock", "trigger"],
    "SterlingMk7": ["magazineCatch", "recoilSpring", "selector", "slide", "trigger"],
    "USAS12": ["bolt", "chargingHandle", "dustCover", "magazineCatch", "selector", "slide", "stock", "trigger"],
    "Vz61Skorpion": ["magazineCatch", "selector", "slide", "slideStop", "stock", "trigger"],
    "Vz68Skorpion": ["magazineCatch", "selector", "slide", "slideStop", "stock", "trigger"],
}

# every role of firearm.parts
ROLES_ALL = ("frame", "slide", "bolt", "barrel", "trigger", "hammer", "safety", "selector", "slideStop", "magazineCatch",
             "chargingHandle", "dustCover", "stock", "recoilSpring", "extractor")
# families the converter chooses a template from on its own
AUTO_FAMILIES = ("handgun", "rifle", "smg", "openbolt")

# the first game's gun classes: -> (family, its action in words). These convert. Any other gun class is listed as not
# converted with ACTIONS_NOT_CONVERTED's words, or "its action". The classes of an action the game has no gun of, or
# that TubeKit does not build on, are in ACTIONS_NOT_CONVERTED. A converted gun of an action that does not load itself
# gets its look, its points, its caliber, and a template of its action, and its moving parts are bound by hand: the
# first game's references for them are not read.
FIRST_GUN_CLASSES = {
    "Handgun": ("handgun", "a handgun with a slide"),
    "ClosedBoltWeapon": ("closedbolt", "a closed-bolt gun"),
    "OpenBoltReceiver": ("openbolt", "an open-bolt gun"),
    "TubeFedShotgun": ("pump", "a pump gun"),
    "BoltActionRifle": ("boltaction", "a bolt action"),
    "BreakActionWeapon": ("breakaction", "a break action"),
    "Derringer": ("breakaction", "a derringer"),
    "RollingBlock": ("rollingblock", "a rolling block"),
    "Revolver": ("revolver", "a revolver"),
    "SingleActionRevolver": ("revolver", "a single-action revolver"),
}
# the families of the guns that do not load themselves, and the roles a hand binds on each
MANUAL_FAMILIES = {
    "pump": "the fore-end (slide)",
    "boltaction": "the bolt and its handle (bolt, boltHandle)",
    "breakaction": "the barrels and the top lever (barrel, latch)",
    "rollingblock": "the breech block and the hammer (breechBlock, hammer)",
    "revolver": "the cylinder, the crane, and the hammer (cylinder, crane, hammer)",
}
# the game has no gun of these actions to build on, or TubeKit does not build on its gun of that action
NO_TEMPLATE = {"LeverActionFirearm", "FallingBlockWeapon", "RevolvingShotgun", "BAP"}
ACTIONS_NOT_CONVERTED = {
    "LeverActionFirearm": "a lever action",
    "FallingBlockWeapon": "a falling block",
    "BAP": "a bolt action", "RevolvingShotgun": "a revolving shotgun", "Flaregun": "a flare gun",
    "SimpleLauncher": "a launcher", "RPG7": "a launcher", "M72": "a launcher", "FlameThrower": "a flamethrower",
    "Minigun": "a minigun", "Airgun": "an air gun", "LAPD2019": "a novelty gun", "GrappleGun": "a novelty gun",
}
# FVRObject.OTagFirearmSize -> size words; the fire mode numbers of each gun class -> semi, auto, burst, or safe
FIRST_SIZES = {1: "pocket", 2: "pistol", 3: "compact", 4: "carbine", 5: "fullsize", 6: "fullsize", 7: "fullsize"}
FIRE_MODES = {
    "Handgun": {1: "semi", 2: "auto", 3: "safe", 4: "burst"},
    "ClosedBoltWeapon": {0: "safe", 1: "semi", 2: "burst", 3: "auto", 4: "burst"},
    "OpenBoltReceiver": {0: "safe", 1: "semi", 2: "auto", 3: "burst", 4: "burst"},
}

# Where the hand holds a gun. The first game keeps the place of the hand's controller (its hold point), the game keeps
# the place of the hand itself (its main grip). The step from one to the other, in the first game's hold point's own
# frame: measured on guns both games have (a G17 for handguns, an M4A1 for long guns), each pair lined up at the case
# head of its chambered round, where the converter puts the action point (the round's length from the game's round
# sheets). pos in meters, rot a quaternion [x, y, z, w]. A recipe can copy the hold point as it is instead.
GRIP_FROM_FIRST_GAME = {
    "handgun": {"pos": [0.0, -0.0429, -0.0404], "rot": [0.6789, 0.0, 0.0, 0.7343]},
    "long": {"pos": [0.0, -0.0251, -0.0954], "rot": [0.5894, 0.0, 0.0, 0.8079]},
}
# The first game's hold points are no rule for a handgun's grip: measured on 92 of its own handguns, the step above
# puts the hand anywhere from 63 mm behind the chambered round's case head to 7 mm ahead of it (the middle 80 percent),
# and on 27 of them more than 20 mm ahead of the magazine, on 18 more than 35 mm, under the barrel. The magazine runs
# inside the grip, so the hand is placed on the magazine's line: the place on the line from the magazine eject point to
# the magazine mount (or along the mount's up) that is "below" meters under the case head, moved "ahead" meters along
# the bore, as the sheet of the game's G17Gen3 has its grip against its well (the M1911A1's: 74.6 mm under, 3.3 mm
# behind). On the first game's handguns that place is 25 to 49 mm behind the case head (the middle 80 percent). It is
# used when the step puts the hand more than "slack" meters ahead of it, where no hand holds a handgun
GRIP_ON_MAGAZINE = {"below": 0.0701, "ahead": 0.0038, "slack": 0.02}
# A handgun's main grip turns as its template's (from the template's sheet). Without the sheet: this many degrees down
# from the bore. The game's own handguns hold between 20 and 24 (the G17 family 24, the M1911 family 22), while the
# first game's hold points with the step above spread 7 degrees either way
HANDGUN_GRIP_TURN = 22.0

# A converted gun's own sounds: each sound of the first game's audio set (FVRFirearmAudioSet, its field) -> the words
# Hand Work uses, the kind of the game's sound set that plays it on the template (as its template sheet's sounds name
# it, with ":safety" or ":selector" telling a safety's selector sound from a fire selector's), and that sound set's
# fields it replaces. The first game plays one sound where the game tells loaded from empty, or chambering from not:
# the one sound replaces each. A magazine's sounds are its magazine template's (AudioProfileMagazine and
# AudioProfileMagazineRoundInsertion). The game plays the magazine going in before it seats, and a round touching the
# lips before it goes in: only the seat and the going in are replaced
FIRST_GUN_SOUNDS = [
    ("Shots_Main", "the shot", "AudioProfileGunShot", ["shots"]),
    ("Shots_Suppressed", "the suppressed shot", "AudioProfileGunShot", ["shotsSuppressed"]),
    ("BoltSlideBack", "the slide or bolt going back", "AudioProfileGunReceiver",
     ["boltSlideBackEmpty", "boltSlideBackExtracting", "boltSlideBackEmptyLoadedMagazine", "boltSlideBackExtractingLoadedMagazine"]),
    ("BoltSlideForward", "the slide or bolt going forward", "AudioProfileGunReceiver",
     ["boltSlideForwardEmpty", "boltSlideForwardChambering"]),
    ("BoltSlideBackLocked", "the slide or bolt locking back", "AudioProfileGunReceiver", ["boltSlideHitBoltCatch"]),
    ("CatchOnSear", "the bolt catching on the sear", "AudioProfileGunReceiver", ["boltSlideCatchOnSear"]),
    ("HammerHit", "the hammer falling", "AudioProfileGunHammer", ["drop", "dropEmpty"]),
    ("TriggerReset", "the trigger resetting", "AudioProfileGunTrigger", ["reset"]),
    ("Safety", "the safety", "AudioProfileGunSelector:safety", ["forward", "back"]),
    ("FireSelector", "the fire selector", "AudioProfileGunSelector:selector", ["forward", "back"]),
    ("HandleBack", "the charging handle going back", "AudioProfileGunChargingHandle", ["back"]),
    ("HandleForward", "the charging handle going forward", "AudioProfileGunChargingHandle", ["forward"]),
    ("MagazineIn", "the magazine seating", "AudioProfileMagazine", ["magazineSeatEmpty", "magazineSeatLoaded"]),
    ("MagazineOut", "the magazine coming out", "AudioProfileMagazine", ["magazineReleaseEmpty", "magazineReleaseLoaded"]),
    ("MagazineInsertRound", "a round going into the magazine", "AudioProfileMagazineRoundInsertion",
     ["cartridgeLoadFirstInsert", "cartridgeLoadOneThirdInsert", "cartridgeLoadTwoThirdsInsert",
      "cartridgeLoadThreeThirdsInsert", "cartridgeLoadLastInsert"]),
    ("MagazineEjectRound", "a round coming out of the magazine", "AudioProfileMagazineRoundInsertion",
     ["cartridgeUnloadFirst", "cartridgeUnloadOneThird", "cartridgeUnloadTwoThirds", "cartridgeUnloadThreeThirds",
      "cartridgeUnloadLast"]),
]
# the game's sound sets a converted gun's sounds can replace, in the words Hand Work uses for the template's own
SOUND_SET_WORDS = {"AudioProfileGunShot": "shot", "AudioProfileGunReceiver": "slide or bolt", "AudioProfileGunHammer": "hammer",
                   "AudioProfileGunTrigger": "trigger", "AudioProfileGunSelector": "safety or selector",
                   "AudioProfileGunChargingHandle": "charging handle", "AudioProfileMagazine": "magazine",
                   "AudioProfileMagazineRoundInsertion": "rounds in the magazine"}


def first_caliber(number):
    """(the first game's name or None, the game's caliber ID or None) for a FireArmRoundType number"""
    return FIRST_CALIBERS.get(number, (None, None))


def nearest_caliber(diameter_mm, case_mm, head_mm=None, with_rounds=False):
    """(the game's caliber nearest a bullet diameter, a case length, and a case head diameter, its distance) or
    (None, None). The distance is the sum of the three relative differences (a size not measured counts 0.5).
    with_rounds: only calibers that have a round in ROUND_TEMPLATES"""
    best = (None, None)
    if not diameter_mm or diameter_mm <= 0:
        return best
    for cid, (d, length, head) in CALIBER_SIZES.items():
        if with_rounds and cid not in ROUND_TEMPLATES:
            continue
        dist = abs(d - diameter_mm) / d
        dist += abs(length - case_mm) / length if case_mm and case_mm > 0 else 0.5
        dist += abs(head - head_mm) / head if head_mm and head_mm > 0 else 0.5
        if best[1] is None or dist < best[1] - 1e-9:
            best = (cid, dist)
    return best


def magazine_for_fit(fit, capacity):
    """the game magazine of a fit nearest a capacity, or None"""
    rows = [r for r in FIT_MAGAZINES if r[0] == fit]
    if not rows:
        return None
    return min(rows, key=lambda r: (abs(r[2] - (capacity or r[2])), -r[2]))[1]


def gun_template(tid):
    """the GUN_TEMPLATES row of a game gun, or None"""
    return next((g for g in GUN_TEMPLATES if g["id"] == tid), None)


def fit_of_magazine(mid):
    """the fit of a game magazine in FIT_MAGAZINES, or None"""
    return next((r[0] for r in FIT_MAGAZINES if r[1] == mid), None)


# ----------------------------------------------------------------------------- the author's content listing
def _short(cid):
    """a content ID's last part: extref://footlong.base/RoundType_9x19mmParabellum -> RoundType_9x19mmParabellum"""
    return cid.rsplit("/", 1)[-1] if isinstance(cid, str) else cid


class Catalog:
    """the game's guns, magazines, and rounds the converter chooses from: the tables above, or, when the author gives
    the content listing of their own game (tubekit.py content), the listing's, so a game update needs no new table.

    With a listing: only guns the listing marks as templates can be chosen, their calibers and fits are the listing's,
    a gun the tables do not know gets a row of its own (chosen only when an author names it), magazines are the
    listing's by fit and capacity, and a caliber's round is one the listing has."""

    def __init__(self, listing=None):
        self.listing = listing
        self.notes = []
        self.rows = [dict(g) for g in GUN_TEMPLATES]
        self.mags = list(FIT_MAGAZINES)
        self.rounds = dict(ROUND_TEMPLATES)
        if listing:
            self._from_listing(listing)

    @staticmethod
    def load(path):
        """(a content listing's data, None) or (None, why) from a folder that holds content.json, or the file"""
        import json
        import os
        p = os.path.join(path, "content.json") if os.path.isdir(path) else path
        try:
            with open(p, encoding="utf-8") as fh:
                d = json.load(fh)
        except (OSError, ValueError) as e:
            return None, f"the content listing {os.path.basename(p)} could not be read ({e})"
        if not isinstance(d, dict) or d.get("kind") != "tubekit-content" or not isinstance(d.get("kinds"), dict):
            return None, f"{os.path.basename(p)} is not a TubeKit content listing"
        if not d.get("complete", True):
            return None, f"the content listing {os.path.basename(p)} was not finished"
        return d, None

    def _from_listing(self, d):
        items = [i for i in d["kinds"].get("items") or [] if isinstance(i, dict)]
        guns = {_short(i["id"]): i for i in items if i.get("kind") == "firearm" and i.get("id")}
        if not any("template" in g for g in guns.values()):
            self.notes.append("the content listing is older than this converter: it does not say which guns can be "
                              "templates, so the tables are used for that")
        else:
            known = {r["id"] for r in self.rows}
            keep = []
            for r in self.rows:
                g = guns.get(r["id"])
                if g is None or not g.get("template"):
                    self.notes.append(f"{r['id']} is not a template in your game's listing, so it is not chosen")
                    continue
                if g.get("calibers"):
                    r["calibers"] = [_short(c) for c in g["calibers"]]
                if g.get("fits") is not None:
                    r["fit"] = _short(g["fits"][0]) if g["fits"] else None
                keep.append(r)
            for gid, g in sorted(guns.items()):
                if g.get("template") and gid not in known:
                    keep.append(dict(id=gid, family="other", size=None, calibers=[_short(c) for c in g.get("calibers") or []],
                                     fit=_short((g.get("fits") or [None])[0]), modes=["semi"], lacks=[]))
                    self.notes.append(f"{gid} is a template in your game's listing that the tables do not know: it is "
                                      "chosen only when you name it")
            self.rows = keep
        mags = [(_short(i.get("fit")), _short(i["id"]), i.get("capacity")) for i in items
                if i.get("kind") == "magazine" and i.get("fit") and isinstance(i.get("capacity"), int)]
        if mags:
            self.mags = mags
        cals = {_short(c["id"]): [_short(r) for r in c.get("rounds") or []] for c in d["kinds"].get("calibers") or []
                if isinstance(c, dict) and c.get("id")}
        if cals:
            for cal in list(self.rounds):
                if self.rounds[cal] not in cals.get(cal, []):
                    if cals.get(cal):
                        self.rounds[cal] = cals[cal][0]
                    else:
                        del self.rounds[cal]
            for cal, rs in cals.items():
                if rs and cal not in self.rounds:
                    self.rounds[cal] = rs[0]

    def gun(self, tid):
        return next((g for g in self.rows if g["id"] == tid), None)

    def magazine_for_fit(self, fit, capacity):
        rows = [r for r in self.mags if r[0] == fit]
        if not rows:
            return None
        return min(rows, key=lambda r: (abs(r[2] - (capacity or r[2])), -r[2]))[1]

    def fit_of_magazine(self, mid):
        return next((r[0] for r in self.mags if r[1] == mid), None)

    def round_for(self, caliber):
        return self.rounds.get(caliber)

    def caliber_of_round(self, rid):
        return next((c for c, r in self.rounds.items() if r == rid), None)

    def nearest(self, diameter_mm, case_mm, head_mm=None, with_rounds=False):
        """nearest_caliber, with_rounds counting the rounds this catalog has"""
        best = (None, None)
        for cid in CALIBER_SIZES:
            if with_rounds and cid not in self.rounds:
                continue
            got = _distance(cid, diameter_mm, case_mm, head_mm)
            if got is not None and (best[1] is None or got < best[1] - 1e-9):
                best = (cid, got)
        return best


def _distance(cid, diameter_mm, case_mm, head_mm):
    if not diameter_mm or diameter_mm <= 0:
        return None
    d, length, head = CALIBER_SIZES[cid]
    dist = abs(d - diameter_mm) / d
    dist += abs(length - case_mm) / length if case_mm and case_mm > 0 else 0.5
    dist += abs(head - head_mm) / head if head_mm and head_mm > 0 else 0.5
    return dist
