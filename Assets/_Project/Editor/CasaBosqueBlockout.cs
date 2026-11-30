#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

// Fase 1b - Blocking / white-boxing con ProBuilder y exportacion a .obj para Blender.
// Se ejecuta desde el menu CasaBosque/Fase 1b o escribiendo "blockout" en run_task.txt (raiz del proyecto).
// Las medidas salen del plano usado por CasaBosqueSetup.Assemble (Unity: X = este, Z = norte, 1 u = 1 m).
[InitializeOnLoad]
public static class CasaBosqueBlockout
{
    public const string ScenePath = "Assets/Scenes/SC_Blockout.unity";
    const string ObjDir = "SourceArt/Blockout";
    const string ObjName = "SC_Blockout.obj";

    const float WallH = 3f;
    const float WallT = 0.5f;
    const float DoorW = 1.5f;

    static double nextPoll;

    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }
    static string FlagPath { get { return Path.Combine(ProjectRoot, "run_task.txt"); } }

    static CasaBosqueBlockout() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(FlagPath)) return;
        string task = File.ReadAllText(FlagPath).Trim();
        if (task != "blockout" && task != "blockout_export") return; // otras tareas las atienden otras herramientas
        File.Delete(FlagPath);
        RunTask(task);
    }

    [MenuItem("CasaBosque/Fase 1b - Crear blocking ProBuilder")]
    static void MenuBlockout() { RunTask("blockout"); }

    [MenuItem("CasaBosque/Fase 1b - Exportar blocking a OBJ")]
    static void MenuExport() { RunTask("blockout_export"); }

    static void RunTask(string task)
    {
        StringBuilder log = new StringBuilder();
        string head;
        try
        {
            if (task == "blockout") { Build(log); Export(log); }
            else Export(log);
            head = "OK " + task + "\n";
        }
        catch (Exception e) { head = "ERROR " + task + "\n" + e + "\n"; }
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_" + task + ".txt"), head + log);
        Debug.Log("[CasaBosqueBlockout] tarea " + task + " terminada");
    }

    // ------------------------------------------------------------------ construccion
    static Material grey;

    static ProBuilderMesh Block(Transform parent, string name, Vector3 center, Vector3 size)
    {
        ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
        pb.gameObject.name = name;
        pb.transform.SetParent(parent, false);
        pb.transform.localPosition = center;
        pb.GetComponent<MeshRenderer>().sharedMaterial = grey;
        pb.ToMesh();
        pb.Refresh();
        pb.gameObject.AddComponent<MeshCollider>();
        return pb;
    }

    // Muro continuo a lo largo de X (z fijo) o de Z (x fijo), con huecos de puerta en las posiciones dadas.
    static void WallLine(Transform parent, string name, bool alongX, float fixedCoord, float a, float b, float[] doorCenters)
    {
        List<float> cuts = new List<float> { a };
        if (doorCenters != null)
            foreach (float c in doorCenters) { cuts.Add(c - DoorW / 2f); cuts.Add(c + DoorW / 2f); }
        cuts.Add(b);
        for (int i = 0; i + 1 < cuts.Count; i += 2)
        {
            float s = cuts[i], e = cuts[i + 1];
            if (e - s < 0.01f) continue;
            float mid = (s + e) / 2f, len = e - s;
            Vector3 c = alongX ? new Vector3(mid, WallH / 2f, fixedCoord) : new Vector3(fixedCoord, WallH / 2f, mid);
            Vector3 size = alongX ? new Vector3(len, WallH, WallT) : new Vector3(WallT, WallH, len);
            Block(parent, name + "_" + (i / 2), c, size);
        }
    }

    static void Build(StringBuilder log)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        grey = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null) { grey = new Material(lit); grey.SetColor("_BaseColor", new Color(0.72f, 0.72f, 0.72f)); grey.name = "M_Blockout"; }

        Transform root = new GameObject("Blockout").transform;
        Transform muros = new GameObject("Muros").transform; muros.SetParent(root, false);
        Transform suelos = new GameObject("Suelos").transform; suelos.SetParent(root, false);
        Transform cubierta = new GameObject("Cubierta").transform; cubierta.SetParent(root, false);
        Transform exterior = new GameObject("Exterior").transform; exterior.SetParent(root, false);

        // Losa y cimiento (casa 20 x 40 m, suelo interior en y = 0)
        Block(suelos, "Losa_Planta", new Vector3(10f, -0.4f, 20f), new Vector3(20f, 0.8f, 40f));

        // Perimetro (ejes de muro a 0,25 m del borde, como el ensamblaje final)
        WallLine(muros, "Muro_Sur", true, 0.25f, 0f, 20f, new float[] { 10f });
        WallLine(muros, "Muro_Norte", true, 39.75f, 0f, 20f, null);
        WallLine(muros, "Muro_Oeste", false, 0.25f, 0.5f, 39.5f, null);
        WallLine(muros, "Muro_Este", false, 19.75f, 0.5f, 39.5f, null);
        // Divisorias: sala | cocina-bano (z 14,75) y cocina-bano | dormitorio (z 24,75), con puerta en x = 10
        WallLine(muros, "Div_Sala", true, 14.75f, 0.5f, 19.5f, new float[] { 10f });
        WallLine(muros, "Div_Dormitorio", true, 24.75f, 0.5f, 19.5f, new float[] { 10f });
        // Cocina | bano (x 12,25), puerta en z = 20
        WallLine(muros, "Div_Cocina_Bano", false, 12.25f, 15f, 24.5f, new float[] { 20f });

        // Techo y volumen de tejado (masa simple a dos aguas)
        Block(cubierta, "Techo", new Vector3(10f, 3.1f, 20f), new Vector3(20f, 0.2f, 40f));
        ProBuilderMesh roof = ShapeGenerator.GeneratePrism(PivotLocation.FirstVertex, new Vector3(20.4f, 6f, 40f));
        roof.gameObject.name = "Tejado_Prisma";
        roof.transform.SetParent(cubierta, false);
        roof.GetComponent<MeshRenderer>().sharedMaterial = grey;
        roof.ToMesh(); roof.Refresh();
        Bounds rb = roof.GetComponent<MeshRenderer>().bounds;
        roof.transform.position += new Vector3(10f - rb.center.x, 3.2f - rb.min.y, 20f - rb.center.z);
        Block(cubierta, "Chimenea", new Vector3(3f, 6.2f, 28f), new Vector3(1.2f, 3f, 1.2f));

        // Exterior: porche, escalones y terreno
        Block(exterior, "Porche", new Vector3(10f, -0.4f, -1.5f), new Vector3(6f, 0.8f, 3f));
        for (int i = 0; i < 3; i++)
        {
            float h = 0.2f * (3 - i); // el escalon junto al porche es el mas alto (0,6 m)
            Block(exterior, "Escalon_" + i, new Vector3(10f, -0.8f + h / 2f, -3.2f - 0.4f * i), new Vector3(3f, h, 0.4f));
        }
        Block(exterior, "Terreno", new Vector3(10f, -0.85f, 18f), new Vector3(90f, 0.1f, 120f));

        // Marcadores de recorrido (volumenes de referencia, sin colision)
        Transform marcas = new GameObject("Marcadores").transform; marcas.SetParent(root, false);
        GameObject spawn = new GameObject("SpawnPoint"); spawn.transform.SetParent(marcas, false); spawn.transform.position = new Vector3(10f, -0.8f, -8f);
        GameObject meta = new GameObject("Meta_Dormitorio"); meta.transform.SetParent(marcas, false); meta.transform.position = new Vector3(10f, 0f, 35f);

        Camera cam = Camera.main;
        if (cam != null) { cam.transform.position = new Vector3(28f, 22f, -18f); cam.transform.LookAt(new Vector3(10f, 0f, 20f)); }

        int n = root.GetComponentsInChildren<ProBuilderMesh>().Length;
        EditorSceneManager.SaveScene(scene, ScenePath);
        log.AppendLine("escena guardada: " + ScenePath);
        log.AppendLine("bloques ProBuilder: " + n);
        Bounds all = new Bounds(); bool first = true;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (r.name == "Terreno") continue;
            if (first) { all = r.bounds; first = false; } else all.Encapsulate(r.bounds);
        }
        log.AppendLine("bounds casa (sin terreno): min=" + all.min.ToString("F2") + " max=" + all.max.ToString("F2"));
    }

    // ------------------------------------------------------------------ exportacion OBJ
    // Unity es Y-up de mano izquierda; OBJ/Blender esperan mano derecha: se invierte X y el orden de los triangulos.
    // Al importar en Blender con Forward -Z / Up Y queda: Unity (X,Y,Z) -> Blender (-X, -Z, Y),
    // el mismo mapeo que usa CasaBosqueSetup para los prefabs.
    static void Export(StringBuilder log)
    {
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject root = GameObject.Find("Blockout");
        if (root == null) throw new Exception("No se encontro el objeto raiz 'Blockout' en " + ScenePath);

        CultureInfo inv = CultureInfo.InvariantCulture;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("# CasaBosque - blocking ProBuilder exportado desde Unity (" + ScenePath + ")");
        sb.AppendLine("# Unidades: metros. Importar en Blender con Forward -Z, Up Y.");
        int vOffset = 1, objs = 0, tris = 0;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            Mesh m = mf.sharedMesh;
            if (m == null) continue;
            Matrix4x4 w = mf.transform.localToWorldMatrix;
            sb.AppendLine("o " + mf.gameObject.name);
            foreach (Vector3 v in m.vertices)
            {
                Vector3 p = w.MultiplyPoint3x4(v);
                sb.AppendLine(string.Format(inv, "v {0:F4} {1:F4} {2:F4}", -p.x, p.y, p.z));
            }
            for (int s = 0; s < m.subMeshCount; s++)
            {
                int[] t = m.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    sb.AppendLine("f " + (t[i] + vOffset) + " " + (t[i + 2] + vOffset) + " " + (t[i + 1] + vOffset));
                    tris++;
                }
            }
            vOffset += m.vertexCount;
            objs++;
        }
        string dir = Path.Combine(ProjectRoot, ObjDir);
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, ObjName);
        File.WriteAllText(path, sb.ToString());
        log.AppendLine("obj exportado: " + ObjDir + "/" + ObjName + " (objetos: " + objs + ", triangulos: " + tris + ")");
    }
}
#endif
