#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Herramienta de montaje del proyecto Casa en el bosque.
// Se ejecuta sola: vigila el archivo run_stage.txt en la raiz del proyecto.
// Etapas: import | prefabs | assemble. Escribe unity_report_<etapa>.txt en la raiz.
[InitializeOnLoad]
public static class CasaBosqueSetup
{
    const string Art = "Assets/_Project/Art";
    const string TexDir = Art + "/Textures";
    const string MatDir = Art + "/Materials";
    const string ModelPath = Art + "/Blender/Assets.blend";

    static double nextPoll;
    static StringBuilder log;

    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }
    static string FlagPath { get { return Path.Combine(ProjectRoot, "run_stage.txt"); } }

    static CasaBosqueSetup()
    {
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(FlagPath)) return;
        string stage = File.ReadAllText(FlagPath).Trim();
        File.Delete(FlagPath);
        Run(stage);
    }

    [MenuItem("CasaBosque/1 Importar y materiales")]
    static void MenuImport() { Run("import"); }

    [MenuItem("CasaBosque/2 Crear prefabs y armar la casa")]
    static void MenuAll() { Run("all"); }

    static void Run(string stage)
    {
        log = new StringBuilder();
        string head;
        try
        {
            switch (stage)
            {
                case "import": Import(); break;
                case "prefabs": Prefabs(); break;
                case "assemble": Assemble(); break;
                case "all": Prefabs(); Assemble(); break;
                default: log.AppendLine("etapa desconocida: " + stage); break;
            }
            head = "OK " + stage + "\n";
        }
        catch (Exception e)
        {
            head = "ERROR " + stage + "\n" + e + "\n";
        }
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_" + stage + ".txt"), head + log);
        Debug.Log("[CasaBosqueSetup] etapa " + stage + " terminada");
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    static void Import()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 1) Texturas: look pixelado
        int nTex = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 128;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.SaveAndReimport();
            nTex++;
        }
        log.AppendLine("texturas configuradas (Point, sin compresion, 128): " + nTex);

        // 2) Materiales URP Lit con la misma paleta
        EnsureFolder(Art, "Materials");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) throw new Exception("No se encontro el shader URP/Lit: el proyecto no usa URP?");
        string[] names = { "M_WoodWall", "M_WoodDark", "M_WoodFloor", "M_RoofTile", "M_Stone", "M_Fabric", "M_Ceramic", "M_Metal", "M_Glass", "M_Lamp" };
        foreach (string m in names)
        {
            string path = MatDir + "/" + m + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = lit;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_" + m.Substring(2) + ".png");
            if (tex == null) log.AppendLine("FALTA textura para " + m);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (m == "M_Lamp")
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1f, 0.78f, 0.4f) * 1.5f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
        log.AppendLine("materiales M_* creados: " + names.Length);

        // 3) Importador del modelo: usar los materiales del proyecto por nombre, UV de lightmap
        ModelImporter mi = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (mi == null) throw new Exception("No se encontro " + ModelPath);
        bool remap = mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
        mi.generateSecondaryUV = true;
        mi.addCollider = false;
        mi.bakeAxisConversion = true;
        mi.SaveAndReimport();
        log.AppendLine("SearchAndRemapMaterials: " + remap);

        // 4) Reporte de lo que Unity importo
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        log.AppendLine("modelo raiz: " + model.name + " scale=" + model.transform.localScale + " rot=" + model.transform.localEulerAngles);
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            MeshFilter mf = t.GetComponent<MeshFilter>();
            MeshRenderer mr = t.GetComponent<MeshRenderer>();
            string extra = "";
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                extra = " mesh size=" + b.size.ToString("F3") + " center=" + b.center.ToString("F3") + " submeshes=" + mf.sharedMesh.subMeshCount + " uv=" + (mf.sharedMesh.uv.Length > 0);
            }
            if (mr != null)
            {
                List<string> ms = new List<string>();
                foreach (Material m in mr.sharedMaterials) ms.Add(m != null ? m.name : "NULL");
                extra += " mats=[" + string.Join(",", ms.ToArray()) + "]";
            }
            log.AppendLine(t.name + " parent=" + (t.parent != null ? t.parent.name : "-") + " lpos=" + t.localPosition.ToString("F3") + " lrot=" + t.localEulerAngles.ToString("F1") + " lscale=" + t.localScale.ToString("F3") + extra);
        }
    }

    // ------------------------------------------------------------------
    //  PREFABS
    //  Unity importa cada malla con rotacion local (270,0,0): Blender Z-up.
    //  Mapeo verificado: Blender (x,y,z) -> Unity (-x, z, -y).
    //  Cada prefab es una raiz vertical (identidad) con un hijo "Mesh" rotado.
    // ------------------------------------------------------------------
    const string PrefabDir = "Assets/_Project/Prefabs";
    const string ScenePath = "Assets/Scenes/SC_Casa_Level01.unity";

    static Transform FindIn(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static GameObject MeshHolder(Transform parent, string name, Transform src, Quaternion rot, bool collider)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localRotation = rot;
        MeshFilter smf = src.GetComponent<MeshFilter>();
        MeshRenderer smr = src.GetComponent<MeshRenderer>();
        g.AddComponent<MeshFilter>().sharedMesh = smf.sharedMesh;
        g.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
        if (collider)
        {
            BoxCollider bc = g.AddComponent<BoxCollider>();
            bc.center = smf.sharedMesh.bounds.center;
            bc.size = smf.sharedMesh.bounds.size;
        }
        return g;
    }

    static void AddBox(GameObject g, Vector3 center, Vector3 size, bool trigger)
    {
        BoxCollider bc = g.AddComponent<BoxCollider>();
        bc.center = center;
        bc.size = size;
        bc.isTrigger = trigger;
    }

    static void SavePrefab(GameObject root, string name)
    {
        PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + name + ".prefab");
        UnityEngine.Object.DestroyImmediate(root);
    }

    // Correccion de ejes: los prefabs siempre usan el mapeo Blender (x,y,z) -> Unity (-x, z, -y).
    // Segun la importacion, Unity puede entregar el modelo girado 180 grados en Y; se detecta con
    // SM_Wall_2x3_Window, que en Blender esta en x = +3.
    static Quaternion axisFix = Quaternion.identity;

    static void Prefabs()
    {
        EnsureFolder("Assets/_Project", "Prefabs");
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) throw new Exception("No se encontro el modelo " + ModelPath);
        Transform probe = FindIn(model.transform, "SM_Wall_2x3_Window");
        axisFix = (probe != null && probe.localPosition.x > 0f) ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        log.AppendLine("correccion de ejes aplicada: " + (axisFix == Quaternion.identity ? "ninguna" : "180 en Y"));

        // nombre del mesh -> necesita collider
        Dictionary<string, bool> simple = new Dictionary<string, bool>();
        string[] withCol = { "Wall_2x3", "Wall_2x3_Window", "Wall_1x3", "Wall_0.5x3", "Pillar_1x3", "Floor_4x4", "Foundation_4x4",
            "Ceiling_4x4", "Porch", "Step", "Railing", "Railing_1.5",
            "Bed_King", "Nightstand", "Wardrobe", "Desk", "Stove", "KitchenCounter", "Washer", "Shower", "Toilet", "Sink",
            "Sofa", "Armchair", "TVStand", "DiningTable", "Lamppost" };
        string[] noCol = { "Roof_Slope", "Gable", "Chimney", "Window", "PathStone", "Lantern", "Switch", "Cornice_20", "Cornice_40" };
        foreach (string s in withCol) simple["SM_" + s] = true;
        foreach (string s in noCol) simple["SM_" + s] = false;

        int count = 0;
        foreach (KeyValuePair<string, bool> kv in simple)
        {
            Transform src = FindIn(model.transform, kv.Key);
            if (src == null) { log.AppendLine("FALTA en el modelo: " + kv.Key); continue; }
            string pf = "PF_" + kv.Key.Substring(3);
            GameObject root = new GameObject(pf);
            MeshHolder(root.transform, "Mesh", src, axisFix * src.localRotation, kv.Value);
            SavePrefab(root, pf);
            count++;
        }

        // Arco (Geometry Nodes): MeshCollider para poder pasar por debajo
        Transform archS = FindIn(model.transform, "SM_Arch");
        if (archS == null) log.AppendLine("FALTA en el modelo: SM_Arch");
        else
        {
            GameObject arch = new GameObject("PF_Arch");
            GameObject am = MeshHolder(arch.transform, "Mesh", archS, axisFix * archS.localRotation, false);
            am.AddComponent<MeshCollider>().sharedMesh = am.GetComponent<MeshFilter>().sharedMesh;
            SavePrefab(arch, "PF_Arch");
            count++;
        }

        // Puerta: marco + DoorPivot (en la bisagra, vertical) + hoja + manija + zona de trigger
        Transform frameS = FindIn(model.transform, "SM_DoorFrame");
        Transform leafS = FindIn(model.transform, "SM_DoorLeaf");
        Transform handleS = FindIn(model.transform, "SM_DoorHandle");
        GameObject door = new GameObject("PF_Door_Main");
        MeshHolder(door.transform, "Frame", frameS, axisFix * frameS.localRotation, false);
        GameObject cols = new GameObject("FrameColliders");
        cols.transform.SetParent(door.transform, false);
        AddBox(cols, new Vector3(-0.725f, 1.25f, 0f), new Vector3(0.05f, 2.5f, 0.5f), false);
        AddBox(cols, new Vector3(0.725f, 1.25f, 0f), new Vector3(0.05f, 2.5f, 0.5f), false);
        AddBox(cols, new Vector3(0f, 2.475f, 0f), new Vector3(1.5f, 0.05f, 0.5f), false);
        GameObject pivot = new GameObject("DoorPivot");
        pivot.transform.SetParent(door.transform, false);
        pivot.transform.localPosition = axisFix * (frameS.localRotation * leafS.localPosition);
        GameObject leaf = MeshHolder(pivot.transform, "Leaf", leafS, axisFix * frameS.localRotation * leafS.localRotation, true);
        GameObject handle = MeshHolder(leaf.transform, "Handle", handleS, handleS.localRotation, false);
        handle.transform.localPosition = handleS.localPosition;
        GameObject trig = new GameObject("TriggerZone");
        trig.transform.SetParent(door.transform, false);
        AddBox(trig, new Vector3(0f, 1.25f, 0f), new Vector3(2f, 2.5f, 3f), true);
        SavePrefab(door, "PF_Door_Main");
        count++;

        // Trigger de meta (sin malla visible)
        GameObject goal = new GameObject("PF_Goal_Trigger");
        AddBox(goal, new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f), true);
        SavePrefab(goal, "PF_Goal_Trigger");
        count++;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        log.AppendLine("prefabs creados: " + count);
    }

    // ------------------------------------------------------------------
    //  ENSAMBLAJE segun plano.drawio (40 px = 1 m). Unity: X = este, Z = norte.
    //  Plano (u,v) -> Unity X = u, Z = 40 - v.
    // ------------------------------------------------------------------
    static GameObject Inst(string pf, Transform parent, Vector3 pos, float yaw, Vector3 scale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/PF_" + pf + ".prefab");
        if (prefab == null) throw new Exception("Falta el prefab PF_" + pf);
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        g.transform.localScale = scale;
        return g;
    }

    static Transform Group(Transform parent, string name)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        return g.transform;
    }

    static int wallCount;
    static int windowCount;
    static int fillerCount;

    // Tramos a escala 1:1: muros de 2 m y, al final del tramo, relleno de 1 m y/o 0,5 m.
    // Todos los tramos del plano son multiplos de 0,5 m.
    static void WallRun(Transform walls, Transform windows, bool alongX, float fixedCoord, float a, float b, int[] windowIdx)
    {
        float len = b - a;
        int n2 = Mathf.FloorToInt(len / 2f + 0.001f);
        float rest = len - 2f * n2;
        List<float> pieces = new List<float>();
        for (int i = 0; i < n2; i++) pieces.Add(2f);
        if (rest > 0.99f) { pieces.Add(1f); rest -= 1f; }
        if (rest > 0.49f) { pieces.Add(0.5f); rest -= 0.5f; }
        if (rest > 0.01f) log.AppendLine("AVISO tramo no modular: " + len + " m (sobran " + rest + " m)");
        float cur = a;
        for (int i = 0; i < pieces.Count; i++)
        {
            float w = pieces[i];
            float c = cur + w / 2f;
            cur += w;
            bool win = w > 1.5f && windowIdx != null && Array.IndexOf(windowIdx, i) >= 0;
            Vector3 pos = alongX ? new Vector3(c, 0f, fixedCoord) : new Vector3(fixedCoord, 0f, c);
            float yaw = alongX ? 0f : 90f;
            string pf = win ? "Wall_2x3_Window" : (w > 1.5f ? "Wall_2x3" : (w > 0.75f ? "Wall_1x3" : "Wall_0.5x3"));
            Inst(pf, walls, pos, yaw, Vector3.one);
            wallCount++;
            if (w < 1.5f) fillerCount++;
            if (win)
            {
                Inst("Window", windows, pos + Vector3.up * 0.9f, yaw, Vector3.one);
                windowCount++;
            }
        }
    }

    static float YawFor(Vector2 blenderDir, Vector2 worldDir)
    {
        // Blender (bx,by) -> Unity (-bx,-by) con yaw 0. Yaw Unity: (x,z)->(x cos + z sin, -x sin + z cos)
        Vector2 local = new Vector2(-blenderDir.x, -blenderDir.y);
        float[] ys = { 0f, 90f, 180f, 270f };
        foreach (float y in ys)
        {
            float r = y * Mathf.Deg2Rad;
            Vector2 w = new Vector2(local.x * Mathf.Cos(r) + local.y * Mathf.Sin(r), -local.x * Mathf.Sin(r) + local.y * Mathf.Cos(r));
            if ((w - worldDir).magnitude < 0.01f) return y;
        }
        return 0f;
    }

    static void Prop(Transform parent, string pf, float px, float py, float pw, float ph, Vector2 blenderFront, Vector2 worldFront)
    {
        float cu = (px + pw / 2f - 100f) / 40f;
        float cv = (py + ph / 2f - 50f) / 40f;
        float yaw = (blenderFront == Vector2.zero) ? 0f : YawFor(blenderFront, worldFront);
        Inst(pf, parent, new Vector3(cu, 0f, 40f - cv), yaw, Vector3.one);
    }

    static void Door(Transform parent, Vector3 pos, bool alongX, bool hingeWestOrSouth, string name)
    {
        float[] yaws = alongX ? new float[] { 0f, 180f } : new float[] { 90f, 270f };
        GameObject chosen = null;
        foreach (float y in yaws)
        {
            GameObject g = Inst("Door_Main", parent, pos, y, Vector3.one);
            Vector3 rel = g.transform.Find("DoorPivot").position - pos;
            float coord = alongX ? rel.x : rel.z;
            bool ok = hingeWestOrSouth ? coord < 0f : coord > 0f;
            if (ok) { chosen = g; break; }
            UnityEngine.Object.DestroyImmediate(g);
        }
        if (chosen == null) chosen = Inst("Door_Main", parent, pos, yaws[0], Vector3.one);
        chosen.name = name;
    }

    static void Assemble()
    {
        wallCount = 0; windowCount = 0; fillerCount = 0;
        UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects, UnityEditor.SceneManagement.NewSceneMode.Single);

        GameObject casa = new GameObject("Casa");
        Transform walls = Group(casa.transform, "Muros");
        Transform pillars = Group(casa.transform, "Pilares");
        Transform doors = Group(casa.transform, "Puertas");
        Transform floors = Group(casa.transform, "Suelo");
        Transform ceilings = Group(casa.transform, "Techo");
        Transform roof = Group(casa.transform, "Tejado");
        Transform porch = Group(casa.transform, "Porche");
        Transform windows = Group(casa.transform, "Ventanas");
        Transform props = Group(casa.transform, "Muebles");
        Transform env = Group(casa.transform, "Entorno");

        // Pilares: 4 esquinas + 6 uniones (centros sobre el eje de los muros)
        float[][] pil = {
            new float[]{0.25f,39.75f}, new float[]{19.75f,39.75f}, new float[]{0.25f,0.25f}, new float[]{19.75f,0.25f},
            new float[]{0.25f,24.75f}, new float[]{0.25f,14.75f}, new float[]{19.75f,24.75f}, new float[]{19.75f,14.75f},
            new float[]{12.25f,24.75f}, new float[]{12.25f,14.75f} };
        foreach (float[] p in pil) Inst("Pillar_1x3", pillars, new Vector3(p[0], 0f, p[1]), 0f, Vector3.one);

        // Muros en direccion X (este-oeste)
        WallRun(walls, windows, true, 39.75f, 0.75f, 19.25f, new int[] { 2, 6 });          // norte (dormitorio)
        WallRun(walls, windows, true, 24.75f, 0.75f, 9.25f, null);                          // divisoria dormitorio
        WallRun(walls, windows, true, 24.75f, 10.75f, 11.75f, null);
        WallRun(walls, windows, true, 24.75f, 12.75f, 19.25f, null);
        WallRun(walls, windows, true, 14.75f, 0.75f, 9.25f, null);                          // divisoria sala
        WallRun(walls, windows, true, 14.75f, 10.75f, 11.75f, null);
        WallRun(walls, windows, true, 14.75f, 12.75f, 19.25f, null);
        WallRun(walls, windows, true, 0.25f, 0.75f, 9.25f, new int[] { 1 });                // fachada sur
        WallRun(walls, windows, true, 0.25f, 10.75f, 19.25f, new int[] { 2 });
        // Muros en direccion Z (norte-sur)
        WallRun(walls, windows, false, 0.25f, 25.25f, 39.25f, new int[] { 3 });             // oeste
        WallRun(walls, windows, false, 0.25f, 15.25f, 24.25f, null);
        WallRun(walls, windows, false, 0.25f, 0.75f, 14.25f, new int[] { 3 });
        WallRun(walls, windows, false, 19.75f, 25.25f, 39.25f, new int[] { 3 });            // este
        WallRun(walls, windows, false, 19.75f, 15.25f, 24.25f, null);
        WallRun(walls, windows, false, 19.75f, 0.75f, 14.25f, new int[] { 3 });
        WallRun(walls, windows, false, 12.25f, 20.75f, 24.25f, null);                       // cocina | bano
        WallRun(walls, windows, false, 12.25f, 15.25f, 19.25f, null);

        // Puertas (bisagra al oeste en las 3 de eje X; al sur en la del eje Z)
        Door(doors, new Vector3(10f, 0f, 0.25f), true, true, "Puerta_Principal");
        Door(doors, new Vector3(10f, 0f, 14.75f), true, true, "Puerta_Sala");
        Door(doors, new Vector3(10f, 0f, 24.75f), true, true, "Puerta_Dormitorio");
        Door(doors, new Vector3(12.25f, 0f, 20f), false, true, "Puerta_Cocina_Bano");

        // Suelo: 5 x 10 losas de 4x4x0,2 (cara superior en y=0) y cimiento de piedra 4x4x0,6 en el perimetro
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 10; j++)
            {
                Inst("Floor_4x4", floors, new Vector3(2f + 4f * i, -0.2f, 2f + 4f * j), 0f, Vector3.one);
                if (i == 0 || i == 4 || j == 0 || j == 9)
                    Inst("Foundation_4x4", floors, new Vector3(2f + 4f * i, -0.8f, 2f + 4f * j), 0f, Vector3.one);
            }
        // Techo: 50 losas sobre los muros
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 10; j++)
                Inst("Ceiling_4x4", ceilings, new Vector3(2f + 4f * i, 3.0f, 2f + 4f * j), 0f, Vector3.one);

        // Tejado a dos aguas, hastiales y chimenea
        Inst("Roof_Slope", roof, new Vector3(0f, 3.2f, 20f), 270f, Vector3.one);
        Inst("Roof_Slope", roof, new Vector3(20f, 3.2f, 20f), 90f, Vector3.one);
        Inst("Gable", roof, new Vector3(10f, 3.2f, 0.25f), 0f, Vector3.one);
        Inst("Gable", roof, new Vector3(10f, 3.2f, 39.75f), 0f, Vector3.one);
        Inst("Chimney", roof, new Vector3(3f, 4.7f, 28f), 0f, Vector3.one);
        // Cornisas (Geometry Nodes) en la cara exterior de los muros, bajo el alero (y 2,75 a 3,2)
        Inst("Cornice_20", roof, new Vector3(10f, 2.75f, 0f), 180f, Vector3.one);
        Inst("Cornice_20", roof, new Vector3(10f, 2.75f, 40f), 0f, Vector3.one);
        Inst("Cornice_40", roof, new Vector3(20f, 2.75f, 20f), 90f, Vector3.one);
        Inst("Cornice_40", roof, new Vector3(0f, 2.75f, 20f), 270f, Vector3.one);

        // Porche, escalones y barandillas (entrada sur, Z < 0)
        Inst("Porch", porch, new Vector3(10f, -0.8f, -1.5f), 0f, Vector3.one);                 // porche de 0,8 m
        for (int i = 0; i < 3; i++)                                                              // escalones apilados (0,2 m c/u)
            for (int k = 0; k < 3 - i; k++)
                Inst("Step", porch, new Vector3(10f, -0.8f + 0.2f * k, -3.2f - 0.4f * i), 0f, Vector3.one);
        Inst("Railing_1.5", porch, new Vector3(7.75f, 0f, -2.95f), 0f, Vector3.one);
        Inst("Railing_1.5", porch, new Vector3(12.25f, 0f, -2.95f), 0f, Vector3.one);
        Inst("Railing_1.5", porch, new Vector3(7.05f, 0f, -0.75f), 90f, Vector3.one);
        Inst("Railing_1.5", porch, new Vector3(7.05f, 0f, -2.25f), 90f, Vector3.one);
        Inst("Railing_1.5", porch, new Vector3(12.95f, 0f, -0.75f), 90f, Vector3.one);
        Inst("Railing_1.5", porch, new Vector3(12.95f, 0f, -2.25f), 90f, Vector3.one);
        Inst("Arch", porch, new Vector3(10f, 0f, -2.85f), 0f, Vector3.one);                    // arco de entrada sobre los escalones

        // Muebles segun el plano (px del drawio). Frente en Blender, direccion de frente deseada en el mundo.
        Vector2 none = Vector2.zero;
        Vector2 E = new Vector2(1f, 0f), W = new Vector2(-1f, 0f), N = new Vector2(0f, 1f), S = new Vector2(0f, -1f);
        Prop(props, "Bed_King", 420, 100, 160, 100, new Vector2(1f, 0f), S);      // cabecera al muro norte
        Prop(props, "Nightstand", 360, 130, 40, 40, none, none);
        Prop(props, "Nightstand", 600, 130, 40, 40, none, none);
        Prop(props, "Wardrobe", 780, 250, 80, 160, none, none);
        Prop(props, "Desk", 150, 272, 80, 160, none, none);
        Prop(props, "Stove", 140, 690, 100, 60, none, none);
        Prop(props, "KitchenCounter", 250, 835, 160, 40, none, none);              // geometria sin rotar del plano: el centro es el mismo
        Prop(props, "Washer", 140, 935, 60, 80, new Vector2(1f, 0f), E);           // puerta redonda hacia el este
        Prop(props, "Shower", 636, 915, 220, 100, new Vector2(0f, 1f), N);
        Prop(props, "Toilet", 790, 690, 40, 60, new Vector2(0f, 1f), S);
        Prop(props, "Sink", 640, 690, 60, 40, none, none);
        Prop(props, "Sofa", 340, 1230, 80, 200, new Vector2(1f, 0f), W);           // mira al televisor (oeste)
        Prop(props, "Armchair", 220, 1190, 80, 60, new Vector2(1f, 0f), E);        // frente al sofa
        Prop(props, "TVStand", 140, 1250, 40, 160, new Vector2(1f, 0f), E);
        Prop(props, "DiningTable", 650, 1290, 140, 150, none, none);
        Inst("Goal_Trigger", props, new Vector3(10f, 0f, 35f), 0f, Vector3.one);

        // Entorno minimo para poder probar: terreno temporal y punto de inicio
        EnsureFolder("Assets/_Project/Art", "Materials");
        string gpath = MatDir + "/M_GrassTemp.mat";
        Material gm = AssetDatabase.LoadAssetAtPath<Material>(gpath);
        if (gm == null)
        {
            gm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(gm, gpath);
        }
        gm.SetColor("_BaseColor", new Color(0.43f, 0.70f, 0.25f));
        gm.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(gm);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Terreno_Temporal";
        ground.transform.SetParent(env, false);
        ground.transform.position = new Vector3(10f, -0.8f, 18f);
        ground.transform.localScale = new Vector3(9f, 1f, 12f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = gm;
        GameObject spawn = new GameObject("SpawnPoint");
        spawn.transform.SetParent(env, false);
        spawn.transform.position = new Vector3(10f, -0.8f, -8f);

        // Camara de prueba en el spawn mirando al norte
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(10f, 0.8f, -8f);
            cam.transform.rotation = Quaternion.identity;
        }

        // Estatico todo lo arquitectonico (no las puertas ni el trigger)
        foreach (Transform grp in new Transform[] { walls, pillars, floors, ceilings, roof, porch, windows, env })
            foreach (Transform t in grp.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;

        // Reporte
        Bounds all = new Bounds(Vector3.zero, Vector3.zero);
        bool first = true;
        foreach (Renderer r in casa.GetComponentsInChildren<Renderer>())
        {
            if (r.gameObject.name == "Terreno_Temporal") continue;
            if (first) { all = r.bounds; first = false; } else all.Encapsulate(r.bounds);
        }
        log.AppendLine("muros colocados: " + wallCount + " (ventanas: " + windowCount + ", rellenos 1 m / 0,5 m: " + fillerCount + ")");
        int scaled = 0;
        foreach (Transform t in casa.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Terreno_Temporal" || !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue;
            if ((t.localScale - Vector3.one).sqrMagnitude > 1e-6f) { scaled++; log.AppendLine("ESCALADO: " + t.name + " " + t.localScale.ToString("F3")); }
        }
        log.AppendLine("instancias de prefab con escala distinta de 1: " + scaled);
        log.AppendLine("pilares: " + pillars.childCount + " | puertas: " + doors.childCount + " | losas de suelo: " + floors.childCount + " | losas de techo: " + ceilings.childCount);
        log.AppendLine("muebles y trigger: " + props.childCount);
        log.AppendLine("bounds de toda la casa: min=" + all.min.ToString("F2") + " max=" + all.max.ToString("F2"));
        foreach (Transform d in doors)
        {
            Transform pv = d.Find("DoorPivot");
            log.AppendLine(d.name + " pos=" + d.position.ToString("F2") + " yaw=" + d.eulerAngles.y.ToString("F0") + " bisagra=" + pv.position.ToString("F2"));
        }
        foreach (Transform t in roof)
        {
            Renderer r = t.GetComponentInChildren<Renderer>();
            if (r != null) log.AppendLine("tejado " + t.name + " bounds min=" + r.bounds.min.ToString("F2") + " max=" + r.bounds.max.ToString("F2"));
        }
        foreach (Transform t in porch)
        {
            if (t.name != "PF_Arch" && !t.name.StartsWith("PF_Arch")) continue;
            Renderer r = t.GetComponentInChildren<Renderer>();
            if (r != null) log.AppendLine("arco bounds min=" + r.bounds.min.ToString("F2") + " max=" + r.bounds.max.ToString("F2"));
        }
        foreach (Transform t in props)
        {
            Renderer r = t.GetComponentInChildren<Renderer>();
            if (r != null) log.AppendLine("mueble " + t.name + " bounds min=" + r.bounds.min.ToString("F2") + " max=" + r.bounds.max.ToString("F2"));
        }

        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        log.AppendLine("escena guardada: " + ScenePath);
    }
}
#endif
