# fase3_bake_tiles.py - Casa en el bosque (Fase 3)
# Hornea mapas Normal y AO repetibles (tileables) para los materiales del kit modular.
#
# High-poly: malla de 2 x 2 m (512 x 512 subdivisiones) desplazada por la luminancia del albedo
#            (las juntas oscuras quedan hundidas) y suavizada para quitar el escalonado del pixel art.
# Low-poly : plano de 2 x 2 m con UV 0-1. Como el kit usa UVs a escala de mundo de 0,5 UV/m,
#            1 unidad UV = 2 m, asi que los mapas encajan con el albedo con tiling 1.
# El horneado se hace en una escena temporal "BAKE_TMP" para que nada del kit tape los rayos de AO.
#
# Uso (consola de Blender o MCP):
#     exec(open(r".../Tools/Blender/fase3_bake_tiles.py", encoding="utf-8").read())
#     bake_tile("WoodWall")            # o bake_all()

import bpy, os, time

PROJ = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", "..", "..", ".."))
OUT = os.path.join(PROJ, "Assets", "_Project", "Art", "Textures", "Baked")
RES = 512
# profundidad de desplazamiento (m por unidad de luminancia) por material
DEPTH = {"WoodWall": 0.08, "WoodFloor": 0.07, "WoodDark": 0.08, "Stone": 0.05, "RoofTile": 0.06}


def _img(name, noncolor):
    im = bpy.data.images.get(name)
    if im:
        bpy.data.images.remove(im)
    im = bpy.data.images.new(name, RES, RES, alpha=False)
    im.colorspace_settings.name = 'Non-Color' if noncolor else 'sRGB'
    return im


def _bake_scene():
    sc = bpy.data.scenes.get("BAKE_TMP") or bpy.data.scenes.new("BAKE_TMP")
    sc.render.engine = 'CYCLES'
    try:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type = 'METAL'
        prefs.get_devices()
        for d in prefs.devices:
            d.use = True
        sc.cycles.device = 'GPU'
    except Exception:
        sc.cycles.device = 'CPU'
    sc.cycles.use_denoising = False
    if sc.world is None:
        sc.world = bpy.data.worlds.get("BAKE_World") or bpy.data.worlds.new("BAKE_World")
    b = sc.render.bake
    b.use_selected_to_active = True
    b.cage_extrusion = 0.2
    b.max_ray_distance = 0.4
    b.margin = 0
    b.normal_space = 'TANGENT'
    sc.world.light_settings.distance = 0.025  # distancia de AO (m): del orden de la profundidad de las juntas
    return sc


def bake_tile(key):
    t0 = time.time()
    hp_col = bpy.data.collections["HIGHPOLY"]
    sc = _bake_scene()
    for o in list(sc.collection.objects):
        sc.collection.objects.unlink(o)

    for n in ("HP_Tile_" + key, "LP_Tile_" + key):
        o = bpy.data.objects.get(n)
        if o:
            bpy.data.objects.remove(o, do_unlink=True)

    # high poly
    me = bpy.data.meshes.new("HP_Tile_" + key)
    hp = bpy.data.objects.new("HP_Tile_" + key, me)
    import bmesh
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")   # calc_uvs necesita la capa UV creada de antemano
    bmesh.ops.create_grid(bm, x_segments=512, y_segments=512, size=1.0, calc_uvs=True)
    bm.to_mesh(me)
    bm.free()
    tex = bpy.data.textures.get("TX_H_" + key) or bpy.data.textures.new("TX_H_" + key, 'IMAGE')
    tex.image = bpy.data.images["T_" + key]
    tex.use_interpolation = True
    tex.extension = 'REPEAT'
    d = hp.modifiers.new("Height", 'DISPLACE')
    d.texture = tex
    d.texture_coords = 'UV'
    d.direction = 'NORMAL'
    d.strength = DEPTH[key]
    d.mid_level = 0.5
    s = hp.modifiers.new("Suavizado", 'SMOOTH')
    s.factor = 0.6
    s.iterations = 4

    # low poly
    me2 = bpy.data.meshes.new("LP_Tile_" + key)
    lp = bpy.data.objects.new("LP_Tile_" + key, me2)
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=1.0, calc_uvs=True)
    bm.to_mesh(me2)
    bm.free()

    mat = bpy.data.materials.get("BAKE_" + key) or bpy.data.materials.new("BAKE_" + key)
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        if n.type == 'TEX_IMAGE':
            nt.nodes.remove(n)
    node = nt.nodes.new('ShaderNodeTexImage')
    for o in (hp, lp):
        o.data.materials.append(mat)
        hp_col.objects.link(o)          # se guardan en HIGHPOLY (excluida del View Layer de la escena principal)
        sc.collection.objects.link(o)   # y se hornean en la escena temporal

    win = bpy.context.window
    old_scene = win.scene
    win.scene = sc
    try:
        vl = sc.view_layers[0]
        for kind, ptype, samples in (("N", 'NORMAL', 1), ("AO", 'AO', 128)):
            img = _img("T_%s_%s" % (key, kind), True)
            node.image = img
            nt.nodes.active = node
            sc.cycles.samples = samples
            for o in sc.objects:
                o.select_set(False)
            hp.select_set(True)
            lp.select_set(True)
            vl.objects.active = lp
            bpy.ops.object.bake(type=ptype)
            img.filepath_raw = os.path.join(OUT, "T_%s_%s.png" % (key, kind))
            img.file_format = 'PNG'
            img.save()
    finally:
        win.scene = old_scene
    return {"tile": key, "segundos": round(time.time() - t0, 1)}


def bake_all():
    os.makedirs(OUT, exist_ok=True)
    return [bake_tile(k) for k in DEPTH]


def cleanup_bake_scene():
    sc = bpy.data.scenes.get("BAKE_TMP")
    if sc:
        bpy.data.scenes.remove(sc)
