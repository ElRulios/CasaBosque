using UnityEngine;

// Imagen animada del televisor (pixel art generado en tiempo real, 64x36):
// alterna "canales" (paisaje con nubes, peces en el mar, barras de color) con un instante de estatica
// al cambiar. La pantalla brilla con esa imagen y una luz tine la sala con su color medio.
public class TVScreen : MonoBehaviour
{
    public Renderer screen;
    public Light glow;
    public float channelSeconds = 7f;
    public float fps = 12f;

    const int W = 64, H = 36;
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    Texture2D tex;
    Color32[] px = new Color32[W * H];
    MaterialPropertyBlock block;
    float timer, t;
    float baseIntensity = 1f;
    int subIndex;

    void Awake()
    {
        tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        block = new MaterialPropertyBlock();
        if (glow != null) baseIntensity = glow.intensity;
        Material[] mats = screen.sharedMaterials;
        for (int k = 0; k < mats.Length; k++) if (mats[k] != null && mats[k].name.StartsWith("M_Screen")) subIndex = k;
    }

    void OnEnable() { t = 0f; Draw(0f); }

    void OnDisable()
    {
        if (screen == null || block == null) return;
        screen.GetPropertyBlock(block, subIndex);
        block.Clear();
        screen.SetPropertyBlock(block, subIndex);
    }

    void Update()
    {
        t += Time.deltaTime;
        timer += Time.deltaTime;
        if (timer < 1f / fps) return;
        timer = 0f;
        Draw(t);
    }

    // Tambien se usa desde el editor para las capturas de evidencia.
    public void Draw(float time)
    {
        if (tex == null) Awake();
        float ch = time / channelSeconds;
        int channel = Mathf.FloorToInt(ch) % 3;
        bool noise = ch - Mathf.Floor(ch) < 0.06f;
        System.Random rnd = new System.Random((int)(time * fps));
        long r = 0, g = 0, b = 0;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color32 c;
                if (noise) { byte v = (byte)rnd.Next(30, 230); c = new Color32(v, v, v, 255); }
                else if (channel == 0) c = Landscape(x, y, time);
                else if (channel == 1) c = Sea(x, y, time);
                else c = Bars(x, y, time);
                px[y * W + x] = c;
                r += c.r; g += c.g; b += c.b;
            }
        tex.SetPixels32(px);
        tex.Apply(false);
        screen.GetPropertyBlock(block, subIndex);
        block.SetTexture(BaseMap, tex);
        block.SetTexture(EmissionMap, tex);
        block.SetColor(BaseColor, Color.white);
        block.SetColor(EmissionColor, new Color(1.6f, 1.6f, 1.6f));
        screen.SetPropertyBlock(block, subIndex);
        if (glow != null)
        {
            float n = W * H * 255f;
            Color avg = new Color(r / n, g / n, b / n);
            glow.color = Color.Lerp(Color.white, avg, 0.8f);
            glow.intensity = baseIntensity * (0.6f + 0.6f * avg.grayscale);
        }
    }

    static Color32 Landscape(int x, int y, float t)
    {
        if (y > 22)
        {
            int cx = (int)(x + t * 6f) % 80;
            bool cloud = (y == 30 || y == 31) && cx > 10 && cx < 24 || (y == 27) && cx > 40 && cx < 52;
            if (cloud) return new Color32(245, 245, 250, 255);
            if ((x - 50) * (x - 50) + (y - 30) * (y - 30) < 12) return new Color32(255, 220, 120, 255);
            return new Color32(110, 160, 220, 255);
        }
        float hill = 16f + 4f * Mathf.Sin((x + t * 3f) * 0.15f) + 2f * Mathf.Sin((x + t * 5f) * 0.4f);
        if (y > hill) return new Color32(110, 160, 220, 255);
        return y > hill - 2 ? new Color32(90, 150, 70, 255) : new Color32(66, 120, 56, 255);
    }

    static Color32 Sea(int x, int y, float t)
    {
        float wave = 30f + Mathf.Sin(x * 0.3f + t * 2f);
        if (y > wave) return new Color32(150, 200, 235, 255);
        for (int k = 0; k < 3; k++)
        {
            int fx = (int)((x + t * (8 + k * 4) + k * 20) % 64), fy = 8 + k * 7;
            if (Mathf.Abs(fx - 32) < 3 && Mathf.Abs(y - fy) < 2) return new Color32(250, 150, 60, 255);
            if (fx == 29 && Mathf.Abs(y - fy) < 2) return new Color32(250, 110, 50, 255);
        }
        int shade = (int)(40 + y * 3);
        return new Color32(20, (byte)(60 + shade / 3), (byte)(110 + shade), 255);
    }

    static Color32 Bars(int x, int y, float t)
    {
        Color32[] bars = { new Color32(235, 235, 235, 255), new Color32(235, 235, 40, 255), new Color32(40, 235, 235, 255),
                           new Color32(40, 235, 40, 255), new Color32(235, 40, 235, 255), new Color32(235, 40, 40, 255), new Color32(40, 40, 235, 255) };
        if (y < 6) return ((x / 4 + (int)(t * 4f)) % 2 == 0) ? new Color32(20, 20, 20, 255) : new Color32(200, 200, 200, 255);
        return bars[Mathf.Clamp(x * 7 / W, 0, 6)];
    }
}
