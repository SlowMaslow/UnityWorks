using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelLimits : MonoBehaviour
{
    public float Gold, Silver, Bronze;
    [SerializeField] private EndLevelScript endLevelScript;

    public static int Hundredths(float seconds) => Mathf.RoundToInt(seconds * 100f);

    private void Start()
    {
        string level = SceneManager.GetActiveScene().name;
        SetLimit("bronze", Bronze);
        SetLimit("silver", Silver);
        SetLimit("gold", Gold);

        void SetLimit(string medal, float seconds)
        {
            GameObject.Find(medal + "Time").GetComponent<Text>().text = $"{seconds} sec";
            PlayerPrefs.SetFloat($"{level} {medal}", seconds);
        }
    }

    public void ShowFailure() => endLevelScript.EndLevel();
}
