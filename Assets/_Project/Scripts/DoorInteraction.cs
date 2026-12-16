using UnityEngine;

// Puerta interactiva: el jugador entra en el Trigger Collider de la puerta, pulsa E y la hoja gira 90 grados
// alrededor de la bisagra (DoorPivot) con Quaternion.Slerp. Siempre abre hacia el lado contrario al jugador,
// asi la hoja nunca lo empuja. Volver a pulsar E la cierra.
[RequireComponent(typeof(Collider))]
public class DoorInteraction : Interactable
{
    [Tooltip("Transform en la bisagra; su eje Y es el eje de giro.")]
    public Transform pivot;
    [Tooltip("Malla de la hoja, para saber hacia que lado barre al abrir.")]
    public Renderer leaf;
    public float openAngle = 90f;
    [Tooltip("Rapidez del Slerp (mas alto = abre mas rapido).")]
    public float speed = 4f;
    public AudioSource sound;
    public AudioClip openClip, closeClip;

    bool isOpen;
    Quaternion closedRot, targetRot;
    Vector3 leafCenterLocal;   // centro de la hoja en el espacio del pivot (puerta cerrada)

    public bool IsOpen { get { return isOpen; } }

    public override string Prompt
    {
        get { return isOpen ? "Presiona E para cerrar la puerta" : "Presiona E para abrir la puerta"; }
    }

    public override Vector3 FocusPoint
    {
        get { return pivot != null ? pivot.TransformPoint(leafCenterLocal) : base.FocusPoint; }
    }

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        if (pivot == null) pivot = transform.Find("DoorPivot");
        if (leaf == null && pivot != null) leaf = pivot.GetComponentInChildren<Renderer>();
        closedRot = pivot.localRotation;
        targetRot = closedRot;
        leafCenterLocal = leaf != null ? pivot.InverseTransformPoint(leaf.bounds.center) : Vector3.right * 0.7f;
    }

    public override void Interact(Transform user)
    {
        if (isOpen)
        {
            targetRot = closedRot;
            isOpen = false;
            Play(closeClip);
            return;
        }
        float side = OpenSideAwayFrom(user.position);
        targetRot = closedRot * Quaternion.Euler(0f, side * openAngle, 0f);
        isOpen = true;
        Play(openClip);
    }

    // +1 o -1: el sentido de giro que deja la hoja abierta mas lejos del jugador.
    float OpenSideAwayFrom(Vector3 userPos)
    {
        Quaternion parentRot = pivot.parent != null ? pivot.parent.rotation : Quaternion.identity;
        Vector3 axis = parentRot * closedRot * Vector3.up;
        Vector3 hinge = pivot.position;
        Vector3 arm = parentRot * closedRot * Vector3.Scale(leafCenterLocal, pivot.lossyScale);
        Vector3 a = hinge + Quaternion.AngleAxis(openAngle, axis) * arm;
        Vector3 b = hinge + Quaternion.AngleAxis(-openAngle, axis) * arm;
        userPos.y = a.y = b.y = 0f;
        return (a - userPos).sqrMagnitude >= (b - userPos).sqrMagnitude ? 1f : -1f;
    }

    void Update()
    {
        // Slerp exponencial: rapido al principio y suave al final, independiente de los FPS.
        float t = 1f - Mathf.Exp(-speed * Time.deltaTime);
        pivot.localRotation = Quaternion.Slerp(pivot.localRotation, targetRot, t);
    }

    void Play(AudioClip clip)
    {
        if (sound != null && clip != null) sound.PlayOneShot(clip);
    }
}
