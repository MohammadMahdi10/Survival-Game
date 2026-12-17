using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class RangedCombat : MonoBehaviour
{
    public Transform Camera;
    public GameObject projectile;
    public WeaponStats weaponStats;
    public EquipmentManager equipment;
    public float speed = 4;
    public float attackCooldownTime = 1f;
    private bool attackReady = true;

    void Update()
    {
        WeaponData stats = weaponStats.GetStats(equipment.Equipped);

        // Allow unarmed attacks.
        if (stats == null)
        {
            stats = new WeaponData(1, DamageType.Physical, 1f, 90f, 1f, false);
        }

        if (Input.GetMouseButtonDown(0) && attackReady && stats.isRanged)
        {
            shoot();
        }
    }
    void shoot()
    {
        StartCoroutine(attackCooldown(attackCooldownTime));
        GameObject p = Instantiate(projectile, Camera.position, Camera.rotation);
        Projectile projectileScript = p.GetComponent<Projectile>();
        projectileScript.damage = weaponStats.GetStats(equipment.Equipped).damageMultiplier;
        Rigidbody rb = p.GetComponent<Rigidbody>();
        rb.velocity = Camera.forward * speed;
    }

    private IEnumerator attackCooldown(float cooldown)
    {
        attackReady = false;
        yield return new WaitForSeconds(cooldown);
        attackReady = true;
    }
}
