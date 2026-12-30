using UnityEngine;

[RequireComponent(typeof(Health), typeof(Rigidbody))]
[DefaultExecutionOrder(150)]
[DisallowMultipleComponent]
public sealed class SoldierAttack : MonoBehaviour
{
    [SerializeField, Min(0f)] float attackRange = 1.5f;
    [SerializeField, Min(1)] int attackDamage = 20;
    [SerializeField, Min(.01f)] float castTime = 1f;
    [SerializeField, Min(0f)] float detectionRange = 20f;
    [SerializeField, Min(0f)] float chaseSpeed = 3.5f;

    Rigidbody body;
    PolicePistol pistol;
    public bool HasPistol => pistol != null;
    Health health;
    Health player;
    bool alerted;
    bool moving;
    TelekineticObject telekinesis;
    bool held;
    float hitAt;

    public bool IsCasting { get; private set; }

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        pistol = GetComponent<PolicePistol>();
        health = GetComponent<Health>();
    }

    void Start()
    {
        var movement = FindAnyObjectByType<PlayerMovement>();
        if (!player && movement) player = movement.GetComponent<Health>();
    }

    // Dispatched soldiers already know the offender, even beyond detectionRange.
    public void Pursue(Health target)
    {
        player = target;
        alerted = true;
    }

    void OnEnable()
    {
        health.Damaged += Interrupt;
        SliceableBuilding.Sliced += DetectAttack;
        DragSlashSkill.CivilianSlashed += DetectAttack;
    }

    void OnDisable()
    {
        health.Damaged -= Interrupt;
        SliceableBuilding.Sliced -= DetectAttack;
        DragSlashSkill.CivilianSlashed -= DetectAttack;
        StopChaseMovement();
        alerted = false;
        Interrupt();
    }

    bool CanEngage => health.CurrentHealth > 0 && player && player.isActiveAndEnabled &&
        player.CurrentHealth > 0;

    void DetectAttack(Vector3 hit)
    {
        if (CanEngage && (hit - body.position).sqrMagnitude <= detectionRange * detectionRange)
            alerted = true;
    }

    void FixedUpdate()
    {
        // A thrown soldier keeps its momentum until TelekineticObject expires at rest.
        if (!alerted || held || telekinesis || body.isKinematic) return;
        if (!CanEngage)
        {
            StopChaseMovement();
            return;
        }

        Vector3 offset = player.transform.position - body.position;
        var facing = new Vector3(offset.x, 0, offset.z);
        if (facing.sqrMagnitude > .001f)
            body.MoveRotation(Quaternion.LookRotation(facing));
        if (offset.sqrMagnitude <= attackRange * attackRange &&
            (!pistol || pistol.ClearShot(player.transform, out _)))
        {
            StopChaseMovement();
            return;
        }
        offset.y = 0f;
        if (pistol) offset = pistol.Steer(body.position, offset);
        Vector3 velocity = Vector3.ClampMagnitude(offset / Time.fixedDeltaTime, chaseSpeed);
        velocity.y = body.linearVelocity.y;
        body.linearVelocity = velocity;
        moving = true;
    }

    void StopChaseMovement()
    {
        if (!moving) return;
        moving = false;
        if (body && !body.isKinematic) body.linearVelocity = Vector3.up * body.linearVelocity.y;
    }

    // Resolve after the player's movement and telekinesis input for this frame.
    void LateUpdate()
    {
        if (held || !CanEngage || (pistol && (!alerted || telekinesis)) ||
            (player.transform.position - transform.position).sqrMagnitude > attackRange * attackRange)
        {
            Interrupt();
            return;
        }
        Vector3 impact = default;
        if (pistol && !pistol.ClearShot(player.transform, out impact))
        {
            Interrupt();
            return;
        }
        if (!IsCasting)
        {
            IsCasting = true;
            hitAt = Time.time + castTime;
        }
        else if (Time.time >= hitAt && (!pistol || pistol.TryFire(impact)))
        {
            if (!pistol) IsCasting = false;
            player.TakeDamage(attackDamage);
        }
    }

    public void SetHeld(bool value)
    {
        held = value;
        if (held)
        {
            moving = false;
            telekinesis = GetComponent<TelekineticObject>();
            Interrupt();
        }
    }

    public void Interrupt() => IsCasting = false;

    void OnCollisionEnter(Collision collision)
    {
        if (collision.rigidbody && collision.rigidbody.TryGetComponent<TelekineticObject>(out _))
            Interrupt();
    }
}
