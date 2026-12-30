using UnityEngine;

[RequireComponent(typeof(NpcDamage))]
public sealed class PoliceFighter : MonoBehaviour
{
    [Header("Flight")]
    [SerializeField, Min(1)] float speed = 50f;
    [SerializeField, Min(5)] float altitude = 24f;
    [SerializeField, Min(10)] float spawnDistance = 300f;
    [SerializeField, Min(10)] float turnDistance = 300f;
    [SerializeField, Min(5)] float turnRadius = 38f;
    [SerializeField, Min(1)] float rollSpeed = 200f;
    [Header("Missile")]
    [SerializeField] Transform launchPoint;
    [SerializeField] GuidedMissile missilePrefab;
    [SerializeField, Min(1)] float launchRange = 60f;

    enum Phase { Approach, FlyPast, Turn }
    Phase phase;
    Rigidbody body;
    Health player;
    BlackHoleSkill gravity;
    Vector3 course;
    float bank;
    float flightHeight;

    public void BeginPass(Health owner, Vector3 direction)
    {
        player = owner;
        gravity = owner.GetComponent<BlackHoleSkill>();
        body = GetComponent<Rigidbody>();
        course = direction.normalized;
        float horizontal = Mathf.Sqrt(Mathf.Max(1, spawnDistance * spawnDistance - altitude * altitude));
        body.position = player.transform.position + Vector3.up * altitude - course * horizontal;
        flightHeight = body.position.y;
        body.rotation = Quaternion.LookRotation(course);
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
        float dt = Time.fixedDeltaTime;
        float step = speed * dt;
        Vector3 offset = player.transform.position - body.position;
        Vector3 flat = Vector3.ProjectOnPlane(offset, Vector3.up);
        float desiredBank = 0;
        if (phase == Phase.Approach)
        {
            if (flat.sqrMagnitude > .01f) course = flat.normalized;
            if (offset.magnitude <= launchRange || flat.magnitude <= step)
            {
                Vector3 origin = launchPoint.position;
                var missile = Instantiate(missilePrefab, origin,
                    Quaternion.LookRotation(player.transform.position - origin));
                missile.Launch(player);
                phase = Phase.FlyPast;
            }
        }
        if (tk && tk.InFlight) return;
        // Keep the attack heading until the player is behind the aircraft.
        if (phase == Phase.FlyPast && Vector3.Dot(course, flat) < 0 && offset.magnitude >= turnDistance)
            phase = Phase.Turn;

        if (phase == Phase.Turn)
        {
            float degrees = step / turnRadius * Mathf.Rad2Deg;
            float remaining = Mathf.Repeat(Vector3.SignedAngle(course, flat, Vector3.up), 360f);
            if (remaining <= degrees || remaining >= 360f - degrees)
            {
                course = flat.normalized;
                phase = Phase.Approach;
            }
            else
            {
                course = Quaternion.AngleAxis(degrees, Vector3.up) * course;
                desiredBank = -Mathf.Min(90f, remaining / degrees * dt * rollSpeed);
            }
        }
        bank = Mathf.MoveTowards(bank, desiredBank, rollSpeed * dt);
        body.MoveRotation(Quaternion.LookRotation(course) * Quaternion.Euler(0, 0, bank));
        var next = body.position + course * step;
        next.y = Mathf.MoveTowards(next.y, flightHeight, step);
        body.MovePosition(next);
    }
}
