using UnityEngine;

// Build once per HUD. RawImage handles the same canvas batching as the track.
internal static class FishMarker
{
    public static Texture2D Create()
    {
        const int width = 192, height = 112;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Fish marker",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        Color32 ink = new Color32(6, 24, 42, 255);
        var pixels = new Color32[width * height];
        for (int j = 0; j < height; j++)
        for (int i = 0; i < width; i++)
        {
            float x = (i + .5f - width / 2) / 4;
            float y = (j + .5f - height / 2) / 4;
            float body = (x - 2) * (x - 2) / 256 + y * y / 110;
            bool tail = x >= -22 && x < -8 && Mathf.Abs(y) < (-x - 8) * .85f;
            if (body > 1.24f && !tail) continue;
            bool white = body <= .83f || (x >= -19.5f && x < -8 && Mathf.Abs(y) < (-x - 10) * .78f);
            bool eye = (x - 10) * (x - 10) + (y - 2) * (y - 2) < 6;
            pixels[j * width + i] = white && !eye ? (Color32)Color.white : ink;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
