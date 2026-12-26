using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class WillowAtmosphere : MonoBehaviour
{
    private DayNightManager clock;
    private bool resumeClock, active;
    private GameObject veil;
    private Material sky;
    private Mesh mesh;
    private Vector3 centre;
    private float radius, rage;
    private Camera view;
    private bool preview, breaking, shattered;
    private float entry;
    private GameObject ghost, pieces;
    private Mesh glass;
    private Material glassMat, ghostMat;
    private MaterialPropertyBlock tint;
    private Renderer ghostRenderer;
    private Renderer shell;
    private bool shellWasEnabled;

    private Shader fragments;
    private int effectLayer;
    private float originalFar;
    private bool extended;

    private static Shader Resolve(Shader assigned, string asset, string path)
    {
        Shader result = assigned ? assigned : Resources.Load<Shader>(asset);
        if (!result) result = Shader.Find(path);
        if (result && result.isSupported) return result;
        Debug.LogError("[Canopy FX] Assign " + asset + ".shader on Swamp Boss Phase and check shader import errors.");
        return null;
    }

    public void Begin(CircularForceField field, Shader veilSource, Shader fragmentSource, bool test = false)
    {
        if (active || !field) return;
        Shader shader = Resolve(veilSource, "WillowVeil", "PlanetFall/Willow Veil");
        fragments = Resolve(fragmentSource, "WillowFragments", "PlanetFall/Willow Fragments");
        preview = test;
        breaking = shattered = false;
        entry = 0f;
        active = true;
        rage = 0f;
        centre = field.transform.position;
        radius = field.Radius;
        clock = FindFirstObjectByType<DayNightManager>();
        resumeClock = clock && clock.enabled;
        if (resumeClock) clock.enabled = false;
        if (!clock) Debug.LogWarning("DayNightManager not found. Check the active scene.", this);
        view = Camera.main;
        if (!view) view = FindFirstObjectByType<Camera>();
        effectLayer = field.gameObject.layer;
        extended = false;
        if (view)
        {
            originalFar = view.farClipPlane;
            float required = radius * 3f + 15f;
            extended = originalFar < required;
            if (extended) view.farClipPlane = required;
        }
        foreach (var r in field.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.sharedMaterial || r.sharedMaterial.shader.name != "PlanetFall/Swamp Dread") continue;
            shell = r;
            shellWasEnabled = r.enabled;
            break;
        }
        if (shell) effectLayer = shell.gameObject.layer;
        if (view && (view.cullingMask & (1 << effectLayer)) == 0)
        {
            for (int i = 0; i < 32; i++)
                if ((view.cullingMask & (1 << i)) != 0) { effectLayer = i; break; }
        }
        Debug.Log($"[Canopy FX] Started. Radius {radius}, clock paused {resumeClock}, veil {shader}, fragments {fragments}, camera {view}", this);
        if (preview) MakeGhost();
        SetPhase(0f);
        if (!shader) return;
        veil = new GameObject("Canopy fog and sky");
        veil.layer = effectLayer;
        veil.transform.position = centre;
        veil.transform.localScale = Vector3.one;
        sky = new Material(shader);
        mesh = BuildVeil(radius + Mathf.Max(2f, radius * .05f));
        veil.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = veil.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = sky;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        SetPhase(0f);
    }

    private static Mesh BuildVeil(float r)
    {
        const int sides = 96;
        Vector3[] v = new Vector3[sides * 2 + 2];
        int[] triangles = new int[sides * 12];
        int top = sides * 2, bottom = top + 1;
        v[top] = Vector3.up * r;
        v[bottom] = Vector3.down * r;
        for (int i = 0; i < sides; i++)
        {
            float a = i * 2f * Mathf.PI / sides;
            Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
            int b = 2 * i, next = (b + 2) % top;
            v[b] = p + v[bottom];
            v[b + 1] = p + v[top];
            int[] face = { b, next, b + 1, next, next + 1, b + 1, top, b + 1, next + 1, bottom, next, b };
            face.CopyTo(triangles, i * 12);
        }
        var result = new Mesh { name = "Canopy veil", vertices = v, triangles = triangles };
        result.RecalculateBounds();
        return result;
    }

    public void SetPhase(float amount)
    {
        if (!active) return;
        rage = Mathf.Clamp01(amount);
        if (sky) sky.SetFloat("_Rage", rage);
        if (ghostMat)
        {
            ghostMat.SetColor("_Mist", Color.Lerp(new Color(.045f, .145f, .118f), new Color(.23f, .008f, .042f), rage));
            ghostMat.SetColor("_Sap", Color.Lerp(new Color(.58f, .86f, .14f), new Color(1, .025f, .09f), rage));
        }
    }

    public void Finish(bool victory)
    {
        if (!active) return;
        active = false;
        ClearGlass();
        if (veil) { veil.SetActive(false); Destroy(veil); }
        if (mesh) Destroy(mesh);
        if (sky) Destroy(sky);
        if (view)
        {
            if (extended) view.farClipPlane = originalFar;

        }
        if (clock && resumeClock) clock.enabled = true;
        Debug.Log("[Canopy FX] Restored sky and clock. Victory: " + victory, this);
        if (victory && !shattered)
        {
            if (shell && fragments) shell.enabled = false;
            Burst();
        }
        else if (shell && !victory) shell.enabled = shellWasEnabled;
        shell = null;
    }

    public void PreviewBurst()
    {
        if (active) Burst();
    }

    private void Burst()
    {
        Shader shader = fragments;
        if (!shader) { Debug.LogWarning("Missing Resources/WillowFragments.shader", this); return; }
        var go = new GameObject("Shattered canopy");
        go.layer = effectLayer;
        go.transform.position = centre;
        var particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 2400;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.useUnscaledTime = true;
        main.gravityModifier = .56f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.86f, .4f), new GradientAlphaKey(0, 1) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);
        var spin = particles.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
        var mat = new Material(shader);
        mat.SetColor("_Tint", Color.Lerp(new Color(.63f, 1, .13f), new Color(1, .045f, .1f), rage));
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        if (!renderer) renderer = go.AddComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.minParticleSize = .006f;
        renderer.maxParticleSize = .18f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        particles.Play();
        var random = new System.Random();
        float Next() => (float)random.NextDouble();
        int count = Mathf.Clamp(Mathf.RoundToInt(radius * 14f), 320, 1100);
        for (int i = 0; i < count; i++)
        {
            float a = Next() * Mathf.PI * 2f;
            float y = i % 3 == 0 ? Next() : Next() * .23f;
            float s = Mathf.Sqrt(1 - y * y);
            Vector3 n = new Vector3(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s);
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = centre,
                velocity = n * radius * (.62f + Next() * .62f) + Vector3.up * (Next() * 6f - 2f),
                startSize = Mathf.Clamp(radius * .022f, .32f, 2f) * (.25f + Next()),
                startLifetime = 1.2f + Next() * 1.6f,
                startColor = Color.white
            }, 1);
        }
        Debug.Log($"[Canopy FX] Shatter: {particles.particleCount} particles", this);
        Destroy(go, 3.2f);
        Destroy(mat, 3.2f);
    }

    private void LateUpdate()
    {
        if (!active || breaking) return;
        entry += Time.unscaledDeltaTime;
        float amount = Mathf.SmoothStep(0f, 1f, entry / .95f);
        if (!preview && shell && shell.sharedMaterial && shell.sharedMaterial.HasProperty("_Visibility"))
            amount = Mathf.Clamp01(shell.sharedMaterial.GetFloat("_Visibility"));
        if (sky) sky.SetFloat("_Fade", amount);
        if (preview && ghost)
        {
            ghost.transform.localScale = Vector3.one * (2f * radius * Mathf.Max(.001f, amount));
            ghostMat.SetFloat("_Visibility", amount);
        }
    }

    private void MakeGhost()
    {
        if (!shell || ghost || !shell.TryGetComponent(out MeshFilter source) || !source.sharedMesh) return;
        ghost = new GameObject("Canopy collapse visual");
        ghost.layer = effectLayer;
        ghost.transform.SetPositionAndRotation(centre, shell.transform.rotation);
        ghost.transform.localScale = Vector3.one * radius * 2f;
        ghost.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        ghostRenderer = ghost.AddComponent<MeshRenderer>();
        ghostRenderer.shadowCastingMode = ShadowCastingMode.Off;
        ghostRenderer.receiveShadows = false;
        ghostMat = new Material(shell.sharedMaterial);
        ghostRenderer.sharedMaterial = ghostMat;
        tint = new MaterialPropertyBlock();
        if (!preview)
        {
            shell.GetPropertyBlock(tint);
            ghostRenderer.SetPropertyBlock(tint);
        }
        ghostMat.SetFloat("_Visibility", preview ? 0f : 1f);
    }

    private void ClearGlass()
    {
        if (ghost) { ghost.SetActive(false); Destroy(ghost); }
        if (pieces) { pieces.SetActive(false); Destroy(pieces); }
        if (glass) Destroy(glass);
        if (glassMat) Destroy(glassMat);
        if (ghostMat) Destroy(ghostMat);
        ghost = pieces = null;
        glassMat = ghostMat = null;
        glass = null;
        points = output = null;
        shards = null;
    }

    public IEnumerator Shatter(float shrink, float duration, float hold = .75f)
    {
        if (!active || breaking || !fragments) yield break;
        breaking = true;
        MakeGhost();
        if (shell && !preview) shell.enabled = false;
        shrink = Mathf.Max(.1f, shrink);
        duration = Mathf.Max(.1f, duration);
        float initialFog = sky ? sky.GetFloat("_Fade") : 0f;
        BuildGlass();
        for (float elapsed = 0f; active && elapsed < shrink; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / shrink;
            float scale = 1f - t * t * (2f - t);
            if (sky) sky.SetFloat("_Fade", initialFog * (1f - Mathf.SmoothStep(0f, 1f, t)));
            if (ghost)
            {
                ghost.transform.localScale = Vector3.one * (2f * radius * scale);
                tint.SetFloat("_Glow", ghostMat.GetFloat("_Glow") * (1f + 2.25f * t * t));
                ghostRenderer.SetPropertyBlock(tint);
            }
            yield return null;
        }
        if (!active) yield break;
        if (sky) sky.SetFloat("_Fade", 0f);
        if (veil) veil.SetActive(false);
        if (ghost)
        {
            ghost.SetActive(false);
            ghost.transform.localScale = Vector3.zero;
        }
        for (float elapsed = 0f; active && elapsed < hold; elapsed += Time.unscaledDeltaTime)
            yield return null;
        if (!active) yield break;
        MoveGlass(0f, Mathf.Min(duration, 1.45f));
        pieces.SetActive(true);
        shattered = true;
        Burst();
        for (float elapsed = 0; active && elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / duration;
            MoveGlass(t, Mathf.Min(duration, 1.45f));
            yield return null;
        }
        if (active)
        {
            if (sky) sky.SetFloat("_Fade", 0f);
            ClearGlass();
        }
    }

    private struct Shard
    {
        public Vector3 pivot, axis, direction;
        public float speed, spin, lift;
    }
    private Shard[] shards;
    private Vector3[] points, output;

    private void BuildGlass()
    {
        const int n = 40, rows = 10;
        var random = new System.Random(107);
        float R() => (float)random.NextDouble();
        Vector3[,] grid = new Vector3[rows + 1, n];
        for (int y = 0; y <= rows; y++)
            for (int x = 0; x < n; x++)
            {
                float a = (x + (R() - .5f) * .68f + .32f * (y % 2)) * 2f * Mathf.PI / n;
                float b = (y + (y == 0 || y == rows ? 0f : (R() - .5f) * .7f)) * .5f * Mathf.PI / rows;
                grid[y, x] = y == rows ? Vector3.up : new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
            }
        shards = new Shard[n * (rows * 2 - 1)];
        int length = shards.Length * 3;
        points = new Vector3[length];
        output = new Vector3[length];
        var colors = new Color[length];
        var uv = new Vector2[length];
        var indices = new int[length];
        int index = 0;
        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int j = index * 3;
            Vector3 mid = (a + b + c) / 3f;
            Vector3 axis = new Vector3(R() - .5f, R() - .5f, R() - .5f).normalized;
            shards[index++] = new Shard
            {
                pivot = mid,
                axis = axis,
                direction = (mid + axis * .12f).normalized,
                speed = 1.04f + R() * .72f,
                spin = (R() - .5f) * 820f,
                lift = R() * .17f
            };
            points[j] = a; points[j + 1] = b; points[j + 2] = c;
            uv[j] = Vector2.zero; uv[j + 1] = Vector2.right; uv[j + 2] = Vector2.up;
            Color color = Color.Lerp(Color.white, new Color(.32f, .56f, .85f, 1), R() * .68f);
            for (int k = j; k < j + 3; k++) { indices[k] = k; colors[k] = color; }
        }
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < n; x++)
            {
                int right = (x + 1) % n;
                Triangle(grid[y, x], grid[y, right], grid[y + 1, x]);
                if (y < rows - 1) Triangle(grid[y, right], grid[y + 1, right], grid[y + 1, x]);
            }
        pieces = new GameObject("Canopy glass");
        pieces.SetActive(false);
        pieces.layer = effectLayer;
        pieces.transform.position = centre;
        glass = new Mesh { name = "Fractured dome" };
        glass.MarkDynamic();
        glass.vertices = points;
        glass.triangles = indices;
        glass.uv = uv;
        glass.colors = colors;
        glass.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 7f);
        pieces.AddComponent<MeshFilter>().sharedMesh = glass;
        var renderer = pieces.AddComponent<MeshRenderer>();
        glassMat = new Material(fragments);
        glassMat.SetFloat("_Glass", 1f);
        renderer.sharedMaterial = glassMat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private void MoveGlass(float t, float duration)
    {
        float advance = 1f - (1f - t) * (1f - t);
        float size = .32f * Mathf.SmoothStep(0f, 1f, t / .13f) * (1f - .72f * t * t);
        for (int i = 0; i < shards.Length; i++)
        {
            Shard s = shards[i];
            Vector3 pos = s.direction * (advance * s.speed * radius);
            pos.y += s.lift * radius * t - 4.905f * duration * duration * t * t;
            Quaternion spin = Quaternion.AngleAxis(s.spin * t, s.axis);
            for (int j = 3 * i; j < 3 * i + 3; j++)
                output[j] = pos + spin * ((points[j] - s.pivot) * (radius * size));
        }
        glass.vertices = output;
        Color color = Color.Lerp(new Color(.63f, 1f, .2f), new Color(1f, .12f, .18f), rage);
        color.a = 1f - Mathf.SmoothStep(0f, 1f, (t - .42f) / .58f);
        glassMat.SetColor("_Tint", color);
    }

    private void OnDisable() => Finish(false);
}
