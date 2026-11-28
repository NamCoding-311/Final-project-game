using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Điều khiển khẩu súng xoay 360 độ theo con trỏ chuột, hỗ trợ hoạt ảnh bắn (Muzzle Flash, vỏ đạn, giật nòng) và bắn đạn từ FirePoint
public class PlayerShooting : MonoBehaviour
{
    [Header("Weapon Configuration")]
    // Dữ liệu loại súng đang cầm (AR, Shotgun, Sniper, Pistol...)
    [SerializeField] private WeaponData currentWeapon;
    [Tooltip("Danh sách súng dùng để tự nạp khẩu súng đã trang bị trong Garage Armory khi xuống xe.")]
    [SerializeField] private List<WeaponData> campaignWeaponCatalog = new List<WeaponData>();
    [Tooltip("Danh sách súng xe theo thứ tự nâng cấp Garage. Tách biệt với Armory súng cầm tay.")]
    [SerializeField] private List<WeaponData> vehicleUpgradeWeaponCatalog = new List<WeaponData>();

    [Header("Gun Transforms")]
    // Transform của tay cầm/báng súng (xoay quanh điểm này)
    [SerializeField] private Transform gunHolder;

    // Vị trí đầu nòng súng nơi đạn sinh ra (nằm bên trong GunHolder)
    [SerializeField] private Transform firePoint;

    // SpriteRenderer của khẩu súng (để hiển thị và lật súng khi quay sang trái)
    [SerializeField] private SpriteRenderer gunSpriteRenderer;

    // Bộ điều khiển hoạt ảnh lóe lửa, vỏ đạn và giật nòng của súng
    [SerializeField] private GunVisualAnimator gunVisualAnimator;

    [Header("Audio")]
    [SerializeField] private AudioSource shootAudioSource;

    [Header("Muzzle Flash & Sparks (Hiệu ứng tia lửa & tàn lửa)")]
    // GameObject hiển thị tia lửa nòng súng tại FirePoint
    [SerializeField] private GameObject muzzleFlashObject;

    // ParticleSystem sinh tàn lửa vàng cam tóe ra khi bắn
    [SerializeField] private ParticleSystem muzzleSparkParticles;

    // Sprite tia lửa lóe sáng
    [SerializeField] private Sprite muzzleFlashSprite;

    // Thời gian tồn tại của tia lửa lóe sáng mỗi lần bắn (giây)
    [SerializeField] private float muzzleFlashDuration = 0.045f;

    [Header("Dynamic Recoil & Spray Spread (Độ tản đạn khi sấy lâu)")]
    [Tooltip("Bật/Tắt cơ chế tản đạn tăng dần khi sấy liên tục")]
    [SerializeField] private bool enableDynamicRecoil = true;

    [Tooltip("Độ nở tâm cộng dồn sau mỗi viên đạn bắn ra (độ)")]
    [SerializeField] private float spreadIncreasePerShot = 1.35f;

    [Tooltip("Góc tản đạn tối đa khi sấy kịch kim (độ)")]
    [SerializeField] private float maxRecoilSpread = 15f;

    [Tooltip("Tốc độ hồi tâm khi ngừng bắn (độ/giây)")]
    [SerializeField] private float recoilRecoverySpeed = 26f;

    [Tooltip("Độ rung lắc ngẫu nhiên của nòng súng khi sấy")]
    [Range(0f, 0.5f)]
    [SerializeField] private float gunShakeFactor = 0.18f;

    private float _nextFireTime;
    private Camera _cam;
    private Coroutine _flashRoutine;
    private float _currentRecoilSpread = 0f;
    private float _lastFireTime = 0f;

    public float CurrentRecoilSpread => _currentRecoilSpread;

    private void Start()
    {
        _cam = Camera.main;
        if (GetComponent<OnFootPlayerController>() != null)
        {
            ApplyEquippedCampaignWeaponIfOnFoot();
        }
        else
        {
            ApplyGarageVehicleWeaponUpgrade();
        }

        if (shootAudioSource == null)
        {
            GameObject audioObject = new GameObject("ShootingAudio");
            audioObject.transform.SetParent(transform, false);
            shootAudioSource = audioObject.AddComponent<AudioSource>();
        }
        shootAudioSource.playOnAwake = false;
        shootAudioSource.spatialBlend = 0f;

        // Tự động tìm các đối tượng con nếu chưa kéo trong Inspector
        if (gunHolder == null)
        {
            Transform found = transform.Find("GunHolder") ?? transform.Find("Gun");
            if (found != null) gunHolder = found;
        }

        if (gunHolder != null)
        {
            gunHolder.gameObject.SetActive(true);

            if (gunSpriteRenderer == null)
            {
                gunSpriteRenderer = gunHolder.GetComponentInChildren<SpriteRenderer>(true);
            }

            if (firePoint == null)
            {
                Transform foundFp = gunHolder.Find("FirePoint");
                if (foundFp != null) firePoint = foundFp;
            }

            if (gunVisualAnimator == null)
            {
                gunVisualAnimator = gunHolder.GetComponentInChildren<GunVisualAnimator>(true);
            }
        }

        // Tự động gắn GunVisualAnimator nếu súng có SpriteRenderer mà chưa có script hoạt ảnh
        if (gunVisualAnimator == null && gunSpriteRenderer != null)
        {
            gunVisualAnimator = gunSpriteRenderer.GetComponent<GunVisualAnimator>();
            if (gunVisualAnimator == null)
            {
                gunVisualAnimator = gunSpriteRenderer.gameObject.AddComponent<GunVisualAnimator>();
            }
        }

        // Tự động khởi tạo hoạt ảnh và nòng súng ban đầu nếu có dữ liệu vũ khí
        if (gunVisualAnimator != null && currentWeapon != null)
        {
            gunVisualAnimator.Initialize(currentWeapon, gunSpriteRenderer);
        }

        // Cập nhật vị trí FirePoint theo cấu hình nòng súng của WeaponData
        UpdateFirePointOffset(false);

        // Khởi tạo hiệu ứng tia lửa nòng súng
        SetupMuzzleFlash();
    }

    private void ApplyEquippedCampaignWeaponIfOnFoot()
    {
        if (GetComponent<OnFootPlayerController>() == null) return;
        if (campaignWeaponCatalog == null || campaignWeaponCatalog.Count == 0) return;

        string equippedId = CampaignWeaponProgress.GetEquippedWeaponId();
        for (int i = 0; i < campaignWeaponCatalog.Count; i++)
        {
            WeaponData candidate = campaignWeaponCatalog[i];
            if (candidate != null && string.Equals(candidate.name, equippedId, System.StringComparison.OrdinalIgnoreCase))
            {
                currentWeapon = candidate;
                return;
            }
        }
    }

    private void ApplyGarageVehicleWeaponUpgrade()
    {
        if (vehicleUpgradeWeaponCatalog == null || vehicleUpgradeWeaponCatalog.Count == 0) return;
        int upgradeLevel = Mathf.Clamp(
            PlayerPrefs.GetInt(GarageUpgradeController.GunLevelKey, 0),
            0,
            vehicleUpgradeWeaponCatalog.Count);
        if (upgradeLevel == 0) return; // Keep the vehicle's default pistol.

        WeaponData upgradedWeapon = vehicleUpgradeWeaponCatalog[upgradeLevel - 1];
        if (upgradedWeapon != null) currentWeapon = upgradedWeapon;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (ArenaAutoShooting.Instance != null && ArenaAutoShooting.Instance.enabled) return;

        if (_cam == null) _cam = Camera.main;

        // 1. Cập nhật hồi tâm (giảm độ tản đạn khi không bắn hoặc vừa dứt loạt sấy)
        UpdateRecoilRecovery();

        // 2. Xoay khẩu súng và FirePoint theo con trỏ chuột (kèm rung nòng nhẹ khi sấy)
        RotateGun();

        // 3. Xử lý bắn đạn khi người chơi bấm chuột
        HandleShooting();
    }

    // Hồi tâm súng khi người chơi ngừng bắn
    private void UpdateRecoilRecovery()
    {
        if (!enableDynamicRecoil) return;

        // Bắt đầu hồi tâm sau khi dứt phát bắn trước đó ít nhất 0.08 giây
        if (Time.time - _lastFireTime > 0.08f && _currentRecoilSpread > 0f)
        {
            _currentRecoilSpread = Mathf.MoveTowards(_currentRecoilSpread, 0f, recoilRecoverySpeed * Time.deltaTime);
        }
    }

    // Xoay súng hướng về vị trí con trỏ chuột và lật dọc khi ngắm bên trái
    private void RotateGun()
    {
        if (gunHolder == null || _cam == null) return;

        // Lấy tọa độ chuột trong không gian thế giới 2D
        Vector3 mouseScreen = Input.mousePosition;
        mouseScreen.z = -_cam.transform.position.z;
        Vector3 mouseWorld = _cam.ScreenToWorldPoint(mouseScreen);

        // Tính hướng từ báng súng đến con trỏ chuột
        Vector2 aimDirection = (mouseWorld - gunHolder.position);

        // Tính góc xoay (Angle) theo độ
        float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;

        // Thêm độ rung nhẹ vào nòng súng khi đang sấy giật liên tục
        if (enableDynamicRecoil && _currentRecoilSpread > 1.5f && gunShakeFactor > 0f)
        {
            float jitter = Random.Range(-_currentRecoilSpread * gunShakeFactor, _currentRecoilSpread * gunShakeFactor);
            angle += jitter;
        }

        gunHolder.rotation = Quaternion.Euler(0f, 0f, angle);

        // Kiểm tra xem chuột đang ở bên trái nhân vật hay không để lật súng
        bool isFlipped = mouseWorld.x < transform.position.x;
        if (gunVisualAnimator != null)
        {
            gunVisualAnimator.SetFlipped(isFlipped);
        }
        else if (gunSpriteRenderer != null)
        {
            gunSpriteRenderer.flipY = isFlipped;
        }

        // Cập nhật vị trí đầu nòng tương thích khi súng bị lật trục Y
        UpdateFirePointOffset(isFlipped);
    }

    // Căn chỉnh vị trí đầu nòng FirePoint chuẩn xác theo độ cao nòng khi lật
    private void UpdateFirePointOffset(bool isFlipped)
    {
        if (firePoint == null || currentWeapon == null) return;

        Vector2 offset = currentWeapon.firePointOffset != Vector2.zero
            ? currentWeapon.firePointOffset
            : new Vector2(0.65f, 0.05f);

        firePoint.localPosition = new Vector3(offset.x, isFlipped ? -offset.y : offset.y, 0f);
    }

    // Xử lý bắn đạn khi người chơi bấm chuột trái
    private void HandleShooting()
    {
        if (currentWeapon == null) return;

        bool wantsToFire = currentWeapon.isAutomatic
            ? Input.GetMouseButton(0)       // Giữ chuột để sấy liên thanh (AR/AK47)
            : Input.GetMouseButtonDown(0);  // Bấm từng phát

        if (wantsToFire && Time.time >= _nextFireTime)
        {
            _nextFireTime = Time.time + currentWeapon.fireRate;
            FireBullets();
        }
    }

    // Sinh đạn bay thẳng theo hướng nòng súng đang chỉ và kích hoạt hoạt ảnh bắn
    private void FireBullets()
    {
        if (currentWeapon.bulletPrefab == null) return;

        PlayShootSound(currentWeapon);

        // Kích hoạt hoạt ảnh bắn (Muzzle Flash lóe lửa, văng vỏ đạn, giật nòng Recoil)
        if (gunVisualAnimator != null)
        {
            gunVisualAnimator.PlayShootAnimation();
        }

        // Kích hoạt tia lửa nòng súng và tàn lửa
        TriggerMuzzleFlashEffect();

        // Ghi nhận thời điểm bắn để tính thời gian hồi tâm
        _lastFireTime = Time.time;

        // Vị trí xuất phát của đạn là FirePoint ở đầu nòng
        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;

        // Hướng bắn chính là hướng trục đỏ (Right) của súng sau khi xoay
        Vector2 baseDir = gunHolder != null ? (Vector2)gunHolder.right : Vector2.right;

        // Tổng độ tản đạn = Độ tản cơ bản của súng (nếu có) + Độ tản tích lũy do sấy liên tục
        float baseSpread = currentWeapon != null ? currentWeapon.spreadAngle : 0f;
        float totalSpread = enableDynamicRecoil ? (baseSpread + _currentRecoilSpread) : baseSpread;

        for (int i = 0; i < currentWeapon.pelletsPerShot; i++)
        {
            // Tính độ tản đạn ngẫu nhiên trong góc totalSpread
            float randomSpread = Random.Range(-totalSpread / 2f, totalSpread / 2f);
            Vector2 finalDir = RotateVector(baseDir, randomSpread);

            // Xoay đầu đạn theo đúng hướng bay
            float bulletAngle = Mathf.Atan2(finalDir.y, finalDir.x) * Mathf.Rad2Deg;
            Quaternion bulletRotation = Quaternion.Euler(0f, 0f, bulletAngle);

            // Sinh đạn
            GameObject bulletObj = Instantiate(currentWeapon.bulletPrefab, spawnPos, bulletRotation);
            Bullet bulletScript = bulletObj.GetComponent<Bullet>();
            if (bulletScript != null)
            {
                bulletScript.SetDirection(finalDir);
                bulletScript.SetDamage(currentWeapon.damage);

                // Truyền vận tốc hiện tại của xe để đạn bay cộng hưởng theo đà xe
                Player3LaneMovement movement = GetComponent<Player3LaneMovement>();
                if (movement != null)
                {
                    bulletScript.SetInheritedSpeed(movement.GetCurrentSpeed());
                }
            }
        }

        // Tích tụ độ tản đạn cho phát bắn tiếp theo khi sấy
        if (enableDynamicRecoil)
        {
            _currentRecoilSpread = Mathf.Min(_currentRecoilSpread + spreadIncreasePerShot, maxRecoilSpread);
        }
    }

    // Hàm toán học xoay vector hướng
    private Vector2 RotateVector(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    private void PlayShootSound(WeaponData weapon)
    {
        if (shootAudioSource != null && weapon != null && weapon.shootSound != null)
        {
            float sfxVolume = PlayerPrefs.GetFloat("SoundVolume", 1f);
            shootAudioSource.PlayOneShot(weapon.shootSound, weapon.shootSoundVolume * sfxVolume);
        }
    }

    // Khởi tạo đối tượng tia lửa và tàn lửa tại FirePoint
    private void SetupMuzzleFlash()
    {
        if (firePoint == null) return;

        // 1. Tìm hoặc tạo MuzzleFlash GameObject con tại FirePoint
        if (muzzleFlashObject == null)
        {
            Transform found = firePoint.Find("MuzzleFlash");
            if (found != null)
            {
                muzzleFlashObject = found.gameObject;
            }
            else
            {
                GameObject newFlash = new GameObject("MuzzleFlash");
                newFlash.transform.SetParent(firePoint, false);
                newFlash.transform.localPosition = new Vector3(0.12f, 0f, 0f);
                SpriteRenderer sr = newFlash.AddComponent<SpriteRenderer>();
                if (muzzleFlashSprite != null)
                {
                    sr.sprite = muzzleFlashSprite;
                }
                sr.sortingLayerName = gunSpriteRenderer != null ? gunSpriteRenderer.sortingLayerName : "Default";
                sr.sortingOrder = gunSpriteRenderer != null ? gunSpriteRenderer.sortingOrder + 4 : 15;
                muzzleFlashObject = newFlash;
            }
        }

        if (muzzleFlashObject != null)
        {
            muzzleFlashObject.SetActive(false);
        }

        // 2. Tìm hoặc tham chiếu MuzzleSparks Particle System
        if (muzzleSparkParticles == null)
        {
            Transform foundSparks = firePoint.Find("MuzzleSparks");
            if (foundSparks != null)
            {
                muzzleSparkParticles = foundSparks.GetComponent<ParticleSystem>();
            }
        }
    }

    // Kích hoạt lóe sáng tia lửa nòng và phun tàn lửa
    private void TriggerMuzzleFlashEffect()
    {
        if (muzzleFlashObject != null)
        {
            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
            }
            _flashRoutine = StartCoroutine(MuzzleFlashRoutine());
        }

        if (muzzleSparkParticles != null)
        {
            muzzleSparkParticles.Emit(Random.Range(3, 6));
        }
    }

    // Coroutine bật tia lửa chớp nhoáng rồi tắt
    private IEnumerator MuzzleFlashRoutine()
    {
        muzzleFlashObject.SetActive(true);
        float scale = Random.Range(0.9f, 1.25f);
        muzzleFlashObject.transform.localScale = new Vector3(scale, Random.value > 0.5f ? scale : -scale, 1f);
        yield return new WaitForSeconds(muzzleFlashDuration);
        muzzleFlashObject.SetActive(false);
        _flashRoutine = null;
    }

    // Thay đổi vũ khí mới và đồng bộ lại hình ảnh hoạt ảnh
    public void EquipWeapon(WeaponData newWeapon)
    {
        currentWeapon = newWeapon;
        _currentRecoilSpread = 0f;
        if (gunVisualAnimator != null && currentWeapon != null)
        {
            gunVisualAnimator.Initialize(currentWeapon, gunSpriteRenderer);
        }
        UpdateFirePointOffset(false);
    }
}
