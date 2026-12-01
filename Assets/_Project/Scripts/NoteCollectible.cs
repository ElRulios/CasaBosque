using System.Collections.Generic;
using UnityEngine;

// Nota coleccionable: con E se lee en pantalla (panel de papel). Las notas encontradas se cuentan
// en el HUD ("Notas 2/5"); con todas, la meta del dormitorio completa el recorrido.
// Mientras no se ha leido, unas chispitas ayudan a localizarla.
[RequireComponent(typeof(Collider))]
public class NoteCollectible : Interactable, IModalView
{
    public int number = 1;
    public string title = "Nota";
    [TextArea(6, 20)] public string text;
    public ParticleSystem sparkle;
    public AudioClip paperClip, foundClip;

    static readonly List<NoteCollectible> all = new List<NoteCollectible>();
    static int found;
    bool read;

    public static int Total { get { return all.Count; } }
    public static int Found { get { return found; } }
    public static bool AllFound { get { return all.Count > 0 && found >= all.Count; } }

    // Con "Enter Play Mode" sin recarga de dominio los estaticos sobreviven: se limpian al iniciar.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { all.Clear(); found = 0; }

    public override string Prompt { get { return read ? "Presiona E para releer la nota" : "Presiona E para leer la nota"; } }

    public override Vector3 FocusPoint { get { return transform.position + Vector3.up * 0.02f; } }

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        if (!all.Contains(this)) all.Add(this);
    }

    void OnDestroy() { all.Remove(this); }

    public override void Interact(Transform user)
    {
        FirstPersonController.Instance.OpenModal(this);
        PlayerHUD.Instance.ShowPanel(title, text, "Nota " + number + " de " + Total + "  ·  E o Esc para cerrar", false);
        Sfx.Play(paperClip, 0.8f);
        if (!read)
        {
            read = true;
            found++;
            if (sparkle != null) sparkle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Sfx.Play(foundClip, 0.5f);
        }
    }

    public void ModalLook(Vector2 deg) { }

    public void Close()
    {
        PlayerHUD.Instance.HidePanel();
        if (AllFound) PlayerHUD.Instance.ShowMessage("Has encontrado las " + Total + " notas. Ve al dormitorio.", 5f);
        else PlayerHUD.Instance.ShowMessage("Notas encontradas: " + Found + " de " + Total, 2.5f);
    }
}
