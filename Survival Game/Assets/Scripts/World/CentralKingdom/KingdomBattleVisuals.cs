using UnityEngine;
using UnityEngine.Rendering;
using System.Collections;

public class KingdomBattleVisuals : MonoBehaviour
{
    [Header("Original Dragon")]
    public Animator nightmareDragon;

    [Header("Nightmare Colour Prefabs")]
    public GameObject desertRed;
    public GameObject swampGreen;
    public GameObject plainsBlue;
    public GameObject iceAlbino;

    [Header("Final Dragon")]
    public Animator soulEater;
    public float finalDragonScale = 1.3f;

    [Header("Original Boss Effects")]
    public CircularForceField swampFieldPrefab;
    public Material swampBossMaterial;
    public Material iceForceField;
    public Shader iceStormShader;

    [Header("Transformation")]
    public float transformationDuration = 1.1f;

    [Header("Opening Atmosphere")]
    public Color openingSky =
        new Color(.105f, .025f, .045f);

    public Color openingFog =
        new Color(.12f, .055f, .065f);

    public float openingFogDensity = .0035f;

    [Header("Final Atmosphere")]
    public Color finalSky =
        new Color(.055f, .008f, .095f);

    public Color finalFog =
        new Color(.105f, .025f, .15f);

    private DayNightManager clock;
    private bool clockWasEnabled;

    private Light sun;
    private float originalSun;
    private Color originalSunColor;

    private Camera mainCamera;
    private CameraClearFlags originalFlags;
    private Color originalBackground;

    private bool originalFogEnabled;
    private Color originalFog;
    private float originalDensity;
    private FogMode originalFogMode;

    private Color originalAmbient;
    private AmbientMode originalAmbientMode;

    private bool started;

    private Vector3 centre;
    private float radius;
    private Transform player;

    private DesertSandstorm desert;

    private CircularForceField swamp;
    private WillowAtmosphere willow;

    private PlainsWeather plains;

    private IceWalkInArena ice;

    private Coroutine skyRoutine;
    private Coroutine transformationRoutine;

    private Vector3 nightmareScale;
    private Vector3 soulScale;

    private NightmareCombat combat;

    public Color CurrentColour { get; private set; }

    [Header("Stage One Dark Force Field")]
    public Shader darkFieldShader;

    public Color darkFieldColour =
        new Color(.025f, .012f, .025f);

    public Color darkEnergyColour =
        new Color(.32f, .035f, .045f);

    public Color darkSkyColour =
        new Color(.29f, .16f, .19f);

    [Range(.01f, 1f)]
    public float darkFieldSpeed = .12f;

    private GameObject darkField;
    private Material darkFieldMaterial;

    private float originalFarClip;
    private bool changedFarClip;

    [Header("Final Victory Transition")]

    [Min(1f)]
    public float victoryDuration = 5f;

    [Min(0f)]
    public float maximumStormSpin = 7f;

    [Min(0f)]
    public float maximumBarrierSpin = 95f;

    [Range(0f, .8f)]
    public float fadeStart = .3f;

    [Header("Opening Force Field Dimensions")]
    public float openingHeightMultiplier = 1.6f;
    public float openingRadiusPadding = 15f;

    public void BeginBattle(
        Vector3 arenaCentre,
        float arenaRadius,
        Transform target)
    {
        if (started)
            return;

        started = true;

        centre = arenaCentre;
        radius = arenaRadius;
        player = target;

        combat = GetComponent<NightmareCombat>();

        if (!nightmareDragon && combat)
            nightmareDragon = combat.model;

        if (nightmareDragon)
            nightmareScale = nightmareDragon.transform.localScale;

        if (soulEater)
        {
            soulScale = soulEater.transform.localScale;
            soulEater.gameObject.SetActive(false);
        }

        SaveEnvironment();
        CreateDarkField();

        CurrentColour = new Color(.85f, .055f, .08f);

        skyRoutine = StartCoroutine(
            DarkenSky(
                openingSky,
                openingFog,
                .78f,
                2.8f
            )
        );
    }

    private void SaveEnvironment()
    {
        clock = FindFirstObjectByType<DayNightManager>();

        if (clock)
        {
            clockWasEnabled = clock.enabled;
            clock.enabled = false;
        }

        sun = RenderSettings.sun;

        if (!sun)
        {
            foreach (Light light in
                FindObjectsByType<Light>(
                    FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional &&
                    light.enabled)
                {
                    sun = light;
                    break;
                }
            }
        }

        if (sun)
        {
            originalSun = sun.intensity;
            originalSunColor = sun.color;
        }

        mainCamera = Camera.main;

        if (mainCamera)
        {
            originalFlags = mainCamera.clearFlags;
            originalBackground = mainCamera.backgroundColor;
        }

        originalFogEnabled = RenderSettings.fog;
        originalFog = RenderSettings.fogColor;
        originalDensity = RenderSettings.fogDensity;
        originalFogMode = RenderSettings.fogMode;

        originalAmbient = RenderSettings.ambientLight;
        originalAmbientMode = RenderSettings.ambientMode;
    }

    private IEnumerator DarkenSky(
        Color sky,
        Color fog,
        float sunlight,
        float duration)
    {
        Color startSky = mainCamera
            ? mainCamera.backgroundColor
            : Color.gray;

        Color startFog = RenderSettings.fogColor;

        float startDensity = RenderSettings.fog
            ? RenderSettings.fogDensity
            : 0f;

        float startLight = sun ? sun.intensity : 1f;

        Color startAmbient = RenderSettings.ambientLight;

        if (mainCamera)
            mainCamera.clearFlags = CameraClearFlags.SolidColor;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.ambientMode = AmbientMode.Flat;

        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float t = Mathf.SmoothStep(
                0f, 1f, timer / duration
            );

            if (mainCamera)
            {
                mainCamera.backgroundColor =
                    Color.Lerp(startSky, sky, t);
            }

            RenderSettings.fogColor =
                Color.Lerp(startFog, fog, t);

            RenderSettings.fogDensity =
                Mathf.Lerp(
                    startDensity,
                    openingFogDensity,
                    t
                );

            RenderSettings.ambientLight =
                Color.Lerp(
                    startAmbient,
                    Color.Lerp(sky, Color.white, .32f),
                    t
                );

            if (sun)
            {
                sun.intensity = Mathf.Lerp(
                    startLight,
                    originalSun * sunlight,
                    t
                );
            }

            yield return null;
        }

        skyRoutine = null;
    }

    public void ChangeElement(CrownElement element)
    {
        RemoveDarkField();

        bool enteringFinalStage =
            element == CrownElement.Convergence;

        if (enteringFinalStage && swamp)
        {

            if (willow)
            {
                willow.Finish(false);
                Destroy(willow);
                willow = null;
            }
        }
        else
        {
            StopElementEffects();
        }

        if (skyRoutine != null)
        {
            StopCoroutine(skyRoutine);
            skyRoutine = null;
        }

        RestoreLighting();

        switch (element)
        {
            case CrownElement.Desert:

                CurrentColour =
                    new Color(1f, .43f, .08f);

                ApplyDragonMaterials(desertRed);

                desert = gameObject
                    .AddComponent<DesertSandstorm>();

                desert.Begin(centre, radius + 2f, player);

                break;

            case CrownElement.Swamp:

                CurrentColour =
                    new Color(.3f, .85f, .17f);

                ApplyDragonMaterials(swampGreen);

                if (!swampFieldPrefab || !swampBossMaterial)
                {
                    Debug.LogError(
                        "Assign Swamp Field Prefab and Swamp Boss Material."
                    );

                    break;
                }

                swamp = Instantiate(
                    swampFieldPrefab,
                    centre,
                    Quaternion.identity
                );

                swamp.name = "Final Boss Swamp Barrier";

                swamp.gameObject.SetActive(true);

                swamp.InitialiseBossField(
                    swampBossMaterial,
                    radius
                );

                willow = gameObject.AddComponent<WillowAtmosphere>();

                willow.Begin(swamp, null, null);

                break;

            case CrownElement.Plains:

                CurrentColour =
                    new Color(.15f, .55f, 1f);

                ApplyDragonMaterials(plainsBlue);

                Shader plainsShader =
                    Resources.Load<Shader>("PlainsStorm");

                if (plainsShader)
                    plains = new PlainsWeather(plainsShader);

                break;

            case CrownElement.Ice:

                CurrentColour =
                    new Color(.45f, .92f, 1f);

                ApplyDragonMaterials(iceAlbino);

                GameObject iceRoot =
                    new GameObject("Final Boss Ice Effects");

                iceRoot.transform.position = centre;

                ice = iceRoot.AddComponent<IceWalkInArena>();

                ice.enabled = false;

                ice.ShowFinalBossEffects(
                    centre,
                    radius,
                    iceForceField,
                    iceStormShader
                );

                break;

            case CrownElement.Convergence:

                CurrentColour =
                    new Color(.73f, .18f, 1f);

                skyRoutine = StartCoroutine(
                    DarkenSky(
                        finalSky,
                        finalFog,
                        .58f,
                        2.5f
                    )
                );

                break;
        }

        if (element != CrownElement.Convergence)
            PlayTransformation();
    }

    private void ApplyDragonMaterials(GameObject source)
    {
        if (!source || !nightmareDragon)
            return;

        SkinnedMeshRenderer[] originals =
            nightmareDragon.GetComponentsInChildren
            <SkinnedMeshRenderer>(true);

        SkinnedMeshRenderer[] replacements =
            source.GetComponentsInChildren
            <SkinnedMeshRenderer>(true);

        if (originals.Length != replacements.Length)
        {
            Debug.LogWarning(
                "Dragon renderer counts do not match."
            );

            return;
        }

        for (int i = 0; i < originals.Length; i++)
        {
            originals[i].sharedMaterials =
                replacements[i].sharedMaterials;
        }
    }

    private void PlayTransformation()
    {
        if (!nightmareDragon)
            return;

        if (transformationRoutine != null)
            StopCoroutine(transformationRoutine);

        transformationRoutine = StartCoroutine(
            GrowDragon(
                nightmareDragon.transform,
                nightmareScale,
                .65f
            )
        );
    }

    private IEnumerator GrowDragon(
        Transform model,
        Vector3 targetScale,
        float startingSize)
    {
        float timer = 0f;

        float duration =
            Mathf.Max(.1f, transformationDuration);

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);

            float x = t - 1f;

            float eased =
                1f + 2.70158f * x * x * x
                + 1.70158f * x * x;

            float scale = Mathf.LerpUnclamped(
                startingSize,
                1f,
                eased
            );

            model.localScale = targetScale * scale;

            yield return null;
        }

        model.localScale = targetScale;

        transformationRoutine = null;
    }

    public Animator TransformFinalDragon()
    {
        if (!soulEater || !combat)
        {
            Debug.LogWarning(
                "Assign the Soul Eater Animator."
            );

            return nightmareDragon;
        }

        if (transformationRoutine != null)
            StopCoroutine(transformationRoutine);

        if (nightmareDragon)
            nightmareDragon.gameObject.SetActive(false);

        soulEater.gameObject.SetActive(true);

        soulEater.applyRootMotion = false;
        soulEater.cullingMode =
            AnimatorCullingMode.AlwaysAnimate;

        combat.model = soulEater;

        combat.horn.state = "Flame Attack";
        combat.horn.damage = 45f;
        combat.horn.reach = 12f;
        combat.horn.arc = 75f;

        combat.runSpeed *= 1.25f;
        combat.turnSpeed *= 1.2f;
        combat.recovery *= .65f;

        var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();

        if (agent)
            agent.speed = combat.runSpeed;

        transformationRoutine = StartCoroutine(
            GrowDragon(
                soulEater.transform,
                soulScale * finalDragonScale,
                .08f
            )
        );

        return soulEater;
    }

    private void Update()
    {
        if (plains != null)
        {
            plains.Tick(
                centre,
                radius,
                90f,
                1.2f,
                1f,
                true,
                true
            );
        }
    }

    public void StopElementEffects()
    {
        if (desert)
        {
            desert.ResetStorm();
            Destroy(desert);
            desert = null;
        }

        if (willow)
        {
            willow.Finish(false);
            Destroy(willow);
            willow = null;
        }

        if (swamp)
        {
            swamp.Deactivate();

            Destroy(swamp.gameObject, 2f);

            swamp = null;
        }

        if (plains != null)
        {
            plains.Dispose();
            plains = null;
        }

        if (ice)
        {
            ice.StopStorm();
            Destroy(ice.gameObject);
            ice = null;
        }
    }

    private void RestoreLighting()
    {
        if (mainCamera)
        {
            mainCamera.clearFlags = originalFlags;
            mainCamera.backgroundColor = originalBackground;
        }

        RenderSettings.fog = originalFogEnabled;
        RenderSettings.fogColor = originalFog;
        RenderSettings.fogDensity = originalDensity;
        RenderSettings.fogMode = originalFogMode;

        RenderSettings.ambientMode = originalAmbientMode;

        if (originalAmbientMode == AmbientMode.Flat)
            RenderSettings.ambientLight = originalAmbient;

        if (sun)
        {
            sun.intensity = originalSun;
            sun.color = originalSunColor;
        }
    }

    public void FinishBattle()
    {
        if (!started)
            return;

        started = false;

        StopAllCoroutines();

        StopElementEffects();

        RestoreLighting();

        if (clock)
            clock.enabled = clockWasEnabled;
    }

    private void OnDisable()
    {
        FinishBattle();
    }

    private void CreateDarkField()
    {
        RemoveDarkField();

        Shader shader = darkFieldShader
            ? darkFieldShader
            : Resources.Load<Shader>("KingdomDarkField");

        if (!shader || !shader.isSupported)
        {
            Debug.LogError(
                "Missing Resources/KingdomDarkField.shader"
            );

            return;
        }

        darkField = GameObject.CreatePrimitive(
            PrimitiveType.Sphere
        );

        darkField.name = "Kingdom Dark Force Field";

        Collider col = darkField.GetComponent<Collider>();

        col.enabled = false;
        Destroy(col);

        darkField.transform.position = centre;

        float fieldRadius = radius + openingRadiusPadding;

        darkField.transform.localScale = new Vector3(
            fieldRadius * 2f,
            fieldRadius * 2f * openingHeightMultiplier,
            fieldRadius * 2f
        );

        darkFieldMaterial = new Material(shader);

        darkFieldMaterial.SetColor(
            "_DarkColor",
            darkFieldColour
        );

        darkFieldMaterial.SetColor(
            "_EnergyColor",
            darkEnergyColour
        );

        darkFieldMaterial.SetColor(
            "_SkyColor",
            darkSkyColour
        );

        darkFieldMaterial.SetFloat(
            "_Speed",
            darkFieldSpeed
        );

        MeshRenderer renderer =
            darkField.GetComponent<MeshRenderer>();

        renderer.sharedMaterial = darkFieldMaterial;

        renderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        renderer.receiveShadows = false;

        if (mainCamera)
        {
            originalFarClip = mainCamera.farClipPlane;

            mainCamera.farClipPlane = Mathf.Max(
                originalFarClip,
                fieldRadius * 2.5f * Mathf.Max(1f, openingHeightMultiplier)
            );

            changedFarClip = true;
        }
    }

    private void RemoveDarkField()
    {
        if (darkField)
        {
            darkField.SetActive(false);
            Destroy(darkField);

            darkField = null;
        }

        if (darkFieldMaterial)
        {
            Destroy(darkFieldMaterial);
            darkFieldMaterial = null;
        }

        if (changedFarClip && mainCamera)
        {
            mainCamera.farClipPlane = originalFarClip;
        }

        changedFarClip = false;
    }

    public IEnumerator VictoryFade(ElementStorm finalStorm)
    {
        if (skyRoutine != null)
        {
            StopCoroutine(skyRoutine);
            skyRoutine = null;
        }

        if (transformationRoutine != null)
        {
            StopCoroutine(transformationRoutine);
            transformationRoutine = null;
        }

        if (swamp)
            swamp.BeginVictoryTransition();

        float duration = Mathf.Max(1f, victoryDuration);

        float timer = 0f;
        float accumulatedSpin = 0f;

        Color startFog = RenderSettings.fogColor;

        float startDensity =
            RenderSettings.fogDensity;

        Color startAmbient =
            RenderSettings.ambientLight;

        float startLight =
            sun ? sun.intensity : 1f;

        Color startSunColour =
            sun ? sun.color : Color.white;

        Color startSky = mainCamera
            ? mainCamera.backgroundColor
            : Color.black;

        // Reveal the original skybox behind the storm.
        if (mainCamera &&
            originalFlags == CameraClearFlags.Skybox)
        {
            mainCamera.clearFlags = originalFlags;
        }

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float progress = Mathf.Clamp01(
                timer / duration
            );

            // Gradually accelerate the storm.
            float acceleration = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(progress / .7f)
            );

            float spinSpeed = Mathf.Lerp(
                0f,
                maximumStormSpin,
                acceleration
            );

            accumulatedSpin +=
                spinSpeed * Time.deltaTime;

            // Let the storm build before fading.
            float fade = Mathf.InverseLerp(
                fadeStart,
                1f,
                progress
            );

            fade = Mathf.SmoothStep(0f, 1f, fade);

            float visibility = 1f - fade;

            if (finalStorm)
            {
                finalStorm.SetVictoryTransition(
                    visibility,
                    accumulatedSpin
                );
            }

            if (swamp)
            {
                swamp.SetVictoryTransition(
                    visibility,
                    maximumBarrierSpin * acceleration
                );
            }

            // Gradually restore the world.
            float worldReturn = Mathf.SmoothStep(
                0f,
                1f,
                progress
            );

            RenderSettings.fogColor = Color.Lerp(
                startFog,
                originalFog,
                worldReturn
            );

            RenderSettings.fogDensity = Mathf.Lerp(
                startDensity,
                originalFogEnabled
                    ? originalDensity
                    : 0f,
                worldReturn
            );

            RenderSettings.ambientLight = Color.Lerp(
                startAmbient,
                originalAmbient,
                worldReturn
            );

            if (sun)
            {
                sun.intensity = Mathf.Lerp(
                    startLight,
                    originalSun,
                    worldReturn
                );

                sun.color = Color.Lerp(
                    startSunColour,
                    originalSunColor,
                    worldReturn
                );
            }

            if (mainCamera)
            {
                mainCamera.backgroundColor =
                    Color.Lerp(
                        startSky,
                        originalBackground,
                        worldReturn
                    );
            }

            yield return null;
        }

        if (finalStorm)
            finalStorm.StopStorm();

        if (swamp)
        {
            Destroy(swamp.gameObject);
            swamp = null;
        }

        FinishBattle();
    }

    public void RemoveSwampForFinalStage()
    {
        if (willow)
        {
            willow.Finish(false);
            Destroy(willow);
            willow = null;
        }

        if (swamp)
        {
            swamp.gameObject.SetActive(false);
            Destroy(swamp.gameObject);
            swamp = null;
        }
    }

}