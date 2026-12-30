using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Health))]
[DisallowMultipleComponent]
public sealed class WantedLevel : MonoBehaviour
{
    public const int MaxStars = 5;
    [SerializeField] SoldierAttack soldierPrefab;
    [SerializeField] SoldierAttack pistolPrefab;
    [SerializeField] PoliceHelicopter helicopterPrefab;
    [SerializeField, Min(1f)] float helicopterInterval = 30f;
    [SerializeField] PoliceTank tankPrefab;
    [SerializeField, Min(1f)] float tankInterval = 10f;
    [SerializeField, Min(4f)] float tankSpawnDistance = 24f;
    [SerializeField] PoliceFighter fighterPrefab;
    [SerializeField, Min(1f)] float fighterInterval = 30f;
    [SerializeField] WantedStars display;
    [SerializeField, Min(1)] int crimesPerStar = 9;
    [SerializeField, Min(1)] int soldiersPerStar = 3;
    [SerializeField, Min(.1f)] float firstInterval = 8f;
    [SerializeField, Min(.1f)] float lastInterval = 4f;
    [SerializeField, Min(1f)] float minDistance = 8f;
    [SerializeField, Min(1f)] float maxDistance = 12f;
    [Header("Five star reinforcements")]
    [SerializeField, Min(1f)] float reductionPeriod = 20f;
    [SerializeField, Range(1, 100)] int reductionStepPercent = 10;
    [SerializeField, Range(0, 99)] int maxReductionPercent = 80;

    public int Stars { get; private set; }
    public int CrimeCount { get; private set; }
    public event System.Action<int> StarReached;
    readonly List<SoldierAttack> dispatched = new();
    readonly RaycastHit[] routeHits = new RaycastHit[32];
    Health player;
    float nextSpawn;
    float nextFlight, heading;
    float nextTank;
    float nextFighter;
    float fiveStarsAt;
    int reductionPercent;
    int lastSlashFrame = -1;
    float Interval => SpawnInterval(Mathf.Lerp(firstInterval, lastInterval, (Stars - 1f) / (MaxStars - 1)));

    void Awake() => player = GetComponent<Health>();

    void OnEnable()
    {
        player.Damaged += CheckDeath;
        DragSlashSkill.CivilianSlashed += OnSlash;
    }

    void OnDisable()
    {
        player.Damaged -= CheckDeath;
        DragSlashSkill.CivilianSlashed -= OnSlash;
    }

    void OnSlash(Vector3 hit)
    {
        // Multiple civilian hits from the same slash count as one assault.
        if (lastSlashFrame == Time.frameCount) return;
        lastSlashFrame = Time.frameCount;
        ReportAttack();
    }

    public void ReportAttack()
    {
        if (!isActiveAndEnabled || player.CurrentHealth <= 0) return;
        CrimeCount++;
        if (Stars >= MaxStars || CrimeCount < 1 + Stars * crimesPerStar) return;
        Stars++;
        display.SetLevel(Stars);
        StarReached?.Invoke(Stars);
        if (Stars == 1 || (Stars == 2 && pistolPrefab))
        {
            dispatched.RemoveAll(s => !s);
            Dispatch();
        }
        else nextSpawn = Mathf.Min(nextSpawn, Time.time + Interval);
        if (Stars == 3) DispatchHelicopter();
        if (Stars == 4) DispatchTank();
        if (Stars == MaxStars)
        {
            fiveStarsAt = Time.time;
            DispatchFighter();
        }
    }

    void CheckDeath()
    {
        if (player.CurrentHealth > 0) return;
        Stars = 0;
        CrimeCount = 0;
        reductionPercent = 0;
        display.SetLevel(0);
    }

    void Update()
    {
        if (Stars == MaxStars) UpdateIntervals(Time.time - fiveStarsAt);
        if (Stars >= 3 && Time.time >= nextFlight) DispatchHelicopter();
        if (Stars >= 4 && Time.time >= nextTank) DispatchTank();
        if (Stars == 5 && Time.time >= nextFighter) DispatchFighter();
        if (Stars == 0 || Time.time < nextSpawn) return;
        dispatched.RemoveAll(s => !s);
        if (dispatched.Count < Stars * soldiersPerStar) Dispatch();
    }

    float SpawnInterval(float original)
    {
        if (reductionPercent == 0) return original;
        float seconds = original * (100 - reductionPercent) / 100f;
        return Mathf.Max(1f, Mathf.Floor(seconds + .5f));
    }

    void UpdateIntervals(float elapsed)
    {
        int reduction = Mathf.Min(maxReductionPercent,
            Mathf.FloorToInt(elapsed / reductionPeriod) * reductionStepPercent);
        if (reduction == reductionPercent) return;

        // Keep time already spent waiting, including across a rounding boundary.
        float ground = Interval;
        float helicopter = SpawnInterval(helicopterInterval);
        float tank = SpawnInterval(tankInterval);
        float fighter = SpawnInterval(fighterInterval);
        reductionPercent = reduction;
        nextSpawn += Interval - ground;
        nextFlight += SpawnInterval(helicopterInterval) - helicopter;
        nextTank += SpawnInterval(tankInterval) - tank;
        nextFighter += SpawnInterval(fighterInterval) - fighter;
    }

    void DispatchFighter()
    {
        nextFighter = Time.time + SpawnInterval(fighterInterval);
        if (!fighterPrefab) return;
        var direction = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
        Instantiate(fighterPrefab).BeginPass(player, direction);
    }

    void DispatchTank()
    {
        nextTank = Time.time + SpawnInterval(tankInterval);
        if (!tankPrefab) return;
        var hull = tankPrefab.GetComponent<CapsuleCollider>();
        float start = Random.Range(0f, 360f);
        for (int i = 0; i < 24; i++)
        {
            Vector3 radial = Quaternion.Euler(0, start + i * 137.5f, 0) * Vector3.forward;
            Vector3 above = transform.position + radial * tankSpawnDistance + Vector3.up * 4f;
            if (!Physics.Raycast(above, Vector3.down, out var floor, 16f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !floor.collider.TryGetComponent<FallSurface>(out _)) continue;
            Vector3 center = floor.point + Vector3.up * (hull.radius + .05f);
            Vector3 axis = radial * (hull.height * .5f - hull.radius);
            if (Physics.CheckCapsule(center - axis, center + axis, hull.radius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            Instantiate(tankPrefab, center, Quaternion.LookRotation(-radial)).Pursue(player);
            return;
        }
        nextTank = Time.time + .5f;
    }

    void DispatchHelicopter()
    {
        nextFlight = Time.time + SpawnInterval(helicopterInterval);
        if (!helicopterPrefab) return;
        Vector3 side = Quaternion.Euler(0, heading, 0) * Vector3.forward;
        heading = (heading + 137.5f) % 360f;
        var aircraft = Instantiate(helicopterPrefab, helicopterPrefab.Station(player, side),
            Quaternion.LookRotation(-side));
        aircraft.Pursue(player, side);
    }

    void Dispatch()
    {
        // Retry a blocked ring rather than placing a soldier inside another object.
        nextSpawn = Time.time + .5f;
        int ranged = dispatched.FindAll(s => s.HasPistol).Count;
        var prefab = Stars >= 2 && pistolPrefab && (ranged == 0 || ranged * 2 < dispatched.Count)
            ? pistolPrefab : soldierPrefab;
        if (!TryPosition(prefab, out var position)) return;
        Vector3 facing = transform.position - position;
        facing.y = 0;
        var soldier = Instantiate(prefab, position, Quaternion.LookRotation(facing));
        soldier.Pursue(player);
        dispatched.Add(soldier);
        nextSpawn = Time.time + Interval;
    }

    bool TryPosition(SoldierAttack prefab, out Vector3 position)
    {
        var capsule = prefab.GetComponent<CapsuleCollider>();
        float half = capsule.height * .5f;
        float radius = capsule.radius;
        float start = Random.Range(0f, 360f);
        for (int i = 0; i < 24; i++)
        {
            Vector3 radial = Quaternion.Euler(0, start + i * 137.5f, 0) * Vector3.forward;
            float distance = Random.Range(minDistance, Mathf.Max(minDistance, maxDistance));
            Vector3 above = transform.position + radial * distance + Vector3.up * 3;
            if (!Physics.Raycast(above, Vector3.down, out var ground, 12,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !ground.collider.TryGetComponent<FallSurface>(out _)) continue;

            Vector3 center = ground.point + Vector3.up * (half + .03f);
            Vector3 axis = Vector3.up * (half - radius);
            if (Physics.CheckCapsule(center - axis, center + axis, radius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            // A guard already in melee range must not block all reinforcements.
            int count = Physics.CapsuleCastNonAlloc(center - axis, center + axis, radius,
                -radial, routeHits, Mathf.Max(0, distance - 1.2f),
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool blocked = count == routeHits.Length;
            for (int j = 0; j < count && !blocked; j++)
                blocked = !routeHits[j].collider.TryGetComponent<SoldierAttack>(out _);
            if (blocked) continue;
            position = center;
            return true;
        }
        position = default;
        return false;
    }
}
