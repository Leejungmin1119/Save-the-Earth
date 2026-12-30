using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Health), typeof(WantedLevel))]
[DisallowMultipleComponent]
public sealed class PlayerProgression : MonoBehaviour
{
    public const int MaxLevel = 10;
    [Header("Experience per level")]
    [SerializeField, Min(1)] int firstRequirement = 5;
    [SerializeField, Min(0)] int requirementIncrease = 5;
    [SerializeField, Min(0)] int healthPerLevel = 50;
    [Header("Defeat rewards")]
    [SerializeField, Min(0)] int police = 1;
    [SerializeField, Min(0)] int pistolPolice = 3;
    [SerializeField, Min(0)] int helicopter = 20;
    [SerializeField, Min(0)] int tank = 30;
    [SerializeField, Min(0)] int fighter = 50;
    [Header("First cut rewards")]
    [SerializeField, Min(0)] int small = 1;
    [SerializeField, Min(0)] int medium = 5;
    [SerializeField, Min(0)] int large = 30;
    [Header("Wanted time bonus (seconds from start)")]
    [SerializeField] int[] starDeadlines = { 30, 60, 120, 210, 300 };
    [Header("HUD")]
    [SerializeField] Text scoreLabel;
    [SerializeField] Text levelLabel, xpLabel;
    [SerializeField] RectTransform xpFill;
    [SerializeField] Text[] skillLabels;
    [SerializeField] GameObject[] shades;

    public int Level { get; private set; } = 1;
    public int Experience { get; private set; }
    public int BaseScore { get; private set; }
    public int TimeBonus { get; private set; }
    public int TotalScore => BaseScore + TimeBonus;
    Health health;
    WantedLevel wanted;
    double startedAt;
    public int Required => firstRequirement + (Level - 1) * requirementIncrease;
    // Slot order: Shift, slash, black hole, meteor, ultimate.
    static readonly int[][] Unlocks =
    {
        new[] { 2 }, new[] { 1, 4, 8 }, new[] { 3, 6, 9 }, new[] { 5, 7, 10 }, new[] { 10 }
    };

    public int Rank(int slot)
    {
        int rank = 0;
        foreach (int threshold in Unlocks[slot])
            if (Level >= threshold) rank++;
        return rank;
    }

    public float Multiplier(int slot) => Rank(slot) switch
    {
        1 => 1f, 2 => 1.5f, 3 => 2f, _ => 0f
    };

    void Awake()
    {
        health = GetComponent<Health>();
        wanted = GetComponent<WantedLevel>();
        startedAt = Time.unscaledTimeAsDouble;
    }

    void OnEnable() => wanted.StarReached += AwardTimeBonus;
    void OnDisable() => wanted.StarReached -= AwardTimeBonus;

    void Start()
    {
        Refresh();
        RefreshScore();
    }

    void AwardTimeBonus(int stars)
    {
        if (stars < 1 || stars > starDeadlines.Length) return;
        double remaining = starDeadlines[stars - 1] - (Time.unscaledTimeAsDouble - startedAt);
        if (remaining < 1) return;
        TimeBonus += (int)remaining;
        RefreshScore();
    }

    void RefreshScore() => scoreLabel.text = $"P{TotalScore:D8}";

    public void RewardDefeat(NpcDamage victim)
    {
        if (victim.TryGetComponent<SoldierAttack>(out var soldier))
            Grant(soldier.HasPistol ? pistolPolice : police);
        else if (victim.TryGetComponent<PoliceHelicopter>(out _)) Grant(helicopter);
        else if (victim.TryGetComponent<PoliceTank>(out _)) Grant(tank);
        else if (victim.TryGetComponent<PoliceFighter>(out _)) Grant(fighter);
        else return;
        wanted.ReportAttack();
    }

    // SliceableBuilding calls this once per structure, even across multiple cuts.
    public void RewardStructure(SliceableBuilding.Size size)
    {
        Grant(size switch
        {
            SliceableBuilding.Size.Large => large,
            SliceableBuilding.Size.Medium => medium,
            _ => small
        });
        wanted.ReportAttack();
    }

    void Grant(int amount)
    {
        if (amount <= 0 || health.CurrentHealth <= 0) return;
        BaseScore += amount;
        RefreshScore();
        if (Level == MaxLevel) return;
        int previousLevel = Level;
        Experience += amount;
        while (Level < MaxLevel && Experience >= Required)
        {
            Experience -= Required;
            Level++;
        }
        if (Level == MaxLevel) Experience = 0;
        health.IncreaseMaxHealth((Level - previousLevel) * healthPerLevel);
        Refresh();
    }

    void Refresh()
    {
        levelLabel.text = $"Lv. {Level}";
        bool max = Level == MaxLevel;
        xpLabel.text = max ? "MAX" : $"XP  {Experience} / {Required}";
        xpFill.anchorMax = new Vector2(max ? 1 : (float)Experience / Required, 1);
        for (int i = 0; i < Unlocks.Length; i++)
        {
            int rank = Rank(i);
            shades[i].SetActive(rank == 0);
            skillLabels[i].text = rank == 0 ? $"Lv. {Unlocks[i][0]}" : $"Lv. {rank}";
            skillLabels[i].color = rank == 0 ? new Color32(188, 199, 215, 255)
                : new Color32(255, 210, 94, 255);
        }
    }
}
