using UnityEngine;

/// A tiny flying fragment (wood chip, stone shard) thrown out when a resource is hit
/// or broken. It has no collider and no physics body: it just follows a simple arc,
/// bounces once on the ground, spins, shrinks and removes itself.
public class ResourceChip : MonoBehaviour
{
    private Vector3 velocity;
    private Vector3 spin;
    private float groundY;
    private float life;
    private float age;
    private float startSize;
    private bool bounced;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Color1 = Shader.PropertyToID("_Color");

    /// Throws `count` fragments from `point`, mostly along `direction`.
    public static void Burst(Vector3 point, Vector3 direction, Color colour, int count, float size = 0.18f, float speed = 4f)
    {
        float ground = point.y - 3f;
        if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 40f, ~0,
                            QueryTriggerInteraction.Ignore))
            ground = hit.point.y;

        var block = new MaterialPropertyBlock();
        for (int i = 0; i < count; i++)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Chip";
            Destroy(cube.GetComponent<Collider>());
            cube.transform.position = point + Random.insideUnitSphere * 0.15f;
            cube.transform.rotation = Random.rotation;

            float s = size * Random.Range(0.6f, 1.3f);
            cube.transform.localScale = Vector3.one * s;

            // A little brightness variation makes the burst look less flat.
            Color c = Color.Lerp(colour, Color.white, Random.Range(-0.1f, 0.2f));
            var renderer = cube.GetComponent<Renderer>();
            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColor, c);
            block.SetColor(Color1, c);
            renderer.SetPropertyBlock(block);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var chip = cube.AddComponent<ResourceChip>();
            chip.velocity = (direction.normalized * Random.Range(0.4f, 1f) + Random.insideUnitSphere * 0.9f
                             + Vector3.up * Random.Range(0.4f, 1.1f)) * speed * Random.Range(0.6f, 1.2f);
            chip.spin = Random.insideUnitSphere * 540f;
            chip.groundY = ground + s * 0.5f;
            chip.life = Random.Range(0.55f, 0.95f);
            chip.startSize = s;
        }
    }

    /// Moves the chip along its arc, bounces it once, spins it, then shrinks and removes it at the end of its life.
    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        velocity.y -= 22f * dt;
        Vector3 p = transform.position + velocity * dt;

        if (p.y < groundY && velocity.y < 0f)
        {
            p.y = groundY;
            if (!bounced)
            {
                velocity.y = -velocity.y * 0.35f;
                velocity.x *= 0.6f;
                velocity.z *= 0.6f;
                bounced = true;
            }
            else
            {
                velocity = Vector3.zero;
                spin = Vector3.zero;
            }
        }

        transform.position = p;
        transform.Rotate(spin * dt, Space.Self);

        // Shrinks away over the last third of its life.
        float fade = Mathf.Clamp01((life - age) / (life * 0.35f));
        transform.localScale = Vector3.one * startSize * Ease.OutQuad(fade);

        if (age >= life) Destroy(gameObject);
    }
}
