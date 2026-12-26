using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Defines;

/// <summary>
/// 토끼 마법사의 스킬. 기본기를 뺀 스킬은 마나를 쓰고, 마나는 스킬을 쓴 직후 잠시 회복이 멈춘다.
///   기본기 : 손끝에서 쏜 마력 구슬이 커서 위치에 닿아 폭발
///   회피기 : 커서 쪽으로 텔레포트 (도착 후 잠깐 무적)
///   특수기 : 플레이어 주위에 마력탄을 만들어 쓴 순간의 커서 위치로 발사
///   필살기 : 차징 후 레이저. 쿨타임 대신 "게이지식 필살기" 훅으로 마나가 모자라면 막는다
/// 숙련도 강화는 스킬마다 하나만 고른다 (종류는 Defines.SkillUpgradeType의 Mage…, 설명은 강화 데이터 에셋).
/// 수치는 모두 인스펙터(프리팹)에서 조정하고, 쿨타임은 프리팹의 PlayerController에 있다.
/// </summary>
public class RabbitMageSkills : CharacterSkills
{
    [Header("마나")]
    [SerializeField] float _maxMana = 100f;
    [SerializeField] float _manaRegen = 10f;          // 초당
    [SerializeField] float _regenDelay = 1f;          // 기본기를 뺀 스킬을 쓴 뒤 회복이 멈추는 시간

    [Header("기본기: 마력 폭발")]
    [SerializeField] float _basicRadius = 0.9f;
    [SerializeField] float _basicDelay = 0.25f;       // 손에서 쏜 마력 구슬이 목표에 닿아 터지기까지 (거리와 상관없이 일정)
    [SerializeField] float _basicDamageRate = 1.5f;
    [SerializeField] float _castMuzzleOffset = 0.45f; // 조준점(AttackArea)에서 구슬이 나가는 거리

    [Header("기본기 강화: 마나 흡수")]
    [SerializeField] float _drainPerHit = 4f;          // 맞힌 적 한 마리당

    [Header("기본기 강화: 에너지 볼트")]
    [SerializeField] float _boltDamageRate = 2f;
    [SerializeField] float _boltSpeed = 12f;
    [SerializeField] float _boltRange = 30f;           // 사실상 화면 끝까지
    [SerializeField] float _boltTapTime = 0.2f;        // 이보다 짧게 누르면 차징 없이 바로 발사
    [SerializeField] float _boltChargeTime = 1f;       // 차징 시작부터 최대까지
    [SerializeField] float _boltMaxScale = 2f;         // 최대 차징 시 크기·피해 배율
    [SerializeField] float _boltSize = 0.75f;
    [SerializeField] float _boltHitRadius = 0.375f;    // 적에게 닿았다고 보는 반경 (차징 배율만큼 커짐)
    [SerializeField] float _boltBlastRadius = 0.9f;    // 닿은 자리의 작은 폭발 (차징 배율만큼 커짐)
    [SerializeField, Range(0f, 1f)] float _boltChargeMoveRate = 0.6f;

    [Header("기본기 강화: 연속 적중")]
    [SerializeField] float _comboSpeedPerStack = 0.2f;
    [SerializeField] int _comboMaxStacks = 5;
    [SerializeField] float _comboResetTime = 5f;       // 이 시간 동안 기본기를 안 쓰면 중첩이 사라진다

    [Header("기본기 강화: 추적 마법")]
    [SerializeField] float _seekerDamageRate = 1.2f;

    [Header("회피기: 텔레포트")]
    [SerializeField] float _teleportMana = 10f;
    [SerializeField] float _teleportInvincible = 0.2f; // 도착한 뒤 무적

    [Header("회피기 강화: 비전 가속")]
    [SerializeField] float _hasteDuration = 2f;        // 텔레포트 후 이 시간 동안
    [SerializeField] float _hasteManaRate = 0.5f;      // 스킬 마나 소모 배율 (텔레포트 자신과 레이저 사용 조건은 제외)

    [Header("회피기 강화: 텔레포트 마스터리")]
    [SerializeField] float _masteryRangeRate = 1.3f;
    [SerializeField] float _masteryCooldownCut = 1f;

    [Header("회피기 강화: 위습 소환 (텔레포트 대신)")]
    [SerializeField] float _wispInvincible = 1f;       // 제자리 무적 시간
    [SerializeField, Range(0f, 1f)] float _wispMoveRate = 0.2f; // 무적 동안 이동속도 (80% 감소)
    [SerializeField] float _wispCooldownAdd = 2f;
    [SerializeField] int _wispCount = 3;
    [SerializeField] float _wispDamageRate = 0.5f;
    [SerializeField] float _wispOrbitRadius = 0.9f;
    [SerializeField] float _wispOrbitSpeed = 180f;     // 초당 각도
    [SerializeField] float _wispSpeed = 16f;

    [Header("회피기 강화: 기분 전환")]
    [SerializeField] float _elementDuration = 3f;      // 화상·젖음 지속 시간
    [SerializeField] float _burnPerSecond = 0.2f;
    [SerializeField] float _wetBonus = 0.3f;
    [SerializeField] float _shockRate = 0.5f;
    [SerializeField] float _shockRadius = 10f;         // 전기: 맞은 적 주변 전파 반경 (기본기와 별개. 공격범위 증가는 반영)

    [Header("특수기: 마력탄")]
    [SerializeField] float _orbMana = 40f;
    [SerializeField] int _orbCount = 3;
    [SerializeField] float _orbAppearTime = 0.08f;    // 마력탄이 생기고 첫 발이 나가기까지
    [SerializeField] float _orbInterval = 0.1f;       // 발사 간격
    [SerializeField] float _orbSpawnRadius = 0.8f;    // 플레이어 주위 어디에 생기는지
    [SerializeField] float _orbSpeed = 12f;
    [SerializeField] float _orbBlastRadius = 1.4f;    // 중간 크기 원
    [SerializeField] float _orbDamageRate = 2f;
    [SerializeField] float _orbHitRadius = 0.3f;      // 날아가다 적에게 닿았다고 보는 반경

    [Header("특수기 강화: 폭발 마력탄")]
    [SerializeField] float _explodeDamageRate = 3f;    // 폭발 범위는 _orbBlastRadius

    [Header("특수기 강화: 분열 마력탄")]
    [SerializeField] float _splitStartChance = 0.9f;   // 첫 분열 확률
    [SerializeField] float _splitChanceStep = 0.2f;    // 분열할 때마다 줄어드는 확률
    [SerializeField] float _splitDamageRate = 1f;
    [SerializeField] float _splitSpeed = 14f;
    [SerializeField] float _splitPopTime = 0.25f;      // 새 마력탄이 바깥쪽으로 튀어 나가는 시간 (이 동안은 맞지 않음)

    [Header("특수기 강화: 궤도 마력탄")]
    [SerializeField] float _orbitDuration = 2f;
    [SerializeField] float _orbitCooldown = 5f;        // 이 강화를 고르면 특수기 쿨타임이 이 값이 된다
    [SerializeField] float _orbitTickRate = 0.6f;      // 한 번 닿을 때 피해
    [SerializeField] float _orbitTickInterval = 0.3f;  // 같은 오브가 같은 적을 다시 때리기까지
    [SerializeField] float _orbitRadius = 1.3f;        // 플레이어에서 오브까지 거리
    [SerializeField] float _orbitSpeed = 240f;         // 초당 각도
    [SerializeField] float _orbitHitRadius = 0.35f;

    [Header("특수기 강화: 마력 붕괴")]
    [SerializeField] float _decayDuration = 3f;
    [SerializeField] float _decayBonus = 0.1f;         // 받는 피해 증가 비율
    [SerializeField] float _decayExtend = 1f;          // 마력탄 하나가 맞을 때마다 늘어나는 디버프 시간
    [SerializeField] float _decayMaxRemaining = 6f;    // 늘려도 남은 시간이 이 값을 넘지 않게

    [Header("필살기: 마력 레이저")]
    [SerializeField] float _laserMinMana = 50f;
    [SerializeField] float _laserChargeTime = 1f;
    [SerializeField] float _laserManaPerSecond = 50f;
    [SerializeField] float _laserTickInterval = 0.25f;
    [SerializeField] float _laserDamageRate = 2.5f;
    [SerializeField, Range(0f, 1f)] float _laserMoveRate = 0.5f; // 차징·레이저 중 이동속도
    [SerializeField] float _laserTurnSpeed = 30f;     // 커서를 따라 도는 속도 (초당 각도, 작을수록 느리게)
    [SerializeField] float _laserLength = 24f;
    [SerializeField] float _laserWidth = 0.7f;
    [SerializeField] float _laserMuzzleOffset = 0.5f; // 조준점(AttackArea)에서 레이저가 시작되는 거리

    [Header("필살기 강화: 천벌의 빛 (레이저 강화)")]
    [SerializeField] float _judgeDrainRate = 0.667f;   // 레이저 마나 소모 배율 (레이저 지속 시간이 그 역수만큼 길어진다)
    [SerializeField] float _judgeInterval = 1f;        // 레이저 중 이 간격마다 마력탄이 튀어나온다
    [SerializeField] int _judgeOrbCount = 3;
    [SerializeField] float _judgeDamageRate = 1f;      // 마력탄 하나의 빛줄기 피해
    [SerializeField] float _judgePopTime = 0.2f;       // 몸에서 튀어나오는 시간

    [Header("필살기 강화: 차지 캐논")]
    [SerializeField] float _cannonBaseCharge = 1f;     // 기본 차징 (마나를 쓰지 않음)
    // 더 모으는 시간은 마나가 다 떨어질 때까지. 피해·굵기는 "모으며 쓴 마나 ÷ 최대 마나" 비율로 정해진다
    [SerializeField] float _cannonManaPerSecond = 30f; // 더 모으는 동안 마나 소모
    [SerializeField] float _cannonDamageMin = 8f;      // 기본 차징만 했을 때
    [SerializeField] float _cannonDamageMax = 24f;     // 끝까지 모았을 때
    [SerializeField] float _cannonWidthMin = 1.2f;
    [SerializeField] float _cannonWidthMax = 2.6f;
    [SerializeField, Range(0f, 1f)] float _cannonMoveRate = 0.5f;

    [Header("필살기 강화: 대마도사 각성")]
    [SerializeField] float _awakenDuration = 5f;
    [SerializeField] float _awakenSpread = 25f;        // 기본기가 3갈래로 나갈 때 양옆 각도
    [SerializeField] float _awakenMoveRate = 1.3f;     // 이동속도 배율
    [SerializeField] float _awakenCooldown = 30f;      // 각성 쿨타임 (쓴 순간부터, 노드를 옮기면 초기화)

    [Header("필살기 강화: 별의 비")]
    [SerializeField] float _starManaPerMeteor = 5f;    // 쓴 마나 이만큼당 유성 1개 (남은 마나를 전부 쓴다)
    [SerializeField] float _starInterval = 0.12f;      // 유성이 떨어지는 간격
    [SerializeField] float _starAreaRadius = 3f;       // 커서 주변 이 반경 안에 무작위로
    [SerializeField] float _starWarnTime = 0.35f;      // 그림자 예고 = 떨어지는 시간
    [SerializeField] float _starBlastRadius = 1f;     // 떨어진 자리의 폭발 연출 크기 (피해 범위는 _starAreaRadius)
    [SerializeField] float _starDamageRate = 1.8f;

    [Header("그림")]
    [SerializeField] Sprite _circleSprite;            // 범위 표시용 꽉 찬 원 (총잡이 수류탄과 같은 그림)
    [SerializeField] Sprite _ringSprite;              // 퍼져 나가는 고리 (ShockwaveRing)
    [SerializeField] Sprite _orbSprite;               // 빛나는 구슬 (ItemGlow)

    // 마법사 색 (적 공격 예고의 빨간색과 헷갈리지 않는 청록색)
    static readonly Color MagicColor = new Color(0.4f, 1f, 0.78f);
    static Color Magic(float alpha) => new Color(MagicColor.r, MagicColor.g, MagicColor.b, alpha);

    float _mana;
    float _lastSpendTime = -99f;
    UIManaBar _manaBar;

    // 필살기 상태
    bool _laserCharging, _laserActive, _laserCancel;
    Vector2 _laserDir = Vector2.right;
    GameObject _laserRoot;
    LineRenderer _laserGlow, _laserCore;
    SpriteRenderer _laserMuzzle;
    PooledVFX _chargeFx;

    // 아직 발사되지 않고 플레이어 주위에 떠 있는 마력탄 (노드 이동으로 끊기면 지운다)
    readonly List<GameObject> _pendingOrbs = new();
    readonly List<GameObject> _flying = new(); // 쏘아서 날아가는 중인 마력탄 (재시작 때 지운다. 지워지면 비행 코루틴도 스스로 끝난다)

    void TrackFlying(GameObject go)
    {
        _flying.RemoveAll(g => g == null);
        _flying.Add(go);
    }

    void ClearFlying()
    {
        foreach (var go in _flying) if (go != null) Destroy(go);
        _flying.Clear();
    }

    // 고른 기본기 강화 (스킬마다 하나만 고를 수 있다)
    bool _hasManaDrain, _hasEnergyBolt, _hasCombo, _hasSeeker;
    // 고른 회피기 강화
    bool _hasHaste, _hasTpMastery, _hasWisp, _hasMood;
    float _hasteUntil;
    int _comboStacks;
    float _lastBasicTime = -99f;
    Coroutine _boltChargeRoutine;
    SpriteRenderer _boltChargeOrb;   // 에너지 볼트 차징 중 손끝에 모이는 구슬

    Material _effectMaterial;

    /// <summary>지금 마나</summary>
    public float Mana => _mana;
    public float MaxMana => _maxMana;

    protected override void Awake()
    {
        base.Awake();
        _mana = _maxMana;
    }

    public override void OnInit()
    {
        // 총잡이 탄환 줄처럼 플레이어 옆 스킬칸 바깥쪽에 세로 마나 게이지
        if (_manaBar == null)
        {
            var skillColumn = GetComponentInChildren<UIPlayerSkill>(true);
            if (skillColumn != null) _manaBar = UIManaBar.Create(skillColumn.transform, transform, _laserMinMana / _maxMana);
        }
        UpdateManaBar();
    }

    void Update()
    {
        // 마나 회복: 마지막으로 스킬을 쓰고 _regenDelay초가 지나야 (레이저·차징 중에는 회복하지 않음)
        bool busy = _laserCharging || _laserActive;
        if (!busy && !Player.IsDead && _mana < _maxMana && Time.time - _lastSpendTime >= _regenDelay)
            _mana = Mathf.Min(_maxMana, _mana + _manaRegen * Time.deltaTime);

        UpdateManaBar();
        Player.RefreshSkillUI(SKILL.SPECIAL); // 필살기는 쿨타임이 없어서 마나에 따라 스킬칸 그림자를 직접 갱신

        // 연속 적중: 한동안 기본기를 안 쓰면 중첩이 사라진다
        if (_comboStacks > 0 && Time.time - _lastBasicTime > _comboResetTime)
            _comboStacks = 0;

        if (_manaBar != null) _manaBar.SetBoost(HasteActive); // 비전 가속 중에는 게이지가 금색
        UpdateWisps();
        UpdateElementIcon();
        UpdateOrbits();
        UpdateAwaken();
    }

    void UpdateManaBar()
    {
        if (_manaBar != null) _manaBar.Set(_mana / _maxMana);
    }

    // 마나가 충분한지 (모자라면 게이지가 잠깐 빨갛게)
    bool HasMana(float amount)
    {
        if (_mana >= amount) return true;
        if (_manaBar != null) _manaBar.Flash();
        return false;
    }

    bool TrySpend(float amount)
    {
        if (!HasMana(amount)) return false;
        _mana -= amount;
        MarkSpend();
        return true;
    }

    void MarkSpend() => _lastSpendTime = Time.time; // 이 순간부터 _regenDelay초 동안 회복 멈춤

    void RefillMana()
    {
        _mana = _maxMana;
        _lastSpendTime = -99f;
        UpdateManaBar();
    }

    // ── 공통 ─────────────────────────────────────────────────
    public override bool KeepAimingWhileAttacking => true; // 레이저 중에도 조준점이 커서를 따라간다

    bool LaserBusy => _laserCharging || _laserActive;
    int SortingLayer => Player.CharSprite != null ? Player.CharSprite.sortingLayerID : 0;

    // 필살기 피해 배율 ("필살기 데미지 증가" 아티팩트)
    float SpecialMul => 1f + Player.SpecialDamageBonus;

    // 빛나는 이펙트용 그리기 설정 (총알 궤적과 같은 것, 조명 영향 없음)
    Material EffectMaterial
    {
        get
        {
            if (_effectMaterial == null)
            {
                var tracer = Resources.Load<GameObject>("VFX/BulletTracerVFX");
                var sr = tracer != null ? tracer.GetComponentInChildren<SpriteRenderer>(true) : null;
                _effectMaterial = sr != null ? sr.sharedMaterial : (Player.CharSprite != null ? Player.CharSprite.sharedMaterial : null);
            }
            return _effectMaterial;
        }
    }

    SpriteRenderer MakeSprite(string name, Sprite sprite, Vector2 pos, int order, Color color, float worldSize)
    {
        if (sprite == null) return null;
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (EffectMaterial != null) sr.sharedMaterial = EffectMaterial;
        sr.sortingLayerID = SortingLayer;
        sr.sortingOrder = order;
        sr.color = color;
        sr.transform.position = pos;
        float size = Mathf.Max(0.01f, sprite.bounds.size.x);
        sr.transform.localScale = Vector3.one * (worldSize / size);
        return sr;
    }

    // 고리가 퍼지며 사라지는 폭발 연출
    IEnumerator RingBurst(Vector2 pos, float radius, float time) => RingBurst(pos, radius, time, MagicColor);

    static Color Tint(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

    IEnumerator RingBurst(Vector2 pos, float radius, float time, Color c)
    {
        var ring = MakeSprite("MagicRing", _ringSprite, pos, 9, Tint(c, 0.95f), radius * 0.6f);
        var flash = MakeSprite("MagicFlash", _orbSprite, pos, 8, Tint(c, 0.9f), radius * 2.2f);
        if (ring == null && flash == null) yield break;

        Vector3 ringFrom = ring != null ? ring.transform.localScale : Vector3.zero;
        Vector3 ringTo = ringFrom * (radius * 2.1f / (radius * 0.6f));
        Vector3 flashScale = flash != null ? flash.transform.localScale : Vector3.zero;
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            float ease = 1f - (1f - k) * (1f - k);
            if (ring != null)
            {
                ring.transform.localScale = Vector3.Lerp(ringFrom, ringTo, ease);
                ring.color = Tint(c, 0.95f * (1f - k));
            }
            if (flash != null)
            {
                flash.transform.localScale = flashScale * Mathf.Lerp(0.6f, 1.1f, ease);
                flash.color = Tint(c, 0.9f * (1f - k) * (1f - k));
            }
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
        if (flash != null) Destroy(flash.gameObject);
    }

    // center 반경 안의 적(과 상자)에게 한 번씩 피해. 맞힌 적 수를 돌려준다 (hitList가 있으면 맞힌 적을 담는다)
    int HitCircle(Vector2 center, float radius, float rate, AttackType type, List<EnemyBase> hitList = null)
    {
        int count = 0;
        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var col in HitQuery.TargetsInCircle(center, radius))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                DamageEnemy(enemy, rate, type, 0.06f);
                hitList?.Add(enemy);
                count++;
                continue;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy && hitChests.Add(chest))
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * rate)));
        }
        return count;
    }

    void DamageEnemy(EnemyBase enemy, float rate, AttackType type, float flashTime)
    {
        int damage = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(type, out bool isCrit) * rate));
        enemy.DamageTaken(damage, type);
        IngameManager.Instance.Flash(enemy.CharSprite, flashTime);
        DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);
        Player.NotifyAttackHit(enemy, type);
        TryLaunchWisp(enemy, damage); // 회피기 강화(위습 소환): 피해를 줄 때마다 위습 하나가 날아가 추가 피해
    }

    // ── 기본기: 마력 폭발 ────────────────────────────────────
    // 손끝에서 마력 구슬을 쏘고, 구슬이 목표에 닿는 순간 폭발한다 (비행 시간 = _basicDelay, 거리와 상관없이 일정)
    // 강화: 마나 흡수 / 에너지 볼트(투사체로 교체) / 연속 적중 / 추적 마법(모든 적에게)
    public override bool CanUseBasic => !LaserBusy;

    // 연속 적중: 중첩만큼 공격속도가 빨라진다 (쿨타임이 짧아짐)
    public override float BasicCooldownScale => _hasCombo ? 1f / (1f + _comboSpeedPerStack * _comboStacks) : 1f;

    public override bool ApplyUpgrade(SkillUpgradeType type)
    {
        switch (type)
        {
            case SkillUpgradeType.MageManaDrain: _hasManaDrain = true; return true;
            case SkillUpgradeType.MageEnergyBolt: _hasEnergyBolt = true; return true;
            case SkillUpgradeType.MageCombo: _hasCombo = true; return true;
            case SkillUpgradeType.MageSeeker: _hasSeeker = true; return true;

            case SkillUpgradeType.MageArcaneHaste: _hasHaste = true; return true;
            case SkillUpgradeType.MageTeleportMastery:
                _hasTpMastery = true;
                Player.ModifySubCooldown(-_masteryCooldownCut);
                return true;
            case SkillUpgradeType.MageWisp:
                _hasWisp = true;
                Player.ModifySubCooldown(_wispCooldownAdd);
                return true;
            case SkillUpgradeType.MageMoodSwing: _hasMood = true; return true;

            case SkillUpgradeType.MageOrbExplode: _hasOrbExplode = true; return true;
            case SkillUpgradeType.MageOrbSplit: _hasOrbSplit = true; return true;
            case SkillUpgradeType.MageOrbOrbit:
                _hasOrbOrbit = true;
                _superCooldownBeforeOrbit = Player.SuperCooldownDuration;
                Player.SetSuperCooldownDuration(_orbitCooldown);
                return true;
            case SkillUpgradeType.MageOrbDecay: _hasOrbDecay = true; return true;

            case SkillUpgradeType.MageArchmage: _hasAwaken = true; return true;
            case SkillUpgradeType.MageChargeCannon: _hasCannon = true; return true;
            case SkillUpgradeType.MageJudgement: _hasJudge = true; return true;
            case SkillUpgradeType.MageStarRain: _hasStarRain = true; return true;
        }
        return false;
    }

    float _superCooldownBeforeOrbit; // 궤도 마력탄을 해제할 때 되돌릴 특수기 쿨타임

    public override bool RemoveUpgrade(SkillUpgradeType type)
    {
        switch (type)
        {
            case SkillUpgradeType.MageManaDrain: _hasManaDrain = false; return true;
            case SkillUpgradeType.MageEnergyBolt: _hasEnergyBolt = false; return true;
            case SkillUpgradeType.MageCombo: _hasCombo = false; _comboStacks = 0; return true;
            case SkillUpgradeType.MageSeeker: _hasSeeker = false; return true;

            case SkillUpgradeType.MageArcaneHaste: _hasHaste = false; return true;
            case SkillUpgradeType.MageTeleportMastery:
                _hasTpMastery = false;
                Player.ModifySubCooldown(_masteryCooldownCut);
                return true;
            case SkillUpgradeType.MageWisp:
                _hasWisp = false;
                Player.ModifySubCooldown(-_wispCooldownAdd);
                return true;
            case SkillUpgradeType.MageMoodSwing: _hasMood = false; return true;

            case SkillUpgradeType.MageOrbExplode: _hasOrbExplode = false; return true;
            case SkillUpgradeType.MageOrbSplit: _hasOrbSplit = false; return true;
            case SkillUpgradeType.MageOrbOrbit:
                _hasOrbOrbit = false;
                Player.SetSuperCooldownDuration(_superCooldownBeforeOrbit);
                return true;
            case SkillUpgradeType.MageOrbDecay: _hasOrbDecay = false; return true;

            case SkillUpgradeType.MageArchmage: _hasAwaken = false; return true;
            case SkillUpgradeType.MageChargeCannon: _hasCannon = false; return true;
            case SkillUpgradeType.MageJudgement: _hasJudge = false; return true;
            case SkillUpgradeType.MageStarRain: _hasStarRain = false; return true;
        }
        return false;
    }

    public override void StartBasic(Action onDone)
    {
        _lastBasicTime = Time.time;

        // 에너지 볼트: 누르고 있는 동안 차징, 놓으면 발사 (끝날 때 onDone)
        if (_hasEnergyBolt)
        {
            _boltChargeRoutine = StartCoroutine(BoltChargeRoutine(onDone));
            return;
        }

        Vector2 from = CastMuzzle();
        var element = ConsumeElement(); // 기분 전환: 이번 기본기에 붙는 속성 (추적 마법이면 모든 구슬에)
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicCast", 0.06f, 1.15f);

        // 추적 마법: 커서와 상관없이 쏘는 순간 화면의 모든 적 위치로 한 발씩 (적이 없으면 커서 위치로)
        bool cast = false;
        if (_hasSeeker)
        {
            foreach (var enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;
                StartCoroutine(BasicCastRoutine(from, null, enemy.transform.position, _seekerDamageRate, element)); // 쏘는 순간의 위치로만 (피하면 빗나간다)
                cast = true;
            }
        }
        if (!cast)
        {
            Vector2 target = Player.ClampToMap(Utils.GetMousePos()); // 거리 제한 없음 (맵 안으로만)
            float rate = _hasSeeker ? _seekerDamageRate : _basicDamageRate;
            StartCoroutine(BasicCastRoutine(from, null, target, rate, element));

            // 대마도사 각성: 커서 양옆으로 두 발 더 (조준점을 중심으로 같은 거리, 양옆 각도)
            if (AwakenActive)
                foreach (float side in new[] { -_awakenSpread, _awakenSpread })
                {
                    Vector2 rotated = AimFrom + (Vector2)(Quaternion.Euler(0f, 0f, side) * (target - AimFrom));
                    StartCoroutine(BasicCastRoutine(from, null, Player.ClampToMap(rotated), rate, element));
                }
        }

        onDone?.Invoke(); // 쓰는 순간 끝 (구슬·폭발은 따로 진행, 바로 다른 행동 가능)
    }

    Vector2 AimFrom => Player.Attack != null ? (Vector2)Player.Attack.transform.position : (Vector2)transform.position;

    // 손끝(조준점 앞) 위치에서 작게 반짝이고 그 위치를 돌려준다
    Vector2 CastMuzzle()
    {
        Vector2 aim = Utils.GetMousePos() - AimFrom;
        Vector2 dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
        Vector2 from = AimFrom + dir * _castMuzzleOffset;
        StartCoroutine(RingBurst(from, 0.3f, 0.12f));
        return from;
    }

    // 손끝 → 목표로 마력 구슬이 날아가고, 닿는 순간 폭발
    // follow가 있으면 표시 원과 구슬이 그 적을 따라간다 (지금은 쓰지 않음: 추적 마법도 쏘는 순간의 위치로만 날아간다)
    IEnumerator BasicCastRoutine(Vector2 from, EnemyBase follow, Vector2 target, float rate, Element element = Element.None)
    {
        float radius = _basicRadius * Player.RangeFor(SKILL.MAIN); // 공격범위 증가(아티팩트)는 폭발 크기로

        // 터질 자리 표시: 고리 + 가운데서부터 차오르는 원
        var ring = MakeSprite("BlastRing", _ringSprite, target, 3, Magic(0.85f), radius * 2f);
        var fill = MakeSprite("BlastFill", _circleSprite, target, 2, Magic(0.25f), radius * 2f);
        Vector3 fillFull = fill != null ? fill.transform.localScale : Vector3.zero;

        // 날아가는 구슬 (꼬리)
        var bolt = MakeSprite("MagicBolt", _orbSprite, from, 9, element == Element.None ? Magic(1f) : ElementColor(element), 0.4f);
        if (bolt != null) AddTrail(bolt.gameObject, 0.12f, 0.18f);

        float t = 0f;
        while (t < _basicDelay)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / _basicDelay);
            if (follow != null && !follow.IsDead && follow.gameObject.activeInHierarchy)
                target = follow.transform.position;

            if (ring != null) { ring.transform.position = target; ring.transform.Rotate(0f, 0f, -180f * Time.deltaTime); }
            if (fill != null) { fill.transform.position = target; fill.transform.localScale = fillFull * k; }
            if (bolt != null)
            {
                // 처음엔 빠르게 튀어 나가고 도착할 때 살짝 느려지는 곡선 + 위로 약간 휘는 궤적
                float e = 1f - (1f - k) * (1f - k);
                Vector2 p = Vector2.Lerp(from, target, e) + Vector2.up * (Mathf.Sin(k * Mathf.PI) * 0.35f);
                bolt.transform.position = p;
            }
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
        if (fill != null) Destroy(fill.gameObject);
        if (bolt != null)
        {
            bolt.enabled = false;
            Destroy(bolt.gameObject, 0.2f); // 꼬리가 사라질 시간
        }

        // 펑
        StartCoroutine(RingBurst(target, radius, 0.25f));
        VFXManager.Instance.Play("Hit", target); // 짧은 타격 이펙트
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicBurst", 0.08f, 1.15f);
        var hitList = element != Element.None ? new List<EnemyBase>() : null;
        int hits = HitCircle(target, radius, rate, AttackType.Basic, hitList);
        ApplyElement(element, hitList);
        OnBasicResolved(hits, target);
    }

    // 기본기 하나가 터진 결과 (마나 흡수·연속 적중)
    void OnBasicResolved(int hits, Vector2 pos)
    {
        if (_hasManaDrain && hits > 0)
        {
            _mana = Mathf.Min(_maxMana, _mana + _drainPerHit * hits);
            UpdateManaBar();
        }

        // 연속 적중: 맞히면 중첩 +1 (최대까지), 빗나가면 초기화 (글씨는 띄우지 않는다)
        if (_hasCombo)
        {
            if (hits > 0) _comboStacks = Mathf.Min(_comboStacks + 1, _comboMaxStacks);
            else _comboStacks = 0;
        }
    }

    TrailRenderer AddTrail(GameObject go, float time, float width)
    {
        var trail = go.AddComponent<TrailRenderer>();
        if (EffectMaterial != null) trail.sharedMaterial = EffectMaterial;
        trail.sortingLayerID = SortingLayer;
        trail.sortingOrder = 7;
        trail.time = time;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = AnimationCurve.Linear(0f, width, 1f, 0f);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(MagicColor, 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        return trail;
    }

    // ── 기본기 강화: 에너지 볼트 ─────────────────────────────
    // 살짝 누르면 바로 발사, 꾹 누르면 크기·피해가 커진다. 차징 중에는 느려지고 회피기로 취소, 쿨타임은 쏜 순간부터.
    IEnumerator BoltChargeRoutine(Action onDone)
    {
        float held = 0f;
        bool charging = false, full = false;

        while (Player.IsAttackKeyHeld && !Player.IsGameOver)
        {
            if (Player.IsDashKeyHeld) // 회피기로 취소 (텔레포트가 바로 나가도록 공격 상태를 푼다)
            {
                EndBoltCharge();
                onDone?.Invoke();
                yield break;
            }

            held += Time.deltaTime;
            if (!charging && held >= _boltTapTime)
            {
                charging = true;
                Player.SetMoveSpeedRate(_boltChargeMoveRate);
                _boltChargeOrb = MakeSprite("BoltCharge", _orbSprite, CastPoint(), 9, Magic(1f), _boltSize * 0.8f);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.9f, 0.7f);
            }
            if (charging)
            {
                float k = Mathf.Clamp01((held - _boltTapTime) / _boltChargeTime);
                if (_boltChargeOrb != null)
                {
                    _boltChargeOrb.transform.position = CastPoint();
                    float size = _boltSize * 0.8f * Mathf.Lerp(1f, _boltMaxScale, k) * (1f + Mathf.Sin(held * 25f) * 0.06f);
                    _boltChargeOrb.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, _orbSprite.bounds.size.x));
                }
                if (!full && k >= 1f)
                {
                    full = true;
                    SoundManager.Instance.PlaySFX("SFX/Gen_GaugeReady");
                    StartCoroutine(RingBurst(CastPoint(), 0.6f, 0.2f));
                }
            }
            yield return null;
        }

        float charge = charging ? Mathf.Clamp01((held - _boltTapTime) / _boltChargeTime) : 0f;
        EndBoltCharge();

        if (!Player.IsGameOver)
        {
            float mul = Mathf.Lerp(1f, _boltMaxScale, charge);
            Vector2 aim = Utils.GetMousePos() - AimFrom;
            Vector2 dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
            Vector2 from = CastMuzzle();
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_OrbFire", Mathf.Lerp(1.1f, 0.8f, charge));
            var boltElement = ConsumeElement();
            StartCoroutine(BoltFlight(from, dir, mul, boltElement));
            if (AwakenActive) // 대마도사 각성: 양옆으로 두 발 더
                foreach (float side in new[] { -_awakenSpread, _awakenSpread })
                    StartCoroutine(BoltFlight(from, Quaternion.Euler(0f, 0f, side) * dir, mul, boltElement));
            Player.RestartMainCooldown(); // 쿨타임은 쏜 순간부터
        }
        onDone?.Invoke();
    }

    Vector2 CastPoint()
    {
        Vector2 aim = Utils.GetMousePos() - AimFrom;
        Vector2 dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
        return AimFrom + dir * _castMuzzleOffset;
    }

    void EndBoltCharge()
    {
        _boltChargeRoutine = null;
        if (_boltChargeOrb != null) Destroy(_boltChargeOrb.gameObject);
        _boltChargeOrb = null;
        Player.SetMoveSpeedRate(1f);
    }

    // 직선으로 날아가 처음 닿은 적(이나 상자)에서 작게 폭발
    IEnumerator BoltFlight(Vector2 pos, Vector2 dir, float mul, Element element = Element.None)
    {
        var bolt = MakeSprite("EnergyBolt", _orbSprite, pos, 9, element == Element.None ? Magic(1f) : ElementColor(element), _boltSize * mul);
        if (bolt == null) yield break;
        TrackFlying(bolt.gameObject);
        AddTrail(bolt.gameObject, 0.2f, _boltSize * 0.6f * mul);

        float hitRadius = _boltHitRadius * mul;
        float traveled = 0f;
        bool hit = false;
        while (traveled < _boltRange && !hit)
        {
            if (bolt == null) yield break;
            float move = _boltSpeed * Time.deltaTime;
            int steps = Mathf.Max(1, Mathf.CeilToInt(move / Mathf.Max(0.05f, hitRadius))); // 빠르게 지나가며 얇은 적을 건너뛰지 않게
            for (int i = 0; i < steps && !hit; i++)
            {
                pos += dir * (move / steps);
                hit = TouchesTarget(pos, hitRadius);
            }
            traveled += move;
            bolt.transform.position = pos;
            yield return null;
        }

        bolt.enabled = false;
        Destroy(bolt.gameObject, 0.25f);
        if (!hit) yield break; // 아무것도 못 맞히고 사거리 끝

        float radius = _boltBlastRadius * mul * Player.RangeFor(SKILL.MAIN);
        StartCoroutine(RingBurst(pos, radius, 0.25f));
        VFXManager.Instance.Play("Hit", pos);
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicBurst", 0.06f, Mathf.Lerp(1.15f, 0.85f, (mul - 1f) / Mathf.Max(0.01f, _boltMaxScale - 1f)));
        if (mul >= _boltMaxScale) IngameManager.Instance.ShakeCamera(0.08f, 0.07f);
        var hitList = element != Element.None ? new List<EnemyBase>() : null;
        HitCircle(pos, radius, _boltDamageRate * mul, AttackType.Basic, hitList);
        ApplyElement(element, hitList);
    }

    // pos 반경 안에 살아 있는 적의 몸이나 상자가 있는지
    static bool TouchesTarget(Vector2 pos, float radius)
    {
        foreach (var col in HitQuery.TargetsInCircle(pos, radius))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy != null && !enemy.IsDead) return true;
                continue;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy) return true;
        }
        return false;
    }

    // ── 회피기: 텔레포트 ─────────────────────────────────────
    // 강화: 비전 가속 / 텔레포트 마스터리 / 위습 소환(텔레포트 대신) / 기분 전환
    float TeleportCost => _hasTpMastery ? 0f : WispTeleportCost;
    float WispTeleportCost => _teleportMana * Player.GemCostRate(SKILL.SUB); // 사파이어(회피기)면 줄어든다
    public override bool CanUseDash => _hasWisp ? HasMana(WispTeleportCost) : (TeleportCost <= 0f || HasMana(TeleportCost));
    public override bool OverridesDash => true;

    public override IEnumerator DashOverrideRoutine()
    {
        if (_hasWisp)
        {
            yield return WispCastRoutine();
            yield break;
        }

        if (TeleportCost > 0f && !TrySpend(TeleportCost)) yield break;
        CancelLaser(); // 레이저·차징 중이면 끊는다

        Player.RaiseDashStarted();
        Vector2 start = transform.position;
        Vector2 toMouse = Utils.GetMousePos() - start;
        float range = Player.DashDistance * (_hasTpMastery ? _masteryRangeRate : 1f);
        float dist = Mathf.Min(range, toMouse.magnitude);
        Vector2 dir = toMouse.sqrMagnitude > 0.0001f ? toMouse.normalized : Vector2.right;
        Vector2 target = Player.ClampToMap(start + dir * dist);

        SoundManager.Instance.PlaySFXVaried("SFX/Gen_Blink", 0.05f);
        VFXManager.Instance.Play("BlinkStartVFX", start);  // 펑 하고 사라지고
        StartCoroutine(RingBurst(start, 0.6f, 0.25f));
        Player.TeleportTo(target);
        StartCoroutine(RingBurst(target, 0.8f, 0.25f));    // 청록 고리가 퍼지며 나타난다

        // 이동 중 무적은 없고, 도착한 뒤 잠깐 무적 (아티팩트의 "대쉬 후 무적"도 더한다)
        Player.StartInvincible(_teleportInvincible + Player.ExtraDashInvincibleTime);
        Player.RaiseDashEnded();

        // 비전 가속: 잠시 마나 소모 감소 (게이지가 금색)
        if (_hasHaste)
        {
            _hasteUntil = Time.time + _hasteDuration;
            StartCoroutine(RingBurst(target, 1.1f, 0.3f, HasteColor));
        }

        // 기분 전환: 다음 첫 기본기에 무작위 속성
        if (_hasMood) GiveRandomElement();

        Player.SetFlash(1f);
        yield return new WaitForSeconds(0.06f);
        Player.SetFlash(0f);
    }

    // ── 회피기 강화: 비전 가속 ───────────────────────────────
    static readonly Color HasteColor = new Color(1f, 0.85f, 0.4f);
    bool HasteActive => _hasHaste && Time.time < _hasteUntil;
    /// <summary>스킬 마나 소모 배율 (비전 가속 중). 텔레포트 자신과 레이저 사용 조건에는 적용하지 않는다</summary>
    float ManaCostMul => HasteActive ? _hasteManaRate : 1f;

    // ── 회피기 강화: 위습 소환 ───────────────────────────────
    // 텔레포트 대신 제자리 무적(느려짐) + 주위를 도는 위습 (다시 쓰면 다시 채움).
    // 피해를 줄 때마다 위습 하나가 그 적에게 날아가 추가 피해 (위습 피해로는 위습이 나가지 않는다 → 연쇄 방지).
    static readonly object WispSlowKey = new object();
    readonly List<SpriteRenderer> _wisps = new();
    float _wispAngle;

    IEnumerator WispCastRoutine()
    {
        if (!TrySpend(WispTeleportCost)) yield break;

        Player.RaiseDashStarted();
        Player.StartInvincible(_wispInvincible + Player.ExtraDashInvincibleTime);
        Player.SetSpeedModifier(WispSlowKey, _wispMoveRate);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 0.7f);
        StartCoroutine(RingBurst(transform.position, 1.2f, 0.35f));
        SummonWisps();

        // 무적 동안 은은하게 깜빡임
        float t = 0f, blink = 0f;
        bool white = false;
        while (t < _wispInvincible)
        {
            t += Time.deltaTime;
            blink += Time.deltaTime;
            if (blink >= 0.1f) { blink = 0f; white = !white; Player.SetFlash(white ? 0.45f : 0f); }
            yield return null;
        }
        Player.SetFlash(0f);
        Player.ClearSpeedModifier(WispSlowKey);
        Player.RaiseDashEnded();
    }

    void SummonWisps()
    {
        _wisps.RemoveAll(w => w == null);
        while (_wisps.Count < _wispCount)
        {
            var w = MakeSprite("Wisp", _orbSprite, transform.position, 10, new Color(0.75f, 1f, 0.9f, 1f), 0.32f);
            if (w == null) break;
            AddTrail(w.gameObject, 0.15f, 0.12f);
            _wisps.Add(w);
        }
        UpdateWisps();
        foreach (var w in _wisps) StartCoroutine(RingBurst(w.transform.position, 0.3f, 0.15f));
    }

    // 플레이어 주위를 빙글빙글 (Update에서 매 프레임)
    void UpdateWisps()
    {
        if (_wisps.Count == 0) return;
        _wispAngle += _wispOrbitSpeed * Time.deltaTime;
        Vector2 center = (Vector2)transform.position + Vector2.up * 0.2f;
        for (int i = 0; i < _wisps.Count; i++)
        {
            if (_wisps[i] == null) continue;
            float a = (_wispAngle + 360f / _wispCount * i) * Mathf.Deg2Rad;
            _wisps[i].transform.position = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * _wispOrbitRadius;
        }
    }

    void TryLaunchWisp(EnemyBase enemy, int damageDealt)
    {
        if (!_hasWisp || enemy == null) return;
        _wisps.RemoveAll(w => w == null);
        if (_wisps.Count == 0) return;

        var wisp = _wisps[0];
        _wisps.RemoveAt(0);
        int extra = Mathf.Max(1, Mathf.RoundToInt(damageDealt * _wispDamageRate));
        StartCoroutine(WispFlight(wisp, enemy, extra));
    }

    IEnumerator WispFlight(SpriteRenderer wisp, EnemyBase target, int damage)
    {
        TrackFlying(wisp.gameObject);
        Vector2 pos = wisp.transform.position;
        const float maxLife = 1.5f;
        float t = 0f;
        while (t < maxLife)
        {
            if (wisp == null) yield break;
            if (target == null || target.IsDead || !target.gameObject.activeInHierarchy)
                target = HomingMissile.FindNearestEnemy(pos); // 노리던 적이 쓰러지면 가까운 적에게
            if (target == null) break;

            t += Time.deltaTime;
            Vector2 to = (Vector2)target.transform.position - pos;
            float step = _wispSpeed * Time.deltaTime;
            if (to.magnitude <= step + 0.2f)
            {
                // 명중: 추가 피해 (아티팩트 적중 알림·위습 발사는 하지 않는다 → 연쇄 방지)
                target.DamageTaken(damage, AttackType.Dash); // 위습은 회피기 강화
                IngameManager.Instance.Flash(target.CharSprite, 0.04f);
                DamageTextManager.Instance.ShowColored(damage, new Color(0.7f, 1f, 0.9f), 0.8f, target.transform.position);
                StartCoroutine(RingBurst(target.transform.position, 0.35f, 0.15f));
                break;
            }
            pos += to.normalized * step;
            wisp.transform.position = pos;
            yield return null;
        }
        if (wisp != null)
        {
            wisp.enabled = false;
            Destroy(wisp.gameObject, 0.2f);
        }
    }

    void ClearWisps()
    {
        foreach (var w in _wisps) if (w != null) Destroy(w.gameObject);
        _wisps.Clear();
    }

    // ── 회피기 강화: 기분 전환 ───────────────────────────────
    // 텔레포트하면 다음 첫 기본기에 무작위 속성 (머리 위에 속성 아이콘, 구슬도 그 색으로)
    //   불: 화상 / 물: 받는 피해 증가 / 전기: 주변 적에게 추가 피해 (번개)
    enum Element { None, Fire, Water, Shock }
    Element _pendingElement;
    SpriteRenderer _elementIcon;

    static Color ElementColor(Element e) => e switch
    {
        Element.Fire => new Color(1f, 0.55f, 0.25f),
        Element.Water => new Color(0.45f, 0.75f, 1f),
        Element.Shock => new Color(1f, 0.95f, 0.45f),
        _ => MagicColor,
    };

    void GiveRandomElement()
    {
        _pendingElement = (Element)UnityEngine.Random.Range(1, 4);
        string path = _pendingElement switch
        {
            Element.Fire => "UI/Debuff_Burn",
            Element.Water => "UI/Debuff_Wet",
            _ => "UI/Element_Shock",
        };
        if (_elementIcon == null)
        {
            _elementIcon = new GameObject("ElementIcon").AddComponent<SpriteRenderer>();
            _elementIcon.sortingLayerID = SortingLayer;
            _elementIcon.sortingOrder = 30;
        }
        _elementIcon.sprite = Resources.Load<Sprite>(path);
        if (_elementIcon.sprite != null)
            _elementIcon.transform.localScale = Vector3.one * (0.42f / Mathf.Max(0.01f, _elementIcon.sprite.bounds.size.x));
        _elementIcon.gameObject.SetActive(true);
        StartCoroutine(RingBurst(transform.position, 0.7f, 0.25f, ElementColor(_pendingElement)));
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 1.2f, 0.6f);
    }

    /// <summary>기본기를 쓸 때: 걸려 있던 속성을 꺼내고 비운다 (없으면 None)</summary>
    Element ConsumeElement()
    {
        var e = _pendingElement;
        _pendingElement = Element.None;
        if (_elementIcon != null) _elementIcon.gameObject.SetActive(false);
        return e;
    }

    void UpdateElementIcon()
    {
        if (_elementIcon == null || !_elementIcon.gameObject.activeSelf) return;
        var body = Player.CharSprite;
        float top = body != null ? body.bounds.max.y : transform.position.y + 1f;
        _elementIcon.transform.position = new Vector3(transform.position.x, top + 0.25f + Mathf.Sin(Time.time * 5f) * 0.05f, 0f);
    }

    // 기본기에 맞은 적들에게 속성 효과
    void ApplyElement(Element element, List<EnemyBase> hits)
    {
        if (element == Element.None || hits == null || hits.Count == 0) return;
        switch (element)
        {
            case Element.Fire:
                int tick = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(AttackType.Basic) * _burnPerSecond * 0.25f)); // 화상 한 틱 피해 (EnemyDebuffs의 틱 간격)
                foreach (var e in hits)
                {
                    if (e == null || e.IsDead) continue;
                    e.Debuffs.ApplyBurn(_elementDuration, tick);
                    VFXManager.Instance.Play("BurnVFX", e.transform.position);
                }
                break;

            case Element.Water:
                foreach (var e in hits)
                {
                    if (e == null || e.IsDead) continue;
                    e.Debuffs.ApplyWet(_elementDuration, _wetBonus);
                    StartCoroutine(RingBurst(e.transform.position, 0.7f, 0.25f, ElementColor(Element.Water)));
                }
                break;

            case Element.Shock:
            {
                // 체인 라이트닝: 맞은 적 + 그 주변(반경 _shockRadius)의 적을 가까운 순서로 이어 가며 번개가 옮겨 간다
                float shockRadius = _shockRadius * Player.RangeFor(SKILL.MAIN);
                var targets = new List<EnemyBase>();
                foreach (var e in hits)
                {
                    if (e == null || e.IsDead) continue;
                    if (!targets.Contains(e)) targets.Add(e);
                    foreach (var col in HitQuery.TargetsInCircle(e.transform.position, shockRadius))
                        if (col.TryGetComponent(out EnemyHitbox _))
                        {
                            var near = col.GetComponentInParent<EnemyBase>();
                            if (near != null && !near.IsDead && !targets.Contains(near)) targets.Add(near);
                        }
                }
                if (targets.Count > 0) StartCoroutine(ChainLightningRoutine(targets));
                break;
            }
        }
    }

    // 첫 적에서 시작해 아직 안 맞은 적 중 가장 가까운 적으로 번개가 차례로 옮겨 가며, 닿는 순간 피해
    IEnumerator ChainLightningRoutine(List<EnemyBase> targets)
    {
        const float startDelay = 0.1f; // 기본기가 맞고 나서 번개가 시작되기까지
        const float hopDelay = 0.06f;  // 한 칸 옮겨 가는 시간
        const float arcLife = 0.35f;   // 이어진 번개가 남아 있는 시간 (사슬 전체가 함께 보이게)
        Color color = ElementColor(Element.Shock);

        yield return new WaitForSeconds(startDelay);

        var remaining = new List<EnemyBase>(targets);
        remaining.RemoveAll(e => e == null || e.IsDead || !e.gameObject.activeInHierarchy);
        if (remaining.Count == 0) yield break;
        EnemyBase current = remaining[0];
        remaining.RemoveAt(0);
        ShockHit(current);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserTick", 1.6f, 0.6f); // 지직

        while (remaining.Count > 0)
        {
            yield return new WaitForSeconds(hopDelay);

            // 지금 위치에서 가장 가까운 다음 적 (사이에 죽었으면 건너뜀)
            remaining.RemoveAll(e => e == null || e.IsDead || !e.gameObject.activeInHierarchy);
            if (remaining.Count == 0) break;
            Vector2 from = current != null ? (Vector2)current.transform.position : (Vector2)remaining[0].transform.position;
            EnemyBase next = remaining[0];
            float best = float.MaxValue;
            foreach (var e in remaining)
            {
                float d = ((Vector2)e.transform.position - from).sqrMagnitude;
                if (d < best) { best = d; next = e; }
            }
            remaining.Remove(next);

            StartCoroutine(LightningArc(from, next.transform.position, color, arcLife));
            ShockHit(next);
            SoundManager.Instance.PlaySFXVaried("SFX/Gen_TipPing", 0.08f, 1.5f);
            current = next;
        }
    }

    void ShockHit(EnemyBase e)
    {
        if (e == null || e.IsDead) return;
        DamageEnemy(e, _shockRate, AttackType.Basic, 0.05f);
        VFXManager.Instance.Play("HitSpark", e.transform.position);
        StartCoroutine(ShockSparks(e.transform.position));
    }

    // 맞은 자리에서 노란 전기 불티가 사방으로 튀었다가 사라진다
    IEnumerator ShockSparks(Vector2 center, Color? tint = null)
    {
        const int count = 7;
        const float life = 0.3f;
        Color color = tint ?? ElementColor(Element.Shock);
        var sparks = new SpriteRenderer[count];
        var vel = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            sparks[i] = MakeSprite("ShockSpark", _orbSprite, center, 13, color, UnityEngine.Random.Range(0.08f, 0.14f));
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            vel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(3f, 6f);
        }

        float t = 0f;
        while (t < life)
        {
            float dt = Time.deltaTime;
            t += dt;
            float fade = 1f - Mathf.Clamp01(t / life);
            for (int i = 0; i < count; i++)
            {
                if (sparks[i] == null) continue;
                vel[i] *= 1f - 6f * dt;              // 빠르게 감속
                vel[i] += Vector2.down * 4f * dt;    // 살짝 떨어짐
                sparks[i].transform.position += (Vector3)(vel[i] * dt);
                sparks[i].color = new Color(color.r, color.g, color.b, fade);
            }
            yield return null;
        }
        foreach (var s in sparks) if (s != null) Destroy(s.gameObject);
    }

    // 지그재그 번개 줄기: 짧은 시간 동안 모양을 계속 바꿔 가며 번쩍이다가 사라진다
    IEnumerator LightningArc(Vector2 from, Vector2 to, Color color, float life = 0.22f)
    {
        var go = new GameObject("LightningArc");
        var core = go.AddComponent<LineRenderer>();
        var glowGo = new GameObject("Glow");
        glowGo.transform.SetParent(go.transform, false);
        var glow = glowGo.AddComponent<LineRenderer>();

        const int points = 9;
        foreach (var (line, width, order, c) in new[]
                 {
                     (glow, 0.28f, 11, new Color(color.r, color.g, color.b, 0.45f)),
                     (core, 0.09f, 12, Color.white),
                 })
        {
            if (EffectMaterial != null) line.sharedMaterial = EffectMaterial;
            line.sortingLayerID = SortingLayer;
            line.sortingOrder = order;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.widthMultiplier = width;
            line.startColor = line.endColor = c;
            line.numCapVertices = 2;
        }

        Vector2 dir = to - from;
        Vector2 normal = dir.sqrMagnitude > 0.0001f ? new Vector2(-dir.y, dir.x).normalized : Vector2.up;
        float jitter = Mathf.Clamp(dir.magnitude * 0.18f, 0.12f, 0.45f);
        var pts = new Vector3[points];

        float t = 0f, reshape = 0f;
        while (t < life)
        {
            if (reshape <= 0f)
            {
                reshape = 0.04f; // 0.04초마다 지그재그 모양을 새로 (지지직)
                for (int i = 0; i < points; i++)
                {
                    float k = i / (float)(points - 1);
                    float off = (i == 0 || i == points - 1) ? 0f : UnityEngine.Random.Range(-jitter, jitter);
                    pts[i] = Vector2.Lerp(from, to, k) + normal * off;
                }
                core.SetPositions(pts);
                glow.SetPositions(pts);
            }
            t += Time.deltaTime;
            reshape -= Time.deltaTime;
            float fade = 1f - Mathf.Clamp01(t / life);
            core.startColor = core.endColor = new Color(1f, 1f, 1f, fade);
            glow.startColor = glow.endColor = new Color(color.r, color.g, color.b, 0.45f * fade);
            yield return null;
        }
        Destroy(go);
    }

    // ── 특수기: 마력탄 ───────────────────────────────────────
    // 기본: 쓴 순간의 커서 위치로 휘어 날아가다 처음 닿은 적에게 피해 (목표까지 아무도 못 맞히면 사라진다)
    // 강화: 폭발(닿거나 도착하면 범위 폭발) / 분열(맞힌 자리에서 가까운 적에게 새 마력탄) /
    //       궤도(쏘지 않고 주위를 돎) / 마력 붕괴(맞힌 적에게 디버프, 걸린 디버프 연장)
    bool _hasOrbExplode, _hasOrbSplit, _hasOrbOrbit, _hasOrbDecay;
    bool _hasAwaken, _hasCannon, _hasJudge, _hasStarRain; // 필살기 강화

    float OrbManaCost => _orbMana * ManaCostMul * Player.GemCostRate(SKILL.SUPER); // 비전 가속 중이면 줄어든다
    int OrbCount => _orbCount + (AwakenActive ? 1 : 0); // 대마도사 각성 중에는 한 발 더
    public override bool CanUseSuper => !LaserBusy && HasMana(OrbManaCost);

    public override IEnumerator SuperRoutine()
    {
        if (!TrySpend(OrbManaCost)) yield break;

        if (_hasOrbOrbit) { SpawnOrbitGroup(); yield break; }

        Vector2 target = Player.ClampToMap(Utils.GetMousePos()); // 쓴 순간의 커서 위치로만 날아간다
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 0.85f);

        // 플레이어 주위에 마력탄을 만든다 (발사될 때까지 플레이어를 따라다닌다)
        int count = OrbCount;
        var orbs = new GameObject[count];
        for (int i = 0; i < count; i++)
        {
            var sr = MakeSprite("ManaOrb", _orbSprite, (Vector2)transform.position + OrbOffset(i, count), 8, Magic(1f), 0.55f);
            if (sr == null) continue;
            orbs[i] = sr.gameObject;
            _pendingOrbs.Add(orbs[i]);
            StartCoroutine(RingBurst(sr.transform.position, 0.35f, 0.15f));
        }

        float t = 0f, next = _orbAppearTime;
        int fired = 0;
        while (fired < count)
        {
            t += Time.deltaTime;
            for (int j = fired; j < count; j++)
                if (orbs[j] != null)
                    orbs[j].transform.position = (Vector2)transform.position + OrbOffset(j, count) + Vector2.up * (Mathf.Sin(t * 18f + j) * 0.05f);

            if (t >= next)
            {
                if (orbs[fired] != null)
                {
                    _pendingOrbs.Remove(orbs[fired]);
                    StartCoroutine(OrbFlight(orbs[fired], target)); // 이 컴포넌트에서 돌린다 → 노드 이동으로 끊기지 않고 날아간다
                    SoundManager.Instance.PlaySFXVaried("SFX/Gen_OrbFire", 0.08f);
                }
                fired++;
                next += _orbInterval;
            }
            yield return null;
        }
    }

    // i번째 마력탄의 자리 (위쪽부터 같은 간격)
    Vector2 OrbOffset(int i, int count)
    {
        float angle = (90f + 360f / Mathf.Max(1, count) * i) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * _orbSpawnRadius;
    }

    // pos 반경 안에서 닿은 살아 있는 적(의 피격 판정) 또는 상자. 없으면 false
    static bool FindTouch(Vector2 pos, float radius, out EnemyBase enemy, out Collider2D enemyCol, out ChestObject chest)
    {
        enemy = null; enemyCol = null; chest = null;
        foreach (var col in HitQuery.TargetsInCircle(pos, radius))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var e = col.GetComponentInParent<EnemyBase>();
                if (e == null || e.IsDead) continue;
                enemy = e; enemyCol = col;
                return true;
            }
            var c = col.GetComponentInParent<ChestObject>();
            if (c != null && c.gameObject.activeInHierarchy) { chest = c; return true; }
        }
        return false;
    }

    // 플레이어 바깥쪽으로 튀어 나갔다가 목표 지점으로 휘어 날아간다. 가는 길에 처음 닿은 적에게 피해
    IEnumerator OrbFlight(GameObject orb, Vector2 target)
    {
        TrackFlying(orb);
        AddTrail(orb, 0.18f, 0.22f);

        Vector2 pos = orb.transform.position;
        Vector2 dir = pos - (Vector2)transform.position;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;

        EnemyBase hitEnemy = null;
        ChestObject hitChest = null;
        bool touched = false;

        // 처음에는 천천히 꺾다가 점점 세게 꺾어서 (빙글 도는 일 없이) 반드시 목표에 닿는다
        const float maxLife = 2f;
        float t = 0f;
        while (t < maxLife && !touched)
        {
            if (orb == null) yield break;
            t += Time.deltaTime;
            Vector2 to = target - pos;
            float dist = to.magnitude;
            float step = _orbSpeed * Mathf.Lerp(0.6f, 1.3f, Mathf.Clamp01(t / 0.3f)) * Time.deltaTime;

            float turn = Mathf.Lerp(360f, 2400f, Mathf.Clamp01(t / 0.35f)) * Time.deltaTime;
            float angle = Vector2.SignedAngle(dir, to);
            dir = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -turn, turn)) * dir;

            bool arrived = dist <= step;
            float move = arrived ? dist : step;
            int steps = Mathf.Max(1, Mathf.CeilToInt(move / _orbHitRadius)); // 빠르게 지나가며 얇은 적을 건너뛰지 않게
            for (int i = 0; i < steps && !touched; i++)
            {
                pos += (arrived ? to.normalized : dir) * (move / steps);
                touched = FindTouch(pos, _orbHitRadius, out hitEnemy, out _, out hitChest);
            }
            orb.transform.position = pos;
            if (arrived) break;
            yield return null;
        }

        HideOrb(orb);

        if (_hasOrbExplode) { OrbExplode(pos); yield break; } // 닿았든 도착했든 그 자리에서 폭발

        if (!touched)
        {
            StartCoroutine(RingBurst(pos, 0.3f, 0.15f)); // 빗나감: 작게 흩어진다
            yield break;
        }

        if (hitEnemy != null)
        {
            DamageEnemy(hitEnemy, _orbDamageRate, AttackType.Super, 0.06f);
            VFXManager.Instance.Play("HitSpark", pos);
            SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicBurst", 0.06f, 1.3f);
            if (_hasOrbSplit) StartCoroutine(SplitOrbRoutine(pos, hitEnemy, _splitStartChance));
            if (_hasOrbDecay) ApplyManaDecay(hitEnemy);
        }
        else if (hitChest != null)
        {
            hitChest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * _orbDamageRate)));
        }
    }

    // 꼬리가 사라질 시간을 두고 지운다
    static void HideOrb(GameObject orb)
    {
        if (orb == null) return;
        var sr = orb.GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = false;
        Destroy(orb, 0.25f);
    }

    // ── 특수기 강화: 폭발 마력탄 ─────────────────────────────
    void OrbExplode(Vector2 pos)
    {
        float radius = _orbBlastRadius * Player.RangeFor(SKILL.SUPER);
        StartCoroutine(RingBurst(pos, radius, 0.25f));
        VFXManager.Instance.Play("AreaHit", pos);
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicBurst", 0.06f, 0.9f);
        IngameManager.Instance.ShakeCamera(0.06f, 0.05f);
        HitCircle(pos, radius, _explodeDamageRate, AttackType.Super);
    }

    // ── 특수기 강화: 분열 마력탄 ─────────────────────────────
    // 맞힌 자리에서 확률로 새 마력탄이 생겨 가장 가까운 적에게 날아간다. 생길 때마다 확률이 줄고, 실패하면 끝
    IEnumerator SplitOrbRoutine(Vector2 from, EnemyBase lastHit, float chance)
    {
        if (chance <= 0f || UnityEngine.Random.value > chance) yield break;

        EnemyBase target = NearestEnemy(from, lastHit);
        if (target == null && lastHit != null && !lastHit.IsDead) target = lastHit; // 다른 적이 없으면 같은 적에게

        var orb = MakeSprite("SplitOrb", _orbSprite, from, 8, Magic(1f), 0.4f);
        if (orb == null) yield break;
        TrackFlying(orb.gameObject);
        AddTrail(orb.gameObject, 0.15f, 0.16f);
        StartCoroutine(RingBurst(from, 0.3f, 0.12f));

        // 먼저 맞은 적 바깥쪽으로 튀어 나갔다가(이 동안은 맞지 않는다) 목표 쪽으로 휘어 돌아온다
        // (맞은 적 바로 위에서 생기자마자 다시 닿아 한꺼번에 터지지 않게)
        Vector2 pos = from;
        Vector2 outward = lastHit != null ? from - (Vector2)lastHit.transform.position : Vector2.zero;
        if (outward.sqrMagnitude < 0.0001f) outward = UnityEngine.Random.insideUnitCircle;
        Vector2 dir = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-50f, 50f)) * outward.normalized;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;

        const float maxLife = 2f;
        float t = 0f;
        EnemyBase hit = null;
        while (t < maxLife && hit == null)
        {
            if (orb == null) yield break;
            t += Time.deltaTime;
            bool popping = t < _splitPopTime; // 튀어 나가는 중

            if (target != null && (target.IsDead || !target.gameObject.activeInHierarchy)) target = NearestEnemy(pos, null);
            if (!popping && target != null)
            {
                Vector2 want = ((Vector2)target.transform.position - pos).normalized;
                float turn = Mathf.Lerp(6f, 18f, Mathf.Clamp01((t - _splitPopTime) / 0.3f)); // 점점 세게 꺾어 반드시 닿게
                dir = Vector3.Slerp(dir, want, Mathf.Clamp01(Time.deltaTime * turn));
            }

            // 튀어 나갈 때는 빠르게 시작해 느려지고, 다시 유도될 때 빨라진다
            float speed = popping ? Mathf.Lerp(_splitSpeed * 0.9f, _splitSpeed * 0.25f, t / _splitPopTime)
                                  : Mathf.Lerp(_splitSpeed * 0.4f, _splitSpeed, Mathf.Clamp01((t - _splitPopTime) / 0.25f));
            float move = speed * Time.deltaTime;
            int steps = Mathf.Max(1, Mathf.CeilToInt(move / _orbHitRadius));
            for (int i = 0; i < steps && hit == null; i++)
            {
                pos += dir * (move / steps);
                if (!popping && FindTouch(pos, _orbHitRadius, out var e, out _, out _) && e != null) hit = e;
            }
            orb.transform.position = pos;
            yield return null;
        }

        HideOrb(orb.gameObject);
        if (hit == null) yield break;

        DamageEnemy(hit, _splitDamageRate, AttackType.Super, 0.05f);
        VFXManager.Instance.Play("HitSpark", pos);
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_OrbFire", 0.08f, 1.3f);
        StartCoroutine(SplitOrbRoutine(pos, hit, chance - _splitChanceStep));
    }

    static EnemyBase NearestEnemy(Vector2 pos, EnemyBase exclude)
    {
        EnemyBase best = null;
        float bestDist = float.MaxValue;
        foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
        {
            if (e == exclude || e.IsDead || !e.gameObject.activeInHierarchy) continue;
            float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = e; }
        }
        return best;
    }

    // ── 특수기 강화: 궤도 마력탄 ─────────────────────────────
    // 쏘지 않고 일정 시간 플레이어 주위를 돈다. 다시 쓰면 새 무리가 더해진다 (각 무리는 시작 각도가 달라 겹쳐도 그대로 둔다)
    class OrbitGroup
    {
        public readonly List<SpriteRenderer> orbs = new();
        public float phase, until;
        public readonly Dictionary<(SpriteRenderer, UnityEngine.Object), float> nextHit = new(); // 같은 오브가 같은 대상을 다시 때릴 수 있는 시각
    }
    readonly List<OrbitGroup> _orbitGroups = new();

    void SpawnOrbitGroup()
    {
        var group = new OrbitGroup { phase = UnityEngine.Random.Range(0f, 360f), until = Time.time + _orbitDuration };
        for (int i = 0; i < OrbCount; i++)
        {
            var sr = MakeSprite("OrbitOrb", _orbSprite, transform.position, 9, Magic(1f), 0.45f);
            if (sr == null) continue;
            AddTrail(sr.gameObject, 0.12f, 0.16f);
            group.orbs.Add(sr);
        }
        _orbitGroups.Add(group);
        UpdateOrbits();
        foreach (var sr in group.orbs) StartCoroutine(RingBurst(sr.transform.position, 0.3f, 0.15f));
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 0.85f);
    }

    // 매 프레임 (Update): 돌리기 + 닿은 적에게 피해 + 시간이 끝난 무리 정리
    void UpdateOrbits()
    {
        for (int g = _orbitGroups.Count - 1; g >= 0; g--)
        {
            var group = _orbitGroups[g];
            if (Time.time >= group.until)
            {
                foreach (var sr in group.orbs)
                    if (sr != null) { StartCoroutine(RingBurst(sr.transform.position, 0.25f, 0.12f)); HideOrb(sr.gameObject); }
                _orbitGroups.RemoveAt(g);
                continue;
            }

            float baseAngle = group.phase + Time.time * _orbitSpeed;
            for (int i = 0; i < group.orbs.Count; i++)
            {
                var sr = group.orbs[i];
                if (sr == null) continue;
                float a = (baseAngle + 360f / group.orbs.Count * i) * Mathf.Deg2Rad;
                Vector2 p = (Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * _orbitRadius;
                sr.transform.position = p;

                foreach (var col in HitQuery.TargetsInCircle(p, _orbitHitRadius))
                {
                    UnityEngine.Object key = null;
                    EnemyBase enemy = null;
                    ChestObject chest = null;
                    if (col.TryGetComponent(out EnemyHitbox _))
                    {
                        enemy = col.GetComponentInParent<EnemyBase>();
                        if (enemy == null || enemy.IsDead) continue;
                        key = enemy;
                    }
                    else
                    {
                        chest = col.GetComponentInParent<ChestObject>();
                        if (chest == null || !chest.gameObject.activeInHierarchy) continue;
                        key = chest;
                    }

                    if (group.nextHit.TryGetValue((sr, key), out float next) && Time.time < next) continue;
                    group.nextHit[(sr, key)] = Time.time + _orbitTickInterval;

                    if (enemy != null)
                    {
                        DamageEnemy(enemy, _orbitTickRate, AttackType.Super, 0.04f);
                        VFXManager.Instance.Play("HitSpark", p);
                    }
                    else chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * _orbitTickRate)));
                }
            }
        }
    }

    void ClearOrbits()
    {
        foreach (var group in _orbitGroups)
            foreach (var sr in group.orbs)
                if (sr != null) Destroy(sr.gameObject);
        _orbitGroups.Clear();
    }

    // ── 특수기 강화: 마력 붕괴 ───────────────────────────────
    // 마력탄이 맞힌 적에게 마력 붕괴 디버프(받는 피해 증가)를 걸고, 걸려 있던 디버프는 시간을 늘린다 (남은 시간 상한 있음)
    void ApplyManaDecay(EnemyBase enemy)
    {
        if (enemy == null || enemy.IsDead) return;
        var debuffs = enemy.Debuffs;
        bool hadDecay = debuffs.Has(EnemyDebuffs.Kind.Decay);
        debuffs.ExtendAll(_decayExtend, _decayMaxRemaining);           // 이미 걸린 디버프(화상·젖음·마력 붕괴) 연장
        if (!hadDecay) debuffs.ApplyDecay(_decayDuration, _decayBonus); // 처음이면 새로 건다
        StartCoroutine(RingBurst(enemy.transform.position, 0.45f, 0.2f, DecayColor));
    }

    static readonly Color DecayColor = new Color(0.75f, 0.45f, 1f);

    // ── 필살기: 마력 레이저 ──────────────────────────────────
    // 쿨타임 대신 "게이지식 필살기" 훅을 쓴다: 마나가 _laserMinMana 이상일 때만 사용 가능
    public override bool UsesSpecialGauge => true;
    // 대마도사 각성은 따로 쿨타임이 있다 (쓴 순간부터)
    float AwakenCooldownLeft => _hasAwaken ? Mathf.Max(0f, _awakenReadyTime - Time.time) : 0f;

    public override float SpecialGaugeShadow => AwakenActive ? 1f - Mathf.Clamp01((_awakenUntil - Time.time) / _awakenDuration) // 각성 남은 시간
        : AwakenCooldownLeft > 0f ? Mathf.Clamp01(AwakenCooldownLeft / _awakenCooldown)                                        // 각성 쿨타임
        : LaserBusy || _mana >= _laserMinMana ? 0f : 1f - _mana / _laserMinMana;
    public override float SpecialGaugeLeft => AwakenActive ? Mathf.Ceil(_awakenUntil - Time.time)
        : AwakenCooldownLeft > 0f ? Mathf.Ceil(AwakenCooldownLeft)
        : LaserBusy ? 0f : Mathf.Max(0f, Mathf.Ceil(_laserMinMana - _mana));
    public override bool TryUseSpecialGauge() => !LaserBusy && !AwakenActive && AwakenCooldownLeft <= 0f && HasMana(_laserMinMana);

    public override IEnumerator SpecialRoutine()
    {
        // 강화가 필살기 자체를 바꾸는 경우
        if (_hasAwaken) { yield return AwakenRoutine(); yield break; }
        if (_hasCannon) { yield return CannonRoutine(); yield break; }
        if (_hasStarRain) { StartStarRain(); yield break; }

        _laserCharging = true;
        _laserCancel = false;
        MarkSpend();
        Player.SetMoveSpeedRate(_laserMoveRate);
        _laserDir = AimDir();

        // 차징: 몸에 빛이 모이고 하얗게 깜빡임
        SoundManager.Instance.PlaySFX("SFX/Gen_LaserCharge");
        _chargeFx = VFXManager.Instance.PlayAttached("SpecialCharge", transform);
        float t = 0f, blink = 0f;
        bool white = false;
        while (t < _laserChargeTime)
        {
            if (_laserCancel || Player.IsGameOver) { CleanupLaser(); yield break; }
            t += Time.deltaTime;
            blink += Time.deltaTime;
            if (blink >= 0.08f) { blink = 0f; white = !white; Player.SetFlash(white ? 0.7f : 0f); }
            _laserDir = AimDir(); // 차징 중에는 조준을 자유롭게
            MarkSpend();
            yield return null;
        }
        Player.SetFlash(0f);
        ReturnChargeFx();

        // 발사
        _laserCharging = false;
        _laserActive = true;
        CreateLaserVisual();
        SoundManager.Instance.PlaySFX("SFX/Gen_LaserFire");
        IngameManager.Instance.ShakeCamera(0.15f, 0.12f);

        float tick = 0f, life = 0f, judgeTimer = 0f;
        while (!_laserCancel && !Player.IsGameOver && _mana > 0f)
        {
            float dt = Time.deltaTime;
            life += dt;
            _mana = Mathf.Max(0f, _mana - _laserManaPerSecond * ManaCostMul * Player.GemCostRate(SKILL.SPECIAL) * (_hasJudge ? _judgeDrainRate : 1f) * dt); // 비전 가속·천벌의 빛이면 줄어든다

            // 천벌의 빛: 레이저 중 일정 간격마다 몸에서 마력탄이 튀어나와 적에게 빛줄기
            if (_hasJudge)
            {
                judgeTimer += dt;
                if (judgeTimer >= _judgeInterval)
                {
                    judgeTimer -= _judgeInterval;
                    JudgeVolley();
                }
            }
            MarkSpend();

            // 커서 쪽으로 느리게 따라 돈다
            Vector2 want = AimDir();
            float angle = Vector2.SignedAngle(_laserDir, want);
            float maxTurn = _laserTurnSpeed * dt;
            _laserDir = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -maxTurn, maxTurn)) * _laserDir;

            UpdateLaserVisual(life);

            tick -= dt;
            if (tick <= 0f)
            {
                tick += _laserTickInterval;
                LaserHit();
            }
            yield return null;
        }

        CleanupLaser();
    }

    Vector2 AimDir()
    {
        Vector2 from = LaserOriginBase;
        Vector2 to = Utils.GetMousePos() - from;
        return to.sqrMagnitude > 0.0001f ? to.normalized : (_laserDir.sqrMagnitude > 0f ? _laserDir : Vector2.right);
    }

    Vector2 LaserOriginBase => Player.Attack != null ? (Vector2)Player.Attack.transform.position : (Vector2)transform.position;
    Vector2 LaserOrigin => LaserOriginBase + _laserDir * _laserMuzzleOffset;

    // 레이저 한 틱: 레이저 위의 모든 적(과 상자)에게 피해
    void LaserHit()
    {
        Vector2 origin = LaserOrigin;
        Vector2 center = origin + _laserDir * (_laserLength * 0.5f);
        float angle = Mathf.Atan2(_laserDir.y, _laserDir.x) * Mathf.Rad2Deg;
        float width = _laserWidth * Player.RangeFor(SKILL.SPECIAL);

        bool hitAny = false;
        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var col in HitQuery.TargetsInBox(center, new Vector2(_laserLength, width), angle))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                DamageEnemy(enemy, _laserDamageRate * SpecialMul, AttackType.Special, 0.05f);
                VFXManager.Instance.Play("HitSpark", enemy.transform.position, Quaternion.LookRotation(_laserDir, Vector3.back));
                hitAny = true;
                continue;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy && hitChests.Add(chest))
            {
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * _laserDamageRate * SpecialMul)));
                hitAny = true;
            }
        }

        SoundManager.Instance.PlaySFXVaried("SFX/Gen_LaserTick", 0.04f);
        if (hitAny) IngameManager.Instance.ShakeCamera(0.05f, 0.04f);
    }

    void CreateLaserVisual()
    {
        _laserRoot = new GameObject("MageLaser");
        _laserGlow = MakeLine("Glow", 10, Magic(0.55f), Magic(0f));
        _laserCore = MakeLine("Core", 11, new Color(1f, 1f, 1f, 0.95f), new Color(0.85f, 1f, 0.95f, 0f));
        _laserMuzzle = MakeSprite("LaserMuzzle", _orbSprite, LaserOrigin, 12, Magic(1f), 1.2f);
        if (_laserMuzzle != null) _laserMuzzle.transform.SetParent(_laserRoot.transform, true);
        UpdateLaserVisual(0f);
    }

    LineRenderer MakeLine(string name, int order, Color head, Color tail)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_laserRoot.transform, false);
        var line = go.AddComponent<LineRenderer>();
        if (EffectMaterial != null) line.sharedMaterial = EffectMaterial;
        line.sortingLayerID = SortingLayer;
        line.sortingOrder = order;
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.numCapVertices = 6;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                  new[] { new GradientAlphaKey(head.a, 0f), new GradientAlphaKey(head.a, 0.8f), new GradientAlphaKey(0f, 1f) });
        line.colorGradient = g;
        return line;
    }

    void UpdateLaserVisual(float life)
    {
        if (_laserRoot == null) return;
        Vector2 a = LaserOrigin;
        Vector2 b = a + _laserDir * _laserLength;
        float width = _laserWidth * Player.RangeFor(SKILL.SPECIAL);
        float open = Mathf.Clamp01(life / 0.08f);                    // 쏘는 순간 굵어지며 열린다
        float pulse = 1f + Mathf.Sin(life * 40f) * 0.08f;            // 가늘게 떨린다

        if (_laserGlow != null)
        {
            _laserGlow.SetPosition(0, a);
            _laserGlow.SetPosition(1, b);
            _laserGlow.widthMultiplier = width * 1.5f * open * pulse;
        }
        if (_laserCore != null)
        {
            _laserCore.SetPosition(0, a);
            _laserCore.SetPosition(1, b);
            _laserCore.widthMultiplier = width * 0.45f * open * pulse;
        }
        if (_laserMuzzle != null)
        {
            _laserMuzzle.transform.position = a;
            _laserMuzzle.transform.Rotate(0f, 0f, 360f * Time.deltaTime);
        }
    }

    /// <summary>레이저·차징을 끊는다 (회피기). 실제 정리는 레이저 코루틴이 다음 프레임에 한다</summary>
    void CancelLaser()
    {
        if (LaserBusy) _laserCancel = true;
    }

    void ReturnChargeFx()
    {
        // 차징은 풀 이펙트 수명보다 짧으므로 아직 이 차징의 이펙트다 → 바로 풀로 돌려보낸다
        if (_chargeFx != null && _chargeFx.gameObject.activeSelf) _chargeFx.ReturnNow();
        _chargeFx = null;
    }

    // 레이저 상태를 모두 정리 (끝났을 때, 끊겼을 때, 노드 이동·쓰러짐으로 코루틴이 멈췄을 때)
    void CleanupLaser(bool restorePlayer = true)
    {
        bool wasBusy = LaserBusy && restorePlayer;
        _laserCharging = false;
        _laserActive = false;
        _laserCancel = false;
        if (restorePlayer) ReturnChargeFx();
        else _chargeFx = null; // 꺼지는 중에는 계층을 바꿀 수 없다 (플레이어와 함께 사라지게 둔다)
        if (_laserRoot != null) Destroy(_laserRoot);
        _laserRoot = null;
        _laserGlow = _laserCore = null;
        _laserMuzzle = null;
        if (wasBusy)
        {
            Player.SetFlash(0f);
            Player.SetMoveSpeedRate(1f);
        }
    }

    // ── 필살기 강화: 천벌의 빛 (레이저 강화) ─────────────────
    // 레이저 마나 소모가 줄고, 레이저 중 일정 간격마다 몸에서 마력탄이 튀어나와 가까운 적에게 빛줄기를 한 번 쏘고 사라진다
    void JudgeVolley()
    {
        // 가까운 적부터 차례로 하나씩 (적이 마력탄보다 적으면 다시 처음부터)
        var enemies = new List<EnemyBase>();
        foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (!e.IsDead && e.gameObject.activeInHierarchy) enemies.Add(e);
        Vector2 me = transform.position;
        enemies.Sort((a, b) => ((Vector2)a.transform.position - me).sqrMagnitude.CompareTo(((Vector2)b.transform.position - me).sqrMagnitude));

        float baseAngle = UnityEngine.Random.Range(0f, 360f);
        for (int i = 0; i < _judgeOrbCount; i++)
        {
            float a = (baseAngle + 360f / _judgeOrbCount * i) * Mathf.Deg2Rad;
            var target = enemies.Count > 0 ? enemies[i % enemies.Count] : null;
            StartCoroutine(JudgeOrbRoutine(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), target));
        }
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_OrbFire", 0.08f, 1.2f);
    }

    IEnumerator JudgeOrbRoutine(Vector2 outDir, EnemyBase target)
    {
        var orb = MakeSprite("JudgeOrb", _orbSprite, transform.position, 12, Color.white, 0.35f);
        if (orb == null) yield break;

        // 몸에서 바깥쪽으로 튀어나온다 (플레이어를 따라 움직이며)
        float t = 0f;
        while (t < _judgePopTime)
        {
            if (orb == null) yield break;
            t += Time.deltaTime;
            float k = 1f - (1f - t / _judgePopTime) * (1f - t / _judgePopTime);
            orb.transform.position = (Vector2)transform.position + outDir * (1.1f * k) + Vector2.up * 0.3f;
            orb.color = Color.Lerp(Color.white, Magic(1f), k);
            yield return null;
        }
        Vector2 from = orb.transform.position;
        Destroy(orb.gameObject);

        if (target == null || target.IsDead || !target.gameObject.activeInHierarchy) target = NearestEnemy(from, null);
        if (target == null) { StartCoroutine(RingBurst(from, 0.25f, 0.12f)); yield break; }

        // 빛줄기 한 번
        Vector2 to = target.transform.position;
        StartCoroutine(BeamFlash(from, to, 0.18f, 0.22f));
        StartCoroutine(RingBurst(from, 0.3f, 0.12f));
        DamageEnemy(target, _judgeDamageRate * SpecialMul, AttackType.Special, 0.04f);
        VFXManager.Instance.Play("HitSpark", to);
    }

    // 곧은 빛줄기가 번쩍였다가 가늘어지며 사라진다
    IEnumerator BeamFlash(Vector2 from, Vector2 to, float width, float life)
    {
        var go = new GameObject("BeamFlash");
        var glow = go.AddComponent<LineRenderer>();
        var coreGo = new GameObject("Core");
        coreGo.transform.SetParent(go.transform, false);
        var core = coreGo.AddComponent<LineRenderer>();
        foreach (var (line, order) in new[] { (glow, 12), (core, 13) })
        {
            if (EffectMaterial != null) line.sharedMaterial = EffectMaterial;
            line.sortingLayerID = SortingLayer;
            line.sortingOrder = order;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.numCapVertices = 4;
        }

        float t = 0f;
        while (t < life)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            float w = width * (1f - k * k);
            glow.widthMultiplier = w * 2.2f;
            core.widthMultiplier = w * 0.7f;
            glow.startColor = glow.endColor = Magic(0.6f * (1f - k));
            core.startColor = core.endColor = new Color(1f, 1f, 1f, 1f - k);
            yield return null;
        }
        Destroy(go);
    }

    // ── 필살기 강화: 차지 캐논 ───────────────────────────────
    // 기본 차징 후 계속 누르고 있으면 마나를 써서 더 모은다. 놓거나 끝까지 모으거나 마나가 떨어지면 굵은 빔을 한 번에 쏜다
    IEnumerator CannonRoutine()
    {
        _laserCharging = true;
        _laserCancel = false;
        MarkSpend();
        Player.SetMoveSpeedRate(_cannonMoveRate);
        _laserDir = AimDir();

        SoundManager.Instance.PlaySFX("SFX/Gen_LaserCharge");
        _chargeFx = VFXManager.Instance.PlayAttached("SpecialCharge", transform);

        // 조준선: 모을수록 굵고 밝아진다
        _laserRoot = new GameObject("CannonAim");
        _laserGlow = MakeLine("Aim", 10, Magic(0.25f), Magic(0f));

        float held = 0f, blink = 0f, stepSound = 0f, spent = 0f;
        bool white = false;
        while (true)
        {
            if (_laserCancel || Player.IsGameOver) { CleanupLaser(); yield break; }
            float dt = Time.deltaTime;
            held += dt;
            _laserDir = AimDir();
            MarkSpend();

            float extra = held - _cannonBaseCharge;
            if (extra > 0f)
            {
                if (!Player.IsSpecialKeyHeld) break;                           // 놓으면 발사
                float use = Mathf.Min(_mana, _cannonManaPerSecond * ManaCostMul * Player.GemCostRate(SKILL.SPECIAL) * dt);
                _mana -= use;
                spent += use; // 더 모으는 동안 마나 소모
                if (_mana <= 0f) break;                                       // 마나를 다 쓰면 발사
                stepSound += dt;
                if (stepSound >= 0.5f) { stepSound = 0f; SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.9f + extra * 0.25f, 0.7f); }
            }

            float charge = Mathf.Clamp01(spent / _maxMana);
            blink += dt;
            if (blink >= Mathf.Lerp(0.1f, 0.04f, charge)) { blink = 0f; white = !white; Player.SetFlash(white ? 0.7f : 0f); }
            if (_laserGlow != null)
            {
                Vector2 a = LaserOrigin;
                _laserGlow.SetPosition(0, a);
                _laserGlow.SetPosition(1, a + _laserDir * _laserLength);
                _laserGlow.widthMultiplier = Mathf.Lerp(0.05f, 0.25f, charge) * (1f + Mathf.Sin(held * 30f) * 0.2f);
            }
            yield return null;
        }

        float c = Mathf.Clamp01(spent / _maxMana);
        Player.SetFlash(0f);
        ReturnChargeFx();
        if (_laserRoot != null) Destroy(_laserRoot);
        _laserRoot = null; _laserGlow = null;

        FireCannon(c);
        CleanupLaser();
    }

    void FireCannon(float charge)
    {
        Vector2 origin = LaserOrigin;
        float width = Mathf.Lerp(_cannonWidthMin, _cannonWidthMax, charge) * Player.RangeFor(SKILL.SPECIAL);
        float rate = Mathf.Lerp(_cannonDamageMin, _cannonDamageMax, charge) * SpecialMul;
        Vector2 center = origin + _laserDir * (_laserLength * 0.5f);
        float angle = Mathf.Atan2(_laserDir.y, _laserDir.x) * Mathf.Rad2Deg;

        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var col in HitQuery.TargetsInBox(center, new Vector2(_laserLength, width), angle))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                DamageEnemy(enemy, rate, AttackType.Special, 0.12f);
                VFXManager.Instance.Play("CritHitVFX", enemy.transform.position);
                continue;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy && hitChests.Add(chest))
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * rate)));
        }

        StartCoroutine(CannonBeamVisual(origin, _laserDir, width));
        StartCoroutine(RingBurst(origin, 1f + charge, 0.3f));
        SoundManager.Instance.PlaySFX("SFX/Gen_LaserFire");
        SoundManager.Instance.PlaySFX("SFX/HeavyHit", 0.5f + charge * 0.5f);
        DG.Tweening.DOTween.Complete(IngameManager.CamShakeId);
        IngameManager.Instance.ShakeCamera(0.25f + charge * 0.2f, 0.18f + charge * 0.22f);
    }

    // 굵은 빔이 번쩍 뻗었다가 가늘어지며 사라진다
    IEnumerator CannonBeamVisual(Vector2 origin, Vector2 dir, float width)
    {
        var root = new GameObject("CannonBeam");
        LineRenderer Make(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var line = go.AddComponent<LineRenderer>();
            if (EffectMaterial != null) line.sharedMaterial = EffectMaterial;
            line.sortingLayerID = SortingLayer;
            line.sortingOrder = order;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 8;
            line.SetPosition(0, origin);
            line.SetPosition(1, origin + dir * _laserLength);
            return line;
        }
        var glow = Make("Glow", 10);
        var core = Make("Core", 11);

        const float life = 0.45f;
        float t = 0f;
        while (t < life)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            float open = Mathf.Clamp01(t / 0.05f);
            float w = width * open * (1f - k * k);
            glow.widthMultiplier = w * 1.4f;
            core.widthMultiplier = w * 0.55f;
            glow.startColor = Magic(0.75f * (1f - k)); glow.endColor = Magic(0f);
            core.startColor = new Color(1f, 1f, 1f, 1f - k); core.endColor = new Color(1f, 1f, 1f, 0f);
            yield return null;
        }
        Destroy(root);
    }

    // ── 필살기 강화: 대마도사 각성 ───────────────────────────
    // 일정 시간 각성: 기본기가 3갈래, 특수기 마력탄 한 발 추가, 이동속도 증가. 끝나면 마나가 0이 된다
    static readonly object AwakenSpeedKey = new object();
    float _awakenUntil, _awakenReadyTime;
    bool _awakenOn;
    SpriteRenderer _awakenCircle, _awakenGlow;

    bool AwakenActive => _awakenOn && Time.time < _awakenUntil;

    IEnumerator AwakenRoutine()
    {
        _awakenOn = true;
        _awakenReadyTime = Time.time + _awakenCooldown;
        _awakenUntil = Time.time + _awakenDuration;
        Player.SetSpeedModifier(AwakenSpeedKey, _awakenMoveRate);

        // 발동 연출: 크게 퍼지는 고리 + 번쩍 + 화면 흔들림
        StartCoroutine(RingBurst(transform.position, 3f, 0.45f));
        StartCoroutine(RingBurst(transform.position, 1.6f, 0.3f, Color.white));
        SoundManager.Instance.PlaySFX("SFX/Gen_LaserFire");
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 0.8f);
        IngameManager.Instance.ShakeCamera(0.2f, 0.15f);
        Player.SetFlash(1f);
        yield return new WaitForSeconds(0.08f);
        Player.SetFlash(0f);

        // 발밑 마법진 + 몸의 빛 (UpdateAwaken이 돌리고 끝나면 지운다)
        _awakenCircle = MakeSprite("AwakenCircle", _ringSprite, transform.position, 1, Magic(0.6f), 2.4f);
        _awakenGlow = MakeSprite("AwakenGlow", _orbSprite, transform.position, 2, Magic(0.35f), 2f);
    }

    void UpdateAwaken()
    {
        if (!_awakenOn) return;
        if (Time.time >= _awakenUntil) { EndAwaken(true); return; }

        float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.06f;
        if (_awakenCircle != null)
        {
            _awakenCircle.transform.position = transform.position + Vector3.down * 0.3f;
            _awakenCircle.transform.Rotate(0f, 0f, 90f * Time.deltaTime);
        }
        if (_awakenGlow != null)
        {
            _awakenGlow.transform.position = transform.position;
            _awakenGlow.transform.localScale = Vector3.one * (2f / Mathf.Max(0.01f, _orbSprite.bounds.size.x)) * pulse;
        }
        // 끝나기 1초 전부터 깜빡여서 알려준다
        bool warn = _awakenUntil - Time.time < 1f && Mathf.Sin(Time.time * 25f) > 0f;
        if (_awakenGlow != null) _awakenGlow.enabled = !warn;
    }

    /// <param name="natural">시간이 다 되어 끝났으면 true (마나를 비운다)</param>
    void EndAwaken(bool natural, bool restorePlayer = true)
    {
        if (!_awakenOn) return;
        _awakenOn = false;
        if (_awakenCircle != null) Destroy(_awakenCircle.gameObject);
        if (_awakenGlow != null) Destroy(_awakenGlow.gameObject);
        _awakenCircle = _awakenGlow = null;
        if (!restorePlayer) return;

        Player.ClearSpeedModifier(AwakenSpeedKey);
        if (natural)
        {
            _mana = 0f;
            MarkSpend();
            UpdateManaBar();
            StartCoroutine(RingBurst(transform.position, 1.2f, 0.3f, new Color(0.6f, 0.6f, 0.7f)));
            SoundManager.Instance.PlaySFX("SFX/Gen_BuffEnd");
        }
    }

    // ── 필살기 강화: 별의 비 ─────────────────────────────────
    // 남은 마나를 전부 써서 (쓴 마나만큼) 유성을 커서 주변에 쏟아 붓는다. 비가 내리는 동안 플레이어는 자유롭게 움직인다
    static readonly Color StarColor = new Color(1f, 0.88f, 0.5f);
    Coroutine _starRainRoutine;
    SpriteRenderer _starCircle;
    readonly List<GameObject> _starObjects = new(); // 떨어지는 중인 유성·그림자 (정리용)

    void StartStarRain()
    {
        int count = Mathf.FloorToInt(_mana / _starManaPerMeteor);
        if (count <= 0) return;
        _mana = 0f;
        MarkSpend();
        UpdateManaBar();

        if (_starRainRoutine != null) StopCoroutine(_starRainRoutine);
        _starRainRoutine = StartCoroutine(StarRainRoutine(count)); // 이 컴포넌트에서 돌린다 → 플레이어는 바로 다른 행동 가능
    }

    IEnumerator StarRainRoutine(int count)
    {
        // 커서 위쪽 하늘에 천천히 도는 큰 마법진
        if (_starCircle == null) _starCircle = MakeSprite("StarCircle", _ringSprite, Utils.GetMousePos(), 2, Tint(StarColor, 0f), _starAreaRadius * 2f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 0.7f);
        SoundManager.Instance.PlaySFX("SFX/Gen_LaserCharge", 0.6f);

        float fadeIn = 0f;
        float next = 0.25f; // 마법진이 뜨고 잠깐 뒤부터 떨어진다
        float t = 0f;
        int dropped = 0;
        while (dropped < count)
        {
            t += Time.deltaTime;
            fadeIn = Mathf.Min(1f, fadeIn + Time.deltaTime * 4f);
            Vector2 center = Player.ClampToMap(Utils.GetMousePos());
            UpdateStarCircle(center, fadeIn);

            if (t >= next)
            {
                next += _starInterval;
                Vector2 impact = Player.ClampToMap(center + UnityEngine.Random.insideUnitCircle * _starAreaRadius);
                StartCoroutine(MeteorRoutine(impact));
                dropped++;
            }
            yield return null;
        }

        // 마지막 유성이 떨어질 때까지 마법진을 남겼다가 사라지게
        float fade = 0f;
        while (fade < _starWarnTime + 0.3f)
        {
            fade += Time.deltaTime;
            UpdateStarCircle(Player.ClampToMap(Utils.GetMousePos()), 1f - fade / (_starWarnTime + 0.3f));
            yield return null;
        }
        if (_starCircle != null) Destroy(_starCircle.gameObject);
        _starCircle = null;
        _starRainRoutine = null;
    }

    void UpdateStarCircle(Vector2 cursor, float alpha)
    {
        if (_starCircle == null) return;
        _starCircle.transform.position = cursor;
        _starCircle.transform.Rotate(0f, 0f, 40f * Time.deltaTime);
        _starCircle.color = Tint(StarColor, 0.55f * Mathf.Clamp01(alpha));
    }

    // 유성 하나: 떨어질 자리에 그림자가 커지는 동안 위에서 비스듬히 떨어져 펑
    IEnumerator MeteorRoutine(Vector2 impact)
    {
        var shadow = MakeSprite("MeteorShadow", _circleSprite, impact, 2, new Color(0.1f, 0.12f, 0.25f, 0.35f), _starBlastRadius * 2f);
        Vector3 shadowFull = shadow != null ? shadow.transform.localScale : Vector3.zero;
        Vector2 start = impact + new Vector2(-2.5f, 4.3f); // 왼쪽 위에서 60° 정도로 비스듬히
        var meteor = MakeSprite("Meteor", _orbSprite, start, 14, Color.white, 0.5f);
        if (meteor != null)
        {
            var trail = AddTrail(meteor.gameObject, 0.18f, 0.35f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(StarColor, 0.4f), new GradientColorKey(MagicColor, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
        }
        if (shadow != null) _starObjects.Add(shadow.gameObject);
        if (meteor != null) _starObjects.Add(meteor.gameObject);

        float t = 0f;
        while (t < _starWarnTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / _starWarnTime);
            if (shadow != null) shadow.transform.localScale = shadowFull * Mathf.Lerp(0.2f, 1f, k);
            if (meteor != null) meteor.transform.position = Vector2.Lerp(start, impact, k * k); // 점점 빨라지며
            yield return null;
        }
        if (shadow != null) { _starObjects.Remove(shadow.gameObject); Destroy(shadow.gameObject); }
        if (meteor != null) { _starObjects.Remove(meteor.gameObject); HideOrb(meteor.gameObject); }

        // 펑
        float radius = _starBlastRadius * Player.RangeFor(SKILL.SPECIAL);
        StartCoroutine(RingBurst(impact, radius, 0.25f, StarColor));
        StartCoroutine(ShockSparks(impact, StarColor));
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicBurst", 0.1f, 0.8f);
        IngameManager.Instance.ShakeCamera(0.05f, 0.04f);
        // 피해는 떨어진 자리가 아니라 지금 별의 비 범위(커서 주변) 안의 모든 적에게 (범위 안이면 확실히 맞는다)
        Vector2 area = Player.ClampToMap(Utils.GetMousePos());
        HitCircle(area, _starAreaRadius * Player.RangeFor(SKILL.SPECIAL), _starDamageRate * SpecialMul, AttackType.Special);
    }

    void ClearStarRain()
    {
        if (_starRainRoutine != null) StopCoroutine(_starRainRoutine);
        _starRainRoutine = null;
        if (_starCircle != null) Destroy(_starCircle.gameObject);
        _starCircle = null;
        foreach (var go in _starObjects) if (go != null) Destroy(go);
        _starObjects.Clear();
    }

    // ── 상태 정리 ────────────────────────────────────────────
    void ClearPendingOrbs()
    {
        foreach (var orb in _pendingOrbs)
            if (orb != null) Destroy(orb);
        _pendingOrbs.Clear();
    }

    // 에너지 볼트 차징 중이었다면 끊는다
    void CancelBoltCharge(bool restorePlayer)
    {
        if (_boltChargeRoutine != null) StopCoroutine(_boltChargeRoutine);
        if (restorePlayer) EndBoltCharge();
        else
        {
            _boltChargeRoutine = null;
            if (_boltChargeOrb != null) Destroy(_boltChargeOrb.gameObject);
            _boltChargeOrb = null;
        }
    }

    public override void OnNodeMove()
    {
        CleanupLaser();
        ClearPendingOrbs();
        ClearOrbits();
        EndAwaken(false);
        _awakenReadyTime = 0f; // 다른 스킬처럼 노드 이동·재시작 때 쿨타임 초기화
        ClearStarRain();
        CancelBoltCharge(true);
        _comboStacks = 0;
        _hasteUntil = 0f;
        Player.ClearSpeedModifier(WispSlowKey); // 위습 무적 도중 끊겼을 수 있다 (위습 자체는 다음 노드까지 따라간다)
        RefillMana(); // 다음 노드는 마나를 가득 채운 채로 시작
    }

    public override void OnResetState()
    {
        CleanupLaser();
        ClearPendingOrbs();
        ClearOrbits();
        EndAwaken(false);
        _awakenReadyTime = 0f; // 다른 스킬처럼 노드 이동·재시작 때 쿨타임 초기화
        ClearStarRain();
        CancelBoltCharge(true);
        _comboStacks = 0;
        _hasteUntil = 0f;
        Player.ClearSpeedModifier(WispSlowKey);
        ClearFlying();
        ClearWisps();
        ConsumeElement();
        RefillMana();
    }

    // 플레이어가 지워질 때 (연습방 캐릭터 교체 등): 세상에 남는 레이저·마력탄만 지운다
    // (플레이어 쪽 컴포넌트도 함께 지워지는 중일 수 있으므로 이동속도·깜빡임은 건드리지 않는다)
    void OnDisable()
    {
        CleanupLaser(restorePlayer: false);
        ClearPendingOrbs();
        ClearOrbits();
        EndAwaken(false, restorePlayer: false);
        ClearStarRain();
        CancelBoltCharge(false);
        ClearWisps();
        if (_elementIcon != null) Destroy(_elementIcon.gameObject);
        _elementIcon = null;
    }
}
