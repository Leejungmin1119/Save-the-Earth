using UnityEngine;

// Remains on a released object until it comes to rest, including after a bounce.
public sealed class TelekineticObject : MonoBehaviour
{
    Rigidbody body;
    WantedLevel thrower;
    public bool IsHeld { get; set; }

    public void SetThrower(WantedLevel player) => thrower = player;

    static bool IsProtected(GameObject target) =>
        target.TryGetComponent<SliceableBuilding>(out _) ||
        (target.TryGetComponent<NpcDamage>(out _) && !target.TryGetComponent<SoldierAttack>(out _));

    void Awake() => body = GetComponent<Rigidbody>();

    void OnCollisionEnter(Collision collision)
    {
        if (!IsHeld && thrower && (IsProtected(collision.gameObject) ||
            (IsProtected(gameObject) && !collision.collider.TryGetComponent<FallSurface>(out _))))
        {
            thrower.ReportAttack();
            CivilianBehaviour.Alarm(collision.GetContact(0).point);
            thrower = null; // A bounce is still part of the same throw.
        }
        if (collision.collider.TryGetComponent<FallSurface>(out _)) return;
        // If both bodies are affected, each handles its own damage once.
        var other = collision.gameObject.GetComponent<TelekineticObject>();
        int damage = IsHeld || (other && other.IsHeld) ? 2 : 5;
        if (TryGetComponent<Health>(out var self)) self.TakeDamage(damage);
        if (!other && collision.gameObject.TryGetComponent<Health>(out var target))
            target.TakeDamage(damage);
    }

    void FixedUpdate()
    {
        if (!body || (!IsHeld && body.IsSleeping())) Destroy(this);
    }
}
