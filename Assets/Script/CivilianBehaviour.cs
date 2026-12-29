using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Health))]
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public sealed partial class CivilianBehaviour : MonoBehaviour
{
    [SerializeField, Min(0)] float walkSpeed = 1.05f;
    [SerializeField, Min(0)] float runSpeed = 4.2f;
    [SerializeField, Min(1)] float alarmRadius = 14;
    [SerializeField, Min(1)] float fleeDuration = 5;
    [SerializeField, Min(1)] float wanderRadius = 5;

    static event System.Action<Vector3> Impact;
    public static void Alarm(Vector3 point) => Impact?.Invoke(point);
    Rigidbody body;
    Health health;
    Vector3 home, threat, direction;
    float fleeUntil, nextTurn;
    public bool Fleeing => Time.time < fleeUntil;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        health = GetComponent<Health>();
        home = body.position;
    }

    void OnEnable()
    {
        SliceableBuilding.Sliced += React;
        DragSlashSkill.CivilianSlashed += React;
        Impact += React;
    }

    void OnDisable()
    {
        SliceableBuilding.Sliced -= React;
        DragSlashSkill.CivilianSlashed -= React;
        Impact -= React;
    }

    void React(Vector3 point)
    {
        if ((point - body.position).sqrMagnitude > alarmRadius * alarmRadius) return;
        threat = point;
        fleeUntil = Time.time + fleeDuration;
        nextTurn = 0;
    }

    void FixedUpdate()
    {
        // Leave held, thrown and airborne bodies entirely to physics.
        if (health.CurrentHealth <= 0 || body.isKinematic || TryGetComponent<TelekineticObject>(out _) ||
            !Physics.Raycast(body.position, Vector3.down, 1.09f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return;

        if (Time.time >= nextTurn || !Clear(direction))
        {
            Vector3 desired = Fleeing ? body.position - threat : home - body.position;
            desired.y = 0;
            if (desired.sqrMagnitude < .01f || (!Fleeing && desired.sqrMagnitude < wanderRadius * wanderRadius))
                desired = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward;
            desired.Normalize();
            direction = Vector3.zero;
            for (int i = 0; i < 9; i++)
            {
                float turn = ((i+1)/2) * (i%2 == 0 ? 40f : -40f);
                var test = Quaternion.AngleAxis(turn, Vector3.up) * desired;
                if (!Clear(test)) continue;
                direction = test;
                break;
            }
            nextTurn = Time.time + (Fleeing ? .35f : Random.Range(1.2f, 3f));
        }

        if (direction != Vector3.zero) body.MoveRotation(Quaternion.LookRotation(direction));
        body.linearVelocity = direction * (Fleeing ? runSpeed : walkSpeed) + Vector3.up * body.linearVelocity.y;
    }

    bool Clear(Vector3 heading)
    {
        if (heading == Vector3.zero) return true;
        var p = body.position;
        return !Physics.CapsuleCast(p - Vector3.up * .48f, p + Vector3.up * .48f, .47f,
                   heading, .45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
               Physics.Raycast(p + heading, Vector3.down, out var ground, 1.25f,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
               ground.collider.TryGetComponent<FallSurface>(out _);
    }
}
