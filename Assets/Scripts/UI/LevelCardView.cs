using UnityEngine;
using UnityEngine.UI;

public sealed class LevelCardView : MonoBehaviour
{
    public Button button;
    public Text number;
    public Text state;
    public Graphic[] stars;
    public void Bind(int level, bool unlocked, int earned, UnityEngine.Events.UnityAction click)
    {
        number.text=level.ToString("00");
        state.SetLocalized(unlocked ? "PLAY" : "LOCKED", unlocked ? "ВПЕРЁД!" : "ЗАКРЫТО");
        button.interactable=unlocked;
        for(int i=0;i<stars.Length;i++) stars[i].color=i<earned ? Color.white : new Color(.3f,.4f,.56f,.6f);
        button.onClick.RemoveAllListeners();
        if(unlocked) button.onClick.AddListener(click);
    }
}
