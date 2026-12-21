using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneController : MonoBehaviour
{
    public int GetCurrentScene() => SceneManager.GetActiveScene().buildIndex;
    public static bool HasNext => SceneManager.GetActiveScene().buildIndex + 1 < SceneManager.sceneCountInBuildSettings;

    public void LoadNextScene() => LoadConcreteLevel(HasNext ? GetCurrentScene() + 1 : 0);
    public void LoadMainMenu() => LoadConcreteLevel(0);
    public void LoadCurrentScene()
    {
        if (ToyBoard.Practice) ToyBoard.Load(ToyBoard.Seed);
        else LoadConcreteLevel(GetCurrentScene());
    }

    public void LoadLastLevel()
    {
        int level = Mathf.Clamp(PlayerPrefs.GetInt("LastLevel", 1), 1, SceneManager.sceneCountInBuildSettings - 1);
        LoadConcreteLevel(level);
    }

    public void LoadConcreteLevel(int index)
    {
        if (index < 0 || index >= SceneManager.sceneCountInBuildSettings) return;
        Time.timeScale = 1f;
        SceneManager.LoadScene(index);
    }
}
