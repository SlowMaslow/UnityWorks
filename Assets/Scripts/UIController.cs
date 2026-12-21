using UnityEngine;
using UnityEngine.UI;

public class UIController : MonoBehaviour
{
    [SerializeField] private GameObject WinWindow;
    [SerializeField] private GameObject FailWindow;
    [SerializeField] private Text LevelUI;

    private void Awake() => ToyBoard.Install();

    private void Start()
    {
        LevelUI.text = $"LEVEL: {FindFirstObjectByType<SceneController>().GetCurrentScene()}";
        if (!SceneController.HasNext)
        {
            var next = WinWindow.transform.Find("Continue");
            next.gameObject.SetActive(false);
            var menu = (RectTransform)WinWindow.transform.Find("MainMenu");
            menu.anchoredPosition = new Vector2(0, menu.anchoredPosition.y);
            WinWindow.transform.Find("Text").GetComponent<Text>().text = "FINISH";
        }
    }
}
