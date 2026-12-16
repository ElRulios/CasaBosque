using UnityEngine;

// Antorcha / farol: hace parpadear una Point Light con ruido Perlin (intensidad y un poco el alcance),
// para que las luces de fuera parezcan llamas y no bombillas.
[RequireComponent(typeof(Light))]
public class TorchFlicker : MonoBehaviour
{
    [Range(0f, 1f)] public float intensityVariation = 0.25f;
    [Range(0f, 0.5f)] public float rangeVariation = 0.05f;
    public float speed = 7f;

    Light lightSource;
    float baseIntensity, baseRange, seed;

    void Awake()
    {
        lightSource = GetComponent<Light>();
        baseIntensity = lightSource.intensity;
        baseRange = lightSource.range;
        seed = Random.value * 100f;
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(seed, Time.time * speed) * 2f - 1f;          // -1..1
        float slow = Mathf.PerlinNoise(seed + 37f, Time.time * speed * 0.2f) * 2f - 1f;
        lightSource.intensity = baseIntensity * (1f + intensityVariation * (0.7f * n + 0.3f * slow));
        lightSource.range = baseRange * (1f + rangeVariation * n);
    }
}
