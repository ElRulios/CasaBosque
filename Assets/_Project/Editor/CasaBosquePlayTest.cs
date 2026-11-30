#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Prueba automatica en Play Mode de la Fase 4 ("fase4_play" en run_task.txt -> unity_report_fase4_play.txt).
// Simula teclado con el Input System (W para caminar, E para interactuar) y comprueba:
//   1) el jugador avanza con W,  2) la puerta principal se abre 90 grados hacia dentro al pulsar E,
//   3) el interruptor de la sala apaga sus luces,  4) la meta muestra su mensaje.
[InitializeOnLoad]
public static class CasaBosquePlayTest
{
    const string Key = "CasaBosque.PlayTest";
    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }
    static double nextPoll;

    static int step;
    static float t0, stepStart;
    static int frames;
    static Vector3 p0;
    static Quaternion closed;
    static StringBuilder log = new StringBuilder();

    static CasaBosquePlayTest() { EditorApplication.update += Update; }

    static void Update()
    {
        if (!EditorApplication.isPlaying)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            string flag = Path.Combine(ProjectRoot, "run_task.txt");
            if (File.Exists(flag) && File.ReadAllText(flag).Trim() == "fase4_play")
            {
                File.Delete(flag);
                EditorSceneManager.OpenScene("Assets/Scenes/SC_Casa_Level01.unity", OpenSceneMode.Single);
                SessionState.SetBool(Key, true);
                EditorApplication.isPlaying = true;
            }
            return;
        }
        if (!SessionState.GetBool(Key, false)) return;
        try { Tick(); }
        catch (System.Exception e) { Finish("ERROR\n" + e); }
    }

    static void Keys(params UnityEngine.InputSystem.Key[] keys)
    {
        if (Keyboard.current == null) return;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
    }

    static void Teleport(GameObject player, Vector3 pos, float yaw)
    {
        CharacterController cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    static void Tick()
    {
        GameObject player = GameObject.FindWithTag("Player");
        FirstPersonController fpc = player.GetComponent<FirstPersonController>();
        float t = Time.realtimeSinceStartup;
        frames++;
        if (step == 0) { t0 = stepStart = t; frames = 0; step = 1; log.AppendLine("keyboard: " + (Keyboard.current != null) + " | cursor bloqueado: " + fpc.CursorLocked); return; }
        float dt = t - stepStart;
        DoorInteraction door = GameObject.Find("Puerta_Principal").GetComponent<DoorInteraction>();

        switch (step)
        {
            case 1: // esperar a que el personaje este en el suelo
                if (dt < 1f) return;
                p0 = player.transform.position;
                Keys(UnityEngine.InputSystem.Key.W);
                Next(t); break;
            case 2: // caminar 1,5 s
                if (dt < 1.5f) { Keys(UnityEngine.InputSystem.Key.W); return; }
                Keys();
                Vector3 d = player.transform.position - p0;
                log.AppendLine("W 1,5 s: desplazamiento " + d.ToString("F2") + " (" + new Vector2(d.x, d.z).magnitude.ToString("F2") + " m), suelo=" + player.GetComponent<CharacterController>().isGrounded);
                Teleport(player, new Vector3(10.35f, 0.05f, -1.4f), 0f);   // en el porche, mirando a la puerta
                Next(t); break;
            case 3:
                if (dt < 0.5f) return;
                closed = door.pivot.localRotation;
                log.AppendLine("en la puerta: mira a " + (fpc.Focused != null ? fpc.Focused.name : "nada") + " | aviso: " + (fpc.Focused != null ? fpc.Focused.Prompt : "-"));
                Keys(UnityEngine.InputSystem.Key.E);
                Next(t); break;
            case 4:
                Keys();
                if (dt < 1.8f) return;
                float ang = Quaternion.Angle(closed, door.pivot.localRotation);
                Vector3 leaf = door.leaf.bounds.center;
                log.AppendLine("puerta tras E: abierta=" + door.IsOpen + " angulo=" + ang.ToString("F1") + " centro hoja z=" + leaf.z.ToString("F2")
                    + (leaf.z > 0.3f ? " (hacia dentro, lejos del jugador)" : " (HACIA EL JUGADOR)"));
                Teleport(player, new Vector3(11.25f, 0.05f, 2.1f), 180f);   // en la sala, mirando al interruptor
                Next(t); break;
            case 5:
                if (dt < 0.5f) return;
                log.AppendLine("en la sala: mira a " + (fpc.Focused != null ? fpc.Focused.name : "nada") + " | aviso: " + (fpc.Focused != null ? fpc.Focused.Prompt : "-"));
                Keys(UnityEngine.InputSystem.Key.E);
                Next(t); break;
            case 6:
                Keys();
                if (dt < 0.5f) return;
                LightSwitch sw = GameObject.Find("Interruptor_Sala").GetComponent<LightSwitch>();
                int on = 0;
                foreach (Light l in sw.lights) if (l.enabled) on++;
                log.AppendLine("interruptor de la sala tras E: isOn=" + sw.isOn + " luces encendidas " + on + "/" + sw.lights.Length);
                Teleport(player, new Vector3(10f, 0.05f, 35f), 0f);          // dormitorio (meta)
                Next(t); break;
            case 7:
                if (dt < 0.6f) return;
                FieldInfo f = typeof(PlayerHUD).GetField("message", BindingFlags.NonPublic | BindingFlags.Instance);
                log.AppendLine("meta: mensaje = \"" + f.GetValue(player.GetComponent<PlayerHUD>()) + "\"");
                log.AppendLine("FPS medio en el editor: " + (frames / (t - t0)).ToString("F0"));
                Finish("OK");
                break;
        }
    }

    static void Next(float t) { step++; stepStart = t; }

    static void Finish(string head)
    {
        SessionState.SetBool(Key, false);
        File.WriteAllText(Path.Combine(ProjectRoot, "unity_report_fase4_play.txt"), head + " fase4_play\n" + log);
        step = 0;
        log.Length = 0;
        EditorApplication.isPlaying = false;
    }
}
#endif
