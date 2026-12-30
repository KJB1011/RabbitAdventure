using DG.Tweening;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using static Defines;

/// <summary>
/// 플레이어의 이동, 4가지 스킬(기본기·회피기·특수기·필살기)의 입력과 쿨타임, 체력, 무적, 쓰러짐을 담당한다.
/// 캐릭터마다 다른 부분(스킬 동작, 숙련도 강화, 회피기·피격 때 덧붙는 효과)은
/// 같은 오브젝트의 CharacterSkills(RabbitSwordSkills, RabbitGunnerSkills)에 물어본다. (_skills)
///
/// 여러 플레이어: 켜져 있는 플레이어는 모두 PlayerController.All에 등록된다.
/// 적의 표적 고르기(GetRandomAlive), 전멸 판정(AnyAlive) 등은 이 목록을 쓴다.
/// 한 명이 쓰러져도 다른 플레이어가 살아 있으면 게임은 계속된다 (IngameManager.OnPlayerDowned).
/// </summary>
public class PlayerController : MonoBehaviour
{
    // ── 여러 플레이어 목록 ─────────────────────────────────────
    static readonly System.Collections.Generic.List<PlayerController> _all = new();

    /// <summary>지금 씬에 켜져 있는 모든 플레이어 (쓰러진 플레이어 포함)</summary>
    public static System.Collections.Generic.IReadOnlyList<PlayerController> All => _all;

    /// <summary>쓰러지지 않은 플레이어가 한 명이라도 있는지</summary>
    public static bool AnyAlive
    {
        get
        {
            foreach (var p in _all)
                if (p != null && p.IsAlive) return true;
            return false;
        }
    }

    /// <summary>쓰러지지 않은 플레이어 중 무작위 한 명 (없으면 null). 적이 표적을 고를 때 쓴다</summary>
    public static PlayerController GetRandomAlive()
    {
        int count = 0;
        foreach (var p in _all)
            if (p != null && p.IsAlive) count++;
        if (count == 0) return null;

        int pick = Random.Range(0, count);
        foreach (var p in _all)
        {
            if (p == null || !p.IsAlive) continue;
            if (pick-- == 0) return p;
        }
        return null;
    }

    /// <summary>pos에서 가장 가까운, 쓰러지지 않은 플레이어 (없으면 null)</summary>
    public static PlayerController GetNearestAlive(Vector2 pos)
    {
        PlayerController best = null;
        float bestDist = float.MaxValue;
        foreach (var p in _all)
        {
            if (p == null || !p.IsAlive) continue;
            float d = ((Vector2)p.transform.position - pos).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = p; }
        }
        return best;
    }

    void OnEnable()
    {
        if (!_all.Contains(this)) _all.Add(this);
    }

    void OnDisable() => _all.Remove(this);

    [SerializeField] float _dashDistance = 4f;
    [SerializeField] float _dashDuration = 1f;
    [SerializeField] AnimationCurve _dashCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] PlayerAttack _playerAttack;
    [SerializeField] UIPlayerSkill _uiPlayerSkill;
    [SerializeField] Collider2D _playerHitBox;
    [SerializeField] TextMeshProUGUI _hpTxt;
    [SerializeField] TextMeshProUGUI _nameTxt;

    [Header("캐릭터 능력치")]
    [SerializeField] float _speed = 1f;
    [SerializeField] int _hp = 10;
    [SerializeField] int _maxHp = 10;
    [SerializeField] float _atk = 100f;
    [SerializeField] float _critRate;
    [SerializeField] float _critDamageRate;
    [SerializeField] float _rangeMultiplier = 1.0f; // PlayerAttack에서 이동
    [Tooltip("공격속도 배율 (1 = 그대로). 기본기 쿨타임을 이 값으로 나눈다")]
    [SerializeField] float _attackSpeed = 1.0f;

    [Header("쿨다운 (초)")]
    [SerializeField] float _mainSkillCooldownDuration = 0.5f;
    [SerializeField] float _subSkillCooldownDuration = 2f;
    [SerializeField] float _superSkillCooldownDuration = 8f;
    [SerializeField] float _specialSkillCooldownDuration = 15f;

    [Header("피격 무적")]
    [SerializeField] float _invisibleTime = 1.5f;
    [SerializeField] float _blinkInterval = 0.1f;

    [Header("노드 이동")]
    [SerializeField] float _nodeMoveDuration = 1f; // 이동 시간

    [Header("맵 경계")]
    [SerializeField] Vector2 _mapMin = new Vector2(-9f, -5f); // 왼쪽 하단
    [SerializeField] Vector2 _mapMax = new Vector2(9f, 5f); // 오른쪽 상단

    TrailRenderer _trailRenderer;
    SpriteRenderer _spriteRenderer;
    Animator _animController;
    CharacterSkills _skills;   // 캐릭터마다 다른 기본기·특수기·필살기와 숙련도 강화

    // 흰색 플래시 (PlayerShaderGraph의 _FlashAmount 제어)
    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
    MaterialPropertyBlock _flashBlock;

    Vector2 _dir;
    bool _isDashing = false;
    bool _isAttack = false;
    bool _isGameOver = false; // 조작할 수 없는 상태 (쓰러졌거나, 게임이 끝났거나)
    bool _isDead = false;     // HP가 0이 되어 쓰러진 상태 (부활·노드 재시작 전까지)
    bool _isControllable = true;  // 스킬 연출·구역 이동이 켜고 끈다
    int _uiLockCount = 0;         // 조작을 막고 있는 창의 수
    bool _boundaryEnabled = true;

    // 바라보는 방향 고정 (노드 이동 연출 중에는 마우스와 상관없이 한 방향만 보게)
    bool _isFacingLocked = false;
    bool _lockedFaceLeft = false;

    int _invincibleCount = 0;

    float _damageMultiplier = 1f;
    float _moveSpeedRate = 1f; // 이동속도에 곱하는 배율 (1 = 평소, 스킬 사용 중 느려질 때 낮아짐)

    float _mainSkillCooldown;
    float _subSkillCooldown;
    float _superSkillCooldown;
    float _specialSkillCooldown;

    float _atkMultiplierBonus = 0f;       // 외부(아티팩트·버프) 공격력 배율 보너스
    float _specialDamageBonus = 0f;       // 외부 필살기 데미지 보너스
    float _extraDashInvincibleTime = 0f;  // 외부 대쉬 추가 무적 시간

    int _maxDashCharges = 1;              // 회피기 충전 수 (강화하면 2)
    int _dashCharges = 1;
    float _attackEmpowerRate = 1f;        // 지금 하는 공격에 곱하는 배율 (도약의 일격으로 강화된 공격이면 1.3)
    float _basicHitRate = 1f;             // 기본기 한 타의 데미지 배율 (PlayerAttack이 타마다 바꾼다. 3연타 1·2타 = 0.5 등)

    public event System.Action<SKILL> OnSkillUsed;                    // 스킬을 사용한 순간 (아티팩트용)
    public event System.Action OnDashStarted;
    public event System.Action OnDashEnded;                          // 대쉬 이동이 끝난 순간 (도착 지점에서)
    public event System.Action<EnemyBase, AttackType> OnAttackHit;   // 맞은 적 + 공격 종류
    public event System.Action OnRangeChanged;                       // 공격범위가 바뀐 순간
    public event System.Action OnDamaged;                            // 피해를 입은 순간 (막거나 무적이면 오지 않는다)

    // "이 위치에 맞으면 확정 치명타" 조건들 (아티팩트: 칼끝 일격). 하나라도 true면 치명타
    readonly System.Collections.Generic.List<System.Func<Vector2, bool>> _critRules = new();
    public void AddCritRule(System.Func<Vector2, bool> rule) => _critRules.Add(rule);
    public void RemoveCritRule(System.Func<Vector2, bool> rule) => _critRules.Remove(rule);

    public bool IsInvincible => _invincibleCount > 0;
    /// <summary>바로 전 DamageTaken이 받아치기로 막은 것인지 (PlayerHitbox가 피격 이펙트를 건너뛸 때 사용)</summary>
    public bool LastHitParried { get; private set; }
    public int CurrentHp => _hp;
    public int MaxHp => _maxHp;
    public float Atk => _atk;
    public float CritRate => _critRate;
    public float RangeMultiplier => _rangeMultiplier;

    public float RangeMul => _rangeMultiplier;
    public float AttackSpeed => _attackSpeed;

    // ── 스킬 보석 (SkillGemManager) ──────────────────────────
    static SkillGemManager Gems => SkillGemManager.Instance;
    bool HasGems => Gems != null; // 보석은 플레이어마다 따로 (SkillGemManager가 플레이어별로 저장)
    float GemSpeed(SKILL skill) => HasGems ? Gems.SpeedBonus(this, skill) : 0f;

    /// <summary>이 플레이어의 캐릭터 (CharacterSO.characterId, 플레이어를 만들 때 정한다). 캐릭터별 보석 강화를 고를 때 쓴다</summary>
    public string CharacterId { get; set; }

    // 사파이어: 기본기는 공격 속도, 나머지는 쿨타임 감소
    // 공격속도(아티팩트)도 기본기 쿨타임을 나눈다
    float MainCdDuration => _mainSkillCooldownDuration / (1f + GemSpeed(SKILL.MAIN)) / Mathf.Max(0.1f, _attackSpeed);
    float SubCdDuration => _subSkillCooldownDuration * (1f - GemSpeed(SKILL.SUB));
    float SuperCdDuration => _superSkillCooldownDuration * (1f - GemSpeed(SKILL.SUPER));
    float SpecialCdDuration => _specialSkillCooldownDuration * (1f - GemSpeed(SKILL.SPECIAL));

    /// <summary>사파이어: 이 스킬의 마나·자원 소모 배율 (1 = 그대로)</summary>
    public float GemCostRate(SKILL skill) => 1f - GemSpeed(skill);
    /// <summary>에메랄드: 이 스킬의 범위 배율 (1 = 그대로). 캐릭터 범위 스탯과 따로 곱한다</summary>
    public float GemRangeRate(SKILL skill) => 1f + (HasGems ? Gems.RangeBonus(this, skill) : 0f);
    /// <summary>캐릭터 범위 스탯 × 에메랄드 (그 스킬의 범위 배율)</summary>
    public float RangeFor(SKILL skill) => _rangeMultiplier * GemRangeRate(skill);
    public float MainSkillCooldownRatio => MainCdDuration <= 0 ? 0 : Mathf.Clamp01(_mainSkillCooldown / MainCdDuration);
    // 회피기는 충전이 하나라도 남아 있으면 "사용 가능"으로 보여준다
    public float SubSkillCooldownRatio => _dashCharges > 0 || SubCdDuration <= 0 ? 0 : Mathf.Clamp01(_subSkillCooldown / SubCdDuration);
    public float SuperSkillCooldownRatio => SuperCdDuration <= 0 ? 0 : Mathf.Clamp01(_superSkillCooldown / SuperCdDuration);
    // 필살기가 게이지 충전식이면(검사 투지 충전) 쿨타임 대신 게이지가 덜 찬 만큼 가린다
    public float SpecialSkillCooldownRatio => _skills != null && _skills.UsesSpecialGauge ? _skills.SpecialGaugeShadow
        : SpecialCdDuration <= 0 ? 0 : Mathf.Clamp01(_specialSkillCooldown / SpecialCdDuration);

    // 남은 쿨타임 (초, 0 이상)
    public float MainSkillCooldownLeft => Mathf.Max(0f, _mainSkillCooldown);
    public float SubSkillCooldownLeft => _dashCharges > 0 ? 0f : Mathf.Max(0f, _subSkillCooldown);
    public float SuperSkillCooldownLeft => Mathf.Max(0f, _superSkillCooldown);
    public float SpecialSkillCooldownLeft => _skills != null && _skills.UsesSpecialGauge ? _skills.SpecialGaugeLeft // 게이지식: 남은 양 (투지 충전: 남은 타수)
        : Mathf.Max(0f, _specialSkillCooldown);
    public int DashCharges => _dashCharges;
    public int MaxDashCharges => _maxDashCharges;
    public bool IsControllable => _isControllable && _uiLockCount == 0;
    public float AttackEmpowerRate => _attackEmpowerRate;

    // 외부 효과(아티팩트·버프)용 스탯 변경
    public void AddAtkMultiplier(float bonus) => _atkMultiplierBonus += bonus;
    public void RemoveAtkMultiplier(float bonus) => _atkMultiplierBonus -= bonus;
    public void AddSpecialDamageBonus(float bonus) => _specialDamageBonus += bonus;
    public void AddDashInvincibleTime(float time) => _extraDashInvincibleTime += time;
    public void AddCritDamageRate(float amount) => _critDamageRate += amount; // 치명타 배율 (1.5 → 2.0 등)
    public int GetBaseAtk() => (int)_atk;

    // 최대 HP 변경. 줄어들면 현재 HP도 넘지 않게 맞추고, 늘어나면 늘어난 만큼 회복 (최소 1)
    public void AddMaxHp(int amount)
    {
        _maxHp = Mathf.Max(1, _maxHp + amount);
        _hp = Mathf.Clamp(_hp + Mathf.Max(0, amount), 1, _maxHp);
        if (_hpTxt != null) _hpTxt.text = _hp.ToString(); // 플레이어가 파괴된 뒤 불려도 안전하게
    }

    // EnemyHitbox 등에서 플레이어 공격 적중 시 호출
    public void NotifyAttackHit(EnemyBase target, AttackType type)
    {
        _skills.OnEnemyHit(); // 캐릭터별 (검사 투지 충전: 적을 맞힐 때마다 게이지)

        // 회피기 강화(도약의 일격)로 강해진 공격이 맞으면 노란 타격 이펙트를 하나 더
        if (_attackEmpowerRate > 1f && target != null)
            VFXManager.Instance.Play("EmpowerHitVFX", target.transform.position);
        OnAttackHit?.Invoke(target, type);
    }
    public AttackType GetAttackType(Collider2D attackCollider) => _playerAttack.GetAttackType(attackCollider);

    // 특수기 쿨타임 감소 (외부 효과용)
    public void ReduceSuperSkillCooldown(float amount)
    {
        _superSkillCooldown = Mathf.Max(0, _superSkillCooldown - amount);
        _uiPlayerSkill.SetCoolDown(SKILL.SUPER, SuperSkillCooldownRatio);   // 0이 되면 Update가 갱신하지 않으므로 직접 갱신
    }

    // 필살기(Special) 쿨타임 감소 (외부 효과용)
    public void ReduceSpecialSkillCooldown(float amount)
    {
        _specialSkillCooldown = Mathf.Max(0, _specialSkillCooldown - amount);
        _uiPlayerSkill.SetCoolDown(SKILL.SPECIAL, SpecialSkillCooldownRatio);
    }

    // 플레이어 움직임 제어 함수 (스킬 연출·구역 이동용. 창은 아래의 PushUiLock을 쓴다)
    public void SetControllable(bool value)
    {
        _isControllable = value;
    }

    /// <summary>
    /// 창(보석함·상점 등)이 열려 있는 동안 조작을 막는다. 반드시 PopUiLock과 짝으로.
    /// SetControllable과 따로 세기 때문에, 필살기 도중에 창이 열리고 닫혀도 서로의 잠금을 건드리지 않는다
    /// </summary>
    public void PushUiLock() => _uiLockCount++;
    public void PopUiLock() => _uiLockCount = Mathf.Max(0, _uiLockCount - 1);

    // 캐릭터 맵 제한 제어 함수
    public void SetBoundary(bool enabled)
    {
        _boundaryEnabled = enabled;
    }

    /// <summary>지금 왼쪽을 보고 있는지</summary>
    public bool IsFacingLeft => _spriteRenderer.flipX;

    // 바라보는 방향을 고정 / 해제 (해제하면 다시 마우스 방향을 따라간다)
    public void LockFacing(bool faceRight)
    {
        _isFacingLocked = true;
        _lockedFaceLeft = !faceRight;
    }
    public void UnlockFacing()
    {
        _isFacingLocked = false;
    }
    /// <summary>게임이 끝나 더 이상 조작할 수 없게 한다 (마지막 노드를 마쳤을 때)</summary>
    public void GameOver()
    {
        _isGameOver = true;
    }

    // 꾹 누르고 있는지 확인하기 위한 입력 액션 (Awake에서 한 번만 찾아 둔다)
    InputAction _attackAction;
    InputAction _dashAction;
    InputAction _superSkillAction;
    InputAction _specialSkillAction;

    void Awake()
    {
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null)
        {
            // FindAction: 이름으로 찾되, 없으면 오류 대신 null을 돌려준다
            _attackAction = playerInput.actions.FindAction("Attack");
            _dashAction = playerInput.actions.FindAction("Dash");
            _superSkillAction = playerInput.actions.FindAction("SuperSkill");
            _specialSkillAction = playerInput.actions.FindAction("SpecialSkill");
        }

        _trailRenderer = GetComponent<TrailRenderer>();
        _spriteRenderer = transform.GetChild(0).GetComponent<SpriteRenderer>();
        _trailRenderer.enabled = false;
        _spriteRenderer.flipX = true;
        _animController = transform.GetChild(0).GetComponent<Animator>();
        _flashBlock = new MaterialPropertyBlock();
        _skills = GetComponent<CharacterSkills>();
        if (_skills == null) _skills = gameObject.AddComponent<RabbitSwordSkills>();     // 없으면 토끼 검사로

        _playerAttack.SetAttackRange(_rangeMultiplier);
    }

    void Update()
    {
        if (_mainSkillCooldown > 0)
        {
            _mainSkillCooldown -= Time.deltaTime;
            _uiPlayerSkill.SetCoolDown(Defines.SKILL.MAIN, MainSkillCooldownRatio);
        }
        if (_subSkillCooldown > 0)
        {
            // 회피기는 충전식: 쿨타임이 끝날 때마다 하나씩 차고, 덜 찼으면 바로 다음 충전을 시작
            _subSkillCooldown -= Time.deltaTime;
            if (_subSkillCooldown <= 0)
            {
                _dashCharges = Mathf.Min(_dashCharges + 1, _maxDashCharges);
                _subSkillCooldown = _dashCharges < _maxDashCharges ? _subSkillCooldown + SubCdDuration : 0f;
            }
            _uiPlayerSkill.SetCoolDown(Defines.SKILL.SUB, SubSkillCooldownRatio);
        }
        _uiPlayerSkill.SetDashCharges(_dashCharges, _maxDashCharges,
                                      SubCdDuration > 0f ? 1f - Mathf.Clamp01(_subSkillCooldown / SubCdDuration) : 0f);
        if (_superSkillCooldown > 0)
        {
            _superSkillCooldown -= Time.deltaTime;
            _uiPlayerSkill.SetCoolDown(Defines.SKILL.SUPER, SuperSkillCooldownRatio);
        }
        if (_specialSkillCooldown > 0)
        {
            _specialSkillCooldown -= Time.deltaTime;
            _uiPlayerSkill.SetCoolDown(Defines.SKILL.SPECIAL, SpecialSkillCooldownRatio);
        }

        // 꾹 누르고 있으면 쿨타임이 끝나는 즉시 다시 발동
        // (각 함수 안에서 쿨타임·공격 중·대시 중 등을 검사하므로, 조건이 맞을 때만 실제로 나간다)
        // 회피기 → 필살기 → 특수기 → 기본기 순서: 같이 누르고 있으면 회피가 가장 먼저, 그다음 큰 스킬이 먼저 나가도록
        if (_dashAction != null && _dashAction.IsPressed()) OnDash();
        if (_specialSkillAction != null && _specialSkillAction.IsPressed()) OnSpecialSkill();
        if (_superSkillAction != null && _superSkillAction.IsPressed()) OnSuperSkill();
        if (_attackAction != null && _attackAction.IsPressed()) OnAttack();

        Vector2 mousePos = Utils.GetMousePos();
        Vector2 dir = (mousePos - (Vector2)_playerAttack.transform.position).normalized;

        // 공격 중에는 방향 고정 (검사가 휘두르는 도중 방향이 바뀌지 않게). 총잡이는 공격 중에도 계속 조준
        if (!_isAttack || _skills.KeepAimingWhileAttacking)
            _playerAttack.transform.right = dir;

        if (!_isDashing && IsControllable && !_isGameOver)
            transform.Translate(_dir * _speed * _moveSpeedRate * SpeedModifierProduct * Time.deltaTime);

        if (_boundaryEnabled)
        {
            transform.position = new Vector3(
                Mathf.Clamp(transform.position.x, _mapMin.x, _mapMax.x),
                Mathf.Clamp(transform.position.y, _mapMin.y, _mapMax.y),
                transform.position.z
            );
        }

        // 바라보는 방향: 고정 중이면 고정된 방향, 아니면 마우스 방향
        bool faceLeft = (_isFacingLocked || _isGameOver) ? _lockedFaceLeft : mousePos.x < transform.position.x;

        if (faceLeft)
        {
            _uiPlayerSkill.transform.position = transform.position + (Vector3.right / 10 * 7f);
            _spriteRenderer.flipX = true;
        }
        else
        {
            _uiPlayerSkill.transform.position = transform.position - (Vector3.right / 10 * 7f);
            _spriteRenderer.flipX = false;
        }
    }

    // 조작은 InputActionSystem을 활용
    void OnMove(InputValue iValue) => _dir = iValue.Get<Vector2>();

    void OnAttack()
    {
        if (_isGameOver) return;
        if (!IsControllable) return;
        if (_mainSkillCooldown > 0) return;
        if (_isDashing) return;
        if (_isAttack) return;
        if (!_skills.CanUseBasic) return; // 총잡이: 총알이 없거나 재장전 중

        _mainSkillCooldown = MainCdDuration * _skills.BasicCooldownScale;
        _isAttack = true;
        BeginEmpoweredAttack();
        _skills.StartBasic(EndAttack);
        OnSkillUsed?.Invoke(SKILL.MAIN);
    }

    void OnDash()
    {
        if (_isGameOver) return;
        if (!IsControllable) return;
        if (_isDashing) return;
        if (_isAttack) return;
        if (_dashCharges <= 0) return;
        if (!_skills.CanUseDash) return; // 캐릭터별 조건 (마법사: 마나)

        _dashCharges--;
        if (_subSkillCooldown <= 0) // 충전 중이 아니었다면 충전 시작
            _subSkillCooldown = SubCdDuration;
        _uiPlayerSkill.SetCoolDown(SKILL.SUB, SubSkillCooldownRatio);

        StartCoroutine(DashRoutine());
        OnSkillUsed?.Invoke(SKILL.SUB);
    }

    void OnSuperSkill()
    {
        if (_isGameOver) return;
        if (!IsControllable) return;
        if (_superSkillCooldown > 0) return;
        if (_isAttack) return;
        if (!_skills.CanUseSuper) return;

        _superSkillCooldown = SuperCdDuration;
        StartCoroutine(_skills.SuperRoutine()); // 캐릭터별 특수기 (강화가 있으면 그 안에서 강화 동작)
        OnSkillUsed?.Invoke(SKILL.SUPER);
    }

    void OnSpecialSkill()
    {
        if (_isGameOver) return;
        if (!IsControllable) return;
        if (_specialSkillCooldown > 0) return;
        if (_isAttack) return;

        // 게이지 충전식(검사 투지 충전): 쿨타임 대신 게이지가 가득일 때만 쓸 수 있다
        if (_skills.UsesSpecialGauge)
        {
            if (!_skills.TryUseSpecialGauge()) return;
        }
        else
        {
            _specialSkillCooldown = SpecialCdDuration;
        }

        StartCoroutine(_skills.SpecialRoutine()); // 캐릭터별 필살기
        OnSkillUsed?.Invoke(SKILL.SPECIAL);
    }

    // 플레이어에 표시되는 텍스트 초기화 및 필살기 연출 캔버스 연결
    public void SetInitChar(string name)
    {
        _hpTxt.text = _maxHp.ToString();
        _nameTxt.text = name;
        _skills.OnInit(); // 캐릭터별 준비 (토끼 검사: 필살기 연출 캔버스 찾기)
    }

    /// <summary>머리 위 이름만 바꾼다 (연습방에서 닉네임을 바꿨을 때)</summary>
    public void SetNameText(string name)
    {
        if (_nameTxt != null) _nameTxt.text = name;
    }
    public IEnumerator MoveToPositionRoutine(Vector2 target)
    {
        // 진행 중인 스킬 강제 중단 + 상태 초기화
        StopAllCoroutines(); // 특수기, 대쉬 등 모든 코루틴 중단
        _playerAttack.ForceStop();
        _skills.OnNodeMove(); // 캐릭터별 정리 (검사: 특수기 준비 자세 풀기, 강화 코루틴·버프 정리)

        _isAttack = false;
        _isDashing = false;
        _damageMultiplier = 1f;
        _attackEmpowerRate = 1f;
        _trailRenderer.enabled = false;
        SetFlash(0f);
        _moveSpeedRate = 1f; // 특수기 차징 중에 끊겼을 수 있으므로 원래대로

        // 다음 노드는 모든 스킬을 바로 쓸 수 있는 상태로 시작
        ResetCooldowns();

        // Time.timeScale이 0일 경우 대비 복구
        if (Time.timeScale == 0f)
            Time.timeScale = 1f;

        SetControllable(false);

        Vector2 start = transform.position;
        float elapsed = 0f;

        while (elapsed < _nodeMoveDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / _nodeMoveDuration);
            transform.position = Vector2.Lerp(start, target, t);
            yield return null;
        }

        transform.position = target;

        // 무적/히트박스 상태도 초기화
        _invincibleCount = 0;
        _playerHitBox.enabled = true;
        _spriteRenderer.enabled = true;

        SetControllable(true);
    }
    // 지속시간동안 무적 부여
    public void StartInvincible(float duration)
    {
        StartCoroutine(ExternalInvincibleRoutine(duration));
    }

    private IEnumerator ExternalInvincibleRoutine(float duration)
    {
        _invincibleCount++;
        _playerHitBox.enabled = false;

        yield return new WaitForSeconds(duration);

        _invincibleCount--;
        if (_invincibleCount <= 0)
            _playerHitBox.enabled = true;
    }
    /// <summary>모든 스킬 쿨타임 초기화 + 회피기 충전 가득 (노드 이동·노드 재시작)</summary>
    public void ResetCooldowns()
    {
        _mainSkillCooldown = 0f;
        _subSkillCooldown = 0f;
        _superSkillCooldown = 0f;
        _specialSkillCooldown = 0f;
        _dashCharges = _maxDashCharges;
        _uiPlayerSkill.SetCoolDown(Defines.SKILL.MAIN, 0f);
        _uiPlayerSkill.SetCoolDown(Defines.SKILL.SUB, 0f);
        _uiPlayerSkill.SetCoolDown(Defines.SKILL.SUPER, 0f);
        _uiPlayerSkill.SetCoolDown(Defines.SKILL.SPECIAL, 0f);
    }

    // 노드 재시작용 초기화 (HP 가득)
    public void ResetState() => ResetState(_maxHp);

    /// <summary>쓰러진 플레이어를 hp만큼의 체력으로 일으킨다 (노드를 클리어했을 때. 일어나서 출구 포털로 걸어갈 수 있다)</summary>
    public void Revive(int hp)
    {
        if (!_isDead) return;
        ResetState(Mathf.Clamp(hp, 1, _maxHp));
        VFXManager.Instance.Play("LightHitVFX", transform.position); // 반짝 하고 일어난다
    }

    void ResetState(int hp)
    {
        _hp = hp;
        _isAttack = false;
        _isDashing = false;
        _isGameOver = false;
        _isDead = false;
        _invincibleCount = 0;
        _damageMultiplier = 1f;
        _attackEmpowerRate = 1f;
        _moveSpeedRate = 1f;
        _dashCharges = _maxDashCharges;

        _playerHitBox.enabled = true;
        _spriteRenderer.enabled = true;
        _trailRenderer.enabled = false;

        // 쓰러진 모습에서 기본 자세로 되돌린다
        _animController.ResetTrigger("isDead");
        _animController.Play("Idle", 0, 0f);

        ResetCooldowns();
        _skills.OnResetState();  // 캐릭터별 (검사: 받아치기 자세·투지 게이지·다음 공격 강화 / 총잡이: 탄창 채우기, 쌍권총 끝내기)

        // HP 텍스트 갱신
        if (_hpTxt != null)
            _hpTxt.text = _hp.ToString();

        SetControllable(true);
    }
    // ── 아이템 효과 적용 메서드 ─────────────────────────────
    public void RecoverHp(int amount)
    {
        _hp = Mathf.Min(_hp + amount, _maxHp);
        _hpTxt.text = _hp.ToString();
    }

    public void AddAtk(float amount)
    {
        _atk += amount;
    }

    public void AddRange(float amount)
    {
        _rangeMultiplier += amount;
        _playerAttack.SetAttackRange(_rangeMultiplier);
        OnRangeChanged?.Invoke(); // 공격범위에 따라 효과가 바뀌는 아티팩트(돋보기 안경)용
    }

    /// <summary>공격속도 증가 (0.2 = +20%). 빼려면 음수</summary>
    public void AddAttackSpeed(float amount)
    {
        _attackSpeed += amount;
    }

    public void AddCritRate(float amount)
    {
        _critRate += amount;
    }

    // 기본기·특수기·필살기의 실제 동작은 캐릭터별 CharacterSkills(RabbitSwordSkills, RabbitGunnerSkills)에 있다

    // 머티리얼 에셋은 그대로 두고, 이 SpriteRenderer에만 _FlashAmount 값을 적용 (1 = 완전 흰색, 0 = 원래 그림)
    public void SetFlash(float amount)
    {
        _spriteRenderer.GetPropertyBlock(_flashBlock); // 스프라이트 텍스처 등 기존 값 유지
        _flashBlock.SetFloat(FlashAmountId, amount);
        _spriteRenderer.SetPropertyBlock(_flashBlock);
    }

    // ── 데미지 계산 ──────────────────────────────────────────
    // 공격 종류(AttackType)를 넘기면 그 스킬에 박힌 보석(루비·다이아)이 붙는다. 없으면 보석 없이 (아티팩트 등)
    public int DamageReturn()
    {
        return DamageReturn(out _);
    }
    public int DamageReturn(out bool isCrit) => CalcDamage(false, -1, out isCrit);
    /// <summary>forceCrit이면 확정 치명타 (총잡이 퀵 드로우)</summary>
    public int DamageReturn(bool forceCrit, out bool isCrit) => CalcDamage(forceCrit, -1, out isCrit);

    public int DamageReturn(AttackType type) => CalcDamage(false, (int)ToSkill(type), out _);
    public int DamageReturn(AttackType type, out bool isCrit) => CalcDamage(false, (int)ToSkill(type), out isCrit);
    public int DamageReturn(AttackType type, bool forceCrit, out bool isCrit) => CalcDamage(forceCrit, (int)ToSkill(type), out isCrit);

    /// <summary>
    /// 맞은 위치를 아는 공격용 (EnemyHitbox). 확정 치명타 조건(칼끝 일격 등)에 맞으면 무조건 치명타
    /// </summary>
    public int DamageReturn(Vector2 hitPoint, out bool isCrit) => DamageReturn(hitPoint, -1, out isCrit);
    public int DamageReturn(AttackType type, Vector2 hitPoint, out bool isCrit) => DamageReturn(hitPoint, (int)ToSkill(type), out isCrit);

    int DamageReturn(Vector2 hitPoint, int skill, out bool isCrit)
    {
        bool forceCrit = CheckCritRules(hitPoint);

        // 확정 치명타 조건으로 터졌다면 맞은 자리에서 "칭!" (일반 치명타와 구분되게)
        if (forceCrit)
        {
            VFXManager.Instance.Play("LightHitVFX", hitPoint);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1f, 0.7f);
        }
        return CalcDamage(forceCrit, skill, out isCrit);
    }

    /// <summary>확정 치명타 조건(칼끝 일격 등) 중 하나라도 맞는지만 확인 (이펙트 없음, 총잡이가 직접 판정할 때)</summary>
    public bool CheckCritRules(Vector2 hitPoint)
    {
        foreach (var rule in _critRules)
            if (rule(hitPoint)) return true;
        return false;
    }

    // skill: 보석을 적용할 스킬 (-1이면 보석 없음)
    int CalcDamage(bool forceCrit, int skill, out bool isCrit)
    {
        float gemDamage = 0f, gemCritRate = 0f, gemCritDamage = 0f;
        if (skill >= 0 && HasGems)
        {
            var s = (SKILL)skill;
            gemDamage = Gems.DamageBonus(this, s);
            gemCritRate = Gems.CritRateBonus(this, s);
            gemCritDamage = Gems.CritDamageBonus(this, s);
        }

        float base_ = Random.Range(_atk * 0.9f, _atk * 1.1f);
        isCrit = forceCrit || Random.Range(0, 100f) < _critRate + gemCritRate;
        float damage = isCrit ? base_ * (_critDamageRate + gemCritDamage) : base_;
        damage *= (1f + _atkMultiplierBonus + gemDamage);
        return (int)(damage * _damageMultiplier * _attackEmpowerRate * _basicHitRate);
    }

    /// <summary>PlayerAttack이 기본기 판정을 켜고 끌 때 그 타의 데미지 배율을 알려준다</summary>
    public void SetBasicHitRate(float rate) => _basicHitRate = rate;

    public bool DamageTaken()
    {
        LastHitParried = false;
        if (IsInvincible || _isGameOver) return false;
        if (_skills.TryBlockHit()) // 캐릭터별 막기 (검사 받아치기: 자세 중이면 피해 대신 반격, 탄환은 사라진다)
        {
            LastHitParried = true;
            return true;
        }

        _hp--;
        _hpTxt.text = _hp.ToString();
        if (IngameManager.Instance != null) IngameManager.Instance.NotifyPlayerHit(this); // 노 히트 보너스 판정
        OnDamaged?.Invoke();

        SoundManager.Instance?.PlaySFX("SFX/Hit");
        FloatingTextManager.Instance.ShowDamage(transform.position);

        if (_hp <= 0)
        {
            Die();
            return true;
        }

        StartCoroutine(InvincibleRoutine());
        return true;
    }

    // 쓰러짐: 이 플레이어만 멈춘다. 전멸인지(게임오버) 판단과 연출은 IngameManager가 맡는다
    void Die()
    {
        _isDead = true;
        _isGameOver = true;

        // 진행 중이던 스킬·대쉬·무적 깜빡임을 모두 멈추고 상태를 정리한다
        // (멈추지 않으면 끝나는 순간 히트박스를 다시 켜서, 쓰러진 플레이어가 탄환을 막아 버린다)
        StopAllCoroutines();
        _playerAttack.ForceStop();
        _skills.OnResetState(); // 캐릭터별 진행 중인 스킬도 끊는다 (총잡이 개틀링·쌍권총 등)
        _isAttack = false;
        _isDashing = false;
        _invincibleCount = 0;
        _damageMultiplier = 1f;
        _attackEmpowerRate = 1f;
        _moveSpeedRate = 1f;
        SetFlash(0f);
        _spriteRenderer.enabled = true;
        _trailRenderer.enabled = false;
        _playerHitBox.enabled = false;        // 쓰러진 플레이어는 더 맞지 않는다

        _animController.SetTrigger("isDead"); // 쓰러지는 애니메이션 (Any State에서 바로 전환)

        if (IngameManager.Instance != null) IngameManager.Instance.OnPlayerDowned(this);
    }

    // ── 피격 무적 + 깜빡임 ───────────────────────────────────
    IEnumerator InvincibleRoutine()
    {
        _invincibleCount++;
        _playerHitBox.enabled = false;

        float elapsed = 0f;
        while (elapsed < _invisibleTime)
        {
            _spriteRenderer.enabled = false;
            yield return new WaitForSeconds(_blinkInterval);
            _spriteRenderer.enabled = true;
            yield return new WaitForSeconds(_blinkInterval);
            elapsed += _blinkInterval * 2f;
        }

        _spriteRenderer.enabled = true;
        _invincibleCount--;
        if (_invincibleCount <= 0)
            _playerHitBox.enabled = true;
    }

    // ── 스킬 강화 (숙련도) ──────────────────────────────────
    /// <summary>
    /// SkillGemManager에서 붙은 강화를 켠다 (같은 보석 3개). 실제 동작은 캐릭터별 CharacterSkills가 처리
    /// (캐릭터별 CharacterSkills: RabbitSwordSkills · RabbitGunnerSkills · RabbitMageSkills)
    /// </summary>
    public void ApplySkillUpgrade(SkillUpgradeType type)
    {
        if (_skills != null && _skills.ApplyUpgrade(type)) return;
        Debug.LogWarning($"[PlayerController] {name}의 캐릭터가 처리하지 않는 강화입니다: {type}");
    }

    public void RemoveSkillUpgrade(SkillUpgradeType type)
    {
        if (_skills != null && _skills.RemoveUpgrade(type)) return;
        Debug.LogWarning($"[PlayerController] {name}의 캐릭터가 해제하지 못하는 강화입니다: {type}");
    }

    // ── 캐릭터 스킬·강화가 쓰는 함수들 ─────────────────────────
    // (CharacterSkills·강화 컴포넌트가 플레이어 상태를 바꿀 때는 private 변수를 직접 건드리지 않고 이 함수들을 거친다)

    public PlayerAttack Attack => _playerAttack;
    public CharacterSkills Skills => _skills;
    public float SpecialDamageBonus => _specialDamageBonus;

    /// <summary>무적 시작 (필살기 연출처럼 끝나는 시점을 직접 정할 때). 반드시 PopInvincible과 짝으로</summary>
    public void PushInvincible()
    {
        _invincibleCount++;
        _playerHitBox.enabled = false;
    }

    public void PopInvincible()
    {
        _invincibleCount = Mathf.Max(0, _invincibleCount - 1);
        if (_invincibleCount <= 0) _playerHitBox.enabled = true;
    }
    public SpriteRenderer CharSprite => _spriteRenderer;
    /// <summary>플레이어 그림의 애니메이터 (히트스톱 때 때린 플레이어의 동작만 잠깐 멈추는 데 사용)</summary>
    public Animator Anim => _animController;
    /// <summary>조작할 수 없는 상태인지 (쓰러졌거나 게임이 끝났거나)</summary>
    public bool IsGameOver => _isGameOver;
    /// <summary>HP가 0이 되어 쓰러졌는지</summary>
    public bool IsDead => _isDead;
    /// <summary>쓰러지지 않았는지 (적의 표적·전멸 판정 기준)</summary>
    public bool IsAlive => !_isDead;
    public bool IsAttacking { get => _isAttack; set => _isAttack = value; }
    public bool IsSuperKeyHeld => _superSkillAction != null && _superSkillAction.IsPressed();
    public bool IsAttackKeyHeld => _attackAction != null && _attackAction.IsPressed(); // 총잡이 차지샷
    public bool IsDashKeyHeld => _dashAction != null && _dashAction.IsPressed();       // 차지 중 구르기로 취소
    public bool IsSpecialKeyHeld => _specialSkillAction != null && _specialSkillAction.IsPressed(); // 마법사 차지 캐논
    public float DashDistance => _dashDistance;
    public float ExtraDashInvincibleTime => _extraDashInvincibleTime;

    public void SetMoveSpeedRate(float rate) => _moveSpeedRate = rate;

    // ── 이동속도 배율 (여러 효과가 겹쳐도 서로 덮어쓰지 않게 이름표별로 곱한다) ──
    // SetMoveSpeedRate는 스킬 하나가 "지금 느려짐"을 직접 켜고 끄는 용도, 이쪽은 버프·디버프처럼 따로 겹치는 효과용
    readonly System.Collections.Generic.Dictionary<object, float> _speedModifiers = new();
    float SpeedModifierProduct
    {
        get
        {
            float m = 1f;
            foreach (var v in _speedModifiers.Values) m *= v;
            return m;
        }
    }
    /// <summary>key 이름표로 이동속도 배율을 켠다 (같은 key로 다시 부르면 값만 바뀐다)</summary>
    public void SetSpeedModifier(object key, float multiplier) => _speedModifiers[key] = multiplier;
    /// <summary>key 이름표의 이동속도 배율을 끈다</summary>
    public void ClearSpeedModifier(object key) => _speedModifiers.Remove(key);

    public void SetDamageMultiplier(float multiplier) => _damageMultiplier = multiplier;
    public void PlayAnim(string trigger) => _animController.SetTrigger(trigger);

    // (검사 특수기의 준비 자세·휘두르기 애니메이션은 RabbitSwordSkills로 옮겼다)

    /// <summary>공격을 시작할 때: "다음 공격 강화"가 준비돼 있으면 이번 공격에 적용 (캐릭터별, 검사 도약의 일격)</summary>
    public void BeginEmpoweredAttack() => _attackEmpowerRate = _skills.ConsumeAttackEmpower();

    /// <summary>공격이 끝났을 때: 공격 중 상태와 강화 배율을 원래대로</summary>
    public void EndAttack()
    {
        _isAttack = false;
        _attackEmpowerRate = 1f;
    }

    /// <summary>기본기 쿨타임을 지금부터 다시 시작 (차징 후 발사하는 기본기: 쏜 순간부터 쿨타임이 돌게)</summary>
    public void RestartMainCooldown()
    {
        _mainSkillCooldown = MainCdDuration * _skills.BasicCooldownScale;
        RefreshSkillUI(SKILL.MAIN);
    }

    /// <summary>기본기 쿨타임 변경 (쿨타임 × multiply + add)</summary>
    public void ModifyMainCooldown(float multiply, float add)
        => _mainSkillCooldownDuration = _mainSkillCooldownDuration * multiply + add;

    /// <summary>특수기 쿨타임 길이를 정한다 (강화로 특수기 방식이 바뀔 때)</summary>
    public float SuperCooldownDuration => _superSkillCooldownDuration;

    public void SetSuperCooldownDuration(float duration)
    {
        _superSkillCooldownDuration = Mathf.Max(0f, duration);
        RefreshSkillUI(SKILL.SUPER);
    }

    /// <summary>회피기 쿨타임 변경 (쿨타임 + add, 최소 0.1초)</summary>
    public void ModifySubCooldown(float add)
        => _subSkillCooldownDuration = Mathf.Max(0.1f, _subSkillCooldownDuration + add);

    /// <summary>회피기 최대 충전 수 변경. 고르자마자 하나 더 쓸 수 있게 충전도 하나 채운다</summary>
    public void SetMaxDashCharges(int max)
    {
        _maxDashCharges = Mathf.Max(_maxDashCharges, max);
        _dashCharges = Mathf.Min(_dashCharges + 1, _maxDashCharges);
        // 이미 가득 찼는데 쿨타임이 돌고 있었다면 멈추고, 덜 찼는데 멈춰 있었다면 충전 시작
        if (_dashCharges >= _maxDashCharges) _subSkillCooldown = 0f;
        else if (_subSkillCooldown <= 0f) _subSkillCooldown = SubCdDuration;
        RefreshSkillUI(SKILL.SUB);
    }

    /// <summary>회피기 최대 충전 수를 되돌린다 (강화 해제)</summary>
    public void ResetMaxDashCharges(int max)
    {
        _maxDashCharges = Mathf.Max(1, max);
        _dashCharges = Mathf.Min(_dashCharges, _maxDashCharges);
        if (_dashCharges >= _maxDashCharges) _subSkillCooldown = 0f;
        RefreshSkillUI(SKILL.SUB);
    }

    /// <summary>필살기 쿨타임 길이 변경 (달의 가호 9초, 투지 충전 0초)</summary>
    public void SetSpecialCooldownDuration(float duration)
    {
        _specialSkillCooldownDuration = duration;
        _specialSkillCooldown = Mathf.Min(_specialSkillCooldown, duration);
        RefreshSkillUI(SKILL.SPECIAL);
    }

    /// <summary>특수기 쿨타임을 전체 길이의 ratio만큼 늘린다 (받아치기 실패)</summary>
    public void ExtendSuperCooldown(float ratio)
    {
        _superSkillCooldown += SuperCdDuration * ratio;
        RefreshSkillUI(SKILL.SUPER);
    }

    /// <summary>특수기 쿨타임을 전체 길이의 ratio만큼 돌려받는다 (받아치기 성공)</summary>
    public void RefundSuperCooldown(float ratio)
    {
        _superSkillCooldown = Mathf.Max(0f, _superSkillCooldown - SuperCdDuration * ratio);
        RefreshSkillUI(SKILL.SUPER);
    }

    /// <summary>플레이어 옆 스킬 UI의 쿨타임 표시를 지금 값으로 다시 그린다</summary>
    public void RefreshSkillUI(SKILL skill)
    {
        if (_uiPlayerSkill == null) return;
        float ratio = skill switch
        {
            SKILL.MAIN => MainSkillCooldownRatio,
            SKILL.SUB => SubSkillCooldownRatio,
            SKILL.SUPER => SuperSkillCooldownRatio,
            _ => SpecialSkillCooldownRatio,
        };
        _uiPlayerSkill.SetCoolDown(skill, ratio);
    }

    /// <summary>맵 경계 안으로 좌표를 맞춘다 (경계가 꺼져 있으면 그대로)</summary>
    public Vector2 ClampToMap(Vector2 p) => _boundaryEnabled
        ? new Vector2(Mathf.Clamp(p.x, _mapMin.x, _mapMax.x), Mathf.Clamp(p.y, _mapMin.y, _mapMax.y))
        : p;

    /// <summary>순간이동 (꼬리가 이동 경로를 따라 길게 그려지지 않게 지운다)</summary>
    public void TeleportTo(Vector2 target)
    {
        _trailRenderer.Clear();
        transform.position = new Vector3(target.x, target.y, transform.position.z);
        _trailRenderer.Clear();
    }

    public void RaiseDashStarted() => OnDashStarted?.Invoke();
    public void RaiseDashEnded() => OnDashEnded?.Invoke();

    // ── 회피기 ──────────────────────────────────────────────
    IEnumerator DashRoutine()
    {
        // 캐릭터가 회피기를 통째로 바꾸는 경우 (예: 순간이동 강화 — 미끄러지지 않고 바로 이동한다)
        if (_skills.OverridesDash)
        {
            yield return StartCoroutine(_skills.DashOverrideRoutine());
            _skills.OnDashFinished();
            yield break;
        }

        _isDashing = true;
        _invincibleCount++;
        _playerHitBox.enabled = false;
        _trailRenderer.enabled = true;

        OnDashStarted?.Invoke();

        // 캐릭터별 배율 (검사 질풍베기: 더 빠르고 조금 더 멀리 / 방패 돌진: 짧고 빠르게)
        float maxDistance = _dashDistance * _skills.DashDistanceRate * GemRangeRate(SKILL.SUB);
        float duration = _dashDuration * _skills.DashDurationRate;

        Vector2 startPos = transform.position;
        Vector2 mouseWorldPos = Utils.GetMousePos();
        Vector2 dirToMouse = mouseWorldPos - startPos;
        Vector2 dashDirection = dirToMouse.normalized;
        float finalDashDistance = Mathf.Min(maxDistance, dirToMouse.magnitude);

        // 캐릭터별: 커서 반대쪽으로 끝까지 (총잡이 백스텝 산탄)
        if (_skills.DashAwayFromCursor)
        {
            dashDirection = dirToMouse.sqrMagnitude > 0.0001f ? -dashDirection : (_lockedFaceLeft ? Vector2.right : Vector2.left);
            finalDashDistance = maxDistance;
        }
        Vector2 targetPos = startPos + dashDirection * finalDashDistance;
        _skills.OnDashStarted(startPos);  // 캐릭터별 (총잡이: 산탄, 탄피 폭탄 / 검사: 질풍베기 준비)
        _skills.OnDashAim(dashDirection); // 캐릭터별 (검사 방패 돌진: 방패를 돌진 방향 앞에 든다)

        _animController.SetTrigger("isDash");
        SoundManager.Instance.PlaySFX("SFX/Player_Dash");
        if (!string.IsNullOrEmpty(_skills.DashStartVfx))
            VFXManager.Instance.Play(_skills.DashStartVfx, startPos); // 박차고 나가는 자리에 먼지 (캐릭터별)
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float curveT = _dashCurve.Evaluate(elapsed / duration);
            transform.position = Vector2.Lerp(startPos, targetPos, curveT);

            if (_boundaryEnabled)
            {
                transform.position = new Vector3(
                    Mathf.Clamp(transform.position.x, _mapMin.x, _mapMax.x),
                    Mathf.Clamp(transform.position.y, _mapMin.y, _mapMax.y),
                    transform.position.z
                );
            }

            _skills.OnDashMoving(); // 캐릭터별 (검사 질풍베기: 지나가는 자리의 적을 벤다)

            if (Vector2.Distance(startPos, transform.position) >= finalDashDistance * 0.95f)
                break;

            yield return null;
        }

        _trailRenderer.enabled = false;
        _isDashing = false;
        _skills.OnDashFinished();   // 캐릭터별 (총잡이: 재장전 / 검사: 도약의 일격 준비, 방패 내리기)
        OnDashEnded?.Invoke();

        if (_extraDashInvincibleTime > 0)
            yield return new WaitForSeconds(_extraDashInvincibleTime);

        _invincibleCount--;
        if (_invincibleCount <= 0)
            _playerHitBox.enabled = true;
    }
}
