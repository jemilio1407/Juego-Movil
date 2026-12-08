using UnityEngine;
using TMPro;
using Dino.Utility.Audio;

public class GameManager : MonoBehaviour
{
    private const string HighScoreKey = "HighScore";

    public static GameManager Instance { get; private set; }

    [Header("UI Elements")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private GameObject[] hearts;
    [SerializeField] private TMP_Text extraLivesText;

    [Header("Session Stats")]
    [SerializeField] private int playerHealth = 3;
    [Tooltip("Optional upper limit for total lives. Set to 0 or less for unlimited extra lives.")]
    [SerializeField] private int maxLivesLimit = 0;

    [Header("Scene References")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private EnemySpawner enemySpawner;

    private int score;
    private int highScore;
    private bool isGameOver;
    private bool hasPendingHighScoreSave;
    private int lastDisplayedExtraLives = -1;

    public int CurrentScore => score;
    public int HighScore => highScore;
    public int CurrentHealth => playerHealth;
    public int MaxLivesLimit => maxLivesLimit;
    public bool IsGameOver => isGameOver;

    private void Awake()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;

        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        LoadHighScore();
    }

    private void Start()
    {
        Time.timeScale = 1f;

        if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
        if (enemySpawner == null) enemySpawner = FindAnyObjectByType<EnemySpawner>();

        playerHealth = maxLivesLimit > 0
            ? Mathf.Clamp(playerHealth, 0, maxLivesLimit)
            : Mathf.Max(0, playerHealth);

        UpdateScoreUI();
        UpdateHeartsUI();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySound("BGM");
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            SaveHighScoreIfNeeded();
        }
    }

    private void OnApplicationQuit()
    {
        SaveHighScoreIfNeeded();
    }

    public void AddScore(int amount)
    {
        if (isGameOver || amount <= 0) return;

        score += amount;
        if (score > highScore)
        {
            highScore = score;
            PlayerPrefs.SetInt(HighScoreKey, highScore);
            hasPendingHighScoreSave = true;
        }

        UpdateScoreUI();
    }

    public bool RestoreHealth(int amount)
    {
        if (isGameOver || amount <= 0) return false;
        if (maxLivesLimit > 0 && playerHealth >= maxLivesLimit) return false;

        playerHealth += amount;
        if (maxLivesLimit > 0)
        {
            playerHealth = Mathf.Min(playerHealth, maxLivesLimit);
        }

        UpdateHeartsUI();
        return true;
    }

    private void UpdateScoreUI()
    {
        if (scoreText != null)
        {
            scoreText.text = score.ToString("000");
        }
        else
        {
            Debug.LogWarning("Score Text is not assigned in GameManager.");
        }
    }

    public void TakeDamage(int amount)
    {
        if (isGameOver || amount <= 0) return;

        playerHealth = Mathf.Max(0, playerHealth - amount);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySound("Damage");
        }

        UpdateHeartsUI();

        if (playerHealth <= 0)
        {
            HandleGameOver();
        }
    }

    private void HandleGameOver()
    {
        isGameOver = true;
        SaveHighScoreIfNeeded();

        if (UIManager.Instance != null)
        {
            GameOverUI gameOverUI = UIManager.Instance.GetWindow("gameover") as GameOverUI;
            if (gameOverUI != null)
            {
                gameOverUI.SetupScore(score, highScore);
            }

            UIManager.Instance.ShowWindow("gameover");
        }
        else
        {
            Debug.LogError("UIManager was not found in the scene.");
        }

        if (playerController != null) playerController.gameObject.SetActive(false);
        if (enemySpawner != null) enemySpawner.gameObject.SetActive(false);

        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        for (int i = 0; i < enemies.Length; i++)
        {
            Destroy(enemies[i]);
        }

        PowerUp.DestroyAllActive();
    }

    private void LoadHighScore()
    {
        highScore = PlayerPrefs.GetInt(HighScoreKey, 0);
    }

    private void SaveHighScoreIfNeeded()
    {
        if (!hasPendingHighScoreSave) return;

        PlayerPrefs.Save();
        hasPendingHighScoreSave = false;
    }

    private void UpdateHeartsUI()
    {
        int baseHeartsCount = hearts != null && hearts.Length > 0 ? hearts.Length : 3;

        if (hearts != null)
        {
            for (int i = 0; i < hearts.Length; i++)
            {
                if (hearts[i] != null)
                {
                    hearts[i].SetActive(i < playerHealth);
                }
            }
        }

        if (extraLivesText != null)
        {
            int extraLives = playerHealth - baseHeartsCount;
            bool hasExtraLives = extraLives > 0;

            if (extraLivesText.gameObject.activeSelf != hasExtraLives)
            {
                extraLivesText.gameObject.SetActive(hasExtraLives);
            }

            if (hasExtraLives)
            {
                if (extraLives != lastDisplayedExtraLives)
                {
                    extraLivesText.SetText("+{0}", extraLives);
                    lastDisplayedExtraLives = extraLives;
                }
            }
            else
            {
                lastDisplayedExtraLives = 0;
            }
        }
    }

    public void PauseGame()
    {
        if (isGameOver) return;

        Time.timeScale = 0f;

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowWindow("pause");
        }
    }

    public void ResumeGame()
    {
        Time.timeScale = 1f;
    }
}
