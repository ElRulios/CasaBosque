#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Build ejecutable de la entrega ("build_mac" en run_task.txt -> unity_report_build.txt).
// Genera Builds/macOS/CasaBosque.app con la escena SC_Casa_Level01 (carpeta Builds/ ignorada por Git).
[InitializeOnLoad]
public static class CasaBosqueBuild
{
    const string Scene = "Assets/Scenes/SC_Casa_Level01.unity";
    static double nextPoll;
    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }

    static CasaBosqueBuild() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string flag = Path.Combine(ProjectRoot, "run_task.txt");
        if (!File.Exists(flag) || File.ReadAllText(flag).Trim() != "build_mac") return;
        File.Delete(flag);
        BuildMac();
    }

    [MenuItem("CasaBosque/Build macOS")]
    static void BuildMac()
    {
        PlayerSettings.companyName = "CasaBosque";
        PlayerSettings.productName = "Casa en el bosque";
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };

        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = new[] { Scene },
            locationPathName = Path.Combine(ProjectRoot, "Builds", "macOS", "CasaBosque.app"),
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        };
        BuildReport r = BuildPipeline.BuildPlayer(o);
        string txt = (r.summary.result == BuildResult.Succeeded ? "OK" : "ERROR") + " build_mac\n"
            + "resultado: " + r.summary.result + "\nsalida: " + r.summary.outputPath
            + "\ntamano: " + (r.summary.totalSize / (1024f * 1024f)).ToString("F1") + " MB"
            + "\ntiempo: " + r.summary.totalTime + "\nerrores: " + r.summary.totalErrors + " | avisos: " + r.summary.totalWarnings + "\n";
        foreach (BuildStep s in r.steps)
            foreach (BuildStepMessage m in s.messages)
                if (m.type == LogType.Error || m.type == LogType.Exception) txt += "  " + m.content + "\n";
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_build.txt"), txt);
    }
}
#endif
