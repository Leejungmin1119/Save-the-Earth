using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Health))]
public sealed class GameOverScreen : MonoBehaviour
{
    [SerializeField] Canvas gameplay;
    [SerializeField] GameObject overlay;
    [SerializeField] Image firstRow;
    [SerializeField] Button restart;

    Health health;
    Font uiFont;
    bool finished;
    float savedScale;

    void Awake()
    {
        health = GetComponent<Health>();
        overlay.SetActive(false);
        restart.onClick.AddListener(Restart);
    }

    void OnEnable() => health.Damaged += CheckDeath;

    void OnDisable()
    {
        health.Damaged -= CheckDeath;
        if (finished) Time.timeScale = savedScale;
    }

    void CheckDeath()
    {
        if (finished || health.CurrentHealth > 0) return;
        finished = true;
        // Finish any slow motion before freezing the stage.
        GetComponent<DragSlashSkill>().enabled = false;
        GetComponent<PlayerMovement>().enabled = false;
        GetComponent<PlayerMouseLook>().enabled = false;
        GetComponent<PlayerTelekinesis>().enabled = false;
        GetComponent<SkillAimPreview>().enabled = false;
        savedScale = Time.timeScale;
        Time.timeScale = 0;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        gameplay.enabled = false;
        uiFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic Bold", "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 24);
        foreach (var label in overlay.GetComponentsInChildren<Text>(true))
            if (label.fontSize < 40) label.font = uiFont;
        overlay.SetActive(true);
        BuildRows();
    }

    void Restart()
    {
        if (!finished || !restart.interactable) return;
        restart.interactable = false;
        Time.timeScale = savedScale;
        SceneManager.LoadScene(gameObject.scene.buildIndex);
    }

    // Placeholder rows for the UI. No player records are read or saved.
    readonly (string name, int score)[] Examples =
    {
        ("새벽별", 3250), ("Orion", 2910), ("푸른달", 2640), ("Vega", 2390),
        ("은하수", 2050), ("Nova", 1810), ("별빛", 1540), ("Atlas", 1230),
        ("유성", 980), ("Luna", 720)
    };

    void BuildRows()
    {
        for (int i = 0; i < Examples.Length; i++)
        {
            var row = i == 0 ? firstRow : Instantiate(firstRow, firstRow.transform.parent);
            row.name = $"Rank {i + 1}";
            row.rectTransform.anchoredPosition = firstRow.rectTransform.anchoredPosition - Vector2.up * (36 * i);
            if (i % 2 == 1) row.color = new Color32(24, 37, 56, 255);
            row.transform.Find("Name").GetComponent<Text>().text = Examples[i].name;
            row.transform.Find("Score").GetComponent<Text>().text = Examples[i].score.ToString("N0");
            var number = row.transform.Find("Rank").GetComponent<Text>();
            number.text = $"{i + 1}.";
            number.color = i switch
            {
                0 => new Color32(255, 208, 99, 255),
                1 => new Color32(208, 221, 239, 255),
                2 => new Color32(243, 159, 113, 255),
                _ => new Color32(147, 168, 198, 255)
            };
        }
    }

    void OnDestroy()
    {
        if (uiFont) Destroy(uiFont);
    }
}
