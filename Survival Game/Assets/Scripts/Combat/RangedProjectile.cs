using UnityEngine;

public class Projectile : MonoBehaviour
{
    private Rigidbody rb;

    public float damage;
    public WeaponStats weaponStats;
    public WeaponData stats;


    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (rb.velocity.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(rb.velocity);
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        EnemyHealth enemy = collision.gameObject.GetComponentInParent<EnemyHealth>();

        if (enemy != null)
        {
            enemy.TakeDamage(weaponStats.TypeMultiplier(stats.damageType, enemy.biomeType) * damage);
        }

        Destroy(gameObject);
    }
}