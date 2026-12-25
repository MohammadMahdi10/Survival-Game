using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CircularForceField : MonoBehaviour
{
    [Header("Force Field Settings")]
    [SerializeField] private Material forceFieldMaterial;
    [SerializeField] private float radius = 15f;
    public float Radius => radius;

    [Header("Animation")]
    [SerializeField] private float activationDuration = 1.5f;
    [SerializeField] private float dissolveDuration = 1.2f;

    [Header("Testing")]
    [SerializeField] private bool activateOnStart = true;

    private GameObject barrier;
    private Material runtimeMaterial;
    private Coroutine animationRoutine;
    private GameObject collisionBarrier;

    private void Start()
    {
        if (barrier != null)
            return;

        CreateBarrier();
        CreateCollisionBarrier();

        if (activateOnStart)
            Activate();
    }

    public void InitialiseBossField(
        Material material,
        float arenaRadius)
    {
        if (barrier != null)
            return;

        if (!material)
        {
            Debug.LogError(
                "Missing boss force field material.",
                this
            );

            return;
        }

        forceFieldMaterial = material;
        radius = Mathf.Max(1f, arenaRadius);

        activateOnStart = false;

        CreateBarrier();
        CreateCollisionBarrier();

        Activate();
    }

    private void CreateBarrier()
    {
        barrier = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        barrier.name = "Generated Energy Sphere";

        barrier.transform.position = transform.position;
        barrier.transform.rotation = Quaternion.identity;
        barrier.transform.localScale = Vector3.one * radius * 2f;

        barrier.transform.SetParent(transform, true);

        Collider sphereCollider = barrier.GetComponent<Collider>();

        sphereCollider.enabled = false;
        Destroy(sphereCollider);

        MeshRenderer meshRenderer = barrier.GetComponent<MeshRenderer>();

        runtimeMaterial = new Material(forceFieldMaterial);

        meshRenderer.sharedMaterial = runtimeMaterial;

        meshRenderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        meshRenderer.receiveShadows = false;

        barrier.SetActive(false);
    }

    public void Activate()
    {
        if (barrier == null) return;

        if (animationRoutine != null)
            StopCoroutine(animationRoutine);

        barrier.SetActive(true);
        collisionBarrier.SetActive(true);

        animationRoutine = StartCoroutine(AnimateBarrier(true));
    }

    public void Deactivate()
    {
        if (barrier == null) return;

        if (animationRoutine != null)
            StopCoroutine(animationRoutine);

        collisionBarrier.SetActive(false);
        animationRoutine = StartCoroutine(AnimateBarrier(false));
    }

    private IEnumerator AnimateBarrier(bool appearing)
    {
        float elapsed = 0f;

        float duration = appearing
            ? activationDuration
            : dissolveDuration;

        duration = Mathf.Max(duration, 0.01f);

        Vector3 parentScale = transform.lossyScale;

        Vector3 fullScale = new Vector3(
            radius * 2f / Mathf.Abs(parentScale.x),
            radius * 2f / Mathf.Abs(parentScale.y),
            radius * 2f / Mathf.Abs(parentScale.z)
        );

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / duration);

            float value = appearing
                ? progress
                : 1f - progress;

            value = Mathf.SmoothStep(0f, 1f, value);

            barrier.transform.localScale =
                fullScale * Mathf.Max(value, 0.001f);

            runtimeMaterial.SetFloat("_Visibility", value);

            yield return null;
        }

        if (!appearing)
            barrier.SetActive(false);
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    private void CreateCollisionBarrier()
    {
        collisionBarrier = new GameObject("Force Field Collision");

        collisionBarrier.transform.position = transform.position;
        collisionBarrier.transform.rotation = Quaternion.identity;
        collisionBarrier.transform.SetParent(transform, true);

        int segments = 48;
        float wallHeight = 15f;
        float wallThickness = 0.4f;

        float segmentWidth =
            2f * radius * Mathf.Tan(Mathf.PI / segments);

        for (int i = 0; i < segments; i++)
        {
            float angle = i * 360f / segments;
            float radians = angle * Mathf.Deg2Rad;

            GameObject wall = new GameObject("Barrier Segment");

            wall.transform.SetParent(collisionBarrier.transform, false);

            wall.transform.localPosition = new Vector3(
                Mathf.Sin(radians) * radius,
                wallHeight * 0.5f - 0.5f,
                Mathf.Cos(radians) * radius
            );

            wall.transform.localRotation =
                Quaternion.Euler(0f, angle, 0f);

            BoxCollider collider = wall.AddComponent<BoxCollider>();

            collider.size = new Vector3(
                segmentWidth + 0.15f,
                wallHeight,
                wallThickness
            );
        }

        collisionBarrier.SetActive(false);
    }

    public void BeginVictoryTransition()
    {
        if (animationRoutine != null)
        {
            StopCoroutine(animationRoutine);
            animationRoutine = null;
        }

        if (collisionBarrier)
            collisionBarrier.SetActive(false);
    }

    public void SetVictoryTransition(
    float visibility,
    float rotationSpeed)
    {
        if (!barrier || !runtimeMaterial)
            return;

        barrier.transform.Rotate(
            Vector3.up,
            rotationSpeed * Time.deltaTime,
            Space.World
        );

        if (runtimeMaterial.HasProperty("_Visibility"))
        {
            runtimeMaterial.SetFloat(
                "_Visibility",
                Mathf.Clamp01(visibility)
            );
        }
    }
}
