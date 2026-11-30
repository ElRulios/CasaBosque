using UnityEngine;

// Interruptor de pared: con E enciende o apaga las luces de su habitacion y el brillo (emision)
// de las lamparas, y la palanca del interruptor cambia de posicion.
[RequireComponent(typeof(Collider))]
public class LightSwitch : Interactable
{
    public Light[] lights;
    [Tooltip("Pantallas de las lamparas: se apaga su emision.")]
    public Renderer[] lampRenderers;
    [Tooltip("Parte que se mueve al pulsar (opcional).")]
    public Transform lever;
    public bool isOn = true;
    public string roomName = "la habitacion";
    public AudioSource sound;
    public AudioClip clickClip;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock block;
    Color[][] onEmission;   // [renderer][submaterial]
    Quaternion leverRest;

    public override string Prompt
    {
        get { return (isOn ? "Presiona E para apagar la luz de " : "Presiona E para encender la luz de ") + roomName; }
    }

    public override Vector3 FocusPoint { get { return transform.position + Vector3.up * 0.075f; } }

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        block = new MaterialPropertyBlock();
        onEmission = new Color[lampRenderers.Length][];
        for (int i = 0; i < lampRenderers.Length; i++)
        {
            Material[] mats = lampRenderers[i] != null ? lampRenderers[i].sharedMaterials : new Material[0];
            onEmission[i] = new Color[mats.Length];
            for (int k = 0; k < mats.Length; k++)
                onEmission[i][k] = (mats[k] != null && mats[k].HasProperty(EmissionId)) ? mats[k].GetColor(EmissionId) : Color.black;
        }
        if (lever != null) leverRest = lever.localRotation;
        Apply();
    }

    public override void Interact(Transform user)
    {
        isOn = !isOn;
        Apply();
        if (sound != null && clickClip != null) sound.PlayOneShot(clickClip);
    }

    void Apply()
    {
        foreach (Light l in lights) if (l != null) l.enabled = isOn;
        for (int i = 0; i < lampRenderers.Length; i++)
        {
            Renderer r = lampRenderers[i];
            if (r == null) continue;
            for (int k = 0; k < onEmission[i].Length; k++)   // un bloque por submaterial (metal + pantalla)
            {
                r.GetPropertyBlock(block, k);
                block.SetColor(EmissionId, isOn ? onEmission[i][k] : Color.black);
                r.SetPropertyBlock(block, k);
            }
        }
        if (lever != null) lever.localRotation = leverRest * Quaternion.Euler(isOn ? 0f : 12f, 0f, 0f);
    }
}
