using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Apply suction after the civilian and police movement controllers.
[DefaultExecutionOrder(220)]
[DisallowMultipleComponent]
public sealed class BlackHoleSkill : MonoBehaviour
{
    [Header("Aim and gravity")]
    [SerializeField] Camera view;
    [SerializeField, Min(2)] float aimDistance = 23;
    [SerializeField, Min(2)] float emptyDistance = 14;
    [SerializeField, Min(.1f)] float pullRadius = 7.5f;
    [SerializeField, Min(.1f)] float edgeSpeed = 20f;
    [SerializeField, Min(.1f)] float centerSpeed = 40f;
    [SerializeField, Min(.05f)] float coreRadius = 1.35f;
    [Header("Timing and damage")]
    [SerializeField, Min(.1f)] float lifetime = 7;
    [SerializeField, InspectorName("Rank 1 Cooldown"), Min(.1f)] float cooldown = 10;
    [SerializeField, Min(.1f)] float rank2Cooldown = 8;
    [SerializeField, Min(.1f)] float rank3Cooldown = 6;
    [SerializeField, Min(.05f)] float tickInterval = 1;
    [Header("Explosion damage (edge, center)")]
    [SerializeField, Min(.1f)] float explosionRadius = 50f;
    [SerializeField] Vector2Int rank1Damage = new(10, 30);
    [SerializeField] Vector2Int rank2Damage = new(20, 40);
    [SerializeField] Vector2Int rank3Damage = new(40, 60);
    [SerializeField, Min(.1f)] float waveDuration = 1.2f;
    [Header("Tick damage and healing per target inside core")]
    [SerializeField, Min(0)] int rank1Heal = 5;
    [SerializeField, Min(0)] int rank2Heal = 8;
    [SerializeField, Min(0)] int rank3Heal = 15;
    [Header("Presentation")]
    [SerializeField] Text countdown;
    [SerializeField] SkillSlot slot;
    [SerializeField] Material vortex;
    [SerializeField] AudioClip suction, burst;
    [SerializeField, Range(0, 1)] float volume = .6f;

    // Each overlapping cast owns its own timers, targets, material and audio.
    sealed class Hole
    {
        public readonly Dictionary<Health, float> ticks = new();
        public readonly HashSet<Health> absorbed = new();
        public readonly HashSet<Rigidbody> captured = new();
        public Transform disc;
        public Transform wave;
        public float meshRadius;
        public Material visual, shell;
        public AudioSource sound;
        public float started, flashAt;
        public int tickAmount;
        public Vector2Int damageRange;
        public bool active, reported;

        public void ResetTargets()
        {
            active = false;
            absorbed.Clear();
            captured.Clear();
            ticks.Clear();
        }
    }

    readonly List<Hole> holes = new(2);
    readonly HashSet<Health> seen = new();
    Collider[] nearby = new Collider[32];
    Health player;
    WantedLevel wanted;
    PlayerProgression progression;
    float readyAt, castCooldown = 1f;
    public bool CanCast => isActiveAndEnabled && Time.time >= readyAt &&
        (!progression || progression.Rank(2) > 0);
    public float Radius => pullRadius;
    int displayed = -1;

    void Awake()
    {
        player = GetComponent<Health>();
        wanted = GetComponent<WantedLevel>();
        progression = GetComponent<PlayerProgression>();
    }

    Hole AcquireHole()
    {
        foreach (var existing in holes)
            if (!existing.disc.gameObject.activeSelf) return existing;

        var hole = new Hole();
        var effect = new GameObject("Black Hole");
        hole.disc = effect.transform;
        effect.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var renderer = effect.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        hole.visual = new Material(vortex);
        renderer.sharedMaterial = hole.visual;
        hole.sound = effect.AddComponent<AudioSource>();
        hole.sound.playOnAwake = false;
        hole.sound.spatialBlend = .25f;
        hole.sound.minDistance = 6;
        var wave = new GameObject("Gravity Wave");
        hole.wave = wave.transform;
        var sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        wave.AddComponent<MeshFilter>().sharedMesh = sphere;
        hole.meshRadius = sphere.bounds.extents.x;
        var shell = wave.AddComponent<MeshRenderer>();
        hole.shell = new Material(Resources.Load<Shader>("SkillAimPreview"));
        hole.shell.SetFloat("_Magic", -2);
        shell.sharedMaterial = hole.shell;
        shell.shadowCastingMode = ShadowCastingMode.Off;
        shell.receiveShadows = false;
        holes.Add(hole);
        return hole;
    }

    void Update()
    {
        float now = Time.time;
        foreach (var hole in holes)
            if (hole.disc.gameObject.activeSelf) UpdateHole(hole, now);

        float remaining = Mathf.Max(0, readyAt - now);
        slot.SetCooldown(remaining / castCooldown);
        int seconds = Mathf.CeilToInt(remaining);
        if (displayed != seconds)
        {
            displayed = seconds;
            countdown.text = seconds == 0 ? "" : seconds.ToString();
        }
    }

    void UpdateHole(Hole hole, float now)
    {
        if (hole.active && now >= hole.started + lifetime) Explode(hole, now);
        float progress = Mathf.Clamp01((now - hole.started) / lifetime);
        float flash = hole.active ? 0 : Mathf.Clamp((now - hole.flashAt) / waveDuration, .001f, 1f);
        hole.visual.SetFloat("_Phase", progress);
        hole.visual.SetFloat("_Flash", flash);
        hole.shell.SetFloat("_Charge", progress);
        hole.shell.SetFloat("_Burst", flash);
        float radius = hole.active
            ? Mathf.Lerp(pullRadius, coreRadius, progress * (.5f + .5f * progress))
            : Mathf.Lerp(coreRadius, explosionRadius, flash * (2f - flash));
        hole.disc.localScale = Vector3.one * (4f * (hole.active
            ? coreRadius * Mathf.Lerp(.12f, 1f, progress) : Mathf.Min(radius, 9f)));
        hole.wave.localScale = Vector3.one * (radius / hole.meshRadius);
        if (flash >= 1f) hole.wave.gameObject.SetActive(false);
        hole.sound.pitch = Time.timeScale * (hole.active ? suction.length / lifetime : 1);
        if (!hole.active && flash >= 1 && !hole.sound.isPlaying) hole.disc.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        foreach (var hole in holes)
            if (hole.disc.gameObject.activeSelf) hole.disc.rotation = view.transform.rotation;
    }

    public Vector3 AimPoint()
    {
        var ray = new Ray(view.transform.position, view.transform.forward);
        float distance = Mathf.Min(aimDistance, emptyDistance);
        if (Physics.Raycast(ray, out var hit, aimDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(1.7f, hit.distance - .65f);
        return ray.GetPoint(distance);
    }

    public void CastAt(Vector3 point)
    {
        if (!CanCast || player.CurrentHealth <= 0) return;
        float now = Time.time;
        int rank = progression ? progression.Rank(2) : 1;
        castCooldown = rank switch { 3 => rank3Cooldown, 2 => rank2Cooldown, _ => cooldown };
        readyAt = now + castCooldown;
        var hole = AcquireHole();
        hole.disc.position = point;
        hole.wave.position = point;
        hole.wave.localScale = Vector3.one * (pullRadius / hole.meshRadius);
        hole.wave.gameObject.SetActive(true);
        hole.tickAmount = rank switch { 3 => rank3Heal, 2 => rank2Heal, _ => rank1Heal };
        hole.damageRange = rank switch { 3 => rank3Damage, 2 => rank2Damage, _ => rank1Damage };
        hole.started = now;
        hole.active = true;
        hole.reported = false;
        hole.disc.gameObject.SetActive(true);
        UpdateHole(hole, now);
        hole.sound.clip = suction;
        hole.sound.volume = volume * .72f;
        hole.sound.pitch = Time.timeScale * suction.length / lifetime;
        hole.sound.Play();
    }

    void FixedUpdate()
    {
        foreach (var hole in holes)
            if (hole.active && Time.time < hole.started + lifetime) Pull(hole);
    }

    int FindNearby(Vector3 center, float radius)
    {
        while (true)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, nearby,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count < nearby.Length) return count;
            System.Array.Resize(ref nearby, nearby.Length * 2);
        }
    }

    // Vehicles check this before steering or firing, even on the first physics step.
    public bool IsCaptured(Rigidbody body)
    {
        foreach (var hole in holes)
        {
            if (!hole.active) continue;
            if (hole.captured.Contains(body)) return true;
            if ((hole.disc.position - body.position).sqrMagnitude <= pullRadius * pullRadius)
            {
                hole.captured.Add(body);
                return true;
            }
        }
        return false;
    }

    public void ReleaseCapture(Rigidbody body)
    {
        foreach (var hole in holes) hole.captured.Remove(body);
    }

    void Pull(Hole hole)
    {
        int count = FindNearby(hole.disc.position, pullRadius);
        seen.Clear();
        int healing = 0;
        for (int i = 0; i < count; i++)
        {
            var collider = nearby[i];
            var body = collider.attachedRigidbody;
            Vector3 point = body ? body.position : collider.transform.position;
            if ((hole.disc.position - point).sqrMagnitude > pullRadius * pullRadius) continue;
            if (body && body.TryGetComponent<TelekineticObject>(out var tk) && tk.IsHeld) continue;
            if (collider.TryGetComponent<SliceableBuilding>(out var building))
            {
                if (building.BuildingSize == SliceableBuilding.Size.Medium)
                    hole.captured.Add(building.MakeDynamic());
                continue;
            }
            if (!body || !body.TryGetComponent<NpcDamage>(out _)) continue;
            if (TelekineticObject.IsVehicle(body.gameObject)) hole.captured.Add(body);
            else healing += PullTarget(hole, body);
        }

        // A contact impulse can push a captive outside the initial overlap sphere.
        foreach (var body in hole.captured)
            if (body && body.gameObject.activeInHierarchy) healing += PullTarget(hole, body);
        if (healing > 0) player.Heal(healing);
        foreach (var hp in hole.absorbed)
            if (!seen.Contains(hp)) hole.ticks.Remove(hp);
    }

    int PullTarget(Hole hole, Rigidbody body)
    {
        if (!body.TryGetComponent<Health>(out var hp) || hp.CurrentHealth <= 0 || !seen.Add(hp)) return 0;
        Vector3 offset = hole.disc.position - body.position;
        // Both holes tick independently, but only the nearer one controls motion.
        if (NearestHole(body) == hole)
        {
            float distance = offset.magnitude;
            float speed = Mathf.Lerp(Mathf.Max(centerSpeed, edgeSpeed), edgeSpeed, distance / pullRadius);
            Vector3 step = Vector3.ClampMagnitude(offset, speed * Time.fixedDeltaTime);
            if (body.isKinematic) body.MovePosition(body.position + step);
            else
            {
                Vector3 gravity = body.useGravity ? Physics.gravity : Vector3.zero;
                body.linearVelocity = step / Time.fixedDeltaTime - gravity * Time.fixedDeltaTime;
            }
        }
        // Scenery is movable but does not grant NPC healing.
        if (!body.TryGetComponent<NpcDamage>(out _)) return 0;
        hole.absorbed.Add(hp);
        int healing = 0;
        if (!hole.ticks.TryGetValue(hp, out float next)) next = Time.time + tickInterval;
        while (Time.time >= next && hp.CurrentHealth > 0)
        {
            Damage(hole, hp, hole.tickAmount);
            if (offset.sqrMagnitude <= coreRadius * coreRadius) healing += hole.tickAmount;
            next += tickInterval;
        }
        hole.ticks[hp] = next;
        return healing;
    }

    Hole NearestHole(Rigidbody body)
    {
        Hole closest = null;
        float best = float.PositiveInfinity;
        foreach (var candidate in holes)
        {
            if (!candidate.active || Time.time >= candidate.started + lifetime) continue;
            float distance = (candidate.disc.position - body.position).sqrMagnitude;
            if (distance > pullRadius * pullRadius && !candidate.captured.Contains(body)) continue;
            if (distance >= best) continue;
            best = distance;
            closest = candidate;
        }
        return closest;
    }

    void Damage(Hole hole, Health hp, int amount)
    {
        if (!hp || hp.CurrentHealth <= 0) return;
        if (!hole.reported && hp.TryGetComponent<CivilianBehaviour>(out _))
        {
            hole.reported = true;
            wanted.ReportAttack();
            CivilianBehaviour.Alarm(hp.transform.position);
        }
        hp.TakeDamage(amount);
    }

    void Explode(Hole hole, float now)
    {
        hole.flashAt = now;
        Vector3 center = hole.disc.position;
        int count = FindNearby(center, explosionRadius);
        seen.Clear();
        for (int i = 0; i < count; i++)
        {
            var body = nearby[i].attachedRigidbody;
            if (!body || !body.TryGetComponent<NpcDamage>(out _) ||
                !body.TryGetComponent<Health>(out var hp) || !seen.Add(hp)) continue;
            float distance = Vector3.Distance(center, body.position);
            if (distance > explosionRadius) continue;
            float damage = Mathf.Lerp(hole.damageRange.y, hole.damageRange.x, distance / explosionRadius);
            Damage(hole, hp, Mathf.RoundToInt(damage));
        }
        hole.ResetTargets();
        hole.sound.clip = burst;
        hole.sound.volume = volume;
        hole.sound.pitch = Time.timeScale;
        hole.sound.Play();
    }

    void OnDisable()
    {
        seen.Clear();
        foreach (var hole in holes)
        {
            hole.ResetTargets();
            if (hole.disc) hole.disc.gameObject.SetActive(false);
            if (hole.wave) hole.wave.gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        foreach (var hole in holes)
        {
            if (hole.shell) Destroy(hole.shell);
            if (hole.wave) Destroy(hole.wave.gameObject);
            if (hole.disc) Destroy(hole.disc.gameObject);
            if (hole.visual) Destroy(hole.visual);
        }
    }
}
