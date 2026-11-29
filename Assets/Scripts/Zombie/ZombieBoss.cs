using System;
using System.Collections;
using UnityEngine;

// Điều khiển Trùm Zombie (Zombie Boss / Tank):
// - Phase 1 (100% -> 50% HP): Tốc độ bước đi đầm chắc (2.35 m/s), Ném 1 tảng đá, Húc thẳng có vạch cảnh báo đỏ (né được).
// - Phase 2 (< 50% HP - CUỒNG NỘ / ENRAGE):
//   + Gầm vang đẩy lùi người chơi, hóa khổng lồ (+22% kích thước), rực lửa đỏ thẫm + bốc tàn lửa quanh người.
//   + Mở khóa chiêu mới: Nhảy Dậm Thiên Thạch (Meteor Leap Slam) có vòng tròn đỏ cảnh báo + bắn văng 4 tảng đá tứ phía!
//   + Nâng cấp Ném Đá -> Ném Chùm 3 Tảng Đá Hình Quạt (-24°, 0°, +24°).
//   + Nâng cấp Húc Tốc -> Húc Kép Zíc-Zắc 2 Lượt Liên Tiếp (Double Straight Bull-Rush) có vạch đỏ cảnh báo.
public class ZombieBoss : MonoBehaviour
{
    [Header("Boss Identity & Stats")]
    [SerializeField] private string bossName = "TANK ZOMBIE";
    [SerializeField] private int maxHealth = 600;
    [SerializeField] private float moveSpeed = 2.35f;
    [SerializeField] private int baseAttackDamage = 25;
    [SerializeField] private float meleeStopDistance = 1.05f;
    [SerializeField] private float meleeCooldown = 1.15f;

    [Header("Skill 1: Rock Throw (Ném Đá Tầm Xa)")]
    [SerializeField] private GameObject rockPrefab;
    [SerializeField] private Transform throwPoint;
    [SerializeField] private float throwCooldown = 3.8f;
    [SerializeField] private float minThrowDistance = 2.2f;
    [SerializeField] private float rockSpeed = 11.5f;
    [SerializeField] private float rockArcHeight = 2.6f;
    [SerializeField] private float throwReleaseDelay = 0.35f;

    [Header("Skill 2: Charge Attack (Húc Thẳng Có Vạch Cảnh Báo)")]
    [SerializeField] private float chargeSpeed = 13.5f;
    [SerializeField] private float chargeDuration = 0.62f;
    [SerializeField] private float chargeCooldown = 5.5f;
    [SerializeField] private float chargeWindupTime = 0.65f;
    [SerializeField] private float postChargeRecovery = 0.45f;
    [SerializeField] private int chargeDamage = 40;

    [Header("Skill 3: Meteor Leap Slam (Đặc Quyền Phase 2 Cuồng Nộ)")]
    [SerializeField] private bool allowLeapSlam = true;
    [SerializeField] private bool leapOnlyInPhase2 = true;
    [SerializeField] private float leapCooldown = 6.0f;
    [SerializeField] private float leapDuration = 0.90f;
    [SerializeField] private float leapHeight = 4.2f;
    [SerializeField] private float slamRadius = 3.0f;
    [SerializeField] private int slamDamage = 35;

    [Header("Phase 2: Enrage Mode (Cuồng Nộ < 50% HP)")]
    [SerializeField] private bool allowEnragePhase = true;
    [SerializeField] private Color enrageColor = new Color(1.0f, 0.25f, 0.22f, 1.0f);
    [SerializeField] private float enrageSpeedMultiplier = 1.28f;
    [SerializeField] private float enrageScaleMultiplier = 1.22f;

    [Header("Skill Activation Toggles")]
    [SerializeField] private bool allowRockThrow = true;
    [SerializeField] private bool allowChargeAttack = true;

    [Header("Visual & Facing Settings")]
    [SerializeField] private bool invertFacing = true;
    [SerializeField] private Color hitFlashColor = Color.white;
    [SerializeField] private Color chargeWarningColor = new Color(1f, 0.85f, 0.15f, 1f);

    [Header("Arena Clamping")]
    [SerializeField] private bool clampToArena = true;
    [SerializeField] private float minArenaX = 220f;
    [SerializeField] private float maxArenaX = 280f;
    [SerializeField] private float minArenaY = -1.2f;
    [SerializeField] private float maxArenaY = 3.2f;

    private int _currentHealth = 600;
    private Transform _playerTransform;
    private bool _isTargetingOnFootPlayer = false;

    private SpriteRenderer _spriteRenderer;
    private Animator _animator;
    private Color _originalColor;
    private Vector3 _baseScale;

    // Trạng thái kỹ năng
    private bool _isThrowing = false;
    private bool _isCharging = false;
    private bool _isWindingUpCharge = false;
    private bool _isLeaping = false;
    private bool _isTransitioningEnrage = false;
    private bool _isEnraged = false;
    private bool _isDead = false;

    private float _nextThrowTime;
    private float _nextChargeTime;
    private float _nextLeapTime;
    private float _nextMeleeTime;
    private float _nextRageAuraTime;

    private Coroutine _activeSkillRoutine;
    private GameObject _activeTelegraphObj;

    // Sự kiện thông báo trạng thái Boss
    public static event Action<ZombieBoss, int, int> OnBossHealthChanged;
    public static event Action<ZombieBoss> OnBossEnraged;
    public static event Action<ZombieBoss> OnBossDied;

    private static Sprite _softCircleSprite;
    private static Sprite GetSoftCircleSprite()
    {
        if (_softCircleSprite == null)
        {
            int sz = 64;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2((sz - 1) * 0.5f, (sz - 1) * 0.5f);
            float maxR = sz * 0.5f;
            Color[] cols = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), center) / maxR;
                    if (r > 1f) cols[y * sz + x] = Color.clear;
                    else
                    {
                        // Viền sáng rõ bên ngoài + nền mờ bên trong cho vòng cảnh báo AOE
                        float rim = r > 0.82f ? 0.95f : 0.32f;
                        cols[y * sz + x] = new Color(1f, 1f, 1f, rim);
                    }
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            _softCircleSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 64f);
        }
        return _softCircleSprite;
    }

    private bool IsBusy => _isThrowing || _isCharging || _isWindingUpCharge || _isLeaping || _isTransitioningEnrage;

    public void SetTarget(Transform newTarget)
    {
        _playerTransform = newTarget;
        _isTargetingOnFootPlayer = newTarget != null && newTarget.GetComponent<OnFootPlayerController>() != null;
    }

    public void SetArenaBounds(float minX, float maxX, float minY, float maxY)
    {
        minArenaX = minX;
        maxArenaX = maxX;
        minArenaY = minY;
        maxArenaY = maxY;
        clampToArena = true;
    }

    public void SetClampToArena(bool clamp)
    {
        clampToArena = clamp;
    }

    public void ScaleStats(float hpMultiplier, float damageMultiplier, float speedMultiplier)
    {
        maxHealth = Mathf.RoundToInt(maxHealth * hpMultiplier);
        _currentHealth = maxHealth;
        baseAttackDamage = Mathf.RoundToInt(baseAttackDamage * damageMultiplier);
        chargeDamage = Mathf.RoundToInt(chargeDamage * damageMultiplier);
        slamDamage = Mathf.RoundToInt(slamDamage * damageMultiplier);
        moveSpeed *= Mathf.Min(1.2f, speedMultiplier);
    }

    public void ConfigureBossSkills(bool enableRock, bool enableCharge, float hpMultiplier = 1f, bool enableLeap = true)
    {
        allowRockThrow = enableRock;
        allowChargeAttack = enableCharge;
        allowLeapSlam = enableLeap;
        if (hpMultiplier > 1.01f)
        {
            ScaleStats(hpMultiplier, 1f, 1f);
        }
        OnBossHealthChanged?.Invoke(this, _currentHealth, maxHealth);
    }

    private void Awake()
    {
        _currentHealth = maxHealth;
        _spriteRenderer = GetComponent<SpriteRenderer>();
        _animator = GetComponent<Animator>();
        _baseScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);

        if (_spriteRenderer != null)
        {
            _originalColor = _spriteRenderer.color;
        }
    }

    private void Start()
    {
        if (_playerTransform == null)
        {
            ResolvePlayerTarget();
        }

        _nextThrowTime = Time.time + 1.6f;
        _nextChargeTime = Time.time + 3.8f;
        _nextLeapTime = Time.time + 4.5f;

        OnBossHealthChanged?.Invoke(this, _currentHealth, maxHealth);
    }

    private void ResolvePlayerTarget()
    {
        // Ưu tiên tìm nhân vật đi bộ đang hoạt động (dùng cho cả chế độ Arcade/ArenaSurvival không gắn tag Player)
        OnFootPlayerController onFoot = FindAnyObjectByType<OnFootPlayerController>();
        if (onFoot != null && onFoot.gameObject.activeInHierarchy)
        {
            SetTarget(onFoot.transform);
            return;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            SetTarget(player.transform);
        }
    }

    private void Update()
    {
        if (_isDead) return;

        if (_playerTransform == null || !_playerTransform.gameObject.activeInHierarchy)
        {
            ResolvePlayerTarget();
            if (_playerTransform == null) return;
        }

        // Hiệu ứng Phase 2 Cuồng Nộ: Nhịp thở đỏ rực + Tàn lửa bốc lên liên tục quanh người Boss
        if (_isEnraged)
        {
            UpdateEnrageVisualAura();
        }

        if (!IsBusy)
        {
            // 1. Ưu tiên Nhảy Dậm Thiên Thạch ở Phase 2
            CheckLeapSlamSkill();

            // 2. Ném Đá (1 viên ở Phase 1 / Chùm 3 viên hình quạt ở Phase 2)
            if (!IsBusy) CheckRockThrowSkill();

            // 3. Húc Thẳng (1 lượt ở Phase 1 / Húc Kép Zíc-Zắc 2 lượt ở Phase 2)
            if (!IsBusy) CheckChargeAttackSkill();

            // 4. Bước đi đầm chắc tiến về phía người chơi khi không tung chiêu
            if (!IsBusy)
            {
                MoveTowardsPlayer();
            }
        }

        if (!_isLeaping && !_isCharging && !_isWindingUpCharge)
        {
            UpdateFacingDirection();
        }
    }

    private void UpdateEnrageVisualAura()
    {
        if (_spriteRenderer != null && !_isWindingUpCharge && !IsInvoking(nameof(ResetColor)))
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 9f);
            _spriteRenderer.color = Color.Lerp(new Color(0.95f, 0.18f, 0.15f, 1f), new Color(1f, 0.52f, 0.2f, 1f), pulse);
        }

        if (Time.time >= _nextRageAuraTime)
        {
            _nextRageAuraTime = Time.time + 0.08f;
            SpawnRageEmberParticle();
        }
    }

    private void SpawnRageEmberParticle()
    {
        GameObject ember = new GameObject("BossRageEmber");
        Vector2 randOffset = new Vector2(UnityEngine.Random.Range(-0.75f, 0.75f), UnityEngine.Random.Range(-0.6f, 0.5f));
        ember.transform.position = transform.position + (Vector3)randOffset;
        ember.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.18f, 0.36f);

        SpriteRenderer sr = ember.AddComponent<SpriteRenderer>();
        sr.sprite = GetSoftCircleSprite();
        sr.sortingOrder = _spriteRenderer != null ? _spriteRenderer.sortingOrder + 1 : 12;
        Color c = UnityEngine.Random.value > 0.4f
            ? new Color(1f, 0.25f, 0.1f, 0.85f)
            : new Color(1f, 0.7f, 0.15f, 0.85f);
        sr.color = c;

        SparkFader fader = ember.AddComponent<SparkFader>();
        fader.Initialize(c, new Vector2(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(1.8f, 3.4f)), 0.45f);
    }

    // =========================================================
    // KỸ NĂNG 1: NÉM ĐÁ (PHASE 1: 1 VIÊN | PHASE 2: CHÙM 3 VIÊN HÌNH QUẠT)
    // =========================================================

    private void CheckRockThrowSkill()
    {
        if (!allowRockThrow || IsBusy || rockPrefab == null) return;

        float distance = Vector2.Distance(transform.position, _playerTransform.position);
        float minDist = _isEnraged ? 1.6f : minThrowDistance;

        if (Time.time >= _nextThrowTime && distance >= minDist)
        {
            _activeSkillRoutine = StartCoroutine(PerformRockThrowRoutine());
        }
    }

    private IEnumerator PerformRockThrowRoutine()
    {
        _isThrowing = true;
        _nextThrowTime = Time.time + (_isEnraged ? throwCooldown * 0.62f : throwCooldown);

        UpdateFacingDirection();
        if (_animator != null)
        {
            _animator.SetTrigger("ThrowRock");
        }

        yield return new WaitForSeconds(throwReleaseDelay);

        Vector3 spawnPos = throwPoint != null
            ? throwPoint.position
            : transform.position + new Vector3(transform.localScale.x > 0 ? 0.8f : -0.8f, 0.5f, 0f);

        Vector3 playerPos = _playerTransform.position;

        if (!_isEnraged)
        {
            // Phase 1: Ném 1 tảng đá chuẩn xác
            SpawnSingleRock(spawnPos, playerPos, rockArcHeight, rockSpeed);
        }
        else
        {
            // Phase 2 Cuồng Nộ: Ném chùm 3 tảng đá tỏa góc hình quạt (-24°, 0°, +24°)
            Vector2 toPlayer = (Vector2)(playerPos - spawnPos);
            if (toPlayer.magnitude < 2.5f)
            {
                toPlayer = toPlayer.normalized * 4.5f;
                if (toPlayer.sqrMagnitude < 0.01f) toPlayer = Vector2.left * 4.5f;
            }

            float[] angles = { -24f, 0f, 24f };
            foreach (float ang in angles)
            {
                Vector2 rotated = Quaternion.Euler(0f, 0f, ang) * toPlayer;
                Vector3 target = ClampPointToArena(spawnPos + (Vector3)rotated);
                SpawnSingleRock(spawnPos, target, rockArcHeight * 0.9f, rockSpeed * 1.15f);
            }

            if (CameraFollow.Instance != null) CameraFollow.Instance.TriggerShake(0.3f, 0.22f);
        }

        yield return new WaitForSeconds(0.35f);
        _isThrowing = false;
        _activeSkillRoutine = null;
    }

    private void SpawnSingleRock(Vector3 spawnPos, Vector3 targetPos, float arc, float spd)
    {
        if (rockPrefab == null) return;
        GameObject rockObj = Instantiate(rockPrefab, spawnPos, Quaternion.identity);
        if (_isEnraged)
        {
            rockObj.transform.localScale *= 1.2f;
            var rSr = rockObj.GetComponent<SpriteRenderer>();
            if (rSr != null) rSr.color = new Color(1f, 0.55f, 0.45f, 1f);
        }
        BossRock rock = rockObj.GetComponent<BossRock>();
        if (rock != null)
        {
            rock.Launch(targetPos, arc, spd);
        }
    }

    // =========================================================
    // KỸ NĂNG 2: HÚC THẲNG CÓ VẠCH ĐỎ CẢNH BÁO (NÉ ĐƯỢC!)
    // Phase 1: Húc 1 lượt + nghỉ lấy hơi | Phase 2: Húc Kép Zíc-Zắc 2 Lượt!
    // =========================================================

    private void CheckChargeAttackSkill()
    {
        if (!allowChargeAttack || IsBusy) return;

        if (Time.time >= _nextChargeTime)
        {
            _activeSkillRoutine = StartCoroutine(PerformChargeAttackRoutine());
        }
    }

    private IEnumerator PerformChargeAttackRoutine()
    {
        _nextChargeTime = Time.time + (_isEnraged ? chargeCooldown * 0.68f : chargeCooldown);
        int rushCount = _isEnraged ? 2 : 1;

        for (int rush = 0; rush < rushCount; rush++)
        {
            _isWindingUpCharge = true;
            UpdateFacingDirection();

            // Khóa hướng húc THẲNG ngay từ lúc gồng (không đuổi bám theo người chơi giữa chừng!)
            Vector2 startPos = transform.position;
            Vector2 playerSnap = _playerTransform != null ? (Vector2)_playerTransform.position : startPos + Vector2.left * 5f;
            Vector2 lockedDir = (playerSnap - startPos).normalized;
            if (lockedDir.sqrMagnitude < 0.01f) lockedDir = Vector2.left;

            float spd = _isEnraged ? chargeSpeed * 1.12f : chargeSpeed;
            float dur = rush == 0 ? chargeDuration : chargeDuration * 0.8f;
            Vector3 dashEndPreview = ClampPointToArena((Vector3)(startPos + lockedDir * (spd * dur)));

            // Vẽ dải cảnh báo màu đỏ trên mặt đất để người chơi kịp lách né
            float windup = (rush == 0) ? chargeWindupTime : 0.40f;
            SpawnLineTelegraph(startPos, dashEndPreview, windup);

            if (_spriteRenderer != null) _spriteRenderer.color = chargeWarningColor;
            yield return new WaitForSeconds(windup);

            ClearActiveTelegraph();
            _isWindingUpCharge = false;
            _isCharging = true;

            if (_animator != null) _animator.SetTrigger("Dash");

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                Vector3 nextPos = transform.position + (Vector3)(lockedDir * spd * Time.deltaTime);
                nextPos = ClampPointToArena(nextPos);
                transform.position = nextPos;
                yield return null;
            }

            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.TriggerShake(0.32f, _isEnraged ? 0.32f : 0.24f);
            }

            _isCharging = false;
        }

        if (_spriteRenderer != null) _spriteRenderer.color = _originalColor;

        // Nhịp nghỉ ngắn sau cú húc để người chơi phản công
        _isWindingUpCharge = true;
        yield return new WaitForSeconds(_isEnraged ? postChargeRecovery * 0.6f : postChargeRecovery);
        _isWindingUpCharge = false;
        _activeSkillRoutine = null;
    }

    // =========================================================
    // KỸ NĂNG 3 (ĐẶC QUYỀN PHASE 2): NHẢY DẬM THIÊN THẠCH + BẮN ĐÁ TỨ PHÍA
    // =========================================================

    private void CheckLeapSlamSkill()
    {
        if (!allowLeapSlam || IsBusy) return;
        if (leapOnlyInPhase2 && !_isEnraged) return;

        if (Time.time >= _nextLeapTime)
        {
            _activeSkillRoutine = StartCoroutine(PerformLeapSlamRoutine());
        }
    }

    private IEnumerator PerformLeapSlamRoutine()
    {
        _isLeaping = true;
        _nextLeapTime = Time.time + (_isEnraged ? leapCooldown * 0.8f : leapCooldown);

        if (_animator != null)
        {
            _animator.SetTrigger("Jump");
        }

        // Khóa vị trí đáp đất và hiện vòng tròn đỏ cảnh báo trước trên mặt đường
        Vector3 startPos = transform.position;
        Vector3 targetPos = ClampPointToArena(_playerTransform.position);
        SpawnCircleTelegraph(targetPos, slamRadius, leapDuration + 0.25f);

        yield return new WaitForSeconds(0.25f);

        float elapsed = 0f;
        while (elapsed < leapDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / leapDuration);

            Vector3 cur = Vector3.Lerp(startPos, targetPos, t);
            cur.y += 4f * leapHeight * t * (1f - t);
            transform.position = cur;
            UpdateFacingDirection();
            yield return null;
        }

        ClearActiveTelegraph();
        transform.position = targetPos;

        // TIẾP ĐẤT ĐỊA CHẤN: Rung màn hình + Sóng chấn động + Bắn 4 tảng đá nổ tung chữ X!
        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.TriggerShake(0.65f, 0.48f);
        }

        GroundShockwaveEffect.Spawn(transform.position, maxRadius: 5.8f, duration: 0.55f);

        // Nếu đang ở Phase 2: Bắn văng 4 mảnh đá văng ra 4 góc chéo quanh hố đáp!
        if (_isEnraged && rockPrefab != null)
        {
            Vector2[] dirs = {
                new Vector2(1f, 0.7f).normalized,
                new Vector2(-1f, 0.7f).normalized,
                new Vector2(1f, -0.7f).normalized,
                new Vector2(-1f, -0.7f).normalized
            };
            foreach (var d in dirs)
            {
                Vector3 shrapnelTarget = ClampPointToArena(targetPos + (Vector3)(d * 4.2f));
                SpawnSingleRock(targetPos + Vector3.up * 0.3f, shrapnelTarget, 1.8f, 9.5f);
            }
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, slamRadius);
        foreach (var h in hits)
        {
            if (h.gameObject == gameObject) continue;

            OnFootPlayerController onFoot = h.GetComponent<OnFootPlayerController>();
            if (onFoot != null)
            {
                onFoot.TakeDamage(slamDamage);
                continue;
            }

            if (h.CompareTag("Player"))
            {
                PlayerHealth health = h.GetComponent<PlayerHealth>();
                if (health != null)
                {
                    health.TakeDamage(slamDamage);
                }
            }
        }

        yield return new WaitForSeconds(0.4f);
        _isLeaping = false;
        _activeSkillRoutine = null;
    }

    // =========================================================
    // HIỂN THỊ VẠCH ĐỎ & VÒNG TRÒN ĐỎ CẢNH BÁO CHIÊU THỨC
    // =========================================================

    private void SpawnLineTelegraph(Vector3 from, Vector3 to, float duration)
    {
        ClearActiveTelegraph();
        _activeTelegraphObj = new GameObject("BossChargeTelegraph");
        LineRenderer lr = _activeTelegraphObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, new Vector3(from.x, from.y, 0f));
        lr.SetPosition(1, new Vector3(to.x, to.y, 0f));
        lr.startWidth = 0.85f;
        lr.endWidth = 0.85f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        Color warnCol = new Color(1f, 0.15f, 0.1f, 0.42f);
        lr.startColor = warnCol;
        lr.endColor = new Color(1f, 0.35f, 0.1f, 0.18f);
        lr.sortingOrder = 2;
        Destroy(_activeTelegraphObj, duration + 0.1f);
    }

    private void SpawnCircleTelegraph(Vector3 center, float radius, float duration)
    {
        ClearActiveTelegraph();
        _activeTelegraphObj = new GameObject("BossSlamTelegraph");
        _activeTelegraphObj.transform.position = new Vector3(center.x, center.y, 0f);
        _activeTelegraphObj.transform.localScale = new Vector3(radius * 2f, radius * 1.35f, 1f);

        SpriteRenderer sr = _activeTelegraphObj.AddComponent<SpriteRenderer>();
        sr.sprite = GetSoftCircleSprite();
        sr.color = new Color(1f, 0.15f, 0.1f, 0.55f);
        sr.sortingOrder = 2;
        Destroy(_activeTelegraphObj, duration + 0.1f);
    }

    private void ClearActiveTelegraph()
    {
        if (_activeTelegraphObj != null)
        {
            Destroy(_activeTelegraphObj);
            _activeTelegraphObj = null;
        }
    }

    // =========================================================
    // DI CHUYỂN ĐẦM CHẮC & LẬT MẶT
    // =========================================================

    private void MoveTowardsPlayer()
    {
        Vector3 targetPos = _isTargetingOnFootPlayer
            ? _playerTransform.position
            : new Vector3(_playerTransform.position.x + 3f, _playerTransform.position.y, transform.position.z);

        float dist = Vector2.Distance(transform.position, targetPos);
        if (dist <= meleeStopDistance) return;

        float speed = _isEnraged ? moveSpeed * enrageSpeedMultiplier : moveSpeed;
        Vector3 nextPos = Vector3.MoveTowards(transform.position, targetPos, speed * Time.deltaTime);
        transform.position = ClampPointToArena(nextPos);
        UpdateFacingDirection();
    }

    private Vector3 ClampPointToArena(Vector3 pos)
    {
        if (!clampToArena) return new Vector3(pos.x, pos.y, transform.position.z);

        float clampedX = Mathf.Clamp(pos.x, minArenaX, maxArenaX);
        float halfH = Mathf.Abs(transform.localScale.y) * 0.18f;
        float clampedY = Mathf.Clamp(pos.y, minArenaY + halfH, maxArenaY - halfH);
        return new Vector3(clampedX, clampedY, transform.position.z);
    }

    private void UpdateFacingDirection()
    {
        if (_playerTransform == null) return;
        bool playerIsOnRight = _playerTransform.position.x > transform.position.x;
        float absX = Mathf.Abs(transform.localScale.x);

        if (invertFacing)
        {
            transform.localScale = new Vector3(playerIsOnRight ? -absX : absX, transform.localScale.y, transform.localScale.z);
        }
        else
        {
            transform.localScale = new Vector3(playerIsOnRight ? absX : -absX, transform.localScale.y, transform.localScale.z);
        }
    }

    // =========================================================
    // NHẬN SÁT THƯƠNG & BIẾN HÌNH PHASE 2 CUỒNG NỘ
    // =========================================================

    public void TakeDamage(int damage)
    {
        if (_isDead || _isTransitioningEnrage) return;

        if (_currentHealth <= 0)
        {
            _currentHealth = maxHealth;
        }

        _currentHealth -= damage;
        OnBossHealthChanged?.Invoke(this, Mathf.Max(0, _currentHealth), maxHealth);

        if (_spriteRenderer != null)
        {
            _spriteRenderer.color = hitFlashColor;
            CancelInvoke(nameof(ResetColor));
            Invoke(nameof(ResetColor), 0.08f);
        }

        // KÍCH HOẠT BIẾN HÌNH PHASE 2 KHI MÁU <= 50%
        if (allowEnragePhase && !_isEnraged && _currentHealth <= maxHealth * 0.5f && _currentHealth > 0)
        {
            StartCoroutine(PerformEnrageTransformationRoutine());
            return;
        }

        if (_currentHealth <= 0)
        {
            Die();
        }
    }

    private IEnumerator PerformEnrageTransformationRoutine()
    {
        _isEnraged = true;
        _isTransitioningEnrage = true;

        // Ngắt chiêu cũ đang dở để Boss gầm biến hình rõ ràng
        if (_activeSkillRoutine != null)
        {
            StopCoroutine(_activeSkillRoutine);
            _activeSkillRoutine = null;
        }
        ClearActiveTelegraph();
        _isThrowing = false;
        _isCharging = false;
        _isWindingUpCharge = false;
        _isLeaping = false;

        _originalColor = enrageColor;
        if (_spriteRenderer != null) _spriteRenderer.color = enrageColor;

        OnBossEnraged?.Invoke(this);

        // Sóng xung kích gầm Cuồng Nộ + Đẩy lùi nhẹ người chơi ra khoảng cách an toàn 3.2m
        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.TriggerShake(0.9f, 0.45f);
        }
        GroundShockwaveEffect.Spawn(transform.position, maxRadius: 7.0f, duration: 0.65f);

        if (_playerTransform != null && _isTargetingOnFootPlayer)
        {
            Vector2 pushDir = ((Vector2)(_playerTransform.position - transform.position)).normalized;
            if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector2.left;
            float curDist = Vector2.Distance(transform.position, _playerTransform.position);
            if (curDist < 4.2f)
            {
                Vector3 pushed = transform.position + (Vector3)(pushDir * 4.2f);
                _playerTransform.position = ClampPointToArena(pushed);
            }
        }

        // Boss phình to cơ bắp (+22% kích thước) trong 0.65s kèm bão tàn lửa
        Vector3 startScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        Vector3 targetScale = _baseScale * enrageScaleMultiplier;
        float dur = 0.65f;
        float elapsed = 0f;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            Vector3 s = Vector3.Lerp(startScale, targetScale, t);
            float signX = Mathf.Sign(transform.localScale.x);
            transform.localScale = new Vector3(signX * s.x, s.y, s.z);
            SpawnRageEmberParticle();
            yield return null;
        }

        UpdateFacingDirection();
        _isTransitioningEnrage = false;

        // Mở màn Phase 2 ngay bằng cú Nhảy Dậm Thiên Thạch hoặc Ném Chùm 3 Đá cực kỳ hoành tráng!
        _nextLeapTime = Time.time + 0.25f;
        _nextThrowTime = Time.time + 1.4f;
        _nextChargeTime = Time.time + 2.8f;

        Debug.Log($"[ZombieBoss] {bossName} HAS ENTERED ENRAGE PHASE 2!");
    }

    private void ResetColor()
    {
        if (_spriteRenderer != null)
        {
            if (_isCharging || _isWindingUpCharge)
            {
                _spriteRenderer.color = chargeWarningColor;
            }
            else
            {
                _spriteRenderer.color = _originalColor;
            }
        }
    }

    private void OnDestroy()
    {
        ClearActiveTelegraph();
    }

    private void Die()
    {
        if (_isDead) return;
        _isDead = true;
        ClearActiveTelegraph();

        Debug.Log($"[ZombieBoss] {bossName} has been Defeated!");

        if (_animator != null)
        {
            _animator.SetTrigger("die");
        }

        Collider2D[] colliders = GetComponents<Collider2D>();
        foreach (var col in colliders)
        {
            col.enabled = false;
        }

        OnBossDied?.Invoke(this);

        if (ArenaManager.Instance != null)
        {
            ArenaManager.Instance.AddKill();
        }

        if (ArenaManager.Instance != null || BrotatoLevelSystem.Instance != null)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), UnityEngine.Random.Range(-1.2f, 1.2f), 0f);
                MaterialGem.SpawnCoin(transform.position + offset, CoinTier.Red);
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), UnityEngine.Random.Range(-1.2f, 1.2f), 0f);
                MaterialGem.SpawnCoin(transform.position + offset, CoinTier.Gold);
            }
            ArenaPowerUp.TryDropRandom(transform.position, 100f);
        }

        Destroy(gameObject, 1.5f);
    }

    // =========================================================
    // VA CHẠM CẬN CHIẾN (CÓ NHỊP NGHỈ GIỮA CÁC ĐÒN ĐÁNH)
    // =========================================================

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryDealContactDamage(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryDealContactDamage(other);
    }

    private void TryDealContactDamage(Collider2D other)
    {
        if (_isDead || _isLeaping || _isTransitioningEnrage) return;

        int damageToDeal = _isCharging ? chargeDamage : baseAttackDamage;

        OnFootPlayerController onFoot = other.GetComponent<OnFootPlayerController>();
        if (onFoot != null)
        {
            if (!_isCharging && Time.time < _nextMeleeTime) return;
            _nextMeleeTime = Time.time + meleeCooldown;
            onFoot.TakeDamage(damageToDeal);
            return;
        }

        if (other.CompareTag("Player"))
        {
            Player3LaneMovement movement = other.GetComponent<Player3LaneMovement>();
            PlayerHealth health = other.GetComponent<PlayerHealth>();

            if (movement != null && movement.IsDashing())
            {
                TakeDamage(150);
            }
            else if (health != null && (_isCharging || Time.time >= _nextMeleeTime))
            {
                _nextMeleeTime = Time.time + meleeCooldown;
                health.TakeDamage(damageToDeal);
            }
        }
    }

    public string GetBossName() => bossName;
    public int GetCurrentHealth() => _currentHealth;
    public int GetMaxHealth() => maxHealth;
    public bool IsEnraged() => _isEnraged;
}
