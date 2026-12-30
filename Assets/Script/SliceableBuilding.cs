using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
[RequireComponent(typeof(Health))]
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public sealed partial class SliceableBuilding : MonoBehaviour
{
    internal static event System.Action<Vector3> Sliced;
    public enum Size { Small, Medium, Large }
    [SerializeField] Size size = Size.Small;
    public Size BuildingSize => size;
    bool rewarded;
    Health health;

    public Rigidbody MakeDynamic()
    {
        if (TryGetComponent<Rigidbody>(out var body)) return body;
        GetComponent<MeshCollider>().convex = true;
        body = gameObject.AddComponent<Rigidbody>();
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        return body;
    }

    void Awake()
    {
        if (!TryGetComponent(out health)) health = gameObject.AddComponent<Health>();
    }

    void OnEnable() => health.Damaged += OnDamaged;
    void OnDisable() => health.Damaged -= OnDamaged;

    void OnDamaged()
    {
        var numbers = FindAnyObjectByType<DamageNumbers>();
        if (numbers) numbers.Show(GetComponent<Collider>(), health.LastDamage);
        if (health.CurrentHealth == 0) Destroy(gameObject);
    }

    CubeCut.Hull hull = CubeCut.InitialHull();
    Mesh remnant;
    List<CubeCut.Hull> cells;

    // Split at each screen-space bend first, so a segment's plane cannot
    // cut through another part of the stroke. Keep all cells in two meshes.
    public bool SlicePath(Camera camera, List<Vector2> points, out Vector3 contactPoint)
    {
        if (!SplitPath(transform, camera, points, cells ?? new List<CubeCut.Hull> { hull }, 1f,
            out var kept, out var top, out var direction, out contactPoint)) return false;
        cells = kept;
        hull = Combine(kept);
        Drop(top, direction, camera.transform.position);
        Sliced?.Invoke(contactPoint);
        return true;
    }

    internal static bool SplitPath(Transform transform, Camera camera, List<Vector2> points,
        List<CubeCut.Hull> pending, float halfHeight, out List<CubeCut.Hull> kept,
        out CubeCut.Hull top, out Vector3 direction, out Vector3 contactPoint)
    {
        kept = null;
        top = null;
        direction = default;
        contactPoint = default;
        Vector3 eye = camera.transform.position;
        Vector2 axis = (points[^1] - points[0]).normalized;
        Vector2 across = Vector2.Perpendicular(axis);
        Vector3 Ray(Vector2 p) => camera.ScreenPointToRay(p).direction;
        Vector3 Local(Vector3 normal) => transform.localToWorldMatrix.transpose.MultiplyVector(normal).normalized;
        Vector3 localEye = transform.InverseTransformPoint(eye) * 2;
        var positive = new List<CubeCut.Hull>();
        var negative = new List<CubeCut.Hull>();
        bool found = false;
        Vector3 hitNormal = default;
        float footSide = 0;
        float footX = Vector2.Dot((Vector2)camera.WorldToScreenPoint(
            transform.TransformPoint(Vector3.down * (.5f * halfHeight))) - points[0], axis);

        for (int i = 1; i < points.Count && pending.Count > 0; i++)
        {
            Vector2 a = points[i - 1], b = points[i];
            Vector3 normal = Vector3.Cross(Ray(a), Ray(b)).normalized;
            Vector3 n = Local(normal);
            float offset = -Vector3.Dot(n, localEye);
            Vector3 divider = Local(Vector3.Cross(Ray(b + across * 100), Ray(b)));
            float boundary = -Vector3.Dot(divider, localEye);
            bool last = i == points.Count - 1;
            if (i == 1 || Vector2.Dot(a - points[0], axis) <= footX)
                footSide = offset - n.y * halfHeight;
            var next = new List<CubeCut.Hull>();
            foreach (var cell in pending)
            {
                var piece = cell;
                if (!last)
                {
                    if (CubeCut.Clip(cell, divider, boundary, out var later, out var earlier, out _, true, halfHeight))
                    {
                        next.Add(later);
                        piece = earlier;
                    }
                    else if (OnPositiveSide(cell, divider, boundary))
                    {
                        next.Add(cell);
                        continue;
                    }
                }
                if (!CubeCut.Clip(piece, n, offset, out var plus, out var minus, out var ring, false, halfHeight))
                {
                    (OnPositiveSide(piece, n, offset) ? positive : negative).Add(piece);
                    continue;
                }
                positive.Add(plus);
                negative.Add(minus);
                if (!found && Contact(transform, ring, camera, a, b, out contactPoint))
                {
                    found = true;
                    hitNormal = normal;
                }
            }
            pending = next;
        }
        if (!found) return false;
        var front = Combine(positive);
        var back = Combine(negative);
        bool keepFront = Mathf.Abs(footSide) < .0001f ? front.Volume >= back.Volume : footSide > 0;
        kept = keepFront ? positive : negative;
        top = keepFront ? back : front;
        direction = keepFront ? -hitNormal : hitNormal;
        return true;
    }

    static bool OnPositiveSide(CubeCut.Hull cell, Vector3 normal, float offset)
    {
        float farthest = 0;
        foreach (var face in cell.polygons)
            foreach (var vertex in face)
            {
                float distance = Vector3.Dot(normal, vertex) + offset;
                if (Mathf.Abs(distance) > Mathf.Abs(farthest)) farthest = distance;
            }
        return farthest >= 0;
    }

    internal static CubeCut.Hull Combine(List<CubeCut.Hull> parts)
    {
        var result = new CubeCut.Hull();
        foreach (var part in parts)
            foreach (var face in part.polygons)
                if (!part.IsInternal(face)) result.Add(face);
        return result;
    }

    public bool Slice(Plane plane, Camera camera, Vector2 from, Vector2 to, out Vector3 contactPoint)
    {
        if (!TakeTop(plane, camera, from, to, out var top, out var direction, out contactPoint)) return false;
        Drop(top, direction, camera.transform.position);
        Sliced?.Invoke(contactPoint);
        return true;
    }

    bool TakeTop(Plane plane, Camera camera, Vector2 from, Vector2 to,
        out CubeCut.Hull top, out Vector3 direction, out Vector3 contactPoint)
    {
        contactPoint = default;
        top = null;
        direction = default;
        // A normal is a covector. Account for different tower widths and heights.
        Vector3 n = transform.localToWorldMatrix.transpose.MultiplyVector(plane.normal);
        float offset = plane.GetDistanceToPoint(transform.position) * 2 / n.magnitude;
        n.Normalize();
        if (!CubeCut.Clip(hull, n, offset, out var plus, out var minus, out var ring)) return false;

        if (!Contact(transform, ring, camera, from, to, out contactPoint)) return false;
        float baseSide = offset - n.y;
        bool keepPlus = Mathf.Abs(baseSide) < .0001f ? plus.Volume >= minus.Volume : baseSide > 0;
        top = keepPlus ? minus : plus;
        hull = keepPlus ? plus : minus;
        direction = keepPlus ? -plane.normal : plane.normal;
        return true;
    }

    static bool Contact(Transform transform, List<Vector3> ring, Camera camera, Vector2 from, Vector2 to, out Vector3 contactPoint)
    {
        var contact = new SwordWave.Contact(camera, from, to);
        var eye = camera.transform;
        float near = camera.nearClipPlane;
        for (int i = 0; i < ring.Count; i++)
        {
            Vector3 a = transform.TransformPoint(ring[i] * .5f);
            Vector3 b = transform.TransformPoint(ring[(i+1)%ring.Count] * .5f);
            float da = Vector3.Dot(a-eye.position, eye.forward) - near;
            float db = Vector3.Dot(b-eye.position, eye.forward) - near;
            if (da < 0 && db < 0) continue;
            if (da < 0) a = Vector3.Lerp(a,b,da/(da-db));
            if (db < 0) b = Vector3.Lerp(b,a,db/(db-da));
            contact.Include(a,b);
        }
        contactPoint = contact.Point;
        return contact.Found;
    }

    void Drop(CubeCut.Hull top, Vector3 direction, Vector3 eye)
    {
        var old = remnant;
        remnant = hull.Build();
        remnant.name = "Building base";
        GetComponent<MeshFilter>().sharedMesh = remnant;
        GetComponent<MeshCollider>().sharedMesh = remnant;
        if (old) Destroy(old);

        var section = new GameObject("Falling floors");
        section.transform.SetPositionAndRotation(transform.position, transform.rotation);
        section.transform.localScale = transform.lossyScale;
        var mesh = top.Build();
        mesh.name = section.name;
        section.AddComponent<MeshFilter>().sharedMesh = mesh;
        section.AddComponent<MeshRenderer>().sharedMaterial = GetComponent<MeshRenderer>().sharedMaterial;
        var collider = section.AddComponent<MeshCollider>();
        collider.convex = true;
        collider.sharedMesh = mesh;
        var body = section.AddComponent<Rigidbody>();
        Vector3 away = Vector3.ProjectOnPlane(transform.position-eye, Vector3.up).normalized;
        body.linearVelocity = away * 4 + direction * 2;
        body.angularVelocity = Vector3.Cross(Vector3.up, away) * 1.25f;
        Physics.IgnoreCollision(collider, GetComponent<MeshCollider>());
        Destroy(section, 5f);
        Destroy(mesh, 5f);
        if (!rewarded)
        {
            rewarded = true;
            var progression = FindAnyObjectByType<PlayerProgression>();
            if (progression) progression.RewardStructure(size);
        }
    }

    void OnDestroy()
    {
        if (remnant) Destroy(remnant);
    }
}
