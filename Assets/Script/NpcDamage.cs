using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Health), typeof(CapsuleCollider), typeof(Rigidbody))]
[DisallowMultipleComponent]
public sealed class NpcDamage : MonoBehaviour
{
    [SerializeField, Min(.1f)] float metersPerDamage = 1f;
    [SerializeField, Min(1)] int maxFallDamage = 10;

    Health health;
    CapsuleCollider capsule;
    Rigidbody body;
    bool aircraft;
    Collider[] flightContacts;
    DamageNumbers numbers;
    float peak;
    List<CubeCut.Hull> parts;
    Mesh remainingMesh;
    public MeshFilter Appearance { get; private set; }
    Mesh remainingAppearance;
    int slashDamage;

    void Awake()
    {
        health = GetComponent<Health>();
        capsule = GetComponent<CapsuleCollider>();
        body = GetComponent<Rigidbody>();
        aircraft = TryGetComponent<PoliceHelicopter>(out _) || TryGetComponent<PoliceFighter>(out _);
        numbers = FindAnyObjectByType<DamageNumbers>();
        var model = transform.Find("Character Model");
        if (model) Appearance = model.GetComponent<MeshFilter>();
    }

    void OnEnable()
    {
        peak = body.position.y;
        health.Damaged += OnDamaged;
    }

    void OnDisable() => health.Damaged -= OnDamaged;

    void FixedUpdate()
    {
        if (aircraft && body.isKinematic) CheckFlightContacts();
        // When carried down deliberately, the fall starts at the release height.
        peak = body.useGravity ? Mathf.Max(peak, body.position.y) : body.position.y;
    }

    // Kinematic fighters receive no collision callbacks against static scenery or each other.
    void CheckFlightContacts()
    {
        var scale = transform.lossyScale;
        var center = body.position + body.rotation * Vector3.Scale(capsule.center, scale);
        // The fighter's capsule runs along local Z.
        float radius = capsule.radius * Mathf.Max(scale.x, scale.y);
        var axis = body.rotation * Vector3.forward * Mathf.Max(0, capsule.height * scale.z * .5f - radius);
        flightContacts ??= new Collider[8];
        int count;
        while ((count = Physics.OverlapCapsuleNonAlloc(center - axis, center + axis, radius,
                   flightContacts, Physics.AllLayers, QueryTriggerInteraction.Ignore)) == flightContacts.Length)
            System.Array.Resize(ref flightContacts, flightContacts.Length * 2);
        for (int i = 0; i < count; i++)
            CheckCrash(flightContacts[i]);
    }

    void CheckCrash(Collider hit)
    {
        if (hit.attachedRigidbody == body) return;
        var target = hit.attachedRigidbody ? hit.attachedRigidbody.gameObject : hit.gameObject;
        if (target.TryGetComponent<NpcDamage>(out var other) && other.aircraft)
            other.health.TakeDamage(other.health.CurrentHealth);
        else if (!hit.TryGetComponent<FallSurface>(out _) && !target.TryGetComponent<PoliceTank>(out _) &&
                 !(target.TryGetComponent<SliceableBuilding>(out var building) &&
                   building.BuildingSize == SliceableBuilding.Size.Medium))
            return;
        health.TakeDamage(health.CurrentHealth);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (aircraft) CheckCrash(collision.collider);
        if (!body.useGravity || !collision.collider.TryGetComponent<FallSurface>(out _)) return;
        // The physics contact offset can put the reported contact above the floor.
        float height = peak - capsule.bounds.extents.y - collision.collider.bounds.max.y;
        peak = body.position.y;
        int amount = Mathf.FloorToInt((height + .001f) / metersPerDamage);
        health.TakeDamage(Mathf.Min(maxFallDamage, amount));
    }

    void OnDamaged()
    {
        if (numbers) numbers.Show(capsule, slashDamage > 0 ? slashDamage : health.LastDamage);
        if (health.CurrentHealth == 0)
        {
            var progression = FindAnyObjectByType<PlayerProgression>();
            if (progression) progression.RewardDefeat(this);
            Destroy(gameObject);
        }
    }

    public bool Slash(Camera view, List<Vector2> stroke, int damage, out Vector3 point)
    {
        point = default;
        if (health.CurrentHealth == 0) return false;
        // Vehicles use a compound visual model. Test the hull without splitting its children.
        if (TryGetComponent<PoliceHelicopter>(out _) || TryGetComponent<PoliceTank>(out _) ||
            TryGetComponent<PoliceFighter>(out _))
        {
            for (int i = 1; i < stroke.Count; i++)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(stroke[i - 1], stroke[i]) / 4f);
                for (int j = 0; j <= steps && steps > 0; j++)
                {
                    var pixel = Vector2.Lerp(stroke[i - 1], stroke[i], (float)j / steps);
                    if (!capsule.Raycast(view.ScreenPointToRay(pixel), out var hit, view.farClipPlane)) continue;
                    point = hit.point;
                    health.TakeDamage(damage);
                    return true;
                }
            }
            return false;
        }
        var filter = GetComponent<MeshFilter>();
        parts ??= new List<CubeCut.Hull> { CubeCut.FromMesh(filter.sharedMesh) };
        if (!SliceableBuilding.SplitPath(transform, view, stroke, parts, 2f,
            out var kept, out var top, out var direction, out point)) return false;

        parts = kept;
        var bottom = SliceableBuilding.Combine(kept).Build();
        // Keep the original physics hulls. Only split the visible clothing and body for rendering.
        Mesh above = null, below = null;
        if (Appearance)
        {
            var normal = transform.localToWorldMatrix.transpose.MultiplyVector(direction).normalized;
            var plane = new Plane(normal, transform.InverseTransformPoint(point));
            CharacterCut.Split(Appearance.sharedMesh, plane, out above, out below);
        }
        var upper = SpawnPiece(top.Build(), direction, above);
        if (health.CurrentHealth <= damage)
        {
            var lower = SpawnPiece(bottom, -direction, below);
            Physics.IgnoreCollision(upper, lower);
        }
        else
        {
            if (remainingMesh) Destroy(remainingMesh);
            remainingMesh = bottom;
            filter.sharedMesh = remainingMesh;
            if (Appearance)
            {
                if (remainingAppearance) Destroy(remainingAppearance);
                Appearance.sharedMesh = remainingAppearance = below;
            }
            Physics.IgnoreCollision(upper, capsule);
        }

        slashDamage = damage;
        health.TakeDamage(damage);
        slashDamage = 0;
        if (health.CurrentHealth == 0)
        {
            capsule.enabled = false;
            if (Appearance) Appearance.gameObject.SetActive(false);
            GetComponent<MeshRenderer>().enabled = false;
        }
        return true;
    }

    MeshCollider SpawnPiece(Mesh mesh, Vector3 direction, Mesh appearance)
    {
        var piece = new GameObject("Capsule fragment");
        piece.transform.SetPositionAndRotation(transform.position, transform.rotation);
        piece.transform.localScale = transform.lossyScale;
        mesh.name = piece.name;
        var collider = piece.AddComponent<MeshCollider>();
        collider.convex = true;
        var proxy = CollisionMesh(mesh);
        collider.sharedMesh = proxy;
        piece.AddComponent<MeshFilter>().sharedMesh = appearance ? appearance : mesh;
        piece.AddComponent<MeshRenderer>().sharedMaterial = appearance
            ? Appearance.GetComponent<MeshRenderer>().sharedMaterial : GetComponent<MeshRenderer>().sharedMaterial;
        if (appearance) Destroy(appearance, 5f);
        var fragment = piece.AddComponent<Rigidbody>();
        fragment.linearVelocity = body.linearVelocity + direction * 2f;
        fragment.angularVelocity = Vector3.Cross(direction, Vector3.forward) * 2f;
        Destroy(piece, 5f);
        Destroy(mesh, 5f);
        Destroy(proxy, 5f);
        return collider;
    }

    // Keep the full cut surface for rendering. For the convex physics hull,
    // select only extreme triangles so PhysX stays below its 256-face limit.
    static Mesh CollisionMesh(Mesh mesh)
    {
        var vertices = mesh.vertices;
        var triangles = mesh.triangles;
        var proxyVertices = new List<Vector3>();
        var indices = new List<int>();
        var selected = new HashSet<int>();
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
        {
            if (x == 0 && y == 0 && z == 0) continue;
            var axis = new Vector3(x, y, z);
            int best = 0;
            float max = float.NegativeInfinity;
            for (int i = 0; i < triangles.Length; i++)
            {
                float projection = Vector3.Dot(vertices[triangles[i]], axis);
                if (projection <= max) continue;
                max = projection;
                best = i - i % 3;
            }
            if (!selected.Add(best)) continue;
            for (int j = 0; j < 3; j++)
            {
                indices.Add(proxyVertices.Count);
                proxyVertices.Add(vertices[triangles[best + j]]);
            }
        }
        var proxy = new Mesh { name = "Fragment collision" };
        proxy.SetVertices(proxyVertices);
        proxy.SetTriangles(indices, 0);
        return proxy;
    }

    void OnDestroy()
    {
        if (remainingMesh) Destroy(remainingMesh);
        if (remainingAppearance) Destroy(remainingAppearance);
    }
}
