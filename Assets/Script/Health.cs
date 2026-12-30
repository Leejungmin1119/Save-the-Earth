using UnityEngine;

[DisallowMultipleComponent]
public sealed class Health : MonoBehaviour
{
    [SerializeField, Min(1), Tooltip("게임 시작 시 보유할 체력")]
    private int startingHealth = 100;

    public int MaxHealth { get; private set; }
    public int CurrentHealth { get; private set; }
    public int LastDamage { get; private set; }
    public event System.Action Damaged;
    public event System.Action Changed;

    private void Awake()
    {
        MaxHealth = startingHealth;
        CurrentHealth = MaxHealth;
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || CurrentHealth == 0) return;
        LastDamage = Mathf.Min(amount, CurrentHealth);
        CurrentHealth -= LastDamage;
        Changed?.Invoke();
        Damaged?.Invoke();
    }

    public void IncreaseMaxHealth(int amount)
    {
        if (amount <= 0 || CurrentHealth <= 0) return;
        MaxHealth += amount;
        CurrentHealth += amount;
        Changed?.Invoke();
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || CurrentHealth <= 0 || CurrentHealth >= MaxHealth) return;
        CurrentHealth += Mathf.Min(amount, MaxHealth - CurrentHealth);
        Changed?.Invoke();
    }
}
