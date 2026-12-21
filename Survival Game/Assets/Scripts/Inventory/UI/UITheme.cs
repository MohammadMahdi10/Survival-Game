using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The one shared look for every inventory, crafting, stats and hotbar element.
/// Colours live here so the whole UI can be re-themed from a single place, and
/// the rounded panels, outlines and shadows are generated in code, so no image
/// assets are needed. Sprites are cached, so each shape is only built once.
public static class UITheme
{
    // ---------- Palette ----------
    public static readonly Color PanelFill   = new Color(0.05f, 0.085f, 0.10f, 0.93f);
    public static readonly Color PanelBorder = new Color(0.32f, 0.50f, 0.54f, 0.45f);
    public static readonly Color SlotFill    = new Color(0.095f, 0.145f, 0.165f, 0.95f);
    public static readonly Color SlotHover   = new Color(0.16f, 0.24f, 0.27f, 0.98f);
    public static readonly Color SlotBorder  = new Color(0.36f, 0.52f, 0.55f, 0.30f);
    public static readonly Color Accent      = new Color(0.96f, 0.73f, 0.28f, 1f);   // warm amber
    public static readonly Color TextPrimary = new Color(0.92f, 0.96f, 0.96f, 1f);
    public static readonly Color TextMuted   = new Color(0.58f, 0.69f, 0.71f, 1f);
    public static readonly Color HealthColour  = new Color(0.90f, 0.35f, 0.40f, 1f);
    public static readonly Color StaminaColour = new Color(0.96f, 0.80f, 0.32f, 1f);
    public static readonly Color HungerColour  = new Color(0.92f, 0.55f, 0.24f, 1f);

    // ---------- Sprites ----------
    private static readonly Dictionary<int, Sprite> filled = new();
    private static readonly Dictionary<int, Sprite> outlines = new();
    private static readonly Dictionary<int, Sprite> shadows = new();
    private static Sprite softCircle;
    private static Sprite circle;
    private static Sprite white;

    /// Signed distance to a rounded rectangle (negative inside).
    private static float RoundedDistance(float x, float y, float w, float h, float r)
    {
        float qx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
        float qy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    /// Makes a white sprite from a function that gives each pixel's alpha, with a 9-slice border.
    private static Sprite BuildSprite(int w, int h, int border, Func<float, float, float> alphaAt)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(alphaAt(x + 0.5f, y + 0.5f));
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        var b = new Vector4(border, border, border, border);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, b);
    }

    /// A white rounded rectangle, meant to be used as a 9-sliced Image.
    public static Sprite Rounded(int radius)
    {
        if (filled.TryGetValue(radius, out var cached) && cached != null) return cached;
        int size = radius * 2 + 4;
        var s = BuildSprite(size, size, radius + 1,
            (x, y) => 0.5f - RoundedDistance(x, y, size, size, radius));
        filled[radius] = s;
        return s;
    }

    /// Just the border of a rounded rectangle.
    public static Sprite RoundedOutline(int radius, int thickness)
    {
        int key = radius * 100 + thickness;
        if (outlines.TryGetValue(key, out var cached) && cached != null) return cached;
        int size = radius * 2 + 4;
        var s = BuildSprite(size, size, radius + 1, (x, y) =>
        {
            float d = RoundedDistance(x, y, size, size, radius);
            return Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + thickness + 0.5f);
        });
        outlines[key] = s;
        return s;
    }

    /// A soft drop shadow. Draw it larger than the panel by `blur` pixels on every side.
    public static Sprite Shadow(int radius, int blur)
    {
        int key = radius * 1000 + blur;
        if (shadows.TryGetValue(key, out var cached) && cached != null) return cached;
        int size = (radius + blur) * 2 + 4;
        int inner = size - blur * 2;
        var s = BuildSprite(size, size, radius + blur + 1, (x, y) =>
        {
            float d = RoundedDistance(x - blur, y - blur, inner, inner, radius);
            float t = Mathf.Clamp01((d + blur * 0.15f) / blur);
            return (1f - t * t * (3f - 2f * t)) * 0.85f;
        });
        shadows[key] = s;
        return s;
    }

    /// A smooth white circle.
    public static Sprite Circle()
    {
        if (circle != null) return circle;
        const int size = 64;
        circle = BuildSprite(size, size, 0, (x, y) =>
            0.5f - (new Vector2(x - size * 0.5f, y - size * 0.5f).magnitude - (size * 0.5f - 1f)));
        return circle;
    }

    /// A circle that fades smoothly to nothing, for glows and ground shadows.
    public static Sprite SoftCircle()
    {
        if (softCircle != null) return softCircle;
        const int size = 64;
        softCircle = BuildSprite(size, size, 0, (x, y) =>
        {
            float d = new Vector2(x - size * 0.5f, y - size * 0.5f).magnitude / (size * 0.5f);
            float t = Mathf.Clamp01(1f - d);
            return t * t * (3f - 2f * t);
        });
        return softCircle;
    }

    /// A plain white square, tinted by the Image colour (used for lines).
    public static Sprite White()
    {
        if (white != null) return white;
        white = BuildSprite(4, 4, 0, (x, y) => 1f);
        return white;
    }

    // ---------- Element helpers ----------

    /// Creates a child Image with the given sprite and colour. It ignores clicks unless raycast is true.
    public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycast;
        if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        return image;
    }

    /// Creates a child TextMeshPro label that ignores clicks and does not wrap.
    public static TMP_Text MakeText(Transform parent, string name, float size, Color color,
                                    TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        return text;
    }

    /// Makes a rect fill its parent, shrunk by `inset` on every side.
    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    /// Anchors a rect to a single point (or edge) of its parent.
    public static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    /// A rounded glass panel with a soft shadow and a thin border. Returns the panel
    /// rect; its children are drawn on top of it. Put the content you want on the card
    /// inside the returned rect.
    public static RectTransform MakeCard(Transform parent, string name, float width, float height,
                                         string title = null, int radius = 22)
    {
        var root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);
        var rt = (RectTransform)root.transform;
        rt.sizeDelta = new Vector2(width, height);

        const int blur = 26;
        var shadow = MakeImage(rt, "Shadow", Shadow(radius, blur), new Color(0f, 0f, 0f, 0.55f));
        var sr = shadow.rectTransform;
        sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one;
        sr.offsetMin = new Vector2(-blur, -blur - 8); sr.offsetMax = new Vector2(blur, blur - 8);

        var fill = MakeImage(rt, "Fill", Rounded(radius), PanelFill);
        Stretch(fill.rectTransform);
        var border = MakeImage(rt, "Border", RoundedOutline(radius, 2), PanelBorder);
        Stretch(border.rectTransform);

        // A faint highlight along the top edge gives the glass a little depth.
        var sheen = MakeImage(rt, "Sheen", Rounded(radius), new Color(1f, 1f, 1f, 0.025f));
        sheen.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        sheen.rectTransform.anchorMax = Vector2.one;
        sheen.rectTransform.offsetMin = new Vector2(3, 0);
        sheen.rectTransform.offsetMax = new Vector2(-3, -3);

        if (!string.IsNullOrEmpty(title))
        {
            var t = MakeText(rt, "Title", 22, TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            t.text = title.ToUpperInvariant();
            t.characterSpacing = 6f;
            Anchor(t.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, -28f),
                   new Vector2(500f, 34f));
        }
        return rt;
    }
}

/// A critically-damped-ish spring used for all UI motion. It overshoots a touch and
/// settles, which reads as "bouncy and smooth" instead of the stiff look of a lerp.
[Serializable]
public struct Spring
{
    public float value;
    public float velocity;

    /// Starts the spring at rest on a value.
    public Spring(float start)
    {
        value = start;
        velocity = 0f;
    }

    /// True once the spring is close enough to its target and has stopped moving.
    public bool IsSettled(float target, float epsilon = 0.0008f)
        => Mathf.Abs(value - target) < epsilon && Mathf.Abs(velocity) < epsilon * 4f;

    /// Advances the spring. Sub-steps keep it stable even after a long frame.
    public void Step(float target, float dt, float frequency = 14f, float damping = 0.75f)
    {
        dt = Mathf.Min(dt, 0.1f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            float accel = frequency * frequency * (target - value) - 2f * damping * frequency * velocity;
            velocity += accel * h;
            value += velocity * h;
        }
        if (IsSettled(target)) { value = target; velocity = 0f; }
    }

    /// Adds a sudden push to the spring's velocity, for a bounce.
    public void Kick(float impulse) => velocity += impulse;
}

/// Easing curves for the timed (non-spring) animations.
public static class Ease
{
    /// Starts fast and slows to a stop.
    public static float OutCubic(float t) { t = Mathf.Clamp01(t); return 1f - Mathf.Pow(1f - t, 3f); }
    /// Starts slow and speeds up.
    public static float InCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
    /// Slow at both ends, fast in the middle.
    public static float InOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }
    /// Overshoots the end a little, then settles back.
    public static float OutBack(float t, float overshoot = 1.70158f)
    {
        t = Mathf.Clamp01(t) - 1f;
        return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
    }
    /// A gentle version of OutCubic.
    public static float OutQuad(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
    /// A gentle version of InCubic.
    public static float InQuad(float t) { t = Mathf.Clamp01(t); return t * t; }
}
