# on_scene_load.py  -  Casa en el bosque (Fase 2)
#
# Oculta las colecciones auxiliares (REF, TEST, HIGHPOLY) excluyendolas del View Layer,
# para que la camara, las luces de prueba y las referencias no lleguen a Unity cuando
# reimporta Assets.blend (el exportador FBX solo toma los objetos del View Layer).
#
# Uso: este texto vive dentro de Assets.blend como bloque de texto "on_scene_load.py"
# marcado como Register (Text > Register). Se ejecuta:
#   - al abrir el archivo (si "Auto Run Python Scripts" esta activo en Preferencias),
#     incluido el Blender en segundo plano que lanza Unity al importar;
#   - antes de cada guardado (save_pre), asi el .blend guardado ya queda limpio
#     aunque el Blender de Unity no ejecute scripts.
# Copia en disco: CasaBosque/Tools/Blender/on_scene_load.py

import bpy
from bpy.app.handlers import persistent

AUX_PREFIXES = ("REF", "TEST", "HIGHPOLY")


def _walk(layer_coll):
    yield layer_coll
    for child in layer_coll.children:
        yield from _walk(child)


def ocultar_auxiliares():
    excluidas = []
    for scene in bpy.data.scenes:
        for view_layer in scene.view_layers:
            for lc in _walk(view_layer.layer_collection):
                if lc.name.upper().startswith(AUX_PREFIXES) and not lc.exclude:
                    lc.exclude = True
                    excluidas.append(lc.name)
    print("[on_scene_load] colecciones auxiliares excluidas:", excluidas or "ninguna (ya estaban)")
    return excluidas


@persistent
def _on_load_post(_dummy):
    ocultar_auxiliares()


@persistent
def _on_save_pre(_dummy):
    ocultar_auxiliares()


def register():
    for handlers, fn in ((bpy.app.handlers.load_post, _on_load_post),
                         (bpy.app.handlers.save_pre, _on_save_pre)):
        for old in [f for f in handlers if getattr(f, "__name__", "") == fn.__name__]:
            handlers.remove(old)
        handlers.append(fn)


register()
ocultar_auxiliares()
