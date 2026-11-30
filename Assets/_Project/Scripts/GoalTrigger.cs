using UnityEngine;

// Meta del recorrido: al entrar el jugador muestra un mensaje en pantalla (una sola vez).
[RequireComponent(typeof(Collider))]
public class GoalTrigger : MonoBehaviour
{
    [TextArea] public string message = "Has llegado al dormitorio. Recorrido completado.";
    public float showSeconds = 5f;
    bool reached;

    void Awake() { GetComponent<Collider>().isTrigger = true; }

    void OnTriggerEnter(Collider other)
    {
        if (reached || !other.CompareTag("Player")) return;
        reached = true;
        PlayerHUD hud = other.GetComponentInParent<PlayerHUD>();
        if (hud != null) hud.ShowMessage(message, showSeconds);
    }
}
