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
    [SerializeField, Min(2)] float aimDistance = 18;
    [SerializeField, Min(2)] float emptyDistance = 9;
    [SerializeField, Min(.1f)] float pullRadius = 7.5f;
    [SerializeField, Min(.1f)] float pullSpeed = 6;
    [SerializeField, Min(.05f)] float coreRadius = 1.35f;
    [Header("Timing and damage")]
    [SerializeField, Min(.1f)] float lifetime = 7;
    [SerializeField, Min(.1f)] float cooldown = 10;
    [SerializeField, Min(.05f)] float tickInterval = 1;
    [SerializeField, Min(1)] int tickDamage = 5;
    [SerializeField, Min(1)] int explosionDamage = 100;
    [Header("Healing per target inside core per tick")]
    [SerializeField, Min(0)] int rank1Heal = 5;
    [SerializeField, Min(0)] int rank2Heal = 8;
    [SerializeField, Min(0)] int rank3Heal = 15;
    [Header("Presentation")]
    [SerializeField] Text countdown;
    [SerializeField] RectTransform shade;
    [SerializeField] Material vortex;
    [SerializeField] AudioClip suction, burst;
    [SerializeField, Range(0, 1)] float volume = .6f;

    readonly Dictionary<Health, (float next, float remainder)> ticks = new();
    readonly HashSet<Health> absorbed = new();
    readonly HashSet<Health> seen = new();
    Collider[] nearby = new Collider[32];
    Health player;
    WantedLevel wanted;
    PlayerProgression progression;
    float castMultiplier;
    int castHeal;
    public bool CanCast => isActiveAndEnabled && !active && Time.time >= readyAt &&
        (!progression || progression.Rank(2) > 0);
    public float Radius => pullRadius;
    Transform disc;
    Material visual;
    AudioSource sound;
    float started, readyAt, flashAt;
    int displayed = -1;
    bool active, reported;
    const float FlashDuration = .48f;

    void Awake()
    {
        player = GetComponent<Health>();
        wanted = GetComponent<WantedLevel>();
        progression = GetComponent<PlayerProgression>();
        var effect = new GameObject("Black Hole");
        disc = effect.transform;
        effect.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var renderer = effect.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        visual = new Material(vortex);
        renderer.sharedMaterial = visual;
        sound = effect.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = .25f;
        sound.minDistance = 6;
        effect.SetActive(false);
    }

    void Update()
    {
        float now = Time.time;

        if (active && now >= started + lifetime) Explode(now);
        float remaining = Mathf.Max(0, readyAt - now);
        shade.anchorMax = new Vector2(1, Mathf.Clamp01(remaining / cooldown));
        int seconds = Mathf.CeilToInt(remaining);
        if (displayed != seconds)
        {
            displayed = seconds;
            countdown.text = seconds == 0 ? "" : seconds.ToString();
        }
        if (!disc.gameObject.activeSelf) return;
        float progress = Mathf.Clamp01((now - started) / lifetime);
        float flash = active ? 0 : Mathf.Clamp01((now - flashAt) / FlashDuration);
        visual.SetFloat("_Phase", progress);
        visual.SetFloat("_Flash", flash);
        float radius = coreRadius * Mathf.Lerp(.12f, 1f, progress) * (1 + flash * 2);
        disc.localScale = Vector3.one * (radius * 4);
        sound.pitch = Time.timeScale * (active ? suction.length / lifetime : 1);
        if (!active && flash >= 1 && !sound.isPlaying) disc.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (disc.gameObject.activeSelf) disc.rotation = view.transform.rotation;
    }

    public Vector3 AimPoint()
    {
        var ray = view.ViewportPointToRay(new Vector3(.5f, .5f, 0));
        float distance = Mathf.Min(aimDistance, emptyDistance);
        if (Physics.Raycast(ray, out var hit, aimDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(1.7f, hit.distance - .65f);
        return ray.GetPoint(distance);
    }

    public void CastAt(Vector3 point)
    {
        if (!CanCast || player.CurrentHealth <= 0) return;
        float now = Time.time;
        disc.position = point;
        castMultiplier = progression ? progression.Multiplier(2) : 1f;
        int rank = progression ? progression.Rank(2) : 1;
        castHeal = rank switch { 3 => rank3Heal, 2 => rank2Heal, _ => rank1Heal };
        started = now;
        readyAt = now + Mathf.Max(lifetime, cooldown);
        active = true;
        reported = false;
        disc.gameObject.SetActive(true);
        sound.clip = suction;
        sound.volume = volume * .72f;
        sound.pitch = Time.timeScale * suction.length / lifetime;
        sound.Play();
    }

    void FixedUpdate()
    {
        if (!active || Time.time >= started + lifetime) return;
        int count;
        while (true)
        {
            count = Physics.OverlapSphereNonAlloc(disc.position, pullRadius, nearby,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count < nearby.Length) break;
            System.Array.Resize(ref nearby, nearby.Length * 2);
        }
        seen.Clear();
        int healing = 0;
        for (int i = 0; i < count; i++)
        {
            var body = nearby[i].attachedRigidbody;
            if (!body || body.isKinematic || !body.TryGetComponent<NpcDamage>(out _) ||
                !body.TryGetComponent<Health>(out var hp) || hp.CurrentHealth <= 0 ||
                (body.TryGetComponent<TelekineticObject>(out var tk) && tk.IsHeld)) continue;
            Vector3 offset = disc.position - body.position;
            if (offset.sqrMagnitude > pullRadius * pullRadius || !seen.Add(hp)) continue;
            body.linearVelocity = Vector3.ClampMagnitude(offset * 5, pullSpeed);
            absorbed.Add(hp);
            if (!ticks.TryGetValue(hp, out var tick)) tick = (Time.time + tickInterval, 0f);
            while (Time.time >= tick.next && hp.CurrentHealth > 0)
            {
                // Carry half points forward so two 7.5 damage ticks total 15.
                float exact = tickDamage * castMultiplier + tick.remainder;
                int amount = Mathf.FloorToInt(exact);
                Damage(hp, amount);
                if (offset.sqrMagnitude <= coreRadius * coreRadius) healing += castHeal;
                tick.remainder = exact - amount;
                tick.next += tickInterval;
            }
            ticks[hp] = tick;
        }
        if (healing > 0) player.Heal(healing);
        // Re-entry starts a fresh tick interval. Explosion eligibility lasts for the cast.
        foreach (var hp in absorbed)
            if (!seen.Contains(hp)) ticks.Remove(hp);
    }

    void Damage(Health hp, int amount)
    {
        if (!hp || hp.CurrentHealth <= 0) return;
        if (!reported && hp.TryGetComponent<CivilianBehaviour>(out _))
        {
            reported = true;
            wanted.ReportAttack();
            CivilianBehaviour.Alarm(hp.transform.position);
        }
        hp.TakeDamage(amount);
    }

    void Explode(float now)
    {
        active = false;
        flashAt = now;
        foreach (var hp in absorbed) Damage(hp, Mathf.RoundToInt(explosionDamage * castMultiplier));
        absorbed.Clear();
        seen.Clear();
        ticks.Clear();
        sound.clip = burst;
        sound.volume = volume;
        sound.pitch = Time.timeScale;
        sound.Play();
    }

    void OnDisable()
    {
        active = false;
        absorbed.Clear();
        seen.Clear();
        ticks.Clear();
        if (disc) disc.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (disc) Destroy(disc.gameObject);
        if (visual) Destroy(visual);
    }
}
