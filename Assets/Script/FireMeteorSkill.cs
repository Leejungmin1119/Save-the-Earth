using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

[DefaultExecutionOrder(230)]
[DisallowMultipleComponent]
public sealed class FireMeteorSkill : MonoBehaviour
{
    [Header("Impact")]
    [SerializeField, Min(1)] int damage = 150;
    [SerializeField, Min(.1f)] float blastRadius = 4f;
    [SerializeField, Min(.1f)] float cooldown = 15f;
    [SerializeField, Min(1)] float aimDistance = 30f;
    [SerializeField, Min(1)] float emptyDistance = 12f;
    [Header("Flight")]
    [SerializeField, Min(.1f)] float fallTime = 1.4f;
    [SerializeField, Min(1)] float fallHeight = 10f;
    [SerializeField, Min(.1f)] float rockRadius = .95f;
    [Header("Presentation")]
    [SerializeField] Camera view;
    [SerializeField] Text countdown;
    [SerializeField] RectTransform shade;
    [SerializeField] Material rockMaterial, fireMaterial;
    [SerializeField] AudioClip fallClip, impactClip;
    [SerializeField, Range(0, 1)] float volume = .65f;

    const float Afterglow = .85f;
    readonly HashSet<Health> victims = new();
    Health player;
    WantedLevel wanted;
    PlayerMouseLook look;
    Transform root, rock, plume, warning;
    Mesh rockMesh;
    Material flame, marker;
    AudioSource sound;
    Vector3 target;
    float started, readyAt, landed, height;
    int shown = -1;
    bool falling;

    void Awake()
    {
        player = GetComponent<Health>();
        wanted = GetComponent<WantedLevel>();
        look = GetComponent<PlayerMouseLook>();
        root = new GameObject("Fire Meteor").transform;
        root.gameObject.SetActive(false);
        sound = root.gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = .3f;
        sound.minDistance = 7;

        rockMesh = Instantiate(Resources.GetBuiltinResource<Mesh>("Sphere.fbx"));
        var vertices = rockMesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            var p = vertices[i].normalized;
            vertices[i] = p * (1 + .09f * Mathf.Sin(18*p.x + 7*p.z) * Mathf.Cos(17*p.y - 5*p.x));
        }
        rockMesh.vertices = vertices;
        rockMesh.RecalculateNormals();
        rockMesh.RecalculateBounds();
        rock = Part("Molten rock", rockMesh, rockMaterial);

        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        flame = new Material(fireMaterial);
        marker = new Material(fireMaterial);
        marker.SetFloat("_Mode", 3);
        plume = Part("Fire and shockwave", quad, flame);
        warning = Part("Landing zone", quad, marker);
        warning.rotation = Quaternion.Euler(90, 0, 0);
    }

    Transform Part(string label, Mesh mesh, Material material)
    {
        var part = new GameObject(label);
        part.transform.SetParent(root, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = material;
        return part.transform;
    }

    void Update()
    {
        float now = Time.time;
        var kb = Keyboard.current;
        if (kb != null && (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)
            && !falling && now >= readyAt && player.CurrentHealth > 0 && look.isActiveAndEnabled)
            Cast(now);

        float remaining = Mathf.Max(0, readyAt - now);
        shade.anchorMax = new Vector2(1, Mathf.Clamp01(remaining / cooldown));
        int seconds = Mathf.CeilToInt(remaining);
        if (shown != seconds)
        {
            shown = seconds;
            countdown.text = seconds == 0 ? "" : seconds.ToString();
        }
        if (!root.gameObject.activeSelf) return;
        if (falling)
        {
            float t = Mathf.Clamp01((now - started) / fallTime);
            marker.SetFloat("_Age", t);
            rock.position = target + Vector3.up * (rockRadius * .55f + height * (1 - t * (.55f + .45f*t)));
            rock.rotation = Quaternion.Euler(12, t*290, 15);
            plume.position = rock.position;
            sound.pitch = Time.timeScale * fallClip.length / fallTime;
            if (t >= 1) Impact(now);
        }
        if (!falling)
        {
            sound.pitch = Time.timeScale;
            float age = Mathf.Clamp01((now - landed) / Afterglow);
            flame.SetFloat("_Age", age);
            if (age >= 1)
            {
                plume.gameObject.SetActive(false);
                if (!sound.isPlaying) root.gameObject.SetActive(false);
            }
        }
    }

    void LateUpdate()
    {
        if (root.gameObject.activeSelf) plume.rotation = view.transform.rotation;
    }

    void Cast(float now)
    {
        // Lock a world position. NPCs can enter or leave the area during the descent.
        Ray ray = new Ray(view.transform.position, view.transform.forward);
        target = Physics.Raycast(ray, out var hit, aimDistance, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore) ? hit.point : ray.GetPoint(Mathf.Min(emptyDistance, aimDistance));
        // Shorten close-range drops so the meteor spends time inside the camera's field of view.
        height = Mathf.Min(fallHeight, Mathf.Max(rockRadius * 3, Vector3.Distance(ray.origin, target) * .94f));
        started = now;
        readyAt = now + Mathf.Max(cooldown, fallTime);
        falling = true;
        root.position = target;
        root.gameObject.SetActive(true);
        rock.gameObject.SetActive(true);
        rock.localScale = Vector3.one * rockRadius;
        flame.SetFloat("_Mode", 1);
        plume.gameObject.SetActive(true);
        plume.localScale = Vector3.one * (rockRadius * 8);
        bool hasFloor = Physics.Raycast(target + Vector3.up * .1f, Vector3.down, out var floor,
            blastRadius + .1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        warning.gameObject.SetActive(hasFloor);
        warning.position = floor.point + Vector3.up * .025f;
        warning.localScale = Vector3.one * (blastRadius * 2.12f);
        sound.clip = fallClip;
        sound.volume = volume * .7f;
        sound.pitch = Time.timeScale * fallClip.length / fallTime;
        sound.Play();
    }

    void Impact(float now)
    {
        falling = false;
        landed = now;
        rock.gameObject.SetActive(false);
        warning.gameObject.SetActive(false);
        plume.position = target - view.transform.forward * .1f;
        plume.localScale = Vector3.one * (blastRadius * 2.3f);
        flame.SetFloat("_Mode", 2);
        sound.clip = impactClip;
        sound.pitch = Time.timeScale;
        sound.volume = volume;
        sound.Play();

        bool reported = false;
        victims.Clear();
        foreach (var collider in Physics.OverlapSphere(target, blastRadius,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            var body = collider.attachedRigidbody;
            if (!body || !body.TryGetComponent<NpcDamage>(out _) ||
                !body.TryGetComponent<Health>(out var hp) || hp.CurrentHealth <= 0 ||
                !victims.Add(hp)) continue;
            if (!reported && body.TryGetComponent<CivilianBehaviour>(out _))
            {
                reported = true;
                wanted.ReportAttack();
                CivilianBehaviour.Alarm(target);
            }
            hp.TakeDamage(damage);
        }
        victims.Clear();
    }

    void OnDisable()
    {
        falling = false;
        if (root) root.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (root) Destroy(root.gameObject);
        if (flame) Destroy(flame);
        if (marker) Destroy(marker);
        if (rockMesh) Destroy(rockMesh);
    }
}
