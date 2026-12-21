using UnityEngine;
using UnityEngine.SceneManagement;

public class WinScript : MonoBehaviour
{
    public void SaveResults(int hundredths)
    {
        var scene = SceneManager.GetActiveScene();
        string key = ToyBoard.Practice ? ToyBoard.RecordKey : scene.name + " time";
        float seconds = hundredths / 100f;
        if (!PlayerPrefs.HasKey(key) || seconds < PlayerPrefs.GetFloat(key))
            PlayerPrefs.SetFloat(key, seconds);

        if (ToyBoard.Practice)
        {
            PlayerPrefs.Save();
            return;
        }
        int last = SceneManager.sceneCountInBuildSettings - 1;
        int furthest = Mathf.Clamp(PlayerPrefs.GetInt("LastLevel", 1), 1, last);
        PlayerPrefs.SetInt("LastLevel", Mathf.Max(furthest, Mathf.Min(scene.buildIndex + 1, last)));
        PlayerPrefs.Save();
    }
}
