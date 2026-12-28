using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class SwordWave
{
    [Serializable]
    public class Settings
    {
        [Range(.05f, .35f)] public float duration = .16f;
        [Range(.02f, .2f)] public float width = .09f;
        [Range(0, 1)] public float opacity = .76f;
        [Range(0, 20)] public float distortionPixels = 6f;
    }

    // Intersect the finite screen stroke with edges lying on its world-space plane.
    public struct Contact
    {
        readonly Camera camera;
        readonly Vector2 start, axis;
        float depth;
        public Vector3 Point { get; private set; }
        public bool Found => depth < float.PositiveInfinity;

        public Contact(Camera camera, Vector2 a, Vector2 b)
        {
            this.camera = camera;
            start = a;
            axis = (b-a) / (b-a).sqrMagnitude;
            depth = float.PositiveInfinity;
            Point = default;
        }

        public void Include(Vector3 a, Vector3 b)
        {
            Vector3 p = camera.WorldToScreenPoint(a), q = camera.WorldToScreenPoint(b);
            float x = Vector2.Dot((Vector2)p - start, axis);
            float y = Vector2.Dot((Vector2)q - start, axis);
            float lo = Mathf.Max(0, Mathf.Min(x,y)), hi = Mathf.Min(1, Mathf.Max(x,y));
            if (hi <= lo) return;
            float t = ((lo + hi) * .5f - x) / (y - x);
            // Undo perspective division before interpolating the world-space edge.
            float fraction = t * p.z / Mathf.Lerp(q.z, p.z, t);
            float z = Mathf.Lerp(p.z, q.z, fraction);
            if (z >= depth) return;
            depth = z;
            Point = Vector3.Lerp(a, b, fraction);
        }
    }

    readonly MeshRenderer visual;
    readonly MaterialPropertyBlock properties = new();
    readonly float duration;
    float age;

    readonly Mesh ribbon;

    public SwordWave(Camera camera, Settings settings, Vector2 from, Vector2 to, Material material,
        List<Vector2> path = null)
    {
        duration = Mathf.Max(.01f, settings.duration);
        Vector2 stroke = to - from;
        float depth = camera.nearClipPlane + .1f;
        Vector2 mid = (from + to) * .5f;
        float unit = 2f * depth * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) /
            Mathf.Max(1, camera.pixelHeight);
        float width = camera.pixelHeight * settings.width;
        var go = new GameObject("Wind Slash");
        go.transform.SetParent(camera.transform, false);
        go.transform.position = camera.ScreenToWorldPoint(new Vector3(mid.x, mid.y, depth));
        go.transform.localRotation = Quaternion.AngleAxis(
            Mathf.Atan2(stroke.y, stroke.x) * Mathf.Rad2Deg, Vector3.forward);
        go.transform.localScale = new Vector3((stroke.magnitude + width * 1.6f) * unit,
            width * unit, 1);
        var filter = go.AddComponent<MeshFilter>();
        if (path != null && path.Count > 2)
        {
            // The local X axis follows the chord. Offset each pair of vertices
            // along local Y so the shader's centerline follows the sampled path.
            var vertices = new Vector3[(path.Count + 2) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[(path.Count + 1) * 6];
            Vector2 axis = stroke.normalized;
            for (int i = 0; i < path.Count + 2; i++)
            {
                Vector2 p = path[Mathf.Clamp(i - 1, 0, path.Count - 1)] - mid;
                float x = i == 0 ? -.5f : i == path.Count + 1 ? .5f :
                    Vector2.Dot(p, axis) / (stroke.magnitude + width * 1.6f);
                float y = Vector2.Dot(p, Vector2.Perpendicular(axis)) / width;
                int v = i * 2;
                vertices[v] = new Vector3(x, y - .5f);
                vertices[v + 1] = new Vector3(x, y + .5f);
                uv[v] = new Vector2(x + .5f, 0);
                uv[v + 1] = new Vector2(x + .5f, 1);
                if (i == 0) continue;
                int j = (i - 1) * 6;
                triangles[j] = v - 2;
                triangles[j + 1] = v - 1;
                triangles[j + 2] = v;
                triangles[j + 3] = v;
                triangles[j + 4] = v - 1;
                triangles[j + 5] = v + 1;
            }
            ribbon = new Mesh { name = "Slash ribbon", vertices = vertices, uv = uv, triangles = triangles };
            filter.sharedMesh = ribbon;
        }
        else filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        visual = go.AddComponent<MeshRenderer>();
        visual.sharedMaterial = material;
        visual.shadowCastingMode = ShadowCastingMode.Off;
        visual.receiveShadows = false;
        bool hasColor = camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)
            && data.requiresColorTexture;
        properties.SetFloat("_Distortion", hasColor ? settings.distortionPixels : 0);
        properties.SetFloat("_Opacity", settings.opacity);
        Advance(0);
    }

    public bool Advance(float dt)
    {
        age += dt;
        if (age >= duration || !visual) return true;
        properties.SetFloat("_Age", age / duration);
        visual.SetPropertyBlock(properties);
        return false;
    }

    public void Dispose()
    {
        if (ribbon) UnityEngine.Object.Destroy(ribbon);
        if (visual) UnityEngine.Object.Destroy(visual.gameObject);
    }
}
