using UnityEngine;

public class TutorialClick : MonoBehaviour
{
    public void PausedChanger() => FindFirstObjectByType<TimeManager>().DismissTutorial();
}
