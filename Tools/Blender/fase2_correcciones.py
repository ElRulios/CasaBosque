# fase2_correcciones.py  -  Casa en el bosque
# Correcciones y completado de la Fase 2 sobre Assets.blend (Blender 5.2).
# Se ejecuta por pasos desde la consola de Python de Blender:
#     exec(open(r"...\Tools\Blender\fase2_correcciones.py", encoding="utf-8").read())
#     paso_modulos(); paso_mallas(); paso_puerta(); paso_geometry_nodes(); paso_asset_browser(); paso_on_scene_load()
# Cada paso guarda el archivo al terminar y devuelve un informe.

import bpy, bmesh, math, os, re, uuid
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

PROJ = r"C:\Users\joako\Documents\Animacion-Final\CasaBosque"
BLEND_DIR = os.path.join(PROJ, "Assets", "_Project", "Art", "Blender")
TOOLS_DIR = os.path.join(PROJ, "Tools", "Blender")


# ----------------------------------------------------------------- utilidades
def _ctx():
    win = bpy.context.window_manager.windows[0]
    area = next(a for a in win.screen.areas if a.type == 'VIEW_3D')
    region = next(r for r in area.regions if r.type == 'WINDOW')
    return dict(window=win, area=area, region=region)


def _save():
    bpy.ops.wm.save_mainfile()


def _islands(bm):
    seen, out = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        st, comp = [v], []
        seen.add(v)
        while st:
            a = st.pop()
            comp.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b not in seen:
                    seen.add(b)
                    st.append(b)
        out.append(comp)
    return out


def _move_keep_uv(bm, newco):
    """Mueve vertices conservando la densidad UV: mapa afin por cara (UV = f(posicion))."""
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        ls = list(f.loops)
        if not any(l.vert in newco for l in ls):
            continue
        p0 = ls[0].vert.co.copy()
        u0 = ls[0][uv].uv.copy()
        best = None
        for i in range(1, len(ls)):
            for j in range(i + 1, len(ls)):
                e1 = ls[i].vert.co - p0
                e2 = ls[j].vert.co - p0
                a = e1.cross(e2).length
                if best is None or a > best[0]:
                    best = (a, i, j, e1.copy(), e2.copy())
        _, i, j, e1, e2 = best
        u1 = ls[i][uv].uv - u0
        u2 = ls[j][uv].uv - u0
        g11, g12, g22 = e1.dot(e1), e1.dot(e2), e2.dot(e2)
        det = g11 * g22 - g12 * g12
        res = []
        for l in ls:
            d = newco.get(l.vert, l.vert.co) - p0
            b1, b2 = d.dot(e1), d.dot(e2)
            s = (g22 * b1 - g12 * b2) / det
            t = (-g12 * b1 + g11 * b2) / det
            res.append(u0 + u1 * s + u2 * t)
        for l, u in zip(ls, res):
            l[uv].uv = u
    for v, c in newco.items():
        v.co = c


def _deform(me, fn):
    bm = bmesh.new()
    bm.from_mesh(me)
    _move_keep_uv(bm, {v: fn(v.co.copy()) for v in bm.verts})
    bm.to_mesh(me)
    bm.free()
    me.update()


def _union(o):
    with bpy.context.temp_override(**_ctx()):
        if bpy.context.object and bpy.context.object.mode != 'OBJECT':
            bpy.ops.object.mode_set(mode='OBJECT')
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.intersect_boolean(operation='UNION', use_swap=False, use_self=True, solver='EXACT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.remove_doubles(threshold=1e-5)
        bpy.ops.object.mode_set(mode='OBJECT')


def _penetrate(me, d=0.02):
    """Donde dos piezas solo se tocan, la mas pequena entra d metros en la vecina
    (evita aristas no-manifold al unir cajas biseladas que coinciden en una linea)."""
    bm = bmesh.new()
    bm.from_mesh(me)
    isl = []
    for comp in _islands(bm):
        mn = [min(v.co[i] for v in comp) for i in range(3)]
        mx = [max(v.co[i] for v in comp) for i in range(3)]
        isl.append((comp, mn, mx, (mx[0] - mn[0]) * (mx[1] - mn[1]) * (mx[2] - mn[2])))
    newco = {}
    for i, (ca, amn, amx, av) in enumerate(isl):
        for j, (cb, bmn, bmx, bv) in enumerate(isl):
            if i == j or av > bv:
                continue
            for k in range(3):
                o2 = [a for a in range(3) if a != k]
                if not all(min(amx[a], bmx[a]) - max(amn[a], bmn[a]) > 1e-4 for a in o2):
                    continue
                for v in ca:
                    c = newco.get(v, v.co.copy())
                    if abs(amn[k] - bmx[k]) < 1e-4 and v.co[k] < amn[k] + 0.03:
                        c[k] -= d
                    if abs(amx[k] - bmn[k]) < 1e-4 and v.co[k] > amx[k] - 0.03:
                        c[k] += d
                    newco[v] = c
    _move_keep_uv(bm, newco)
    bm.to_mesh(me)
    bm.free()


def stats(o):
    dg = bpy.context.evaluated_depsgraph_get()
    e = o.evaluated_get(dg)
    me = e.to_mesh()
    bm = bmesh.new()
    bm.from_mesh(me)
    r = dict(caras=len(bm.faces), islas=len(_islands(bm)),
             no_manifold=sum(1 for ed in bm.edges if not ed.is_manifold),
             duplicados=len(bmesh.ops.find_doubles(bm, verts=bm.verts, dist=1e-4)['targetmap']),
             volumen=round(bm.calc_volume(signed=True), 4),
             dim=[round(x, 3) for x in o.dimensions], uv=len(me.uv_layers),
             materiales=[m.name for m in me.materials if m])
    bm.free()
    e.to_mesh_clear()
    return r


def _dup(src, name, coll, loc):
    if name in bpy.data.objects:
        bpy.data.objects.remove(bpy.data.objects[name])
    s = bpy.data.objects[src]
    o = s.copy()
    o.data = s.data.copy()
    o.name = name
    o.data.name = name
    if o.asset_data:
        o.asset_clear()
    bpy.data.collections[coll].objects.link(o)
    o.location = loc
    return o


# ------------------------------------------------- paso 1: modulos de relleno
def paso_modulos():
    """Modulos a escala 1:1 para no escalar instancias en Unity."""
    for w, name, x in ((1.0, 'SM_Wall_1x3', -3.0), (0.5, 'SM_Wall_0.5x3', -5.0)):
        o = _dup('SM_Wall_2x3', name, 'KIT', (x, 0, 0))
        k = 1 - w / 2
        _deform(o.data, lambda c, k=k: Vector((c.x - k if c.x > 0 else c.x + k, c.y, c.z)))
    o = _dup('SM_Floor_4x4', 'SM_Foundation_4x4', 'KIT', (23, 0, 0))
    _deform(o.data, lambda c: Vector((c.x, c.y, c.z + 0.4 if c.z > 0.1 else c.z)))
    o.data.materials[0] = bpy.data.materials['M_Stone']
    porch = bpy.data.objects['SM_Porch']
    if porch.dimensions.z < 0.5:
        _deform(porch.data, lambda c: Vector((c.x, c.y, c.z + 0.4 if c.z > 0.2 else c.z)))
    # barandilla de 1,5 m a partir de la original (pasamanos acortados, 4 balaustres)
    o = _dup('SM_Railing', 'SM_Railing_1.5', 'PROPS', (8, -18, 0))
    bm = bmesh.new()
    bm.from_mesh(o.data)
    remap = {-0.8: -0.6, -0.4: -0.2, 0.4: 0.2, 0.8: 0.6}
    newco, dele = {}, []
    for comp in _islands(bm):
        xs = [v.co.x for v in comp]
        ext, cx = max(xs) - min(xs), round((max(xs) + min(xs)) / 2, 1)
        for v in comp:
            if ext > 1:
                newco[v] = Vector((v.co.x - 0.25 if v.co.x > 0 else v.co.x + 0.25, v.co.y, v.co.z))
            elif abs(cx) < 0.01:
                dele.append(v)
            else:
                z = v.co.z - 0.02 if v.co.z < 0.13 else (v.co.z + 0.02 if v.co.z > 0.87 else v.co.z)
                newco[v] = Vector((v.co.x - cx + remap[cx], v.co.y, z))
    bmesh.ops.delete(bm, geom=dele, context='VERTS')
    _move_keep_uv(bm, {v: c for v, c in newco.items() if v.is_valid})
    bm.to_mesh(o.data)
    bm.free()
    _union(o)
    _save()
    return {n: stats(bpy.data.objects[n]) for n in
            ('SM_Wall_1x3', 'SM_Wall_0.5x3', 'SM_Foundation_4x4', 'SM_Porch', 'SM_Railing_1.5')}


# ------------------------------------------------------ paso 2: mallas limpias
def paso_mallas():
    """Une las piezas de cada mueble en una malla cerrada (sin caras ocultas ni vertices duplicados)."""
    rep = {}
    for o in [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith('SM_')
              and o.name not in ('SM_DoorHandle', 'SM_Railing_1.5') and not o.modifiers]:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        n = len(_islands(bm))
        bm.free()
        if n < 2:
            continue
        antes = stats(o)
        if o.name in ('SM_Armchair', 'SM_Window', 'SM_Chimney', 'SM_Lamppost'):
            _penetrate(o.data)
        _union(o)
        rep[o.name] = dict(antes=antes, despues=stats(o))
    _save()
    return rep


# ------------------------------------------------------------ paso 3: puerta
def paso_puerta():
    """Bisagra en el canto de la hoja (lado -Y): abre -90 grados en Blender (+90 en Unity) sin tocar la jamba."""
    leaf, frame, handle = (bpy.data.objects[n] for n in ('SM_DoorLeaf', 'SM_DoorFrame', 'SM_DoorHandle'))

    def tree(o):
        bpy.context.view_layer.update()
        me = o.data
        return BVHTree.FromPolygons([o.matrix_world @ v.co for v in me.vertices], [p.vertices[:] for p in me.polygons])

    def choques(angle):
        leaf.rotation_euler.z = math.radians(angle)
        n = len(tree(leaf).overlap(tree(frame)))
        leaf.rotation_euler.z = 0
        bpy.context.view_layer.update()
        return n

    antes = {a: choques(a) for a in (-90, 90)}
    ymin = min(v.co.y for v in leaf.data.vertices)
    if ymin < -1e-4:   # aun no corregida
        hm = handle.matrix_world.copy()
        d = Vector((0, ymin, 0))
        leaf.data.transform(Matrix.Translation(-d))
        leaf.matrix_basis = leaf.matrix_basis @ Matrix.Translation(d)
        bpy.context.view_layer.update()
        handle.matrix_world = hm
    despues = {a: choques(a) for a in (-90, 90)}
    _save()
    return dict(choques_antes=antes, choques_despues=despues,
                pivote_rel_marco=[round(x, 3) for x in leaf.location])


# --------------------------------------------------- paso 4: Geometry Nodes
class _B:
    def __init__(s, ng):
        s.ng, s.x = ng, 0

    def n(s, t, **kw):
        nd = s.ng.nodes.new(t)
        nd.location = (s.x, 0)
        s.x += 180
        for k, v in kw.items():
            if hasattr(nd, k):
                setattr(nd, k, v)
        return nd

    def L(s, a, b):
        s.ng.links.new(a, b)

    def math(s, op, a, b=None):
        m = s.n('ShaderNodeMath', operation=op)
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                m.inputs[i].default_value = v
            else:
                s.L(v, m.inputs[i])
        return m.outputs[0]

    def cmp(s, op, a, b):
        k = s.n('FunctionNodeCompare', data_type='FLOAT', operation=op)
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                k.inputs[i].default_value = v
            else:
                s.L(v, k.inputs[i])
        return k.outputs[0]

    def xyz(s, x=None, y=None, z=None):
        c = s.n('ShaderNodeCombineXYZ')
        for i, v in enumerate((x, y, z)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                c.inputs[i].default_value = v
            else:
                s.L(v, c.inputs[i])
        return c.outputs[0]


def _sock(ng, name, io, typ, default=None, mn=None, mx=None):
    s = ng.interface.new_socket(name, in_out=io, socket_type=typ)
    if default is not None:
        s.default_value = default
    if mn is not None:
        s.min_value = mn
    if mx is not None:
        s.max_value = mx
    return s


def _gn_boxuv():
    ng = bpy.data.node_groups.new('GN_BoxUV', 'GeometryNodeTree')
    b = _B(ng)
    _sock(ng, 'Geometry', 'INPUT', 'NodeSocketGeometry')
    _sock(ng, 'Escala UV', 'INPUT', 'NodeSocketFloat', 0.5)
    _sock(ng, 'Geometry', 'OUTPUT', 'NodeSocketGeometry')
    gi, go = b.n('NodeGroupInput'), b.n('NodeGroupOutput')
    sn = b.n('ShaderNodeSeparateXYZ'); b.L(b.n('GeometryNodeInputNormal').outputs[0], sn.inputs[0])
    sp = b.n('ShaderNodeSeparateXYZ'); b.L(b.n('GeometryNodeInputPosition').outputs[0], sp.inputs[0])
    ax, ay, az = (b.math('ABSOLUTE', sn.outputs[i]) for i in range(3))
    isx = b.n('FunctionNodeBooleanMath', operation='AND')
    b.L(b.cmp('GREATER_EQUAL', ax, ay), isx.inputs[0]); b.L(b.cmp('GREATER_EQUAL', ax, az), isx.inputs[1])
    isy = b.cmp('GREATER_EQUAL', ay, az)
    A = b.xyz(sp.outputs[1], sp.outputs[2]); Bv = b.xyz(sp.outputs[0], sp.outputs[2]); C = b.xyz(sp.outputs[0], sp.outputs[1])
    s1 = b.n('GeometryNodeSwitch', input_type='VECTOR'); b.L(isy, s1.inputs[0]); b.L(C, s1.inputs[1]); b.L(Bv, s1.inputs[2])
    s2 = b.n('GeometryNodeSwitch', input_type='VECTOR'); b.L(isx.outputs[0], s2.inputs[0]); b.L(s1.outputs[0], s2.inputs[1]); b.L(A, s2.inputs[2])
    sc = b.n('ShaderNodeVectorMath', operation='SCALE'); b.L(s2.outputs[0], sc.inputs[0]); b.L(gi.outputs['Escala UV'], sc.inputs['Scale'])
    st = b.n('GeometryNodeStoreNamedAttribute', data_type='FLOAT2', domain='CORNER')
    st.inputs['Name'].default_value = 'UVMap'
    b.L(gi.outputs['Geometry'], st.inputs['Geometry']); b.L(sc.outputs[0], st.inputs['Value'])
    b.L(st.outputs[0], go.inputs[0]); go.location = (b.x, 0)
    return ng


def _finish(b, geo, gi, go, uvg, flip=False):
    if flip:
        ff = b.n('GeometryNodeFlipFaces'); b.L(geo, ff.inputs['Mesh']); geo = ff.outputs[0]
    ss = b.n('GeometryNodeSetShadeSmooth'); b.L(geo, ss.inputs['Geometry']); ss.inputs['Shade Smooth'].default_value = False
    sm = b.n('GeometryNodeSetMaterial'); b.L(ss.outputs[0], sm.inputs['Geometry']); b.L(gi.outputs['Material'], sm.inputs['Material'])
    u = b.n('GeometryNodeGroup'); u.node_tree = uvg; b.L(sm.outputs[0], u.inputs[0])
    b.L(u.outputs[0], go.inputs[0]); go.location = (b.x, 0)


def _gn_arch(uvg, swap=False):
    ng = bpy.data.node_groups.new('GN_Arch', 'GeometryNodeTree')
    b = _B(ng)
    _sock(ng, 'Geometry', 'INPUT', 'NodeSocketGeometry')
    _sock(ng, 'Ancho', 'INPUT', 'NodeSocketFloat', 3.0, 0.5, 20)
    _sock(ng, 'Alto', 'INPUT', 'NodeSocketFloat', 2.8, 0.5, 20)
    _sock(ng, 'Grosor', 'INPUT', 'NodeSocketFloat', 0.25, 0.02, 2)
    _sock(ng, 'Profundidad', 'INPUT', 'NodeSocketFloat', 0.3, 0.02, 3)
    _sock(ng, 'Segmentos', 'INPUT', 'NodeSocketInt', 16, 3, 128)
    _sock(ng, 'Material', 'INPUT', 'NodeSocketMaterial', bpy.data.materials['M_WoodDark'])
    _sock(ng, 'Geometry', 'OUTPUT', 'NodeSocketGeometry')
    gi, go = b.n('NodeGroupInput'), b.n('NodeGroupOutput')
    R = b.math('MULTIPLY', b.math('SUBTRACT', gi.outputs['Ancho'], gi.outputs['Grosor']), 0.5)        # radio del eje
    Hs = b.math('SUBTRACT', b.math('SUBTRACT', gi.outputs['Alto'], R), b.math('MULTIPLY', gi.outputs['Grosor'], 0.5))  # arranque
    arc = b.n('GeometryNodeCurveArc', mode='RADIUS')
    b.L(gi.outputs['Segmentos'], arc.inputs['Resolution']); b.L(R, arc.inputs['Radius'])
    arc.inputs['Start Angle'].default_value = 0.0
    arc.inputs['Sweep Angle'].default_value = math.pi
    q = b.n('GeometryNodeCurvePrimitiveQuadrilateral', mode='RECTANGLE')
    b.L(gi.outputs['Profundidad' if swap else 'Grosor'], q.inputs['Width'])
    b.L(gi.outputs['Grosor' if swap else 'Profundidad'], q.inputs['Height'])
    c2m = b.n('GeometryNodeCurveToMesh')
    b.L(arc.outputs[0], c2m.inputs['Curve']); b.L(q.outputs[0], c2m.inputs['Profile Curve'])
    c2m.inputs['Fill Caps'].default_value = True
    tr = b.n('GeometryNodeTransform'); b.L(c2m.outputs[0], tr.inputs['Geometry'])
    tr.inputs['Rotation'].default_value = (math.pi / 2, 0, 0)
    b.L(b.xyz(z=Hs), tr.inputs['Translation'])
    # tapas inferiores del arco (normal -Z a la altura del arranque) -> se extruyen hasta el suelo = pilares
    sn = b.n('ShaderNodeSeparateXYZ'); b.L(b.n('GeometryNodeInputNormal').outputs[0], sn.inputs[0])
    sp = b.n('ShaderNodeSeparateXYZ'); b.L(b.n('GeometryNodeInputPosition').outputs[0], sp.inputs[0])
    sel = b.n('FunctionNodeBooleanMath', operation='AND')
    b.L(b.cmp('LESS_THAN', sn.outputs[2], -0.99), sel.inputs[0])
    b.L(b.cmp('LESS_THAN', sp.outputs[2], b.math('ADD', Hs, 0.01)), sel.inputs[1])
    ex = b.n('GeometryNodeExtrudeMesh')        # modo por defecto: caras
    b.L(tr.outputs[0], ex.inputs['Mesh']); b.L(sel.outputs[0], ex.inputs['Selection'])
    b.L(b.xyz(z=b.math('MULTIPLY', Hs, -1.0)), ex.inputs['Offset'])
    ex.inputs['Offset Scale'].default_value = 1.0
    ex.inputs['Individual'].default_value = False
    # la tapa sigue la ultima cuerda del arco (levemente inclinada): se aplana la base a z = 0
    sp2 = b.n('ShaderNodeSeparateXYZ'); b.L(b.n('GeometryNodeInputPosition').outputs[0], sp2.inputs[0])
    flat = b.n('GeometryNodeSetPosition'); b.L(ex.outputs['Mesh'], flat.inputs['Geometry'])
    b.L(b.cmp('LESS_THAN', sp2.outputs[2], 0.05), flat.inputs['Selection'])
    b.L(b.xyz(sp2.outputs[0], sp2.outputs[1], 0.0), flat.inputs['Position'])
    _finish(b, flat.outputs[0], gi, go, uvg)
    return ng


def _gn_cornice(uvg, flip=False):
    ng = bpy.data.node_groups.new('GN_Cornice', 'GeometryNodeTree')
    b = _B(ng)
    _sock(ng, 'Geometry', 'INPUT', 'NodeSocketGeometry')
    _sock(ng, 'Largo', 'INPUT', 'NodeSocketFloat', 2.0, 0.1, 100)
    _sock(ng, 'Alto', 'INPUT', 'NodeSocketFloat', 0.45, 0.05, 3)
    _sock(ng, 'Vuelo', 'INPUT', 'NodeSocketFloat', 0.2, 0.02, 2)
    _sock(ng, 'Resolucion perfil', 'INPUT', 'NodeSocketInt', 12, 2, 64)
    _sock(ng, 'Material', 'INPUT', 'NodeSocketMaterial', bpy.data.materials['M_WoodDark'])
    _sock(ng, 'Geometry', 'OUTPUT', 'NodeSocketGeometry')
    gi, go = b.n('NodeGroupInput'), b.n('NodeGroupOutput')
    K = gi.outputs['Resolucion perfil']
    ml = b.n('GeometryNodeMeshLine'); b.L(b.math('ADD', K, 2.0), ml.inputs['Count'])
    ml.inputs['Offset'].default_value = (0, 0, 0)
    idx = b.n('GeometryNodeInputIndex').outputs[0]
    t = b.math('DIVIDE', idx, b.math('SUBTRACT', K, 1.0)); t.node.use_clamp = True
    fc = b.n('ShaderNodeFloatCurve'); b.L(t, fc.inputs['Value'])         # perfil editable (altura -> vuelo)
    cur = fc.mapping.curves[0]
    pts = [(0.0, 0.35), (0.22, 0.35), (0.30, 0.55), (0.55, 0.60), (0.85, 1.0), (1.0, 1.0)]
    cur.points[0].location = pts[0]
    cur.points[-1].location = pts[-1]
    for p in pts[1:-1]:
        cur.points.new(*p)
    for p in cur.points:
        p.handle_type = 'VECTOR'
    fc.mapping.update()
    # perfil en el plano XY: x = -vuelo * curva(t), y = alto * t; luego (0,alto) y (0,0) cierran el contorno
    front = b.xyz(b.math('MULTIPLY', fc.outputs[0], b.math('MULTIPLY', gi.outputs['Vuelo'], -1.0)),
                  b.math('MULTIPLY', t, gi.outputs['Alto']))
    top = b.xyz(0.0, gi.outputs['Alto'])
    s1 = b.n('GeometryNodeSwitch', input_type='VECTOR'); b.L(b.cmp('GREATER_EQUAL', idx, K), s1.inputs[0])
    b.L(front, s1.inputs[1]); b.L(top, s1.inputs[2])
    s2 = b.n('GeometryNodeSwitch', input_type='VECTOR'); b.L(b.cmp('GREATER_EQUAL', idx, b.math('ADD', K, 1.0)), s2.inputs[0])
    b.L(s1.outputs[0], s2.inputs[1]); s2.inputs[2].default_value = (0, 0, 0)
    spn = b.n('GeometryNodeSetPosition'); b.L(ml.outputs[0], spn.inputs['Geometry']); b.L(s2.outputs[0], spn.inputs['Position'])
    m2c = b.n('GeometryNodeMeshToCurve'); b.L(spn.outputs[0], m2c.inputs['Mesh'])
    cyc = b.n('GeometryNodeSetSplineCyclic'); b.L(m2c.outputs[0], cyc.inputs['Geometry']); cyc.inputs['Cyclic'].default_value = True
    fill = b.n('GeometryNodeFillCurve'); b.L(cyc.outputs[0], fill.inputs['Curve'])
    ex = b.n('GeometryNodeExtrudeMesh'); b.L(fill.outputs[0], ex.inputs['Mesh'])
    b.L(b.xyz(z=gi.outputs['Largo']), ex.inputs['Offset'])
    ex.inputs['Offset Scale'].default_value = 1.0
    ex.inputs['Individual'].default_value = False
    # Extrude mueve la cara original: se agrega la tapa inicial (volteada) y se sueldan los bordes
    cap = b.n('GeometryNodeFlipFaces'); b.L(fill.outputs[0], cap.inputs['Mesh'])
    jn = b.n('GeometryNodeJoinGeometry'); b.L(cap.outputs[0], jn.inputs[0]); b.L(ex.outputs['Mesh'], jn.inputs[0])
    mg = b.n('GeometryNodeMergeByDistance'); b.L(jn.outputs[0], mg.inputs['Geometry'])
    mg.inputs['Distance'].default_value = 0.0001
    # (x,y,z) -> (z,x,y): largo en X, vuelo hacia -Y, alto en Z; centrado en X
    tr = b.n('GeometryNodeTransform'); b.L(mg.outputs[0], tr.inputs['Geometry'])
    tr.inputs['Rotation'].default_value = (math.pi / 2, 0, math.pi / 2)
    b.L(b.xyz(b.math('MULTIPLY', gi.outputs['Largo'], -0.5)), tr.inputs['Translation'])
    _finish(b, tr.outputs[0], gi, go, uvg, flip=flip)
    return ng


def _gn_obj(name, group, loc, vals):
    if name in bpy.data.objects:
        bpy.data.objects.remove(bpy.data.objects[name])
    o = bpy.data.objects.new(name, bpy.data.meshes.new(name))
    bpy.data.collections['KIT'].objects.link(o)
    o.location = loc
    md = o.modifiers.new('GeometryNodes', 'NODES')
    md.node_group = group
    ids = {it.name: it.identifier for it in group.interface.items_tree if getattr(it, 'in_out', None) == 'INPUT'}
    for k, v in vals.items():
        try:
            getattr(md.properties.inputs, ids[k]).value = v      # Blender 5.x
        except AttributeError:
            md[ids[k]] = v                                       # Blender 4.x
    return o


def paso_geometry_nodes(arch_swap=False, cornice_flip=False):
    for n in ('GN_Arch', 'GN_Cornice', 'GN_BoxUV'):
        if n in bpy.data.node_groups:
            bpy.data.node_groups.remove(bpy.data.node_groups[n])
    uvg = _gn_boxuv()
    ag = _gn_arch(uvg, arch_swap)
    cg = _gn_cornice(uvg, cornice_flip)
    _gn_obj('SM_Arch', ag, (28, 0, 0), {})
    _gn_obj('SM_Cornice_20', cg, (0, -24, 0), {'Largo': 20.0})
    _gn_obj('SM_Cornice_40', cg, (0, -27, 0), {'Largo': 40.0})
    bpy.context.view_layer.update()
    rep = {}
    dg = bpy.context.evaluated_depsgraph_get()
    for n in ('SM_Arch', 'SM_Cornice_20', 'SM_Cornice_40'):
        o = bpy.data.objects[n]
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        vs = [v.co.copy() for v in me.vertices]
        e.to_mesh_clear()
        r = stats(o)
        r['min'] = [round(min(c[i] for c in vs), 3) for i in range(3)] if vs else None
        r['max'] = [round(max(c[i] for c in vs), 3) for i in range(3)] if vs else None
        rep[n] = r
    _save()
    return rep


# ------------------------------------------------------ paso 5: Asset Browser
CATALOGOS = {
    'Kit': None, 'Kit/Muros': None, 'Kit/Suelo y techo': None, 'Kit/Tejado': None, 'Kit/Porche': None,
    'Props': None, 'Props/Dormitorio': None, 'Props/Cocina': None, 'Props/Bano': None, 'Props/Sala': None,
    'Props/Exterior': None, 'Interactivos': None, 'Procedural': None,
}
ASIGNACION = {
    'Kit/Muros': ['SM_Wall_2x3', 'SM_Wall_2x3_Window', 'SM_Wall_1x3', 'SM_Wall_0.5x3', 'SM_Pillar_1x3', 'SM_Arch'],
    'Kit/Suelo y techo': ['SM_Floor_4x4', 'SM_Ceiling_4x4', 'SM_Foundation_4x4'],
    'Kit/Tejado': ['SM_Roof_Slope', 'SM_Gable', 'SM_Chimney', 'SM_Cornice_20', 'SM_Cornice_40'],
    'Kit/Porche': ['SM_Porch', 'SM_Step', 'SM_Railing', 'SM_Railing_1.5'],
    'Props/Dormitorio': ['SM_Bed_King', 'SM_Nightstand', 'SM_Wardrobe', 'SM_Desk'],
    'Props/Cocina': ['SM_Stove', 'SM_KitchenCounter', 'SM_Washer'],
    'Props/Bano': ['SM_Shower', 'SM_Toilet', 'SM_Sink'],
    'Props/Sala': ['SM_Sofa', 'SM_Armchair', 'SM_TVStand', 'SM_DiningTable'],
    'Props/Exterior': ['SM_Window', 'SM_Lamppost', 'SM_Lantern', 'SM_PathStone'],
    'Interactivos': ['SM_Switch'],
}


def _cats_file():
    path = os.path.join(BLEND_DIR, 'blender_assets.cats.txt')
    existing = {}
    if os.path.exists(path):
        for line in open(path, encoding='utf-8'):
            p = line.strip().split(':')
            if len(p) == 3 and not line.startswith('#') and not line.startswith('VERSION'):
                existing[p[1]] = p[0]
    for k in CATALOGOS:
        CATALOGOS[k] = existing.get(k) or str(uuid.uuid4())
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write('# This is an Asset Catalog Definition file for Blender.\n#\n'
                '# Empty lines and lines starting with `#` will be ignored.\n'
                '# The first non-ignored line should be the version indicator.\n'
                '# Other lines are of the format "UUID:catalog/path/for/assets:simple catalog name"\n\nVERSION 1\n\n')
        for k, u in CATALOGOS.items():
            f.write('%s:%s:%s\n' % (u, k, k.replace('/', '-')))
    return path


def paso_asset_browser():
    cats = _cats_file()
    marcados = []

    def mark(idb, cat, desc, tags):
        if not idb.asset_data:
            idb.asset_mark()
        idb.asset_data.catalog_id = CATALOGOS[cat]
        idb.asset_data.description = desc
        idb.asset_data.author = 'Casa en el bosque'
        for t in tags:
            if t not in [x.name for x in idb.asset_data.tags]:
                idb.asset_data.tags.new(t)
        idb.asset_generate_preview()
        marcados.append((idb.name, cat))

    for cat, names in ASIGNACION.items():
        for n in names:
            o = bpy.data.objects.get(n)
            if o:
                d = o.dimensions
                mark(o, cat, '%s - %.2f x %.2f x %.2f m (ancho x prof. x alto en Blender)' % (n, d.x, d.y, d.z),
                     [cat.split('/')[0], 'modular' if cat.startswith('Kit') else 'prop'])
    # puerta completa como coleccion-asset
    inter = bpy.data.collections['INTERACTIVOS']
    door = bpy.data.collections.get('Door_Main') or bpy.data.collections.new('Door_Main')
    if door.name not in [c.name for c in inter.children]:
        inter.children.link(door)
    for n in ('SM_DoorFrame', 'SM_DoorLeaf', 'SM_DoorHandle'):
        o = bpy.data.objects[n]
        if o.name not in door.objects:
            door.objects.link(o)
        if o.name in inter.objects:
            inter.objects.unlink(o)
        if o.asset_data:
            o.asset_clear()
    mark(door, 'Interactivos', 'Puerta batiente: marco 1,5 x 2,5 x 0,5 m, hoja 1,36 x 2,4 x 0,1 m. '
         'Pivote en la bisagra (canto -Y de la hoja). Abre -90 grados en Z (Blender) / +90 en Y (Unity).',
         ['Interactivos', 'puerta', 'pivote'])
    for n in ('GN_Arch', 'GN_Cornice'):
        mark(bpy.data.node_groups[n], 'Procedural',
             'Generador procedural (Geometry Nodes) de ' + ('arcos' if 'Arch' in n else 'cornisas') + ' con parametros ajustables.',
             ['Procedural', 'Geometry Nodes'])
    # biblioteca del proyecto en Preferencias
    libs = bpy.context.preferences.filepaths.asset_libraries
    if not any(os.path.normcase(os.path.normpath(l.path)) == os.path.normcase(os.path.normpath(BLEND_DIR)) for l in libs):
        try:
            libs.new(name='CasaBosque', directory=BLEND_DIR)
        except Exception:
            bpy.ops.preferences.asset_library_add(directory=BLEND_DIR)
            libs[-1].name = 'CasaBosque'
    bpy.ops.wm.save_userpref()
    _save()
    return dict(cats=cats, marcados=len(marcados), bibliotecas=[(l.name, l.path) for l in libs])


# ------------------------------------------------------ paso 6: on_scene_load
def paso_on_scene_load():
    src = os.path.join(TOOLS_DIR, 'on_scene_load.py')
    code = open(src, encoding='utf-8').read()
    txt = bpy.data.texts.get('on_scene_load.py') or bpy.data.texts.new('on_scene_load.py')
    txt.clear()
    txt.write(code)
    txt.use_module = True          # Text > Register: se ejecuta al abrir el .blend
    exec(compile(code, 'on_scene_load.py', 'exec'), {'__name__': 'on_scene_load'})
    _save()                          # save_pre vuelve a aplicar la exclusion
    vl = bpy.context.view_layer
    return dict(excluidas=[lc.name for lc in vl.layer_collection.children if lc.exclude],
                objetos_view_layer=sorted(o.name for o in vl.objects if o.type in ('CAMERA', 'LIGHT')),
                handlers=[f.__name__ for f in bpy.app.handlers.load_post] + [f.__name__ for f in bpy.app.handlers.save_pre])
