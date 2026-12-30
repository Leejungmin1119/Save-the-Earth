using UnityEngine;

public sealed class TankShell : MonoBehaviour
{
    Health player;
    CharacterController target;
    float speed, radius;
    int direct, splash;

    public void Launch(Vector3 breech, Health owner, CharacterController controller,
        float velocity, int directDamage, int splashDamage, float blastRadius)
    {
        player = owner;
        target = controller;
        speed = velocity;
        direct = directDamage;
        splash = splashDamage;
        radius = blastRadius;
        Destroy(gameObject, 6f);
        // A close target or thin wall can be between the turret and the muzzle.
        CheckImpact(breech, transform.position);
    }

    void FixedUpdate()
    {
        Vector3 start = transform.position;
        Vector3 end = start + transform.forward * (speed * Time.fixedDeltaTime);
        if (!CheckImpact(start, end)) transform.position = end;
    }

    bool CheckImpact(Vector3 start, Vector3 end)
    {
        if (!Physics.Linecast(start, end, out var hit, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore)) return false;
        if (player && target)
        {
            if (hit.collider == target) player.TakeDamage(direct);
            else if (Vector3.Distance(target.ClosestPoint(hit.point), hit.point) <= radius)
                player.TakeDamage(splash);
        }
        enabled = false;
        Destroy(gameObject);
        return true;
    }
}
