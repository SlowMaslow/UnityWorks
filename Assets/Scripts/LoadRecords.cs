using UnityEngine;
using UnityEngine.UI;

public class LoadRecords : MonoBehaviour
{
    [SerializeField] private string level;
    [SerializeField] private string parameter;
    [SerializeField] private Text TimeText;
    [SerializeField] private Sprite[] images;
    [SerializeField] private Image Bronze, Silver, Gold;

    private void Start()
    {
        string key = $"{level} {parameter}";
        bool recorded = PlayerPrefs.HasKey(key);
        int best = LevelLimits.Hundredths(PlayerPrefs.GetFloat(key));
        TimeText.text = recorded ? $"{best / 100f:0.00} sec" : "-";
        Bronze.sprite = Medal("bronze", 1);
        Silver.sprite = Medal("silver", 2);
        Gold.sprite = Medal("gold", 3);

        Sprite Medal(string name, int index)
        {
            int target = LevelLimits.Hundredths(PlayerPrefs.GetFloat($"{level} {name}"));
            return images[recorded && best <= target ? index : 0];
        }
    }
}
