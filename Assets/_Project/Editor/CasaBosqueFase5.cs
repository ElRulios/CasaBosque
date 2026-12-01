#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Fase 5 - Vida en el interior (se ejecuta despues de la Fase 4).
//  1) Sonidos sintetizados por codigo (WAV en Assets/_Project/Audio): pisadas, puertas, interruptor, fuego,
//     agua, TV, hervor, bosque, papel, reloj, campanitas.
//  2) Materiales (Shader Graph PBR) y prefabs de los props modelados en Blender (fase5_props.py).
//  3) Escena: chimenea, TV, cocina, grifos y ducha (ApplianceToggle), objetos inspeccionables,
//     5 notas coleccionables, decoracion, reloj de pared, sonidos en puertas, interruptores y jugador.
//  4) Capturas en Docs/Evidencias_Fase5.
// Menu CasaBosque/Fase 5 o "fase5" en run_task.txt. Reporte en unity_report_fase5.txt.
[InitializeOnLoad]
public static class CasaBosqueFase5
{
    const string ScenePath = "Assets/Scenes/SC_Casa_Level01.unity";
    const string PrefabDir = "Assets/_Project/Prefabs";
    const string Art = "Assets/_Project/Art";
    const string MatDir = Art + "/Materials";
    const string TexDir = Art + "/Textures";
    const string AudioDir = "Assets/_Project/Audio";
    const string ShaderPath = "Assets/_Project/Shaders/SG_PBR_Detail.shadergraph";
    const string ModelPath = Art + "/Blender/Assets.blend";

    static double nextPoll;
    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }

    static CasaBosqueFase5() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string flag = Path.Combine(ProjectRoot, "run_task.txt");
        if (!File.Exists(flag)) return;
        string task = File.ReadAllText(flag).Trim();
        if (task == "fase5") { File.Delete(flag); Run(); }
        else if (task == "fase5_capture") { File.Delete(flag); RunCapture(); }
    }

    [MenuItem("CasaBosque/Fase 5 - Vida en el interior")]
    static void Run()
    {
        StringBuilder log = new StringBuilder();
        string head;
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Dictionary<string, AudioClip> sfx = MakeAudio(log);
            MakeMaterials(log);
            Dictionary<string, GameObject> pf = MakePrefabs(log);
            UpdatePlayerAndPrefabs(sfx, log);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildScene(pf, sfx, log);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("escena guardada");
            Capture(log);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // descarta el estado temporal de las capturas
            head = "OK fase5\n";
        }
        catch (Exception e) { head = "ERROR fase5\n" + e + "\n"; }
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_fase5.txt"), head + log);
        Debug.Log("[CasaBosqueFase5] terminado");
    }

    static void RunCapture()
    {
        StringBuilder log = new StringBuilder();
        string head;
        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Capture(log);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            head = "OK fase5_capture\n";
        }
        catch (Exception e) { head = "ERROR fase5_capture\n" + e + "\n"; }
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_fase5.txt"), head + log);
    }

    // ================================================================== audio sintetizado
    const int Rate = 22050;
    static System.Random rnd;
    static float N() { return (float)(rnd.NextDouble() * 2.0 - 1.0); }
    static float[] Buf(float s) { return new float[Mathf.CeilToInt(s * Rate)]; }

    static float[] Normalize(float[] s, float peak)
    {
        float m = 1e-6f;
        foreach (float v in s) m = Mathf.Max(m, Mathf.Abs(v));
        for (int i = 0; i < s.Length; i++) s[i] *= peak / m;
        return s;
    }

    // cruza el final con el principio para que el bucle no haga "clic"
    static float[] MakeLoop(float[] s, float fadeSeconds)
    {
        int n = Mathf.Min((int)(fadeSeconds * Rate), s.Length / 3);
        float[] o = new float[s.Length - n];
        Array.Copy(s, o, o.Length);
        for (int i = 0; i < n; i++)
        {
            float a = (float)i / n;
            o[i] = s[i] * a + s[s.Length - n + i] * (1f - a);
        }
        return o;
    }

    static void Fade(float[] s, float inSec, float outSec)
    {
        int a = (int)(inSec * Rate), b = (int)(outSec * Rate);
        for (int i = 0; i < a && i < s.Length; i++) s[i] *= (float)i / a;
        for (int i = 0; i < b && i < s.Length; i++) s[s.Length - 1 - i] *= (float)i / b;
    }

    static void WriteWav(string path, float[] s)
    {
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            int bytes = s.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float v in s) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
        }
    }

    static float[] StepWood(int k)
    {
        float[] s = Buf(0.17f); float lp = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate;
            lp += 0.08f * (N() - lp);
            s[i] = lp * 2.2f * Mathf.Exp(-t * 32f) + Mathf.Sin(2f * Mathf.PI * (85f + k * 17f) * t) * 0.6f * Mathf.Exp(-t * 26f)
                 + N() * 0.25f * Mathf.Exp(-t * 400f);
        }
        return Normalize(s, 0.8f);
    }

    static float[] StepGrass(int k)
    {
        float[] s = Buf(0.24f); float lp = 0f;
        float[] at = { 0f, 0.025f + k * 0.01f, 0.06f + k * 0.012f };
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate, n = N();
            lp += 0.2f * (n - lp);
            float env = 0f;
            foreach (float a in at) if (t >= a) env += Mathf.Exp(-(t - a) * 45f);
            s[i] = (n - lp) * env;
        }
        return Normalize(s, 0.6f);
    }

    static float[] Creak()
    {
        float[] s = Buf(1.1f); float ph = 0f, lp = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate;
            float f = 200f + 90f * Mathf.Sin(2f * Mathf.PI * 1.1f * t) + 35f * Mathf.Sin(2f * Mathf.PI * 6.5f * t);
            ph += f / Rate;
            float saw = 2f * (ph - Mathf.Floor(ph)) - 1f;
            float stick = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 21f * t);
            float x = (saw * stick + N() * 0.15f);
            lp += 0.3f * (x - lp);
            s[i] = lp * Mathf.Min(1f, t / 0.06f) * Mathf.Min(1f, (1.1f - t) / 0.25f);
        }
        return Normalize(s, 0.55f);
    }

    static float[] Thump(float seconds, float freq, float decay, float peak)
    {
        float[] s = Buf(seconds); float lp = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate;
            lp += 0.06f * (N() - lp);
            s[i] = lp * 2f * Mathf.Exp(-t * decay) + Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * decay * 0.8f);
        }
        return Normalize(s, peak);
    }

    static float[] Click(float[] times, float seconds, float freq, float peak)
    {
        float[] s = Buf(seconds);
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate, v = 0f;
            foreach (float a in times)
                if (t >= a) v += N() * Mathf.Exp(-(t - a) * 700f) + Mathf.Sin(2f * Mathf.PI * freq * (t - a)) * Mathf.Exp(-(t - a) * 300f) * 0.6f;
            s[i] = v;
        }
        return Normalize(s, peak);
    }

    static float[] Fire()
    {
        float[] s = Buf(6f); float lp = 0f, lp2 = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float n = N();
            lp += 0.02f * (n - lp);
            lp2 += 0.3f * (n - lp2);
            s[i] = lp * 2.5f + (n - lp2) * 0.04f;
        }
        int crackles = 70;
        for (int c = 0; c < crackles; c++)
        {
            int at = rnd.Next(0, s.Length - Rate / 20);
            float amp = 0.2f + (float)rnd.NextDouble() * 0.7f;
            int len = rnd.Next(Rate / 200, Rate / 60);
            float hp = 0f;
            for (int i = 0; i < len; i++) { float n = N(); hp += 0.5f * (n - hp); s[at + i] += (n - hp) * amp * Mathf.Exp(-i * 8f / len); }
        }
        return Normalize(MakeLoop(s, 0.4f), 0.5f);
    }

    static float[] Water()
    {
        float[] s = Buf(4f); float a = 0f, b = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate, n = N();
            a += 0.35f * (n - a); b += 0.03f * (n - b);
            s[i] = (a - b) * (0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 0.7f * t) + 0.05f * N());
        }
        return Normalize(MakeLoop(s, 0.3f), 0.45f);
    }

    static float[] TvLoop()
    {
        float[] notes = { 523f, 659f, 784f, 659f, 587f, 698f, 880f, 698f };
        float[] s = Buf(4f); float lp = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate;
            int k = Mathf.Min((int)(t / 0.5f), 7);
            float nt = t - k * 0.5f, f = notes[k];
            float tone = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * f * t)) * Mathf.Exp(-nt * 5f) * Mathf.Min(1f, nt / 0.01f);
            float bass = Mathf.Sin(2f * Mathf.PI * f * 0.25f * t) * 0.3f;
            lp += 0.4f * (N() - lp);
            s[i] = tone * 0.5f + bass * 0.3f + lp * 0.05f;
        }
        return Normalize(s, 0.4f);
    }

    static float[] Boil()
    {
        float[] s = Buf(4f); float lp = 0f;
        for (int i = 0; i < s.Length; i++) { lp += 0.05f * (N() - lp); s[i] = lp * 0.6f; }
        for (int c = 0; c < 70; c++)
        {
            int at = rnd.Next(0, s.Length - Rate / 20);
            float f = 280f + (float)rnd.NextDouble() * 600f;
            int len = Rate / 40;
            for (int i = 0; i < len; i++) { float t = (float)i / Rate; s[at + i] += Mathf.Sin(2f * Mathf.PI * f * (1f + t * 6f) * t) * Mathf.Exp(-t * 120f) * 0.5f; }
        }
        return Normalize(MakeLoop(s, 0.3f), 0.35f);
    }

    static float[] Ignite()
    {
        float[] s = Buf(0.7f); float lp = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate;
            lp += Mathf.Lerp(0.02f, 0.25f, Mathf.Min(1f, t / 0.3f)) * (N() - lp);
            s[i] = lp * Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-Mathf.Max(0f, t - 0.25f) * 6f) + (t < 0.01f ? N() * 0.8f : 0f);
        }
        return Normalize(s, 0.5f);
    }

    static float[] Forest()
    {
        float[] s = Buf(16f); float lp = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate;
            lp += 0.004f * (N() - lp);
            s[i] = lp * 6f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 8f) + 0.1f * Mathf.Sin(2f * Mathf.PI * t / 2.3f));
        }
        for (int bird = 0; bird < 9; bird++)
        {
            float start = 0.5f + (float)rnd.NextDouble() * 14.5f;
            float f0 = 2300f + (float)rnd.NextDouble() * 1800f;
            int syll = rnd.Next(2, 6);
            for (int k = 0; k < syll; k++)
            {
                float st = start + k * 0.11f;
                int a = (int)(st * Rate), len = (int)(0.06f * Rate);
                float ph = 0f;
                for (int i = 0; i < len && a + i < s.Length; i++)
                {
                    float t = (float)i / len;
                    ph += f0 * (1f + 0.35f * t) / Rate;
                    s[a + i] += Mathf.Sin(2f * Mathf.PI * ph) * Mathf.Sin(Mathf.PI * t) * 0.25f;
                }
            }
        }
        return Normalize(MakeLoop(s, 1f), 0.5f);
    }

    static float[] Paper()
    {
        float[] s = Buf(0.45f); float lp = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate, n = N();
            lp += 0.3f * (n - lp);
            float gate = (Mathf.PerlinNoise(t * 60f, 3.3f) > 0.55f ? 1f : 0.15f) * Mathf.Sin(Mathf.PI * t / 0.45f);
            s[i] = (n - lp) * gate;
        }
        return Normalize(s, 0.5f);
    }

    static float[] Chime(float[] freqs, float spacing, float seconds, float peak)
    {
        float[] s = Buf(seconds);
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / Rate, v = 0f;
            for (int k = 0; k < freqs.Length; k++)
            {
                float tt = t - k * spacing;
                if (tt < 0f) continue;
                v += (Mathf.Sin(2f * Mathf.PI * freqs[k] * tt) + 0.3f * Mathf.Sin(2f * Mathf.PI * freqs[k] * 2.01f * tt)) * Mathf.Exp(-tt * 4f);
            }
            s[i] = v;
        }
        Fade(s, 0.002f, 0.05f);
        return Normalize(s, peak);
    }

    static Dictionary<string, AudioClip> MakeAudio(StringBuilder log)
    {
        if (!AssetDatabase.IsValidFolder(AudioDir)) AssetDatabase.CreateFolder("Assets/_Project", "Audio");
        rnd = new System.Random(2024);
        var gen = new Dictionary<string, float[]>
        {
            { "SFX_Step_Wood_1", StepWood(0) }, { "SFX_Step_Wood_2", StepWood(1) }, { "SFX_Step_Wood_3", StepWood(2) },
            { "SFX_Step_Grass_1", StepGrass(0) }, { "SFX_Step_Grass_2", StepGrass(1) }, { "SFX_Step_Grass_3", StepGrass(2) },
            { "SFX_Door_Creak", Creak() }, { "SFX_Door_Close", Thump(0.4f, 70f, 16f, 0.7f) },
            { "SFX_Switch_Click", Click(new[] { 0f, 0.045f }, 0.12f, 2000f, 0.6f) },
            { "SFX_Fire_Loop", Fire() }, { "SFX_Water_Loop", Water() }, { "SFX_TV_Loop", TvLoop() }, { "SFX_Boil_Loop", Boil() },
            { "SFX_Ignite", Ignite() }, { "SFX_Forest_Loop", Forest() }, { "SFX_Paper", Paper() },
            { "SFX_Pickup", Thump(0.15f, 320f, 30f, 0.45f) }, { "SFX_Drop", Thump(0.2f, 180f, 25f, 0.5f) },
            { "SFX_Clock_Tick", Click(new[] { 0f }, 0.04f, 3200f, 0.35f) },
            { "SFX_Note_Found", Chime(new[] { 880f, 1320f }, 0.12f, 1.0f, 0.4f) },
            { "SFX_Complete", Chime(new[] { 523f, 659f, 784f, 1046f }, 0.18f, 1.8f, 0.5f) },
        };
        var clips = new Dictionary<string, AudioClip>();
        foreach (var kv in gen)
        {
            string p = AudioDir + "/" + kv.Key + ".wav";
            WriteWav(Path.Combine(ProjectRoot, p), kv.Value);
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
            clips[kv.Key] = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
        }
        log.AppendLine("audio sintetizado: " + clips.Count + " clips WAV en " + AudioDir);
        return clips;
    }

    // ================================================================== materiales
    static Material SgMaterial(string name, string tex, float smooth, Color emission, bool clampUV)
    {
        string tp = TexDir + "/" + tex + ".png";
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(tp);
        if (ti == null) throw new Exception("Falta la textura " + tp);
        ti.filterMode = FilterMode.Point;
        ti.wrapMode = clampUV ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        Shader sg = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sg); AssetDatabase.CreateAsset(m, path); }
        m.shader = sg;
        Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        m.SetTexture("_BaseMap", t);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.SetColor("_EmissionColor", emission);
        if (emission.maxColorComponent > 0f) m.SetTexture("_EmissionMap", t);
        UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material FxMaterial(string name, Color color, bool additive)
    {
        string tp = TexDir + "/T_ParticleSoft.png";
        if (!File.Exists(Path.Combine(ProjectRoot, tp)))
        {
            Texture2D t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Mathf.Clamp01(1f - new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, d * d));
                }
            File.WriteAllBytes(Path.Combine(ProjectRoot, tp), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, null, null);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void MakeMaterials(StringBuilder log)
    {
        SgMaterial("M_Paper", "T_Paper", 0.1f, Color.black, true);
        SgMaterial("M_Painting", "T_Painting", 0.2f, Color.black, true);
        SgMaterial("M_Photo", "T_Photo", 0.35f, Color.black, true);
        SgMaterial("M_Book", "T_Book", 0.3f, Color.black, true);
        SgMaterial("M_Books", "T_Books", 0.2f, Color.black, true);
        SgMaterial("M_Rug", "T_Rug", 0.05f, Color.black, true);
        SgMaterial("M_Flowers", "T_Flowers", 0.15f, Color.black, false);
        SgMaterial("M_ClockFace", "T_ClockFace", 0.5f, Color.black, true);
        SgMaterial("M_Ember", "T_Ember", 0.2f, new Color(0.002f, 0.001f, 0f), false);   // emision activa, la sube ApplianceToggle
        SgMaterial("M_Screen", "T_Screen", 0.85f, new Color(0.001f, 0.001f, 0.001f), true);
        FxMaterial("M_FX_Fire", new Color(1f, 0.55f, 0.2f, 0.9f), true);
        FxMaterial("M_FX_Sparkle", new Color(1f, 0.85f, 0.4f, 1f), true);
        FxMaterial("M_FX_Smoke", new Color(0.35f, 0.33f, 0.32f, 0.35f), false);
        FxMaterial("M_FX_Water", new Color(0.75f, 0.88f, 1f, 0.55f), false);
        FxMaterial("M_FX_Steam", new Color(1f, 1f, 1f, 0.22f), false);
        AssetDatabase.SaveAssets();
        log.AppendLine("materiales: 10 PBR (Shader Graph) + 5 de particulas (URP Particles/Unlit)");
    }

    // ================================================================== prefabs
    static Transform FindIn(Transform root, string n)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    static GameObject Holder(Transform parent, string name, Transform src)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localRotation = src.localRotation;
        g.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
        g.AddComponent<MeshRenderer>().sharedMaterials = src.GetComponent<MeshRenderer>().sharedMaterials;
        return g;
    }

    static Dictionary<string, GameObject> MakePrefabs(StringBuilder log)
    {
        ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
        mi.SaveAndReimport();
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);

        string[] solid = { "Fireplace", "Bookshelf", "PlantPot" };
        string[] simple = { "FireLogs", "Pot", "Burners", "Faucet", "ShowerHead", "TVScreen", "Mug", "Vase", "Book", "PhotoFrame",
                            "Note", "Rug", "Painting", "Plates", "Towel" };
        var result = new Dictionary<string, GameObject>();
        List<string> missing = new List<string>();
        foreach (string n in solid) Make(model, n, true, result, missing);
        foreach (string n in simple) Make(model, n, false, result, missing);

        // reloj: esfera + dos agujas con pivote en el centro
        Transform face = FindIn(model.transform, "SM_WallClock"), hh = FindIn(model.transform, "SM_ClockHand_Hour"), mh = FindIn(model.transform, "SM_ClockHand_Minute");
        if (face == null || hh == null || mh == null) missing.Add("SM_WallClock/agujas");
        else
        {
            GameObject root = new GameObject("PF_WallClock");
            Holder(root.transform, "Mesh", face);
            GameObject ph = new GameObject("HandHour"); ph.transform.SetParent(root.transform, false);
            Holder(ph.transform, "Mesh", hh);
            GameObject pm = new GameObject("HandMinute"); pm.transform.SetParent(root.transform, false);
            Holder(pm.transform, "Mesh", mh);
            ClockHands ch = root.AddComponent<ClockHands>();
            ch.hourHand = ph.transform;
            ch.minuteHand = pm.transform;
            result["WallClock"] = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/PF_WallClock.prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }
        if (missing.Count > 0) throw new Exception("El modelo no trae: " + string.Join(", ", missing.ToArray()) + " (reimportar Assets.blend)");
        log.AppendLine("prefabs de props: " + result.Count);
        return result;
    }

    static void Make(GameObject model, string n, bool collider, Dictionary<string, GameObject> result, List<string> missing)
    {
        Transform src = FindIn(model.transform, "SM_" + n);
        if (src == null) { missing.Add("SM_" + n); return; }
        GameObject root = new GameObject("PF_" + n);
        GameObject mesh = Holder(root.transform, "Mesh", src);
        if (collider)
        {
            Bounds b = mesh.GetComponent<MeshFilter>().sharedMesh.bounds;
            BoxCollider bc = mesh.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = b.size;
        }
        result[n] = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/PF_" + n + ".prefab");
        UnityEngine.Object.DestroyImmediate(root);
    }

    static T Comp<T>(GameObject g) where T : Component { T c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }
    static T Comp<T>(Component c) where T : Component { return Comp<T>(c.gameObject); }

    static AudioSource Source3D(GameObject g, AudioClip clip, float volume, bool loop, float maxDistance)
    {
        AudioSource a = g.GetComponent<AudioSource>();
        if (a == null) a = g.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = volume;
        a.loop = loop;
        a.playOnAwake = false;
        a.spatialBlend = 1f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 1f;
        a.maxDistance = maxDistance;
        a.dopplerLevel = 0f;
        return a;
    }

    static void UpdatePlayerAndPrefabs(Dictionary<string, AudioClip> sfx, StringBuilder log)
    {
        // jugador: pisadas, ambiente del bosque
        string pp = PrefabDir + "/PF_Player.prefab";
        GameObject p = PrefabUtility.LoadPrefabContents(pp);
        try
        {
            Transform au = p.transform.Find("Audio");
            if (au == null) { au = new GameObject("Audio").transform; au.SetParent(p.transform, false); }
            AudioSource steps = Comp<AudioSource>(au);
            steps.playOnAwake = false;
            steps.spatialBlend = 0f;
            PlayerFootsteps fs = Comp<PlayerFootsteps>(p);
            fs.source = steps;
            fs.wood = new[] { sfx["SFX_Step_Wood_1"], sfx["SFX_Step_Wood_2"], sfx["SFX_Step_Wood_3"] };
            fs.grass = new[] { sfx["SFX_Step_Grass_1"], sfx["SFX_Step_Grass_2"], sfx["SFX_Step_Grass_3"] };

            Transform amb = p.transform.Find("Ambiente");
            if (amb == null) { amb = new GameObject("Ambiente").transform; amb.SetParent(p.transform, false); }
            AudioSource forest = Comp<AudioSource>(amb);
            forest.clip = sfx["SFX_Forest_Loop"];
            forest.loop = true;
            forest.playOnAwake = true;
            forest.spatialBlend = 0f;
            forest.volume = 0.5f;
            AmbientAudio aa = Comp<AmbientAudio>(p);
            aa.forest = forest;
            PrefabUtility.SaveAsPrefabAsset(p, pp);
        }
        finally { PrefabUtility.UnloadPrefabContents(p); }

        // puertas: crujido al abrir, golpe al cerrar
        string dp = PrefabDir + "/PF_Door_Main.prefab";
        GameObject d = PrefabUtility.LoadPrefabContents(dp);
        try
        {
            DoorInteraction di = d.GetComponent<DoorInteraction>();
            di.sound = Source3D(d, null, 0.9f, false, 18f);
            di.openClip = sfx["SFX_Door_Creak"];
            di.closeClip = sfx["SFX_Door_Close"];
            PrefabUtility.SaveAsPrefabAsset(d, dp);
        }
        finally { PrefabUtility.UnloadPrefabContents(d); }

        string gp = PrefabDir + "/PF_Goal_Trigger.prefab";
        GameObject g = PrefabUtility.LoadPrefabContents(gp);
        try
        {
            GoalTrigger gt = g.GetComponent<GoalTrigger>();
            gt.completeClip = sfx["SFX_Complete"];
            gt.message = "Has encontrado todas las notas y llegado al dormitorio. Recorrido completado.";
            PrefabUtility.SaveAsPrefabAsset(g, gp);
        }
        finally { PrefabUtility.UnloadPrefabContents(g); }
        log.AppendLine("PF_Player: PlayerFootsteps + AmbientAudio | PF_Door_Main: crujido/cierre | PF_Goal_Trigger: requiere las notas");
    }

    // ================================================================== escena
    static GameObject Put(Dictionary<string, GameObject> pf, string key, Transform parent, Vector3 pos, float yaw, string name = null)
    {
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(pf[key], parent);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        if (name != null) g.name = name;
        return g;
    }

    static T Trigger<T>(GameObject g, Vector3 worldCenter, Vector3 worldSize) where T : Component
    {
        BoxCollider bc = g.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = g.transform.InverseTransformPoint(worldCenter);
        Vector3 s = g.transform.InverseTransformVector(worldSize);
        bc.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        return g.AddComponent<T>();
    }

    static Transform Focus(GameObject g, Vector3 world)
    {
        GameObject f = new GameObject("Foco");
        f.transform.SetParent(g.transform, false);
        f.transform.position = world;
        return f.transform;
    }

    static Light PointLight(Transform parent, string name, Vector3 pos, Color c, float intensity, float range, bool shadows)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        l.shadowNearPlane = 0.1f;
        g.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
        return l;
    }

    static ParticleSystem FX(string name, Transform parent, Vector3 pos, string mat, Action<ParticleSystem, ParticleSystemRenderer> cfg)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + mat + ".mat");
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        cfg(ps, r);
        return ps;
    }

    static ParticleSystem.MinMaxGradient Fade(Color a, Color b)
    {
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        return new ParticleSystem.MinMaxGradient(g);
    }

    static ParticleSystem Water(Transform parent, string name, Vector3 pos, float fall, float spread)
    {
        return FX(name, parent, pos, "M_FX_Water", (ps, r) =>
        {
            var m = ps.main;
            m.startLifetime = Mathf.Sqrt(2f * fall / 9.81f);
            m.startSpeed = 0.15f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f);
            m.gravityModifier = 1f;
            m.maxParticles = 600;
            var e = ps.emission; e.rateOverTime = spread > 0.05f ? 320f : 140f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = spread > 0.05f ? 12f : 1.5f; sh.radius = Mathf.Max(0.006f, spread);
            sh.rotation = new Vector3(90f, 0f, 0f);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 2.5f;
            r.velocityScale = 0.04f;
        });
    }

    static ParticleSystem Sparkle(Transform parent, Vector3 pos)
    {
        ParticleSystem ps = FX("Destello", parent, pos, "M_FX_Sparkle", (p, r) =>
        {
            var m = p.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            m.startSpeed = 0.06f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
            m.maxParticles = 20;
            m.playOnAwake = true;
            var e = p.emission; e.rateOverTime = 4f;
            var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.14f;
            var col = p.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(1f, 0.9f, 0.5f), new Color(1f, 0.7f, 0.3f));
        });
        return ps;
    }

    static readonly string[,] Notes =
    {
        { "Porche", "Bienvenida, Lucia",
          "Si estas leyendo esto, encontraste la llave bajo la maceta. La casa es vieja, pero tiene buen corazon.\n\nDeje cinco notas repartidas por la casa. Buscalas: cada una te cuenta algo de este lugar.\n\n- Abuelo Tomas" },
        { "Sala", "La chimenea",
          "Tu abuela y yo levantamos esta chimenea piedra a piedra el invierno en que naciste.\n\nLas noches de tormenta nos sentabamos aqui a escuchar el bosque. Enciendela: la casa se despierta con el fuego." },
        { "Cocina", "El estofado de la abuela",
          "Papas, zanahoria, una hoja de laurel y mucha paciencia. Tu abuela nunca lo escribio, asi que te lo dejo yo.\n\nLa olla sigue en la cocina. Pon el fuego bajo y deja que hierva despacio." },
        { "Bano", "El agua del pozo",
          "El agua llega del pozo que hay detras de la casa. Es fria y dulce.\n\nSi el grifo tose un poco al abrirlo, ten paciencia: siempre acaba saliendo." },
        { "Dormitorio", "La casa es tuya",
          "Este escritorio fue mi rincon favorito: desde aqui veia amanecer entre los pinos.\n\nAhora la casa es tuya. Cuida del bosque y el bosque cuidara de ti.\n\nTe quiere, el abuelo." },
    };

    static void BuildScene(Dictionary<string, GameObject> pf, Dictionary<string, AudioClip> sfx, StringBuilder log)
    {
        GameObject old = GameObject.Find("Vida_Interior");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        Transform root = new GameObject("Vida_Interior").transform;
        Transform deco = new GameObject("Decoracion").transform; deco.SetParent(root, false);
        Transform apps = new GameObject("Aparatos").transform; apps.SetParent(root, false);
        Transform insp = new GameObject("Inspeccionables").transform; insp.SetParent(root, false);
        Transform notes = new GameObject("Notas").transform; notes.SetParent(root, false);
        int toggles = 0;

        // ---------- chimenea (sala, muro norte) + chimenea del tejado encima
        GameObject fp = Put(pf, "Fireplace", apps, new Vector3(4f, 0f, 14.15f), 0f, "Chimenea");
        GameObject logs = Put(pf, "FireLogs", fp.transform, new Vector3(4f, 0.08f, 14.05f), 0f, "Lenos");
        Vector3 fireBase = new Vector3(4f, 0.18f, 14.05f);
        ParticleSystem flames = FX("Llamas", fp.transform, fireBase, "M_FX_Fire", (ps, r) =>
        {
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.maxParticles = 150;
            var e = ps.emission; e.rateOverTime = 55f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10f; sh.radius = 0.22f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(1f, 0.85f, 0.4f), new Color(0.9f, 0.2f, 0.05f));
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var no = ps.noise; no.enabled = true; no.strength = 0.25f; no.frequency = 1.5f;
        });
        ParticleSystem sparks = FX("Chispas", fp.transform, fireBase, "M_FX_Sparkle", (ps, r) =>
        {
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f);
            m.gravityModifier = -0.05f;
            m.maxParticles = 40;
            var e = ps.emission; e.rateOverTime = 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 20f; sh.radius = 0.2f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var no = ps.noise; no.enabled = true; no.strength = 0.6f;
        });
        ParticleSystem smoke = FX("Humo", fp.transform, fireBase + Vector3.up * 0.5f, "M_FX_Smoke", (ps, r) =>
        {
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
            m.startSpeed = 0.35f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            m.maxParticles = 30;
            var e = ps.emission; e.rateOverTime = 5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 5f; sh.radius = 0.15f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, Color.white);
        });
        Light fireLight = PointLight(fp.transform, "Luz_Fuego", new Vector3(4f, 0.65f, 13.5f), new Color(1f, 0.55f, 0.22f), 2.4f, 8f, true);
        TorchFlicker flick = fireLight.gameObject.AddComponent<TorchFlicker>();
        flick.intensityVariation = 0.3f;
        ApplianceToggle fire = Trigger<ApplianceToggle>(fp, new Vector3(4f, 1.2f, 12.6f), new Vector3(3.2f, 2.4f, 3.2f));
        fire.objectName = "la chimenea";
        fire.effects = new[] { flames, sparks, smoke };
        fire.lights = new[] { fireLight };
        fire.glowRenderers = logs.GetComponentsInChildren<Renderer>();
        fire.glowColor = new Color(3.5f, 1.2f, 0.3f);
        fire.loop = Source3D(fp, sfx["SFX_Fire_Loop"], 0.8f, true, 14f);
        fire.toggleOnClip = sfx["SFX_Ignite"];
        fire.focus = Focus(fp, new Vector3(4f, 0.5f, 13.9f));
        fire.isOn = true;   // la sala empieza calida; se puede apagar
        toggles++;
        foreach (Transform t in GameObject.Find("Casa").GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("PF_Chimney")) { t.position = new Vector3(4f, 4.7f, 14.3f); log.AppendLine("chimenea del tejado movida sobre la sala"); break; }
        foreach (string n in new[] { "Luz_Sala_2", "Luz_Dormitorio_2" })
        {
            GameObject l = GameObject.Find(n);
            if (l != null) l.GetComponent<Light>().shadows = LightShadows.None;   // libera hueco en el atlas de sombras
        }

        // ---------- televisor: pantalla sobre el panel metalico del mueble
        GameObject stand = null;
        foreach (Transform t in GameObject.Find("Casa").GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("PF_TVStand")) { stand = t.gameObject; break; }
        Bounds panel = MetalBounds(stand);
        Vector3 scrPos = new Vector3(panel.max.x + 0.004f, panel.min.y + 0.05f, panel.center.z);
        GameObject tv = Put(pf, "TVScreen", apps, scrPos, 90f, "Pantalla_TV");
        Light tvLight = PointLight(tv.transform, "Luz_TV", scrPos + new Vector3(0.9f, 0.45f, 0f), new Color(0.6f, 0.75f, 1f), 1.4f, 6f, false);
        TVScreen screen = tv.AddComponent<TVScreen>();
        screen.screen = tv.GetComponentInChildren<Renderer>();
        screen.glow = tvLight;
        ApplianceToggle tvt = Trigger<ApplianceToggle>(tv, scrPos + new Vector3(2.2f, 1f, 0f), new Vector3(4.4f, 2.4f, 4f));
        tvt.objectName = "el televisor";
        tvt.lights = new[] { tvLight };
        tvt.behaviours = new Behaviour[] { screen };
        tvt.loop = Source3D(tv, sfx["SFX_TV_Loop"], 0.45f, true, 12f);
        tvt.toggleOnClip = sfx["SFX_Switch_Click"]; tvt.toggleOffClip = sfx["SFX_Switch_Click"];
        tvt.focus = Focus(tv, scrPos + new Vector3(0f, 0.45f, 0f));
        tvt.isOn = false;
        toggles++;
        log.AppendLine("TV: pantalla en " + scrPos.ToString("F2") + " (panel " + panel.size.ToString("F2") + ")");

        // ---------- cocina: quemadores + olla con vapor
        GameObject burners = Put(pf, "Burners", apps, new Vector3(2.25f, 0.9f, 23.25f), 0f, "Cocina_Quemadores");
        Put(pf, "Pot", burners.transform, new Vector3(1.9f, 0.912f, 23.25f), 0f, "Olla");
        ParticleSystem steam = FX("Vapor", burners.transform, new Vector3(1.9f, 1.17f, 23.25f), "M_FX_Steam", (ps, r) =>
        {
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            m.maxParticles = 40;
            var e = ps.emission; e.rateOverTime = 9f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.1f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, Color.white);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var no = ps.noise; no.enabled = true; no.strength = 0.15f;
        });
        Light stoveLight = PointLight(burners.transform, "Luz_Quemadores", new Vector3(2.25f, 1.05f, 23.0f), new Color(1f, 0.45f, 0.15f), 0.9f, 2.5f, false);
        ApplianceToggle stove = Trigger<ApplianceToggle>(burners, new Vector3(2.6f, 1f, 21.6f), new Vector3(4.0f, 2.2f, 3.2f));
        stove.objectName = "la cocina";
        stove.effects = new[] { steam };
        stove.lights = new[] { stoveLight };
        stove.glowRenderers = burners.GetComponentsInChildren<Renderer>();
        stove.glowColor = new Color(3f, 0.8f, 0.15f);
        stove.loop = Source3D(burners, sfx["SFX_Boil_Loop"], 0.6f, true, 8f);
        stove.toggleOnClip = sfx["SFX_Ignite"];
        stove.focus = Focus(burners, new Vector3(2.1f, 1.0f, 23.2f));
        toggles++;

        // ---------- grifos y ducha
        toggles += Tap(pf, apps, sfx, "Grifo_Cocina", new Vector3(5.95f, 0.9f, 19.9f), 90f, 0.17f, "el grifo",
                       new Vector3(4.6f, 1f, 19.9f), new Vector3(2.6f, 2.2f, 3f), 0f);
        toggles += Tap(pf, apps, sfx, "Grifo_Lavabo", new Vector3(14.25f, 0.85f, 23.85f), 0f, 0.2f, "el grifo",
                       new Vector3(14.25f, 1f, 22.6f), new Vector3(2.4f, 2.2f, 2.6f), 0f);
        GameObject showerGo = Put(pf, "ShowerHead", apps, new Vector3(16.15f, 1.85f, 17.13f), 0f, "Ducha");
        ParticleSystem spray = Water(showerGo.transform, "Chorro", new Vector3(16.15f, 1.84f, 17.13f), 1.69f, 0.08f);
        ApplianceToggle shower = Trigger<ApplianceToggle>(showerGo, new Vector3(16.15f, 1.1f, 19.2f), new Vector3(5.5f, 2.2f, 3.4f));
        shower.objectName = "la ducha"; shower.onVerb = "abrir"; shower.offVerb = "cerrar";
        shower.effects = new[] { spray };
        shower.loop = Source3D(showerGo, sfx["SFX_Water_Loop"], 0.7f, true, 9f);
        shower.focus = Focus(showerGo, new Vector3(16.15f, 1.3f, 17.13f));
        toggles++;

        // ---------- inspeccionables
        Insp(pf, insp, sfx, "Mug", new Vector3(15.0f, 0.8f, 6.6f), 200f, "la taza", "Taza de ceramica",
             "Una taza de barro esmaltado con una pequena muesca en el borde. Todavia huele a cafe de olla.");
        Insp(pf, insp, sfx, "Vase", new Vector3(15.6f, 0.8f, 7.4f), 0f, "el jarron", "Jarron con flores silvestres",
             "Margaritas, lavanda y flores amarillas del claro. Alguien las corto hace muy poco.");
        Insp(pf, insp, sfx, "Book", new Vector3(2.0f, 0.85f, 31.6f), 75f, "el libro", "Diario del bosque",
             "Tapas de cuero rojo. Dentro hay dibujos de pajaros, hojas prensadas y la fecha de la primera nevada de cada ano.");
        Insp(pf, insp, sfx, "PhotoFrame", new Vector3(7.0f, 0.6f, 37.45f), 0f, "la foto", "Foto antigua",
             "Una foto en sepia: la casa recien construida, un hombre alto y una nina pequena delante de la puerta.");

        // ---------- notas
        Vector3[] notePos = { new Vector3(10.9f, 0.012f, -0.7f), new Vector3(4.6f, 1.302f, 14.0f), new Vector3(5.6f, 0.902f, 18.4f),
                              new Vector3(13.75f, 0.852f, 23.55f), new Vector3(2.45f, 0.852f, 33.3f) };
        float[] noteYaw = { 15f, 170f, 95f, 190f, 80f };
        for (int i = 0; i < 5; i++)
        {
            GameObject n = Put(pf, "Note", notes, notePos[i], noteYaw[i], "Nota_" + (i + 1) + "_" + Notes[i, 0]);
            NoteCollectible nc = Trigger<NoteCollectible>(n, notePos[i] + Vector3.up * 0.6f, new Vector3(2.6f, 2.4f, 2.6f));
            nc.number = i + 1;
            nc.title = Notes[i, 1];
            nc.text = Notes[i, 2];
            nc.sparkle = Sparkle(n.transform, notePos[i] + Vector3.up * 0.08f);
            nc.paperClip = sfx["SFX_Paper"];
            nc.foundClip = sfx["SFX_Note_Found"];
        }
        log.AppendLine("notas: 5 (porche, sala, cocina, bano, dormitorio)");

        // ---------- decoracion
        Put(pf, "Rug", deco, new Vector3(4.2f, 0.004f, 8f), 90f, "Alfombra_Sala");
        Put(pf, "Rug", deco, new Vector3(10f, 0.004f, 32.6f), 0f, "Alfombra_Dormitorio");
        Put(pf, "Painting", deco, new Vector3(6.3f, 1.3f, 0.55f), 180f, "Cuadro_Sala");
        Put(pf, "Painting", deco, new Vector3(10f, 1.5f, 39.45f), 0f, "Cuadro_Dormitorio");
        Put(pf, "Bookshelf", deco, new Vector3(19.33f, 0f, 12.2f), 90f, "Estanteria");
        Put(pf, "PlantPot", deco, new Vector3(1.0f, 0f, 1.0f), 0f, "Planta_Sala_1");
        Put(pf, "PlantPot", deco, new Vector3(18.9f, 0f, 1.1f), 40f, "Planta_Sala_2");
        Put(pf, "PlantPot", deco, new Vector3(11.3f, 0f, 24.0f), 80f, "Planta_Cocina");
        Put(pf, "PlantPot", deco, new Vector3(18.9f, 0f, 26.0f), 10f, "Planta_Dormitorio");
        Put(pf, "Plates", deco, new Vector3(5.75f, 0.9f, 21.3f), 0f, "Platos");
        Put(pf, "Towel", deco, new Vector3(19.43f, 0.7f, 20.5f), 90f, "Toalla");
        GameObject clock = Put(pf, "WallClock", deco, new Vector3(13.0f, 2.15f, 0.555f), 180f, "Reloj_Pared");
        ClockHands hands = clock.GetComponent<ClockHands>();
        hands.tick = Source3D(clock, sfx["SFX_Clock_Tick"], 0.25f, false, 7f);
        hands.Apply(new DateTime(2026, 1, 1, 10, 10, 0));

        // ---------- sonido de los interruptores
        int sw = 0;
        foreach (LightSwitch ls in UnityEngine.Object.FindObjectsByType<LightSwitch>(FindObjectsInactive.Include))
        {
            ls.sound = Source3D(ls.gameObject, null, 0.8f, false, 8f);
            ls.clickClip = sfx["SFX_Switch_Click"];
            sw++;
        }
        log.AppendLine("aparatos con E: " + toggles + " | inspeccionables: 4 | interruptores con sonido: " + sw);
    }

    static int Tap(Dictionary<string, GameObject> pf, Transform parent, Dictionary<string, AudioClip> sfx, string name, Vector3 pos, float yaw,
                   float fall, string label, Vector3 trigCenter, Vector3 trigSize, float spread)
    {
        GameObject f = Put(pf, "Faucet", parent, pos, yaw, name);
        Vector3 tip = pos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.17f, -0.13f);
        ParticleSystem water = Water(f.transform, "Chorro", tip, fall, spread);
        ApplianceToggle t = Trigger<ApplianceToggle>(f, trigCenter, trigSize);
        t.objectName = label; t.onVerb = "abrir"; t.offVerb = "cerrar";
        t.effects = new[] { water };
        t.loop = Source3D(f, sfx["SFX_Water_Loop"], 0.55f, true, 7f);
        t.focus = Focus(f, tip);
        return 1;
    }

    static void Insp(Dictionary<string, GameObject> pf, Transform parent, Dictionary<string, AudioClip> sfx, string key, Vector3 pos, float yaw,
                     string display, string title, string desc)
    {
        GameObject g = Put(pf, key, parent, pos, yaw, "Examinar_" + key);
        Inspectable i = Trigger<Inspectable>(g, pos + Vector3.up * 0.6f, new Vector3(2.6f, 2.4f, 2.6f));
        i.displayName = display;
        i.title = title;
        i.description = desc;
        i.pickupClip = sfx["SFX_Pickup"];
        i.dropClip = sfx["SFX_Drop"];
    }

    // limites en el mundo de la parte metalica (la tele) del mueble de TV
    static Bounds MetalBounds(GameObject stand)
    {
        MeshRenderer r = stand.GetComponentInChildren<MeshRenderer>();
        Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
        int idx = -1;
        for (int k = 0; k < r.sharedMaterials.Length; k++) if (r.sharedMaterials[k].name.StartsWith("M_Metal")) idx = k;
        if (idx < 0) throw new Exception("El mueble de TV no tiene M_Metal");
        int[] tris = m.GetTriangles(idx);
        Vector3[] v = m.vertices;
        Bounds b = new Bounds(r.transform.TransformPoint(v[tris[0]]), Vector3.zero);
        foreach (int t in tris) b.Encapsulate(r.transform.TransformPoint(v[t]));
        return b;
    }

    // ================================================================== capturas
    static void Capture(StringBuilder log)
    {
        string dir = Path.Combine(ProjectRoot, "Docs", "Evidencias_Fase5");
        Directory.CreateDirectory(dir);
        // todo encendido y particulas simuladas para la foto
        foreach (ApplianceToggle a in UnityEngine.Object.FindObjectsByType<ApplianceToggle>(FindObjectsInactive.Include))
        {
            a.isOn = true;
            if (a.lights != null) foreach (Light l in a.lights) if (l != null) l.enabled = true;
            MaterialPropertyBlock blk = new MaterialPropertyBlock();
            if (a.glowRenderers != null) foreach (Renderer r in a.glowRenderers)
            {
                Material[] mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                    if (mats[k] != null && mats[k].name.StartsWith(a.glowMaterial)) { r.GetPropertyBlock(blk, k); blk.SetColor("_EmissionColor", a.glowColor); r.SetPropertyBlock(blk, k); }
            }
            if (a.effects != null) foreach (ParticleSystem ps in a.effects) if (ps != null) ps.Simulate(2.5f, true, true);
        }
        foreach (TVScreen s in UnityEngine.Object.FindObjectsByType<TVScreen>(FindObjectsInactive.Include)) s.Draw(2.3f);
        foreach (NoteCollectible n in UnityEngine.Object.FindObjectsByType<NoteCollectible>(FindObjectsInactive.Include))
            if (n.sparkle != null) n.sparkle.Simulate(2f, true, true);

        var shots = new[]
        {
            new { file = "01_sala_chimenea_y_tv.png", pos = new Vector3(13.5f, 1.65f, 3.0f), look = new Vector3(3.5f, 1.0f, 11.0f) },
            new { file = "02_chimenea_encendida.png", pos = new Vector3(5.2f, 1.45f, 10.6f), look = new Vector3(4f, 0.7f, 14.1f) },
            new { file = "03_television.png", pos = new Vector3(6.5f, 1.6f, 6.0f), look = new Vector3(1.8f, 1.05f, 8.2f) },
            new { file = "04_cocina_olla_y_grifo.png", pos = new Vector3(6.8f, 1.7f, 17.2f), look = new Vector3(2.6f, 0.9f, 22.6f) },
            new { file = "05_bano_ducha.png", pos = new Vector3(13.2f, 1.65f, 22.4f), look = new Vector3(16.5f, 1.0f, 17.0f) },
            new { file = "06_dormitorio_nota_y_cuadro.png", pos = new Vector3(4.5f, 1.65f, 27.0f), look = new Vector3(8.5f, 1.1f, 37.5f) },
            new { file = "07_comedor_taza_y_jarron.png", pos = new Vector3(13.8f, 1.45f, 4.8f), look = new Vector3(15.3f, 0.85f, 7.0f) },
            new { file = "08_reloj_y_cuadro.png", pos = new Vector3(9.5f, 1.65f, 5.5f), look = new Vector3(9.5f, 1.8f, 0.5f) },
            new { file = "09_reloj_detalle.png", pos = new Vector3(13.0f, 2.0f, 2.2f), look = new Vector3(13.0f, 2.15f, 0.5f) },
            new { file = "10_estanteria_y_planta.png", pos = new Vector3(15.5f, 1.6f, 9.5f), look = new Vector3(19.3f, 1.0f, 12.2f) },
        };
        GameObject go = new GameObject("CAM_Evidencia_Tmp");
        Camera cam = go.AddComponent<Camera>();
        var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cam.fieldOfView = 68f;
        cam.nearClipPlane = 0.05f;
        RenderTexture rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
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
                log.AppendLine("captura: Docs/Evidencias_Fase5/" + s.file);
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
}
#endif
