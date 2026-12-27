using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public sealed class SliceableBuilding : MonoBehaviour
{
    CubeCut.Hull hull = CubeCut.InitialHull();
    Mesh remnant;

    public bool Slice(Plane plane, Camera camera, Vector2 from, Vector2 to, out Vector3 contactPoint)
    {
        if (!TakeTop(plane, camera, from, to, out var top, out var direction, out contactPoint)) return false;
        Drop(top, direction, camera.transform.position);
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
        if (!contact.Found) return false;
        contactPoint = contact.Point;

        // Keep the side containing the foot of the tower. For a vertical
        // cut through the base keep the larger foundation.
        float baseSide = offset - n.y;
        bool keepPlus = Mathf.Abs(baseSide) < .0001f ? plus.Volume >= minus.Volume : baseSide > 0;
        top = keepPlus ? minus : plus;
        hull = keepPlus ? plus : minus;
        direction = keepPlus ? -plane.normal : plane.normal;
        return true;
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
    }

    void OnDestroy()
    {
        if (remnant) Destroy(remnant);
    }
}
