using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text)), DisallowMultipleComponent]
public sealed class LocalizedLabel : MonoBehaviour
{
    [TextArea] public string english, russian;
    Text label;

    void OnEnable()
    {
        GameLanguage.Changed += Refresh;
        if (english != null || russian != null) Refresh();
    }

    void OnDisable() => GameLanguage.Changed -= Refresh;

    void Refresh()
    {
        if (!label) label = GetComponent<Text>();
        label.text = GameLanguage.Text(english, russian);
    }

    public void Set(string en, string ru)
    {
        english = en;
        russian = ru;
        Refresh();
    }
}

public static class LabelTranslation
{
    // Keep both variants of the last message so changing language never replays a transaction or animation.
    public static void SetLocalized(this Text label, string en, string ru)
    {
        if (!label.TryGetComponent(out LocalizedLabel binding))
            binding = label.gameObject.AddComponent<LocalizedLabel>();
        binding.Set(en, ru);
    }
}
