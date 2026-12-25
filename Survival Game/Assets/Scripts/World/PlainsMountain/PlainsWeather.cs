using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

public sealed class PlainsWeather
{
    private readonly GameObject root;
    private readonly Mesh mesh;
    private readonly Material material;
    private readonly List<Vector3> positions = new List<Vector3>(19000);
    private readonly List<Color> colors = new List<Color>(19000);
    private readonly List<Vector2> uv = new List<Vector2>(19000);
    private readonly List<int> indices = new List<int>(60000);
    private Camera view;
    private DayNightManager clock;
    private bool paused, lightingHeld, restored = true;
    private Color oldSky, oldAmbient, oldEquator;
    private float intensity, spin, funnel, phaseBlend;
    private Vector3 eye;
    private Color energy;
    private Light sun;
    private float originalLight;

    public PlainsWeather(Shader shader)
    {
        root = new GameObject("Summit weather");
        material = new Material(shader);
        noise = CloudMap();
        material.SetTexture("_Cloud", noise);
        mesh = new Mesh { name = "Storm ribbons" };
        mesh.MarkDynamic();
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        clock = Object.FindFirstObjectByType<DayNightManager>();
        sun = RenderSettings.sun;
        if (!sun)
        {
            foreach (var candidate in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (candidate.type == LightType.Directional && candidate.enabled) { sun = candidate; break; }
        }
    }

    private void Strip(Vector3 a, Vector3 b, float width, Color color, bool arc)
    {
        Vector3 axis = Vector3.Cross(b - a, eye - a).normalized * width;
        int n = positions.Count;
        positions.Add(a - axis); positions.Add(a + axis); positions.Add(b + axis); positions.Add(b - axis);
        for (int j = 0; j < 4; j++)
        {
            colors.Add(color);
            uv.Add(new Vector2(arc ? 1 : 0, j == 0 || j == 3 ? -1 : 1));
        }
        indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
        indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
    }

    // Wind bands use soft vertex edges. Charged strands use the existing
    // PlainsStorm shader's white core and coloured halo.
    private void Vertex(Vector3 p, Color c, float u, float v)
    {
        positions.Add(p);
        colors.Add(c);
        uv.Add(new Vector2(u, v));
    }

    private void Join(int n, int stride)
    {
        indices.Add(n - stride); indices.Add(n); indices.Add(n + 1);
        indices.Add(n - stride); indices.Add(n + 1); indices.Add(n - stride + 1);
    }

    private readonly Texture2D noise;
    private const float Tau = 6.2831853f;

    // Tileable turbulence, shared by all layers. Does not touch Unity's random state.
    private static Texture2D CloudMap()
    {
        const int size = 256;
        var rng = new System.Random(427);
        var field = new float[size * size];
        float weight = .48f;
        for (int side = 8; side <= 128; side *= 2)
        {
            var grid = new float[side * side];
            for (int i = 0; i < grid.Length; i++) grid[i] = (float)rng.NextDouble();
            for (int y = 0; y < size; y++)
            {
                float v = y * side / (float)size;
                int a = (int)v * side, b = (a + side) % grid.Length;
                float fy = Mathf.SmoothStep(0, 1, v - (int)v);
                for (int x = 0; x < size; x++)
                {
                    float u = x * side / (float)size;
                    int l = (int)u, r = (l + 1) % side;
                    float fx = Mathf.SmoothStep(0, 1, u - l);
                    field[y * size + x] += weight * Mathf.Lerp(Mathf.Lerp(grid[a + l], grid[a + r], fx),
                        Mathf.Lerp(grid[b + l], grid[b + r], fx), fy);
                }
            }
            weight *= .55f;
        }
        var pixels = new Color32[field.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            byte c = (byte)(255 * Mathf.Clamp01(field[i]));
            pixels[i] = new Color32(c, c, c, 255);
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static Vector3 Wall(Vector3 centre, float radius, float lift, float scale, float angle, float h, float inset)
    {
        float flare = Mathf.Max(0, h);
        float r = radius + scale * (34f * flare * flare + inset);
        return centre + new Vector3(r * Mathf.Cos(angle), lift * h, r * Mathf.Sin(angle));
    }

    private static float Jag(float k, float seed)
    {
        return Mathf.Sin(k * 1.57f + seed) * .52f + Mathf.Sin(k * 2.79f + seed * 3f) * .27f
            + Mathf.Sin(k * .47f + seed * 1.7f) * 1.2f;
    }

    private void Arc(Vector3 centre, float radius, float lift, float scale, Vector2 start,
        Vector2 delta, float seed, float alpha, bool fork)
    {
        int count = fork ? 10 : 30;
        Vector3 previous = Vector3.zero;
        for (int i = 0; i <= count; i++)
        {
            float t = i / (float)count;
            Vector2 q = start + delta * t;
            float bend = Mathf.Clamp01(10 * t) * (fork ? .48f : 1f);
            q.x += bend * Jag(i, seed) * .016f;
            q.y += bend * Jag(i, seed + 7f) * .019f;
            Vector3 p = Wall(centre, radius, lift, scale, q.x, q.y, -.65f);
            if (i > 0)
            {
                Color c = energy;
                c.a = alpha * (fork ? .68f : 1f) * (1f - t * t * .94f);
                float width = (fork ? .42f : 1.05f) * scale * (1f - .6f * t);
                Vector3 d = (p - previous) * .075f;
                Strip(previous - d, p + d, width, c, true);
            }
            if (!fork && (i == 6 || i == 14 || i == 20))
                Arc(centre, radius, lift, scale, q, new Vector2(delta.x * .26f,
                    i == 14 || q.y < .13f ? .105f : -.094f), seed + i, alpha, true);
            previous = p;
        }
    }

    private void Vortex(Vector3 centre, float radius, float height)
    {
        float strength = Mathf.SmoothStep(0, 1, funnel);
        float scale = Mathf.Clamp(radius / 60f, .55f, 1.45f);
        float lift = height * (.67f + .33f * strength);
        material.SetVector("_Origin", new Vector4(centre.x, centre.z, 1f / radius, 0));
        material.SetFloat("_Spin", spin);
        // Continue the outer wind wall into a rounded vault. At the shoulder
        // radial contraction starts with zero slope. At the pole height levels off.
        const int around = 112, shoulder = 16, crown = 20;
        for (int layer = 0; layer < 2; layer++)
        {
            int rows = layer == 0 ? shoulder + crown - 1 : shoulder + 5;
            for (int j = 0; j <= rows; j++)
            {
                float t = Mathf.Max(0f, (j - shoulder) / (float)crown);
                float h = j <= shoulder ? -.14f + .05f * j : .66f + .70f * t * (2f - t);
                float radial = layer == 0 ? 1f - t * t : 1f;
                float fade = Mathf.SmoothStep(0f, 1f, strength * (1.35f - .25f * h));
                if (layer == 1) fade *= 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, .94f, h));
                for (int i = 0; i <= around; i++)
                {
                    float angle = (i % around) * Tau / around;
                    float twist = angle - spin * (.54f + layer * .16f) - h * 2.3f;
                    float fold = Mathf.Sin(5 * twist) + .45f * Mathf.Sin(9 * twist + h * 6f);
                    float offset = layer == 0 ? 4.8f + fold * 1.6f : 1.6f + .84f * fold;
                    Vector3 point = Wall(centre, radius, lift, scale, angle, h, offset);
                    point.x = centre.x + (point.x - centre.x) * radial;
                    point.z = centre.z + (point.z - centre.z) * radial;
                    int n = positions.Count;
                    Vertex(point, new Color(0, layer, 0, fade), -3f, h);
                    if (i > 0 && j > 0) Join(n - 1, around + 1);
                }
            }
            if (layer != 0) continue;
            int pole = positions.Count;
            Vertex(centre + Vector3.up * (lift * 1.36f), new Color(0, 0, 0, Mathf.SmoothStep(0, 1, strength * 1.01f)), -3f, 1.36f);
            for (int j = pole - around - 1; j < pole - 1; j++)
            {
                indices.Add(j);
                indices.Add(j + 1);
                indices.Add(pole);
            }
        }
        // Local discharges stay on the inside face. Their shape is stable for each pulse.
        for (int i = 0; i < 6; i++)
        {
            float cycle = spin * .84f + i * .381966f;
            float seed = Mathf.Floor(cycle) + i * 8.31f;
            float age = Mathf.Repeat(cycle, 1);
            float pulse = Mathf.SmoothStep(0, 1, age * 14f) * (1f - Mathf.SmoothStep(0, 1, (age - .1f) / .42f));
            if (pulse < .005f) continue;
            float a = i * Tau / 6 + spin * .55f + .24f * Mathf.Sin(seed * 8);
            float h = i % 2 == 0 ? .095f + .035f * Mathf.Sin(seed * 3.9f) : .38f + .21f * Mathf.Sin(seed * 3.9f);
            Arc(centre, radius, lift, scale, new Vector2(a, h),
                new Vector2(.56f + .2f * Mathf.Sin(seed), (i % 2 == 0 ? .041f : .12f) * Mathf.Cos(seed)),
                seed, pulse * strength * (.85f + .15f * phaseBlend), false);
        }
        Wind(centre, radius, scale, lift, strength);
    }

    private void Mist(Vector3 mid, Vector3 axis, float length, float height, float seed, float opacity)
    {
        float fade = Mathf.Clamp01((Vector3.Distance(eye, mid) - 1.8f) / 5f);
        if (fade < .01f || opacity < .001f) return;
        Vector3 w = axis * length;
        Vector3 up = Vector3.up * height;
        Color c = new Color(.76f, seed, .82f, opacity * fade);
        int n = positions.Count;
        Vertex(mid - w - up, c, 3, -1);
        Vertex(mid - w + up, c, 3, 1);
        Vertex(mid + w - up, c, 5, -1);
        Vertex(mid + w + up, c, 5, 1);
        Join(n + 2, 2);
    }

    private void Wind(Vector3 centre, float radius, float scale, float lift, float strength)
    {
        // Gust fronts entrain leaves and torn wisps of condensation at the rim.
        float travel = spin + .19f * Mathf.Sin(spin * 1.57f) + .07f * Mathf.Sin(spin * 3.22f);
        for (int i = 0; i < 370; i++)
        {
            float seed = Mathf.Repeat(i * .618034f, 1f);
            float s = Mathf.Repeat(i * .41421356f, 1f);
            float t = Mathf.Repeat(i * .7548777f + travel * (.11f + .08f * s), 1f);
            float a = i * 2.39996f + travel * (.52f + .31f * seed);
            Vector3 radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 tangent = new Vector3(-radial.z, 0, radial.x);
            float bob = Mathf.Sin(a * 3.1f + seed * 8f);
            float h = t * t * (.09f + .67f * s);
            float r = radius * (.71f + .245f * seed + .03f * bob) + scale * 34f * h * h;
            Vector3 p = centre + radial * r + Vector3.up * (.32f + lift * h + .26f * bob);
            float life = strength * Mathf.Clamp01(6 * t) * Mathf.Clamp01(4 * (1 - t));
            if (i < 175)
            {
                Mist(p, tangent + Vector3.up * (.03f + .09f * t + .035f * bob),
                    scale * (4f + 8 * s), scale * (.7f + 2.1f * seed), seed, life * (.11f + .13f * s));
            }
            else
            {
                float roll = travel * (5 + 8 * s) + i;
                Vector3 axis = tangent * Mathf.Cos(roll) + Vector3.up * Mathf.Sin(roll);
                Color grit = Color.Lerp(new Color(.065f, .07f, .06f), new Color(.34f, .31f, .18f), seed);
                grit.a = life * .56f;
                Strip(p, p + axis * scale * (.11f + .19f * seed), scale * (.023f + .046f * s), grit, false);
            }
        }
        // Low, intermittent sheets crossing the eye, with far less opacity near the boss.
        Vector3 along = new Vector3(.94f, 0, -.341f);
        Vector3 across = new Vector3(-along.z, 0, along.x);
        for (int i = 0; i < 84; i++)
        {
            float seed = Mathf.Repeat(i * .618034f, 1f);
            float z = Mathf.Repeat(i * .7548777f, 1f) * 1.8f - .9f;
            float x = Mathf.Repeat(seed * 2 + travel * (.22f + .13f * seed), 2f) - 1;
            float bob = Mathf.Sin(3 * travel + 12 * i);
            float fade = Mathf.Clamp01((.97f - Mathf.Sqrt(x * x + z * z)) * 5f);
            Vector3 p = centre + (along * x + across * z) * radius + Vector3.up * (.22f + .83f * seed * seed + .15f * bob);
            Mist(p, along + Vector3.up * .024f * bob, scale * (4 + 6 * seed), .38f + .51f * seed,
                seed, strength * fade * (.105f + .045f * bob));
        }
    }

    // Render behind opaque terrain, including when the camera uses a skybox.
    private void Overcast()
    {
        if (intensity < .001f) return;
        float size = Mathf.Max(10f, view.nearClipPlane * 4f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 normal = i < 2 ? Vector3.right : (i < 4 ? Vector3.up : Vector3.forward);
            Vector3 a = i < 2 ? Vector3.forward : Vector3.right;
            Vector3 b = Vector3.Cross(normal, a);
            Vector3 mid = eye + normal * ((i % 2 == 0 ? 1 : -1) * size);
            a *= size;
            b *= size;
            int n = positions.Count;
            Color c = new Color(1, 1, 1, intensity);
            Vertex(mid - a - b, c, -6, 0);
            Vertex(mid - a + b, c, -6, 0);
            Vertex(mid + a - b, c, -6, 0);
            Vertex(mid + a + b, c, -6, 0);
            Join(n + 2, 2);
        }
    }

    public void Tick(Vector3 summit, float radius, float height, float speed, float target, bool rage, bool fighting)
    {
        if (!view) view = Camera.main;
        if (!view) return;
        float time = Time.time;
        if (restored)
        {
            restored = false;
            root.SetActive(true);
        }
        // Leave the live day/night values alone until the encounter starts.
        if (fighting && !lightingHeld)
        {
            oldSky = view.backgroundColor;
            oldAmbient = RenderSettings.ambientSkyColor;
            oldEquator = RenderSettings.ambientEquatorColor;
            if (sun) originalLight = sun.intensity;
            lightingHeld = true;
            if (clock && clock.enabled)
            {
                paused = true;
                clock.enabled = false;
            }
        }
        intensity = Mathf.MoveTowards(intensity, target, Time.deltaTime * .65f);
        phaseBlend = Mathf.MoveTowards(phaseBlend, rage ? 1f : 0f, Time.deltaTime / 1.45f);
        material.SetFloat("_Fury", phaseBlend);
        energy = Color.Lerp(new Color(.18f, .59f, 1f), new Color(.26f, .83f, 1f), phaseBlend);
        if (lightingHeld)
        {
            float shade = Mathf.SmoothStep(0f, 1f, funnel);
            Color sky = Color.Lerp(new Color(.20f, .22f, .245f), new Color(.095f, .20f, .31f), phaseBlend);
            view.backgroundColor = Color.Lerp(oldSky, sky, shade);
            RenderSettings.ambientSkyColor = Color.Lerp(oldAmbient, sky, shade * .74f);
            RenderSettings.ambientEquatorColor = Color.Lerp(oldEquator, sky, shade * .62f);
            if (sun) sun.intensity = originalLight * (1f - .45f * shade);
        }
        positions.Clear(); colors.Clear(); uv.Clear(); indices.Clear();
        eye = view.transform.position;
        spin += Time.deltaTime * speed * (1f + .55f * phaseBlend);
        funnel = Mathf.MoveTowards(funnel, fighting ? 1f : 0f, Time.deltaTime * (fighting ? .72f : .30f));
        Overcast();
        if (funnel > 0f) Vortex(summit, radius, height);
        float wind = 1 + phaseBlend * .5f;
        int drops = Mathf.RoundToInt(690 * intensity * wind);
        Color rain = new Color(.69f, .82f, .94f, .19f * intensity);
        for (int i = 0; i < drops; i++)
        {
            float y = Mathf.Repeat(i * 1.267f - time * 22f, 17) - 7;
            float x = Mathf.Repeat(i * 6.895f + time * 12, 26) - 13;
            float z = Mathf.Repeat(i * 9.78f + time * (-4.35f), 26) - 13;
            Vector3 p = eye + new Vector3(x, y, z);
            float d2 = (p - eye).sqrMagnitude;
            if (d2 < 9f) continue;
            rain.a = .19f * intensity * Mathf.SmoothStep(0, 1, (d2 - 9f) / 40f);
            Strip(p, p + new Vector3(.18f, -.33f, -.065f), .008f, rain, false);
        }
        mesh.Clear();
        mesh.SetVertices(positions);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
    }

    public void Restore()
    {
        if (restored) return;
        restored = true;
        if (root) root.SetActive(false);
        if (lightingHeld)
        {
            if (view) view.backgroundColor = oldSky;
            RenderSettings.ambientSkyColor = oldAmbient;
            RenderSettings.ambientEquatorColor = oldEquator;
            if (sun) sun.intensity = originalLight;
            lightingHeld = false;
        }
        if (paused && clock) clock.enabled = true;
        paused = false;
        intensity = funnel = spin = phaseBlend = 0;
    }

    public void Dispose()
    {
        Restore();
        Object.Destroy(root);
        Object.Destroy(material);
        Object.Destroy(noise);
        Object.Destroy(mesh);
    }
}
