using System.Collections.Generic;
using UnityEngine;

// Base de todo lo que el jugador puede usar con la tecla E (puertas, interruptores...).
// Cada objeto interactivo tiene un Collider marcado como Trigger: cuando el jugador (tag "Player")
// entra, el objeto queda "al alcance". El FirstPersonController elige el que tiene mas centrado
// en la mirada y le llama Interact().
public abstract class Interactable : MonoBehaviour
{
    static readonly List<Interactable> inRange = new List<Interactable>();

    // Con "Enter Play Mode" sin recarga de dominio la lista estatica sobrevive: se limpia al iniciar.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inRange.Clear(); }

    // Texto que se muestra en pantalla, p. ej. "Presiona E para abrir la puerta".
    public abstract string Prompt { get; }

    public abstract void Interact(Transform user);

    // Punto que el jugador tiene que mirar (por defecto, el centro del objeto).
    public virtual Vector3 FocusPoint { get { return transform.position + Vector3.up; } }

    protected virtual void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !inRange.Contains(this)) inRange.Add(this);
    }

    protected virtual void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) inRange.Remove(this);
    }

    protected virtual void OnDisable() { inRange.Remove(this); }

    static readonly Collider[] overlap = new Collider[16];
    static readonly List<Interactable> candidates = new List<Interactable>();

    // El interactivo al alcance mas alineado con la vista (minimo ~70 grados desde el centro).
    // Al alcance = el jugador esta dentro de su Trigger Collider. Ademas de los eventos OnTriggerEnter/Exit
    // se consulta el solapamiento real de la capsula del jugador con los triggers (OverlapCapsule),
    // que no depende del orden de eventos de fisica (teletransportes, activar/desactivar el CharacterController).
    public static Interactable Best(Transform view, CharacterController body)
    {
        candidates.Clear();
        Bounds me = body != null ? body.bounds : new Bounds(view.position, Vector3.one);
        foreach (Interactable i in inRange)   // descarta entradas viejas (p. ej. tras un teletransporte sin OnTriggerExit)
        {
            Collider col = i != null ? i.GetComponent<Collider>() : null;
            if (col != null && col.bounds.Intersects(me)) candidates.Add(i);
        }
        if (body != null)
        {
            Vector3 c = body.transform.TransformPoint(body.center);
            float half = Mathf.Max(0f, body.height * 0.5f - body.radius);
            int n = Physics.OverlapCapsuleNonAlloc(c + Vector3.up * half, c - Vector3.up * half, body.radius,
                                                   overlap, ~0, QueryTriggerInteraction.Collide);
            for (int k = 0; k < n; k++)
            {
                if (!overlap[k].isTrigger) continue;
                Interactable i = overlap[k].GetComponent<Interactable>();
                if (i != null && !candidates.Contains(i)) candidates.Add(i);
            }
        }
        Interactable best = null;
        float bestDot = 0.35f;
        foreach (Interactable i in candidates)
        {
            if (i == null || !i.isActiveAndEnabled) continue;
            Vector3 to = i.FocusPoint - view.position;
            float dot = Vector3.Dot(view.forward, to.normalized);
            if (dot > bestDot) { bestDot = dot; best = i; }
        }
        return best;
    }
}
