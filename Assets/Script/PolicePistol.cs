using UnityEngine;

[RequireComponent(typeof(SoldierAttack))]
public sealed class PolicePistol : MonoBehaviour
{
    [SerializeField] Transform gun;
    [SerializeField] Transform muzzle;
    [SerializeField] LineRenderer tracer;
    [SerializeField, Min(1)] int magazineSize = 8;
    [SerializeField, Min(.01f)] float shotInterval = .5f;
    [SerializeField, Min(.01f)] float reloadTime = 5f;
    [SerializeField, Min(.01f)] float tracerDuration = .06f;
    [SerializeField, Min(.1f)] float avoidanceDistance = 1.2f;

    public int Ammo { get; private set; }
    float nextShot, hideAt;
    Vector3 detour;

    void Awake() => Ammo = magazineSize;

    void Update()
    {
        if (Ammo == 0 && Time.time >= nextShot) Ammo = magazineSize;
        if (tracer.enabled && Time.time >= hideAt) tracer.enabled = false;
    }

    void OnDisable()
    {
        if (tracer) tracer.enabled = false;
    }

    public bool ClearShot(Transform target, out Vector3 impact)
    {
        impact = default;
        Vector3 toTarget = target.position - gun.position;
        if (toTarget.sqrMagnitude < .0001f) return false;
        gun.rotation = Quaternion.LookRotation(toTarget);
        // The muzzle can poke past thin cover. Check the barrel as well.
        if (Physics.Linecast(transform.position, muzzle.position, out var block,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && block.transform != target)
            return false;
        Vector3 ray = target.position - muzzle.position;
        if (Vector3.Dot(ray, gun.forward) <= 0) return false;
        if (Physics.Raycast(muzzle.position, ray, out var hit, ray.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform != target) return false;
            impact = hit.point;
        }
        else
        {
            // At contact distance the muzzle can already be inside the player.
            impact = target.position;
        }
        return true;
    }

    public bool TryFire(Vector3 impact)
    {
        if (Ammo <= 0 || Time.time < nextShot) return false;
        Ammo--;
        nextShot = Time.time + (Ammo == 0 ? reloadTime : shotInterval);
        tracer.SetPosition(0, muzzle.position);
        tracer.SetPosition(1, impact);
        tracer.enabled = true;
        hideAt = Time.time + tracerDuration;
        return true;
    }

    public Vector3 Steer(Vector3 origin, Vector3 toward)
    {
        if (!Physics.SphereCast(origin, .49f, toward, out var hit,
            Mathf.Min(avoidanceDistance, toward.magnitude), Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            detour = Vector3.zero;
            return toward;
        }
        // Keep the same side while passing a wall instead of reversing each step.
        Vector3 tangent = Vector3.Cross(Vector3.up, hit.normal).normalized;
        if (Vector3.Dot(tangent, detour == Vector3.zero ? toward : detour) < 0) tangent = -tangent;
        if (Physics.SphereCast(origin, .48f, tangent, out _, .35f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) tangent = -tangent;
        detour = tangent;
        return tangent;
    }
}
