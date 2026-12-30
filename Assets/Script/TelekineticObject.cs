using UnityEngine;

// Remains on a released object until it comes to rest, including after a bounce.
public sealed class TelekineticObject : MonoBehaviour
{
    Rigidbody body;
    WantedLevel thrower;
    bool vehicle, medium, fighter;
    int heldDamage, impactDamage;
    int missDamage, mediumNpcDamage, smallNpcDamage;
    bool pendingImpact;
    float recoverAt;
    public bool IsHeld { get; private set; }
    public bool InFlight { get; private set; }

    public static bool IsVehicle(GameObject target) =>
        target.TryGetComponent<PoliceFighter>(out _) ||
        target.TryGetComponent<PoliceHelicopter>(out _) ||
        target.TryGetComponent<PoliceTank>(out _);

    public void Grab(int heldAmount, int thrownAmount, int missAmount, int mediumAmount, int smallAmount)
    {
        ResolveMiss();
        vehicle = IsVehicle(gameObject);
        fighter = TryGetComponent<PoliceFighter>(out _);
        medium = vehicle || (TryGetComponent<SliceableBuilding>(out var building) &&
            building.BuildingSize == SliceableBuilding.Size.Medium);
        heldDamage = heldAmount;
        impactDamage = thrownAmount;
        missDamage = missAmount;
        mediumNpcDamage = mediumAmount;
        smallNpcDamage = smallAmount;
        thrower = null;
        IsHeld = true;
        InFlight = false;
        if (fighter) body.isKinematic = false;
    }

    public void Release(WantedLevel player)
    {
        IsHeld = false;
        thrower = player;
        InFlight = player != null;
        pendingImpact = medium && InFlight;
        // Give thrown vehicles time to travel before their movement AI takes over.
        recoverAt = Time.time + 1.5f;
        if (vehicle && !InFlight) ResumeVehicle();
    }

    void ResumeVehicle()
    {
        ResolveMiss();
        InFlight = false;
        thrower = null;
        if (fighter) body.isKinematic = true;
    }

    void ResolveMiss()
    {
        if (!pendingImpact) return;
        pendingImpact = false;
        if (TryGetComponent<Health>(out var health)) health.TakeDamage(missDamage);
    }

    // A thrown medium body and an NPC take damage according to their own sizes.
    int ContactDamage(GameObject hit, bool self, int fallback)
    {
        if (!medium) return fallback;
        if (hit.TryGetComponent<SliceableBuilding>(out _))
            return IsHeld ? heldDamage : InFlight ? impactDamage : fallback;
        if (!InFlight || !hit.TryGetComponent<NpcDamage>(out _)) return fallback;
        return self || IsVehicle(hit) ? mediumNpcDamage : smallNpcDamage;
    }

    static bool IsProtected(GameObject target) =>
        target.TryGetComponent<SliceableBuilding>(out _) ||
        target.TryGetComponent<CivilianBehaviour>(out _);

    void Awake() => body = GetComponent<Rigidbody>();

    void OnCollisionEnter(Collision collision)
    {
        if (vehicle && !IsHeld && !InFlight) return;
        if (!IsHeld && thrower && (IsProtected(collision.gameObject) ||
            (IsProtected(gameObject) && !collision.collider.TryGetComponent<FallSurface>(out _))))
        {
            thrower.ReportAttack();
            CivilianBehaviour.Alarm(collision.GetContact(0).point);
            thrower = null; // A bounce is still part of the same throw.
        }
        if (collision.collider.TryGetComponent<FallSurface>(out _))
        {
            if (vehicle && InFlight) recoverAt = Time.fixedTime;
            return;
        }
        pendingImpact = false;
        // Both callbacks use the same impact strength and each damages its own body.
        var other = collision.gameObject.GetComponent<TelekineticObject>();
        int fallback = IsHeld || (other && other.IsHeld) ? 2 : 5;
        int damage = ContactDamage(collision.gameObject, true, fallback);
        if (other) damage = Mathf.Max(damage, other.ContactDamage(gameObject, false, fallback));
        if (TryGetComponent<Health>(out var self)) self.TakeDamage(damage);
        if ((!other || (other.vehicle && !other.IsHeld && !other.InFlight)) &&
            collision.gameObject.TryGetComponent<Health>(out var target))
            target.TakeDamage(ContactDamage(collision.gameObject, false, fallback));
        // Keep the throw state through the other body's collision callback.
        if (vehicle && InFlight) recoverAt = Time.fixedTime;
    }

    void FixedUpdate()
    {
        if (vehicle && InFlight && Time.time >= recoverAt) ResumeVehicle();
        if (!body || (!IsHeld && (vehicle ? !InFlight : body.IsSleeping())))
        {
            ResolveMiss();
            Destroy(this);
        }
    }
}
