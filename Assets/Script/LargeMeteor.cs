using System.Collections.Generic;
using UnityEngine;

public sealed class LargeMeteor
{
    [System.Serializable]
    public class Settings
    {
        [Min(1)] public int hits = 5;
        [Min(1)] public float radius = 2.25f;
        [Min(1)] public float distance = 24f;
        [Min(.1f)] public float speed = 3.5f;
        [Min(0)] public float cameraDistance = 3;
        [Min(.01f)] public float cameraDuration = .65f;
        [Min(0)] public float shake = .13f;
        [Min(.01f)] public float shakeDuration = .23f;
        [Min(.01f)] public float openingTime = .85f;
        [Min(.02f)] public float clearance = .14f;
        public Color largeMeteorTint = Color.white;
        public Color cutColor = new(1, .025f, .01f);
    }

    readonly Settings settings;
    readonly Camera camera;
    readonly Transform player;
    readonly CapsuleCollider capsule;
    readonly Transform root;
    readonly List<Vector3> surface = new();
    readonly List<Mesh> meshes = new();
    readonly Vector3 center;
    readonly float radius;
    Transform whole, left, right;
    int hits;
    float depth, shakeTime, opening, duration;
    Vector3 gap;
    public bool Split { get; private set; }
    public float SecondsToPass => (depth - CameraDepth) / Mathf.Max(.1f, settings.speed);
    float CameraDepth => Vector3.Dot(camera.transform.localPosition - center,
        root.localRotation * Vector3.forward);

    public float PassIntensity
    {
        get
        {
            if (!Split) return 0;
            // Build up at the player, then fade behind the pulled-back camera.
            float distance = Mathf.Max(0f, Mathf.Max(depth, CameraDepth - depth));
            return Mathf.SmoothStep(1, 0, distance / radius);
        }
    }

    public LargeMeteor(Camera camera, Settings settings)
    {
        this.settings = settings;
        this.camera = camera;
        player = camera.transform.parent;
        capsule = player.GetComponent<CapsuleCollider>();
        center = capsule.center;
        radius = settings.radius;
        depth = Mathf.Max(settings.distance, radius * 3);
        root = new GameObject("Large Meteor").transform;
        root.SetParent(player, false);
        root.localRotation = camera.transform.localRotation;
        root.localScale = Vector3.one * radius;
        BuildRock();
        whole = CreatePiece("Rock", surface, null);
        Advance(0);
    }

    public bool Advance(float dt)
    {
        depth -= settings.speed * dt;
        shakeTime = Mathf.Max(0, shakeTime - dt);
        float phase = shakeTime / Mathf.Max(.01f, settings.shakeDuration);
        Vector3 shake = new Vector3(Mathf.Sin(phase * 18), Mathf.Sin(phase * 27), 0);
        root.localPosition = center + root.localRotation *
            (new Vector3(0, Mathf.Max(0, depth - radius - capsule.height) * .13f, depth)
             + shake * (settings.shake * phase));
        if (!Split) return depth <= radius + capsule.height * .5f;

        opening = Mathf.Min(1, opening + dt / duration);
        Vector3 offset = gap * (Mathf.SmoothStep(0, 1, opening) / radius);
        left.localPosition = -offset;
        right.localPosition = offset;
        return depth < Mathf.Min(0, CameraDepth) - radius - 1;
    }

    public void Impact(Vector2 stroke)
    {
        if (Split) return;
        hits++;
        shakeTime = settings.shakeDuration;
        if (hits < settings.hits) return;

        stroke.Normalize();
        Vector3 normal = new Vector3(-stroke.y, stroke.x, 0);
        Split = true;
        shakeTime = 0;
        whole.gameObject.SetActive(false);
        left = Half(-normal);
        right = Half(normal);

        // Capsule support along the cut normal, plus the sloping approach and camera offset.
        float vertical = Mathf.Abs((root.localRotation * normal).y);
        float support = capsule.radius + vertical * Mathf.Max(0, capsule.height / 2 - capsule.radius);
        float margin = settings.clearance;
        gap = normal * (support + margin);
        float untilContact = (depth - radius - capsule.height * .5f) / settings.speed;
        duration = Mathf.Max(.001f, Mathf.Min(settings.openingTime, untilContact));
    }

    public Transform Target => whole;

    public bool Aim(Plane plane, Vector2 from, Vector2 to, out Vector3 localPoint)
    {
        localPoint = default;
        if (Split) return false;
        var contact = new SwordWave.Contact(camera, from, to);
        for (int i = 0; i < surface.Count; i += 3)
        {
            Vector3 first = default;
            bool found = false;
            Vector3 a = root.TransformPoint(surface[i+2]);
            float x = plane.GetDistanceToPoint(a);
            for (int j = 0; j < 3; j++)
            {
                Vector3 b = root.TransformPoint(surface[i+j]);
                float y = plane.GetDistanceToPoint(b);
                if ((x < 0) != (y < 0))
                {
                    Vector3 cut = Vector3.Lerp(a, b, x / (x-y));
                    if (found) contact.Include(first, cut);
                    else first = cut;
                    found = true;
                }
                a = b;
                x = y;
            }
        }
        if (!contact.Found) return false;
        localPoint = whole.InverseTransformPoint(contact.Point);
        return true;
    }

    void BuildRock()
    {
        Vector3 Rough(Vector3 p)
        {
            float noise = Mathf.Sin(p.x * 12 + p.y * 7) * Mathf.Cos(p.z * 9 - p.y * 5);
            return p * (.96f + .04f * noise);
        }
        void Face(Vector3 a, Vector3 b, Vector3 c, int level)
        {
            if (level == 0)
            {
                surface.Add(Rough(a));
                surface.Add(Rough(b));
                surface.Add(Rough(c));
                return;
            }
            Vector3 ab = (a+b).normalized, bc = (b+c).normalized, ca = (c+a).normalized;
            Face(a, ab, ca, level-1);
            Face(ab, b, bc, level-1);
            Face(ca, bc, c, level-1);
            Face(ab, bc, ca, level-1);
        }
        Vector3[] ring = {Vector3.right, Vector3.up, Vector3.left, Vector3.down};
        for (int i = 0; i < 4; i++)
        {
            Face(Vector3.forward, ring[i], ring[(i+1)%4], 3);
            Face(Vector3.back, ring[(i+1)%4], ring[i], 3);
        }
    }

    Transform Half(Vector3 normal)
    {
        var shell = new List<Vector3>();
        var cap = new List<Vector3>();
        var polygon = new List<Vector3>(4);
        for (int i = 0; i < surface.Count; i += 3)
        {
            polygon.Clear();
            for (int j = 0; j < 3; j++)
            {
                Vector3 a = surface[i+j], b = surface[i+(j+1)%3];
                float x = Vector3.Dot(a, normal), y = Vector3.Dot(b, normal);
                if (Mathf.Abs(x) < .000001f) x = 0;
                if (Mathf.Abs(y) < .000001f) y = 0;
                if (x >= 0) polygon.Add(a);
                if (x*y < 0) polygon.Add(Vector3.Lerp(a, b, x / (x-y)));
            }
            if (polygon.Count < 3) continue;
            for (int j = 2; j < polygon.Count; j++)
            {
                shell.Add(polygon[0]);
                shell.Add(polygon[j-1]);
                shell.Add(polygon[j]);
            }
            // Each boundary edge closes one triangle of the red center section.
            for (int j = 0; j < polygon.Count; j++)
            {
                Vector3 a = polygon[j], b = polygon[(j+1)%polygon.Count];
                if (Mathf.Abs(Vector3.Dot(a, normal)) > .000001f ||
                    Mathf.Abs(Vector3.Dot(b, normal)) > .000001f) continue;
                cap.Add(Vector3.zero);
                cap.Add(b);
                cap.Add(a);
            }
        }
        return CreatePiece("Split Rock", shell, cap);
    }

    Transform CreatePiece(string name, List<Vector3> shell, List<Vector3> cap)
    {
        var part = new GameObject(name);
        part.transform.SetParent(root, false);
        var mesh = new Mesh { name = name };
        meshes.Add(mesh);
        int count = shell.Count;
        if (cap != null) shell.AddRange(cap);
        mesh.SetVertices(shell);
        mesh.subMeshCount = cap == null ? 1 : 2;
        var indices = new int[shell.Count];
        for (int i = 0; i < indices.Length; i++) indices[i] = i;
        mesh.SetTriangles(indices, 0, count, 0);
        if (cap != null) mesh.SetTriangles(indices, count, cap.Count, 1);
        mesh.RecalculateNormals();
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        var material = Resources.Load<Material>("LargeMeteorRock");
        renderer.sharedMaterials = cap == null ? new[] { material } :
            new[] { material, material };
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", settings.largeMeteorTint);
        renderer.SetPropertyBlock(properties, 0);
        if (cap != null)
        {
            properties.SetColor("_BaseColor", settings.cutColor);
            properties.SetFloat("_Core", 1);
            renderer.SetPropertyBlock(properties, 1);
        }
        return part.transform;
    }

    public void Dispose()
    {
        if (root)
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
        foreach (var mesh in meshes) Object.Destroy(mesh);
    }
}
