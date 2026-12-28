using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The shared look for the inventory, crafting, stats and hotbar: flat grey panels,
/// square corners, light borders and white text. The stat bars use the same red,
/// blue and orange as the main HUD. Change a colour here and every page follows.
public static class UITheme
{
    // ---------- Palette ----------
    public static readonly Color PanelFill   = new Color(0.30f, 0.30f, 0.30f, 0.97f);
    public static readonly Color PanelBorder = new Color(0.80f, 0.80f, 0.80f, 1f);
    public static readonly Color SlotFill    = new Color(0.43f, 0.43f, 0.43f, 0.97f);
    public static readonly Color SlotHover   = new Color(0.58f, 0.58f, 0.58f, 1f);
    public static readonly Color SlotBorder  = new Color(0.68f, 0.68f, 0.68f, 1f);
    public static readonly Color DarkFill    = new Color(0.13f, 0.13f, 0.13f, 0.98f);   // empty bars, item details
    public static readonly Color TextPrimary = Color.white;
    public static readonly Color TextMuted   = new Color(0.88f, 0.88f, 0.88f, 1f);
    public static readonly Color TextDark    = new Color(0.10f, 0.10f, 0.10f, 1f);      // on the open tab
    public static readonly Color HealthColour  = new Color(0.94f, 0.27f, 0.27f, 1f);
    public static readonly Color StaminaColour = new Color(0.30f, 0.60f, 1.00f, 1f);
    public static readonly Color HungerColour  = new Color(1.00f, 0.62f, 0.20f, 1f);

    public const int PanelBorderWidth = 3;
    public const int SlotBorderWidth = 2;

    /// Space between a panel's edge and what is on it.
    public const float Padding = 28f;

    // ---------- Sprites ----------
    private static readonly Dictionary<int, Sprite> frames = new();
    private static Sprite triangle;
    private static Sprite softCircle;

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

    /// A square outline of the given thickness in pixels.
    public static Sprite Frame(int thickness)
    {
        if (frames.TryGetValue(thickness, out var cached) && cached != null) return cached;
        int size = thickness * 2 + 6;
        var s = BuildSprite(size, size, thickness + 1, (x, y) =>
            Mathf.Min(Mathf.Min(x, size - x), Mathf.Min(y, size - y)) < thickness ? 1f : 0f);
        frames[thickness] = s;
        return s;
    }

    /// A solid triangle pointing right, used between the crafting grid and its result.
    public static Sprite Triangle()
    {
        if (triangle != null) return triangle;
        const int size = 64;
        triangle = BuildSprite(size, size, 0, (x, y) =>
            (size - x) * 0.5f - Mathf.Abs(y - size * 0.5f) + 0.5f);
        return triangle;
    }

    /// A circle that fades smoothly to nothing, for the glow and shadow of items on the ground.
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

    // ---------- Element helpers ----------

    /// Creates a child Image that ignores clicks. With no sprite it is a flat rectangle.
    public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        return image;
    }

    /// Outlines a rect just inside its edges. Layout groups on the parent leave it alone.
    public static Image AddBorder(Transform parent, int thickness, Color color)
    {
        var border = MakeImage(parent, "Border", Frame(thickness), color);
        Stretch(border.rectTransform);
        border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return border;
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

    /// A flat panel with a border. Put the content inside the returned rect.
    public static RectTransform MakePanel(Transform parent, string name, float width, float height)
    {
        var rt = MakeImage(parent, name, null, PanelFill).rectTransform;
        Anchor(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
        AddBorder(rt, PanelBorderWidth, PanelBorder);
        return rt;
    }
}

/// A damped spring, used by the held item, item drops and breakable trees and rocks.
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

/// Easing curves for the timed animations of the held item, item drops and resources.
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
