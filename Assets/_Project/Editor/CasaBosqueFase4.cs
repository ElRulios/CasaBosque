#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Fase 4 - Interactividad, iluminacion y presentacion.
//  1) PF_Door_Main: Trigger Collider en la raiz + DoorInteraction (E + Slerp 90 grados) + Rigidbody cinematico en la bisagra.
//  2) PF_Player: CharacterController + FirstPersonController (Input System) + camara con post-procesado + HUD.
//  3) Escena SC_Casa_Level01: jugador en el SpawnPoint, sol, cielo, niebla, luces por habitacion con lampara
//     e interruptor (LightSwitch), faroles exteriores con parpadeo (TorchFlicker), reflection probes,
//     Global Volume (Bloom, Tonemapping ACES, Color Adjustments, Vignette), terreno definitivo y camino.
//  4) Build Settings con la escena del nivel y capturas en Docs/Evidencias_Fase4.
// Menu CasaBosque/Fase 4 o "fase4" en run_task.txt. Reporte en unity_report_fase4.txt.
[InitializeOnLoad]
public static class CasaBosqueFase4
{
    const string ScenePath = "Assets/Scenes/SC_Casa_Level01.unity";
    const string PrefabDir = "Assets/_Project/Prefabs";
    const string Art = "Assets/_Project/Art";
    const string MatDir = Art + "/Materials";
    const string ShaderPath = "Assets/_Project/Shaders/SG_PBR_Detail.shadergraph";
    const string SettingsDir = "Assets/_Project/Settings";

    static double nextPoll;
    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }
    static string FlagPath { get { return Path.Combine(ProjectRoot, "run_task.txt"); } }

    static CasaBosqueFase4() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(FlagPath)) return;
        string task = File.ReadAllText(FlagPath).Trim();
        if (task == "fase4") { File.Delete(FlagPath); Run(); }
        else if (task == "fase4_capture") { File.Delete(FlagPath); RunCapture(); }
    }

    [MenuItem("CasaBosque/Fase 4 - Interactividad e iluminacion")]
    static void Run()
    {
        StringBuilder log = new StringBuilder();
        string head;
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            UpdateDoorPrefab(log);
            UpdateGoalPrefab(log);
            GameObject player = CreatePlayerPrefab(log);
            VolumeProfile profile = CreateVolumeProfile(log);
            Material grass = CreateGrassMaterial(log);
            Material sky = CreateSkybox();
            GameObject[] trees = CreateTreePrefabs(log);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildScene(player, profile, grass, sky, trees, log);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            BakeProbes(log);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("escena guardada: " + ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            log.AppendLine("Build Settings: " + ScenePath);
            AssetDatabase.SaveAssets();
            Capture(log);
            head = "OK fase4\n";
        }
        catch (Exception e) { head = "ERROR fase4\n" + e + "\n"; }
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_fase4.txt"), head + log);
        Debug.Log("[CasaBosqueFase4] terminado");
    }

    static void RunCapture()
    {
        StringBuilder log = new StringBuilder();
        string head;
        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Capture(log);
            head = "OK fase4_capture\n";
        }
        catch (Exception e) { head = "ERROR fase4_capture\n" + e + "\n"; }
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_fase4.txt"), head + log);
    }

    // ------------------------------------------------------------------ prefabs
    static void UpdateDoorPrefab(StringBuilder log)
    {
        string path = PrefabDir + "/PF_Door_Main.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform pivot = root.transform.Find("DoorPivot");
            Transform zone = root.transform.Find("TriggerZone");
            BoxCollider trig = root.GetComponent<BoxCollider>();
            if (trig == null) trig = root.AddComponent<BoxCollider>();
            if (zone != null)
            {
                BoxCollider src = zone.GetComponent<BoxCollider>();
                trig.center = zone.localPosition + src.center;
                trig.size = src.size;
                UnityEngine.Object.DestroyImmediate(zone.gameObject);
            }
            trig.center = new Vector3(0f, 1.25f, 0f);
            trig.size = new Vector3(2.2f, 2.5f, 4f);     // 2 m a cada lado de la puerta
            trig.isTrigger = true;

            DoorInteraction door = root.GetComponent<DoorInteraction>();
            if (door == null) door = root.AddComponent<DoorInteraction>();
            door.pivot = pivot;
            door.leaf = pivot.Find("Leaf").GetComponent<Renderer>();
            door.openAngle = 90f;
            door.speed = 4f;

            Rigidbody rb = pivot.GetComponent<Rigidbody>();
            if (rb == null) rb = pivot.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            PrefabUtility.SaveAsPrefabAsset(root, path);
            log.AppendLine("PF_Door_Main: trigger " + trig.size.ToString("F2") + " en la raiz, DoorInteraction, Rigidbody cinematico en DoorPivot");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void UpdateGoalPrefab(StringBuilder log)
    {
        string path = PrefabDir + "/PF_Goal_Trigger.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (root.GetComponent<GoalTrigger>() == null) root.AddComponent<GoalTrigger>();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            log.AppendLine("PF_Goal_Trigger: GoalTrigger");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static GameObject CreatePlayerPrefab(StringBuilder log)
    {
        GameObject p = new GameObject("PF_Player");
        p.tag = "Player";
        CharacterController cc = p.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.32f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 50f;
        cc.skinWidth = 0.03f;
        cc.minMoveDistance = 0f;

        GameObject camGo = new GameObject("PlayerCamera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(p.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 300f;
        camGo.AddComponent<AudioListener>();
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;

        FirstPersonController fpc = p.AddComponent<FirstPersonController>();
        fpc.cameraPivot = camGo.transform;
        p.AddComponent<PlayerHUD>();

        string path = PrefabDir + "/PF_Player.prefab";
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(p, path);
        UnityEngine.Object.DestroyImmediate(p);
        log.AppendLine("PF_Player: CharacterController h=1.8 r=0.32, camara a 1.65 m con post-procesado");
        return asset;
    }

    // ------------------------------------------------------------------ post-procesado
    static T Comp<T>(VolumeProfile p) where T : VolumeComponent
    {
        T c;
        if (!p.TryGet(out c))
        {
            c = p.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
        }
        c.active = true;
        return c;
    }

    static VolumeProfile CreateVolumeProfile(StringBuilder log)
    {
        if (!AssetDatabase.IsValidFolder(SettingsDir)) AssetDatabase.CreateFolder("Assets/_Project", "Settings");
        string path = SettingsDir + "/VP_CasaBosque.asset";
        VolumeProfile p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
        }
        Bloom bloom = Comp<Bloom>(p);
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(0.8f);
        bloom.scatter.Override(0.65f);
        bloom.tint.Override(new Color(1f, 0.88f, 0.75f));

        Tonemapping tm = Comp<Tonemapping>(p);
        tm.mode.Override(TonemappingMode.ACES);

        ColorAdjustments ca = Comp<ColorAdjustments>(p);
        ca.postExposure.Override(0.35f);
        ca.contrast.Override(12f);
        ca.saturation.Override(6f);
        ca.colorFilter.Override(new Color(1f, 0.97f, 0.93f));

        WhiteBalance wb = Comp<WhiteBalance>(p);
        wb.temperature.Override(6f);

        Vignette v = Comp<Vignette>(p);
        v.intensity.Override(0.25f);
        v.smoothness.Override(0.45f);

        EditorUtility.SetDirty(p);
        log.AppendLine("VP_CasaBosque: Bloom, Tonemapping ACES, Color Adjustments, White Balance, Vignette");
        return p;
    }

    // ------------------------------------------------------------------ materiales del entorno
    static Material CreateGrassMaterial(StringBuilder log)
    {
        // textura de cesped en pixel art 64x64, igual que el resto del kit (1 repeticion = 2 m)
        string tex = Art + "/Textures/T_Grass.png";
        if (!File.Exists(Path.Combine(ProjectRoot, tex)))
        {
            Color[] pal = { new Color32(74, 112, 46, 255), new Color32(86, 128, 52, 255), new Color32(98, 142, 58, 255),
                            new Color32(64, 98, 42, 255), new Color32(120, 150, 64, 255), new Color32(92, 84, 52, 255) };
            Texture2D t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            System.Random rnd = new System.Random(7);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    // ruido periodico (64 px) para que la textura repita sin costuras
                    float a = Mathf.Sin(x * Mathf.PI * 2f / 64f * 3f) * Mathf.Cos(y * Mathf.PI * 2f / 64f * 2f);
                    float b = Mathf.Sin((x + y) * Mathf.PI * 2f / 64f * 5f);
                    float n = 0.5f + 0.25f * a + 0.15f * b + 0.25f * ((float)rnd.NextDouble() - 0.5f);
                    int i = Mathf.Clamp((int)(n * 4f), 0, 3);
                    Color c = pal[i];
                    double r = rnd.NextDouble();
                    if (r < 0.035) c = pal[4];        // briznas claras
                    else if (r < 0.05) c = pal[5];    // tierra
                    t.SetPixel(x, y, c);
                }
            File.WriteAllBytes(Path.Combine(ProjectRoot, tex), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(tex, ImportAssetOptions.ForceSynchronousImport);
        }
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(tex);
        ti.filterMode = FilterMode.Point;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();

        string path = MatDir + "/M_Grass.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader sg = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (m == null)
        {
            m = new Material(sg);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sg;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.08f);
        m.SetFloat("_Metallic", 0f);
        m.SetColor("_EmissionColor", Color.black);
        UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
        EditorUtility.SetDirty(m);
        log.AppendLine("M_Grass: SG_PBR_Detail + T_Grass (pixel art 64x64, Point)");
        return m;
    }

    // ------------------------------------------------------------------ arboles (modelados en Blender, coleccion PROPS)
    static Material PixelMaterial(string name, string texName, float smooth)
    {
        string tex = Art + "/Textures/" + texName + ".png";
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(tex);
        if (ti == null) throw new Exception("Falta la textura " + tex);
        ti.filterMode = FilterMode.Point;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        string path = MatDir + "/" + name + ".mat";
        Shader sg = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sg); AssetDatabase.CreateAsset(m, path); }
        m.shader = sg;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.SetColor("_EmissionColor", Color.black);
        UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject[] CreateTreePrefabs(StringBuilder log)
    {
        PixelMaterial("M_Leaves", "T_Leaves", 0.12f);
        PixelMaterial("M_Pine", "T_Pine", 0.1f);
        AssetDatabase.SaveAssets();
        const string model = Art + "/Blender/Assets.blend";
        ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(model);
        mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
        mi.SaveAndReimport();
        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(model);
        List<GameObject> list = new List<GameObject>();
        foreach (string n in new[] { "SM_Tree_Pine", "SM_Tree_Round" })
        {
            Transform src = null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) { src = t; break; }
            if (src == null) throw new Exception("El modelo no trae " + n + " (reimportar Assets.blend)");
            GameObject g = new GameObject("PF_" + n.Substring(3));
            GameObject mesh = new GameObject("Mesh");
            mesh.transform.SetParent(g.transform, false);
            mesh.transform.localRotation = src.localRotation;
            mesh.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
            MeshRenderer mr = mesh.AddComponent<MeshRenderer>();
            mr.sharedMaterials = src.GetComponent<MeshRenderer>().sharedMaterials;
            CapsuleCollider cc = g.AddComponent<CapsuleCollider>();   // solo el tronco bloquea al jugador
            cc.radius = 0.25f;
            cc.height = 3f;
            cc.center = new Vector3(0f, 1.5f, 0f);
            string path = PrefabDir + "/" + g.name + ".prefab";
            list.Add(PrefabUtility.SaveAsPrefabAsset(g, path));
            string mats = string.Join(",", Array.ConvertAll(mr.sharedMaterials, x => x != null ? x.name : "null"));
            log.AppendLine(g.name + ": " + mr.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3 + " tris, materiales " + mats);
            UnityEngine.Object.DestroyImmediate(g);
        }
        return list.ToArray();
    }

    static void ScatterTrees(Transform parent, GameObject[] trees, StringBuilder log)
    {
        Transform g = Group(parent, "Bosque");
        Physics.SyncTransforms();
        System.Random rnd = new System.Random(42);
        int placed = 0, tries = 0;
        List<Vector2> used = new List<Vector2>();
        while (placed < 260 && tries++ < 6000)
        {
            float x = 10f + ((float)rnd.NextDouble() - 0.5f) * 180f;
            float z = 18f + ((float)rnd.NextDouble() - 0.5f) * 180f;
            // claro alrededor de la casa y del camino de llegada
            float dx = Mathf.Max(-6f - x, 0f, x - 26f), dz = Mathf.Max(-20f - z, 0f, z - 46f);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < 1f) continue;
            if (x > 4f && x < 16f && z < -18f && z > -45f) continue;          // vista desde la llegada
            if ((float)rnd.NextDouble() > Mathf.Clamp01(0.25f + d / 25f)) continue;   // mas denso lejos de la casa
            Vector2 p = new Vector2(x, z);
            bool near = false;
            foreach (Vector2 u in used) if ((u - p).sqrMagnitude < 9f) { near = true; break; }
            if (near) continue;
            RaycastHit hit;
            if (!Physics.Raycast(new Vector3(x, 50f, z), Vector3.down, out hit, 100f)) continue;
            GameObject prefab = trees[(float)rnd.NextDouble() < 0.6f ? 0 : 1];
            GameObject t = Inst(prefab.name, g, hit.point - Vector3.up * 0.05f, (float)rnd.NextDouble() * 360f);
            float s = 0.8f + (float)rnd.NextDouble() * 0.7f;
            t.transform.localScale = new Vector3(s, s * (0.9f + (float)rnd.NextDouble() * 0.25f), s);
            used.Add(p);
            placed++;
        }
        log.AppendLine("bosque: " + placed + " arboles (pino y frondoso) dispersos sobre el terreno");
    }

    static Material CreateSkybox()
    {
        string path = MatDir + "/M_Skybox.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetFloat("_SunDisk", 2f);
        m.SetFloat("_SunSize", 0.035f);
        m.SetFloat("_AtmosphereThickness", 1.15f);
        m.SetColor("_SkyTint", new Color(0.52f, 0.56f, 0.62f));
        m.SetColor("_GroundColor", new Color(0.30f, 0.34f, 0.30f));
        m.SetFloat("_Exposure", 1.15f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ escena
    static GameObject Inst(string prefab, Transform parent, Vector3 pos, float yaw)
    {
        GameObject a = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + prefab + ".prefab");
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(a, parent);
        g.transform.position = pos;
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return g;
    }

    static Transform Group(Transform parent, string name)
    {
        GameObject g = new GameObject(name);
        if (parent != null) g.transform.SetParent(parent, false);
        return g.transform;
    }

    static Light PointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range, bool shadows)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        l.shadowStrength = 0.85f;
        l.shadowNearPlane = 0.1f;
        g.AddComponent<UniversalAdditionalLightData>();
        return l;
    }

    static void NoShadows(GameObject g)
    {
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static List<Renderer> LampRenderers(GameObject g)
    {
        List<Renderer> list = new List<Renderer>();
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.name == "M_Lamp") { list.Add(r); break; }
        return list;
    }

    struct Room
    {
        public string name, label;
        public Vector2[] lamps;
        public Vector3 switchPos;
        public float switchYaw;
        public Vector3 probeCenter, probeSize;
    }

    static readonly Color Warm = new Color(1f, 0.80f, 0.58f);
    static readonly Color Fire = new Color(1f, 0.60f, 0.28f);

    static void BuildScene(GameObject playerPrefab, VolumeProfile profile, Material grass, Material sky, GameObject[] trees, StringBuilder log)
    {
        foreach (string groupName in new[] { "Iluminacion", "Jugador", "PostProcesado", "Entorno_Exterior" })
        {
            GameObject old = GameObject.Find(groupName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
        }
        GameObject cam = GameObject.Find("Main Camera");
        if (cam != null) UnityEngine.Object.DestroyImmediate(cam);

        Transform ilum = Group(null, "Iluminacion");

        // --- Sol (Directional Light): tarde, luz calida desde el suroeste
        Light sun = null;
        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { sun = l; break; }
        if (sun == null)
        {
            sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
        }
        sun.name = "Sol";
        sun.transform.SetParent(ilum, true);
        sun.transform.rotation = Quaternion.Euler(34f, 24f, 0f);
        sun.color = new Color(1f, 0.87f, 0.70f);
        sun.intensity = 1.6f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.9f;
        RenderSettings.sun = sun;

        // --- Cielo, luz ambiental y niebla de bosque
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.48f, 0.56f);
        RenderSettings.ambientEquatorColor = new Color(0.30f, 0.33f, 0.30f);
        RenderSettings.ambientGroundColor = new Color(0.13f, 0.12f, 0.10f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.013f;
        RenderSettings.fogColor = new Color(0.56f, 0.62f, 0.60f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

        // --- Interiores: lampara colgante + Point Light por habitacion, interruptor junto a la puerta
        Room[] rooms =
        {
            new Room { name = "Sala", label = "la sala", lamps = new[] { new Vector2(5.5f, 7.5f), new Vector2(14.5f, 7.5f) },
                       switchPos = new Vector3(11.25f, 1.15f, 0.525f), switchYaw = 0f,
                       probeCenter = new Vector3(10f, 1.5f, 7.5f), probeSize = new Vector3(19f, 3f, 14f) },
            new Room { name = "Cocina", label = "la cocina", lamps = new[] { new Vector2(6.2f, 19.9f) },
                       switchPos = new Vector3(11.25f, 1.15f, 15.025f), switchYaw = 0f,
                       probeCenter = new Vector3(6.25f, 1.5f, 19.75f), probeSize = new Vector3(11.5f, 3f, 9.5f) },
            new Room { name = "Bano", label = "el bano", lamps = new[] { new Vector2(16f, 19.9f) },
                       switchPos = new Vector3(12.525f, 1.15f, 21.3f), switchYaw = 90f,
                       probeCenter = new Vector3(16f, 1.5f, 19.75f), probeSize = new Vector3(7f, 3f, 9.5f) },
            new Room { name = "Dormitorio", label = "el dormitorio", lamps = new[] { new Vector2(6f, 32.2f), new Vector2(14f, 32.2f) },
                       switchPos = new Vector3(11.25f, 1.15f, 25.025f), switchYaw = 0f,
                       probeCenter = new Vector3(10f, 1.5f, 32.25f), probeSize = new Vector3(19f, 3f, 14.5f) },
        };
        Transform interior = Group(ilum, "Interior");
        Transform probes = Group(ilum, "ReflectionProbes");
        foreach (Room r in rooms)
        {
            Transform rg = Group(interior, r.name);
            List<Light> lights = new List<Light>();
            List<Renderer> lamps = new List<Renderer>();
            int k = 0;
            foreach (Vector2 p in r.lamps)
            {
                GameObject lamp = Inst("PF_Lantern", rg, new Vector3(p.x, 2.55f, p.y), 0f);
                lamp.name = "Lampara_" + r.name + "_" + (++k);
                NoShadows(lamp);
                lamps.AddRange(LampRenderers(lamp));
                lights.Add(PointLight(rg, "Luz_" + r.name + "_" + k, new Vector3(p.x, 2.72f, p.y), Warm, 2.6f, 9f, true));
            }
            GameObject sw = Inst("PF_Switch", rg, r.switchPos, r.switchYaw);
            sw.name = "Interruptor_" + r.name;
            BoxCollider zone = sw.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, 0.1f, 1.2f);      // del lado de la habitacion (+Z local)
            zone.size = new Vector3(2.4f, 2.6f, 2.4f);
            LightSwitch ls = sw.AddComponent<LightSwitch>();
            ls.lights = lights.ToArray();
            ls.lampRenderers = lamps.ToArray();
            ls.roomName = r.label;
            ls.isOn = true;

            GameObject pg = new GameObject("RP_" + r.name);
            pg.transform.SetParent(probes, false);
            pg.transform.position = r.probeCenter;
            ReflectionProbe rp = pg.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Custom;
            rp.size = r.probeSize;
            rp.boxProjection = true;
            rp.resolution = 128;
            rp.importance = 2;
            rp.blendDistance = 0.5f;
            log.AppendLine("habitacion " + r.name + ": " + lights.Count + " luces, interruptor en " + r.switchPos.ToString("F2"));
        }

        // --- Exterior: faroles del porche y farolas del camino con llama parpadeante
        Transform ext = Group(ilum, "Luces_Exterior");
        Vector3[] lanterns = { new Vector3(8.3f, 0f, -0.55f), new Vector3(11.7f, 0f, -0.55f) };
        int n = 0;
        foreach (Vector3 p in lanterns)
        {
            GameObject g = Inst("PF_Lantern", ext, p, 0f);
            g.name = "Farol_Porche_" + (++n);
            NoShadows(g);
            PointLight(ext, "Llama_Farol_" + n, p + Vector3.up * 0.2f, Fire, 1.8f, 6f, false).gameObject.AddComponent<TorchFlicker>();
        }
        Vector3[] posts = { new Vector3(8.2f, -0.8f, -6.5f), new Vector3(11.8f, -0.8f, -6.5f), new Vector3(8.2f, -0.8f, -12f), new Vector3(11.8f, -0.8f, -12f) };
        n = 0;
        foreach (Vector3 p in posts)
        {
            GameObject g = Inst("PF_Lamppost", ext, p, 0f);
            g.name = "Farola_" + (++n);
            foreach (Renderer r in LampRenderers(g)) r.shadowCastingMode = ShadowCastingMode.Off;
            PointLight(ext, "Llama_Farola_" + n, p + Vector3.up * 1.85f, Fire, 2.2f, 8f, false).gameObject.AddComponent<TorchFlicker>();
        }
        log.AppendLine("exterior: " + lanterns.Length + " faroles + " + posts.Length + " farolas con TorchFlicker");

        // --- Global Volume
        GameObject vol = new GameObject("PostProcesado");
        Volume v = vol.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 1f;
        v.sharedProfile = profile;

        // --- Terreno definitivo (sustituye al plano gris/verde temporal) y camino de piedras
        GameObject tmp = GameObject.Find("Terreno_Temporal");
        if (tmp != null) UnityEngine.Object.DestroyImmediate(tmp);
        Transform outside = Group(null, "Entorno_Exterior");
        BuildTerrain(outside, grass, log);
        ScatterTrees(outside, trees, log);
        Transform path = Group(outside, "Camino");
        System.Random rnd = new System.Random(3);
        int stones = 0;
        for (float z = -4.7f; z > -15.5f; z -= 0.75f, stones++)
        {
            float x = 10f + ((stones % 2 == 0) ? -0.22f : 0.22f);
            Inst("PF_PathStone", path, new Vector3(x, -0.8f, z), (float)rnd.NextDouble() * 360f);
        }
        log.AppendLine("camino: " + stones + " piedras");
        foreach (Transform t in outside.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;

        // --- Jugador en el SpawnPoint mirando a la casa (norte)
        GameObject spawn = GameObject.Find("SpawnPoint");
        Vector3 sp = new Vector3(10f, -0.75f, -14.5f);   // al final del camino, entre las farolas
        Transform jg = Group(null, "Jugador");
        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, jg);
        player.transform.position = sp;
        player.transform.rotation = Quaternion.identity;
        if (spawn != null) spawn.transform.position = sp;
        log.AppendLine("jugador en " + player.transform.position.ToString("F2"));

        int doors = 0;
        foreach (DoorInteraction d in UnityEngine.Object.FindObjectsByType<DoorInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None)) doors++;
        log.AppendLine("puertas con DoorInteraction: " + doors);
    }

    static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    static void BuildTerrain(Transform parent, Material grass, StringBuilder log)
    {
        const float size = 200f, step = 1.25f, baseY = -0.8f;
        int n = Mathf.RoundToInt(size / step) + 1;
        Vector3 origin = new Vector3(10f - size / 2f, 0f, 18f - size / 2f);
        Vector3[] v = new Vector3[n * n];
        Vector2[] uv = new Vector2[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = origin.x + i * step, z = origin.z + j * step;
                // distancia fuera de la zona plana (casa + porche + camino)
                float dx = Mathf.Max(-3f - x, 0f, x - 23f);
                float dz = Mathf.Max(-17f - z, 0f, z - 43f);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                float hills = (Mathf.PerlinNoise(x * 0.035f + 11f, z * 0.035f + 5f) - 0.35f) * 5f
                            + (Mathf.PerlinNoise(x * 0.14f, z * 0.14f) - 0.5f) * 0.7f;
                float y = baseY + Smooth(0f, 18f, d) * hills;
                v[j * n + i] = new Vector3(x, y, z);
                uv[j * n + i] = new Vector2(x * 0.5f, z * 0.5f);   // 0,5 UV/m como el kit
            }
        int[] tris = new int[(n - 1) * (n - 1) * 6];
        int t = 0;
        for (int j = 0; j < n - 1; j++)
            for (int i = 0; i < n - 1; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
        Mesh m = new Mesh { name = "MESH_Terreno", indexFormat = IndexFormat.UInt32 };
        m.vertices = v;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateTangents();
        m.RecalculateBounds();
        string dir = Art + "/Meshes";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Art, "Meshes");
        string mp = dir + "/MESH_Terreno.asset";
        AssetDatabase.DeleteAsset(mp);
        AssetDatabase.CreateAsset(m, mp);

        GameObject g = new GameObject("Terreno");
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        g.AddComponent<MeshRenderer>().sharedMaterial = grass;
        g.AddComponent<MeshCollider>().sharedMesh = m;
        log.AppendLine("terreno: " + size + " x " + size + " m, " + v.Length + " vertices, zona plana alrededor de la casa");
    }

    static void BakeProbes(StringBuilder log)
    {
        string dir = Art + "/Textures/Probes";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Art + "/Textures", "Probes");
        foreach (ReflectionProbe rp in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string p = dir + "/" + rp.name + ".exr";
            if (Lightmapping.BakeReflectionProbe(rp, p))
            {
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
                rp.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(p);
                log.AppendLine("reflection probe horneado: " + p);
            }
            else log.AppendLine("NO se pudo hornear " + rp.name);
        }
    }

    // ------------------------------------------------------------------ capturas
    static void Capture(StringBuilder log)
    {
        string dir = Path.Combine(ProjectRoot, "Docs", "Evidencias_Fase4");
        Directory.CreateDirectory(dir);
        Transform pivot = null;
        GameObject main = GameObject.Find("Puerta_Principal");
        if (main != null) pivot = main.transform.Find("DoorPivot");
        Quaternion closed = pivot != null ? pivot.localRotation : Quaternion.identity;

        var shots = new[]
        {
            new { file = "01_llegada_desde_el_camino.png", pos = new Vector3(10f, 0.9f, -15.5f), look = new Vector3(10f, 1.6f, 0f), open = false },
            new { file = "02_porche_faroles.png", pos = new Vector3(13.2f, 0.9f, -6f), look = new Vector3(10f, 0.9f, -0.5f), open = false },
            new { file = "03_puerta_principal_abierta.png", pos = new Vector3(10.6f, 1.6f, -3.2f), look = new Vector3(10f, 1.2f, 2f), open = true },
            new { file = "04_sala_luces_interiores.png", pos = new Vector3(17.5f, 1.65f, 2f), look = new Vector3(6f, 1f, 9f), open = true },
            new { file = "05_dormitorio.png", pos = new Vector3(2.5f, 1.65f, 26.5f), look = new Vector3(12f, 0.8f, 36f), open = false },
            new { file = "06_vista_general.png", pos = new Vector3(-16f, 14f, -20f), look = new Vector3(10f, 0f, 16f), open = false },
        };
        GameObject go = new GameObject("CAM_Evidencia_Tmp");
        Camera cam = go.AddComponent<Camera>();
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 300f;
        RenderTexture rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
        try
        {
            foreach (var s in shots)
            {
                if (pivot != null)
                    pivot.localRotation = s.open ? closed * Quaternion.Euler(0f, -90f, 0f) : closed;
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
                log.AppendLine("captura: Docs/Evidencias_Fase4/" + s.file);
            }
        }
        finally
        {
            if (pivot != null) pivot.localRotation = closed;
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
#endif
