using UnityEngine;

// Sonidos 2D del jugador (papel, recoger objeto, campanita de nota encontrada).
public static class Sfx
{
    static AudioSource source;

    public static void Play(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        if (source == null)
        {
            GameObject g = new GameObject("Sfx2D");
            Object.DontDestroyOnLoad(g);
            source = g.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.playOnAwake = false;
        }
        source.PlayOneShot(clip, volume);
    }
}
