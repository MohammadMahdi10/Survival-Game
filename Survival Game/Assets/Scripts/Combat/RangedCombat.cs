using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class RangedCombat : MonoBehaviour
{
    public Transform Camera;
    public GameObject projectile;
    public WeaponStats weaponStats;
    public EquipmentManager equipment;
    public float speed;
    public float attackCooldownTime = 1f;
    private bool attackReady = true;
    public float maxChargeTime = 2f;
    private bool isCharging = false;
    private float chargeTime = 0f;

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
            isCharging = true;
            chargeTime = 0f;
        }

        if (Input.GetMouseButton(0) && isCharging)
        {
            chargeTime += Time.deltaTime;
            chargeTime = Mathf.Clamp(chargeTime, 0f, maxChargeTime);
        }

        if (Input.GetMouseButtonUp(0) && isCharging)
        {
            shoot(stats);
            isCharging = false;
        }
    }

    void shoot(WeaponData stats)
    {
        StartCoroutine(attackCooldown(attackCooldownTime));
        GameObject p = Instantiate(projectile, Camera.position, Camera.rotation);
        Projectile projectileScript = p.GetComponent<Projectile>();
        projectileScript.damage = stats.damageMultiplier * Mathf.Max(0.25f, chargeTime/maxChargeTime);
        projectileScript.weaponStats = weaponStats;
        projectileScript.stats = stats;
        Rigidbody rb = p.GetComponent<Rigidbody>();
        rb.velocity = Camera.forward * stats.damageRange * Mathf.Max(0.25f, chargeTime/maxChargeTime);
    }

    private IEnumerator attackCooldown(float cooldown)
    {
        attackReady = false;
        yield return new WaitForSeconds(cooldown);
        attackReady = true;
    }
}