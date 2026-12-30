using UnityEngine;

[RequireComponent(typeof(Health))]
[DisallowMultipleComponent]
public sealed class WantedLevel : MonoBehaviour
{
    public const int MaxStars = 5;
    [System.Serializable]
    struct Wave
    {
        [Min(0)] public int count;
        [Min(.1f)] public float interval;

        public Wave(int count, float interval)
        {
            this.count = count;
            this.interval = interval;
        }
    }

    [Header("Regular police")]
    [SerializeField] SoldierAttack soldierPrefab;
    [SerializeField] Wave regularOneStar = new(3, 8);
    [SerializeField] Wave regularTwoStars = new(4, 8);
    [Header("Pistol police")]
    [SerializeField] SoldierAttack pistolPrefab;
    [SerializeField] Wave pistolTwoStars = new(2, 8);
    [SerializeField] Wave pistolThreeStars = new(5, 7);
    [SerializeField] Wave pistolFourStars = new(8, 6);
    [Header("Helicopters")]
    [SerializeField] PoliceHelicopter helicopterPrefab;
    [SerializeField] Wave helicopterThreeStars = new(1, 30);
    [SerializeField] Wave helicopterFourStars = new(2, 25);
    [SerializeField] Wave helicopterFiveStars = new(3, 25);
    [Header("Tanks")]
    [SerializeField] PoliceTank tankPrefab;
    [SerializeField] Wave tankFourStars = new(1, 20);
    [SerializeField] Wave tankFiveStars = new(3, 20);
    [SerializeField, Min(4f)] float tankSpawnDistance = 80f;
    [SerializeField] PoliceFighter fighterPrefab;
    [SerializeField, Min(1f)] float fighterInterval = 30f;
    [SerializeField] WantedStars display;
    [SerializeField, Min(1)] int crimesPerStar = 9;
    [SerializeField, Min(1f)] float minDistance = 50f;
    [SerializeField, Min(1f)] float maxDistance = 50f;
    [Header("Five star reinforcements")]
    [SerializeField, Min(1f)] float reductionPeriod = 20f;
    [SerializeField, Range(1, 100)] int reductionStepPercent = 10;
    [SerializeField, Range(0, 99)] int reductionLimitPercent = 60;

    public int Stars { get; private set; }
    public int CrimeCount { get; private set; }
    public event System.Action<int> StarReached;
    struct Schedule
    {
        public float lastSpawn;
        public int remaining;
        public float retryAt;
    }

    Schedule regular, pistol, helicopter, tank, fighter;
    readonly RaycastHit[] routeHits = new RaycastHit[32];
    Health player;
    const int MaxGroup = 3;
    readonly Vector3[] groupPositions = new Vector3[MaxGroup];
    readonly Collider[] nearby = new Collider[32];
    float heading, fighterHeading, tankHeading;
    float fiveStarsAt;
    int reductionPercent;
    int lastSlashFrame = -1;

    Wave Regular => Stars switch { 1 => regularOneStar, 2 => regularTwoStars, _ => default };
    Wave Pistol => Stars switch
    {
        2 => pistolTwoStars, 3 => pistolThreeStars, 4 => pistolFourStars, _ => default
    };
    Wave Helicopter => Stars switch
    {
        3 => helicopterThreeStars, 4 => helicopterFourStars, 5 => helicopterFiveStars, _ => default
    };
    Wave Tank => Stars switch { 4 => tankFourStars, 5 => tankFiveStars, _ => default };

    void Awake()
    {
        player = GetComponent<Health>();
        fighterHeading = Random.Range(0f, 360f);
        tankHeading = Random.Range(0f, 360f);
    }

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
        // Keep elapsed time for continuing units, but discard unfinished waves from the old tier.
        regular.remaining = pistol.remaining = helicopter.remaining = tank.remaining = 0;
        switch (Stars)
        {
            case 1: regular.lastSpawn = float.NegativeInfinity; break;
            case 2: pistol.lastSpawn = float.NegativeInfinity; break;
            case 3: helicopter.lastSpawn = float.NegativeInfinity; break;
            case 4: tank.lastSpawn = float.NegativeInfinity; break;
            case MaxStars:
                fiveStarsAt = Time.time;
                fighter.lastSpawn = float.NegativeInfinity;
                break;
        }
        DispatchWaves();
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
        if (Stars == 0) return;
        if (Stars == MaxStars)
            reductionPercent = Mathf.Min(reductionLimitPercent,
                Mathf.FloorToInt((Time.time - fiveStarsAt) / reductionPeriod) * reductionStepPercent);
        DispatchWaves();
    }

    void DispatchWaves()
    {
        Dispatch(ref regular, Regular, Unit.Regular);
        Dispatch(ref pistol, Pistol, Unit.Pistol);
        Dispatch(ref helicopter, Helicopter, Unit.Helicopter);
        Dispatch(ref tank, Tank, Unit.Tank);
        if (Stars == MaxStars) Dispatch(ref fighter, new Wave(1, fighterInterval), Unit.Fighter);
    }

    enum Unit { Regular, Pistol, Helicopter, Tank, Fighter }

    void Dispatch(ref Schedule schedule, Wave wave, Unit unit)
    {
        if (wave.count == 0) return;
        if (schedule.remaining == 0)
        {
            if (Time.time - schedule.lastSpawn < SpawnInterval(wave.interval)) return;
            schedule.lastSpawn = Time.time;
            schedule.remaining = wave.count;
        }
        else if (Time.time < schedule.retryAt) return;

        // If a spawn ring is blocked, retry only the missing members of this wave.
        while (schedule.remaining > 0)
        {
            int batch = unit is Unit.Regular or Unit.Pistol ? Mathf.Min(MaxGroup, schedule.remaining) : 1;
            bool spawned = unit switch
            {
                Unit.Regular => TryDispatchGroup(soldierPrefab, batch),
                Unit.Pistol => TryDispatchGroup(pistolPrefab, batch),
                Unit.Helicopter => DispatchHelicopter(),
                Unit.Tank => TryDispatchTank(),
                Unit.Fighter => DispatchFighter(),
                _ => false
            };
            if (!spawned)
            {
                schedule.retryAt = Time.time + .5f;
                return;
            }
            schedule.remaining -= batch;
        }
    }

    float SpawnInterval(float original)
    {
        if (reductionPercent == 0) return original;
        float seconds = original * (100 - reductionPercent) / 100f;
        return Mathf.Max(1f, Mathf.Floor(seconds + .5f));
    }

    bool DispatchFighter()
    {
        if (!fighterPrefab) return false;
        var direction = Quaternion.Euler(0, fighterHeading, 0) * Vector3.forward;
        fighterHeading = (fighterHeading + 137.5f) % 360f;
        Instantiate(fighterPrefab).BeginPass(player, direction);
        return true;
    }

    bool TryDispatchTank()
    {
        if (!tankPrefab) return false;
        var hull = tankPrefab.GetComponent<CapsuleCollider>();
        for (int i = 0; i < 24; i++)
        {
            float angle = tankHeading + i * 137.5f;
            Vector3 radial = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            Vector3 above = transform.position + radial * tankSpawnDistance + Vector3.up * 4f;
            if (!Physics.Raycast(above, Vector3.down, out var floor, 16f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !floor.collider.TryGetComponent<FallSurface>(out _)) continue;
            Vector3 center = floor.point + Vector3.up * (hull.radius + .05f);
            if (HasNearby<PoliceTank>(center, 12f)) continue;
            Vector3 axis = radial * (hull.height * .5f - hull.radius);
            if (Physics.CheckCapsule(center - axis, center + axis, hull.radius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            Instantiate(tankPrefab, center, Quaternion.LookRotation(-radial)).Pursue(player);
            tankHeading = (angle + 137.5f) % 360f;
            return true;
        }
        return false;
    }

    bool DispatchHelicopter()
    {
        if (!helicopterPrefab) return false;
        Vector3 side = Quaternion.Euler(0, heading, 0) * Vector3.forward;
        heading = (heading + 137.5f) % 360f;
        var aircraft = Instantiate(helicopterPrefab, helicopterPrefab.SpawnPosition(player, side),
            Quaternion.LookRotation(-side));
        aircraft.Pursue(player, side);
        return true;
    }

    bool HasNearby<T>(Vector3 center, float radius) where T : Component
    {
        int hits = Physics.OverlapSphereNonAlloc(center, radius, nearby,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
            if (nearby[i].TryGetComponent<T>(out _)) return true;
        return hits == nearby.Length;
    }

    bool TryDispatchGroup(SoldierAttack prefab, int size)
    {
        if (!prefab) return false;
        var capsule = prefab.GetComponent<CapsuleCollider>();
        float start = Random.Range(0f, 360f);
        for (int attempt = 0; attempt < 24; attempt++)
        {
            float distance = Random.Range(minDistance, Mathf.Max(minDistance, maxDistance));
            float spacing = 2f * capsule.radius + .35f;
            if (size > 1 && distance < spacing) continue;
            float step = size == 1 ? 0f : 2f * Mathf.Asin(spacing / (2f * distance)) * Mathf.Rad2Deg;
            // Reserve the entire arc before spawning anyone, so retries cannot split a group.
            int placed = 0;
            for (; placed < size; placed++)
            {
                float angle = start + attempt * 137.5f + (placed - (size - 1) * .5f) * step;
                Vector3 radial = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                if (!TryPosition(capsule, radial, distance, out groupPositions[placed])) break;
            }
            if (placed != size) continue;
            for (int i = 0; i < size; i++)
            {
                Vector3 facing = transform.position - groupPositions[i];
                facing.y = 0;
                Instantiate(prefab, groupPositions[i], Quaternion.LookRotation(facing)).Pursue(player);
            }
            return true;
        }
        return false;
    }

    bool TryPosition(CapsuleCollider capsule, Vector3 radial, float distance, out Vector3 position)
    {
        position = default;
        float half = capsule.height * .5f;
        float radius = capsule.radius;
        Vector3 above = transform.position + radial * distance + Vector3.up * 3;
        if (!Physics.Raycast(above, Vector3.down, out var ground, 12,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            !ground.collider.TryGetComponent<FallSurface>(out _)) return false;

        position = ground.point + Vector3.up * (half + .03f);
        if (HasNearby<SoldierAttack>(position, 3f)) return false;
        Vector3 axis = Vector3.up * (half - radius);
        if (Physics.CheckCapsule(position - axis, position + axis, radius,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        int count = Physics.CapsuleCastNonAlloc(position - axis, position + axis, radius,
            -radial, routeHits, Mathf.Max(0, distance - 1.2f),
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int j = 0; j < count; j++)
            if (!routeHits[j].collider.TryGetComponent<SoldierAttack>(out _)) return false;
        return count < routeHits.Length;
    }
}
