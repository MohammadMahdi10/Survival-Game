using UnityEngine;
using UnityEngine.SceneManagement;

public class SnowCaveExit : MonoBehaviour
{
    public Transform arrival;
    [Header("Boss Chamber Fog")]
    [SerializeField] private BoxCollider bossFogZone;
    [SerializeField] private float tunnelFogStart = 8f;
    [SerializeField] private float tunnelFogEnd = 35f;
    [SerializeField] private float arenaFogStart = 35f;
    [SerializeField] private float arenaFogEnd = 220f;
    [SerializeField] private float transitionDistance = 25f;
    [System.NonSerialized] public SnowCaveDoorway doorway;

    private void OnTriggerEnter(Collider other)
    {
        if (doorway != null && doorway.IsPlayer(other))
            doorway.ReturnOutside();
    }

    public void UpdateFog(Vector3 playerPosition)
    {
        if (bossFogZone == null || !bossFogZone.enabled)
        {
            if (Time.frameCount % 120 == 0)
                Debug.LogWarning("Boss fog zone missing or disabled.");

            return;
        }

        Vector3 nearest = bossFogZone.ClosestPoint(playerPosition);
        float distance = Vector3.Distance(playerPosition, nearest);

        if (Time.frameCount % 120 == 0)
        {
            Debug.Log($"Boss Fog Distance: {distance:F2} | Player: {playerPosition} | Zone: {bossFogZone.bounds.center}");
        }

        float blend = 1f - Mathf.Clamp01(
            distance / Mathf.Max(transitionDistance, 0.01f)
        );

        blend = Mathf.SmoothStep(0f, 1f, blend);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = Mathf.Lerp(
            tunnelFogStart, arenaFogStart, blend
        );
        RenderSettings.fogEndDistance = Mathf.Lerp(
            tunnelFogEnd, arenaFogEnd, blend
        );
    }

    public bool IsInsideBossArena(Vector3 position)
    {
        if (bossFogZone == null || !bossFogZone.enabled)
            return false;

        Vector3 closest = bossFogZone.ClosestPoint(position);

        return (closest - position).sqrMagnitude < 0.001f;
    }
}
