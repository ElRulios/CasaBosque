using UnityEngine;

// Interfaz minima en pantalla: punto de mira, el aviso "Presiona E..." del objeto que se mira,
// la ayuda de controles al empezar, mensajes (meta) y el aviso de pausa cuando el cursor esta libre.
[RequireComponent(typeof(FirstPersonController))]
public class PlayerHUD : MonoBehaviour
{
    public float controlsHintSeconds = 10f;

    FirstPersonController player;
    string message;
    float messageUntil;
    GUIStyle center, small, box;

    void Awake() { player = GetComponent<FirstPersonController>(); }

    public void ShowMessage(string text, float seconds)
    {
        message = text;
        messageUntil = Time.time + seconds;
    }

    void Styles()
    {
        int h = Screen.height;
        if (center == null)
        {
            center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, richText = true };
            box = new GUIStyle(GUI.skin.box);
            Texture2D bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.55f));
            bg.Apply();
            box.normal.background = bg;
        }
        center.fontSize = Mathf.Max(14, h / 32);
        small.fontSize = Mathf.Max(12, h / 48);
        center.normal.textColor = small.normal.textColor = new Color(1f, 0.96f, 0.88f);
    }

    void OnGUI()
    {
        Styles();
        float w = Screen.width, h = Screen.height;

        if (!player.CursorLocked)
        {
            GUI.Box(new Rect(0, 0, w, h), GUIContent.none, box);
            GUI.Label(new Rect(0, h * 0.4f, w, h * 0.2f), "<b>Pausa</b>\nHaz clic para seguir explorando", center);
            return;
        }

        // punto de mira
        float s = Mathf.Max(4f, h / 160f);
        Color old = GUI.color;
        GUI.color = player.Focused != null ? new Color(1f, 0.85f, 0.45f) : new Color(1f, 1f, 1f, 0.7f);
        GUI.DrawTexture(new Rect(w / 2 - s / 2, h / 2 - s / 2, s, s), Texture2D.whiteTexture);
        GUI.color = old;

        if (player.Focused != null)
        {
            Rect r = new Rect(w * 0.25f, h * 0.62f, w * 0.5f, h * 0.07f);
            GUI.Box(r, GUIContent.none, box);
            GUI.Label(r, player.Focused.Prompt, center);
        }

        if (Time.timeSinceLevelLoad < controlsHintSeconds)
        {
            Rect r = new Rect(16, 16, Mathf.Max(260f, w * 0.26f), small.fontSize * 7.2f);
            GUI.Box(r, GUIContent.none, box);
            GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height),
                "<b>Casa en el bosque</b>\nWASD  moverse\nRaton  mirar\nShift  correr   Espacio  saltar\nE  puertas e interruptores\nEsc  liberar el cursor", small);
        }

        if (!string.IsNullOrEmpty(message) && Time.time < messageUntil)
        {
            Rect r = new Rect(w * 0.2f, h * 0.2f, w * 0.6f, h * 0.1f);
            GUI.Box(r, GUIContent.none, box);
            GUI.Label(r, message, center);
        }
    }
}
