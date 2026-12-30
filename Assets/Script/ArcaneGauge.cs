using UnityEngine;
using UnityEngine.UI;

// The experience badge and health strip share a shader but animate independently.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ArcaneGauge : MaskableGraphic
{
    [SerializeField] bool healthBar;
    const float ShakeTime = .2f, TrailTime = .8f, GainTime = 1f;
    Material ink;
    Vector2 home;
    int lastHealth, level;
    float fill, trail, trailStart, age, levelAge;
    float xpStart, xpTarget;
    bool initialized, animating, wrapXP;

    public override Material defaultMaterial => ink ? ink : base.defaultMaterial;

    protected override void OnEnable()
    {
        home = rectTransform.anchoredPosition;
        if (!ink)
        {
            ink = new Material(Resources.Load<Shader>("ArcaneGauge"))
                { hideFlags = HideFlags.HideAndDontSave };
        }
        base.OnEnable();
        Paint();
    }

    protected override void OnDisable()
    {
        if (healthBar && animating) rectTransform.anchoredPosition = home;
        base.OnDisable();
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

    public void ShowHealth(int hp, int max)
    {
        fill = Mathf.Clamp01((float)hp / Mathf.Max(1, max));
        if (initialized && hp < lastHealth)
        {
            trailStart = trail;
            age = 0;
            animating = true;
        }
        else
        {
            trail = fill;
            if (animating) rectTransform.anchoredPosition = home;
            animating = false;
        }
        initialized = true;
        lastHealth = hp;
        Paint();
    }

    public void ShowExperience(int newLevel, float fraction)
    {
        fraction = Mathf.Clamp01(fraction);
        xpStart = fill;
        xpTarget = fraction;
        if (initialized)
        {
            age = 0;
            if (newLevel > level) levelAge = 0;
            // Finish the previous level before showing leftover XP, even for rapid rewards.
            wrapXP = fraction < 1 && (newLevel > level || wrapXP);
            if (wrapXP) xpTarget += 1;
            animating = true;
        }
        else
        {
            fill = fraction;
            levelAge = GainTime;
        }
        initialized = true;
        level = newLevel;
        Paint();
    }

    void Update()
    {
        if (!animating || !Application.isPlaying) return;
        float dt = Time.unscaledDeltaTime;
        age += dt;
        if (healthBar)
        {
            float strength = Mathf.Clamp01(1 - age / ShakeTime);
            if (strength > 0 || age - dt <= ShakeTime)
                rectTransform.anchoredPosition = home +
                    new Vector2(3 * Mathf.Sin(age * 137), 2 * Mathf.Sin(age * 94)) * strength;
            float t = (1 - Mathf.Exp(-3 * age / TrailTime)) / (1 - Mathf.Exp(-3));
            trail = Mathf.Lerp(trailStart, fill, t);
            animating = age < TrailTime;
        }
        else
        {
            levelAge += dt;
            fill = Mathf.SmoothStep(xpStart, xpTarget, age / .7f);
            if (wrapXP && fill >= 1)
            {
                fill -= 1;
                xpStart -= 1;
                xpTarget -= 1;
                wrapXP = false;
            }
            animating = age < GainTime;
        }
        Paint();
    }

    void Paint()
    {
        if (!ink) return;
        ink.SetFloat("_Health", healthBar ? 1 : 0);
        ink.SetFloat("_Fill", initialized ? fill : healthBar ? 1 : 0);
        ink.SetFloat("_Trail", initialized ? trail : 0);
        ink.SetFloat("_Gain", animating ? Mathf.Clamp01(age / GainTime) : 1);
        ink.SetFloat("_LevelGlow", animating && levelAge < GainTime
            ? Mathf.Sin(Mathf.PI * levelAge / GainTime) : 0);
    }
}
