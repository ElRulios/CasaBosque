using UnityEngine;

// Aparato o elemento que se enciende/apaga con E: chimenea, televisor, grifos, ducha, cocina.
// Al cambiar de estado activa o detiene sus particulas, luces, brillo (emision) de los materiales
// indicados, componentes extra (p. ej. la imagen animada del TV) y su sonido en bucle.
[RequireComponent(typeof(Collider))]
public class ApplianceToggle : Interactable
{
    [Header("Texto")]
    public string objectName = "la chimenea";
    public string onVerb = "encender";
    public string offVerb = "apagar";
    public bool isOn;

    [Header("Efectos")]
    public ParticleSystem[] effects;
    public Light[] lights;
    [Tooltip("Renderers con un material que brilla al encender (se busca por nombre en glowMaterial).")]
    public Renderer[] glowRenderers;
    public string glowMaterial = "M_Ember";
    [ColorUsage(false, true)] public Color glowColor = new Color(4f, 1.6f, 0.4f);
    [Tooltip("Componentes que solo funcionan encendidos (TVScreen, TorchFlicker...).")]
    public Behaviour[] behaviours;

    [Header("Sonido")]
    public AudioSource loop;
    public AudioClip toggleOnClip, toggleOffClip;

    [Tooltip("Punto que hay que mirar para usarlo (por defecto, la raiz).")]
    public Transform focus;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock block;

    public override string Prompt
    {
        get { return "Presiona E para " + (isOn ? offVerb : onVerb) + " " + objectName; }
    }

    public override Vector3 FocusPoint
    {
        get { return focus != null ? focus.position : transform.position + Vector3.up * 0.5f; }
    }

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        block = new MaterialPropertyBlock();
        Apply(true);
    }

    public override void Interact(Transform user)
    {
        isOn = !isOn;
        Apply(false);
        AudioClip c = isOn ? toggleOnClip : toggleOffClip;
        if (c != null) AudioSource.PlayClipAtPoint(c, FocusPoint, 0.8f);
    }

    public void Apply(bool instant)
    {
        foreach (ParticleSystem ps in effects)
        {
            if (ps == null) continue;
            if (isOn) ps.Play(true);
            else ps.Stop(true, instant ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
        }
        foreach (Light l in lights) if (l != null) l.enabled = isOn;
        foreach (Behaviour b in behaviours) if (b != null) b.enabled = isOn;
        foreach (Renderer r in glowRenderers)
        {
            if (r == null) continue;
            Material[] mats = r.sharedMaterials;
            for (int k = 0; k < mats.Length; k++)
            {
                if (mats[k] == null || !mats[k].name.StartsWith(glowMaterial)) continue;
                r.GetPropertyBlock(block, k);
                block.SetColor(EmissionId, isOn ? glowColor : Color.black);
                r.SetPropertyBlock(block, k);
            }
        }
        if (loop != null)
        {
            if (isOn && !loop.isPlaying) loop.Play();
            else if (!isOn) loop.Stop();
        }
    }
}
