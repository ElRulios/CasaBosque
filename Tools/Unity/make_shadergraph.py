#!/usr/bin/env python3
# make_shadergraph.py - Casa en el bosque (Fase 3)
# Genera Assets/_Project/Shaders/SG_PBR_Detail.shadergraph a partir de la plantilla oficial
# "Cross Pipeline/1_Lit Full" de Shader Graph 17.6 (equivalente en nodos a URP/Lit):
#   - Base Map + Color, Normal Map + escala, Occlusion Map + intensidad, Metallic/Smoothness,
#     Detail maps, Emission, Alpha / Alpha Clip, Tiling & Offset (_BaseMap_ST) compartido por todos los mapas.
#   - Se deja solo el target de URP (se quitan HDRP y sus datos) y se publica como "CasaBosque/SG_PBR_Detail".
#   - Mantiene los nombres de propiedad de URP/Lit, asi los materiales existentes conservan sus valores
#     al cambiarles el shader.
# Uso: python3 Tools/Unity/make_shadergraph.py <ruta al proyecto Unity>

import glob, json, os, re, sys

proj = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else ".")
src = glob.glob(os.path.join(proj, "Library", "PackageCache", "com.unity.shadergraph@*",
                             "GraphTemplates", "Cross Pipeline", "1_Lit Full.shadergraph"))
if not src:
    sys.exit("No se encontro la plantilla 1_Lit Full.shadergraph en Library/PackageCache")
txt = open(src[0], encoding="utf-8").read()
docs = [json.loads(d) for d in re.split(r"\n\n(?=\{)", txt) if d.strip()]

graph = next(d for d in docs if d["m_Type"].endswith(".GraphData"))
hd_target = next(d for d in docs if d["m_Type"].endswith(".HDTarget"))
drop = {hd_target["m_ObjectId"]}
drop.add(hd_target["m_ActiveSubTarget"]["m_Id"])
for ref in hd_target.get("m_Datas", []):
    drop.add(ref["m_Id"])
for d in docs:
    if d["m_ObjectId"] in drop:
        for ref in d.get("m_Datas", []):   # datos colgados del sub-target de HDRP
            drop.add(ref["m_Id"])

graph["m_ActiveTargets"] = [t for t in graph["m_ActiveTargets"] if t["m_Id"] not in drop]
graph["m_Path"] = "CasaBosque"
docs = [d for d in docs if d["m_ObjectId"] not in drop]

out_dir = os.path.join(proj, "Assets", "_Project", "Shaders")
os.makedirs(out_dir, exist_ok=True)
out = os.path.join(out_dir, "SG_PBR_Detail.shadergraph")
with open(out, "w", encoding="utf-8") as f:
    f.write("\n\n".join(json.dumps(d, indent=4) for d in docs) + "\n")
print("escrito:", os.path.relpath(out, proj))
print("documentos:", len(docs), "| eliminados (HDRP):", len(drop))
print("targets:", [next(x["m_Type"] for x in docs if x["m_ObjectId"] == t["m_Id"]).split(".")[-1]
                   for t in graph["m_ActiveTargets"]])
