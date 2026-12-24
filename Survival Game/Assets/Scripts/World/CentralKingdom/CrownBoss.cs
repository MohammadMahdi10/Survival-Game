using UnityEngine;
using UnityEngine.AI;
using System.Collections;

[RequireComponent(typeof(EnemyHealth))]
public sealed class CrownBoss : MonoBehaviour
{
    [Header("Stage two in descending health order")]
    public CrownElement first = CrownElement.Desert, second = CrownElement.Swamp,
        third = CrownElement.Plains, fourth = CrownElement.Ice;
    [Min(0)] public float hazardDamage = 15;
    public float warningSeconds = 1.65f, attackInterval = 4.5f;
    public static CrownBoss ActiveFight { get; private set; }
    public Vector2 ArenaXZ => new Vector2(centre.x, centre.z);
    public float ArenaRange => radius + 16f;
    private KingdomGate gate;
    private Transform target;
    private PlayerStats stats;
    private Vector3 centre;
    private float radius, next, impact;
    private ElementStorm storm;
    private int stage = 1, quarter = -1, rotation;
    private bool finished;
    private CrownElement[] order;
    private readonly Vector3[] spots = new Vector3[12];
    private readonly float[] sizes = new float[12];
    private int count;
    private CrownElement attack;
    [Header("Dragon presentation")]
    public bool alignFeet = true;
    public float footClearance = 0f;
    public LayerMask groundLayers = Physics.DefaultRaycastLayers;
    [Min(1)] public float sealRadius = 3.5f;
    private EnemyHealth health;
    private NavMeshAgent agent;
    private Transform visual;
    private CapsuleCollider body;
    private Vector3 originalCentre;
    private float originalHeight, bottom, floorDelta;
    private bool measured, warned;
    private Material omen;
    private Mesh crest;
    private GameObject effect;
    private readonly RaycastHit[] hits = new RaycastHit[24];
    private static readonly string[] titles ={
        "Nightmare Dragon  |  FINAL BOSS  I",
        "Nightmare Dragon  |  FINAL BOSS  II",
        "Nightmare Dragon  |  FINAL BOSS  III"
    };

    [Header("Boss Resurrection")]
    public float regenerationDuration = 3f;
    public float deathPause = 0.8f;
    public float burstRadius = 18f;

    private bool isRegenerating;
    private float regenerationHealth;
    private float burstProgress;
    private float chargeProgress;

    private KingdomBattleVisuals battleVisuals;

    private bool changingElement;
    private float protectedHealth;

    public int CurrentStage => stage;

    public CrownElement CurrentElement
    {
        get
        {
            if (stage == 3)
                return CrownElement.Convergence;

            if (stage == 2 && quarter >= 0)
                return order[quarter];

            return CrownElement.Desert;
        }
    }

    [Header("Progressive Difficulty")]

    public float stageTwoHealthMultiplier = 1.15f;
    public float stageThreeHealthMultiplier = 1.35f;

    public float stageTwoDamageMultiplier = 1.10f;
    public float stageThreeDamageMultiplier = 1.35f;

    private float startingMaxHealth;

    private float originalBiteDamage;
    private float originalClawDamage;
    private float originalHornDamage;

    private NightmareCombat dragonCombat;
    private FinalDragonFlight flight;

    public bool IsRegenerating => isRegenerating;
    private void PrepareDragon()
    {
        health = GetComponent<EnemyHealth>();
        agent = GetComponent<NavMeshAgent>();
        var combat = GetComponent<NightmareCombat>();
        if (combat && combat.model && combat.model.transform.parent == transform)
        {
            visual = combat.model.transform;
            originalHeight = visual.localPosition.y;
            body = GetComponent<CapsuleCollider>();
            if (body) originalCentre = body.center;
        }
        CreateSeal();
    }

    private float FloorHeight()
    {
        float reference = transform.position.y - (agent ? agent.baseOffset : 0f);
        Vector3 from = transform.position;
        from.y = reference + 1f;
        int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, 7f, groundLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = reference;
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (h.normal.y < .55f || h.transform.IsChildOf(transform) ||
                h.collider.GetComponentInParent<PlayerStats>() || h.collider.attachedRigidbody) continue;
            float distance = Mathf.Abs(h.point.y - reference);
            if (distance < best) { best = distance; y = h.point.y; }
        }
        return y;
    }

    private void MeasurePose()
    {
        measured = true;
        float low = float.PositiveInfinity;
        var baked = new Mesh();
        var vertices = new System.Collections.Generic.List<Vector3>();
        try
        {
            foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh) continue;
                skin.BakeMesh(baked, false);
                baked.GetVertices(vertices);
                var matrix = skin.transform.localToWorldMatrix;
                foreach (var v in vertices) low = Mathf.Min(low, matrix.MultiplyPoint3x4(v).y);
            }
        }
        finally { Destroy(baked); }
        if (float.IsInfinity(low) || float.IsNaN(low))
        {
            alignFeet = false;
            return;
        }
        bottom = low - transform.position.y;
    }

    private void LateUpdate()
    {
        if (!gate || finished || !target) return;
        if (BossHealthBarUI.Instance != null) BossHealthBarUI.Instance.Show(health, titles[stage - 1]);
        else if (!warned)
        {
            warned = true;
        }
        float ground = FloorHeight();
        float delta = ground - transform.position.y;
        floorDelta = measured ? Mathf.MoveTowards(floorDelta, delta, Time.deltaTime * 5) : delta;
        if (visual && alignFeet && !measured) MeasurePose();
        if (visual && alignFeet)
        {
            float shift = transform.InverseTransformVector(Vector3.up * (floorDelta + footClearance - bottom)).y;
            var p = visual.localPosition;
            float flightOffset = flight
                ? transform.InverseTransformVector(
                    Vector3.up * flight.HeightOffset
                ).y
                : 0f;

            p.y = originalHeight + shift + flightOffset;
            visual.localPosition = p;
            if (body)
            {
                body.center = originalCentre +
                    Vector3.up * (shift + flightOffset);
            }
        }
        if (effect)
        {
            var pos = transform.position;
            pos.y = ground + .065f;
            effect.transform.position = pos;
            float extent = burstProgress > 0f
            ? Mathf.Max(burstRadius, sealRadius)
            : sealRadius;

            effect.transform.localScale = Vector3.one * extent;

            omen.SetFloat("_Ring", sealRadius / extent);
            omen.SetFloat("_Wave", burstProgress);
            omen.SetFloat("_Charge", chargeProgress);

        }
    }

    private void CreateSeal()
    {
        var shader = Resources.Load<Shader>("DragonOmen");
        if (!shader || !shader.isSupported)
        {
            return;
        }
        omen = new Material(shader);
        effect = new GameObject("Dragon ground ring");
        crest = new Mesh { name = "Ground ring" };
        crest.vertices = new[]{ new Vector3(-1,0,-1),new Vector3(1,0,-1),
            new Vector3(-1,0,1),new Vector3(1,0,1) };
        crest.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
        crest.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        effect.AddComponent<MeshFilter>().sharedMesh = crest;
        var renderer = effect.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = omen;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private void ClearPresentation()
    {
        if (ActiveFight == this) ActiveFight = null;
        if (health) BossHealthBarUI.Hide(health);
        if (effect) Destroy(effect);
        if (crest) Destroy(crest);
        if (omen) Destroy(omen);
        if (battleVisuals)
            battleVisuals.FinishBattle();
    }
    public void Begin(KingdomGate owner, Transform player, Vector3 origin, float size)
    {
        flight = GetComponent<FinalDragonFlight>();
        gate = owner; target = player; centre = origin; radius = size;
        ActiveFight = this;
        PrepareDragon();

        dragonCombat = GetComponent<NightmareCombat>();

        startingMaxHealth = health.maxHealth;

        if (dragonCombat)
        {
            originalBiteDamage = dragonCombat.bite.damage;
            originalClawDamage = dragonCombat.claw.damage;
            originalHornDamage = dragonCombat.horn.damage;
        }

        battleVisuals = GetComponent<KingdomBattleVisuals>();

        if (battleVisuals)
        {
            battleVisuals.BeginBattle(
                centre,
                radius,
                target
            );
        }

        stats = player.GetComponentInParent<PlayerStats>();
        if (!stats) stats = player.GetComponentInChildren<PlayerStats>();
        order = new[] { first, second, third, fourth };
        int mask = 0;
        foreach (var e in order) mask |= 1 << (int)e;
        if (mask != 15) order = new[] { CrownElement.Desert, CrownElement.Swamp, CrownElement.Plains, CrownElement.Ice };
        var ai = GetComponent<MiniBossAI>();
        if (ai)
        {
            ai.playerTarget = player;
            ai.detectionRange = ai.healthBarRange = radius * 2 + 15;
            ai.enabled = true;
        }
    }
    public bool AfterDamage(
        ref float hp,
        float max,
        System.Action<float> updateHealth,
        System.Action completeDeath)
    {

        if (finished)
        {
            hp = 0f;
            return true;
        }

        if (!gate || max <= 0)
            return false;

        if (changingElement)
        {
            hp = protectedHealth;
            return true;
        }

        if (isRegenerating)
        {
            hp = regenerationHealth;
            return true;
        }

        if (stage == 2 && quarter < 3)
        {
            float boundary =
                max * (3 - quarter) * .25f;

            if (hp <= boundary)
            {
                hp = boundary;

                protectedHealth = hp;

                updateHealth(hp);

                StartCoroutine(
                    ElementTransition(quarter + 1)
                );

                return true;
            }

            return false;
        }

        if (hp > 0)
            return false;

        if (stage == 3)
        {
            finished = true;

            hp = 0f;
            updateHealth(0f);

            StartCoroutine(
                FinalVictory(completeDeath)
            );

            return true;
        }

        hp = 0f;
        regenerationHealth = 0f;
        isRegenerating = true;

        count = 0;

        if (storm)
            storm.StopStorm();

        updateHealth(0f);

        StartCoroutine(Resurrect(max, updateHealth));

        return true;
    }

    private IEnumerator Resurrect(
    float maxHealth,
    System.Action<float> updateHealth)
    {
        bool keepingSwamp =
            stage == 2 &&
            quarter == 3 &&
            order[quarter] == CrownElement.Swamp;

        if (battleVisuals && !keepingSwamp)
        {
            battleVisuals.StopElementEffects();
        }

        NightmareCombat combat = GetComponent<NightmareCombat>();

        Animator animator = combat && combat.model
            ? combat.model
            : GetComponentInChildren<Animator>();

        bool resumeCombat = combat && combat.enabled;

        float originalSpeed = animator ? animator.speed : 1f;

        if (combat)
            combat.enabled = false;

        if (agent && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        yield return PlayPhaseAnimation(animator, "Die", true);

        yield return new WaitForSeconds(deathPause);

        CrownElement nextElement = stage == 1
            ? order[0]
            : CrownElement.Convergence;

        if (omen)
            omen.SetColor("_Element", ElementStorm.Tone(nextElement));

        int upcomingStage = stage + 1;

        float healthMultiplier = upcomingStage == 2
            ? stageTwoHealthMultiplier
            : stageThreeHealthMultiplier;

        maxHealth = startingMaxHealth * healthMultiplier;

        health.maxHealth = maxHealth;

        float timer = 0f;
        float duration = Mathf.Max(0.1f, regenerationDuration);

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float progress = Mathf.Clamp01(timer / duration);

            regenerationHealth = maxHealth * progress;

            updateHealth(regenerationHealth);

            chargeProgress = progress;

            yield return null;
        }

        regenerationHealth = maxHealth;
        updateHealth(maxHealth);

        yield return new WaitForSeconds(0.25f);

        stage++;

        if (stage == 2)
        {
            Change(0);
        }
        else
        {
            Change(4);

            if (battleVisuals)
            {
                animator = battleVisuals.TransformFinalDragon();

                if (animator)
                {
                    visual = animator.transform;
                    originalHeight = visual.localPosition.y;

                    measured = true;

                    originalSpeed = 1f;
                }
            }
        }

        chargeProgress = 0f;
        burstProgress = 0.001f;

        yield return PlayPhaseAnimation(animator, "Scream", false);

        while (burstProgress > 0f)
            yield return null;

        if (animator)
        {
            animator.speed = originalSpeed;

            animator.CrossFadeInFixedTime(
                "Base Layer.Idle", 0.2f);
        }

        if (resumeCombat && combat)
            combat.enabled = true;

        if (agent && agent.enabled && agent.isOnNavMesh)
            agent.isStopped = false;

        next = Time.time + 1.5f;

        isRegenerating = false;

        if (stage == 3 && flight && animator)
        {
            Vector3 p = visual.localPosition;

            p.y = originalHeight;

            visual.localPosition = p;

            measured = false;

            flight.BeginFinalStage(
                target,
                animator
            );
        }
    }

    private IEnumerator PlayPhaseAnimation(
    Animator animator,
    string animationName,
    bool freezeAtEnd)
    {
        int state = Animator.StringToHash(
            "Base Layer." + animationName);

        if (!animator || !animator.HasState(0, state))
        {
            Debug.LogWarning(
                "Missing dragon animation: " + animationName);

            yield return new WaitForSeconds(1f);
            yield break;
        }

        animator.speed = 1f;

        animator.CrossFadeInFixedTime(
            state, 0.15f, 0, 0f);

        yield return null;

        float timeout = Time.time + 10f;

        while (Time.time < timeout)
        {
            AnimatorStateInfo info =
                animator.GetCurrentAnimatorStateInfo(0);

            if (info.fullPathHash == state &&
                !animator.IsInTransition(0) &&
                info.normalizedTime >= 0.97f)
            {
                break;
            }

            yield return null;
        }

        if (freezeAtEnd)
        {
            animator.Play(state, 0, 0.985f);
            animator.speed = 0f;
        }
    }

    private void Change(int index)
    {
        quarter = index;
        ApplyStageDifficulty(stage);

        CrownElement element = index == 4
            ? CrownElement.Convergence
            : order[index];

        if (!storm)
            storm = gameObject.AddComponent<ElementStorm>();

        storm.StopStorm();

        if (battleVisuals)
            battleVisuals.ChangeElement(element);

        if (element == CrownElement.Convergence)
        {
            storm.Show(
                centre,
                radius,
                element,
                false
            );

            if (battleVisuals)
                battleVisuals.RemoveSwampForFinalStage();
        }

        if (omen)
        {
            Color burstColour = ElementStorm.Tone(element);

            if (element == CrownElement.Swamp)
                burstColour = new Color(1f, .65f, .15f);

            omen.SetColor("_Element", burstColour);
        }

        burstProgress = .001f;

        count = 0;
        next = Time.time + 2f;
    }

    private void Update()
    {
        if (!gate || finished || !target)
            return;

        Vector3 pos = target.position;
        pos.y = centre.y;

        if (Vector3.Distance(pos, centre) > radius + 12f)
        {
            gate.Retry();
            return;
        }

        if (burstProgress > 0f)
        {
            burstProgress += Time.deltaTime / 1.2f;

            if (burstProgress >= 1f)
                burstProgress = 0f;
        }
    }
    private void OnDisable() { ClearPresentation(); if (storm) storm.StopStorm(); }

    private void ApplyStageDifficulty(int newStage)
    {
        if (!dragonCombat)
            return;

        float multiplier = 1f;

        if (newStage == 2)
        {
            multiplier =
                stageTwoDamageMultiplier +
                Mathf.Clamp(quarter, 0, 3) * .05f;
        }

        if (newStage == 3)
        {
            multiplier = stageThreeDamageMultiplier;
        }

        dragonCombat.bite.damage =
            originalBiteDamage * multiplier;

        dragonCombat.claw.damage =
            originalClawDamage * multiplier;

        dragonCombat.horn.damage =
            originalHornDamage * multiplier;
    }

    private IEnumerator ElementTransition(int nextQuarter)
    {
        changingElement = true;

        NightmareCombat combat =
            GetComponent<NightmareCombat>();

        Animator animator = combat
            ? combat.model
            : null;

        bool resumeCombat = combat && combat.enabled;

        if (combat)
            combat.enabled = false;

        if (agent && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        CrownElement upcoming = order[nextQuarter];

        Color colour = ElementStorm.Tone(upcoming);

        if (omen)
        {
            omen.SetColor(
                "_Element",
                upcoming == CrownElement.Swamp
                    ? new Color(1f, .65f, .2f)
                    : colour
            );
        }

        if (animator)
        {
            animator.CrossFadeInFixedTime(
                "Base Layer.Scream",
                .15f,
                0,
                0f
            );
        }

        float timer = 0f;
        float duration = 1.25f;

        while (timer < duration)
        {
            timer += Time.deltaTime;

            chargeProgress = Mathf.SmoothStep(
                0f,
                1f,
                timer / duration
            );

            yield return null;
        }

        chargeProgress = 0f;

        Change(nextQuarter);

        burstProgress = .001f;

        yield return new WaitForSeconds(1.3f);

        if (animator)
        {
            animator.CrossFadeInFixedTime(
                "Base Layer.Idle",
                .2f
            );
        }

        if (resumeCombat && combat)
            combat.enabled = true;

        if (agent && agent.enabled && agent.isOnNavMesh)
            agent.isStopped = false;

        changingElement = false;
    }

    private IEnumerator FinalVictory(
    System.Action completeDeath)
    {
        if (flight)
            flight.EndFlight();

        if (dragonCombat)
            dragonCombat.enabled = false;

        if (agent && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        if (effect)
            effect.SetActive(false);

        if (health)
            BossHealthBarUI.Hide(health);

        // Return the model to the ground.
        if (visual && alignFeet)
        {
            float shift = transform.InverseTransformVector(
                Vector3.up *
                (floorDelta + footClearance - bottom)
            ).y;

            Vector3 p = visual.localPosition;
            p.y = originalHeight + shift;
            visual.localPosition = p;
        }

        Animator animator = dragonCombat
            ? dragonCombat.model
            : null;

        if (body)
            body.enabled = false;

        yield return PlayPhaseAnimation(
            animator,
            "Die",
            true
        );

        yield return new WaitForSeconds(1.2f);

        if (battleVisuals)
        {
            yield return battleVisuals.VictoryFade(storm);
        }
        else if (storm)
        {
            storm.StopStorm();
        }

        if (gate)
            gate.Victory();

        ClearPresentation();

        completeDeath?.Invoke();
    }
}
