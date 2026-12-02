using UnityEngine;
using UnityEngine.UI;

/// <summary>Opaque inner-space mist; resources belong to the dialogue background.</summary>
public sealed class InnerSpaceBackdrop : MonoBehaviour
{
    Texture2D texture;
    Sprite sprite;

    void Awake()
    {
        const int width = 512, height = 288;
        texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float u = x / (width - 1f), v = y / (height - 1f);
            float haze = Mathf.Exp(-((u - .55f) * (u - .55f) * 6f + (v - .47f) * (v - .47f) * 9f));
            float floor = Mathf.Exp(-((u - .55f) * (u - .55f) * 11f + (v - .37f) * (v - .37f) * 170f));
            float mist = Mathf.PerlinNoise(u * 5f, v * 9f) * .08f * haze;
            float value = .42f + haze * .43f + floor * .12f + mist;
            pixels[y * width + x] = new Color(value, value, value, 1f);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f);
        GetComponent<Image>().sprite = sprite;
    }

    void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
    }
}
