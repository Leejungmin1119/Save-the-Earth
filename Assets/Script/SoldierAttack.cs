using UnityEngine;

[RequireComponent(typeof(Health), typeof(Rigidbody))]
[DefaultExecutionOrder(150)]
[DisallowMultipleComponent]
public sealed class SoldierAttack : MonoBehaviour
{
    [SerializeField, Min(0f)] float attackRange = 1.5f;
    [SerializeField, Min(1)] int attackDamage = 20;
    [SerializeField, Min(.01f)] float castTime = 1f;

    Health health;
    Health player;
    bool held;
    float hitAt;

    public bool IsCasting { get; private set; }

    void Awake() => health = GetComponent<Health>();

    void Start()
    {
        var movement = FindAnyObjectByType<PlayerMovement>();
        if (movement) player = movement.GetComponent<Health>();
    }

    void OnEnable() => health.Damaged += Interrupt;

    void OnDisable()
    {
        health.Damaged -= Interrupt;
        Interrupt();
    }

    // Resolve after the player's movement and telekinesis input for this frame.
    void LateUpdate()
    {
        if (held || health.CurrentHealth == 0 || !player || !player.isActiveAndEnabled ||
            player.CurrentHealth == 0 ||
            (player.transform.position - transform.position).sqrMagnitude > attackRange * attackRange)
        {
            Interrupt();
            return;
        }
        if (!IsCasting)
        {
            IsCasting = true;
            hitAt = Time.time + castTime;
        }
        else if (Time.time >= hitAt)
        {
            IsCasting = false;
            player.TakeDamage(attackDamage);
        }
    }

    public void SetHeld(bool value)
    {
        held = value;
        if (held) Interrupt();
    }

    public void Interrupt() => IsCasting = false;

    void OnCollisionEnter(Collision collision)
    {
        if (collision.rigidbody && collision.rigidbody.TryGetComponent<TelekineticObject>(out _))
            Interrupt();
    }
}
