using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class DesertSandstorm : MonoBehaviour
{
    [SerializeField] private Shader stormShader;
    [SerializeField, Min(.1f)] private float riseSeconds = 2.5f;
    [SerializeField, Min(.1f)] private float clearSeconds = 3f;
    [SerializeField, Range(0.1f, 3f)] private float windSpeed = 1f;
    [SerializeField, Range(0, 240)] private int rocks = 108;
    private Transform player;
    private CharacterController controller;
    private GameObject root, walls;
    private Mesh funnel, debris;
    private Material dust, stone;
    private Vector3 centre, safe;
    private float radius, wind, strength, rage;
    private bool closing, angry, resume;
    private DayNightManager clock;
    private Vector3[] vertices;
    private int count;
    private Camera view;
    private float oldFar, stormFar;
    private const int Segments = 96;
    public bool IsSealed => root && !closing;

    [Header("Sand and wind")]
    [SerializeField, Range(.3f, 1.5f)] private float wallDensity = 1f;
    [SerializeField, Range(0f, 2f)] private float streetDust = 1f;
    [SerializeField, Range(0f, 2f)] private float blowingSandSpeed = 1f;
    private Material front, street;
    private Mesh driftMesh;
    private Vector3[] driftVerts;
    private Color32[] driftColors;
    private const int FarCount = 160, PlumeCount = 208, ParticleCount = 720;
    private float travel;

    private void BuildWind()
    {
        front = new Material(dust);
        front.SetFloat("_Layer", 1f);
        front.renderQueue = 2940;
        RenderMesh("Inner rotating sand", funnel, front).localScale = Vector3.one * radius;
        street = new Material(dust);
        street.SetFloat("_Layer", 2f);
        street.renderQueue = 2980;
        travel = 0;
        driftVerts = new Vector3[ParticleCount * 4];
        driftColors = new Color32[driftVerts.Length];
        var uv = new Vector2[driftVerts.Length];
        var triangles = new int[ParticleCount * 6];
        for (int i = 0; i < ParticleCount; i++)
        {
            int j = i * 4, k = i * 6;
            uv[j] = new Vector2(-1, -1);
            uv[j + 1] = new Vector2(-1, 1);
            uv[j + 2] = new Vector2(1, 1);
            uv[j + 3] = new Vector2(1, -1);
            triangles[k] = j;
            triangles[k + 1] = j + 1;
            triangles[k + 2] = j + 2;
            triangles[k + 3] = j;
            triangles[k + 4] = j + 2;
            triangles[k + 5] = j + 3;
        }
        driftMesh = new Mesh { name = "Windblown grit" };
        driftMesh.MarkDynamic();
        driftMesh.vertices = driftVerts;
        driftMesh.uv = uv;
        driftMesh.colors32 = driftColors;
        driftMesh.triangles = triangles;
        driftMesh.bounds = new Bounds(Vector3.zero, Vector3.one * (radius + 30f) * 2.5f);
        RenderMesh("Street gusts", driftMesh, street);
    }

    private void AnimateWind(float dt)
    {
        float amount = Mathf.SmoothStep(0, 1, strength);
        dust.SetFloat("_Density", wallDensity);
        front.SetFloat("_Density", wallDensity);
        front.SetFloat("_Wind", wind);
        front.SetFloat("_Rage", rage);
        front.SetFloat("_Storm", amount);
        street.SetFloat("_Storm", amount);
        street.SetFloat("_Inside", streetDust);
        street.SetFloat("_Rage", rage);
        street.SetFloat("_Wind", wind * blowingSandSpeed);
        if (!view) view = Camera.main;
        if (!view || streetDust <= 0f) return;
        float gust = .86f + .22f * Mathf.Sin(wind * 1.9f) + .15f * Mathf.Sin(wind * 3.7f);
        travel += dt * windSpeed * blowingSandSpeed * (1 + .55f * rage) * gust;
        Vector3 eye = view.transform.position - centre;
        Vector3 axis = new Vector3(.94f, 0f, -.341f).normalized;
        Vector3 cross = new Vector3(-axis.z, 0, axis.x);
        Vector3 right = view.transform.right, up = view.transform.up;
        float along = Vector3.Dot(eye, axis), across = Vector3.Dot(eye, cross);
        for (int i = 0; i < ParticleCount; i++)
        {
            bool far = i < FarCount, grain = i >= PlumeCount;
            float seed = Mathf.Repeat((i + 1) * .618034f, 1f);
            float s = Mathf.Repeat((i + 4) * .414214f, 1f);
            float width = far ? radius : (grain ? 10f : 22f);
            float speed = grain ? 10f + 8f * s : 5f + 6f * s;
            float x = Mathf.Repeat(seed * 2 * width + speed * travel - (far ? 0 : along), 2 * width) - width;
            float z = Mathf.Repeat(Mathf.Repeat(i * .7548777f, 1f) * 2 * width - (far ? 0 : across), 2 * width) - width;
            float bob = Mathf.Sin(travel * 2.4f + 10 * i);
            float y = grain ? .12f + 3.6f * seed * seed + .13f * bob : .1f + 1.45f * seed * seed + .09f * bob;
            Vector3 mid = axis * (x + (far ? 0 : along)) + cross * (z + (far ? 0 : across) + .32f * bob) + Vector3.up * y;
            float fade = Mathf.Clamp01(5f * (1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) / width));
            fade *= Mathf.Clamp01((radius - Mathf.Sqrt(mid.x * mid.x + mid.z * mid.z)) / 3f);
            Vector3 delta = mid - eye;
            float distance = delta.magnitude;
            fade *= Mathf.Clamp01((distance - (grain ? .45f : 2f)) / (grain ? 1f : 4f));
            float halfLength = grain ? .055f + .16f * s : (far ? 6f : 3f) * (1f + s);
            float halfHeight = grain ? .009f + .019f * seed : (far ? 1.1f : .48f) * (.7f + seed);
            Vector3 line = axis + Vector3.up * (.04f * bob);
            Vector3 horizontal = Vector3.ProjectOnPlane(line, view.transform.forward);
            if (horizontal.sqrMagnitude < .01f) horizontal = right * .12f;
            Vector3 u = horizontal * halfLength;
            Vector3 v = up * halfHeight;
            float alpha = fade * (grain ? .56f : far ? .24f : .17f) * (.8f + .2f * gust);
            Color32 color = new Color(1f, seed, grain ? 1f : 0f, alpha);
            int j = i * 4;
            driftVerts[j] = mid - u - v;
            driftVerts[j + 1] = mid - u + v;
            driftVerts[j + 2] = mid + u + v;
            driftVerts[j + 3] = mid + u - v;
            driftColors[j] = driftColors[j + 1] = driftColors[j + 2] = driftColors[j + 3] = color;
        }
        driftMesh.vertices = driftVerts;
        driftMesh.colors32 = driftColors;
    }

    public void Begin(Vector3 origin, float flatRadius, Transform target)
    {
        if (root) return;
        centre = origin;
        radius = Mathf.Max(5f, flatRadius - 2f);
        player = target;
        controller = player.GetComponent<CharacterController>();
        safe = player.position;
        strength = rage = wind = 0f;
        closing = angry = false;
        Shader shader = stormShader ? stormShader : Resources.Load<Shader>("DesertTempest");
        if (!shader || !shader.isSupported)
        {
            Debug.LogError("[Desert] Missing or unsupported Resources/DesertTempest.shader.", this);
            return;
        }
        root = new GameObject("Desert storm");
        root.transform.position = centre;
        view = Camera.main;
        if (view)
        {
            oldFar = view.farClipPlane;
            stormFar = Mathf.Max(oldFar, radius * 3.2f);
            view.farClipPlane = stormFar;
        }
        clock = FindFirstObjectByType<DayNightManager>();
        resume = clock && clock.enabled;
        if (resume) clock.enabled = false;
        BuildWall();
        dust = new Material(shader);
        funnel = BuildFunnel();
        RenderMesh("Spinning sand", funnel, dust).localScale = Vector3.one * (radius * 1.115f);
        BuildWind();
        BuildRocks();
    }

    private Transform RenderMesh(string label, Mesh mesh, Material mat)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(root.transform, false);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var display = obj.AddComponent<MeshRenderer>();
        display.sharedMaterial = mat;
        display.shadowCastingMode = ShadowCastingMode.Off;
        display.receiveShadows = false;
        return obj.transform;
    }

    private void BuildWall()
    {
        walls = new GameObject("Storm boundary");
        walls.transform.SetParent(root.transform, false);
        float width = 2 * (radius + 1) * Mathf.Tan(Mathf.PI / Segments) + .15f;
        for (int i = 0; i < Segments; i++)
        {
            var piece = new GameObject("Wall");
            piece.transform.SetParent(walls.transform, false);
            Quaternion rotation = Quaternion.Euler(0f, i * 360f / Segments, 0f);
            piece.transform.localRotation = rotation;
            piece.transform.localPosition = rotation * Vector3.forward * (radius + .5f) + Vector3.up * 13f;
            piece.AddComponent<BoxCollider>().size = new Vector3(width, 34f, 1f);
        }
    }

    private Mesh BuildFunnel()
    {
        const int rows = 18;
        var v = new Vector3[Segments * (rows + 1) + 1];
        var tris = new int[Segments * (rows * 6 + 3)];
        int k = 0;
        for (int y = 0; y <= rows; y++)
        {
            float h = Mathf.Lerp(-.17f, 1f, y / (float)rows);
            float r = 1.025f + .46f * Mathf.Pow(Mathf.Max(0, h), 2);
            for (int x = 0; x < Segments; x++)
            {
                float a = 2 * Mathf.PI * x / Segments;
                int j = y * Segments + x, n = y * Segments + (x + 1) % Segments;
                v[j] = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                tris[k++] = j; tris[k++] = n;
                tris[k++] = y == rows ? v.Length - 1 : j + Segments;
                if (y == rows) continue;
                tris[k++] = j + Segments; tris[k++] = n; tris[k++] = n + Segments;
            }
        }
        v[v.Length - 1] = Vector3.up;
        return new Mesh { name = "Desert funnel", vertices = v, triangles = tris };
    }

    private static readonly Vector3[] Corners = { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
    private static readonly int[] Faces = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };

    private void BuildRocks()
    {
        count = rocks;
        if (count < 1) return;
        stone = new Material(dust);
        stone.SetFloat("_Stone", 1f);
        stone.renderQueue = 2960;
        vertices = new Vector3[count * 6];
        int[] indices = new int[count * Faces.Length];
        for (int i = 0; i < indices.Length; i++) indices[i] = 6 * (i / Faces.Length) + Faces[i % Faces.Length];
        debris = new Mesh { name = "Windborne stones", vertices = vertices, triangles = indices };
        debris.MarkDynamic();
        debris.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 4f);
        RenderMesh("Orbiting debris", debris, stone);
    }

    private void MoveRocks()
    {
        for (int i = 0; i < count; i++)
        {
            float seed = Mathf.Repeat(i * .618034f, 1f);
            float a = i * 2.4f - wind * (.36f + seed * .33f);
            float height = .035f + .43f * seed * seed + .025f * Mathf.Sin(a * 3 + i);
            float orbit = .938f + .44f * height * height + .035f * Mathf.Cos(a * 2 + i);
            Vector3 mid = new Vector3(Mathf.Cos(a) * orbit, height * strength, Mathf.Sin(a) * orbit) * radius;
            Quaternion spin = Quaternion.Euler(i * 41 + wind * 96, i * 23, wind * 131);
            float size = (.13f + .48f * Mathf.Repeat(i * .379f, 1f)) * strength;
            for (int j = 0; j < 6; j++)
                vertices[i * 6 + j] = mid + spin * Vector3.Scale(Corners[j], new Vector3(1, .65f, 1.3f)) * size;
        }
        debris.vertices = vertices;
    }

    public void Enrage() => angry = true;

    public void Disperse()
    {
        if (!root) return;
        closing = true;
        walls.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!root) return;
        if (!closing && player)
        {
            Vector3 offset = player.position - centre;
            offset.y = 0;
            if (offset.magnitude < radius - .25f) safe = player.position;
            if (offset.magnitude > radius)
            {
                bool restore = controller && controller.enabled;
                if (restore) controller.enabled = false;
                player.position = safe;
                if (restore) controller.enabled = true;
            }
        }
        float dt = Time.deltaTime;
        strength = Mathf.MoveTowards(strength, closing ? 0f : 1f, dt / Mathf.Max(.1f, closing ? clearSeconds : riseSeconds));
        rage = Mathf.MoveTowards(rage, angry ? 1f : 0f, dt * .75f);
        wind += dt * windSpeed * (1f + .78f * rage);
        dust.SetFloat("_Storm", Mathf.SmoothStep(0, 1, strength));
        dust.SetFloat("_Wind", wind);
        dust.SetFloat("_Rage", rage);
        AnimateWind(dt);
        if (debris) MoveRocks();
        if (closing && strength <= 0) ResetStorm();
    }

    public void ResetStorm()
    {
        if (root) { root.SetActive(false); Destroy(root); }
        if (resume && clock) clock.enabled = true;
        resume = false;
        if (view && Mathf.Approximately(view.farClipPlane, stormFar)) view.farClipPlane = oldFar;
        view = null;
        if (front) Destroy(front);
        if (street) Destroy(street);
        if (driftMesh) Destroy(driftMesh);
        if (dust) Destroy(dust);
        if (stone) Destroy(stone);
        if (debris) Destroy(debris);
        if (funnel) Destroy(funnel);
        root = null;
    }

    private void OnDisable() => ResetStorm();
}
