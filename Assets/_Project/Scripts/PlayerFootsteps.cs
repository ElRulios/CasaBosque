using UnityEngine;

// Pisadas: un sonido por paso, sincronizado con el balanceo de la camara. Suena distinto
// sobre el terreno (cesped) que sobre la casa, el porche o los escalones (madera).
[RequireComponent(typeof(FirstPersonController))]
public class PlayerFootsteps : MonoBehaviour
{
    public AudioClip[] wood, grass;
    public AudioSource source;
    public float volume = 0.55f;

    FirstPersonController player;
    int lastStep;

    void Awake() { player = GetComponent<FirstPersonController>(); }

    void Update()
    {
        int step = Mathf.FloorToInt(player.StepPhase);
        if (step == lastStep) return;
        lastStep = step;
        if (!player.Grounded || player.Speed < 0.5f) return;
        bool onGrass = false;
        RaycastHit hit;
        if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out hit, 1f, ~0, QueryTriggerInteraction.Ignore))
            onGrass = hit.collider.name == "Terreno";
        AudioClip[] set = onGrass ? grass : wood;
        if (set == null || set.Length == 0) return;
        source.pitch = Random.Range(0.92f, 1.08f);
        source.PlayOneShot(set[Random.Range(0, set.Length)], volume * (player.Speed > 4.5f ? 1.2f : 1f));
    }
}
