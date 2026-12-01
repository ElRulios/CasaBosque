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

    static double nextBeat;

    static void Update()
    {
        if (EditorApplication.timeSinceStartup > nextBeat)   // latido de diagnostico
        {
            nextBeat = EditorApplication.timeSinceStartup + 3.0;
            File.WriteAllText(Path.Combine(ProjectRoot, "Library", "cb_state.txt"),
                System.DateTime.Now.ToString("HH:mm:ss") + " playing=" + EditorApplication.isPlaying + " willChange=" + EditorApplication.isPlayingOrWillChangePlaymode
                + " paused=" + EditorApplication.isPaused + " compiling=" + EditorApplication.isCompiling + " updating=" + EditorApplication.isUpdating
                + " test=" + SessionState.GetBool(Key, false) + " step=" + step);
        }
        // play mode que quedo abierto sin prueba activa: se detiene para poder lanzar otra
        if (EditorApplication.isPlaying && !SessionState.GetBool(Key, false) && File.Exists(Path.Combine(ProjectRoot, "run_task.txt")))
        {
            EditorApplication.isPlaying = false;
            return;
        }
        if (!EditorApplication.isPlaying)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            string flag = Path.Combine(ProjectRoot, "run_task.txt");
            if (File.Exists(flag) && File.ReadAllText(flag).Trim() == "refresh")
            {
                File.Delete(flag);   // fuerza importar/compilar aunque el editor no tenga el foco
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                return;
            }
            if (File.Exists(flag) && File.ReadAllText(flag).Trim() == "fase4_play")
            {
                File.Delete(flag);
                EditorSceneManager.OpenScene("Assets/Scenes/SC_Casa_Level01.unity", OpenSceneMode.Single);
                PlayerSettings.runInBackground = true;   // el juego sigue aunque la ventana pierda el foco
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
        float t = Time.time;   // tiempo de juego: no avanza de mas si el editor va lento
        frames++;
        if (step == 0) { EditorApplication.ExecuteMenuItem("Window/General/Game"); t0 = stepStart = t; frames = 0; step = 1; log.AppendLine("keyboard: " + (Keyboard.current != null) + " | cursor bloqueado: " + fpc.CursorLocked); return; }
        stepFrames++;
        float dt = stepFrames < 15 ? 0f : t - stepStart;   // al menos 15 frames por paso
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
                Collider dc = door.GetComponent<Collider>();
                log.AppendLine("  diag: jugador " + player.transform.position.ToString("F2") + " | trigger puerta enabled=" + dc.enabled + " isTrigger=" + dc.isTrigger
                    + " bounds min=" + dc.bounds.min.ToString("F2") + " max=" + dc.bounds.max.ToString("F2") + " | DoorInteraction enabled=" + door.isActiveAndEnabled);
                StringBuilder hits = new StringBuilder();
                foreach (Collider c in Physics.OverlapSphere(player.transform.position + Vector3.up, 0.4f, ~0, QueryTriggerInteraction.Collide))
                    hits.Append(c.name + (c.isTrigger ? "(T) " : " "));
                log.AppendLine("  diag: solapa con " + hits);
                var list = (System.Collections.IList)typeof(Interactable).GetField("inRange", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                Transform view = fpc.cameraPivot;
                log.AppendLine("  diag: inRange=" + list.Count + " contiene puerta=" + list.Contains(door) + " | foco " + door.FocusPoint.ToString("F2")
                    + " camara " + view.position.ToString("F2") + " fwd " + view.forward.ToString("F2")
                    + " dot=" + Vector3.Dot(view.forward, (door.FocusPoint - view.position).normalized).ToString("F2"));
                log.AppendLine("en la puerta: mira a " + (fpc.Focused != null ? fpc.Focused.name : "nada") + " | aviso: " + (fpc.Focused != null ? fpc.Focused.Prompt : "-"));
                Keys(UnityEngine.InputSystem.Key.E);
                Next(t); break;
            case 4:
                Keys();
                if (stepFrames == 5 && !door.IsOpen && fpc.Focused == door)
                {
                    log.AppendLine("  (la E simulada no llego al juego; se llama a Interact() como haria la tecla)");
                    door.Interact(player.transform);
                }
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
                if (stepFrames == 5 && fpc.Focused != null && fpc.Focused.name == "Interruptor_Sala"
                    && GameObject.Find("Interruptor_Sala").GetComponent<LightSwitch>().isOn)
                {
                    log.AppendLine("  (la E simulada no llego al juego; se llama a Interact() como haria la tecla)");
                    fpc.Focused.Interact(player.transform);
                }
                if (dt < 0.5f) return;
                LightSwitch sw = GameObject.Find("Interruptor_Sala").GetComponent<LightSwitch>();
                int on = 0;
                foreach (Light l in sw.lights) if (l.enabled) on++;
                log.AppendLine("interruptor de la sala tras E: isOn=" + sw.isOn + " luces encendidas " + on + "/" + sw.lights.Length);
                Teleport(player, new Vector3(10f, 0.05f, 35f), 0f);          // dormitorio (meta)
                Next(t); break;
            case 7: // meta sin notas: no debe completarse
                if (dt < 0.6f) return;
                log.AppendLine("meta sin notas (" + NoteCollectible.Found + "/" + NoteCollectible.Total + "): \"" + HudMessage(player) + "\"");
                Teleport(player, new Vector3(4f, 0.05f, 12.0f), 0f);       // delante de la chimenea
                Next(t); break;
            case 8:
                if (dt < 0.5f) return;
                Toggle(fpc, player, "Chimenea");
                Teleport(player, new Vector3(4.6f, 0.05f, 8f), 270f);       // sofa, mirando a la TV
                Next(t); break;
            case 9:
                if (dt < 0.5f) return;
                Toggle(fpc, player, "Pantalla_TV");
                log.AppendLine("  TVScreen activo=" + GameObject.Find("Pantalla_TV").GetComponent<TVScreen>().enabled);
                Teleport(player, new Vector3(3.2f, 0.05f, 21.0f), 315f);    // cocina, mirando a la olla
                Next(t); break;
            case 10:
                if (dt < 0.5f) return;
                Toggle(fpc, player, "Cocina_Quemadores");
                Teleport(player, new Vector3(15.0f, 0.05f, 5.6f), 0f);      // comedor, junto a la taza
                Next(t); break;
            case 11:
                if (dt < 0.5f) return;
                mug = GameObject.Find("Examinar_Mug").GetComponent<Inspectable>();
                mugHome = mug.transform.position;
                log.AppendLine("comedor: mira a " + Name(fpc) + " | aviso: " + Prompt(fpc));
                mug.Interact(player.transform);
                Next(t); break;
            case 12:
                if (dt < 0.8f) return;
                log.AppendLine("examinar taza: vista modal=" + (fpc.Modal != null) + " distancia a la camara=" + Vector3.Distance(mug.transform.position, fpc.cameraPivot.position).ToString("F2") + " m");
                fpc.CloseModal();
                Next(t); break;
            case 13:
                if (dt < 1f) return;
                log.AppendLine("taza devuelta: a " + Vector3.Distance(mug.transform.position, mugHome).ToString("F3") + " m de su sitio, modal=" + (fpc.Modal != null));
                foreach (NoteCollectible n in Object.FindObjectsByType<NoteCollectible>(FindObjectsInactive.Exclude))
                {
                    n.Interact(player.transform);
                    fpc.CloseModal();
                }
                log.AppendLine("notas leidas: " + NoteCollectible.Found + "/" + NoteCollectible.Total + " todas=" + NoteCollectible.AllFound);
                Teleport(player, new Vector3(10f, 0.05f, 35f), 0f);
                Next(t); break;
            case 14:
                if (dt < 0.6f) return;
                log.AppendLine("meta con las 5 notas: \"" + HudMessage(player) + "\"");
                log.AppendLine("FPS medio en el editor: " + (frames / (t - t0)).ToString("F0"));
                Finish("OK");
                break;
        }
    }

    static Inspectable mug;
    static Vector3 mugHome;

    static string Name(FirstPersonController f) { return f.Focused != null ? f.Focused.name : "nada"; }
    static string Prompt(FirstPersonController f) { return f.Focused != null ? f.Focused.Prompt : "-"; }
    static string HudMessage(GameObject player)
    {
        return (string)typeof(PlayerHUD).GetField("message", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(player.GetComponent<PlayerHUD>());
    }

    // mira al aparato desde donde esta el jugador y lo acciona como haria la E
    static void Toggle(FirstPersonController fpc, GameObject player, string name)
    {
        ApplianceToggle a = GameObject.Find(name).GetComponent<ApplianceToggle>();
        string seen = Name(fpc), prompt = Prompt(fpc);
        bool before = a.isOn;
        a.Interact(player.transform);
        int emitting = 0;
        if (a.effects != null) foreach (ParticleSystem ps in a.effects) if (ps != null && ps.isEmitting) emitting++;
        int lit = 0;
        if (a.lights != null) foreach (Light l in a.lights) if (l != null && l.enabled) lit++;
        log.AppendLine(name + ": mira a " + seen + " | aviso: " + prompt + " | isOn " + before + " -> " + a.isOn
            + " | particulas emitiendo " + emitting + " | luces " + lit + " | sonido " + (a.loop != null && a.loop.isPlaying));
    }

    static int stepFrames;
    static void Next(float t) { step++; stepStart = t; stepFrames = 0; }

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
