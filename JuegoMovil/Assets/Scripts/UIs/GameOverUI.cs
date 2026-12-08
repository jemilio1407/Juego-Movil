using NaughtyAttributes;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class GameOverUI : UIWindow
{
    [Header("Game Over Elements")]
    [SerializeField] private TMP_Text finalScoreText;
    [SerializeField] private TMP_Text highScoreText;

    public void SetupScore(int score)
    {
        int savedHighScore = GameManager.Instance != null ? GameManager.Instance.HighScore : score;
        SetupScore(score, savedHighScore);
    }

    public void SetupScore(int score, int highScore)
    {
        if (finalScoreText != null)
        {
            finalScoreText.text = "Score: " + score.ToString("000");
        }

        SetupHighScore(highScore);
    }

    public void SetupHighScore(int highScore)
    {
        if (highScoreText != null)
        {
            highScoreText.text = "Best: " + highScore.ToString("000");
        }
    }

    public void OnRetryClicked()
    {
        Time.timeScale = 1f;

        Hide();

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void OnMainMenuClicked()
    {
        Time.timeScale = 1f;

        SceneManager.LoadScene("MainMenu");
    }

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
}
