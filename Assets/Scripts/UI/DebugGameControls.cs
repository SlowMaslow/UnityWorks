using UnityEngine;
using UnityEngine.UI;

/// <summary>Development helpers with no scene references in the reusable prefab.</summary>
public sealed class DebugGameControls : MonoBehaviour
{
    [SerializeField] private Button finishButton;
    [SerializeField] private Button tutorialButton;
    void Awake()
    {
        gameObject.SetActive(Application.isEditor || Debug.isDebugBuild);
        finishButton.onClick.AddListener(() => LevelManager.Instance?.CompleteLevel());
        tutorialButton.onClick.AddListener(() => FindFirstObjectByType<ClimbUp.Tutorial.TutorialPlayer>()?.DebugResetTutorial());
    }
}
