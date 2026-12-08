using System.Collections.Generic;
using UnityEngine;
using Dino.Utility.Audio;

public enum PowerUpType
{
    Shield,
    RapidTripleFire,
    ExtraHeart
}

public class PowerUp : MonoBehaviour
{
    private static readonly List<PowerUp> ActivePowerUps = new List<PowerUp>(16);

    [Header("Power-Up Settings")]
    [SerializeField] private PowerUpType powerUpType = PowerUpType.Shield;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float effectDuration = 5.5f;
    [SerializeField] private float maxLifetime = 15f;
    [SerializeField] private string pickupSoundName = "click1";

    private Transform cachedTransform;
    private Collider2D powerUpCollider;
    private bool isCollected;

    public PowerUpType Type => powerUpType;

    public static void DestroyAllActive()
    {
        for (int i = ActivePowerUps.Count - 1; i >= 0; i--)
        {
            PowerUp powerUp = ActivePowerUps[i];
            if (powerUp != null)
            {
                Destroy(powerUp.gameObject);
            }
        }

        ActivePowerUps.Clear();
    }

    private void Awake()
    {
        cachedTransform = transform;
        powerUpCollider = GetComponent<Collider2D>();
    }

    private void OnEnable()
    {
        ActivePowerUps.Add(this);
    }

    private void OnDisable()
    {
        ActivePowerUps.Remove(this);
    }

    private void Start()
    {
        Destroy(gameObject, maxLifetime);
    }

    private void Update()
    {
        if (isCollected) return;

        Vector3 position = cachedTransform.position;
        position.x -= moveSpeed * Time.deltaTime;
        cachedTransform.position = position;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isCollected) return;

        if (other.CompareTag("Player"))
        {
            isCollected = true;
            if (powerUpCollider != null) powerUpCollider.enabled = false;

            ApplyEffect(other);

            if (!string.IsNullOrEmpty(pickupSoundName) && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound(pickupSoundName);
            }

            Destroy(gameObject);
        }
        else if (other.CompareTag("BoundaryLimit"))
        {
            isCollected = true;
            if (powerUpCollider != null) powerUpCollider.enabled = false;
            Destroy(gameObject);
        }
    }

    private void ApplyEffect(Collider2D playerCollider)
    {
        switch (powerUpType)
        {
            case PowerUpType.Shield:
                if (playerCollider.TryGetComponent(out PlayerController shieldPlayer))
                {
                    shieldPlayer.ActivateShield();
                }
                break;

            case PowerUpType.RapidTripleFire:
                if (playerCollider.TryGetComponent(out PlayerController boostPlayer))
                {
                    boostPlayer.ActivateWeaponBoost(effectDuration);
                }
                break;

            case PowerUpType.ExtraHeart:
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.RestoreHealth(1);
                }
                break;
        }
    }
}
