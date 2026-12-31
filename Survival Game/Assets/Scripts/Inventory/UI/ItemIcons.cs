using System;
using System.Collections.Generic;
using UnityEngine;

/// Gives every item a proper icon without needing any image assets.
/// Each icon is painted once in code from simple shapes and then cached.
/// To use a real icon instead, put a Sprite named exactly like the item
/// (for example "Wood" or "FireSword") in a Resources/ItemIcons folder and it
/// is picked up automatically in place of the painted one.
public static class ItemIcons
{
    private const int Size = 128;
    private static readonly Dictionary<ItemType, Sprite> cache = new();

    /// Returns the icon for an item: a sprite from Resources/ItemIcons if one exists, otherwise a painted one.
    /// Icons are cached, so each one is only built once.
    public static Sprite Get(ItemType type)
    {
        if (cache.TryGetValue(type, out var cached) && cached != null) return cached;

        Sprite sprite = Resources.Load<Sprite>("ItemIcons/" + type);
        if (sprite == null) sprite = Paint(type);
        cache[type] = sprite;
        return sprite;
    }

    /// Paints the shape that matches the item type.
    private static Sprite Paint(ItemType type)
    {
        var p = new Painter();

        switch (type)
        {
            case ItemType.Wood: PaintLog(p); break;
            case ItemType.PlainsStone:
                PaintStone(p, new Color(0.80f, 0.84f, 0.86f), new Color(0.58f, 0.63f, 0.66f), new Color(0.38f, 0.42f, 0.46f));
                break;
            case ItemType.DesertStone:
                PaintStone(p, new Color(0.98f, 0.86f, 0.55f), new Color(0.84f, 0.66f, 0.36f), new Color(0.62f, 0.44f, 0.22f));
                break;
            case ItemType.BasicSword:
                PaintSword(p, new Color(0.93f, 0.96f, 1.00f), new Color(0.58f, 0.65f, 0.74f));
                break;
            case ItemType.FireSword:
                PaintSword(p, new Color(1.00f, 0.92f, 0.55f), new Color(0.95f, 0.32f, 0.10f));
                break;
            case ItemType.WaterBucket: PaintBucket(p); break;
            case ItemType.SpecialItem: PaintGem(p); break;
            case ItemType.RepairComponent: PaintGear(p); break;
            case ItemType.Mutton: PaintMeat(p); break;
            case ItemType.ChickenMeat: PaintChicken(p); break;
            case ItemType.DeerMeat: PaintVenison(p); break;
            default: PaintFallback(p, ItemInfo.GetColor(type)); break;
        }
        return p.ToSprite();
    }

    // ---------- Individual icons ----------

    /// A brown log lying diagonally, with bark streaks and a cut end showing growth rings.
    private static void PaintLog(Painter p)
    {
        Vector2 a = new Vector2(34f, 36f), b = new Vector2(90f, 92f);
        Color outline = new Color(0.16f, 0.09f, 0.05f);

        p.Fill(v => Painter.Capsule(v, a, b, 20f), Painter.Solid(outline));
        p.Fill(v => Painter.Capsule(v, a, b, 17f),
               Painter.Gradient(new Color(0.66f, 0.43f, 0.24f), new Color(0.40f, 0.25f, 0.13f), 110f, 20f));

        // Bark streaks run along the log.
        Vector2 dir = (b - a).normalized;
        Vector2 perp = new Vector2(-dir.y, dir.x);
        foreach (float o in new[] { -9f, -1f, 8f })
        {
            Vector2 s = a + dir * 8f + perp * o;
            Vector2 e = b - dir * 16f + perp * o;
            p.Fill(v => Painter.Capsule(v, s, e, 1.5f), Painter.Solid(new Color(0.27f, 0.16f, 0.08f, 0.75f)));
        }

        // The cut end, with growth rings.
        p.Fill(v => Painter.Circle(v, b, 17f), Painter.Solid(new Color(0.90f, 0.73f, 0.48f)));
        p.Fill(v => Mathf.Abs(Painter.Circle(v, b, 17f)) - 1.4f, Painter.Solid(new Color(0.50f, 0.31f, 0.16f)));
        p.Fill(v => Mathf.Abs(Painter.Circle(v, b, 10f)) - 1.0f, Painter.Solid(new Color(0.72f, 0.51f, 0.29f)));
        p.Fill(v => Painter.Circle(v, b, 3.2f), Painter.Solid(new Color(0.62f, 0.42f, 0.22f)));
    }

    /// A faceted rock. The three colours shade its top, left and right faces (light, mid and dark).
    private static void PaintStone(Painter p, Color light, Color mid, Color dark)
    {
        Vector2[] outer = { new(20, 46), new(34, 88), new(70, 104), new(104, 82), new(108, 44), new(66, 22) };
        Vector2[] top = { new(34, 88), new(70, 104), new(104, 82), new(68, 66) };
        Vector2[] left = { new(20, 46), new(34, 88), new(68, 66), new(58, 38) };
        Vector2[] right = { new(104, 82), new(108, 44), new(66, 22), new(58, 38), new(68, 66) };

        p.Fill(v => Painter.Polygon(v, outer) - 3f, Painter.Solid(new Color(0.10f, 0.10f, 0.12f)));
        p.Fill(v => Painter.Polygon(v, outer), Painter.Solid(mid));
        p.Fill(v => Painter.Polygon(v, left), Painter.Solid(Color.Lerp(mid, dark, 0.35f)));
        p.Fill(v => Painter.Polygon(v, right), Painter.Solid(dark));
        p.Fill(v => Painter.Polygon(v, top), Painter.Solid(light));

        // Highlight and a couple of cracks.
        p.Fill(v => Painter.Capsule(v, new Vector2(48f, 90f), new Vector2(66f, 96f), 2.4f),
               Painter.Solid(new Color(1f, 1f, 1f, 0.55f)));
        p.Fill(v => Painter.Capsule(v, new Vector2(70f, 64f), new Vector2(82f, 44f), 1.3f),
               Painter.Solid(new Color(0f, 0f, 0f, 0.28f)));
        p.Fill(v => Painter.Capsule(v, new Vector2(82f, 44f), new Vector2(90f, 36f), 1.3f),
               Painter.Solid(new Color(0f, 0f, 0f, 0.28f)));
    }

    /// A sword with a gold guard and grip. The blade colours tell the swords apart.
    private static void PaintSword(Painter p, Color bladeTop, Color bladeBottom)
    {
        Color outline = new Color(0.09f, 0.09f, 0.12f);

        p.SetRotation(-42f, new Vector2(64f, 64f));

        Vector2[] blade = { new(58, 48), new(70, 48), new(70, 100), new(64, 118), new(58, 100) };
        Func<Vector2, float> guard = v => Painter.Box(v, new Vector2(64f, 46f), new Vector2(19f, 4.5f), 3f);
        Func<Vector2, float> grip = v => Painter.Box(v, new Vector2(64f, 31f), new Vector2(4.8f, 11f), 2f);
        Func<Vector2, float> pommel = v => Painter.Circle(v, new Vector2(64f, 18f), 6.8f);

        Func<Vector2, float> all = v => Mathf.Min(Mathf.Min(Painter.Polygon(v, blade), guard(v)),
                                                  Mathf.Min(grip(v), pommel(v)));
        p.Fill(v => all(v) - 3f, Painter.Solid(outline));

        p.Fill(v => Painter.Polygon(v, blade), Painter.Gradient(bladeTop, bladeBottom, 118f, 48f));
        p.Fill(v => Painter.Capsule(v, new Vector2(64f, 54f), new Vector2(64f, 98f), 1.6f),
               Painter.Solid(new Color(0f, 0f, 0f, 0.22f)));
        p.Fill(v => Painter.Capsule(v, new Vector2(60.5f, 56f), new Vector2(60.5f, 97f), 1.1f),
               Painter.Solid(new Color(1f, 1f, 1f, 0.65f)));

        Color goldTop = new Color(1.00f, 0.84f, 0.38f), goldBottom = new Color(0.78f, 0.54f, 0.16f);
        p.Fill(guard, Painter.Gradient(goldTop, goldBottom, 51f, 41f));
        p.Fill(grip, Painter.Solid(new Color(0.42f, 0.25f, 0.14f)));
        foreach (float y in new[] { 25f, 31f, 37f })
        {
            float yy = y;
            p.Fill(v => Painter.Capsule(v, new Vector2(60f, yy), new Vector2(68f, yy + 2f), 1.1f),
                   Painter.Solid(new Color(0.22f, 0.12f, 0.06f, 0.8f)));
        }
        p.Fill(pommel, Painter.Gradient(goldTop, goldBottom, 25f, 11f));
        p.ClearRotation();
    }

    /// A wooden bucket with metal hoops and a handle, filled with water.
    private static void PaintBucket(Painter p)
    {
        Color outline = new Color(0.12f, 0.08f, 0.05f);
        Color steel = new Color(0.66f, 0.71f, 0.78f);

        // Handle: the upper half of a ring.
        Func<Vector2, float> handle = v => Mathf.Max(Mathf.Abs(Painter.Circle(v, new Vector2(64f, 82f), 32f)) - 2.4f, 82f - v.y);
        p.Fill(v => handle(v) - 2f, Painter.Solid(outline));
        p.Fill(handle, Painter.Solid(steel));

        Vector2[] body = { new(33, 84), new(95, 84), new(87, 24), new(41, 24) };
        p.Fill(v => Painter.Polygon(v, body) - 3f, Painter.Solid(outline));
        p.Fill(v => Painter.Polygon(v, body),
               Painter.Gradient(new Color(0.64f, 0.43f, 0.24f), new Color(0.40f, 0.26f, 0.14f), 84f, 24f));

        // Wooden staves and two metal hoops.
        foreach (float x in new[] { 48f, 64f, 80f })
        {
            float xx = x;
            p.Fill(v => Painter.Capsule(v, new Vector2(xx - (64f - xx) * 0.05f, 82f), new Vector2(xx - (64f - xx) * 0.12f, 26f), 1.0f),
                   Painter.Solid(new Color(0.25f, 0.14f, 0.07f, 0.55f)));
        }
        p.Fill(v => Painter.Capsule(v, new Vector2(36f, 67f), new Vector2(92f, 67f), 3.4f), Painter.Solid(steel));
        p.Fill(v => Painter.Capsule(v, new Vector2(40f, 42f), new Vector2(88f, 42f), 3.4f), Painter.Solid(steel));

        // Water at the rim.
        p.Fill(v => Painter.Ellipse(v, new Vector2(64f, 84f), new Vector2(32f, 10.5f)), Painter.Solid(outline));
        p.Fill(v => Painter.Ellipse(v, new Vector2(64f, 84f), new Vector2(29.5f, 8.2f)), Painter.Solid(new Color(0.30f, 0.66f, 0.94f)));
        p.Fill(v => Painter.Ellipse(v, new Vector2(60f, 86f), new Vector2(20f, 4.5f)), Painter.Solid(new Color(0.65f, 0.90f, 1f, 0.85f)));
    }

    /// A purple faceted gem (the special quest item).
    private static void PaintGem(Painter p)
    {
        Vector2[] outer = { new(38, 98), new(90, 98), new(112, 72), new(64, 18), new(16, 72) };
        Vector2[] table = { new(38, 98), new(90, 98), new(78, 72), new(50, 72) };
        Vector2[] left = { new(16, 72), new(38, 98), new(50, 72) };
        Vector2[] right = { new(112, 72), new(90, 98), new(78, 72) };
        Vector2[] lowLeft = { new(16, 72), new(50, 72), new(64, 18) };
        Vector2[] lowMid = { new(50, 72), new(78, 72), new(64, 18) };
        Vector2[] lowRight = { new(78, 72), new(112, 72), new(64, 18) };

        p.Fill(v => Painter.Polygon(v, outer) - 3f, Painter.Solid(new Color(0.12f, 0.05f, 0.2f)));
        p.Fill(v => Painter.Polygon(v, outer), Painter.Solid(new Color(0.55f, 0.25f, 0.82f)));
        p.Fill(v => Painter.Polygon(v, lowLeft), Painter.Solid(new Color(0.58f, 0.28f, 0.86f)));
        p.Fill(v => Painter.Polygon(v, lowMid), Painter.Solid(new Color(0.46f, 0.18f, 0.72f)));
        p.Fill(v => Painter.Polygon(v, lowRight), Painter.Solid(new Color(0.36f, 0.12f, 0.60f)));
        p.Fill(v => Painter.Polygon(v, left), Painter.Solid(new Color(0.70f, 0.40f, 0.94f)));
        p.Fill(v => Painter.Polygon(v, right), Painter.Solid(new Color(0.52f, 0.22f, 0.80f)));
        p.Fill(v => Painter.Polygon(v, table), Painter.Solid(new Color(0.90f, 0.70f, 1.00f)));
    }

    /// A teal cog with a hole in the middle (the repair component).
    private static void PaintGear(Painter p)
    {
        Vector2 c = new Vector2(64f, 64f);
        Func<Vector2, float> gear = v =>
        {
            float d = Painter.Circle(v, c, 30f);
            for (int i = 0; i < 8; i++)
            {
                Vector2 q = Painter.RotateAround(v, c, -i * 45f);
                d = Mathf.Min(d, Painter.Box(q, new Vector2(64f, 98f), new Vector2(8.5f, 11f), 2.5f));
            }
            return Mathf.Max(d, -Painter.Circle(v, c, 12.5f));
        };

        p.Fill(v => gear(v) - 3f, Painter.Solid(new Color(0.05f, 0.18f, 0.22f)));
        p.Fill(gear, Painter.Gradient(new Color(0.45f, 0.96f, 0.98f), new Color(0.12f, 0.55f, 0.64f), 108f, 20f));
        p.Fill(v => Mathf.Abs(Painter.Circle(v, c, 21f)) - 1.5f, Painter.Solid(new Color(0.03f, 0.25f, 0.30f, 0.45f)));
        p.Fill(v => Painter.Capsule(v, new Vector2(40f, 84f), new Vector2(56f, 94f), 2.2f), Painter.Solid(new Color(1f, 1f, 1f, 0.45f)));
    }

    /// A raw mutton leg with a bone, marbling and a highlight.
    private static void PaintMeat(Painter p)
    {
        Color outline = new Color(0.17f, 0.07f, 0.06f);
        Color bone = new Color(0.97f, 0.93f, 0.82f);

        p.SetRotation(34f, new Vector2(64f, 64f));

        Func<Vector2, float> meat = v => Painter.Ellipse(v, new Vector2(64f, 78f), new Vector2(31f, 35f));
        Func<Vector2, float> shaft = v => Painter.Capsule(v, new Vector2(64f, 52f), new Vector2(64f, 24f), 6.5f);
        Func<Vector2, float> knobs = v => Mathf.Min(Painter.Circle(v, new Vector2(57f, 16f), 8.5f),
                                                    Painter.Circle(v, new Vector2(71f, 16f), 8.5f));

        p.Fill(v => Mathf.Min(meat(v), Mathf.Min(shaft(v), knobs(v))) - 3f, Painter.Solid(outline));
        p.Fill(shaft, Painter.Solid(bone));
        p.Fill(knobs, Painter.Solid(bone));
        p.Fill(meat, Painter.Gradient(new Color(0.92f, 0.48f, 0.38f), new Color(0.62f, 0.22f, 0.20f), 112f, 44f));

        // Fat marbling, a highlight and the darker cut where the bone enters.
        p.Fill(v => Painter.Capsule(v, new Vector2(48f, 72f), new Vector2(62f, 82f), 1.7f), Painter.Solid(new Color(1f, 0.85f, 0.78f, 0.7f)));
        p.Fill(v => Painter.Capsule(v, new Vector2(66f, 92f), new Vector2(80f, 84f), 1.7f), Painter.Solid(new Color(1f, 0.85f, 0.78f, 0.7f)));
        p.Fill(v => Painter.Ellipse(v, new Vector2(52f, 92f), new Vector2(8f, 13f)), Painter.Solid(new Color(1f, 0.8f, 0.7f, 0.40f)));
        p.Fill(v => Painter.Ellipse(v, new Vector2(64f, 48f), new Vector2(14f, 6f)), Painter.Solid(new Color(0.97f, 0.62f, 0.58f)));
        p.Fill(shaft, v => v.y < 47f ? bone : new Color(0f, 0f, 0f, 0f));

        p.ClearRotation();
    }

    /// A raw chicken drumstick: pale pink, slimmer than the mutton leg and with a longer bone.
    private static void PaintChicken(Painter p)
    {
        Color outline = new Color(0.30f, 0.15f, 0.12f);
        Color bone = new Color(0.98f, 0.95f, 0.87f);

        p.SetRotation(-40f, new Vector2(64f, 64f));

        // The meat is a wide top tapering down to the bone.
        Func<Vector2, float> meat = v => Mathf.Min(Painter.Ellipse(v, new Vector2(64f, 86f), new Vector2(25f, 27f)),
                                                   Painter.Capsule(v, new Vector2(64f, 76f), new Vector2(64f, 54f), 13f));
        Func<Vector2, float> shaft = v => Painter.Capsule(v, new Vector2(64f, 52f), new Vector2(64f, 20f), 5f);
        Func<Vector2, float> knobs = v => Mathf.Min(Painter.Circle(v, new Vector2(58.5f, 13f), 7f),
                                                    Painter.Circle(v, new Vector2(69.5f, 13f), 7f));

        p.Fill(v => Mathf.Min(meat(v), Mathf.Min(shaft(v), knobs(v))) - 3f, Painter.Solid(outline));
        p.Fill(shaft, Painter.Solid(bone));
        p.Fill(knobs, Painter.Solid(bone));
        p.Fill(meat, Painter.Gradient(new Color(1.00f, 0.84f, 0.74f), new Color(0.90f, 0.58f, 0.50f), 112f, 44f));
        p.Fill(v => Painter.Ellipse(v, new Vector2(54f, 95f), new Vector2(6f, 10f)), Painter.Solid(new Color(1f, 1f, 1f, 0.45f)));

        p.ClearRotation();
    }

    /// A raw venison steak: dark red with a rim of fat and a round bone.
    private static void PaintVenison(Painter p)
    {
        Color outline = new Color(0.16f, 0.05f, 0.06f);
        Color fat = new Color(0.96f, 0.86f, 0.78f);
        Color marbling = new Color(0.88f, 0.55f, 0.52f);
        Vector2 bone = new Vector2(47f, 76f);

        p.SetRotation(-18f, new Vector2(64f, 64f));

        Func<Vector2, float> steak = v => Mathf.Min(Painter.Ellipse(v, new Vector2(54f, 70f), new Vector2(34f, 30f)),
                                                    Painter.Ellipse(v, new Vector2(80f, 54f), new Vector2(28f, 23f)));

        p.Fill(v => steak(v) - 3f, Painter.Solid(outline));
        p.Fill(steak, Painter.Solid(fat));
        p.Fill(v => steak(v) + 6f, Painter.Gradient(new Color(0.72f, 0.20f, 0.22f), new Color(0.48f, 0.10f, 0.14f), 100f, 32f));
        p.Fill(v => Painter.Circle(v, bone, 9f), Painter.Solid(fat));
        p.Fill(v => Painter.Circle(v, bone, 4f), Painter.Solid(new Color(0.70f, 0.38f, 0.34f)));
        p.Fill(v => Painter.Capsule(v, new Vector2(66f, 74f), new Vector2(78f, 62f), 1.8f), Painter.Solid(marbling));
        p.Fill(v => Painter.Capsule(v, new Vector2(82f, 50f), new Vector2(92f, 48f), 1.8f), Painter.Solid(marbling));
        p.Fill(v => Painter.Capsule(v, new Vector2(56f, 54f), new Vector2(66f, 52f), 1.8f), Painter.Solid(marbling));

        p.ClearRotation();
    }

    /// A plain rounded square in the item's colour, for any item without its own icon.
    private static void PaintFallback(Painter p, Color colour)
    {
        p.Fill(v => Painter.Box(v, new Vector2(64f, 64f), new Vector2(34f, 34f), 10f) - 3f, Painter.Solid(new Color(0.08f, 0.08f, 0.1f)));
        p.Fill(v => Painter.Box(v, new Vector2(64f, 64f), new Vector2(34f, 34f), 10f),
               Painter.Gradient(Color.Lerp(colour, Color.white, 0.35f), colour * 0.7f, 98f, 30f));
    }

    // ---------- The tiny painter ----------

    /// Paints shapes into a pixel buffer from signed-distance functions, so edges
    /// are antialiased without supersampling. Coordinates are in pixels, y up.
    private sealed class Painter
    {
        private readonly Color[] px = new Color[Size * Size];
        private float cosA = 1f, sinA = 0f;
        private Vector2 pivot;
        private bool rotated;

        /// Rotates everything drawn from now on around a point, until ClearRotation is called.
        public void SetRotation(float degrees, Vector2 around)
        {
            float r = -degrees * Mathf.Deg2Rad; // sample the shape un-rotated
            cosA = Mathf.Cos(r);
            sinA = Mathf.Sin(r);
            pivot = around;
            rotated = true;
        }

        /// Stops rotating new shapes.
        public void ClearRotation() => rotated = false;

        /// Turns a pixel position into the position the unrotated shape would be drawn at.
        private Vector2 ToShapeSpace(Vector2 v)
        {
            if (!rotated) return v;
            Vector2 d = v - pivot;
            return pivot + new Vector2(d.x * cosA - d.y * sinA, d.x * sinA + d.y * cosA);
        }

        /// Draws a shape: every pixel inside the distance function is blended over what is already there.
        public void Fill(Func<Vector2, float> sdf, Func<Vector2, Color> colour)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector2 q = ToShapeSpace(new Vector2(x + 0.5f, y + 0.5f));
                    float a = Mathf.Clamp01(0.5f - sdf(q));
                    if (a <= 0f) continue;

                    Color c = colour(q);
                    a *= c.a;
                    if (a <= 0f) continue;

                    int i = y * Size + x;
                    Color dst = px[i];
                    float outA = a + dst.a * (1f - a);
                    if (outA <= 0.0001f) continue;
                    float k = dst.a * (1f - a);
                    px[i] = new Color((c.r * a + dst.r * k) / outA,
                                      (c.g * a + dst.g * k) / outA,
                                      (c.b * a + dst.b * k) / outA,
                                      outA);
                }
        }

        /// Turns the painted pixels into a sprite.
        public Sprite ToSprite()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        // ----- colours -----
        /// A colour that is the same everywhere.
        public static Func<Vector2, Color> Solid(Color c) => _ => c;

        /// A colour that fades from `top` at yTop down to `bottom` at yBottom.
        public static Func<Vector2, Color> Gradient(Color top, Color bottom, float yTop, float yBottom)
            => v => Color.Lerp(bottom, top, Mathf.InverseLerp(yBottom, yTop, v.y));

        // ----- shapes (signed distance, negative inside) -----
        /// Distance to a circle's edge (negative inside). The shape functions below all work this way.
        public static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        /// Distance to an ellipse's edge.
        public static float Ellipse(Vector2 p, Vector2 c, Vector2 radii)
        {
            Vector2 q = new Vector2((p.x - c.x) / radii.x, (p.y - c.y) / radii.y);
            return (q.magnitude - 1f) * Mathf.Min(radii.x, radii.y);
        }

        /// Distance to a line segment with rounded ends (a thick line).
        public static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        /// Distance to a box with rounded corners.
        public static float Box(Vector2 p, Vector2 c, Vector2 half, float round)
        {
            float dx = Mathf.Abs(p.x - c.x) - (half.x - round);
            float dy = Mathf.Abs(p.y - c.y) - (half.y - round);
            float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - round;
        }

        /// Distance to a polygon's edge, from its list of corner points.
        public static float Polygon(Vector2 p, Vector2[] v)
        {
            float d = (p - v[0]).sqrMagnitude;
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));

                bool c1 = p.y >= v[i].y;
                bool c2 = p.y < v[j].y;
                bool c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        /// Rotates a point around a centre by an angle in degrees.
        public static Vector2 RotateAround(Vector2 v, Vector2 centre, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            Vector2 d = v - centre;
            return centre + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
        }
    }
}
