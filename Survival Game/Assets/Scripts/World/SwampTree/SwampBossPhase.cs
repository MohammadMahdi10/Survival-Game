using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SwampCombatZone))]
public sealed class SwampBossPhase : MonoBehaviour
{
    [SerializeField] private CircularForceField bossField;
    [SerializeField, Range(0.01f, 1f)] private float threshold = 0.5f;
    [SerializeField, Min(1.01f)] private float speedMultiplier = 2f;
    [SerializeField, Min(0.01f)] private float transitionSeconds = 0.6f;
    [SerializeField] private Color crimsonMist = new Color(0.23f, 0.008f, 0.042f);
    [SerializeField] private Color crimsonSap = new Color(1f, 0.025f, 0.09f);

    [Header("Canopy FX")]
    [SerializeField] private Shader veilShader;
    [SerializeField] private Shader fragmentShader;
    [SerializeField, Min(0.1f)] private float collapseSeconds = 0.85f;
    [SerializeField, Min(0f)] private float holdSeconds = 0.75f;
    [SerializeField, Min(0.1f)] private float expansionSeconds = 2.4f;
    private bool running;
    private bool testing;

    private void Start()
    {
        Debug.Log("[Canopy FX] Ready on " + (transform.parent ? transform.parent.name : name), this);
    }

    [ContextMenu("Test canopy FX in Play Mode")]
    private void TestCanopy()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !bossField)
        {
            Debug.LogWarning("[Canopy FX] Enter Play Mode and assign Boss Field on the active arena.", this);
            return;
        }
        if (testing) return;
        if (running)
        {
            if (atmosphere) atmosphere.PreviewBurst();
            return;
        }
        StartCoroutine(Preview());
    }

    private IEnumerator Preview()
    {
        testing = true;
        Prepare().Begin(bossField, veilShader, fragmentShader, true);
        yield return new WaitForSecondsRealtime(1.5f);
        atmosphere.SetPhase(1f);
        yield return new WaitForSecondsRealtime(1.5f);
        yield return PlayVictory();
        atmosphere.Finish(false);
        testing = false;
    }

    private WillowAtmosphere Prepare()
    {
        if (!atmosphere) atmosphere = GetComponent<WillowAtmosphere>();
        if (!atmosphere) atmosphere = gameObject.AddComponent<WillowAtmosphere>();
        atmosphere.enabled = true;
        return atmosphere;
    }

    private bool enraged;
    private WillowAtmosphere atmosphere;

    public void BeginArena(CircularForceField field)
    {
        if (!isActiveAndEnabled) return;
        if (testing) EndArena(false);
        running = true;
        bossField = field;
        enraged = false;
        Prepare().Begin(field, veilShader, fragmentShader);
    }

    public IEnumerator PlayVictory()
    {
        if (atmosphere)
            yield return atmosphere.Shatter(collapseSeconds, expansionSeconds, holdSeconds);
    }

    public void EndArena(bool victory)
    {
        running = false;
        testing = false;
        StopAllCoroutines();
        if (atmosphere) atmosphere.Finish(victory);
    }

    private void OnDisable() => EndArena(false);

    public void CheckHealth(float current, float maximum)
    {
        if (enraged || !isActiveAndEnabled || maximum <= 0f ||
            current <= 0f || current > maximum * threshold) return;

        if (!bossField)
        {
            Debug.LogError("Assign the canopy ForceField to Boss Field.", this);
            return;
        }

        foreach (Renderer surface in bossField.GetComponentsInChildren<Renderer>(true))
        {
            Material mat = surface.sharedMaterial;
            if (!mat || mat.shader.name != "PlanetFall/Swamp Dread") continue;
            enraged = true;
            StartCoroutine(TurnCrimson(surface, mat));
            return;
        }

        Debug.LogWarning("Boss Field needs a generated sphere using PlanetFall/Swamp Dread.", this);
    }

    private IEnumerator TurnCrimson(Renderer surface, Material mat)
    {
        var properties = new MaterialPropertyBlock();
        Color mist = mat.GetColor("_Mist");
        Color sap = mat.GetColor("_Sap");
        float speed = Mathf.Max(0.1f, mat.GetFloat("_Speed"));
        float duration = Mathf.Max(0.01f, transitionSeconds);
        float elapsed = 0f;
        while (surface)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float fadeOut = Mathf.SmoothStep(0f, 1f, t * 2f);
            float fadeIn = Mathf.SmoothStep(0f, 1f, t * 2f - 1f);
            if (atmosphere) atmosphere.SetPhase(Mathf.SmoothStep(0f, 1f, t));
            surface.GetPropertyBlock(properties);
            properties.SetColor("_Mist", Color.Lerp(mist, crimsonMist, Mathf.SmoothStep(0f, 1f, t)));
            properties.SetColor("_Sap", sap * (1f - fadeOut) + crimsonSap * fadeIn);
            if (t >= 0.5f) properties.SetFloat("_Speed", speed * speedMultiplier);
            surface.SetPropertyBlock(properties);
            if (t >= 1f) yield break;
            yield return null;
            elapsed += Time.deltaTime;
        }
    }
}
