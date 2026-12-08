using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("Spawning Setup")]
    [SerializeField] private GameObject[] enemyPrefabs;
    [SerializeField] private float spawnRate = 2f;
    [SerializeField] private float minY = -4f;
    [SerializeField] private float maxY = 3f;

    [Header("Difficulty Progression")]
    [SerializeField] private float minSpawnRate = 0.65f;
    [SerializeField] private float spawnRateDecreasePerPoint = 0.03f;

    private Transform cachedTransform;
    private float nextSpawnTime;

    private void Awake()
    {
        cachedTransform = transform;
    }

    private void Update()
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0) return;
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

        if (Time.time >= nextSpawnTime)
        {
            Spawn();
            nextSpawnTime = Time.time + GetCurrentSpawnInterval();
        }
    }

    private float GetCurrentSpawnInterval()
    {
        int currentScore = GameManager.Instance != null ? GameManager.Instance.CurrentScore : 0;
        float scaledInterval = spawnRate - (currentScore * spawnRateDecreasePerPoint);
        return Mathf.Max(minSpawnRate, scaledInterval);
    }

    private void Spawn()
    {
        int randomIndex = Random.Range(0, enemyPrefabs.Length);
        GameObject prefabToSpawn = enemyPrefabs[randomIndex];
        if (prefabToSpawn == null) return;

        float randomY = Random.Range(minY, maxY);
        Vector3 spawnPos = new Vector3(cachedTransform.position.x, randomY, 0f);
        Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
    }
}
