using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using Dino.Utility.Audio;

public class PlayerController : MonoBehaviour
{
    private static readonly int IdleStateHash = Animator.StringToHash("Player_Idle");
    private static readonly int FlyStateHash = Animator.StringToHash("Player_Fly");
    private static readonly int FallStateHash = Animator.StringToHash("Player_Fall");
    private static readonly int ShootStateHash = Animator.StringToHash("Player_Shoot");
    private static readonly int HitStateHash = Animator.StringToHash("Player_Hit");

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float fallSpeed = 5f;
    [SerializeField] private float minY = -4f;
    [SerializeField] private float maxY = 3f;

    [Header("Combat Settings")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float fireRate = 0.2f;

    [Header("Power-Up Settings")]
    [SerializeField] private GameObject shieldVisual;
    [SerializeField] private Color shieldedTint = new Color(0.55f, 0.9f, 1f, 1f);
    [SerializeField] private float defaultWeaponBoostDuration = 5.5f;
    [SerializeField] private float boostedFireRateMultiplier = 0.6f;
    [SerializeField] private bool enableTripleShotDuringBoost = true;
    [SerializeField] private float tripleShotSpreadAngle = 15f;

    private Transform cachedTransform;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private Color defaultSpriteColor = Color.white;

    private float nextFireTime;
    private bool isMovingUp;
    private float animationLockUntil;
    private int currentAnimationHash;

    private bool hasShield;
    private bool isWeaponBoostActive;
    private float weaponBoostEndTime;
    private Coroutine weaponBoostCoroutine;

    public bool HasShield => hasShield;
    public bool IsWeaponBoostActive => isWeaponBoostActive;

    private void Awake()
    {
        cachedTransform = transform;
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            defaultSpriteColor = spriteRenderer.color;
        }

        UpdateShieldVisual();
    }

    private void OnDisable()
    {
        isWeaponBoostActive = false;
        weaponBoostCoroutine = null;
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;

        HandleInput();
        MovePlayer();
        UpdateMovementAnimation();
    }

    private void HandleInput()
    {
        EventSystem eventSystem = EventSystem.current;
        float halfScreenWidth = Screen.width * 0.5f;

#if UNITY_EDITOR
        if (eventSystem != null && eventSystem.IsPointerOverGameObject()) return;
#endif
        int touchCount = Input.touchCount;
        for (int i = 0; i < touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (eventSystem != null && eventSystem.IsPointerOverGameObject(touch.fingerId)) continue;
            if (touch.phase != TouchPhase.Began) continue;

            if (touch.position.x < halfScreenWidth) isMovingUp = !isMovingUp;
            else TryShoot();
        }
#if UNITY_EDITOR
        if (Input.GetMouseButtonDown(0))
        {
            if (Input.mousePosition.x < halfScreenWidth) isMovingUp = !isMovingUp;
            else TryShoot();
        }
#endif
    }

    private void MovePlayer()
    {
        float currentSpeed = isMovingUp ? moveSpeed : -fallSpeed;
        Vector3 newPosition = cachedTransform.position;
        newPosition.y = Mathf.Clamp(newPosition.y + currentSpeed * Time.deltaTime, minY, maxY);
        cachedTransform.position = newPosition;
    }

    private void UpdateMovementAnimation()
    {
        if (Time.time < animationLockUntil) return;

        bool reachedUpperLimit = isMovingUp && cachedTransform.position.y >= maxY;
        if (reachedUpperLimit)
        {
            PlayAnimation(IdleStateHash);
            return;
        }

        PlayAnimation(isMovingUp ? FlyStateHash : FallStateHash);
    }

    private void TryShoot()
    {
        if (Time.time < nextFireTime || projectilePrefab == null || firePoint == null) return;

        float currentFireRate = isWeaponBoostActive
            ? fireRate * boostedFireRateMultiplier
            : fireRate;

        if (isWeaponBoostActive && enableTripleShotDuringBoost)
        {
            SpawnProjectile(0f);
            SpawnProjectile(tripleShotSpreadAngle);
            SpawnProjectile(-tripleShotSpreadAngle);
        }
        else
        {
            SpawnProjectile(0f);
        }

        nextFireTime = Time.time + currentFireRate;
        PlayLockedAnimation(ShootStateHash, 0.24f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("Shoot");
    }

    private void SpawnProjectile(float zRotation)
    {
        Quaternion rotation = zRotation == 0f
            ? Quaternion.identity
            : Quaternion.Euler(0f, 0f, zRotation);

        Instantiate(projectilePrefab, firePoint.position, rotation);
    }

    public void ActivateShield()
    {
        hasShield = true;
        UpdateShieldVisual();
    }

    public bool TryAbsorbHitWithShield()
    {
        if (!hasShield) return false;

        hasShield = false;
        UpdateShieldVisual();
        return true;
    }

    public void ActivateWeaponBoost(float duration)
    {
        float effectiveDuration = duration > 0f ? duration : defaultWeaponBoostDuration;
        weaponBoostEndTime = Time.time + effectiveDuration;

        if (weaponBoostCoroutine == null)
        {
            weaponBoostCoroutine = StartCoroutine(WeaponBoostRoutine());
        }
    }

    private IEnumerator WeaponBoostRoutine()
    {
        isWeaponBoostActive = true;

        while (Time.time < weaponBoostEndTime)
        {
            yield return null;
        }

        isWeaponBoostActive = false;
        weaponBoostCoroutine = null;
    }

    private void UpdateShieldVisual()
    {
        if (shieldVisual != null)
        {
            shieldVisual.SetActive(hasShield);
        }
        else if (spriteRenderer != null)
        {
            spriteRenderer.color = hasShield ? shieldedTint : defaultSpriteColor;
        }
    }

    public void PlayHitAnimation() => PlayLockedAnimation(HitStateHash, 0.36f);

    private void PlayLockedAnimation(int stateHash, float duration)
    {
        animationLockUntil = Time.time + duration;
        PlayAnimation(stateHash);
    }

    private void PlayAnimation(int stateHash)
    {
        if (animator == null || currentAnimationHash == stateHash) return;
        animator.Play(stateHash, 0, 0f);
        currentAnimationHash = stateHash;
    }
}
