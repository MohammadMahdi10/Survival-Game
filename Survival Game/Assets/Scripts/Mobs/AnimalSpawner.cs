using System.Collections.Generic;
using UnityEngine;

public class AnimalSpawner : MonoBehaviour
{
    [System.Serializable]
    public class SpawnEntry
    {
        public string label = "Sheep";
        public GameObject prefab;
        [Range(0f, 1f)] public float spawnWeight = 1f;
        public int minPackSize = 2;
        public int maxPackSize = 4;
    }

    [Header("References")]
    public Transform player;
    public SpawnEntry[] animals;

    [Header("Spawn Ring")]
    public int maxActiveAnimals = 16;
    public float spawnInterval = 4f;
    public float minSpawnDistance = 20f;
    public float maxSpawnDistance = 60f;
    public float despawnDistance = 85f;
    public float packSpreadRadius = 4f;

    [Header("Ground Detection")]
    public LayerMask groundMask = ~0;
    [Range(0.5f, 1f)] public float maxSlopeNormalY = 0.8f;

    private readonly List<GameObject> activeAnimals = new();
    private float nextSpawnTime;

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) player = p.transform;
        }
    }

    void Update()
    {
        if (player == null || Time.time < nextSpawnTime) return;
        nextSpawnTime = Time.time + spawnInterval;

        CleanupDistantAnimals();

        if (activeAnimals.Count >= maxActiveAnimals) return;
        TrySpawnPack();
    }

    void CleanupDistantAnimals()
    {
        float maxSqr = despawnDistance * despawnDistance;

        for (int i = activeAnimals.Count - 1; i >= 0; i--)
        {
            if (activeAnimals[i] == null)
            {
                activeAnimals.RemoveAt(i);
                continue;
            }

            if ((activeAnimals[i].transform.position - player.position).sqrMagnitude > maxSqr)
            {
                Destroy(activeAnimals[i]);
                activeAnimals.RemoveAt(i);
            }
        }
    }

    void TrySpawnPack()
    {
        SpawnEntry entry = PickWeightedAnimal();
        if (entry == null || entry.prefab == null) return;

        //This for picking a random point in a ring which is always around the player
        Vector2 dir = Random.insideUnitCircle.normalized;
        float dist = Random.Range(minSpawnDistance, maxSpawnDistance);
        Vector3 packCenter = player.position + new Vector3(dir.x, 0f, dir.y) * dist;

        int packCount = Random.Range(entry.minPackSize, entry.maxPackSize + 1);

        for (int i = 0; i < packCount; i++)
        {
            if (activeAnimals.Count >= maxActiveAnimals) break;

            Vector2 offset = Random.insideUnitCircle * packSpreadRadius;
            Vector3 rayOrigin = packCenter + new Vector3(offset.x, 80f, offset.y);

            if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 160f, groundMask, QueryTriggerInteraction.Ignore))
                continue;

            //This is to skip spawning on steep slopes, like cliffs or mountains
            if (hit.normal.y < maxSlopeNormalY)
                continue;

            Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            GameObject spawned = Instantiate(entry.prefab, hit.point, rot, transform);
            activeAnimals.Add(spawned);
        }
    }

    SpawnEntry PickWeightedAnimal()
    {
        float total = 0f;
        foreach (var e in animals)
        {
            if (e != null && e.prefab != null) total += e.spawnWeight;
        }
        if (total <= 0f) return null;

        float roll = Random.value * total;
        foreach (var e in animals)
        {
            if (e == null || e.prefab == null) continue;
            roll -= e.spawnWeight;
            if (roll <= 0f) return e;
        }
        return null;
    }
}