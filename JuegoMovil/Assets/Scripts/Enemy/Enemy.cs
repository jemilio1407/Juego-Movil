using UnityEngine;

public enum EnemyType
{
    Normal,
    Tank,
    Wave,
    Fast
}

public class Enemy : MonoBehaviour
{
    private static readonly int FlyStateHash = Animator.StringToHash("Enemy_Fly");
    private static readonly int HitStateHash = Animator.StringToHash("Enemy_Hit");
    private static readonly int DeathStateHash = Animator.StringToHash("Enemy_Death");

    [Header("Enemy Type")]
    [SerializeField] private EnemyType enemyType = EnemyType.Normal;

    [Header("Stats")]
    [SerializeField] private int maxHealth = 3;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private int scoreValue = 1;
    [SerializeField] private float maxLifetime = 15f;

    [Header("Wave Movement Settings")]
    [SerializeField] private float waveAmplitude = 1.25f;
    [SerializeField] private float waveFrequency = 3f;
    [SerializeField] private float minVerticalBound = -4f;
    [SerializeField] private float maxVerticalBound = 3f;

    [Header("Fast Movement Settings")]
    [SerializeField] private float fastSpeedMultiplier = 2f;

    [Header("Power-Up Drops")]
    [SerializeField] private GameObject[] powerUpPrefabs;
    [SerializeField, Range(0f, 1f)] private float dropChance = 0.15f;
    [SerializeField, Range(0f, 1f)] private float tankDropChance = 0.45f;

    private Transform cachedTransform;
    private Animator animator;
    private Collider2D enemyCollider;
    private int currentHealth;
    private bool isDead;
    private float reactionUntil;
    private int currentAnimationHash;
    private float spawnY;
    private float waveElapsedTime;

    public EnemyType Type => enemyType;

    private void Awake()
    {
        cachedTransform = transform;
        animator = GetComponent<Animator>();
        enemyCollider = GetComponent<Collider2D>();
    }

    private void Start()
    {
        currentHealth = maxHealth;
        spawnY = cachedTransform.position.y;
        waveElapsedTime = 0f;
        Destroy(gameObject, maxLifetime);
    }

    private void Update()
    {
        if (isDead) return;

        MoveEnemy();

        if (Time.time >= reactionUntil)
        {
            PlayAnimation(FlyStateHash);
        }
    }

    private void MoveEnemy()
    {
        float deltaTime = Time.deltaTime;
        float horizontalSpeed = enemyType == EnemyType.Fast
            ? moveSpeed * fastSpeedMultiplier
            : moveSpeed;

        Vector3 position = cachedTransform.position;
        position.x -= horizontalSpeed * deltaTime;

        if (enemyType == EnemyType.Wave)
        {
            waveElapsedTime += deltaTime;
            float targetY = spawnY + Mathf.Sin(waveElapsedTime * waveFrequency) * waveAmplitude;
            position.y = Mathf.Clamp(targetY, minVerticalBound, maxVerticalBound);
        }

        cachedTransform.position = position;
    }

    public void TakeDamage(int damage)
    {
        if (isDead) return;

        currentHealth -= damage;
        if (currentHealth <= 0)
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddScore(scoreValue);
            }

            TryDropPowerUp();
            Die();
            return;
        }

        reactionUntil = Time.time + 0.18f;
        PlayAnimation(HitStateHash);
    }

    private void TryDropPowerUp()
    {
        if (powerUpPrefabs == null || powerUpPrefabs.Length == 0) return;

        float effectiveDropChance = enemyType == EnemyType.Tank ? tankDropChance : dropChance;
        if (Random.value > effectiveDropChance) return;

        int randomIndex = Random.Range(0, powerUpPrefabs.Length);
        GameObject selectedPrefab = powerUpPrefabs[randomIndex];
        if (selectedPrefab != null)
        {
            Instantiate(selectedPrefab, cachedTransform.position, Quaternion.identity);
        }
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        if (enemyCollider != null) enemyCollider.enabled = false;
        PlayAnimation(DeathStateHash);
        Destroy(gameObject, 0.34f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isDead) return;

        if (other.CompareTag("Player"))
        {
            bool damageAbsorbed = false;
            if (other.TryGetComponent(out PlayerController player))
            {
                damageAbsorbed = player.TryAbsorbHitWithShield();
                if (!damageAbsorbed)
                {
                    player.PlayHitAnimation();
                }
            }

            if (!damageAbsorbed && GameManager.Instance != null)
            {
                GameManager.Instance.TakeDamage(1);
            }

            Die();
        }
        else if (other.CompareTag("BoundaryLimit"))
        {
            isDead = true;
            if (enemyCollider != null) enemyCollider.enabled = false;
            Destroy(gameObject);
        }
    }

    private void PlayAnimation(int stateHash)
    {
        if (animator == null || currentAnimationHash == stateHash) return;
        animator.Play(stateHash, 0, 0f);
        currentAnimationHash = stateHash;
    }
}
