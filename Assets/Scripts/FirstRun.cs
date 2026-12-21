using UnityEngine;

public class FirstRun : MonoBehaviour
{
    public GameObject tutorial;
    private void Start()
    {
        if (PlayerPrefs.HasKey("FirstRun")) return;
        FindFirstObjectByType<TimeManager>().ShowTutorial();
        if (FindFirstObjectByType<ToyHud>()) return;
        Instantiate(tutorial, GetComponentInParent<Canvas>().transform);
    }
}
