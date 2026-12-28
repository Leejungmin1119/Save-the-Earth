using UnityEngine;

[DisallowMultipleComponent]
public sealed class Health : MonoBehaviour
{
    [SerializeField, Min(1), Tooltip("게임 시작 시 보유할 체력")]
    private int startingHealth = 100;

    public int CurrentHealth { get; private set; }
    public int LastDamage { get; private set; }
    public event System.Action Damaged;

    private void Awake()
    {
        CurrentHealth = startingHealth;
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || CurrentHealth == 0) return;
        LastDamage = Mathf.Min(amount, CurrentHealth);
        CurrentHealth -= LastDamage;
        Damaged?.Invoke();
    }
}
