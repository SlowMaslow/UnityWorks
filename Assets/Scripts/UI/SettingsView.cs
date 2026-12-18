using UnityEngine;
using UnityEngine.UI;

public sealed class SettingsView : MonoBehaviour
{
    [SerializeField] Button open, close, english, russian;
    [SerializeField] GameObject panel;
    [SerializeField] Text title, language;
    [SerializeField] Channel music, effects;

    [System.Serializable]
    sealed class Channel
    {
        public Button toggle;
        public Slider slider;
        public Text label, percent;
        public RectTransform knob;

        public void Bind(AudioPreferences prefs)
        {
            toggle.onClick.AddListener(() =>
            {
                prefs.Enabled = !prefs.Enabled;
                Refresh(prefs);
                PlayerPrefs.Save();
            });
            slider.onValueChanged.AddListener(value =>
            {
                prefs.Volume = value / 100f;
                percent.text = Mathf.RoundToInt(value) + "%";
            });
        }

        public void Refresh(AudioPreferences prefs)
        {
            int value = Mathf.RoundToInt(prefs.Volume * 100);
            slider.SetValueWithoutNotify(value);
            percent.text = value + "%";
            bool on = prefs.Enabled;
            knob.anchoredPosition = new Vector2(on ? 16 : -16, 0);
            toggle.image.color = on ? new Color32(84,214,194,255) : new Color32(77,102,142,255);
            slider.interactable = on;
            slider.fillRect.GetComponent<Image>().color = on
                ? new Color32(255,202,85,255) : new Color32(98,123,159,255);
        }
    }

    void Awake()
    {
        panel.SetActive(false);
        open.onClick.AddListener(() => { Refresh(); panel.SetActive(true); });
        close.onClick.AddListener(() => { ArcadeWindow.Close(panel); PlayerPrefs.Save(); });
        english.onClick.AddListener(() => GameLanguage.SetRussian(false));
        russian.onClick.AddListener(() => GameLanguage.SetRussian(true));
        music.Bind(AudioPreferences.Music);
        effects.Bind(AudioPreferences.Effects);
    }

    void OnEnable() => GameLanguage.Changed += Refresh;

    void OnDisable()
    {
        GameLanguage.Changed -= Refresh;
        if (panel && panel.activeSelf) PlayerPrefs.Save();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && panel.activeSelf) PlayerPrefs.Save();
    }

    void Refresh()
    {
        title.text = GameLanguage.Text("SETTINGS", "НАСТРОЙКИ");
        language.text = GameLanguage.Text("Language", "Язык");
        music.label.text = GameLanguage.Text("Music", "Музыка");
        effects.label.text = GameLanguage.Text("Sound effects", "Звуки");
        english.interactable = GameLanguage.Russian;
        russian.interactable = !GameLanguage.Russian;
        music.Refresh(AudioPreferences.Music);
        effects.Refresh(AudioPreferences.Effects);
    }
}
