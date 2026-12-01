# fase5_props.py - Casa en el bosque (vida en el interior)
# Modela los props nuevos (low-poly) y genera sus texturas pixel art de 64x64:
#   chimenea + lenos, olla, quemadores, grifos, alcachofa de ducha, pantalla de TV,
#   objetos inspeccionables (taza, jarron con flores, libro, marco con foto), notas,
#   decoracion (alfombra, cuadro, estanteria, maceta, platos, toalla, reloj de pared con agujas).
# Convenciones del kit: origen en la base, frente hacia -Y de Blender (= +Z en Unity), metros.
# UV: materiales "de kit" en caja a escala de mundo (0,5 UV/m); materiales "imagen"
# (papel, cuadro, foto, alfombra, esfera del reloj...) ajustados 0-1 a su cara.
#
# Uso (consola de Blender o MCP):
#     exec(open(r".../Tools/Blender/fase5_props.py", encoding="utf-8").read()); build_all()

import bpy, bmesh, os
import numpy as np
from math import pi

PROJ = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", "..", "..", ".."))
TEX = os.path.join(PROJ, "Assets", "_Project", "Art", "Textures")
ROW_Y = -26.0

# ------------------------------------------------------------------ texturas pixel art
def _save(name, px):
    h, w = px.shape[:2]
    rgba = np.concatenate([px[::-1] / 255.0, np.ones((h, w, 1))], axis=2)   # fila 0 = arriba
    im = bpy.data.images.get(name) or bpy.data.images.new(name, w, h, alpha=False)
    im.scale(w, h)
    im.pixels[:] = rgba.ravel()
    im.filepath_raw = os.path.join(TEX, name + ".png")
    im.file_format = 'PNG'
    im.save()
    im.filepath = "//../Textures/" + name + ".png"
    return im

def _noise(rng, s=64):
    return rng.random((s, s))

def tex_paper():
    rng = np.random.default_rng(1)
    px = np.zeros((64, 64, 3)) + [232, 222, 194]
    px += (_noise(rng)[..., None] - 0.5) * 14
    for y in range(12, 60, 5):                       # renglones escritos
        x0, x1 = 6, 58 - int(rng.integers(0, 18))
        for x in range(x0, x1):
            if rng.random() < 0.75: px[y, x] = [70, 58, 48]
    px[4:8, 6:30] = [70, 58, 48]                     # titulo
    return px

def tex_painting():
    px = np.zeros((64, 64, 3))
    for y in range(64):                              # cielo de atardecer
        t = y / 40.0
        px[y, :] = np.array([250, 190, 120]) * (1 - min(t, 1)) + np.array([120, 150, 200]) * min(t, 1) if y < 40 else [0, 0, 0]
    px[:40] = px[:40][::-1]
    yy, xx = np.mgrid[0:64, 0:64]
    px[((xx - 44) ** 2 + (yy - 26) ** 2) < 30] = [255, 225, 150]                     # sol
    hill = 40 - (6 * np.sin(xx / 64 * 2 * pi) + 4 * np.sin(xx / 64 * 6 * pi)).astype(int)
    px[yy >= hill] = [70, 110, 60]
    px[yy >= 52] = [56, 92, 50]
    for cx in (8, 16, 22, 56):                       # pinos
        for k in range(10):
            px[44 - 10 + k, max(0, cx - k // 2):cx + k // 2 + 1] = [30, 66, 40]
    px[30:40, 34:42] = [140, 90, 60]; px[26:30, 33:43] = [180, 80, 60]   # casita
    return px

def tex_photo():
    px = np.zeros((64, 64, 3)) + [196, 182, 150]     # sepia
    yy, xx = np.mgrid[0:64, 0:64]
    px[yy > 44] = [150, 132, 100]
    px[18:44, 8:36] = [128, 96, 72]; px[12:18, 6:38] = [110, 70, 56]     # casa
    px[30:44, 18:24] = [80, 60, 46]                                      # puerta
    for cx, h in ((44, 22), (54, 16)):                                   # abuelo y nina
        px[44 - h:44, cx - 3:cx + 3] = [70, 56, 44]
        px[44 - h - 6:44 - h, cx - 2:cx + 2] = [90, 70, 56]
    px[2:62, 2:62] += 0
    px[:2], px[-2:], px[:, :2], px[:, -2:] = [245, 240, 225], [245, 240, 225], [245, 240, 225], [245, 240, 225]
    return px

def tex_book():
    px = np.zeros((64, 64, 3)) + [128, 40, 36]
    rng = np.random.default_rng(3)
    px += (_noise(rng)[..., None] - 0.5) * 18
    px[8:12, 6:58] = [200, 160, 70]; px[52:56, 6:58] = [200, 160, 70]
    px[24:40, 22:42] = [200, 160, 70]; px[27:37, 25:39] = [128, 40, 36]
    return px

def tex_books():
    rng = np.random.default_rng(4)
    cols = [(128, 40, 36), (40, 70, 120), (60, 100, 60), (150, 110, 50), (90, 50, 90), (180, 160, 120)]
    px = np.zeros((64, 64, 3))
    x = 0
    while x < 64:
        w = int(rng.integers(3, 7)); c = np.array(cols[int(rng.integers(0, len(cols)))])
        top = int(rng.integers(0, 10))
        px[top:, x:x + w] = c; px[:top, x:x + w] = [60, 40, 28]
        px[top + 6:top + 8, x:x + w] = [210, 180, 90]
        px[:, x + w - 1:x + w] = c * 0.6
        x += w
    return px

def tex_rug():
    yy, xx = np.mgrid[0:64, 0:64]
    px = np.zeros((64, 64, 3)) + [150, 52, 40]
    d = np.minimum(np.minimum(xx, 63 - xx), np.minimum(yy, 63 - yy))
    px[(d >= 3) & (d < 6)] = [210, 160, 80]
    px[(d >= 8) & (d < 9)] = [60, 40, 50]
    diamond = (np.abs(xx - 32) + np.abs(yy - 32))
    px[(diamond % 10 < 2) & (d >= 10)] = [220, 175, 95]
    px[diamond < 6] = [60, 40, 50]
    return px

def tex_flowers():
    rng = np.random.default_rng(5)
    px = np.zeros((64, 64, 3)) + [70, 120, 56]
    for _ in range(90):
        x, y = rng.integers(0, 62, 2)
        c = [(230, 80, 90), (250, 220, 90), (240, 240, 240), (170, 110, 220)][int(rng.integers(0, 4))]
        px[y:y + 2, x:x + 2] = c
    return px

def tex_clock():
    yy, xx = np.mgrid[0:64, 0:64]
    px = np.zeros((64, 64, 3)) + [236, 228, 208]
    r = np.hypot(xx - 31.5, yy - 31.5)
    px[r > 29] = [60, 48, 40]
    for k in range(12):
        a = k / 12 * 2 * pi
        for t in np.linspace(22, 27 if k % 3 else 20, 6):
            x, y = int(31.5 + np.sin(a) * t), int(31.5 - np.cos(a) * t)
            px[y:y + 2, x:x + 2] = [40, 32, 28]
    return px

def tex_ember():
    rng = np.random.default_rng(6)
    n = _noise(rng)
    px = np.zeros((64, 64, 3))
    px[..., 0] = 200 + 55 * n; px[..., 1] = 70 + 110 * n ** 2; px[..., 2] = 20 + 30 * n ** 3
    return px

def tex_screen():
    px = np.zeros((64, 64, 3)) + [18, 20, 24]
    px[2:8, 4:20] = [30, 34, 40]                     # reflejo
    return px

TEXTURES = {"T_Paper": tex_paper, "T_Painting": tex_painting, "T_Photo": tex_photo, "T_Book": tex_book,
            "T_Books": tex_books, "T_Rug": tex_rug, "T_Flowers": tex_flowers, "T_ClockFace": tex_clock,
            "T_Ember": tex_ember, "T_Screen": tex_screen}

def make_textures():
    for name, fn in TEXTURES.items():
        _save(name, np.clip(fn(), 0, 255))

# ------------------------------------------------------------------ materiales
FIT = set()   # materiales cuyo UV se ajusta 0-1 a la cara

def mat(name, img_name=None, fit=False):
    if fit:
        FIT.add(name)
    m = bpy.data.materials.get(name)
    if m is not None and img_name is None:
        return m
    m = m or bpy.data.materials.new(name)
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial'); out.location = (300, 0)
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.location = (-350, 0)
    tex.image = bpy.data.images[img_name]
    tex.interpolation = 'Closest'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.8
    return m

def materials():
    M = {k: bpy.data.materials[k] for k in ("M_Stone", "M_WoodDark", "M_Metal", "M_Ceramic", "M_Fabric", "M_Leaves", "M_Lamp")}
    M["M_Paper"] = mat("M_Paper", "T_Paper", True)
    M["M_Painting"] = mat("M_Painting", "T_Painting", True)
    M["M_Photo"] = mat("M_Photo", "T_Photo", True)
    M["M_Book"] = mat("M_Book", "T_Book", True)
    M["M_Books"] = mat("M_Books", "T_Books", True)
    M["M_Rug"] = mat("M_Rug", "T_Rug", True)
    M["M_Flowers"] = mat("M_Flowers", "T_Flowers")
    M["M_ClockFace"] = mat("M_ClockFace", "T_ClockFace", True)
    M["M_Ember"] = mat("M_Ember", "T_Ember")
    M["M_Screen"] = mat("M_Screen", "T_Screen", True)
    return M

# ------------------------------------------------------------------ geometria
class Builder:
    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []

    def _mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def _tag(self, geom, m):
        mi = self._mi(m)
        faces = {f for v in geom for f in v.link_faces}
        for f in faces:
            f.material_index = mi
        return faces

    def box(self, mn, mx, m):
        c = [(a + b) / 2 for a, b in zip(mn, mx)]
        s = [b - a for a, b in zip(mn, mx)]
        g = bmesh.ops.create_cube(self.bm, size=1.0)
        bmesh.ops.scale(self.bm, vec=s, verts=g['verts'])
        bmesh.ops.translate(self.bm, vec=c, verts=g['verts'])
        return self._tag(g['verts'], m)

    def cyl(self, c, z0, h, r1, m, segs=10, r2=None, axis='Z'):
        from mathutils import Matrix, Vector
        r2 = r1 if r2 is None else r2
        rot = {'Z': Matrix.Identity(4), 'X': Matrix.Rotation(pi / 2, 4, 'Y'), 'Y': Matrix.Rotation(pi / 2, 4, 'X')}[axis]
        center = Vector((c[0], c[1], z0 + h / 2)) if axis == 'Z' else Vector(c)
        g = bmesh.ops.create_cone(self.bm, cap_ends=True, segments=segs, radius1=r1, radius2=r2, depth=h,
                                  matrix=Matrix.Translation(center) @ rot)
        return self._tag(g['verts'], m)

    def ico(self, c, r, m, sub=1, sz=1.0):
        from mathutils import Matrix
        g = bmesh.ops.create_icosphere(self.bm, subdivisions=sub, radius=r,
                                       matrix=Matrix.Translation(c) @ Matrix.Diagonal((1, 1, sz, 1)))
        return self._tag(g['verts'], m)

    def finish(self, name, loc, fit_faces=None):
        old = bpy.data.objects.get(name)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
        me = bpy.data.meshes.get(name)
        if me:
            bpy.data.meshes.remove(me)
        me = bpy.data.meshes.new(name)
        bm = self.bm
        bm.normal_update()
        uv = bm.loops.layers.uv.verify()
        # agrupa caras por material para el ajuste 0-1
        groups = {}
        for f in bm.faces:
            f.smooth = False
            groups.setdefault(f.material_index, []).append(f)
        for mi, faces in groups.items():
            fit = self.mats[mi].name in FIT
            for f in faces:
                n = f.normal
                ax = max(range(3), key=lambda i: abs(n[i]))
                u_i, v_i = {0: (1, 2), 1: (0, 2), 2: (0, 1)}[ax]
                if fit:
                    cs = [l.vert.co for l in f.loops]
                    umin, umax = min(c[u_i] for c in cs), max(c[u_i] for c in cs)
                    vmin, vmax = min(c[v_i] for c in cs), max(c[v_i] for c in cs)
                    flip = (ax == 1 and n[1] > 0) or (ax == 0 and n[0] < 0)
                    for l in f.loops:
                        u = (l.vert.co[u_i] - umin) / max(umax - umin, 1e-6)
                        v = (l.vert.co[v_i] - vmin) / max(vmax - vmin, 1e-6)
                        l[uv].uv = (1 - u if flip else u, v)
                else:
                    for l in f.loops:
                        l[uv].uv = (l.vert.co[u_i] * 0.5, l.vert.co[v_i] * 0.5)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        bpy.data.collections["PROPS"].objects.link(ob)
        ob.location = loc
        return ob

# ------------------------------------------------------------------ props
def build_all():
    make_textures()
    M = materials()
    made = []
    x = [0.0]

    def place(b, name, width, fit=None):
        ob = b.finish(name, (x[0] + width / 2, ROW_Y, 0))
        x[0] += width + 0.6
        made.append((name, len(ob.data.polygons)))
        return ob

    # chimenea (frente -Y, espalda en +0,35)
    b = Builder()
    S, W = M["M_Stone"], M["M_WoodDark"]
    b.box((-1.1, -0.6, 0), (1.1, 0.35, 0.08), S)          # solera
    b.box((-1.0, -0.35, 0.08), (-0.5, 0.35, 1.2), S)      # jamba izq.
    b.box((0.5, -0.35, 0.08), (1.0, 0.35, 1.2), S)        # jamba der.
    b.box((-0.5, -0.35, 0.85), (0.5, 0.35, 1.2), S)       # dintel
    b.box((-0.5, 0.12, 0.08), (0.5, 0.35, 0.85), S)       # fondo del hogar
    b.box((-1.15, -0.45, 1.2), (1.15, 0.35, 1.3), W)      # repisa
    b.box((-0.8, -0.2, 1.3), (0.8, 0.35, 3.0), S)         # tiro hasta el techo
    place(b, "SM_Fireplace", 2.3)

    b = Builder()                                          # lenos + brasas
    b.box((-0.38, -0.2, 0), (0.38, 0.18, 0.03), M["M_Ember"])
    b.cyl((0, -0.06, 0.08), 0, 0.62, 0.065, W, 7, axis='X')
    b.cyl((0, 0.07, 0.08), 0, 0.58, 0.06, W, 7, axis='X')
    b.cyl((0, 0.0, 0.19), 0, 0.5, 0.055, W, 7, axis='X')
    place(b, "SM_FireLogs", 0.8)

    b = Builder()                                          # olla
    Mt = M["M_Metal"]
    b.cyl((0, 0), 0, 0.2, 0.17, Mt, 12)
    b.cyl((0, 0), 0.2, 0.025, 0.18, Mt, 12, r2=0.1)
    b.cyl((0, 0), 0.225, 0.03, 0.025, W, 6)
    b.box((-0.25, -0.02, 0.15), (-0.17, 0.02, 0.18), Mt)
    b.box((0.17, -0.02, 0.15), (0.25, 0.02, 0.18), Mt)
    place(b, "SM_Pot", 0.5)

    b = Builder()                                          # quemadores (se iluminan)
    b.cyl((-0.35, 0), 0, 0.012, 0.13, M["M_Ember"], 12)
    b.cyl((0.35, 0), 0, 0.012, 0.13, M["M_Ember"], 12)
    place(b, "SM_Burners", 0.9)

    b = Builder()                                          # grifo (sale agua hacia -Y)
    b.cyl((0, 0.05), 0, 0.24, 0.022, Mt, 8)
    b.box((-0.018, -0.14, 0.2), (0.018, 0.06, 0.24), Mt)
    b.cyl((0, -0.13), 0.17, 0.035, 0.018, Mt, 8)
    b.box((-0.07, 0.04, 0.26), (0.07, 0.07, 0.28), Mt)
    place(b, "SM_Faucet", 0.3)

    b = Builder()                                          # alcachofa de ducha
    b.cyl((0, 0.0), 0, 0.03, 0.11, Mt, 12)
    b.cyl((0, 0.0), 0.03, 0.35, 0.015, Mt, 6)
    place(b, "SM_ShowerHead", 0.3)

    b = Builder()                                          # pantalla del TV (frente -Y)
    b.box((-1.5, -0.01, 0), (1.5, 0.0, 0.9), M["M_Screen"])
    place(b, "SM_TVScreen", 3.0)

    # --- inspeccionables
    C = M["M_Ceramic"]
    b = Builder()                                          # taza
    b.cyl((0, 0), 0, 0.1, 0.045, C, 10)
    b.box((0.04, -0.008, 0.025), (0.075, 0.008, 0.08), C)
    place(b, "SM_Mug", 0.2)

    b = Builder()                                          # jarron con flores
    b.cyl((0, 0), 0, 0.24, 0.07, C, 8, r2=0.045)
    b.cyl((0, 0), 0.24, 0.12, 0.008, M["M_Leaves"], 5)
    b.ico((0, 0, 0.42), 0.13, M["M_Flowers"], 1, 0.8)
    place(b, "SM_Vase", 0.3)

    b = Builder()                                          # libro cerrado (tumbado)
    b.box((-0.08, -0.115, 0), (0.08, 0.115, 0.045), M["M_Book"])
    b.box((-0.072, -0.11, 0.004), (0.085, 0.11, 0.041), M["M_Paper"])
    place(b, "SM_Book", 0.25)

    b = Builder()                                          # marco con foto (de pie, frente -Y)
    b.box((-0.09, -0.012, 0), (0.09, 0.012, 0.23), W)
    b.box((-0.07, -0.016, 0.025), (0.07, -0.012, 0.205), M["M_Photo"])
    b.box((-0.015, 0.012, 0), (0.015, 0.09, 0.012), W)
    place(b, "SM_PhotoFrame", 0.25)

    b = Builder()                                          # nota (hoja tumbada)
    b.box((-0.1, -0.14, 0), (0.1, 0.14, 0.004), M["M_Paper"])
    place(b, "SM_Note", 0.25)

    # --- decoracion
    b = Builder()                                          # alfombra 3 x 2 m
    b.box((-1.5, -1.0, 0), (1.5, 1.0, 0.012), M["M_Rug"])
    place(b, "SM_Rug", 3.0)

    b = Builder()                                          # cuadro (espalda en +Y)
    b.box((-0.6, 0.0, 0), (0.6, 0.05, 0.85), W)
    b.box((-0.52, -0.006, 0.075), (0.52, 0.0, 0.775), M["M_Painting"])
    place(b, "SM_Painting", 1.2)

    b = Builder()                                          # estanteria con libros (frente -Y)
    b.box((-0.7, -0.17, 0), (-0.66, 0.17, 1.9), W); b.box((0.66, -0.17, 0), (0.7, 0.17, 1.9), W)
    b.box((-0.7, 0.15, 0), (0.7, 0.17, 1.9), W)
    for z in (0.0, 0.46, 0.92, 1.38, 1.86):
        b.box((-0.66, -0.17, z), (0.66, 0.15, z + 0.04), W)
    for z in (0.04, 0.50, 0.96, 1.42):
        b.box((-0.64, -0.13, z), (0.64, 0.12, z + 0.32), M["M_Books"])
    place(b, "SM_Bookshelf", 1.4)

    b = Builder()                                          # maceta con planta
    b.cyl((0, 0), 0, 0.36, 0.2, C, 8, r2=0.24)
    b.cyl((0, 0), 0.36, 0.25, 0.03, W, 5)
    b.ico((0, 0, 0.78), 0.32, M["M_Leaves"], 1)
    b.ico((0.14, 0.08, 1.0), 0.22, M["M_Leaves"], 1)
    b.ico((-0.12, -0.1, 0.98), 0.2, M["M_Leaves"], 1)
    place(b, "SM_PlantPot", 0.6)

    b = Builder()                                          # pila de platos
    for k in range(4):
        b.cyl((0, 0), k * 0.018, 0.014, 0.12, C, 12, r2=0.11)
    place(b, "SM_Plates", 0.3)

    b = Builder()                                          # toalla colgada (espalda en +Y)
    b.box((-0.32, 0.05, 0.84), (0.32, 0.07, 0.86), Mt)
    b.box((-0.27, 0.02, 0.1), (0.27, 0.045, 0.86), M["M_Fabric"])
    place(b, "SM_Towel", 0.7)

    b = Builder()                                          # reloj de pared (espalda en +Y, centro en z=0)
    b.cyl((0, 0.03, 0), 0, 0.05, 0.26, Mt, 16, axis='Y')
    b.box((-0.23, -0.0, -0.23), (0.23, 0.002, 0.23), M["M_ClockFace"])
    place(b, "SM_WallClock", 0.6)

    b = Builder()                                          # aguja horaria (pivote en el origen, apunta a +Z)
    b.box((-0.012, -0.012, -0.03), (0.012, -0.006, 0.13), W)
    place(b, "SM_ClockHand_Hour", 0.2)

    b = Builder()                                          # minutero
    b.box((-0.008, -0.018, -0.03), (0.008, -0.012, 0.2), W)
    place(b, "SM_ClockHand_Minute", 0.2)

    return made
