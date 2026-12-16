using UnityEngine;

// Ajustes del jugador que se guardan entre partidas (PlayerPrefs): sensibilidad del raton,
// eje Y invertido, campo de vision y suavizado de la camara. Se editan desde el menu de pausa.
public static class GameSettings
{
    public const float DefaultSensitivity = 0.22f;   // grados por pixel de raton
    public const float DefaultFov = 72f;

    public static float Sensitivity = DefaultSensitivity;
    public static bool InvertY;
    public static float Fov = DefaultFov;
    public static float Smoothing;                     // 0 = respuesta directa, 0.8 = muy suave

    static bool loaded;

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        Sensitivity = PlayerPrefs.GetFloat("cb.sensitivity", DefaultSensitivity);
        InvertY = PlayerPrefs.GetInt("cb.invertY", 0) == 1;
        Fov = PlayerPrefs.GetFloat("cb.fov", DefaultFov);
        Smoothing = PlayerPrefs.GetFloat("cb.smoothing", 0f);
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat("cb.sensitivity", Sensitivity);
        PlayerPrefs.SetInt("cb.invertY", InvertY ? 1 : 0);
        PlayerPrefs.SetFloat("cb.fov", Fov);
        PlayerPrefs.SetFloat("cb.smoothing", Smoothing);
        PlayerPrefs.Save();
    }

    public static void ResetDefaults()
    {
        Sensitivity = DefaultSensitivity;
        InvertY = false;
        Fov = DefaultFov;
        Smoothing = 0f;
        Save();
    }
}
