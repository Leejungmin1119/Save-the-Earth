using UnityEngine;

[RequireComponent(typeof(NpcDamage))]
public sealed class PoliceTank : MonoBehaviour
{
    [Header("Pursuit")]
    [SerializeField, Min(.1f)] float speed = 8f;
    [SerializeField, Min(.01f)] float velocityResponse = 3f;
    [SerializeField, Min(0)] float stopDistance = 13f;
    [SerializeField, Min(0)] float firingRange = 15f;
    [SerializeField, Min(0)] float pursuitDelay = 5f;
    [Header("Cannon")]
    [SerializeField] Transform turret;
    [SerializeField] Transform gun;
    [SerializeField] Transform muzzle;
    [SerializeField] TankShell shellPrefab;
    [SerializeField, Min(.01f)] float shotInterval = 8f;
    [SerializeField, Min(.1f)] float shellSpeed = 20f;
    [SerializeField, Min(1)] int directDamage = 40;
    [SerializeField, Min(0)] int splashDamage = 20;
    [SerializeField, Min(0)] float blastRadius = 3f;

    Rigidbody body;
    Health player;
    BlackHoleSkill gravity;
    CharacterController target;
    bool stationed;
    float resumeAt = -1f;
    float nextShot;

    public void Pursue(Health owner)
    {
        player = owner;
        gravity = owner.GetComponent<BlackHoleSkill>();
        target = owner.GetComponent<CharacterController>();
        body = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        if (!player || player.CurrentHealth <= 0)
        {
            Destroy(gameObject);
            return;
        }

        if (TryGetComponent<TelekineticObject>(out var tk) && tk.IsHeld) return;
        if (gravity && gravity.IsCaptured(body)) return;
        Vector3 offset = target.bounds.center - body.position;
        offset.y = 0;
        float distance = offset.magnitude;
        float now = Time.fixedTime;
        bool inRange = distance <= Mathf.Max(stopDistance, firingRange);
        if (distance <= stopDistance) stationed = true;
        if (inRange) resumeAt = -1f;
        else if (stationed)
        {
            if (resumeAt < 0) resumeAt = now + pursuitDelay;
            if (now >= resumeAt) stationed = false;
        }

        Vector3 desired = stationed ? Vector3.zero : offset.normalized * speed;
        desired.y = body.linearVelocity.y;
        Vector3 velocity = Vector3.Lerp(body.linearVelocity, desired,
            1f - Mathf.Exp(-velocityResponse * Time.fixedDeltaTime));
        bool stopped = velocity.x * velocity.x + velocity.z * velocity.z < .01f;
        if (stationed && stopped) velocity = Vector3.up * velocity.y;
        if (!tk || !tk.InFlight) body.linearVelocity = velocity;
        if (!stationed && distance > .01f) body.MoveRotation(Quaternion.LookRotation(offset));
        if (distance > .01f) turret.rotation = Quaternion.LookRotation(offset);
        gun.rotation = Quaternion.LookRotation(target.bounds.center - gun.position);

        // The firing deadline is independent of braking and pursuit.
        if (!stationed || !inRange || !stopped || now < nextShot) return;
        nextShot = now + shotInterval;
        var shell = Instantiate(shellPrefab, muzzle.position, gun.rotation);
        shell.Launch(gun.position, player, target, shellSpeed, directDamage, splashDamage, blastRadius);
    }
}
