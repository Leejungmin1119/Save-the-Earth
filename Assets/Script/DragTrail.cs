using UnityEngine;
using UnityEngine.Rendering;

public sealed class DragTrail
{
    [System.Serializable]
    public class Settings
    {
        [Range(.002f, .05f)] public float width = .018f;
        [Range(.03f, .5f)] public float fadeDuration = .15f;
        public Color core = new(1f, .994f, .94f);
        public Color glow = new(1f, .72f, .31f);
    }

    readonly Camera camera;
    readonly Settings settings;
    readonly LineRenderer line;
    readonly Material material;
    Vector3 last;
    float fadeTime;
    bool released;

    public DragTrail(Camera camera, Settings settings)
    {
        this.camera = camera;
        this.settings = settings;
        material = new Material(Resources.Load<Shader>("DragTrail"));
        var go = new GameObject("Golden Drag Trail");
        go.transform.SetParent(camera.transform, false);
        line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = false;
        line.alignment = LineAlignment.TransformZ;
        line.textureMode = LineTextureMode.Stretch;
        line.numCornerVertices = 5;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = 0;
        line.enabled = false;
    }

    public void Begin(Vector2 point)
    {
        released = false;
        fadeTime = 0;
        line.enabled = false;
        line.positionCount = 0;
        material.SetColor("_Core", settings.core);
        material.SetColor("_Glow", settings.glow);
        material.SetFloat("_Fade", 1);
        Append(point);
    }

    public void Append(Vector2 point)
    {
        // Keep the whole stroke in camera space, including during dolly and shake.
        var rect = camera.pixelRect;
        Vector3 p = (point - rect.center) / Mathf.Max(1, rect.height);
        int index = line.positionCount;
        if (index > 0 && (last - p).sqrMagnitude * rect.height * rect.height < 1f) return;
        line.positionCount = index + 1;
        line.SetPosition(index, p);
        last = p;
        line.enabled = index > 0;
        FitCamera();
    }

    void FitCamera()
    {
        float depth = camera.nearClipPlane + .05f;
        float height = 2 * depth * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        line.transform.localPosition = Vector3.forward * depth;
        line.transform.localScale = Vector3.one * height;
        line.widthMultiplier = settings.width * 7f;
    }

    public void Release() => released = true;

    public void Advance(float dt)
    {
        if (!line.enabled) return;
        FitCamera();
        if (!released) return;
        fadeTime += dt;
        float t = Mathf.Clamp01(fadeTime / Mathf.Max(.01f, settings.fadeDuration));
        material.SetFloat("_Fade", (1-t)*(1-t));
        if (t >= 1)
        {
            line.enabled = false;
            line.positionCount = 0;
        }
    }

    public void Dispose()
    {
        if (line) Object.Destroy(line.gameObject);
        if (material) Object.Destroy(material);
    }
}
