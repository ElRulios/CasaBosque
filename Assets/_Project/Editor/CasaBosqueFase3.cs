#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

// Fase 3 - Texturizado PBR y Shader Graph.
//  1) Configura la importacion de los mapas horneados en Blender (Textures/Baked):
//       *_N  -> Normal Map (lineal), *_AO -> lineal (equivalente a Non-Color de Blender),
//       BaseColor -> sRGB. Filtro bilineal con mipmaps (los albedos pixel art siguen en Point).
//  2) Pasa todos los materiales M_* al Shader Graph CasaBosque/SG_PBR_Detail y les asigna
//     Normal/AO, suavidad, metalico, reflejos y opacidad (vidrio transparente).
//  3) Crea M_Door (mapas unicos de la puerta) y lo asigna a la hoja y al marco de PF_Door_Main.
// Menu CasaBosque/Fase 3 o "fase3" en run_task.txt. Reporte en unity_report_fase3.txt.
[InitializeOnLoad]
public static class CasaBosqueFase3
{
    const string Art = "Assets/_Project/Art";
    const string TexDir = Art + "/Textures";
    const string BakedDir = TexDir + "/Baked";
    const string MatDir = Art + "/Materials";
    const string ShaderPath = "Assets/_Project/Shaders/SG_PBR_Detail.shadergraph";
    const string ModelPath = Art + "/Blender/Assets.blend";
    const string DoorPrefab = "Assets/_Project/Prefabs/PF_Door_Main.prefab";

    static double nextPoll;
    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }
    static string FlagPath { get { return Path.Combine(ProjectRoot, "run_task.txt"); } }

    static CasaBosqueFase3() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(FlagPath)) return;
        if (File.ReadAllText(FlagPath).Trim() != "fase3") return;
        File.Delete(FlagPath);
        Run();
    }

    [MenuItem("CasaBosque/Fase 3 - Mapas horneados y Shader Graph PBR")]
    static void Run()
    {
        StringBuilder log = new StringBuilder();
        string head;
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureBakedTextures(log);
            Shader sg = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (sg == null) throw new Exception("No se pudo cargar el Shader Graph " + ShaderPath);
            log.AppendLine("shader: " + sg.name + " | errores de compilacion: " + ShaderUtil.ShaderHasError(sg));
            ConfigureMaterials(sg, log);
            RemapModel(log);
            UpdateDoorPrefab(log);
            AssetDatabase.SaveAssets();
            Capture(log);
            head = "OK fase3\n";
        }
        catch (Exception e) { head = "ERROR fase3\n" + e + "\n"; }
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_fase3.txt"), head + log);
        Debug.Log("[CasaBosqueFase3] terminado");
    }

    // ------------------------------------------------------------------ texturas
    static void ConfigureBakedTextures(StringBuilder log)
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { BakedDir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            string file = Path.GetFileNameWithoutExtension(p);
            if (file.EndsWith("_N"))
            {
                ti.textureType = TextureImporterType.NormalMap;   // Blender hornea en tangente OpenGL (Y+), igual que Unity
                ti.sRGBTexture = false;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !file.EndsWith("_AO");           // AO = dato, no color (Non-Color)
            }
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = true;
            ti.wrapMode = file.StartsWith("T_Door") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.maxTextureSize = file.StartsWith("T_Door") ? 1024 : 512;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            log.AppendLine("textura " + file + ": " + ti.textureType + " sRGB=" + ti.sRGBTexture + " wrap=" + ti.wrapMode);
            n++;
        }
        log.AppendLine("mapas horneados configurados: " + n);
    }

    // ------------------------------------------------------------------ materiales
    class Spec
    {
        public string bake;        // prefijo de los mapas horneados (null = sin normal/AO)
        public float smooth, metal, alpha = 1f;
        public Spec(string b, float s, float m) { bake = b; smooth = s; metal = m; }
    }

    static Texture2D Tex(string path) { return AssetDatabase.LoadAssetAtPath<Texture2D>(path); }

    static void ConfigureMaterials(Shader sg, StringBuilder log)
    {
        Dictionary<string, Spec> specs = new Dictionary<string, Spec>
        {
            { "M_WoodWall",  new Spec("WoodWall", 0.25f, 0f) },
            { "M_WoodFloor", new Spec("WoodFloor", 0.35f, 0f) },
            { "M_WoodDark",  new Spec("WoodDark", 0.30f, 0f) },
            { "M_Stone",     new Spec("Stone", 0.15f, 0f) },
            { "M_RoofTile",  new Spec("RoofTile", 0.20f, 0f) },
            { "M_Fabric",    new Spec(null, 0.05f, 0f) },
            { "M_Ceramic",   new Spec(null, 0.75f, 0f) },
            { "M_Metal",     new Spec(null, 0.60f, 0.9f) },
            { "M_Glass",     new Spec(null, 0.92f, 0f) { alpha = 0.35f } },
            { "M_Lamp",      new Spec(null, 0.40f, 0f) },
            { "M_Door",      new Spec("Door", 0.30f, 0f) },
        };

        foreach (KeyValuePair<string, Spec> kv in specs)
        {
            string path = MatDir + "/" + kv.Key + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sg);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = sg;   // las propiedades con el mismo nombre que URP/Lit (_BaseMap, _BaseColor, ...) se conservan
            Spec s = kv.Value;

            if (kv.Key == "M_Door")
                mat.SetTexture("_BaseMap", Tex(BakedDir + "/T_Door_BaseColor.png"));
            if (s.bake != null)
            {
                Texture2D nrm = Tex(BakedDir + "/T_" + s.bake + "_N.png");
                Texture2D ao = Tex(BakedDir + "/T_" + s.bake + "_AO.png");
                if (nrm == null || ao == null) log.AppendLine("AVISO faltan mapas horneados de " + s.bake);
                mat.SetTexture("_BumpMap", nrm);
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_BumpScale", 1f);
                mat.SetFloat("_OcclusionStrength", 1f);
            }
            mat.SetTextureScale("_BaseMap", Vector2.one);   // UVs del kit a escala de mundo: 1 unidad UV = 2 m
            mat.SetFloat("_WorkflowMode", 1f);               // metalico
            mat.SetFloat("_Smoothness", s.smooth);
            mat.SetFloat("_Metallic", s.metal);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            Color c = mat.GetColor("_BaseColor");
            c.a = s.alpha;
            mat.SetColor("_BaseColor", c);
            bool transparent = s.alpha < 1f;
            mat.SetFloat("_Surface", transparent ? 1f : 0f);  // 1 = Transparent (opacidad por material)
            mat.SetFloat("_Blend", 0f);                        // Alpha
            mat.SetFloat("_AlphaClip", 0f);
            if (kv.Key == "M_Lamp")
            {
                mat.SetColor("_EmissionColor", new Color(1f, 0.78f, 0.4f) * 1.5f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);   // un material nuevo trae emision por defecto
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            // mismo paso que hace el inspector de URP al validar el material (keywords + modo de mezcla)
            BaseShaderGUI.SetMaterialKeywords(mat, LitGUI.SetMaterialKeywords, null);
            EditorUtility.SetDirty(mat);

            log.AppendLine(kv.Key + ": shader=" + mat.shader.name
                + " normal=" + (mat.GetTexture("_BumpMap") ? mat.GetTexture("_BumpMap").name : "-")
                + " ao=" + (mat.GetTexture("_OcclusionMap") ? mat.GetTexture("_OcclusionMap").name : "-")
                + " smooth=" + s.smooth + " metal=" + s.metal + " alpha=" + s.alpha
                + " queue=" + mat.renderQueue
                + " keywords=[" + string.Join(",", mat.shaderKeywords) + "]");
        }
    }

    // ------------------------------------------------------------------ modelo y prefab de la puerta
    static void RemapModel(StringBuilder log)
    {
        ModelImporter mi = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (mi == null) throw new Exception("No se encontro " + ModelPath);
        bool ok = mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
        mi.SaveAndReimport();
        log.AppendLine("modelo reimportado, remap de materiales: " + ok);

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.name != "SM_DoorLeaf" && mf.name != "SM_DoorFrame") continue;
            Vector2[] uv = mf.sharedMesh.uv;
            Vector2 mn = new Vector2(1e9f, 1e9f), mx = new Vector2(-1e9f, -1e9f);
            foreach (Vector2 u in uv) { mn = Vector2.Min(mn, u); mx = Vector2.Max(mx, u); }
            Renderer r = mf.GetComponent<Renderer>();
            log.AppendLine(mf.name + " uv0 min=" + mn.ToString("F3") + " max=" + mx.ToString("F3")
                + " material=" + (r && r.sharedMaterial ? r.sharedMaterial.name : "-"));
        }
    }

    // ------------------------------------------------------------------ capturas de evidencia
    // Renderiza la escena del nivel con una camara temporal (sin guardar la escena) a Docs/Evidencias_Fase3.
    static void Capture(StringBuilder log)
    {
        const string LevelScene = "Assets/Scenes/SC_Casa_Level01.unity";
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(LevelScene, UnityEditor.SceneManagement.OpenSceneMode.Single);
        string dir = Path.Combine(ProjectRoot, "Docs", "Evidencias_Fase3");
        Directory.CreateDirectory(dir);
        var shots = new[]
        {
            new { file = "03_unity_puerta_principal.png", pos = new Vector3(11.3f, 1.45f, -1.9f), look = new Vector3(10f, 1.15f, 0.25f) },
            new { file = "06_unity_puerta_sala_cerca.png", pos = new Vector3(10.9f, 1.3f, 12.6f), look = new Vector3(10f, 1.15f, 14.75f) },
            new { file = "04_unity_muro_y_piedra_rasante.png", pos = new Vector3(-2.5f, 0.6f, 6f), look = new Vector3(0.3f, 0.6f, 11f) },
            new { file = "05_unity_interior_sala.png", pos = new Vector3(17.5f, 1.6f, 2.5f), look = new Vector3(5f, 0.8f, 10f) },
        };
        GameObject go = new GameObject("CAM_Evidencia_Tmp");
        Camera cam = go.AddComponent<Camera>();
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.05f;
        RenderTexture rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        try
        {
            foreach (var s in shots)
            {
                go.transform.position = s.pos;
                go.transform.LookAt(s.look);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                img.Apply();
                File.WriteAllBytes(Path.Combine(dir, s.file), img.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(img);
                log.AppendLine("captura: Docs/Evidencias_Fase3/" + s.file);
            }
        }
        finally
        {
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static void UpdateDoorPrefab(StringBuilder log)
    {
        Material door = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Door.mat");
        GameObject root = PrefabUtility.LoadPrefabContents(DoorPrefab);
        try
        {
            int n = 0;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name != "Leaf" && r.name != "Frame") continue;
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = door;
                r.sharedMaterials = ms;
                n++;
            }
            PrefabUtility.SaveAsPrefabAsset(root, DoorPrefab);
            log.AppendLine("PF_Door_Main: M_Door asignado a " + n + " renderers (Leaf, Frame)");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
#endif
