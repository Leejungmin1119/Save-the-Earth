using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(PlayerMovement), typeof(CharacterController))]
public sealed class TeleportSkill : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField, Min(.1f)] float maxDistance = 10f;
    [SerializeField, Min(.1f)] float cooldown = 3f;
    [SerializeField, Min(.1f)] float markerRadius = .85f;
    [SerializeField] Text countdown;
    [SerializeField] RectTransform shade;

    CharacterController capsule;
    PlayerMovement movement;
    PlayerProgression progression;
    readonly Collider[] overlaps = new Collider[2];
    float readyAt;
    int displayed = -1;
    const int Layers = Physics.DefaultRaycastLayers;
    const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;

    public bool CanCast => isActiveAndEnabled && capsule.enabled && Time.time >= readyAt &&
        (!progression || progression.Rank(0) > 0);
    public float MarkerRadius => markerRadius;

    void Awake()
    {
        capsule = GetComponent<CharacterController>();
        movement = GetComponent<PlayerMovement>();
        progression = GetComponent<PlayerProgression>();
    }

    void LateUpdate()
    {
        float remaining = Mathf.Max(0, readyAt - Time.time);
        int seconds = Mathf.CeilToInt(remaining);
        if (seconds == 0 && displayed == 0) return;
        shade.anchorMax = new Vector2(1, Mathf.Clamp01(remaining / cooldown));
        if (seconds == displayed) return;
        countdown.text = seconds == 0 ? "" : seconds.ToString();
        displayed = seconds;
    }

    public bool TryAim(out Vector3 destination, out RaycastHit surface)
    {
        destination = default;
        surface = default;
        Vector3 origin = transform.position;
        Vector3 forward = transform.forward;
        float radius = capsule.radius;
        float half = capsule.height * .5f;
        float distance = maxDistance;
        float probeHeight = view.transform.position.y;
        Ray ray = view.ViewportPointToRay(new Vector3(.5f, .5f, 0));
        if (Physics.Raycast(ray, out var aim, maxDistance + capsule.height, Layers, Ignore))
        {
            float along = Vector3.Dot(aim.point - origin, forward);
            if (Vector3.Angle(aim.normal, Vector3.up) > capsule.slopeLimit)
                along -= radius + .05f;
            else
                probeHeight = aim.point.y + .1f;
            distance = Mathf.Min(distance, along);
        }

        Vector3 axis = Vector3.up * (half - radius);
        Vector3 center = capsule.bounds.center + Vector3.up * .03f;
        // Step back from an edge or occupied landing until the capsule fits.
        while (distance > .05f)
        {
            Vector3 probe = origin + forward * distance;
            float candidate = distance;
            distance -= .2f;
            probe.y = Mathf.Max(probeHeight, origin.y + .1f);
            if (!Physics.Raycast(probe, Vector3.down, out surface, maxDistance + half, Layers, Ignore)
                || Vector3.Angle(surface.normal, Vector3.up) > capsule.slopeLimit
                || surface.collider.GetComponentInParent<Health>()) continue;
            destination = surface.point + Vector3.up * (half + .01f) - capsule.center;
            float rise = destination.y - origin.y;
            float reach = Mathf.Sqrt(Mathf.Max(0, maxDistance * maxDistance - rise * rise));
            if (candidate > reach)
            {
                distance = reach;
                continue;
            }
            Vector3 end = destination + capsule.center;
            int count = Physics.OverlapCapsuleNonAlloc(end - axis, end + axis, radius, overlaps, Layers, Ignore);
            if (count > 1 || (count == 1 && overlaps[0] != capsule)) continue;

            // Check the entire horizontal path, including headroom above raised platforms.
            Vector3 start = center;
            start.y = Mathf.Max(center.y, end.y + .02f);
            if (Physics.CapsuleCast(start - axis, start + axis, radius, forward, out var block,
                candidate, Layers, Ignore) && block.collider != capsule)
            {
                distance = Mathf.Min(distance, block.distance - .05f);
                continue;
            }
            return true;
        }
        return false;
    }

    public void CastAt(Vector3 destination)
    {
        if (!CanCast) return;
        movement.TeleportTo(destination);
        readyAt = Time.time + cooldown;
    }
}
