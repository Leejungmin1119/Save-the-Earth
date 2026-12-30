using UnityEngine;

public sealed class GuidedMissile : MonoBehaviour
{
    [SerializeField, Min(1)] float maxSpeed = 40f;
    [SerializeField, Min(.1f)] float acceleration = 40f;
    [SerializeField, Min(1)] float turnRate = 90f;
    [SerializeField, Min(.1f)] float lifetime = 8f;
    [SerializeField, Min(1)] int directDamage = 150;
    [SerializeField, Min(0)] int splashDamage = 100;
    [SerializeField, Min(0)] float blastRadius = 5f;

    Health player;
    CharacterController target;
    float speed;

    public void Launch(Health owner)
    {
        player = owner;
        target = owner.GetComponent<CharacterController>();
        Destroy(gameObject, lifetime);
    }

    void FixedUpdate()
    {
        if (!player || player.CurrentHealth <= 0)
        {
            Destroy(gameObject);
            return;
        }

        float dt = Time.fixedDeltaTime;
        Vector3 start = transform.position;
        Vector3 toward = target.bounds.center - start;
        if (toward.sqrMagnitude > .0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(toward), turnRate * dt);

        speed = Mathf.MoveTowards(speed, maxSpeed, acceleration * dt);
        Vector3 end = start + transform.forward * (speed * dt);
        if (!Physics.Linecast(start, end, out var hit, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            transform.position = end;
            return;
        }

        if (hit.collider == target) player.TakeDamage(directDamage);
        else if (Vector3.Distance(hit.point, target.ClosestPoint(hit.point)) <= blastRadius)
            player.TakeDamage(splashDamage);
        enabled = false;
        Destroy(gameObject);
    }
}
