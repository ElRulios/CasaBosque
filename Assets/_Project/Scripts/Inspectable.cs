using UnityEngine;

// Objeto que se puede examinar: con E se acerca a la camara, se gira con el raton (o el stick)
// y se muestra su descripcion. Con E o Esc vuelve a su sitio.
[RequireComponent(typeof(Collider))]
public class Inspectable : Interactable, IModalView
{
    public string displayName = "la taza";
    public string title = "Taza";
    [TextArea(3, 8)] public string description;
    [Tooltip("Rotacion inicial frente a la camara (grados).")]
    public Vector3 viewEuler = new Vector3(20f, 30f, 0f);
    public AudioClip pickupClip, dropClip;

    Renderer[] renderers;
    Vector3 homePos, centerLocal;
    Quaternion homeRot, userRot;
    float viewDistance;
    enum State { Idle, Inspecting, Returning }
    State state;

    public override string Prompt { get { return "Presiona E para examinar " + displayName; } }

    public override Vector3 FocusPoint { get { return Bounds().center; } }

    Bounds Bounds()
    {
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        renderers = GetComponentsInChildren<Renderer>();
        homePos = transform.position;
        homeRot = transform.rotation;
        Bounds b = Bounds();
        centerLocal = transform.InverseTransformPoint(b.center);
        viewDistance = Mathf.Clamp(b.size.magnitude * 1.6f, 0.32f, 0.9f);
    }

    public override void Interact(Transform user)
    {
        if (state == State.Inspecting) return;
        state = State.Inspecting;
        userRot = Quaternion.Euler(viewEuler);
        FirstPersonController.Instance.OpenModal(this);
        PlayerHUD.Instance.ShowPanel(title, description, "Mueve el raton para girarlo  ·  E o Esc para dejarlo", true);
        Sfx.Play(pickupClip, 0.7f);
    }

    public void ModalLook(Vector2 deg)
    {
        Transform view = FirstPersonController.Instance.View;
        userRot = Quaternion.AngleAxis(-deg.x * 2f, view.up) * Quaternion.AngleAxis(deg.y * 2f, view.right) * userRot;
    }

    public void Close()
    {
        state = State.Returning;
        PlayerHUD.Instance.HidePanel();
        Sfx.Play(dropClip, 0.6f);
    }

    void LateUpdate()
    {
        if (state == State.Idle) return;
        float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
        Vector3 targetPos;
        Quaternion targetRot;
        if (state == State.Inspecting)
        {
            Transform view = FirstPersonController.Instance.View;
            targetRot = Quaternion.LookRotation(view.forward, view.up) * userRot;
            // el centro del objeto queda delante de la camara, un poco a la derecha para no tapar el panel
            Vector3 center = view.position + view.forward * viewDistance + view.right * viewDistance * 0.18f;
            targetPos = center - targetRot * Vector3.Scale(centerLocal, transform.lossyScale);
        }
        else
        {
            targetPos = homePos;
            targetRot = homeRot;
        }
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPos, k), Quaternion.Slerp(transform.rotation, targetRot, k));
        if (state == State.Returning && (transform.position - homePos).sqrMagnitude < 1e-6f)
        {
            transform.SetPositionAndRotation(homePos, homeRot);
            state = State.Idle;
        }
    }
}
