using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public sealed class PlayerHealthText : MonoBehaviour
{
    [SerializeField] Health player;
    Text label;

    void Start()
    {
        label = GetComponent<Text>();
        player.Damaged += Refresh;
        Refresh();
    }

    void Refresh() => label.text = $"HP : {player.CurrentHealth}";

    void OnDestroy()
    {
        if (player) player.Damaged -= Refresh;
    }
}
