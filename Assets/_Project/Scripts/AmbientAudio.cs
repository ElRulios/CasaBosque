using UnityEngine;

// Ambiente del bosque (viento y pajaros): fuerte fuera, apagado dentro de la casa.
public class AmbientAudio : MonoBehaviour
{
    public AudioSource forest;
    public float outsideVolume = 0.55f, insideVolume = 0.12f;
    [Tooltip("Planta de la casa (x, z) min y max.")]
    public Vector4 houseRect = new Vector4(0f, 0f, 20f, 40f);

    void Update()
    {
        Vector3 p = transform.position;
        bool inside = p.x > houseRect.x && p.x < houseRect.z && p.z > houseRect.y && p.z < houseRect.w && p.y > -0.4f;
        float target = inside ? insideVolume : outsideVolume;
        forest.volume = Mathf.MoveTowards(forest.volume, target, Time.deltaTime * 0.5f);
    }
}
