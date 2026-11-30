using System.Collections.Generic;
using UnityEngine;

// Base de todo lo que el jugador puede usar con la tecla E (puertas, interruptores...).
// Cada objeto interactivo tiene un Collider marcado como Trigger: cuando el jugador (tag "Player")
// entra, el objeto queda "al alcance". El FirstPersonController elige el que tiene mas centrado
// en la mirada y le llama Interact().
public abstract class Interactable : MonoBehaviour
{
    static readonly List<Interactable> inRange = new List<Interactable>();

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

    // El interactivo al alcance mas alineado con la vista (minimo ~70 grados desde el centro).
    public static Interactable Best(Transform view)
    {
        Interactable best = null;
        float bestDot = 0.35f;
        foreach (Interactable i in inRange)
        {
            if (i == null || !i.isActiveAndEnabled) continue;
            Vector3 to = i.FocusPoint - view.position;
            float dot = Vector3.Dot(view.forward, to.normalized);
            if (dot > bestDot) { bestDot = dot; best = i; }
        }
        return best;
    }
}
