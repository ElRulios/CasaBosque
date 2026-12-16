#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds ejecutables de la entrega (carpeta Builds/ ignorada por Git), con la escena SC_Casa_Level01:
//   "build_mac" en run_task.txt -> Builds/macOS/CasaBosque.app      (unity_report_build.txt)
//   "build_win" en run_task.txt -> Builds/Windows/CasaBosque.exe    (unity_report_build_win.txt, backend Mono)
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
        if (!File.Exists(flag)) return;
        string task = File.ReadAllText(flag).Trim();
        if (task == "build_mac") { File.Delete(flag); BuildMac(); }
        else if (task == "build_win") { File.Delete(flag); BuildWindows(); }
    }

    [MenuItem("CasaBosque/Build macOS")]
    static void BuildMac()
    {
        Build(BuildTarget.StandaloneOSX, Path.Combine("macOS", "CasaBosque.app"), "build_mac", "unity_report_build.txt");
    }

    [MenuItem("CasaBosque/Build Windows")]
    static void BuildWindows()
    {
        // x64: la mayoria de los PC con Windows (el editor en un Mac con Apple Silicon propone ARM64 por defecto)
        EditorUserBuildSettings.SetPlatformSettings(BuildPipeline.GetBuildTargetName(BuildTarget.StandaloneWindows64), "Architecture", "x64");
        Build(BuildTarget.StandaloneWindows64, Path.Combine("Windows", "CasaBosque.exe"), "build_win", "unity_report_build_win.txt");
    }

    static void Build(BuildTarget target, string relPath, string tag, string report)
    {
        string reportPath = Path.Combine(ProjectRoot, report);
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
        {
            File.WriteAllText(reportPath, "ERROR " + tag + "\nEl modulo de " + target + " no esta instalado o el editor no lo ha detectado (reiniciar Unity).\n");
            return;
        }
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
            locationPathName = Path.Combine(ProjectRoot, "Builds", relPath),
            target = target,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        BuildReport r = BuildPipeline.BuildPlayer(o);
        string txt = (r.summary.result == BuildResult.Succeeded ? "OK" : "ERROR") + " " + tag + "\n"
            + "resultado: " + r.summary.result + "\nsalida: " + r.summary.outputPath
            + "\ntamano: " + (r.summary.totalSize / (1024f * 1024f)).ToString("F1") + " MB"
            + "\ntiempo: " + r.summary.totalTime + "\nerrores: " + r.summary.totalErrors + " | avisos: " + r.summary.totalWarnings + "\n";
        foreach (BuildStep s in r.steps)
            foreach (BuildStepMessage m in s.messages)
                if (m.type == LogType.Error || m.type == LogType.Exception) txt += "  " + m.content + "\n";
        File.WriteAllText(reportPath, txt);
    }
}
#endif
