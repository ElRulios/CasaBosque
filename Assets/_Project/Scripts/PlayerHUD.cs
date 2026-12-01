using UnityEngine;

// Interfaz en pantalla (IMGUI, sin assets extra):
//  - punto de mira y aviso "Presiona E para..." del objeto que se mira
//  - contador de notas encontradas y mensajes (meta, avisos)
//  - panel de texto para notas y objetos inspeccionados
//  - menu de pausa (Esc) con los ajustes de camara: sensibilidad, invertir Y, campo de vision y suavizado
[RequireComponent(typeof(FirstPersonController))]
public class PlayerHUD : MonoBehaviour
{
    public float controlsHintSeconds = 10f;

    FirstPersonController player;
    string message;
    float messageUntil;
    string panelTitle, panelBody, panelFooter;
    bool panelLeft;
    GUIStyle center, small, box, title, body, button, label;
    Texture2D boxBg, paperBg;

    public static PlayerHUD Instance { get; private set; }

    void Awake()
    {
        Instance = this;
        player = GetComponent<FirstPersonController>();
    }

    public void ShowMessage(string text, float seconds)
    {
        message = text;
        messageUntil = Time.time + seconds;
    }

    // Panel de lectura: a la izquierda (objeto inspeccionado, para no taparlo) o centrado (nota).
    public void ShowPanel(string heading, string text, string footer, bool leftSide)
    {
        panelTitle = heading;
        panelBody = text;
        panelFooter = footer;
        panelLeft = leftSide;
    }

    public void HidePanel() { panelTitle = panelBody = panelFooter = null; }

    static Texture2D Solid(Color c)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    void Styles()
    {
        int h = Screen.height;
        if (center == null)
        {
            boxBg = Solid(new Color(0f, 0f, 0f, 0.6f));
            paperBg = Solid(new Color(0.93f, 0.88f, 0.76f, 0.97f));
            center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, richText = true, wordWrap = true };
            label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, richText = true };
            box = new GUIStyle(GUI.skin.box);
            box.normal.background = boxBg;
            title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold, wordWrap = true };
            body = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true, richText = true };
            button = new GUIStyle(GUI.skin.button);
        }
        center.fontSize = Mathf.Max(14, h / 32);
        small.fontSize = label.fontSize = Mathf.Max(12, h / 48);
        title.fontSize = Mathf.Max(16, h / 30);
        body.fontSize = Mathf.Max(13, h / 42);
        button.fontSize = Mathf.Max(12, h / 46);
        Color ink = new Color(1f, 0.96f, 0.88f);
        center.normal.textColor = small.normal.textColor = label.normal.textColor = ink;
    }

    void OnGUI()
    {
        Styles();
        float w = Screen.width, h = Screen.height;

        if (player.Paused) { PauseMenu(w, h); return; }

        if (panelTitle != null) Panel(w, h);

        if (player.Modal == null)
        {
            // punto de mira
            float s = Mathf.Max(4f, h / 160f);
            Color old = GUI.color;
            GUI.color = player.Focused != null ? new Color(1f, 0.85f, 0.45f) : new Color(1f, 1f, 1f, 0.7f);
            GUI.DrawTexture(new Rect(w / 2 - s / 2, h / 2 - s / 2, s, s), Texture2D.whiteTexture);
            GUI.color = old;

            if (player.Focused != null)
            {
                Rect r = new Rect(w * 0.22f, h * 0.62f, w * 0.56f, h * 0.07f);
                GUI.Box(r, GUIContent.none, box);
                GUI.Label(r, player.Focused.Prompt, center);
            }
        }

        if (NoteCollectible.Total > 0)
        {
            Rect r = new Rect(w - Mathf.Max(190f, w * 0.17f) - 16, 16, Mathf.Max(190f, w * 0.17f), small.fontSize * 2.2f);
            GUI.Box(r, GUIContent.none, box);
            GUI.Label(new Rect(r.x + 10, r.y, r.width - 20, r.height), "Notas  <b>" + NoteCollectible.Found + " / " + NoteCollectible.Total + "</b>", label);
        }

        if (Time.timeSinceLevelLoad < controlsHintSeconds)
        {
            Rect r = new Rect(16, 16, Mathf.Max(280f, w * 0.27f), small.fontSize * 8.4f);
            GUI.Box(r, GUIContent.none, box);
            GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height),
                "<b>Casa en el bosque</b>\nEncuentra las 5 notas de la casa\nWASD  moverse     Raton  mirar\nShift  correr      Espacio  saltar\nE  usar, examinar, leer\nEsc  pausa y ajustes de camara", small);
        }

        if (!string.IsNullOrEmpty(message) && Time.time < messageUntil)
        {
            Rect r = new Rect(w * 0.2f, h * 0.16f, w * 0.6f, h * 0.1f);
            GUI.Box(r, GUIContent.none, box);
            GUI.Label(r, message, center);
        }
    }

    void Panel(float w, float h)
    {
        Rect r = panelLeft ? new Rect(w * 0.04f, h * 0.22f, w * 0.3f, h * 0.56f)
                           : new Rect(w * 0.27f, h * 0.1f, w * 0.46f, h * 0.8f);
        GUIStyle bg = new GUIStyle(GUI.skin.box);
        bg.normal.background = panelLeft ? boxBg : paperBg;
        GUI.Box(r, GUIContent.none, bg);
        Color ink = panelLeft ? new Color(1f, 0.96f, 0.88f) : new Color(0.22f, 0.16f, 0.1f);
        title.normal.textColor = body.normal.textColor = ink;
        float pad = Mathf.Max(14f, w * 0.015f);
        GUI.Label(new Rect(r.x + pad, r.y + pad, r.width - pad * 2, title.fontSize * 2.6f), panelTitle, title);
        GUI.Label(new Rect(r.x + pad, r.y + pad + title.fontSize * 2.4f, r.width - pad * 2, r.height - pad * 3 - title.fontSize * 4f), panelBody, body);
        if (!string.IsNullOrEmpty(panelFooter))
        {
            GUIStyle f = new GUIStyle(body) { fontStyle = FontStyle.Italic, alignment = TextAnchor.LowerLeft };
            f.fontSize = small.fontSize;
            GUI.Label(new Rect(r.x + pad, r.yMax - pad - f.fontSize * 2f, r.width - pad * 2, f.fontSize * 2f), panelFooter, f);
        }
    }

    void PauseMenu(float w, float h)
    {
        GUI.Box(new Rect(0, 0, w, h), GUIContent.none, box);
        float pw = Mathf.Clamp(w * 0.36f, 380f, 640f), row = Mathf.Max(34f, h / 18f);
        Rect p = new Rect((w - pw) / 2, h * 0.16f, pw, row * 10.2f);
        GUI.Box(p, GUIContent.none, box);
        float x = p.x + 24, cw = p.width - 48, y = p.y + 16;
        GUI.Label(new Rect(p.x, y, p.width, row * 1.2f), "<b>Pausa</b>", center); y += row * 1.4f;

        GUI.Label(new Rect(x, y, cw, row), "Sensibilidad del raton   <b>" + (GameSettings.Sensitivity / GameSettings.DefaultSensitivity).ToString("0.00") + "x</b>", label); y += row * 0.8f;
        GameSettings.Sensitivity = GUI.HorizontalSlider(new Rect(x, y, cw, row * 0.5f), GameSettings.Sensitivity, 0.05f, 0.6f); y += row * 0.8f;

        GUI.Label(new Rect(x, y, cw, row), "Campo de vision   <b>" + GameSettings.Fov.ToString("0") + "</b>", label); y += row * 0.8f;
        GameSettings.Fov = Mathf.Round(GUI.HorizontalSlider(new Rect(x, y, cw, row * 0.5f), GameSettings.Fov, 60f, 90f)); y += row * 0.8f;

        GUI.Label(new Rect(x, y, cw, row), "Suavizado de camara   <b>" + (GameSettings.Smoothing < 0.01f ? "no" : Mathf.RoundToInt(GameSettings.Smoothing * 100f) + "%") + "</b>", label); y += row * 0.8f;
        GameSettings.Smoothing = GUI.HorizontalSlider(new Rect(x, y, cw, row * 0.5f), GameSettings.Smoothing, 0f, 0.8f); y += row * 0.8f;

        GUIStyle toggle = new GUIStyle(GUI.skin.toggle) { fontSize = label.fontSize };
        toggle.normal.textColor = toggle.onNormal.textColor = label.normal.textColor;
        GameSettings.InvertY = GUI.Toggle(new Rect(x, y, cw, row * 0.8f), GameSettings.InvertY, "  Invertir eje Y", toggle); y += row * 1.1f;

        float bw = (cw - 20) / 3f;
        if (GUI.Button(new Rect(x, y, bw, row), "Continuar", button)) player.SetPaused(false);
        if (GUI.Button(new Rect(x + bw + 10, y, bw, row), "Restablecer", button)) GameSettings.ResetDefaults();
        if (GUI.Button(new Rect(x + 2 * (bw + 10), y, bw, row), "Salir", button))
        {
            GameSettings.Save();
            Application.Quit();
        }
    }
}
