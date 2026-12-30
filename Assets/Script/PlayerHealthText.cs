using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public sealed class PlayerHealthText : MonoBehaviour
{
    [SerializeField] Health player;
    [SerializeField] ArcaneGauge gauge;
    Text label;

    void Start()
    {
        label = GetComponent<Text>();
        player.Changed += Refresh;
        Refresh();
    }

    void Refresh()
    {
        label.text = player.CurrentHealth.ToString();
        gauge.ShowHealth(player.CurrentHealth, player.MaxHealth);
    }

    void OnDestroy()
    {
        if (player) player.Changed -= Refresh;
    }
}
