using UnityEngine;

// Meta del recorrido (dormitorio). Si hay notas en el nivel, solo se completa con todas;
// si faltan, avisa cuantas quedan.
[RequireComponent(typeof(Collider))]
public class GoalTrigger : MonoBehaviour
{
    [TextArea] public string message = "Has encontrado todas las notas y llegado al dormitorio. Recorrido completado.";
    public float showSeconds = 6f;
    public AudioClip completeClip;
    bool reached;

    void Awake() { GetComponent<Collider>().isTrigger = true; }

    void OnTriggerEnter(Collider other)
    {
        if (reached || !other.CompareTag("Player")) return;
        PlayerHUD hud = other.GetComponentInParent<PlayerHUD>();
        if (hud == null) return;
        if (NoteCollectible.Total > 0 && !NoteCollectible.AllFound)
        {
            int left = NoteCollectible.Total - NoteCollectible.Found;
            hud.ShowMessage("Has llegado al dormitorio, pero aun falta" + (left == 1 ? " 1 nota" : "n " + left + " notas") + " por encontrar.", 4f);
            return;
        }
        reached = true;
        hud.ShowMessage(message, showSeconds);
        Sfx.Play(completeClip, 0.8f);
    }
}
