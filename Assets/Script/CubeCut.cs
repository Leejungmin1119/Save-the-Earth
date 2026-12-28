using System.Collections.Generic;
using UnityEngine;

public sealed class CubeCut
{
    public GameObject Body { get; }
    Hull remaining = InitialHull();
    readonly float initialVolume;
    Mesh bodyMesh;

    public CubeCut(GameObject body)
    {
        Body = body;
        // Clip a convex stone so the rendered surface and every slice use the same hull.
        float phase = Random.value * Mathf.PI * 2;
        for (int i = 0; i < 44; i++)
        {
            float y = 1 - (2*i + 1) / 44f;
            float r = Mathf.Sqrt(1-y*y);
            float angle = phase + i * 2.399963f;
            var n = new Vector3(r*Mathf.Cos(angle), y, r*Mathf.Sin(angle));
            float radius = Random.Range(.80f, .96f) - .075f * Mathf.Abs(n.y);
            if (Cut(n, -radius, out _, out var inside, out _)) remaining = inside;
        }
        initialVolume = remaining.Volume;
        UpdateBody();
    }

    public void Dispose()
    {
        if (Body) Body.SetActive(false);
        if (bodyMesh) Object.Destroy(bodyMesh);
        Object.Destroy(Body);
    }

    // Counter-clockwise face loops as seen from outside.
    static readonly int[,] Faces = {
        {0,3,2,1}, {4,5,6,7}, {0,1,5,4},
        {3,7,6,2}, {0,4,7,3}, {1,2,6,5}
    };
    static readonly Vector3[] Corners = {
        new(-1,-1,-1), new(1,-1,-1), new(1,1,-1), new(-1,1,-1),
        new(-1,-1,1), new(1,-1,1), new(1,1,1), new(-1,1,1)
    };

    internal sealed class Hull
    {
        public readonly List<List<Vector3>> polygons = new();
        // Partition faces close convex cells for clipping but aren't exposed surfaces.
        readonly HashSet<List<Vector3>> internalFaces = new();
        public bool IsInternal(List<Vector3> face) => internalFaces.Contains(face);
        public float Volume { get; private set; }

        public void Add(List<Vector3> polygon, bool hidden = false)
        {
            if (polygon.Count < 3) return;
            polygons.Add(polygon);
            if (hidden) internalFaces.Add(polygon);
            // Signed tetrahedra in the original [-1,1] cube, normalized by its volume (8).
            for (int i = 2; i < polygon.Count; i++)
                Volume += Vector3.Dot(polygon[0], Vector3.Cross(polygon[i-1], polygon[i])) / 48f;
        }

        public Mesh Build()
        {
            Mesh mesh = new Mesh { name = "Meteor Rock" };
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            foreach (var polygon in polygons)
            {
                if (IsInternal(polygon)) continue;
                int start = vertices.Count;
                foreach (var p in polygon) vertices.Add(p * .5f);
                for (int i = 2; i < polygon.Count; i++)
                {
                    indices.Add(start);
                    indices.Add(start + i - 1);
                    indices.Add(start + i);
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }

    internal static Hull InitialHull()
    {
        var hull = new Hull();
        for (int face = 0; face < 6; face++)
        {
            var polygon = new List<Vector3>(4);
            for (int j = 0; j < 4; j++) polygon.Add(Corners[Faces[face,j]]);
            hull.Add(polygon);
        }
        return hull;
    }

    internal static Hull FromMesh(Mesh mesh)
    {
        var hull = new Hull();
        var vertices = mesh.vertices;
        var indices = mesh.triangles;
        for (int i = 0; i < indices.Length; i += 3)
        {
            // Hull.Build scales coordinates back into mesh space by one half.
            hull.Add(new List<Vector3>(3) {
                vertices[indices[i]] * 2, vertices[indices[i + 1]] * 2, vertices[indices[i + 2]] * 2
            });
        }
        return hull;
    }

    bool Cut(Vector3 n, float offset, out Hull positive, out Hull negative, out List<Vector3> ring)
        => Clip(remaining, n, offset, out positive, out negative, out ring);

    internal static bool Clip(Hull remaining, Vector3 n, float offset, out Hull positive,
        out Hull negative, out List<Vector3> ring, bool partition = false, float halfHeight = 1f)
    {
        ring = null;
        positive = negative = null;
        float extent = Mathf.Abs(n.x) + Mathf.Abs(n.y) * halfHeight + Mathf.Abs(n.z);
        if (Mathf.Abs(offset) >= extent - .001f) return false;

        positive = new Hull();
        negative = new Hull();
        ring = new List<Vector3>(6);
        float Distance(Vector3 p)
        {
            float d = Vector3.Dot(n, p) + offset;
            return Mathf.Abs(d) < .00001f ? 0 : d;
        }

        foreach (var face in remaining.polygons)
        {
            var front = new List<Vector3>(face.Count + 1);
            var back = new List<Vector3>(face.Count + 1);
            for (int j = 0; j < face.Count; j++)
            {
                Vector3 a = face[j], b = face[(j+1)%face.Count];
                float da = Distance(a), db = Distance(b);
                if (da >= 0) front.Add(a);
                if (da <= 0) back.Add(a);
                if (da * db > 0 || (db == 0 && da != 0)) continue;
                Vector3 cut = da == 0 ? a : Vector3.Lerp(a, b, da / (da - db));
                if (da != 0)
                {
                    front.Add(cut);
                    back.Add(cut);
                }
                if (!ring.Exists(p => p == cut)) ring.Add(cut);
            }
            positive.Add(front, remaining.IsInternal(face));
            negative.Add(back, remaining.IsInternal(face));
        }
        if (ring.Count < 3) return false;

        Vector3 center = Vector3.zero;
        foreach (var p in ring) center += p;

        center /= ring.Count;
        Vector3 u = (ring[0] - center).normalized, v = Vector3.Cross(n, u);
        float Angle(Vector3 p) => Mathf.Atan2(Vector3.Dot(p-center, v), Vector3.Dot(p-center, u));
        ring.Sort((a,b) => Angle(a).CompareTo(Angle(b)));
        negative.Add(new List<Vector3>(ring), partition);
        ring.Reverse();
        positive.Add(ring, partition);

        return Mathf.Min(positive.Volume, negative.Volume) > .00001f;
    }

    bool ShouldBreak(float breakPercent) =>
        1f - remaining.Volume / initialVolume >= breakPercent * .01f - .000001f;

    public bool Aim(Plane plane, Camera camera, Vector2 from, Vector2 to,
        out Vector3 localPoint, out System.Func<float, float, float, bool> impact)
    {
        impact = null;
        localPoint = default;
        var t = Body.transform;
        Vector3 n = t.InverseTransformDirection(plane.normal);
        float offset = plane.GetDistanceToPoint(t.position) * 2 / t.localScale.x;
        if (!Cut(n, offset, out var plus, out var minus, out var ring)) return false;
        var contact = new SwordWave.Contact(camera, from, to);
        for (int i = 0; i < ring.Count; i++)
            contact.Include(t.TransformPoint(ring[i] * .5f), t.TransformPoint(ring[(i+1)%ring.Count] * .5f));
        if (!contact.Found) return false;
        localPoint = t.InverseTransformPoint(contact.Point);
        impact = (speed, lifetime, percent) => Slice(plus, minus, plane.normal, speed, lifetime, percent);
        return true;
    }

    bool Slice(Hull plus, Hull minus, Vector3 normal, float speed, float lifetime, float breakPercent)
    {
        var t = Body.transform;
        var source = Body.GetComponent<Renderer>();
        var properties = new MaterialPropertyBlock();
        source.GetPropertyBlock(properties);
        void Drop(Mesh mesh, Vector3 velocity)
        {
            var piece = new GameObject("Meteor Fragment");
            piece.transform.SetPositionAndRotation(t.position, t.rotation);
            piece.transform.localScale = t.localScale;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.SetPropertyBlock(properties);
            var collider = piece.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = mesh;
            piece.AddComponent<Rigidbody>().linearVelocity = velocity;
            Object.Destroy(piece, lifetime);
            Object.Destroy(mesh, lifetime);
        }
        bool keepPlus = plus.Volume >= minus.Volume;
        remaining = keepPlus ? plus : minus;
        Vector3 direction = keepPlus ? normal : -normal;
        Drop((keepPlus ? minus : plus).Build(), -direction * speed);
        if (ShouldBreak(breakPercent))
        {
            Drop(remaining.Build(), direction * speed);
            return true;
        }

        UpdateBody();
        return false;
    }

    void UpdateBody()
    {
        if (bodyMesh) Object.Destroy(bodyMesh);
        bodyMesh = remaining.Build();
        Body.GetComponent<MeshFilter>().sharedMesh = bodyMesh;
        if (!Body.TryGetComponent<MeshCollider>(out var hullCollider))
        {
            hullCollider = Body.AddComponent<MeshCollider>();
            hullCollider.convex = true;
        }
        hullCollider.sharedMesh = bodyMesh;
    }
}
