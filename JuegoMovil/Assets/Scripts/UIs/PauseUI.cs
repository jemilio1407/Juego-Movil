using NaughtyAttributes;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseUI : UIWindow
{
    public void OnPlayClicked()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResumeGame();
        }
        else
        {
            Time.timeScale = 1f;
        }

        Hide();
    }

    public void OnMenuClicked()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    public void OnSettingsClicked()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowWindow("settings");
        }
        else
        {
            Debug.LogError("UIManager was not found to open Settings.");
        }
    }

    #region Test Methods

    [Button("Test Show")]
    private void TestShow()
    {
        Show();
    }

    [Button("Test Hide")]
    private void TestHide()
    {
        Hide();
    }

    #endregion
}
