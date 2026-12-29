using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Health))]
[DisallowMultipleComponent]
public sealed class WantedLevel : MonoBehaviour
{
    public const int MaxStars = 5;
    [SerializeField] SoldierAttack soldierPrefab;
    [SerializeField] WantedStars display;
    [SerializeField, Min(1)] int soldiersPerStar = 3;
    [SerializeField, Min(.1f)] float firstInterval = 8f;
    [SerializeField, Min(.1f)] float lastInterval = 4f;
    [SerializeField, Min(1f)] float minDistance = 8f;
    [SerializeField, Min(1f)] float maxDistance = 12f;

    public int Stars { get; private set; }
    readonly List<SoldierAttack> dispatched = new();
    readonly RaycastHit[] routeHits = new RaycastHit[32];
    Health player;
    float nextSpawn;
    int lastSlashFrame = -1;
    float Interval => Mathf.Lerp(firstInterval, lastInterval, (Stars - 1f) / (MaxStars - 1));

    void Awake() => player = GetComponent<Health>();

    void OnEnable()
    {
        player.Damaged += CheckDeath;
        SliceableBuilding.Sliced += OnSlash;
        DragSlashSkill.CivilianSlashed += OnSlash;
    }

    void OnDisable()
    {
        player.Damaged -= CheckDeath;
        SliceableBuilding.Sliced -= OnSlash;
        DragSlashSkill.CivilianSlashed -= OnSlash;
    }

    void OnSlash(Vector3 hit)
    {
        // A single slash reports each cut separately, all in the same frame.
        if (lastSlashFrame == Time.frameCount) return;
        lastSlashFrame = Time.frameCount;
        ReportAttack();
    }

    public void ReportAttack()
    {
        if (!isActiveAndEnabled || player.CurrentHealth <= 0 || Stars >= MaxStars) return;
        Stars++;
        display.SetLevel(Stars);
        if (Stars == 1) Dispatch();
        else nextSpawn = Mathf.Min(nextSpawn, Time.time + Interval);
    }

    void CheckDeath()
    {
        if (player.CurrentHealth > 0) return;
        Stars = 0;
        display.SetLevel(0);
    }

    void Update()
    {
        if (Stars == 0 || Time.time < nextSpawn) return;
        dispatched.RemoveAll(s => !s);
        if (dispatched.Count < Stars * soldiersPerStar) Dispatch();
    }

    void Dispatch()
    {
        // Retry a blocked ring rather than placing a soldier inside another object.
        nextSpawn = Time.time + .5f;
        if (!TryPosition(out var position)) return;
        Vector3 facing = transform.position - position;
        facing.y = 0;
        var soldier = Instantiate(soldierPrefab, position, Quaternion.LookRotation(facing));
        soldier.Pursue(player);
        dispatched.Add(soldier);
        nextSpawn = Time.time + Interval;
    }

    bool TryPosition(out Vector3 position)
    {
        var capsule = soldierPrefab.GetComponent<CapsuleCollider>();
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
