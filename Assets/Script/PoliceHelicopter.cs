using UnityEngine;

[RequireComponent(typeof(NpcDamage))]
public sealed class PoliceHelicopter : MonoBehaviour
{
    [Header("Flight")]
    [SerializeField, Min(2f)] float altitude = 10f;
    [SerializeField, Min(2f)] float spawnDistance = 200f;
    [SerializeField, Min(2f)] float horizontalDistance = 12f;
    [SerializeField, Min(.1f)] float speed = 20f;
    [SerializeField, Min(.01f)] float velocityResponse = 1.6f;
    [SerializeField] Transform rotor;
    [SerializeField] Transform tailRotor;
    [Header("Machine gun")]
    [SerializeField, Min(0f)] float attackRange = 40f;
    [SerializeField] Transform gun;
    [SerializeField] Transform muzzle;
    [SerializeField] LineRenderer tracer;
    [SerializeField, Min(1)] int magazineSize = 50;
    [SerializeField, Min(1)] int damage = 6;
    [SerializeField, Min(.01f)] float shotInterval = .05f;
    [SerializeField, Min(.1f)] float reloadTime = 8f;
    [SerializeField, Min(0f)] float minSpreadMultiplier = 3.5f;
    [SerializeField, Min(0f)] float maxSpreadMultiplier = 5f;
    [SerializeField, Min(0f)] float extraSpreadMeters = 5f;

    public int Ammo { get; private set; }
    Health player;
    BlackHoleSkill gravity;
    CharacterController target;
    Rigidbody body;
    Vector3 side;
    double nextShot, hideAt;

    public Vector3 SpawnPosition(Health owner, Vector3 direction)
    {
        float horizontal = Mathf.Sqrt(Mathf.Max(0f, spawnDistance * spawnDistance - altitude * altitude));
        return owner.transform.position + direction * horizontal + Vector3.up * altitude;
    }

    Vector3 Station(Health owner, Vector3 direction) =>
        owner.transform.position + direction * horizontalDistance + Vector3.up * altitude;

    public void Pursue(Health owner, Vector3 direction)
    {
        player = owner;
        gravity = owner.GetComponent<BlackHoleSkill>();
        target = owner.GetComponent<CharacterController>();
        body = GetComponent<Rigidbody>();
        side = direction;
        Ammo = magazineSize;
        nextShot = Time.timeAsDouble;
    }

    void FixedUpdate()
    {
        if (!player || player.CurrentHealth <= 0) return;
        if (TryGetComponent<TelekineticObject>(out var tk) && (tk.IsHeld || tk.InFlight)) return;
        if (gravity && gravity.IsCaptured(body)) return;
        Vector3 offset = Station(player, side) - body.position;
        Vector3 desired = Vector3.ClampMagnitude(offset * 2f, speed);
        body.linearVelocity = Vector3.Lerp(body.linearVelocity, desired,
            1f - Mathf.Exp(-velocityResponse * Time.fixedDeltaTime));
        Vector3 facing = player.transform.position - body.position;
        facing.y = 0;
        if (facing.sqrMagnitude > .001f) body.MoveRotation(Quaternion.LookRotation(facing));
    }

    void Update()
    {
        if (!player || player.CurrentHealth <= 0)
        {
            Destroy(gameObject);
            return;
        }
        rotor.Rotate(Vector3.up, 960f * Time.deltaTime);
        tailRotor.Rotate(Vector3.right, 1440f * Time.deltaTime);
        double now = Time.timeAsDouble;
        if (now >= hideAt) tracer.enabled = false;
        if ((body.position - player.transform.position).sqrMagnitude > attackRange * attackRange ||
            (TryGetComponent<TelekineticObject>(out var tk) && tk.IsHeld) ||
            (gravity && gravity.IsCaptured(body)))
        {
            tracer.enabled = false;
            nextShot = System.Math.Max(nextShot, now);
            return;
        }
        // Preserve the firing cadence even when a frame spans multiple shots.
        while (now >= nextShot && player.CurrentHealth > 0)
        {
            if (Ammo == 0) Ammo = magazineSize;
            Fire();
            Ammo--;
            nextShot += Ammo == 0 ? reloadTime : shotInterval;
        }
    }

    void Fire()
    {
        var bounds = target.bounds;
        float spread = extraSpreadMeters + bounds.extents.x * Random.Range(minSpreadMultiplier,
            Mathf.Max(minSpreadMultiplier, maxSpreadMultiplier));
        // Sample the whole disc, including the centre, so shots can actually hit.
        Vector2 offset = Random.insideUnitCircle * spread;
        Vector3 aim = bounds.center + new Vector3(offset.x, 0, offset.y);
        gun.rotation = Quaternion.LookRotation(aim - gun.position);
        Vector3 origin = muzzle.position;
        Vector3 end = aim;
        if (Physics.Raycast(origin, gun.forward, out var hit, Vector3.Distance(origin, aim) + 10f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            if (hit.collider == target) player.TakeDamage(damage);
        }
        tracer.SetPosition(0, origin);
        tracer.SetPosition(1, end);
        tracer.enabled = true;
        hideAt = Time.timeAsDouble + .035;
    }
}
