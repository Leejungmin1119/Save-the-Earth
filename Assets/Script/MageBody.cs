using UnityEngine;
using UnityEngine.Rendering;

public sealed class MageBody : MonoBehaviour
{
    void Awake()
    {
        // Keep the full silhouette in scene editing and cast its shadow in first person.
        foreach (var part in GetComponentsInChildren<Renderer>())
            part.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }
}
