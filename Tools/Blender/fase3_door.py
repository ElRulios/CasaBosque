# fase3_door.py - Casa en el bosque (Fase 3)
# Puerta (asset interactivo): high-poly modelado, UV unica del low-poly y horneado de
# BaseColor / Normal / AO hacia la malla de juego.
#
#   HP_DoorLeaf : hoja maciza con 6 cuarterones (2 x 3) hundidos por Boolean en las dos caras,
#                 tableros con bisel en relieve dentro de cada hueco y canto biselado.
#   HP_DoorFrame: marco con bisel de 4 mm y 3 segmentos sobre la malla de juego.
#   SM_DoorLeaf / SM_DoorFrame: se re-desdoblan juntos (Smart UV + Pack) en un atlas 0-1 sin solapes,
#                 con densidad de texel uniforme, y pasan a usar el material M_Door.
#
# Uso:
#     exec(open(r".../Tools/Blender/fase3_door.py", encoding="utf-8").read())
#     build_highpoly(); unwrap_lowpoly(); bake_door()

import bpy, bmesh, os, math, time
from mathutils import Matrix, Vector

PROJ = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", "..", "..", ".."))
OUT = os.path.join(PROJ, "Assets", "_Project", "Art", "Textures", "Baked")
RES = 1024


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
    return sc


def _clear_scene(sc):
    for o in list(sc.collection.objects):
        sc.collection.objects.unlink(o)


def _box(bm, mn, mx):
    """Caja alineada a ejes en un bmesh."""
    r = bmesh.ops.create_cube(bm, size=1.0)
    c = (Vector(mn) + Vector(mx)) / 2
    s = Vector(mx) - Vector(mn)
    for v in r["verts"]:
        v.co = Vector((v.co.x * s.x, v.co.y * s.y, v.co.z * s.z)) + c
    return r


def _obj_from_bm(name, bm, coll):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    coll.objects.link(o)
    return o


def _apply_all(o, sc):
    """Convierte el objeto evaluado (con modificadores) en malla sin modificadores."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = o.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev, depsgraph=dg)
    old = o.data
    o.modifiers.clear()
    o.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)


def _hp_material():
    """Albedo para el horneado: T_WoodDark por proyeccion de caja en coordenadas de objeto,
    a la misma densidad que el kit (0,5 UV/m) y con la veta en vertical."""
    m = bpy.data.materials.get("BAKE_DoorHP") or bpy.data.materials.new("BAKE_DoorHP")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = (0.5, 0.5, 0.5)
    mp.inputs['Rotation'].default_value = (0, math.radians(90), 0)
    tx = nt.nodes.new('ShaderNodeTexImage')
    tx.image = bpy.data.images["T_WoodDark"]
    tx.projection = 'BOX'
    tx.projection_blend = 0.0
    tx.interpolation = 'Closest'
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    nt.links.new(mp.outputs['Vector'], tx.inputs['Vector'])
    nt.links.new(tx.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.7
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    return m


def build_highpoly():
    hp_col = bpy.data.collections["HIGHPOLY"]
    leaf = bpy.data.objects["SM_DoorLeaf"]
    frame = bpy.data.objects["SM_DoorFrame"]
    for n in ("HP_DoorLeaf", "HP_DoorFrame", "HP_DoorCutters"):
        o = bpy.data.objects.get(n)
        if o:
            bpy.data.objects.remove(o, do_unlink=True)

    sc = _bake_scene()
    _clear_scene(sc)
    win = bpy.context.window
    old_scene = win.scene
    win.scene = sc
    try:
        # --- hoja: dimensiones locales del low-poly (x 0..1.36, y 0..0.1, z 0.02..2.42)
        xs = [v.co.x for v in leaf.data.vertices]
        ys = [v.co.y for v in leaf.data.vertices]
        zs = [v.co.z for v in leaf.data.vertices]
        x0, x1, y0, y1, z0, z1 = min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)
        stile, rail, mid, gap = 0.14, 0.16, 0.12, 0.10       # largueros, travesanos, montante central, separacion
        depth, relief = 0.014, 0.008                          # hueco del cuarteron y relieve del tablero
        cols = [(x0 + stile, (x0 + x1) / 2 - mid / 2), ((x0 + x1) / 2 + mid / 2, x1 - stile)]
        hz = (z1 - z0 - 2 * rail - 2 * gap) / 3.0
        rows = [(z0 + rail + i * (hz + gap), z0 + rail + i * (hz + gap) + hz) for i in range(3)]

        bm = bmesh.new()
        _box(bm, (x0, y0, z0), (x1, y1, z1))
        slab = _obj_from_bm("HP_DoorLeaf", bm, sc.collection)
        bm = bmesh.new()
        for (ax, bx) in cols:
            for (az, bz) in rows:
                _box(bm, (ax, y0 - 0.05, az), (bx, y0 + depth, bz))     # cara frontal
                _box(bm, (ax, y1 - depth, az), (bx, y1 + 0.05, bz))     # cara trasera
        cut = _obj_from_bm("HP_DoorCutters", bm, sc.collection)
        b = slab.modifiers.new("Cuarterones", 'BOOLEAN')
        b.operation = 'DIFFERENCE'
        b.solver = 'EXACT'
        b.object = cut
        bv = slab.modifiers.new("Bisel", 'BEVEL')
        bv.width = 0.004
        bv.segments = 3
        bv.limit_method = 'ANGLE'
        _apply_all(slab, sc)
        bpy.data.objects.remove(cut, do_unlink=True)

        # tableros en relieve dentro de cada hueco (con bisel pronunciado = "raised panel")
        bm = bmesh.new()
        inset = 0.03
        for (ax, bx) in cols:
            for (az, bz) in rows:
                _box(bm, (ax + inset, y0 + depth - relief, az + inset), (bx - inset, y0 + depth, bz - inset))
                _box(bm, (ax + inset, y1 - depth, az + inset), (bx - inset, y1 - depth + relief, bz - inset))
        panels = _obj_from_bm("HP_DoorPanels", bm, sc.collection)
        bv = panels.modifiers.new("Bisel", 'BEVEL')
        bv.width = 0.02
        bv.segments = 4
        bv.limit_method = 'ANGLE'
        _apply_all(panels, sc)
        # unir tableros con la hoja
        bm = bmesh.new()
        bm.from_mesh(slab.data)
        bm.from_mesh(panels.data)
        bm.to_mesh(slab.data)
        bm.free()
        bpy.data.objects.remove(panels, do_unlink=True)
        slab.matrix_world = leaf.matrix_world.copy()

        # --- marco: malla de juego + bisel suave de 3 segmentos
        fr = bpy.data.objects.new("HP_DoorFrame", frame.data.copy())
        sc.collection.objects.link(fr)
        fr.matrix_world = frame.matrix_world.copy()
        bv = fr.modifiers.new("Bisel", 'BEVEL')
        bv.width = 0.004   # el canto frontal del marco mide 1 cm: un bisel de 1 cm se lo comia entero
        bv.segments = 3
        bv.limit_method = 'ANGLE'
        _apply_all(fr, sc)

        mat = _hp_material()
        for o in (slab, fr):
            o.data.materials.clear()
            o.data.materials.append(mat)
            for p in o.data.polygons:
                p.use_smooth = True
            hp_col.objects.link(o)
    finally:
        win.scene = old_scene
    return {"HP_DoorLeaf": len(slab.data.polygons), "HP_DoorFrame": len(fr.data.polygons)}


def unwrap_lowpoly():
    """UV unica para hoja + marco en un mismo atlas (Smart UV Project + Pack Islands)."""
    leaf = bpy.data.objects["SM_DoorLeaf"]
    frame = bpy.data.objects["SM_DoorFrame"]
    win = bpy.context.window
    area = max((a for a in win.screen.areas if a.type == 'VIEW_3D'), key=lambda a: a.width * a.height)
    region = next(r for r in area.regions if r.type == 'WINDOW')
    vl = bpy.context.view_layer
    for o in vl.objects:
        o.select_set(False)
    for o in (leaf, frame):
        o.hide_set(False)
        o.select_set(True)
    vl.objects.active = frame
    with bpy.context.temp_override(window=win, area=area, region=region,
                                   active_object=frame, selected_objects=[leaf, frame],
                                   selected_editable_objects=[leaf, frame]):
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        # 15 grados: cada grupo de caras coplanares es su propia isla -> proyeccion plana sin distorsion
        bpy.ops.uv.smart_project(angle_limit=math.radians(15), island_margin=0.0,
                                 area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
        bpy.ops.uv.select_all(action='SELECT')
        bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM', rotate=True, scale=True, margin=0.01)
        bpy.ops.object.mode_set(mode='OBJECT')
    return uv_report()


def uv_report():
    """Distorsion por cara: relacion entre area UV y area 3D (1.0 = densidad media) y estiramiento."""
    res = {}
    for n in ("SM_DoorLeaf", "SM_DoorFrame"):
        o = bpy.data.objects[n]
        bm = bmesh.new()
        bm.from_mesh(o.data)
        lay = bm.loops.layers.uv.active
        ratios, stretch, umin, umax = [], [], [1e9, 1e9], [-1e9, -1e9]
        for f in bm.faces:
            A = f.calc_area()
            uv = [l[lay].uv.copy() for l in f.loops]
            s = sum(uv[i].x * uv[(i + 1) % len(uv)].y - uv[(i + 1) % len(uv)].x * uv[i].y for i in range(len(uv)))
            if A > 1e-6:
                ratios.append(abs(s) / 2 / A)
            # estiramiento: largo de aristas en UV / largo 3D, normalizado
            e = []
            for i, l in enumerate(f.loops):
                L3 = (l.vert.co - f.loops[(i + 1) % len(f.loops)].vert.co).length
                L2 = (uv[i] - uv[(i + 1) % len(uv)]).length
                if L3 > 1e-5:
                    e.append(L2 / L3)
            if e:
                stretch.append(max(e) / max(min(e), 1e-9))
            for p in uv:
                umin = [min(umin[0], p.x), min(umin[1], p.y)]
                umax = [max(umax[0], p.x), max(umax[1], p.y)]
        bm.free()
        mean = sum(ratios) / len(ratios)
        res[n] = {"uv_bounds": [[round(umin[0], 3), round(umin[1], 3)], [round(umax[0], 3), round(umax[1], 3)]],
                  "densidad_rel_min_max": [round(min(ratios) / mean, 3), round(max(ratios) / mean, 3)],
                  "estiramiento_max": round(max(stretch), 3)}
    return res


def _lp_material():
    m = bpy.data.materials.get("M_Door") or bpy.data.materials.new("M_Door")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    imgs = {}
    for kind, nonc in (("BaseColor", False), ("N", True), ("AO", True)):
        name = "T_Door_" + kind
        im = bpy.data.images.get(name)
        if im is None:
            im = bpy.data.images.new(name, RES, RES, alpha=False)
        im.colorspace_settings.name = 'Non-Color' if nonc else 'sRGB'
        tx = nt.nodes.new('ShaderNodeTexImage')
        tx.name = kind
        tx.image = im
        imgs[kind] = tx
    nm = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(imgs["BaseColor"].outputs['Color'], bsdf.inputs['Base Color'])
    nt.links.new(imgs["N"].outputs['Color'], nm.inputs['Color'])
    nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    bsdf.inputs['Roughness'].default_value = 0.65
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    return m, imgs


def bake_door():
    t0 = time.time()
    os.makedirs(OUT, exist_ok=True)
    leaf = bpy.data.objects["SM_DoorLeaf"]
    frame = bpy.data.objects["SM_DoorFrame"]
    hpl = bpy.data.objects["HP_DoorLeaf"]
    hpf = bpy.data.objects["HP_DoorFrame"]
    mat, imgs = _lp_material()
    for o in (leaf, frame):
        o.data.materials.clear()
        o.data.materials.append(mat)

    sc = _bake_scene()
    _clear_scene(sc)
    for o in (leaf, frame, hpl, hpf):
        sc.collection.objects.link(o)
    b = sc.render.bake
    b.use_selected_to_active = True
    # jambas de 5 cm: la cage debe ser menor que medio espesor o los rayos atraviesan la pieza
    b.cage_extrusion = 0.012
    b.max_ray_distance = 0.03
    b.margin = 8
    b.margin_type = 'EXTEND'
    b.normal_space = 'TANGENT'
    sc.world.light_settings.distance = 0.15

    # el low-poly coincide con la cara exterior del high-poly: se oculta a los rayos para que
    # no tape los cuarterones hundidos en el AO (la oclusion la dan solo los high-poly)
    RAYS = ("visible_camera", "visible_diffuse", "visible_glossy", "visible_shadow",
            "visible_transmission", "visible_volume_scatter")
    saved = {o.name: [getattr(o, r) for r in RAYS] for o in (leaf, frame)}
    for o in (leaf, frame):
        for r in RAYS:
            setattr(o, r, False)

    win = bpy.context.window
    old_scene = win.scene
    win.scene = sc
    try:
        vl = sc.view_layers[0]
        jobs =(("BaseColor", 'DIFFUSE', 1), ("N", 'NORMAL', 1), ("AO", 'AO', 256))
        for kind, ptype, samples in jobs:
            node = imgs[kind]
            mat.node_tree.nodes.active = node
            sc.cycles.samples = samples
            b.use_pass_direct = False
            b.use_pass_indirect = False
            b.use_pass_color = True
            for i, (lp, hp, cage) in enumerate(((leaf, hpl, 0.012), (frame, hpf, 0.02))):
                b.use_clear = (i == 0)
                b.cage_extrusion = cage
                b.max_ray_distance = cage * 2.5
                # cada pieza se hornea aislada: la puerta se abre, asi que el AO no debe
                # incluir la sombra de la hoja sobre el marco ni la del marco sobre los cantos
                _clear_scene(sc)
                sc.collection.objects.link(lp)
                sc.collection.objects.link(hp)
                for o in sc.objects:
                    o.select_set(False)
                lp.select_set(True)
                hp.select_set(True)
                vl.objects.active = lp
                bpy.ops.object.bake(type=ptype)
            node.image.filepath_raw = os.path.join(OUT, "T_Door_%s.png" % kind)
            node.image.file_format = 'PNG'
            node.image.save()
    finally:
        win.scene = old_scene
        for o in (leaf, frame):
            for r, v in zip(RAYS, saved[o.name]):
                setattr(o, r, v)
        for o in (leaf, frame, hpl, hpf):
            if o.name in sc.collection.objects:
                sc.collection.objects.unlink(o)
    return {"segundos": round(time.time() - t0, 1), "archivos": ["T_Door_%s.png" % k for k in ("BaseColor", "N", "AO")]}
