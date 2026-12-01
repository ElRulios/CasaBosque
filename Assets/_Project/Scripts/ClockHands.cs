using UnityEngine;

// Reloj de pared: las agujas marcan la hora real del sistema y suena un tic cada segundo.
public class ClockHands : MonoBehaviour
{
    public Transform hourHand, minuteHand;
    public AudioSource tick;
    [Tooltip("1 o -1 segun el sentido de giro del eje local Z de las agujas.")]
    public float direction = -1f;
    int lastSecond = -1;

    void Update() { Apply(System.DateTime.Now); }

    public void Apply(System.DateTime now)
    {
        float minutes = now.Minute + now.Second / 60f;
        float hours = (now.Hour % 12) + minutes / 60f;
        if (minuteHand != null) minuteHand.localRotation = Quaternion.Euler(0f, 0f, direction * minutes * 6f);
        if (hourHand != null) hourHand.localRotation = Quaternion.Euler(0f, 0f, direction * hours * 30f);
        if (Application.isPlaying && tick != null && now.Second != lastSecond)
        {
            lastSecond = now.Second;
            tick.Play();
        }
    }
}
