using UnityEngine;
using UnityEngine.UI;

// One diamond per spell. The same material draws the icon, frame and state overlay.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SkillSlot : MaskableGraphic
{
    [SerializeField, Range(0, 4)] int iconIndex;
    [SerializeField] Text rankLabel;
    Material ink;
    float cooldown;
    int tier = -1;

    public override Material defaultMaterial => ink ? ink : base.defaultMaterial;

    protected override void OnEnable()
    {
        if (!ink)
        {
            ink = new Material(Resources.Load<Shader>("SkillSlot"))
                { hideFlags = HideFlags.HideAndDontSave };
            ink.SetTexture("_Atlas", Resources.Load<Texture2D>("SpellIcons"));
        }
        ink.SetFloat("_Icon", iconIndex);
        ink.SetFloat("_Tier", tier < 0 ? (iconIndex == 1 ? 1 : 0) : tier);
        ink.SetFloat("_Remaining", cooldown);
        base.OnEnable();
    }

    public void SetRank(int rank, int maxRank, int unlockLevel)
    {
        tier = rank == maxRank ? 3 : rank;
        rankLabel.text = $"Lv. {(rank == 0 ? unlockLevel : rank)}";
        if (ink) ink.SetFloat("_Tier", tier);
    }

    public void SetCooldown(float fraction)
    {
        fraction = Mathf.Clamp01(fraction);
        if (cooldown == fraction) return;
        cooldown = fraction;
        if (ink) ink.SetFloat("_Remaining", cooldown);
    }

    protected override void OnDestroy()
    {
        if (ink)
        {
            if (Application.isPlaying) Destroy(ink);
            else DestroyImmediate(ink);
        }
        base.OnDestroy();
    }
}
