using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static Defines;

/// <summary>
/// 토끼 총잡이의 스킬.
///   기본기 : 커서 방향으로 일직선으로 쏜다. 처음 맞은 적 1명만 (사거리 무제한, 100%). 탄창 6발, 다 쓰면 2초 재장전
///   회피기 : 공통 구르기 + 끝나면 즉시 재장전
///   특수기 : 남은 총알을 0.15초 간격으로 빠르게 전부 쏜다 (기본기와 같은 방식, 쌍권총 중에는 2배 빠르게)
///   필살기 : 쌍권총 — 즉시 재장전 + 10초 동안 탄창 2배, 기본기 쿨타임 절반
/// 남은 총알은 스킬칸 옆 탄환 줄(UIAmmoBar)로 보여준다.
/// 공격범위는 총잡이에게 탄 굵기·폭발 반경·산탄 사거리로 적용되고 (ShotRadius, RangeFor), 공격속도는 연사 간격을 줄인다 (FireRateScale).
///
/// 기본기 강화 (SkillGemManager에서 같은 보석 3개를 박으면 ApplyUpgrade로 켠다)
///   확장 탄창 : 6발 → 10발, 재장전 2초 → 2.5초
///   탄 회수   : 치명타 확률 +10%, 치명타가 터지면 총알 1발이 돌아온다
///   유도탄    : 커서에 가장 가까운 적을 쫓아가는 빠른 유도탄으로 바뀜 (TrailRenderer 꼬리)
///   차지샷    : 누르고 있으면 모으고, 다 모은 뒤 놓으면 총알 3발을 쓰는 관통 500% 저격탄
/// 기본기 강화는 기본기를 연달아 쏘는 특수기(속사)에도 그대로 적용된다 (차지샷 제외).
///
/// 칼끝 일격(아티팩트): 총잡이는 "정밀 사격" — 쏜 순간(유도탄은 맞는 순간) 커서가 맞은 적 피격 원의
///   가운데(반지름 40%)에 있으면 확정 치명타 (노란 타격 이펙트 + "칭!")
///
/// 회피기 숙련도 강화
///   특수탄 장전 : 구르기로 장전하면 맨 위 3발이 소이탄 (맞으면 2초 화상, 초당 20%). 탄환 줄에 주황색
///   백스텝 산탄 : 커서 반대쪽으로 최대 거리만큼 구르며, 출발할 때 커서 쪽으로 산탄 5발 (각 40%, 총알 안 씀)
///   탄피 폭탄   : 구르기 출발 자리에 탄피를 떨어뜨리고 잠시 뒤 폭발. 맞은 적은 열상 (지속 피해 + 기본기에 맞으면 추가 피해)
///   퀵 드로우   : 구르기가 끝나고 3초 안에 쏘는 첫 발은 확정 치명타 + 관통
///
/// 특수기 숙련도 강화 (하나만, 특수기 동작이 바뀐다)
///   오버드라이브     : 속사 그대로 + 처음 1초는 총알을 쓰지 않음 (탄이 없거나 재장전 중이어도 사용 가능)
///   탄창 비우기 일격 : 1초 조준(느리게 이동) 후 남은 탄 × 120% 관통 저격, 이후 재장전
///   포탑             : 플레이어 발밑에 6초 설치, 가장 가까운 적에게 0.4초마다 유도탄 (각 50%)
///   수류탄           : 커서 위치로 던져 1초 뒤 폭발 (반경 2, 500%)
///
/// 필살기 숙련도 강화 (하나만, 시간을 멈추거나 느리게 하지 않는다 — 멀티플레이 고려)
///   마무리 일제사격 : 쌍권총 그대로 + 끝나는 순간 즉시 재장전하고 그 탄을 모두 연사 (소이탄·기본기 강화 적용)
///   저격           : 화면이 어두워지고 이동 불가, 제한 시간 안에 클릭한 커서 위치(아주 좁은 범위)에 3000% 한 발
///   당근 개틀링    : 8초 동안 총알 무제한 + 특수기 사용 불가, 꾹 눌러 1초 예열 후 연사 (40%, 이동속도 80% 감소)
///   당근 폭격      : 커서 위치(반경 3)에 3초 동안 포탄이 떨어짐 (0.25초마다, 각 120%)
/// </summary>
public class RabbitGunnerSkills : CharacterSkills
{
    [Header("기본기 (권총)")]
    [SerializeField] int _magazineSize = 6;
    [SerializeField] float _reloadTime = 2f;
    [SerializeField] float _damageRate = 1f;           // 100%
    [SerializeField] float _maxRange = 40f;            // 사실상 무제한 (화면 끝까지)
    [Tooltip("범위 보너스 1당 탄 반지름 (공격범위·에메랄드가 없으면 가는 선 판정)")]
    [SerializeField] float _gemShotRadiusPerRange = 1.5f;

    [Header("특수기 (속사)")]
    [SerializeField] float _rapidInterval = 0.15f;
    [SerializeField] float _dualRapidScale = 0.5f;     // 쌍권총 중에는 2배 빠르게

    [Header("필살기 (쌍권총)")]
    [SerializeField] float _dualDuration = 10f;
    [SerializeField] int _dualMagazineScale = 2;       // 탄창 2배
    [SerializeField] float _dualCooldownScale = 0.5f;  // 기본기 쿨타임 0.5배

    [Header("기본기 강화: 확장 탄창")]
    [SerializeField] int _extendedMagazineSize = 10;
    [SerializeField] float _extendedReloadTime = 2.5f;

    [Header("기본기 강화: 탄 회수")]
    [SerializeField] float _refundCritBonus = 10f;     // 치명타 확률 +10% (CritRate는 % 단위)

    [Header("기본기 강화: 유도탄")]
    [SerializeField] float _homingSpeed = 20f;         // 포탑 유도탄(9)보다 훨씬 빠르게
    [SerializeField] float _homingTurnRate = 900f;     // 초당 꺾는 각도

    [Header("칼끝 일격(아티팩트) 판정 = 정밀 사격")]
    [Tooltip("쏜 순간 커서가 맞은 적 피격 원 반지름의 몇 배 안쪽에 있으면 '정밀 사격'으로 칠지 (0.4 = 가운데 40%)")]
    [SerializeField] float _precisionRadiusRate = 0.4f;

    [Header("기본기 강화: 차지샷")]
    [SerializeField] float _chargeStartDelay = 0.2f;   // 이보다 짧게 누르면 그냥 한 발 (탭 사격)
    [SerializeField] float _chargeTime = 1f;           // 모으기 시작한 뒤 다 모이기까지
    [SerializeField] float _chargeMoveRate = 0.6f;     // 모으는 동안 이동속도
    [SerializeField] float _chargeDamageRate = 5f;     // 500%
    [SerializeField] int _chargeBulletCost = 3;

    [Header("회피기 강화: 특수탄 장전 (소이탄)")]
    [SerializeField] int _incendiaryCount = 3;         // 구르기로 장전하면 맨 위 3발
    [SerializeField] float _burnDuration = 2f;         // 마지막으로 맞은 뒤 이만큼 더 탄다 (다시 맞으면 연장)
    [SerializeField] float _burnTickInterval = 0.25f;  // 0.25초마다
    [SerializeField] float _burnRatePerSecond = 0.2f;  // 초당 20% (한 번에 5%)

    [Header("회피기 강화: 백스텝 산탄")]
    [SerializeField] int _pelletCount = 5;
    [SerializeField] float _pelletSpread = 40f;        // 부채꼴 전체 각도
    [SerializeField] float _pelletRange = 7f;
    [SerializeField] float _pelletDamageRate = 0.4f;   // 한 발당 40%

    [Header("회피기 강화: 탄피 폭탄")]
    [SerializeField] float _bombDelay = 1f;
    [SerializeField] float _bombRadius = 1.6f;
    [SerializeField] float _bombDamageRate = 1.5f;     // 150%
    [SerializeField] float _bleedDuration = 4f;        // 폭발에 맞은 적이 열상에 걸리는 시간
    [SerializeField] float _bleedRatePerSecond = 0.2f; // 열상의 초당 피해 비율
    [SerializeField] float _bleedBonusRate = 0.2f;     // 열상인 적이 기본기에 맞으면 따로 들어가는 피해 (그 한 발 피해 대비)

    [Header("회피기 강화: 퀵 드로우")]
    [SerializeField] float _quickDrawWindow = 3f;      // 구르기가 끝나고 이 시간 안의 첫 발

    [Header("특수기 강화: 오버드라이브")]
    [SerializeField] float _overdriveFreeTime = 1f;    // 속사의 처음 1초는 총알을 쓰지 않는다

    [Header("특수기 강화: 탄창 비우기 일격")]
    [SerializeField] float _dumpChargeTime = 1f;       // 조준(차징) 시간
    [SerializeField] float _dumpRatePerBullet = 1.2f;  // 남은 탄 1발당 120%
    [SerializeField] float _dumpMoveRate = 0.3f;       // 조준 중 이동속도

    [Header("특수기 강화: 포탑")]
    [SerializeField] float _turretDuration = 6f;
    [SerializeField] float _turretInterval = 0.4f;
    [SerializeField] float _turretDamageRate = 0.5f;   // 유도탄 한 발당 50%
    [SerializeField] Sprite _turretSprite;
    [SerializeField] Vector2 _turretSpawnOffset = new Vector2(0f, -0.35f); // 플레이어 위치 기준 (발밑)

    [Header("특수기 강화: 수류탄")]
    [SerializeField] float _grenadeFlightTime = 0.4f;  // 커서 위치까지 날아가는 시간
    [SerializeField] float _grenadeFuse = 1f;          // 던진 뒤 터지기까지 (날아가는 시간 포함)
    [SerializeField] float _grenadeRadius = 2f;
    [SerializeField] float _grenadeDamageRate = 5f;    // 500%
    [SerializeField] Sprite _grenadeSprite;
    [SerializeField] Sprite _circleSprite;             // 폭발 범위 표시용 원

    [Header("필살기 강화: 마무리 일제사격")]
    [SerializeField] float _finaleInterval = 0.07f;    // 재장전한 탄을 쏟아붓는 간격

    [Header("필살기 강화: 저격")]
    [SerializeField] float _sniperMaxTime = 2f;        // 발동부터 쏘기까지 최대 시간 (지나면 자동 발사)
    [SerializeField] float _sniperDamageRate = 30f;    // 3000%
    [SerializeField] float _sniperRadius = 0.35f;      // 맞는 범위 (매우 좁게)

    [Header("필살기 강화: 당근 개틀링")]
    [SerializeField] float _gatlingDuration = 8f;
    [SerializeField] float _gatlingSpinUp = 1f;        // 누르고 이만큼 예열해야 발사 시작 (연타 방지)
    [SerializeField] float _gatlingInterval = 0.065f;  // 초당 약 15발
    [SerializeField] float _gatlingDamageRate = 0.4f;  // 한 발당 40%
    [SerializeField] float _gatlingMoveRate = 0.2f;    // 돌리는 동안 이동속도 80% 감소
    [SerializeField] float _gatlingSpread = 5f;        // 좌우로 흩어지는 각도
    [SerializeField] float _gatlingMuzzleOffset = 0.6f;
    [SerializeField] Sprite _gatlingSprite;

    [Header("필살기 강화: 당근 폭격")]
    [SerializeField] float _airstrikeDuration = 3f;
    [SerializeField] float _airstrikeRadius = 3f;      // 포탄이 떨어지는 범위
    [SerializeField] float _airstrikeInterval = 0.25f;
    [SerializeField] float _airstrikeBlastRadius = 1.1f;
    [SerializeField] float _airstrikeDamageRate = 1.2f; // 포탄 한 발당 120%
    [SerializeField] Sprite _shellSprite;

    [Header("연결")]
    [SerializeField] SpriteRenderer _gun;              // 손에 든 총 (커서 쪽을 향함, AttackArea의 자식)
    [SerializeField] SpriteRenderer _offhandGun;       // 쌍권총일 때만 보이는 두 번째 총
    [SerializeField] TextMeshPro _ammoText;            // 플레이어 아래 탄창 표시
    [SerializeField] float _muzzleOffset = 0.35f;      // 총 위치에서 총구까지 거리
    [SerializeField] ParticleSystem _dualAura;         // 쌍권총 지속 중 몸에서 나오는 파티클

    static readonly Color ChargedTracerColor = new Color(1f, 0.78f, 0.3f, 1f);
    static readonly Color DefaultTracerColor = new Color(1f, 0.95f, 0.7f, 1f); // TracerVFX 기본 색과 같게
    static readonly Color IncendiaryTracerColor = new Color(1f, 0.45f, 0.2f, 1f);
    static readonly Color QuickDrawTracerColor = new Color(0.85f, 0.95f, 1f, 1f);
    static readonly Color GatlingTracerColor = new Color(1f, 0.8f, 0.5f, 0.9f);

    int _bullets;
    bool _isReloading;
    bool _isDual;
    Coroutine _reloadRoutine;
    Coroutine _dualRoutine;

    // 고른 기본기 강화
    bool _hasExtendedMag;
    bool _hasCritRefund;
    bool _hasHomingShot;
    bool _hasChargeShot;

    // 고른 회피기 강화
    bool _hasIncendiary;
    bool _hasBackstep;
    bool _hasCasingBomb;
    bool _hasQuickDraw;

    // 고른 특수기 강화 (하나만 고를 수 있으므로 종류 하나로)
    enum SuperStyle { Rapid, Overdrive, DumpShot, Turret, Grenade }
    SuperStyle _superStyle = SuperStyle.Rapid;

    // 고른 필살기 강화
    enum SpecialStyle { Dual, Finale, Sniper, Gatling, Airstrike }
    SpecialStyle _specialStyle = SpecialStyle.Dual;

    int _incendiaryRounds;    // 남은 탄 중 맨 위 몇 발이 소이탄인지
    float _quickDrawUntil;    // 이 시각까지 쏘는 첫 발이 퀵 드로우
    readonly Dictionary<EnemyBase, Coroutine> _burns = new();

    int _baseMagazineSize;    // 확장 탄창을 해제할 때 되돌릴 값
    float _baseReloadTime;

    int MagazineSize =>_magazineSize * (_isDual ? _dualMagazineScale : 1);

    UIAmmoBar _ammoBar;
    GunnerFx _fx; // 탄피·불티·연기 같은 연출

    static readonly Color SparkColor = new Color(1f, 0.75f, 0.35f);
    static readonly Color RubyColor = new Color(1f, 0.35f, 0.4f);              // 루비 강화가 터질 때의 불티
    static readonly Color SapphireColor = new Color(0.4f, 0.75f, 1f);          // 사파이어 강화의 빛 (확장 탄창·수류탄·일제사격)
    static readonly Color EmeraldColor = new Color(0.4f, 1f, 0.6f);            // 에메랄드 강화의 빛 (유도탄·백스텝 산탄·오버드라이브·당근 폭격)
    static readonly Color DiamondColor = new Color(0.85f, 0.95f, 1f);          // 다이아 강화의 빛 (탄 회수·퀵 드로우·탄창 비우기 일격·개틀링)
    static readonly Color FireColor = new Color(1f, 0.55f, 0.2f);              // 소이탄
    static Color Alpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
    static readonly Color BeamColor = new Color(1f, 0.7f, 0.3f);               // 차지샷·저격 (적 공격 예고의 빨강과 구분되는 금빛)
    static readonly Color HotTracerColor = new Color(1f, 0.5f, 0.2f, 1f);      // 속사가 달아올랐을 때
    static readonly Color DualGoldColor = new Color(1f, 0.85f, 0.35f, 1f);     // 쌍권총: 원래 총
    static readonly Color DualOrangeColor = new Color(1f, 0.58f, 0.32f, 1f);   // 쌍권총: 두 번째 총

    protected override void Awake()
    {
        base.Awake();
        _fx = gameObject.AddComponent<GunnerFx>();
        _fx.Init(Player, EffectMaterial);
        _baseMagazineSize = _magazineSize;
        _baseReloadTime = _reloadTime;
        _bullets = _magazineSize;
        if (_gun != null) _gunRestPos = _gun.transform.localPosition;
        if (_offhandGun != null)
        {
            _offhandRestPos = _offhandGun.transform.localPosition;
            _offhandGun.enabled = false;
        }

        // 예전 "6 / 6" 글자 대신 스킬칸 옆 탄환 줄로 보여준다
        if (_ammoText != null) _ammoText.gameObject.SetActive(false);
        var skillColumn = GetComponentInChildren<UIPlayerSkill>(true);
        if (skillColumn != null) _ammoBar = UIAmmoBar.Create(skillColumn.transform, transform);
        UpdateAmmoBar();
    }

    // ── 숙련도 강화 ──────────────────────────────────────────
    public override bool ApplyUpgrade(SkillUpgradeType type)
    {
        switch (type)
        {
            case SkillUpgradeType.GunExtendedMag:
                _hasExtendedMag = true;
                _magazineSize = _extendedMagazineSize;
                _reloadTime = _extendedReloadTime;
                FinishReload(); // 고르자마자 늘어난 탄창으로 가득
                return true;
            case SkillUpgradeType.GunCritRefund:
                _hasCritRefund = true;
                Player.AddCritRate(_refundCritBonus);
                return true;
            case SkillUpgradeType.GunHomingShot:
                _hasHomingShot = true;
                return true;
            case SkillUpgradeType.GunChargeShot:
                _hasChargeShot = true;
                return true;

            case SkillUpgradeType.GunOverdrive: _superStyle = SuperStyle.Overdrive; return true;
            case SkillUpgradeType.GunDumpShot: _superStyle = SuperStyle.DumpShot; return true;
            case SkillUpgradeType.GunTurret: _superStyle = SuperStyle.Turret; return true;
            case SkillUpgradeType.GunGrenade: _superStyle = SuperStyle.Grenade; return true;

            case SkillUpgradeType.GunFinale: _specialStyle = SpecialStyle.Finale; return true;
            case SkillUpgradeType.GunSniper: _specialStyle = SpecialStyle.Sniper; return true;
            case SkillUpgradeType.GunGatling: _specialStyle = SpecialStyle.Gatling; return true;
            case SkillUpgradeType.GunAirstrike: _specialStyle = SpecialStyle.Airstrike; return true;

            case SkillUpgradeType.GunIncendiary: _hasIncendiary = true; return true;
            case SkillUpgradeType.GunBackstep: _hasBackstep = true; return true;
            case SkillUpgradeType.GunCasingBomb: _hasCasingBomb = true; return true;
            case SkillUpgradeType.GunQuickDraw: _hasQuickDraw = true; return true;
        }
        return false;
    }

    public override bool RemoveUpgrade(SkillUpgradeType type)
    {
        switch (type)
        {
            case SkillUpgradeType.GunExtendedMag:
                _hasExtendedMag = false;
                _magazineSize = _baseMagazineSize;
                _reloadTime = _baseReloadTime;
                FinishReload();
                return true;
            case SkillUpgradeType.GunCritRefund:
                _hasCritRefund = false;
                Player.AddCritRate(-_refundCritBonus);
                return true;
            case SkillUpgradeType.GunHomingShot: _hasHomingShot = false; return true;
            case SkillUpgradeType.GunChargeShot: _hasChargeShot = false; return true;

            case SkillUpgradeType.GunOverdrive:
            case SkillUpgradeType.GunDumpShot:
            case SkillUpgradeType.GunTurret:
            case SkillUpgradeType.GunGrenade:
                _superStyle = SuperStyle.Rapid; return true;

            case SkillUpgradeType.GunFinale:
            case SkillUpgradeType.GunSniper:
            case SkillUpgradeType.GunGatling:
            case SkillUpgradeType.GunAirstrike:
                _specialStyle = SpecialStyle.Dual; return true;

            case SkillUpgradeType.GunIncendiary: _hasIncendiary = false; _incendiaryRounds = 0; return true;
            case SkillUpgradeType.GunBackstep: _hasBackstep = false; return true;
            case SkillUpgradeType.GunCasingBomb: _hasCasingBomb = false; return true;
            case SkillUpgradeType.GunQuickDraw: _hasQuickDraw = false; _quickDrawUntil = 0f; return true;
        }
        return false;
    }

    // ── 기본기 ───────────────────────────────────────────────
    public override bool CanUseBasic
    {
        get
        {
            if (_isGatling) return false; // 개틀링 중에는 기본기 대신 개틀링이 쏜다 (UpdateGatling)
            if (_bullets > 0 && !_isReloading) return true;
            if (!_isReloading) StartReload(); // 비었는데 재장전을 안 하고 있으면 시작
            return false;
        }
    }

    // 공격범위(아티팩트) × 에메랄드: 총알은 굵어지고, 폭발·산탄은 넓어진다
    // 공격속도: 기본기는 PlayerController가 쿨타임에 적용하고, 특수기 속사·필살기 개틀링 간격은 여기서 줄인다
    float FireRateScale => 1f / Mathf.Max(0.1f, Player.AttackSpeed);
    static SKILL SkillOf(AttackType type) => type switch { AttackType.Super => SKILL.SUPER, AttackType.Special => SKILL.SPECIAL, AttackType.Dash => SKILL.SUB, _ => SKILL.MAIN };
    float ShotRadius(SKILL skill) => Mathf.Max(0f, Player.RangeFor(skill) - 1f) * _gemShotRadiusPerRange;
    // 탄이 커진 만큼 궤적도 굵게
    float TracerScale(SKILL skill) => 1f + ShotRadius(skill) * 3f;
    float AirstrikeRadius => _airstrikeRadius * Player.RangeFor(SKILL.SPECIAL);
    float AirstrikeBlastRadius => _airstrikeBlastRadius * Player.RangeFor(SKILL.SPECIAL);

    public override float BasicCooldownScale => _isDual ? _dualCooldownScale : 1f;

    // 차지샷 모으는 중·특수기 속사 중에도 총이 커서를 따라간다
    public override bool KeepAimingWhileAttacking => true;

    public override void StartBasic(Action onDone)
    {
        if (_hasChargeShot)
        {
            _chargeRoutine = StartCoroutine(ChargeRoutine(onDone)); // 놓는 순간 쏜다
            return;
        }
        Fire(false);
        onDone?.Invoke(); // 총은 쏘는 순간 끝 (회피기를 바로 쓸 수 있게)
    }

    // 한 발의 성질 (일반 탄·차지샷·소이탄·퀵 드로우·산탄이 같은 판정 코드를 쓴다)
    struct Shot
    {
        public float rate;         // 공격력의 몇 배
        public bool pierce;        // 길 위의 모든 적을 뚫는지 (아니면 처음 맞은 1명만)
        public bool forceCrit;     // 확정 치명타
        public bool incendiary;    // 맞으면 화상
        public bool heavy;         // 묵직한 한 발 (차지샷·저격): 맞은 자리의 연출이 크다
        public AttackType type;    // 적중 알림 종류 (아티팩트용)
        public bool crystal;       // 다이아 강화의 한 발 (퀵 드로우·탄창 비우기 일격): 맞은 자리에 별빛이 터진다
        public float radius;       // 탄 반지름 (0이면 가는 선 판정)
    }

    // 한 발 쏠 때 소리 (개틀링은 짧고 가벼운 "드륵" 소리)
    void PlayShotSound()
    {
        if (_isGatling) SoundManager.Instance.PlaySFXPitch("SFX/Gen_GatlingShot", UnityEngine.Random.Range(0.95f, 1.05f), 0.55f);
        else SoundManager.Instance.PlaySFXVaried("SFX/Gen_Gunshot", 0.06f, 1f + 0.25f * Mathf.Max(_rapidHeat, _finaleHeat, _overdriveHeat)); // 속사·일제사격은 갈수록 높게
    }

    // 확장 탄창: 탄창을 비워 갈수록 0 → 1 (쌍권총 동안은 총마다 다른 색을 살리려고 0)
    float MagazineHeat => _hasExtendedMag && !_isDual ? 1f - (float)_bullets / MagazineSize : 0f;

    // 지금 쏘는 탄의 빛 색: 유도탄은 초록, 탄 회수는 하얗게, 확장 탄창·일제사격은 갈수록 푸르게, 오버드라이브는 갈수록 초록, 속사는 갈수록 붉게
    Color ShotColor(Color color)
    {
        if (_hasHomingShot) color = Color.Lerp(color, EmeraldColor, 0.7f);
        if (_hasCritRefund) color = Color.Lerp(color, DiamondColor, 0.5f);
        color = Color.Lerp(color, EmeraldColor, _overdriveHeat);
        float blue = Mathf.Max(_finaleHeat, _hasExtendedMag && !_isDual ? 0.4f + 0.6f * MagazineHeat : 0f);
        return Color.Lerp(Color.Lerp(color, SapphireColor, blue), HotTracerColor, _rapidHeat);
    }

    float _rapidHeat;     // 속사로 탄을 쏟아낸 정도 (0 → 1, 속사가 아니면 0). 연출에만 쓴다
    float _overdriveHeat; // 오버드라이브의 무료 구간이 흐른 정도 (무료 탄이 아니면 0). 연출에만 쓴다

    // 보통 탄의 궤적: 속은 하얗고 겉은 빛나게. 속사는 갈수록 굵고 붉게, 확장 탄창은 갈수록 굵고 푸르게, 쌍권총은 총마다 다른 색
    void ShowPlainTracer(SpriteRenderer gun, Vector2 muzzle, Vector2 end, float scale, bool lastBullet)
    {
        Color glow = _isDual || _isFinale ? (gun == _offhandGun ? DualOrangeColor : DualGoldColor) : DefaultTracerColor;
        glow = ShotColor(glow);
        glow.a = 0.4f;
        float width = scale * (1f + 0.6f * _rapidHeat + 0.4f * MagazineHeat + 0.5f * _finaleHeat + 0.6f * _overdriveHeat);
        ShowTracer(muzzle, end, width * 2.6f, glow, 1.5f, withFlash: false);
        ShowTracer(muzzle, end, width, Color.Lerp(DefaultTracerColor, Color.white, 0.5f), 1f);

        if (!lastBullet) return; // 마지막 한 발은 빛줄기가 남는다
        if (_isFinale) _fx.Beam(muzzle, end, 0.5f * scale, 0.5f, SapphireColor);
        else if (_hasExtendedMag && !_isDual) _fx.Beam(muzzle, end, 0.25f * scale, 0.3f, SapphireColor);
    }

    // 소이탄이 지나간 길: 하얀 속 + 주황 빛, 길을 따라 불꽃이 남아 피어오른다
    void ShowFireTracer(Vector2 muzzle, Vector2 end, float scale)
    {
        ShowTracer(muzzle, end, 3f * scale, new Color(IncendiaryTracerColor.r, IncendiaryTracerColor.g, IncendiaryTracerColor.b, 0.45f), 1.6f, withFlash: false);
        ShowTracer(muzzle, end, 1.3f * scale, new Color(1f, 0.85f, 0.6f), 1f);
        const float Gap = 0.45f;
        int count = Mathf.Min(24, Mathf.FloorToInt(Vector2.Distance(muzzle, end) / Gap));
        Vector2 step = (end - muzzle).normalized * Gap;
        for (int i = 1; i <= count; i++) _fx.Flame(muzzle + step * i, 0.1f, 1, 0.28f);
    }

    // 한 발마다: 탄피가 튀고 총구에서 불티와 연기. 탄창의 마지막 한 발은 더 크게
    void ShotFx(SpriteRenderer gun, Vector2 muzzle, Vector2 aim, bool lastBullet)
    {
        if (gun == null) return;
        if (_isGatling) { GatlingShotFx(gun, muzzle, aim); return; } // 개틀링은 너무 많이 쏘므로 가볍게 따로
        Color color = ShotColor(SparkColor);
        _fx.Casings(gun.transform.position, aim);
        _fx.Sparks(muzzle, aim, 24f, lastBullet ? 14 : 5, lastBullet ? 13f : 9f, color);
        _fx.Smoke(muzzle, aim, lastBullet ? 4 : 1);
        _fx.Glow(muzzle, lastBullet ? 1.3f : 0.7f, 0.08f, new Color(color.r, color.g, color.b, 0.6f));
        if (!lastBullet) return;

        float ring = _isFinale ? 1.8f : _hasExtendedMag ? 1.3f : 0.8f;
        _fx.Ring(muzzle, ring, 0.08f, 0.22f, color);
        _fx.BarrelSmoke(() => MuzzleOf(gun), 0.7f);
    }

    // 몸 → 커서 방향 (총구가 커서보다 앞에 있어도 방향이 뒤집히지 않게)
    Vector2 AimDirection()
    {
        Vector2 aim = Utils.GetMousePos() - (Vector2)transform.position;
        if (aim.sqrMagnitude < 0.0001f) aim = Player.Attack.transform.right;
        return aim.normalized;
    }

    /// <summary>
    /// 커서 방향으로 일직선으로 한 발.
    /// 일반 탄: 처음 맞은 적(또는 상자) 1명에게만 / 차지샷·퀵 드로우: 길 위의 모든 적을 관통
    /// </summary>
    /// <param name="free">총알을 쓰지 않는 발 (오버드라이브의 처음 1초, 개틀링)</param>
    /// <param name="spread">좌우로 무작위로 흩어지는 각도 (개틀링)</param>
    /// <param name="rateScale">피해 배율 (개틀링 40%)</param>
    /// <param name="type">
    /// 적중 알림 종류 (아티팩트가 "기본기 적중"으로 셀지). 특수기 속사는 Super, 필살기 개틀링·일제사격은 Special
    /// → 달토끼의 절구·가속의 회중시계 같은 "기본기 적중" 아티팩트가 스킬 자신의 탄으로 쿨타임을 줄이지 않게
    /// </param>
    void Fire(bool charged, bool free = false, float spread = 0f, float rateScale = 1f, AttackType type = AttackType.Basic)
    {
        if (!free && _bullets <= 0) return;
        int used = free ? 0 : (charged ? Mathf.Min(_chargeBulletCost, _bullets) : 1);
        _bullets -= used;

        // 맨 위 탄이 소이탄이면 이번 발은 소이탄 (위에서부터 쓰므로 쓴 만큼 줄어든다)
        bool incendiary = !free && _incendiaryRounds > 0;
        _incendiaryRounds = Mathf.Max(0, _incendiaryRounds - used);

        // 퀵 드로우: 구르기 후 3초 안의 첫 발
        bool quick = _hasQuickDraw && Time.time <= _quickDrawUntil;
        if (quick)
        {
            _quickDrawUntil = 0f;
            ReturnFx(ref _quickDrawFx); // 준비 반짝임 끄기
        }
        UpdateAmmoBar();

        var gun = NextGun();
        Vector2 muzzle = MuzzleOf(gun);
        Vector2 aim = AimDirection();
        if (spread > 0f) aim = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-spread, spread)) * aim;

        var shot = new Shot
        {
            rate = _damageRate * (charged ? _chargeDamageRate : 1f) * rateScale,
            pierce = charged || quick,
            forceCrit = quick,
            incendiary = incendiary,
            heavy = charged,
            crystal = quick,
            type = type,
            radius = ShotRadius(SkillOf(type)),
        };
        float tracerScale = TracerScale(SkillOf(type));
        if (quick) QuickShotFx(muzzle, aim);
        // 기본기 강화(유도탄): 차지샷이 아닌 탄은 커서에 가장 가까운 적을 쫓아가는 빠른 유도탄
        if (_hasHomingShot && !charged)
        {
            LaunchHomingShot(muzzle, aim, shot, quick);
            PlayShotSound();
            if (quick) SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.4f, 0.7f);
            Recoil(gun, 0.08f);
            ShotFx(gun, muzzle, aim, !free && _bullets <= 0);
            if (!free && _bullets <= 0) StartReload();
            return;
        }

        Vector2 end = CastShot(muzzle, aim, _maxRange, shot);

        // 총알 궤적 + 총구 불꽃 + 소리 + 반동
        if (charged)
        {
            ShowTracer(muzzle, end, 2.5f * tracerScale, ChargedTracerColor, 2.5f); // 굵고 오래 남는 금빛
            ChargedShotFx(muzzle, aim, end, tracerScale);
        }
        else if (quick)
        {
            ShowTracer(muzzle, end, 1.8f * tracerScale, QuickDrawTracerColor, 1.3f); // 하얗고 굵게
            CrystalPathFx(muzzle, aim, end, 0.35f * tracerScale, 0.4f);
        }
        else if (incendiary) ShowFireTracer(muzzle, end, tracerScale);
        else if (_isGatling) // 가늘고 짧게 (많이 쏘므로). 오래 쏠수록 하얗게 달아오른다
            ShowTracer(muzzle, end, (0.7f + 0.5f * GatlingHeat) * tracerScale, Color.Lerp(GatlingTracerColor, DiamondColor, GatlingHeat), 0.8f);
        else ShowPlainTracer(gun, muzzle, end, tracerScale, !free && _bullets <= 0);

        if (charged)
        {
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_Gunshot", 0.7f);
            SoundManager.Instance.PlaySFX("SFX/HeavyHit", 0.5f);
        }
        else
        {
            PlayShotSound();
            if (quick) SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.4f, 0.7f); // "팅!"
        }
        Recoil(gun, charged ? 0.18f : 0.08f);
        ShotFx(gun, muzzle, aim, !free && _bullets <= 0);

        if (!free && _bullets <= 0) StartReload();
    }

    /// <summary>한 방향으로 판정만 한다 (궤적·소리는 부르는 쪽에서). 총알이 멈춘 지점을 돌려준다</summary>
    Vector2 CastShot(Vector2 muzzle, Vector2 aim, float range, Shot shot)
    {
        // 가는 길에 닿는 대상 (가까운 순서)
        Vector2 end = muzzle + aim * range; // 아무것도 안 맞으면 사거리 끝까지
        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var hit in HitQuery.TargetsAlongRay(muzzle, aim, range, shot.radius)) // 굵은 탄이면 radius > 0 (공격범위·에메랄드)
        {
            // 적의 몸(EnemyHitbox)에 닿았을 때만 — 적의 공격 콜라이더나 총알은 무시
            if (hit.collider.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = hit.collider.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                HitEnemy(enemy, hit.collider, hit.point, aim, shot);
                if (!shot.pierce) { end = hit.point; break; }
                continue;
            }
            var chest = hit.collider.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy && hitChests.Add(chest))
            {
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * shot.rate)));
                if (!shot.pierce) { end = hit.point; break; }
            }
        }
        return end;
    }

    // ── 기본기 강화: 유도탄 ──────────────────────────────────
    void LaunchHomingShot(Vector2 muzzle, Vector2 aim, Shot shot, bool quick)
    {
        var style = new HomingMissile.Style
        {
            speed = _homingSpeed,
            turnRate = _homingTurnRate,
            lifeTime = 1.5f,
            trailTime = 0.2f,
            trailWidth = (quick ? 0.18f : 0.13f) * TracerScale(SKILL.MAIN),
            bodyColor = shot.incendiary ? new Color(1f, 0.55f, 0.3f) : new Color(0.8f, 1f, 0.88f),
            trailHead = shot.incendiary ? new Color(1f, 0.6f, 0.25f) : (quick ? Color.white : new Color(0.75f, 1f, 0.85f)),
            trailTail = shot.incendiary ? new Color(1f, 0.3f, 0.1f) : EmeraldColor,
        };
        // 커서에 가장 가까운 적을 노린다 (없으면 커서 쪽으로 곧게)
        var target = HomingMissile.FindNearestEnemy(Utils.GetMousePos());
        if (target != null) _fx.LockOn(target, EmeraldColor);
        if (!_isGatling) // 개틀링은 너무 많이 쏘므로 꼬리만
        {
            Color light = shot.incendiary ? FireColor : EmeraldColor;
            style.onFly = pos => HomingFlyFx(pos, light);
            style.onImpact = (pos, dir) => HomingImpactFx(pos, dir, light);
        }
        HomingMissile.Launch(muzzle, aim, target, Player, shot.rate, Resources.Load<Sprite>("UI/AmmoBullet"), EffectMaterial,
                             _gun != null ? _gun.sortingLayerID : 0, style,
                             (enemy, col, point, dir) => HitEnemy(enemy, col, point, dir, shot));

        // 총구 섬광만 (궤적 대신 유도탄 꼬리)
        var flash = VFXManager.Instance.Play("MuzzleFlashVFX", muzzle);
        if (flash != null && flash.TryGetComponent(out MuzzleFlashVFX fx))
        {
            fx.Show(muzzle, aim);
            fx.transform.localScale = Vector3.one;
        }
    }

    // 유도탄이 지나간 길에 빛 알갱이가 남는다 (캐릭터를 바꾼 뒤에도 날아가고 있을 수 있어서 _fx를 확인한다)
    void HomingFlyFx(Vector2 pos, Color color)
    {
        if (_fx != null) _fx.Glow(pos, 0.3f, 0.22f, Alpha(color, 0.5f));
    }

    // 유도탄이 꽂힌 자리: 날아온 쪽으로 튀는 불티 + 퍼지는 고리
    void HomingImpactFx(Vector2 pos, Vector2 dir, Color color)
    {
        if (_fx == null) return;
        _fx.Ring(pos, 0.8f, 0.08f, 0.2f, color);
        _fx.Sparks(pos, -dir, 80f, 9, 10f, color);
        _fx.Glow(pos, 1f, 0.12f, Alpha(color, 0.6f));
    }

    // 지금 맞히는 탄이 정밀 사격(커서가 적 가운데)인지 → 칼끝 일격 판정에 쓰인다 (IsTipHit)
    bool _currentHitPrecise;
    public override bool? IsTipHit => _currentHitPrecise;

    /// <param name="col">맞은 적의 콜라이더 (정밀 사격 판정용)</param>
    /// <param name="point">맞은 위치 (타격 이펙트)</param>
    /// <param name="dir">총알이 날아가던 방향</param>
    void HitEnemy(EnemyBase enemy, Collider2D col, Vector2 point, Vector2 dir, Shot shot)
    {
        // 칼끝 일격(아티팩트): 총잡이는 커서를 적 가운데에 두고 맞히면 확정 치명타
        _currentHitPrecise = IsPreciseHit(col, Utils.GetMousePos());
        bool tipCrit = Player.CheckCritRules(point);
        _currentHitPrecise = false;

        int damage = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(shot.type, shot.forceCrit || tipCrit, out bool isCrit) * shot.rate));
        enemy.DamageTaken(damage, shot.type);
        IngameManager.Instance.Flash(enemy.CharSprite, 0.05f);
        DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);
        VFXManager.Instance.Play("HitSpark", point, Quaternion.LookRotation(dir, Vector3.back));
        if (!_isGatling) // 맞은 자리에서 쏜 쪽으로 불티가 되튄다 (치명타는 더 많이)
        {
            Color color = ShotColor(SparkColor);
            _fx.Sparks(point, -dir, 60f, isCrit ? 14 : 7, isCrit ? 11f : 8f, color);
            _fx.Glow(point, isCrit ? 1.2f : 0.7f, 0.1f, new Color(color.r, color.g, color.b, 0.6f));
        }
        else _fx.Prism(point, -dir, 50f, 2, 8f);

        if (shot.crystal) CrystalHitFx(point, dir);
        if (shot.heavy) // 몸을 꿰뚫고 뒤로 터져 나간다
        {
            _fx.Sparks(point, dir, 30f, 22, 16f, RubyColor);
            _fx.Ring(point, 1.3f, 0.14f, 0.25f, BeamColor);
            _fx.Glow(point, 2f, 0.14f, new Color(1f, 0.9f, 0.7f, 0.8f));
        }

        // 칼끝 일격으로 터진 치명타: 노란 타격 이펙트 + "칭!" (일반 치명타와 구분)
        if (tipCrit)
        {
            VFXManager.Instance.Play("EmpowerHitVFX", enemy.transform.position);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.15f, 0.6f);
        }

        // 강한 한 발(차지샷·퀵 드로우·탄창 비우기 일격 = 관통탄, 확정 치명타)은 파란 번개가 튄다
        if (shot.pierce || shot.forceCrit || tipCrit)
            VFXManager.Instance.Play("CritHitVFX", point);

        // 탄 회수: 치명타가 터지면 1발 돌려받기
        if (isCrit && _hasCritRefund) RefundBullet(point);

        // 소이탄: 화상
        if (shot.incendiary)
        {
            StartBurn(enemy);
            _fx.Flame(point, 0.35f, 10, 0.5f); // 맞은 자리에서 불이 확 붙는다
            _fx.Sparks(point, Vector2.up, 70f, 10, 9f, FireColor);
            _fx.Ring(point, 0.8f, 0.09f, 0.2f, FireColor);
        }

        // 열상(탄피 폭탄)인 적이 기본기에 맞으면 추가 피해
        if (shot.type == AttackType.Basic) HitBleeding(enemy, point, damage);

        Player.NotifyAttackHit(enemy, shot.type);
    }

    // ── 회피기 강화: 탄피 폭탄의 열상 ────────────────────────
    // 열상에 걸린다: 지속 피해 (EnemyDebuffs가 처리) + 붉게 베인 자국
    void StartBleed(EnemyBase enemy)
    {
        if (enemy == null || enemy.IsDead) return;
        int tick = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(AttackType.Dash) * _bleedRatePerSecond * 0.25f)); // 한 틱 피해 (EnemyDebuffs의 틱 간격)
        enemy.Debuffs.ApplyBleed(_bleedDuration, tick, AttackType.Dash);
        for (int i = -1; i <= 1; i++) CutMark((Vector2)enemy.transform.position + Vector2.right * (i * 0.3f), 1.3f, 0.35f);
    }

    // 방금 맞은 한 발(hitDamage)과 별개로 한 번 더 들어가는 피해 (작은 토끼 친구처럼 숫자도 따로 뜬다)
    void HitBleeding(EnemyBase enemy, Vector2 point, int hitDamage)
    {
        if (enemy.IsDead || !enemy.Debuffs.Has(EnemyDebuffs.Kind.Bleed)) return;
        int bonus = Mathf.Max(1, Mathf.RoundToInt(hitDamage * _bleedBonusRate));
        enemy.DamageTaken(bonus, AttackType.Dash); // 탄피 폭탄은 회피기 강화
        DamageTextManager.Instance.ShowColored(bonus, EnemyDebuffs.BleedTextColor, 0.8f, enemy.transform.position + Vector3.up * 0.8f);
        CutMark(point, 0.9f, 0.18f);
    }

    // 비스듬히 베인 붉은 자국
    void CutMark(Vector2 center, float length, float life)
    {
        Vector2 half = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(50f, 70f)) * Vector2.right * (length * 0.5f);
        _fx.Beam(center - half, center + half, 0.14f, life, RubyColor);
    }

    // ── 회피기 강화: 특수탄 장전 (소이탄 화상) ───────────────
    // 적마다 화상이 끝나는 시각 (다시 맞으면 이 시각만 뒤로 미룬다)
    readonly Dictionary<EnemyBase, float> _burnUntil = new();

    void StartBurn(EnemyBase enemy)
    {
        // 겹치지 않는다. 이미 타고 있으면 남은 시간만 다시 2초로 늘리고, 피해가 들어가는 박자는 끊지 않는다
        // (예전엔 처음부터 다시 시작해서, 0.5초보다 빨리 연달아 맞으면 화상 피해가 한 번도 안 들어갔다)
        _burnUntil[enemy] = Time.time + _burnDuration;
        if (_burns.TryGetValue(enemy, out var running) && running != null) return;
        _burns[enemy] = StartCoroutine(BurnRoutine(enemy));
    }

    IEnumerator BurnRoutine(EnemyBase enemy)
    {
        float tickRate = _burnRatePerSecond * _burnTickInterval; // 한 번에 5% (0.25초 × 초당 20%)
        while (true)
        {
            yield return new WaitForSeconds(_burnTickInterval);
            if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) break;
            if (!_burnUntil.TryGetValue(enemy, out float until) || Time.time > until + 0.01f) break; // 시간이 다 됨

            int damage = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(AttackType.Dash) * tickRate));
            enemy.DamageTaken(damage, AttackType.Dash); // 소이탄은 회피기 강화
            DamageTextManager.Instance.Show(damage, false, enemy.transform.position);

            // 작은 불꽃이 화르륵
            Vector2 p = (Vector2)enemy.transform.position + UnityEngine.Random.insideUnitCircle * 0.3f;
            VFXManager.Instance.Play("BurnVFX", p);
            _fx.Flame(enemy.transform.position, 0.45f, 5, 0.38f); // 몸 여기저기서 타오른다
        }
        // 파괴된 적이어도 목록에서는 지운다 (남은 기록이 쌓이지 않게)
        _burns.Remove(enemy);
        _burnUntil.Remove(enemy);
    }

    // ── 회피기 강화: 백스텝 산탄 · 탄피 폭탄 · 퀵 드로우 ─────
    public override bool DashAwayFromCursor => _hasBackstep;

    Vector2 _lastGhostPos; // 구르기 잔상을 마지막으로 남긴 자리

    public override void OnDashMoving()
    {
        const float GhostGap = 0.8f;
        if (Vector2.Distance(_lastGhostPos, transform.position) < GhostGap) return;
        _lastGhostPos = transform.position;
        _fx.Afterimage(DashGhostColor(0.45f));
    }

    // 구르기 잔상의 색 (백스텝 산탄이면 초록)
    Color DashGhostColor(float alpha) => Alpha(_hasBackstep ? EmeraldColor : new Color(1f, 0.8f, 0.5f), alpha);

    public override void OnDashStarted(Vector2 startPos)
    {
        // 구르며 재장전: 쓴 만큼의 빈 탄피가 우수수 떨어진다
        _lastGhostPos = startPos;
        _fx.Afterimage(DashGhostColor(0.6f));
        _fx.Casings(startPos, Vector2.zero, Mathf.Min(MagazineSize - _bullets, 12));

        if (_hasBackstep) FireBuckshot();
        if (_hasCasingBomb) _thrownRoutines.Add(StartCoroutine(CasingBombRoutine(startPos)));
    }

    // 커서 쪽으로 부채꼴 산탄 (총알은 쓰지 않는다)
    void FireBuckshot()
    {
        Vector2 muzzle = MuzzleOf(_gun);
        Vector2 aim = AimDirection();
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        var shot = new Shot { rate = _pelletDamageRate, type = AttackType.Dash };

        for (int i = 0; i < _pelletCount; i++)
        {
            float t = _pelletCount > 1 ? (float)i / (_pelletCount - 1) : 0.5f;
            float angle = (baseAngle + Mathf.Lerp(-_pelletSpread * 0.5f, _pelletSpread * 0.5f, t)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float range = _pelletRange * Player.RangeFor(SKILL.SUB);
            Vector2 end = CastShot(muzzle, dir, range, shot);
            ShowTracer(muzzle, end, 3f, Alpha(EmeraldColor, 0.45f), 1.8f, i == _pelletCount / 2); // 섬광은 가운데 한 번만
            ShowTracer(muzzle, end, 1.1f, new Color(0.9f, 1f, 0.93f), 1.2f, withFlash: false);
            if (Vector2.Distance(muzzle, end) < range - 0.05f) _fx.Ring(end, 0.7f, 0.08f, 0.2f, EmeraldColor); // 무언가에 맞았다
            _fx.Sparks(end, dir, 70f, 5, 7f, EmeraldColor);
        }
        BuckshotFx(muzzle, aim);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Gunshot", 0.6f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Gunshot", 0.8f, 0.7f);
        Recoil(_gun, 0.2f);
    }

    // 산탄의 총구: 부채꼴로 불티와 연기가 터져 나오고, 그 반동으로 몸이 밀려나는 느낌
    void BuckshotFx(Vector2 muzzle, Vector2 aim)
    {
        float cone = _pelletSpread * 0.6f;
        _fx.Glow(muzzle, 2f, 0.12f, new Color(0.85f, 1f, 0.9f, 0.8f));
        _fx.Ring(muzzle, 1.5f, 0.12f, 0.25f, EmeraldColor);
        _fx.Sparks(muzzle, aim, cone, 24, 15f, EmeraldColor);
        _fx.Sparks(muzzle, aim, cone, 10, 11f, SparkColor);
        for (int i = -1; i <= 1; i++)
            _fx.Smoke(muzzle, Quaternion.Euler(0f, 0f, cone * i) * aim * 2f, 3, 0.5f);
        IngameManager.Instance.ShakeCamera(0.1f, 0.1f);
    }

    // 출발 자리에 탄피 꾸러미를 떨어뜨리고, 1초 뒤 터진다
    IEnumerator CasingBombRoutine(Vector2 pos)
    {
        var go = new GameObject("CasingBomb");
        _thrownObjects.Add(go);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Resources.Load<Sprite>("UI/AmmoBullet");
        if (_gun != null)
        {
            sr.sharedMaterial = _gun.sharedMaterial;
            sr.sortingLayerID = _gun.sortingLayerID;
        }
        sr.sortingOrder = 2;
        sr.color = new Color(0.95f, 0.75f, 0.35f);
        const float BombScale = 1.6f;
        go.transform.localScale = Vector3.one * BombScale;

        // 터질 범위 (수류탄과 같은 하늘색 점선 고리)
        float radius = _bombRadius * Player.RangeFor(SKILL.SUB);
        var ring = MakeAreaSprite("CasingBombRing", Resources.Load<Sprite>("UI/GrenadeRing"), pos, sr.sortingLayerID, 1, GrenadeAreaColor(0.6f), radius);
        if (ring != null) _thrownObjects.Add(ring.gameObject);
        go.transform.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 0.8f, 0.5f); // 탄피 떨어지는 "팅"

        // 깜빡이며 점점 빨라지고, 도화선처럼 불티가 튀다가 터지기 직전에 부풀어 오른다
        const float SwellTime = 0.2f;
        float t = 0f, nextSpark = 0f;
        while (t < _bombDelay)
        {
            t += Time.deltaTime;
            if (t >= nextSpark)
            {
                nextSpark = t + 0.07f;
                _fx.Sparks(pos, Vector2.up, 50f, 1 + Mathf.RoundToInt(3f * t / _bombDelay), 5f, SparkColor);
            }
            float swell = Mathf.Clamp01((t - (_bombDelay - SwellTime)) / SwellTime);
            go.transform.localScale = Vector3.one * (BombScale * (1f + 0.8f * swell));
            if (ring != null) ring.transform.Rotate(0f, 0f, -120f * Time.deltaTime);
            float blink = Mathf.Lerp(6f, 22f, t / _bombDelay);
            sr.color = Mathf.Sin(t * blink) > 0f ? new Color(1f, 0.4f, 0.2f) : new Color(0.95f, 0.75f, 0.35f);
            yield return null;
        }
        Destroy(go);
        if (ring != null) Destroy(ring.gameObject);

        // 펑! (탄피가 파편처럼 사방으로)
        VFXManager.Instance.Play("ExplosionSmallVFX", pos);
        _fx.Blast(pos, radius, BeamColor, 16);
        _fx.Sparks(pos, Vector2.up, 180f, 14, 14f, RubyColor);
        IngameManager.Instance.ShakeCamera(0.12f, 0.12f);
        SoundManager.Instance.PlaySFX("SFX/AreaDamage", 0.7f);
        var hitEnemies = new HashSet<EnemyBase>();
        foreach (var col in HitQuery.TargetsInCircle(pos, radius))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                int damage = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(AttackType.Dash, out bool isCrit) * _bombDamageRate));
                enemy.DamageTaken(damage, AttackType.Dash);
                IngameManager.Instance.Flash(enemy.CharSprite, 0.08f);
                DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);
                StartBleed(enemy);
                Player.NotifyAttackHit(enemy, AttackType.Dash);
                continue;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy)
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * _bombDamageRate)));
        }
    }

    // 쏜 순간 커서가 맞은 적 피격 원의 가운데 쪽에 있었는지 (적을 정확히 조준했는지)
    bool IsPreciseHit(Collider2D col, Vector2 cursor)
    {
        if (col is not CircleCollider2D circle) return false;
        Vector2 center = circle.transform.TransformPoint(circle.offset);
        Vector3 s = circle.transform.lossyScale;
        float radius = circle.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
        return Vector2.Distance(cursor, center) <= radius * _precisionRadiusRate;
    }

    /// <param name="hitPoint">치명타가 터진 자리 (여기서 빛이 총으로 돌아온다)</param>
    void RefundBullet(Vector2 hitPoint)
    {
        if (_bullets >= MagazineSize) return;
        _bullets++; // 총알은 바로 들어온다. 날아오는 빛은 연출일 뿐
        UpdateAmmoBar();
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 1.8f, 0.45f); // 짧고 높은 "찰칵"
        if (_gun == null) return;

        // 적 탄환으로 착각하지 않게 아주 빠르게 돌아온다
        const float ReturnTime = 0.22f;
        _fx.Shine(hitPoint, 0.8f, 0.2f, DiamondColor);
        _fx.Prism(hitPoint, Vector2.up, 180f, 8, 8f);
        _fx.FlyTo(hitPoint, () => _gun.transform.position, ReturnTime, Alpha(DiamondColor, 0.7f), () =>
        {
            _fx.Ring(_gun.transform.position, 0.5f, 0.06f, 0.16f, DiamondColor);
            _fx.Prism(_gun.transform.position, Vector2.up, 180f, 4, 4f);
        });
    }

    // ── 다이아 강화의 한 발 (퀵 드로우·탄창 비우기 일격) ─────
    // 지나간 길: 하얀 빛줄기가 남고, 길을 따라 무지갯빛 조각이 흩어진다
    void CrystalPathFx(Vector2 muzzle, Vector2 aim, Vector2 end, float width, float life)
    {
        _fx.Beam(muzzle, end, width, life, DiamondColor);
        int count = Mathf.Min(14, Mathf.FloorToInt(Vector2.Distance(muzzle, end))); // 화면 밖까지 뿌리지 않는다
        for (int i = 1; i <= count; i++) _fx.Prism(muzzle + aim * i, aim, 110f, 2, 4f);
    }

    // 맞은 자리: 별빛이 번쩍이고 조각이 몸 뒤로 뚫고 나간다
    void CrystalHitFx(Vector2 point, Vector2 dir)
    {
        _fx.Shine(point, 1.7f, 0.3f, DiamondColor);
        _fx.Ring(point, 1.1f, 0.1f, 0.24f, DiamondColor);
        _fx.Prism(point, dir, 35f, 18, 15f);
    }

    // 퀵 드로우의 총구
    void QuickShotFx(Vector2 muzzle, Vector2 aim)
    {
        _fx.Shine(muzzle, 1.2f, 0.2f, DiamondColor);
        _fx.Ring(muzzle, 1.2f, 0.1f, 0.22f, DiamondColor);
        _fx.Prism(muzzle, aim, 30f, 16, 14f);
    }

    float _nextGlint;

    // 퀵 드로우가 준비된 동안 매 프레임: 총구에서 조각이 반짝인다. 시간이 얼마 안 남을수록 잦아진다
    void QuickReadyFx()
    {
        if (Time.time >= _quickDrawUntil || Time.time < _nextGlint || _isGatling || _gun == null) return;
        float left = (_quickDrawUntil - Time.time) / _quickDrawWindow;
        _nextGlint = Time.time + Mathf.Lerp(0.08f, 0.3f, left);
        _fx.Prism(MuzzleOf(_gun), Vector2.up, 180f, 2, 3.5f);
        _fx.Glow(MuzzleOf(_gun), 0.55f, 0.15f, Alpha(DiamondColor, 0.6f));
    }

    // 총의 원래 자리 (반동 후 돌아올 위치, Awake에서 저장)
    Vector3 _gunRestPos;
    Vector3 _offhandRestPos;
    bool _offhandTurn; // 쌍권총일 때 이번 발은 두 번째 총 차례인지

    // 이번에 쏠 총: 평소엔 손에 든 총, 쌍권총일 때는 두 총이 번갈아 쏜다
    SpriteRenderer NextGun()
    {
        if (!(_isDual || _isFinale) || _offhandGun == null) return _gun;
        _offhandTurn = !_offhandTurn;
        return _offhandTurn ? _offhandGun : _gun;
    }

    // ── 총의 움직임 (반동·돌리기). 총마다 한 번에 하나만 → 새 동작이 앞 동작을 끊는다
    Coroutine _gunMotion, _offhandMotion;

    void PlayGunMotion(SpriteRenderer gun, Func<Transform, Vector3, IEnumerator> motion)
    {
        if (gun == null) return;
        bool offhand = gun == _offhandGun;
        ref Coroutine running = ref (offhand ? ref _offhandMotion : ref _gunMotion);
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(motion(gun.transform, offhand ? _offhandRestPos : _gunRestPos));
    }

    void Recoil(SpriteRenderer gun, float kick) => PlayGunMotion(gun, (t, rest) => RecoilRoutine(t, rest, kick));
    void Twirl(SpriteRenderer gun) => PlayGunMotion(gun, TwirlRoutine);

    // 위쪽이 어느 회전 방향인지 (왼쪽을 볼 때는 총 그림이 위아래로 뒤집혀 있다)
    float GunUpSide => Player.Attack.transform.right.x < 0f ? -1f : 1f;

    // 뒤로 밀리며 총구가 들렸다가 부드럽게 돌아오는 반동
    IEnumerator RecoilRoutine(Transform gun, Vector3 rest, float kick)
    {
        const float Duration = 0.13f, AnglePerKick = 220f;
        for (float t = 0f; t < Duration; t += Time.deltaTime)
        {
            float k = 1f - t / Duration;
            k *= k;
            gun.localPosition = rest - Vector3.right * (kick * k);
            gun.localRotation = Quaternion.Euler(0f, 0f, kick * AnglePerKick * k * GunUpSide);
            yield return null;
        }
        RestGun(gun, rest);
    }

    // 손가락에 걸고 한 바퀴 빙글 (장전 끝, 쌍권총 시작)
    IEnumerator TwirlRoutine(Transform gun, Vector3 rest)
    {
        const float Duration = 0.28f;
        gun.localPosition = rest;
        for (float t = 0f; t < Duration; t += Time.deltaTime)
        {
            float k = 1f - t / Duration;
            gun.localRotation = Quaternion.Euler(0f, 0f, 360f * k * k * -GunUpSide);
            yield return null;
        }
        RestGun(gun, rest);
    }

    static void RestGun(Transform gun, Vector3 rest)
    {
        gun.localPosition = rest;
        gun.localRotation = Quaternion.identity;
    }

    // 하던 동작을 멈추고 두 총을 원래 자리로 (노드 이동·재시작)
    void ResetGuns()
    {
        if (_gunMotion != null) StopCoroutine(_gunMotion);
        if (_offhandMotion != null) StopCoroutine(_offhandMotion);
        _gunMotion = _offhandMotion = null;
        if (_gun != null) RestGun(_gun.transform, _gunRestPos);
        if (_offhandGun != null) RestGun(_offhandGun.transform, _offhandRestPos);
    }

    Vector2 MuzzleOf(SpriteRenderer gun) => gun != null
        ? (Vector2)gun.transform.position + (Vector2)Player.Attack.transform.right * (_isGatling ? _gatlingMuzzleOffset : _muzzleOffset)
        : (Vector2)transform.position;

    /// <param name="thickness">궤적 굵기 배율 (2 이상이면 총구 섬광도 크게)</param>
    /// <param name="color">궤적 색 (null이면 기본 색)</param>
    /// <param name="fade">궤적이 남는 시간 배율</param>
    /// <param name="withFlash">총구 섬광을 낼지 (산탄은 가운데 한 발만)</param>
    void ShowTracer(Vector2 from, Vector2 to, float thickness, Color? color, float fade, bool withFlash = true)
    {
        var vfx = VFXManager.Instance.Play("BulletTracerVFX", from);
        if (vfx != null && vfx.TryGetComponent(out TracerVFX tracer))
        {
            if (color.HasValue || !Mathf.Approximately(thickness, 1f) || !Mathf.Approximately(fade, 1f))
                tracer.Show(from, to, thickness, color ?? DefaultTracerColor, fade);
            else
                tracer.Show(from, to);
        }
        if (!withFlash) return;

        // 총구 섬광 (짧게 번쩍하고 사라지는 총 전용 이펙트)
        var flash = VFXManager.Instance.Play("MuzzleFlashVFX", from);
        if (flash != null && flash.TryGetComponent(out MuzzleFlashVFX muzzleFlash))
        {
            muzzleFlash.Show(from, to - from);
            muzzleFlash.transform.localScale = Vector3.one * (thickness >= 2f ? 1.8f : 1f);
        }
    }

    // ── 기본기 강화: 차지샷 ──────────────────────────────────
    Coroutine _chargeRoutine;
    PooledVFX _chargeGlow;     // 모으는 동안 총에서 빛남
    PooledVFX _chargeReadyFx;  // 다 모였을 때 총구에서 반짝임 (반복 재생 이펙트 → 쏘는 순간 직접 지운다)

    // 총구에 붙어서 따라다니는 반짝임 (다 모임·퀵 드로우 준비)
    PooledVFX PlayMuzzleShine() => _gun != null
        ? VFXManager.Instance.PlayAttached("GaugeReadyVFX", _gun.transform, Vector3.right * _muzzleOffset)
        : null;

    // 반복 재생 이펙트는 풀로 돌아가기 전까지(3초) 계속 보이므로 끝낼 때 바로 돌려보낸다
    static void ReturnFx(ref PooledVFX fx)
    {
        if (fx != null && fx.gameObject.activeSelf) fx.ReturnNow();
        fx = null;
    }

    // 누르고 있는 동안 모으고, 놓는 순간 쏜다.
    // 짧게 누르면(탭) 그냥 한 발, 다 모은 뒤 놓으면 관통 저격탄. 모으는 중 구르기를 누르면 취소.
    IEnumerator ChargeRoutine(Action onDone)
    {
        float held = 0f;
        bool charging = false, full = false;
        int loaded = 1; // 모은 총알 수 (다 모을 때까지 한 발씩 "틱")

        while (Player.IsAttackKeyHeld && !Player.IsGameOver)
        {
            if (Player.IsDashKeyHeld) // 구르기로 취소 (총알은 쓰지 않는다)
            {
                StopChargeEffects();
                _chargeRoutine = null;
                onDone?.Invoke();
                yield break;
            }

            held += Time.deltaTime;
            if (!charging && held >= _chargeStartDelay)
            {
                charging = true;
                Player.SetMoveSpeedRate(_chargeMoveRate);
                if (_gun != null) _chargeGlow = VFXManager.Instance.PlayAttached("GunChargeOrbVFX", _gun.transform, Vector3.right * _muzzleOffset);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.9f, 0.6f);
            }
            if (charging)
            {
                float p = Mathf.Clamp01((held - _chargeStartDelay) / _chargeTime);
                ChargingFx(p);
                if (loaded < _chargeBulletCost && p >= (float)loaded / _chargeBulletCost && p < 1f)
                {
                    loaded++;
                    ChargeStepFx(false);
                    SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.9f + 0.12f * loaded, 0.5f);
                }
            }
            if (charging && !full && held >= _chargeStartDelay + _chargeTime)
            {
                full = true;
                ChargeStepFx(true);
                _chargeReadyFx = PlayMuzzleShine();
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 1.4f);
                StartCoroutine(FullChargeFlash());
            }
            yield return null;
        }

        StopChargeEffects();
        _chargeRoutine = null;
        if (!Player.IsGameOver)
            Fire(full && _bullets >= _chargeBulletCost); // 덜 모였거나 총알이 모자라면 일반 탄
        onDone?.Invoke();
    }

    // 모으는 동안 매 프레임: 총구로 빛이 빨려 들고, 조준선이 또렷해지고, 총이 떨린다 (p: 모은 정도 0~1)
    void ChargingFx(float p)
    {
        if (_gun == null) return;
        Vector2 muzzle = MuzzleOf(_gun);
        bool full = p >= 1f;
        if (Time.time >= _nextGather)
        {
            _nextGather = Time.time + Mathf.Lerp(0.1f, 0.04f, p);
            _fx.Gather(muzzle, Mathf.Lerp(0.7f, 1.2f, p), 2, full ? RubyColor : BeamColor);
        }
        _fx.SetAimLine(muzzle, muzzle + AimDirection() * _maxRange, Mathf.Lerp(0.02f, 0.06f, p),
                       new Color(BeamColor.r, BeamColor.g, BeamColor.b, Mathf.Lerp(0.15f, 0.6f, p)), 0f);
        _gun.transform.localPosition = _gunRestPos + (Vector3)(UnityEngine.Random.insideUnitCircle * (0.025f * p));
    }
    float _nextGather;

    // 총알이 한 발씩 모일 때마다 / 다 모였을 때
    void ChargeStepFx(bool full)
    {
        if (_gun == null) return;
        Vector2 muzzle = MuzzleOf(_gun);
        _fx.Ring(muzzle, full ? 1.4f : 0.6f, full ? 0.12f : 0.06f, 0.22f, BeamColor);
        if (full) _fx.Sparks(muzzle, Vector2.up, 180f, 16, 9f, RubyColor);
    }

    // 다 모은 한 발: 굵은 빛줄기가 남고, 지나간 길에 충격파와 불티가 터진다
    void ChargedShotFx(Vector2 muzzle, Vector2 aim, Vector2 end, float scale)
    {
        _fx.Beam(muzzle, end, 0.45f * scale, 0.45f, BeamColor);
        for (int i = 0; i < 3; i++)
            _fx.Ring(muzzle + aim * (1.2f + i * 2.4f), 1.1f - i * 0.25f, 0.09f, 0.25f + i * 0.06f, BeamColor);
        for (int i = 1; i <= 12; i++)
            _fx.Sparks(muzzle + aim * i, aim, 90f, 2, 5f, i % 2 == 0 ? RubyColor : SparkColor);
        _fx.Sparks(muzzle, aim, 35f, 20, 15f, RubyColor);
        _fx.Smoke(muzzle, aim * 1.5f, 7, 0.5f);
        _fx.Glow(muzzle, 2.2f, 0.12f, new Color(1f, 0.9f, 0.7f, 0.8f));
        _fx.BarrelSmoke(() => MuzzleOf(_gun), 0.9f);
        IngameManager.Instance.ShakeCamera(0.15f, 0.15f);
    }

    // 다 모였을 때 몸이 한 번 하얗게 번쩍
    IEnumerator FullChargeFlash()
    {
        Player.SetFlash(0.6f);
        yield return new WaitForSeconds(0.08f);
        Player.SetFlash(0f);
    }

    void StopChargeEffects()
    {
        Player.SetMoveSpeedRate(1f);
        Player.SetFlash(0f);
        _fx.HideAimLine();
        if (_gun != null) _gun.transform.localPosition = _gunRestPos; // 떨리던 총을 제자리로
        ReturnFx(ref _chargeGlow);
        ReturnFx(ref _chargeReadyFx);
    }

    void CancelCharge()
    {
        if (_chargeRoutine == null) return;
        StopCoroutine(_chargeRoutine);
        _chargeRoutine = null;
        StopChargeEffects();
    }

    // ── 재장전 ───────────────────────────────────────────────
    void StartReload()
    {
        if (_isReloading) return;
        _reloadRoutine = StartCoroutine(ReloadRoutine());
    }

    IEnumerator ReloadRoutine()
    {
        _isReloading = true;
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 1f, 0.8f);
        if (_gun != null) _fx.Magazine(_gun.transform.position, _hasExtendedMag); // 빈 탄창을 떨어뜨린다
        float t = 0f;
        int loaded = 0;
        while (t < _reloadTime)
        {
            t += Time.deltaTime;
            // 확장 탄창: 총알이 한 발씩 채워질 때마다 총으로 푸른 빛이 빨려 든다
            if (_hasExtendedMag && _gun != null && t / _reloadTime * MagazineSize >= loaded + 1 && loaded + 1 < MagazineSize)
            {
                loaded++;
                _fx.Gather(_gun.transform.position, 0.7f, 3, SapphireColor);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.2f + 0.5f * t / _reloadTime, 0.12f);
            }
            if (_ammoBar != null) _ammoBar.Set(_bullets, MagazineSize, t / _reloadTime); // 아래에서부터 차오름
            yield return null;
        }
        FinishReload();
        ReloadDoneFx();
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 1.5f, 0.45f); // 다 됐다는 "철컥"
    }

    // 장전이 끝났다: 총을 한 바퀴 돌리고 총구가 반짝
    void ReloadDoneFx()
    {
        if (_gun == null || _isGatling) return;
        Twirl(_gun);
        if (_isDual) Twirl(_offhandGun);
        _fx.Glow(MuzzleOf(_gun), 0.9f, 0.2f, new Color(1f, 0.95f, 0.75f, 0.8f));
        if (!_hasExtendedMag) return;
        _fx.Ring(_gun.transform.position, 1.1f, 0.09f, 0.25f, SapphireColor);
        _fx.Sparks(_gun.transform.position, Vector2.up, 180f, 10, 7f, SapphireColor);
    }

    // 즉시 가득 채움 (회피기, 쌍권총 시작, 노드 재시작)
    void FinishReload()
    {
        if (_reloadRoutine != null) StopCoroutine(_reloadRoutine);
        _reloadRoutine = null;
        _isReloading = false;
        _bullets = MagazineSize;
        _incendiaryRounds = 0; // 새 탄창 (소이탄은 구르기로 장전할 때만 다시 들어간다)
        UpdateAmmoBar();
    }

    public override void OnDashFinished()
    {
        bool wasNotFull = _bullets < MagazineSize || _isReloading;
        FinishReload();
        if (wasNotFull)
        {
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 1.25f, 0.8f); // 구르며 철컥
            ReloadDoneFx();
        }
        _fx.Smoke((Vector2)transform.position + Vector2.down * 0.5f, Vector2.left, 3); // 일어서며 양옆으로 먼지
        _fx.Smoke((Vector2)transform.position + Vector2.down * 0.5f, Vector2.right, 3);

        // 특수탄 장전: 맨 위 3발이 소이탄
        if (_hasIncendiary) LoadIncendiary();

        // 퀵 드로우: 3초 안의 첫 발 준비 (총구에서 반짝)
        if (_hasQuickDraw)
        {
            _quickDrawUntil = Time.time + _quickDrawWindow;
            // 준비된 동안 총구가 반짝이며 따라다님 → 쏘거나 시간이 지나면 꺼진다
            ReturnFx(ref _quickDrawFx);
            _quickDrawFx = PlayMuzzleShine();
            if (_gun != null)
            {
                VFXManager.Instance.Play("PowerBurstVFX", MuzzleOf(_gun)); // 힘이 솟는 빛 (사방으로 퍼지는 빛줄기)
                _fx.Shine(MuzzleOf(_gun), 1f, 0.25f, DiamondColor);
                _fx.Gather(MuzzleOf(_gun), 1.1f, 10, DiamondColor);
            }
            if (_quickDrawExpire != null) StopCoroutine(_quickDrawExpire);
            _quickDrawExpire = StartCoroutine(QuickDrawExpireRoutine());
        }
    }

    // 맨 위 몇 발을 소이탄으로 바꾼다: 총에 불이 확 붙고, 다 쏠 때까지 총구가 타오른다 (EmberGunFx)
    void LoadIncendiary()
    {
        _incendiaryRounds = Mathf.Min(_incendiaryCount, _bullets);
        UpdateAmmoBar();
        if (_gun == null) return;
        Vector2 muzzle = MuzzleOf(_gun);
        _fx.Flame(muzzle, 0.25f, 14, 0.45f);
        _fx.Sparks(muzzle, Vector2.up, 60f, 14, 9f, FireColor);
        _fx.Ring(transform.position, 1.4f, 0.1f, 0.28f, FireColor);
    }

    float _nextEmber;

    // 소이탄이 남아 있는 동안 매 프레임: 남은 발수가 많을수록 총구의 불이 크다
    void EmberGunFx()
    {
        if (_incendiaryRounds <= 0 || _isGatling || _gun == null || Time.time < _nextEmber) return;
        _nextEmber = Time.time + 0.05f;
        float left = Mathf.Clamp01((float)_incendiaryRounds / _incendiaryCount);
        _fx.Flame(MuzzleOf(_gun), 0.06f, 1, Mathf.Lerp(0.18f, 0.34f, left));
    }

    PooledVFX _quickDrawFx;
    Coroutine _quickDrawExpire;

    // 퀵 드로우 시간이 지나도록 쏘지 않았으면 반짝임 끄기
    IEnumerator QuickDrawExpireRoutine()
    {
        yield return new WaitForSeconds(_quickDrawWindow);
        _quickDrawExpire = null;
        if (Time.time >= _quickDrawUntil - 0.05f) ReturnFx(ref _quickDrawFx);
    }

    // 스킬칸 옆 탄환 줄 갱신 (재장전 중 진행도는 ReloadRoutine이 매 프레임 갱신)
    void UpdateAmmoBar()
    {
        if (_ammoBar != null) _ammoBar.Set(_bullets, MagazineSize, _isReloading ? 0f : -1f, _incendiaryRounds);
    }

    // ── 특수기 ───────────────────────────────────────────────
    // 기본: 속사 / 강화: 오버드라이브(속사 + 처음 1초 무료), 탄창 비우기 일격, 포탑, 수류탄
    public override bool CanUseSuper => !_isGatling && _superStyle switch // 개틀링 중에는 특수기 사용 불가
    {
        SuperStyle.Overdrive => true,                                // 탄이 없거나 재장전 중이어도 (처음 1초는 무료)
        SuperStyle.Turret or SuperStyle.Grenade => true,             // 총알과 상관없음
        _ => _bullets > 0 && !_isReloading,                          // 속사, 탄창 비우기 일격
    };

    public override IEnumerator SuperRoutine() => _superStyle switch
    {
        SuperStyle.Overdrive => RapidRoutine(true),
        SuperStyle.DumpShot => DumpShotRoutine(),
        SuperStyle.Turret => TurretRoutine(),
        SuperStyle.Grenade => GrenadeRoutine(),
        _ => RapidRoutine(false),
    };

    float RapidInterval => _rapidInterval * (_isDual ? _dualRapidScale : 1f) * FireRateScale;

    PooledVFX _overdriveFx;

    /// <summary>
    /// 속사: 남은 총알을 빠르게 전부 쏜다.
    /// 오버드라이브면 처음 1초는 총알을 쓰지 않고 쏘고, 그 뒤로는 원래 속사처럼 남은 총알을 다 쓸 때까지 쏜다.
    /// </summary>
    IEnumerator RapidRoutine(bool overdrive)
    {
        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();

        float freeUntil = 0f;
        if (overdrive)
        {
            freeUntil = Time.time + _overdriveFreeTime;
            CancelReload(); // 재장전 중이었다면 멈추고 바로 쏜다 (무료 구간이 끝난 뒤 탄이 없으면 다시 재장전)
            if (_gun != null) _overdriveFx = VFXManager.Instance.PlayAttached("GunChargeOrbVFX", _gun.transform, Vector3.right * _muzzleOffset);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 1.3f);
            VFXManager.Instance.Play("PowerBurstVFX", transform.position); // 힘이 솟는 빛 (사방으로 퍼지는 빛줄기)
            _overdriveAura = StartCoroutine(OverdriveAuraRoutine());
        }

        // 발밑에서 충격파와 함께 시작 → 쏠수록 달아오르다가 마지막 한 발은 크게
        _fx.Ring(transform.position, 1.6f, 0.1f, 0.25f, HotTracerColor);
        int startBullets = Mathf.Max(1, _bullets);

        while (!Player.IsGameOver)
        {
            bool free = Time.time < freeUntil;
            if (!free)
            {
                ReturnFx(ref _overdriveFx); // 무료 구간 끝 → 총구 빛 끄기
                if (_bullets <= 0) break;
            }
            _rapidHeat = free ? 0f : Mathf.Clamp01(1f - (_bullets - 1f) / startBullets); // 마지막 한 발이 1
            _overdriveHeat = free ? Mathf.Lerp(1f, 0.5f, (freeUntil - Time.time) / _overdriveFreeTime) : 0f;
            Fire(false, free, type: AttackType.Super); // 특수기 적중으로 알림
            _rapidHeat = _overdriveHeat = 0f;
            if (!free && _bullets <= 0) IngameManager.Instance.ShakeCamera(0.12f, 0.08f);
            yield return new WaitForSeconds(RapidInterval);
        }

        ReturnFx(ref _overdriveFx);
        if (_bullets <= 0) StartReload();
        Player.EndAttack();
    }

    Coroutine _overdriveAura;

    // 총알을 쓰지 않는 동안: 몸에서 초록 잔상과 빛이 일고, 발밑 고리로 남은 시간을 보여준다. 끝나는 순간 고리가 터진다
    IEnumerator OverdriveAuraRoutine()
    {
        _fx.Ring(transform.position, 2.6f, 0.15f, 0.35f, EmeraldColor);
        _fx.Glow(transform.position, 2.6f, 0.2f, Alpha(EmeraldColor, 0.5f));
        _fx.Sparks(transform.position, Vector2.up, 180f, 24, 12f, EmeraldColor);

        const float PulseInterval = 0.08f;
        float nextPulse = 0f;
        for (float left = _overdriveFreeTime; left > 0f && !Player.IsGameOver; left -= Time.deltaTime)
        {
            if (!_isDual) _fx.SetTimeRing(left / _overdriveFreeTime, false, EmeraldColor); // 쌍권총 중에는 발밑 고리를 쌍권총이 쓴다
            if (Time.time >= nextPulse)
            {
                nextPulse = Time.time + PulseInterval;
                _fx.Afterimage(Alpha(EmeraldColor, 0.4f), 0.2f);
                _fx.Gather(transform.position, 1.3f, 2, EmeraldColor);
            }
            yield return null;
        }
        _fx.Ring(transform.position, 1.8f, 0.1f, 0.25f, EmeraldColor);
        StopOverdriveAura();
    }

    void StopOverdriveAura()
    {
        if (_overdriveAura == null) return;
        StopCoroutine(_overdriveAura);
        _overdriveAura = null;
        if (!_isDual) _fx.SetTimeRing(0f, false, EmeraldColor);
    }

    // 재장전을 멈춘다 (총알 수는 그대로)
    void CancelReload()
    {
        if (_reloadRoutine != null) StopCoroutine(_reloadRoutine);
        _reloadRoutine = null;
        _isReloading = false;
        UpdateAmmoBar();
    }

    // ── 특수기 강화: 탄창 비우기 일격 ────────────────────────
    PooledVFX _dumpGlow;

    // 1초 동안 느리게 걸으며 조준(가늘어지는 조준선) → 남은 탄 전부를 한 발로 모아 관통 저격
    IEnumerator DumpShotRoutine()
    {
        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();
        Player.SetMoveSpeedRate(_dumpMoveRate);
        if (_gun != null) _dumpGlow = VFXManager.Instance.PlayAttached("GunChargeOrbVFX", _gun.transform, Vector3.right * _muzzleOffset);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.8f);

        float t = 0f;
        int merged = 0; // 한 발로 뭉쳐진 총알 수
        while (t < _dumpChargeTime && !Player.IsGameOver)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / _dumpChargeTime);
            DumpChargeFx(p);
            if (_gun != null && merged < Mathf.FloorToInt(p * _bullets)) // 남은 총알이 한 발씩 총구로 뭉친다
            {
                merged++;
                _fx.Ring(MuzzleOf(_gun), 0.4f + 0.6f * p, 0.06f, 0.18f, DiamondColor);
                _fx.Gather(MuzzleOf(_gun), 1.2f, 4, DiamondColor);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 0.9f + 0.8f * p, 0.25f);
            }
            yield return null;
        }

        _fx.HideAimLine();
        if (_gun != null) _gun.transform.localPosition = _gunRestPos; // 떨리던 총을 제자리로
        Player.SetMoveSpeedRate(1f);
        ReturnFx(ref _dumpGlow);
        if (!Player.IsGameOver && _bullets > 0) FireDumpShot();

        yield return new WaitForSeconds(0.2f);
        Player.EndAttack();
    }

    // 조준하는 동안 매 프레임: 조준선이 가늘고 또렷해지고, 총구의 빛이 커지며 총이 떨린다 (p: 조준한 정도 0~1)
    void DumpChargeFx(float p)
    {
        if (_gun == null) return;
        Vector2 muzzle = MuzzleOf(_gun);
        _fx.SetAimLine(muzzle, muzzle + AimDirection() * _maxRange, Mathf.Lerp(0.16f, 0.03f, p), Alpha(DiamondColor, Mathf.Lerp(0.15f, 0.8f, p)), 0f);
        _gun.transform.localPosition = _gunRestPos + (Vector3)(UnityEngine.Random.insideUnitCircle * (0.03f * p));
        if (Time.time < _nextGather) return;
        _nextGather = Time.time + 0.05f;
        _fx.Glow(muzzle, Mathf.Lerp(0.3f, 1.1f, p), 0.12f, Alpha(DiamondColor, 0.5f));
    }

    /// <param name="power">탄창에서 쏟아부은 비율 (1 = 가득). 많이 모을수록 크게 터진다</param>
    void DumpShotFx(Vector2 muzzle, Vector2 aim, Vector2 end, int count, float power)
    {
        CrystalPathFx(muzzle, aim, end, Mathf.Lerp(0.35f, 0.9f, power), Mathf.Lerp(0.35f, 0.65f, power));
        _fx.Shine(muzzle, Mathf.Lerp(1.2f, 2.8f, power), 0.3f, DiamondColor);
        _fx.Glow(muzzle, Mathf.Lerp(1.4f, 2.8f, power), 0.13f, Alpha(DiamondColor, 0.8f));
        _fx.Prism(muzzle, aim, 40f, Mathf.RoundToInt(Mathf.Lerp(10f, 34f, power)), 17f);
        for (int i = 0; i < 3; i++) // 길을 따라 작아지는 충격파
            _fx.Ring(muzzle + aim * (0.8f + i * 2f), Mathf.Lerp(0.7f, 1.5f, power) * (1f - 0.22f * i), 0.1f, 0.25f + 0.06f * i, DiamondColor);
        _fx.Casings(_gun != null ? (Vector2)_gun.transform.position : muzzle, aim, Mathf.Min(count, 12)); // 쏟아부은 만큼 탄피가 쏟아진다
        _fx.Smoke(muzzle, aim * 1.6f, 6, 0.5f);
        _fx.BarrelSmoke(() => MuzzleOf(_gun), 1f);
    }

    void FireDumpShot()
    {
        int count = _bullets;
        float power = Mathf.Clamp01((float)count / MagazineSize);
        bool incendiary = _incendiaryRounds > 0;
        _bullets = 0;
        _incendiaryRounds = 0;
        UpdateAmmoBar();

        Vector2 muzzle = MuzzleOf(_gun);
        Vector2 aim = AimDirection();
        var shot = new Shot
        {
            rate = _damageRate * _dumpRatePerBullet * count,  // 남은 탄 × 120%
            pierce = true,
            incendiary = incendiary,
            crystal = true,
            type = AttackType.Super,
        };
        Vector2 end = CastShot(muzzle, aim, _maxRange, shot);

        ShowTracer(muzzle, end, 3.5f, new Color(1f, 0.95f, 0.8f, 1f), 3f); // 아주 굵고 하얀 저격탄
        DumpShotFx(muzzle, aim, end, count, power);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Gunshot", 0.55f);
        SoundManager.Instance.PlaySFX("SFX/HeavyHit", 0.7f);
        IngameManager.Instance.ShakeCamera(0.15f, 0.12f);
        Recoil(_gun, 0.25f);
        StartReload();
    }

    // ── 특수기 강화: 포탑 ────────────────────────────────────
    GunTurret _turret;

    // 플레이어 발밑에 포탑 설치 (하나만, 새로 놓으면 예전 것은 사라짐)
    IEnumerator TurretRoutine()
    {
        if (_turret != null) _turret.Despawn();
        Vector2 pos = (Vector2)transform.position + _turretSpawnOffset;
        _turret = GunTurret.Spawn(pos, Player, _turretSprite, Resources.Load<Sprite>("UI/AmmoBullet"), EffectMaterial,
                                  _gun != null ? _gun.sortingLayerID : 0, _turretDuration, _turretInterval, _turretDamageRate, _fx);
        yield break;
    }

    // 총알 궤적과 같은 그리기 설정 (빛나는 이펙트용, 조명 영향 없음)
    Material _effectMaterial;
    Material EffectMaterial
    {
        get
        {
            if (_effectMaterial == null)
            {
                var tracer = Resources.Load<GameObject>("VFX/BulletTracerVFX");
                var sr = tracer != null ? tracer.GetComponentInChildren<SpriteRenderer>(true) : null;
                _effectMaterial = sr != null ? sr.sharedMaterial : (_gun != null ? _gun.sharedMaterial : null);
            }
            return _effectMaterial;
        }
    }

    // ── 특수기 강화: 수류탄 ──────────────────────────────────
    IEnumerator GrenadeRoutine()
    {
        Vector2 from = MuzzleOf(_gun);
        Vector2 to = Player.ClampToMap(Utils.GetMousePos());
        _thrownRoutines.Add(StartCoroutine(GrenadeFlight(from, to))); // 던지고 나면 플레이어는 바로 다른 행동 가능
        SoundManager.Instance.PlaySFXPitch("SFX/Player_Dash", 1.4f, 0.6f); // 휙
        _fx.Smoke(from, (to - from).normalized * 1.5f, 4, 0.35f);
        _fx.Ring(from, 0.6f, 0.06f, 0.18f, SapphireColor);
        yield break;
    }

    // 총잡이(파란 토끼) 색 — 적 공격 예고의 빨간색과 구분
    static Color GrenadeAreaColor(float alpha) => new Color(0.45f, 0.82f, 1f, alpha);

    // 바닥에 까는 범위 표시 그림 (반지름 _grenadeRadius에 맞춘 크기)
    SpriteRenderer MakeAreaSprite(string name, Sprite sprite, Vector2 pos, int sortingLayerId, int order, Color color)
        => MakeAreaSprite(name, sprite, pos, sortingLayerId, order, color, _grenadeRadius * Player.RangeFor(SKILL.SUPER));

    // 바닥에 까는 범위 표시 그림 (반지름 radius에 맞춘 크기)
    SpriteRenderer MakeAreaSprite(string name, Sprite sprite, Vector2 pos, int sortingLayerId, int order, Color color, float radius)
    {
        if (sprite == null) return null;
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (EffectMaterial != null) sr.sharedMaterial = EffectMaterial; // 조명 영향 없이 선명하게
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = order;
        sr.color = color;
        sr.transform.position = pos;
        float size = Mathf.Max(0.01f, sprite.bounds.size.x);
        sr.transform.localScale = Vector3.one * (radius * 2f / size);
        return sr;
    }

    IEnumerator GrenadeFlight(Vector2 from, Vector2 to)
    {
        int layer = _gun != null ? _gun.sortingLayerID : 0;

        // 터질 범위 표시: 적 공격 예고(빨간 원)와 헷갈리지 않게
        //   하늘색 점선 고리가 천천히 돌고, 안쪽이 가운데서부터 차오르다가 가득 차는 순간 터진다
        SpriteRenderer ring = MakeAreaSprite("GrenadeRing", Resources.Load<Sprite>("UI/GrenadeRing"), to, layer, 2, GrenadeAreaColor(0.9f));
        SpriteRenderer fill = MakeAreaSprite("GrenadeFill", _circleSprite, to, layer, 1, GrenadeAreaColor(0.22f));
        Vector3 fillFullScale = fill != null ? fill.transform.localScale : Vector3.zero;
        if (fill != null) fill.transform.localScale = Vector3.zero;

        float elapsed = 0f;
        void UpdateArea()
        {
            float p = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, _grenadeFuse));
            if (ring != null) ring.transform.Rotate(0f, 0f, -90f * Time.deltaTime);
            if (fill != null) fill.transform.localScale = fillFullScale * p;
        }

        var nade = new GameObject("Grenade").AddComponent<SpriteRenderer>();
        _thrownObjects.Add(nade.gameObject);
        if (ring != null) _thrownObjects.Add(ring.gameObject);
        if (fill != null) _thrownObjects.Add(fill.gameObject);
        nade.sprite = _grenadeSprite;
        if (_gun != null) nade.sharedMaterial = _gun.sharedMaterial;
        nade.sortingLayerID = layer;
        nade.sortingOrder = 6;

        // 포물선으로 날아감 (빙글빙글)
        float t = 0f;
        while (t < _grenadeFlightTime)
        {
            t += Time.deltaTime;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(t / _grenadeFlightTime);
            Vector2 pos = Vector2.Lerp(from, to, p) + Vector2.up * (Mathf.Sin(p * Mathf.PI) * 1.2f);
            nade.transform.position = pos;
            nade.transform.rotation = Quaternion.Euler(0f, 0f, -p * 540f);
            _fx.Glow(pos, 0.32f, 0.22f, new Color(SapphireColor.r, SapphireColor.g, SapphireColor.b, 0.55f)); // 지나간 길에 푸른 꼬리
            UpdateArea();
            yield return null;
        }
        nade.transform.position = to;
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 0.6f, 0.5f); // 툭
        _fx.Smoke(to, Vector2.left, 2);
        _fx.Smoke(to, Vector2.right, 2);
        _fx.Sparks(to, Vector2.up, 60f, 6, 5f, SapphireColor);

        // 바닥에서 깜빡이다가 펑: 신호음이 점점 빨라지고, 터지기 직전에 빛을 빨아들이며 부풀어 오른다
        const float SwellTime = 0.2f;
        float radius = _grenadeRadius * Player.RangeFor(SKILL.SUPER);
        float fuse = Mathf.Max(0f, _grenadeFuse - _grenadeFlightTime);
        float nextBeep = 0f;
        t = 0f;
        while (t < fuse)
        {
            t += Time.deltaTime;
            elapsed += Time.deltaTime;
            if (t >= nextBeep)
            {
                float hurry = t / fuse;
                nextBeep = t + Mathf.Lerp(0.18f, 0.06f, hurry);
                _fx.Ring(to, 0.5f + 0.4f * hurry, 0.05f, 0.15f, SapphireColor);
                _fx.Gather(to, radius * 0.7f, 3, SapphireColor);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.3f + 0.6f * hurry, 0.25f);
            }
            float swell = Mathf.Clamp01((t - (fuse - SwellTime)) / SwellTime);
            nade.transform.localScale = Vector3.one * (1f + 0.7f * swell);
            float blink = Mathf.Lerp(8f, 26f, t / Mathf.Max(0.01f, fuse));
            nade.color = Mathf.Sin(t * blink) > 0f ? new Color(0.6f, 0.9f, 1f) : Color.white;
            UpdateArea();
            yield return null;
        }
        Destroy(nade.gameObject);
        if (ring != null) Destroy(ring.gameObject);
        if (fill != null) Destroy(fill.gameObject);

        // 펑!
        VFXManager.Instance.Play("ExplosionVFX", to);
        VFXManager.Instance.Play("SpringShockwave", to);
        _fx.Blast(to, radius, SapphireColor, 0);
        _fx.Rays(to, 9, radius * 1.1f, 0.18f, 0.32f, SapphireColor);
        _fx.Sparks(to, Vector2.up, 180f, 30, 18f, SparkColor); // 푸른 폭발 속에서 튀는 금빛 파편
        _fx.Ring(to, radius * 1.35f, 0.07f, 0.45f, Color.white);
        SoundManager.Instance.PlaySFX("SFX/AreaDamage");
        SoundManager.Instance.PlaySFX("SFX/HeavyHit", 0.6f);
        IngameManager.Instance.ShakeCamera(0.2f, 0.18f);

        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var col in HitQuery.TargetsInCircle(to, radius))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                int damage = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(AttackType.Super, out bool isCrit) * _grenadeDamageRate));
                enemy.DamageTaken(damage, AttackType.Super);
                IngameManager.Instance.Flash(enemy.CharSprite, 0.1f);
                DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);
                Player.NotifyAttackHit(enemy, AttackType.Super);
                continue;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy && hitChests.Add(chest))
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * _grenadeDamageRate)));
        }
    }

    // ── 필살기 ───────────────────────────────────────────────
    // 기본: 쌍권총 / 강화: 마무리 일제사격(쌍권총 + 끝날 때 재장전 탄 연사), 저격, 당근 개틀링, 당근 폭격

    // 필살기 피해 배율 (당근 바주카 등 "필살기 데미지 증가" 아티팩트).
    // 필살기가 직접 만드는 공격(저격·개틀링 탄·폭격·일제사격)에 곱한다. 쌍권총 동안의 기본기는 기본기라서 제외
    float SpecialMul => 1f + Player.SpecialDamageBonus;
    public override IEnumerator SpecialRoutine()
    {
        switch (_specialStyle)
        {
            case SpecialStyle.Sniper:
                yield return SniperRoutine(); // 쏠 때까지 이동·다른 행동 불가 (PlayerController 쪽에서 돌림)
                yield break;
            case SpecialStyle.Gatling:
                if (_gatlingRoutine != null) StopCoroutine(_gatlingRoutine);
                _gatlingRoutine = StartCoroutine(GatlingRoutine());
                yield break;
            case SpecialStyle.Airstrike:
                if (_airstrikeRoutine != null) StopCoroutine(_airstrikeRoutine);
                _airstrikeRoutine = StartCoroutine(AirstrikeRoutine(Player.ClampToMap(Utils.GetMousePos())));
                yield break;
        }

        if (_dualRoutine != null) StopCoroutine(_dualRoutine);
        // 버프는 이 컴포넌트에서 따로 돌린다 (노드를 옮기면 CleanupSpecial에서 끝낸다)
        _dualRoutine = StartCoroutine(DualRoutine());
    }

    // ── 필살기 강화: 마무리 일제사격 ─────────────────────────
    // 쌍권총이 끝나는 순간 즉시 재장전하고, 그 탄을 모두 빠르게 쏟아붓는다.
    // 구르기 장전처럼 소이탄(특수탄 장전)도 들어가고, 확장 탄창·유도탄·탄 회수 등 기본기 강화가 그대로 적용된다.
    // 두 번째 총은 일제사격이 끝날 때까지 쥐고 있다가 던진다.
    bool _isFinale;
    float _finaleHeat; // 일제사격으로 탄을 쏟아낸 정도 (0 → 1, 아니면 0). 연출에만 쓴다

    IEnumerator FinaleRoutine()
    {
        _isFinale = true;
        FinishReload();
        if (_hasIncendiary) LoadIncendiary();
        Twirl(_gun);
        Twirl(_offhandGun);
        _fx.Ring(transform.position, 2.4f, 0.12f, 0.3f, SapphireColor);
        _fx.Gather(transform.position, 2.2f, 24, SapphireColor);
        _fx.Casings(transform.position, Vector2.zero, 8);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 0.8f);
        FloatingTextManager.Instance.ShowItemEffect("일제사격!", new Color(1f, 0.85f, 0.35f), transform.position);
        yield return new WaitForSeconds(0.15f);

        float startBullets = Mathf.Max(1, _bullets);
        while (_bullets > 0 && !Player.IsGameOver && !_isReloading)
        {
            _finaleHeat = Mathf.Clamp01(1f - (_bullets - 1f) / startBullets); // 마지막 한 발이 1
            Fire(false, rateScale: SpecialMul, type: AttackType.Special); // 필살기로 나가는 탄 → 필살기 피해 증가 적용, 필살기 적중으로 알림
            if (_bullets <= 0) FinaleLastShotFx();
            yield return new WaitForSeconds(_finaleInterval);
        }
        EndFinale(true);
    }

    // 마지막 한 발: 온몸에서 푸른 충격파가 퍼지고 두 총에서 연기가 난다 (빛줄기는 ShowPlainTracer)
    void FinaleLastShotFx()
    {
        Vector2 center = transform.position;
        _fx.Glow(center, 2.6f, 0.18f, new Color(SapphireColor.r, SapphireColor.g, SapphireColor.b, 0.6f));
        _fx.Ring(center, 2.8f, 0.14f, 0.35f, SapphireColor);
        _fx.Ring(center, 1.8f, 0.09f, 0.28f, Color.white);
        _fx.Sparks(center, AimDirection(), 50f, 26, 16f, SapphireColor);
        _fx.Smoke(center, AimDirection() * 1.5f, 6, 0.5f);
        SoundManager.Instance.PlaySFX("SFX/HeavyHit", 0.5f);
        IngameManager.Instance.ShakeCamera(0.18f, 0.16f);
    }

    /// <param name="throwGun">두 번째 총을 던지는 연출을 할지 (노드 이동 등으로 정리할 때는 조용히 넣는다)</param>
    void EndFinale(bool throwGun)
    {
        _finaleHeat = 0f;
        if (!_isFinale) return;
        _isFinale = false;
        if (!_isDual) PutAwayOffhand(throwGun); // 그사이 쌍권총을 다시 켰다면 계속 쥐고 있는다
    }

    void PutAwayOffhand(bool throwGun)
    {
        if (_offhandGun == null) return;
        if (throwGun) _fx.DropGun(_offhandGun);
        _offhandGun.enabled = false;
        _offhandGun.transform.localPosition = _offhandRestPos;
    }

    // ── 필살기 강화: 저격 ────────────────────────────────────
    SniperScopeUI _scopeUI;

    // 화면이 어두워지고 조준경이 뜬다. 이동 불가, 제한 시간 안에 클릭한 커서 위치로 아주 강한 한 발 (시간이 다 되면 자동 발사)
    IEnumerator SniperRoutine()
    {
        CancelCharge();
        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();
        Player.SetMoveSpeedRate(0f);

        _scopeUI = SniperScopeUI.Create();
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 0.6f);        // 철컥 (볼트 당기는 소리)
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.7f, 0.6f);

        // 필살기를 누를 때 이미 좌클릭을 누르고 있었다면, 한 번 뗐다가 다시 눌러야 쏜다
        bool needRelease = Player.IsAttackKeyHeld;
        float left = _sniperMaxTime, nextBeat = 0.6f;
        while (left > 0f && !Player.IsGameOver)
        {
            left -= Time.deltaTime;
            _scopeUI.SetTime(Mathf.Max(0f, left));
            SniperAimFx(1f - left / _sniperMaxTime);
            nextBeat -= Time.deltaTime;
            if (nextBeat <= 0f && left > 0f) // 숨을 참고 조준하는 심장 박동 (갈수록 빨라진다)
            {
                nextBeat = Mathf.Lerp(0.25f, 0.6f, left / _sniperMaxTime);
                _scopeUI.Beat();
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.5f, 0.45f);
            }
            if (!Player.IsAttackKeyHeld) needRelease = false;
            else if (!needRelease) break;
            yield return null;
        }

        if (!Player.IsGameOver) FireSniper(Utils.GetMousePos());
        CloseScope();
        Player.SetMoveSpeedRate(1f);

        yield return new WaitForSeconds(0.35f); // 쏜 뒤 잠깐 굳음 (반동)
        Player.EndAttack();
    }

    void CloseScope()
    {
        if (_scopeUI != null) _scopeUI.Close();
        _scopeUI = null;
        _fx.HideAimLine();
    }

    // 조준하는 동안 매 프레임: 총구에서 커서까지 조준선, 총구로 모이는 빛
    void SniperAimFx(float p)
    {
        if (_gun == null) return;
        Vector2 muzzle = MuzzleOf(_gun);
        _fx.SetAimLine(muzzle, Utils.GetMousePos(), 0.03f, new Color(BeamColor.r, BeamColor.g, BeamColor.b, 0.35f), 0.8f);
        if (Time.time < _nextGather) return;
        _nextGather = Time.time + Mathf.Lerp(0.09f, 0.04f, p);
        _fx.Gather(muzzle, 1.3f, 2, BeamColor);
    }

    // 저격 한 발: 오래 남는 빛줄기 + 맞은 자리에서 사방으로 뻗는 빛살과 겹겹의 충격파
    void SniperShotFx(Vector2 muzzle, Vector2 dir, Vector2 point)
    {
        _fx.Beam(muzzle, point, 0.7f, 0.7f, BeamColor);
        _fx.Glow(muzzle, 3f, 0.14f, new Color(1f, 0.9f, 0.7f, 0.9f));
        _fx.Sparks(muzzle, dir, 40f, 26, 17f, SparkColor);
        _fx.Smoke(muzzle, dir * 1.8f, 10, 0.6f);
        _fx.Ring(muzzle, 1.6f, 0.12f, 0.3f, BeamColor);
        _fx.BarrelSmoke(() => MuzzleOf(_gun), 1.4f);
        if (_gun != null) _fx.Casings(_gun.transform.position, dir);

        _fx.Rays(point, 10, 3.2f, 0.22f, 0.4f, BeamColor);
        _fx.Blast(point, 2.2f, BeamColor, 0);
        _fx.Ring(point, 3.8f, 0.12f, 0.5f, Color.white);
        _fx.Sparks(point, Vector2.up, 180f, 40, 20f, RubyColor);
        _fx.Sparks(point, dir, 25f, 24, 22f, RubyColor); // 뒤로 뚫고 나가는 불티
    }

    void FireSniper(Vector2 point)
    {
        Vector2 muzzle = MuzzleOf(_gun);
        Vector2 dir = point - muzzle;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : (Vector2)Player.Attack.transform.right;
        var shot = new Shot { rate = _damageRate * _sniperDamageRate * SpecialMul, heavy = true, type = AttackType.Special };

        // 커서 위치의 아주 좁은 범위만
        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var col in HitQuery.TargetsInCircle(point, _sniperRadius * Player.RangeFor(SKILL.SPECIAL)))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                HitEnemy(enemy, col, point, dir, shot);
                continue;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy && hitChests.Add(chest))
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * shot.rate)));
        }

        // 굵고 하얀 탄도 + 큰 총구 섬광
        ShowTracer(muzzle, point, 4f, new Color(1f, 0.97f, 0.9f, 1f), 3f);
        SniperShotFx(muzzle, dir, point);

        // 맞은 자리에 강렬한 이펙트
        VFXManager.Instance.Play("SpecialHit", point);
        VFXManager.Instance.Play("ExplosionVFX", point);
        VFXManager.Instance.Play("CritHitVFX", point);
        VFXManager.Instance.Play("FlashVFX", point);
        VFXManager.Instance.Play("SpringShockwave", point);
        IngameManager.Instance.ShakeCamera(0.3f, 0.35f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Gunshot", 0.4f);
        SoundManager.Instance.PlaySFX("SFX/HeavyHit");
        SoundManager.Instance.PlaySFX("SFX/AreaDamage", 0.6f);
        Recoil(_gun, 0.3f);
    }

    // ── 필살기 강화: 당근 개틀링 ─────────────────────────────
    bool _isGatling;
    Coroutine _gatlingRoutine;
    bool _gatlingSpinning;    // 좌클릭을 누르고 있어서 돌고 있는 중
    float _gatlingSpin;       // 돌린 시간 (예열)
    float _gatlingFireTimer;
    Sprite _gunOriginalSprite;

    // 일정 시간 동안 개틀링을 든다: 총알 무제한, 특수기 사용 불가.
    // 좌클릭을 꾹 누르면 1초 예열 후 연사 (돌리는 동안 이동속도 80% 감소)
    IEnumerator GatlingRoutine()
    {
        CancelCharge();
        _isGatling = true;
        if (_gun != null)
        {
            if (_gunOriginalSprite == null) _gunOriginalSprite = _gun.sprite;
            _gun.sprite = _gatlingSprite != null ? _gatlingSprite : _gunOriginalSprite;
        }
        SoundManager.Instance.PlaySFX("SFX/Gen_Buff");
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 0.6f);
        FloatingTextManager.Instance.ShowItemEffect("당근 개틀링!", new Color(1f, 0.6f, 0.25f), transform.position);
        VFXManager.Instance.Play("PowerBurstVFX", transform.position); // 힘이 솟는 빛 (사방으로 퍼지는 빛줄기)

        Twirl(_gun);
        _fx.Shine(transform.position, 2.6f, 0.35f, DiamondColor);
        _fx.Ring(transform.position, 2.8f, 0.15f, 0.38f, DiamondColor);
        _fx.Prism(transform.position, Vector2.up, 180f, 28, 13f);
        _fx.Casings(transform.position, Vector2.zero, 10);

        // 지속되는 동안 발밑 고리로 남은 시간을 보여준다 (끝나갈 때 깜빡임)
        const float BlinkTime = 2f;
        for (float left = _gatlingDuration; left > 0f; left -= Time.deltaTime)
        {
            _fx.SetTimeRing(left / _gatlingDuration, left < BlinkTime, DiamondColor);
            yield return null;
        }
        _gatlingRoutine = null;
        EndGatling(true);
    }

    void EndGatling(bool natural)
    {
        if (!_isGatling) return;
        StopGatlingSpin(false);
        if (natural && _gun != null) // 달아오른 개틀링이 연기와 탄피를 쏟으며 권총으로 돌아온다
        {
            _fx.Casings(_gun.transform.position, Vector2.zero, 12);
            _fx.Smoke(MuzzleOf(_gun), Vector2.up, 6, 0.45f);
            _fx.Prism(_gun.transform.position, Vector2.up, 180f, 12, 8f);
        }
        _isGatling = false;
        _fx.SetTimeRing(0f, false, DiamondColor);
        if (_gun != null && _gunOriginalSprite != null) _gun.sprite = _gunOriginalSprite;
        if (natural) SoundManager.Instance.PlaySFX("SFX/Gen_BuffEnd");
    }

    // 연사가 이어질수록 0 → 1 (떼면 다시 0부터). 연출에만 쓴다
    const float GatlingHeatTime = 2.5f;
    float GatlingHeat => Mathf.Clamp01((_gatlingSpin - _gatlingSpinUp) / GatlingHeatTime);
    int _gatlingShots;

    // 예열 중 매 프레임: 총구로 빛이 점점 빠르게 빨려 든다
    void GatlingSpinFx(float p)
    {
        if (_gun == null || Time.time < _nextGather) return;
        _nextGather = Time.time + Mathf.Lerp(0.12f, 0.04f, p);
        _fx.Gather(MuzzleOf(_gun), Mathf.Lerp(0.6f, 1.1f, p), 2, DiamondColor);
        _fx.Glow(MuzzleOf(_gun), 0.2f + 0.5f * p, 0.1f, Alpha(DiamondColor, 0.4f));
    }

    // 예열이 끝난 순간
    void GatlingReadyFx()
    {
        if (_gun == null) return;
        _fx.Shine(MuzzleOf(_gun), 1.2f, 0.2f, DiamondColor);
        _fx.Ring(MuzzleOf(_gun), 1.2f, 0.1f, 0.22f, DiamondColor);
    }

    // 개틀링 한 발마다: 작은 불티와 빛만, 탄피와 연기는 몇 발에 한 번씩
    void GatlingShotFx(SpriteRenderer gun, Vector2 muzzle, Vector2 aim)
    {
        const int CasingEvery = 2, SmokeEvery = 5;
        _gatlingShots++;
        _fx.Glow(muzzle, 0.6f + 0.5f * GatlingHeat, 0.07f, Alpha(Color.Lerp(SparkColor, DiamondColor, GatlingHeat), 0.55f));
        _fx.Sparks(muzzle, aim, 28f, 2, 11f, SparkColor);
        if (GatlingHeat > 0.5f) _fx.Prism(muzzle, aim, 35f, 2, 12f);
        if (_gatlingShots % CasingEvery == 0) _fx.Casings(gun.transform.position, aim);
        if (_gatlingShots % SmokeEvery == 0) _fx.Smoke(muzzle, Vector2.up, 1, 0.25f, 0.2f);
    }

    void Update() => UpdateGatling();

    void UpdateGatling()
    {
        if (!_isGatling) return;

        bool held = Player.IsAttackKeyHeld && Player.IsControllable && !Player.IsGameOver;
        if (!held)
        {
            if (_gatlingSpinning) StopGatlingSpin(true);
            return;
        }

        // 누르기 시작 → 예열
        if (!_gatlingSpinning)
        {
            _gatlingSpinning = true;
            _gatlingSpin = 0f;
            _gatlingFireTimer = 0f;
            Player.SetMoveSpeedRate(_gatlingMoveRate);
            SoundManager.Instance.PlaySFX("SFX/Gen_GatlingSpin");
        }
        bool wasReady = _gatlingSpin >= _gatlingSpinUp;
        _gatlingSpin += Time.deltaTime;

        if (_gatlingSpin < _gatlingSpinUp)
        {
            GatlingSpinFx(_gatlingSpin / _gatlingSpinUp);
            // 예열 중: 총이 점점 세게 떨린다
            if (_gun != null)
            {
                float shake = 0.02f * (_gatlingSpin / _gatlingSpinUp);
                _gun.transform.localPosition = _gunRestPos + (Vector3)(UnityEngine.Random.insideUnitCircle * shake);
            }
            return;
        }

        // 예열 끝 → 연사 (총알을 쓰지 않음)
        if (!wasReady) GatlingReadyFx();
        _gatlingFireTimer -= Time.deltaTime;
        while (_gatlingFireTimer <= 0f)
        {
            Fire(false, free: true, spread: _gatlingSpread, rateScale: _gatlingDamageRate * SpecialMul, type: AttackType.Special);
            _gatlingFireTimer += _gatlingInterval * FireRateScale;
        }
    }

    // 좌클릭을 떼면 멈춤 (다시 누르면 처음부터 예열 → 빠른 연타로 예열을 건너뛸 수 없다)
    void StopGatlingSpin(bool withSound)
    {
        if (!_gatlingSpinning) return;
        bool wasSpunUp = _gatlingSpin >= 0.3f;
        if (withSound && _gatlingSpin > _gatlingSpinUp) _fx.BarrelSmoke(() => MuzzleOf(_gun), 0.8f); // 쏘다가 멈추면 총구에서 연기
        _gatlingSpinning = false;
        _gatlingSpin = 0f;
        _gatlingFireTimer = 0f;
        Player.SetMoveSpeedRate(1f);
        if (_gun != null) _gun.transform.localPosition = _gunRestPos;
        if (withSound && wasSpunUp) SoundManager.Instance.PlaySFX("SFX/Gen_GatlingStop");
    }

    // ── 필살기 강화: 당근 폭격 ───────────────────────────────
    // 커서 위치에 하늘색 표시가 생기고, 3초 동안 그 안 여기저기에 포탄이 떨어진다 (플레이어는 자유롭게 움직임)
    IEnumerator AirstrikeRoutine(Vector2 center)
    {
        int layer = _gun != null ? _gun.sortingLayerID : 0;
        var ring = MakeAreaSprite("AirstrikeRing", Resources.Load<Sprite>("UI/GrenadeRing"), center, layer, 2, GrenadeAreaColor(0.9f), AirstrikeRadius);
        var fill = MakeAreaSprite("AirstrikeFill", _circleSprite, center, layer, 1, GrenadeAreaColor(0.1f), AirstrikeRadius);
        if (ring != null) _specialTemp.Add(ring.gameObject);
        if (fill != null) _specialTemp.Add(fill.gameObject);

        FloatingTextManager.Instance.ShowItemEffect("폭격 요청!", new Color(0.55f, 0.85f, 1f), transform.position);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 0.8f);

        // 신호탄: 플레이어가 하늘로 쏘아 올리고, 폭격할 자리에 빛기둥이 내려꽂힌다
        const float BeaconHeight = 9f;
        Vector2 self = transform.position;
        _fx.Beam(self, self + Vector2.up * BeaconHeight, 0.2f, 0.35f, EmeraldColor);
        _fx.Sparks(self, Vector2.up, 20f, 14, 15f, EmeraldColor);
        _fx.Smoke(self, Vector2.up * 2f, 4);
        _fx.Beam(center + Vector2.up * BeaconHeight, center, 0.6f, 0.6f, EmeraldColor);
        _fx.Ring(center, AirstrikeRadius, 0.14f, 0.4f, EmeraldColor);
        _fx.Gather(center, AirstrikeRadius, 24, EmeraldColor);

        float t = 0f, next = 0.3f; // 표시가 뜨고 잠깐 뒤부터 떨어진다
        while (t < _airstrikeDuration)
        {
            t += Time.deltaTime;
            if (ring != null) ring.transform.Rotate(0f, 0f, -60f * Time.deltaTime);
            if (t >= next)
            {
                next += _airstrikeInterval;
                Vector2 p = center + UnityEngine.Random.insideUnitCircle * (AirstrikeRadius - AirstrikeBlastRadius * 0.5f);
                _shellRoutines.Add(StartCoroutine(ShellRoutine(p, layer)));
            }
            yield return null;
        }
        yield return new WaitForSeconds(0.4f); // 마지막 포탄이 떨어질 때까지
        if (ring != null) Destroy(ring.gameObject);
        if (fill != null) Destroy(fill.gameObject);
        _fx.Ring(center, AirstrikeRadius * 1.1f, 0.1f, 0.4f, EmeraldColor); // 폭격 끝
        _shellRoutines.Clear();
        _specialTemp.RemoveAll(go => go == null);
        _airstrikeRoutine = null;
    }

    Coroutine _airstrikeRoutine;
    readonly List<Coroutine> _shellRoutines = new();
    readonly List<GameObject> _specialTemp = new(); // 폭격 표시·포탄처럼 필살기가 잠깐 만든 오브젝트 (노드를 옮기면 지운다)

    // 포탄 하나: 떨어질 자리에 그림자 → 위에서 빠르게 떨어져서 펑
    IEnumerator ShellRoutine(Vector2 p, int layer)
    {
        var shadow = MakeAreaSprite("ShellShadow", _circleSprite, p, layer, 1, new Color(0.1f, 0.15f, 0.3f, 0.35f), AirstrikeBlastRadius * 0.5f);
        Vector3 shadowFull = shadow != null ? shadow.transform.localScale : Vector3.zero;

        var shell = new GameObject("Shell").AddComponent<SpriteRenderer>();
        _specialTemp.Add(shell.gameObject);
        if (shadow != null) _specialTemp.Add(shadow.gameObject);
        shell.sprite = _shellSprite;
        if (_gun != null) shell.sharedMaterial = _gun.sharedMaterial;
        shell.sortingLayerID = layer;
        shell.sortingOrder = 8;

        const float fallTime = 0.35f, height = 7f;
        float t = 0f;
        while (t < fallTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fallTime);
            shell.transform.position = p + Vector2.up * (height * (1f - k * k)); // 점점 빨라지며 떨어짐
            _fx.Glow(shell.transform.position, 0.45f, 0.2f, Alpha(FireColor, 0.6f)); // 불타는 꼬리
            if (shadow != null) shadow.transform.localScale = shadowFull * Mathf.Lerp(0.3f, 1f, k); // 떨어질수록 그림자가 커진다
            yield return null;
        }
        Destroy(shell.gameObject);
        if (shadow != null) Destroy(shadow.gameObject);

        // 펑
        VFXManager.Instance.Play("ExplosionSmallVFX", p);
        ShellBlastFx(p, AirstrikeBlastRadius);
        SoundManager.Instance.PlaySFX("SFX/AreaDamage", 0.35f);
        IngameManager.Instance.ShakeCamera(0.08f, 0.06f);

        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var col in HitQuery.TargetsInCircle(p, AirstrikeBlastRadius))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                int damage = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(AttackType.Special, out bool isCrit) * _airstrikeDamageRate * SpecialMul));
                enemy.DamageTaken(damage, AttackType.Special);
                IngameManager.Instance.Flash(enemy.CharSprite, 0.05f);
                DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);
                Player.NotifyAttackHit(enemy, AttackType.Special);
                continue;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy && hitChests.Add(chest))
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * _airstrikeDamageRate * SpecialMul)));
        }
    }

    // 당근 포탄이 터진 자리: 주황 폭발에 초록 잎이 튄다.
    // 연달아 터지므로 적 탄환을 가리지 않게 연기와 번쩍임은 다른 폭발(Blast)보다 옅게 한다
    void ShellBlastFx(Vector2 p, float radius)
    {
        _fx.Glow(p, radius * 1.8f, 0.12f, Alpha(FireColor, 0.5f));
        _fx.Ring(p, radius, 0.12f, 0.25f, FireColor);
        _fx.Sparks(p, Vector2.up, 180f, 12, radius * 9f, FireColor);
        _fx.Sparks(p, Vector2.up, 60f, 10, radius * 11f, EmeraldColor);
        _fx.Smoke(p, Vector2.up, 2, 0.5f, 0.2f);
    }

    IEnumerator DualRoutine()
    {
        _isDual = true;
        FinishReload();                                  // 재장전 중이었어도 즉시 12발로 가득
        if (_offhandGun != null) _offhandGun.enabled = true;
        if (_dualAura != null) _dualAura.Play();         // 지속되는 동안 몸에서 금빛 불씨가 피어오름
        SoundManager.Instance.PlaySFX("SFX/Gen_Buff");
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 0.9f);
        FloatingTextManager.Instance.ShowItemEffect("쌍권총!", new Color(1f, 0.85f, 0.35f), transform.position);
        VFXManager.Instance.Play("PowerBurstVFX", transform.position); // 힘이 솟는 빛 (사방으로 퍼지는 빛줄기)

        // 두 총을 빙글 돌리며 뽑아 들고, 금빛 충격파와 함께 탄피가 쏟아진다
        Twirl(_gun);
        Twirl(_offhandGun);
        _fx.Glow(transform.position, 3f, 0.25f, new Color(1f, 0.85f, 0.4f, 0.6f));
        _fx.Ring(transform.position, 3.2f, 0.16f, 0.4f, DualGoldColor);
        _fx.Ring(transform.position, 2f, 0.1f, 0.3f, DualOrangeColor);
        _fx.Sparks(transform.position, Vector2.up, 180f, 30, 13f, DualGoldColor);
        _fx.Casings(transform.position, Vector2.zero, 10);
        IngameManager.Instance.ShakeCamera(0.15f, 0.12f);

        // 지속되는 동안 발밑 고리로 남은 시간을 보여준다 (끝나갈 때 깜빡임)
        const float BlinkTime = 2f;
        for (float left = _dualDuration; left > 0f; left -= Time.deltaTime)
        {
            _fx.SetTimeRing(left / _dualDuration, left < BlinkTime, DualGoldColor);
            yield return null;
        }
        EndDual(true);
    }

    /// <param name="natural">시간이 다 돼서 끝났는지 (노드 재시작 등으로 정리할 때는 소리를 내지 않는다)</param>
    void EndDual(bool natural)
    {
        bool wasDual = _isDual;
        _isDual = false;
        _dualRoutine = null;
        _offhandTurn = false;
        _fx.SetTimeRing(0f, false, DualGoldColor);
        // 두 번째 총을 던져 버린다 (마무리 일제사격이 이어지면 다 쏠 때까지 쥐고 있는다)
        bool finale = natural && wasDual && _specialStyle == SpecialStyle.Finale;
        if (!finale) PutAwayOffhand(natural && wasDual);
        if (_dualAura != null) _dualAura.Stop(true, ParticleSystemStopBehavior.StopEmitting); // 남은 불씨는 자연스럽게 사라짐
        _bullets = Mathf.Min(_bullets, MagazineSize); // 12발 → 6발로
        UpdateAmmoBar();

        if (natural && wasDual)
        {
            SoundManager.Instance.PlaySFX("SFX/Gen_BuffEnd"); // 힘이 빠지는 소리
            // 마무리 일제사격: 끝나는 순간 즉시 재장전하고 모두 쏜다
            if (finale) _finaleRoutine = StartCoroutine(FinaleRoutine());
        }
    }

    // ── 상태 정리 ────────────────────────────────────────────
    public override void OnNodeMove()
    {
        CancelCharge();
        CleanupSuper();
        CloseScope();
        CleanupSpecial(); // 필살기 효과는 다음 노드로 넘기지 않는다
        ResetGuns();
        FinishReload(); // 다음 노드는 탄창을 가득 채운 채로 시작 (재장전 중이었어도 바로 끝냄)
    }

    Coroutine _finaleRoutine;

    // 진행 중인 필살기(쌍권총·일제사격·개틀링·폭격)를 소리 없이 끝내고 남은 오브젝트를 지운다
    void CleanupSpecial()
    {
        if (_dualRoutine != null) StopCoroutine(_dualRoutine);
        EndDual(false);
        if (_finaleRoutine != null) StopCoroutine(_finaleRoutine);
        _finaleRoutine = null;
        EndFinale(false);
        if (_gatlingRoutine != null) StopCoroutine(_gatlingRoutine);
        _gatlingRoutine = null;
        EndGatling(false);
        if (_airstrikeRoutine != null) StopCoroutine(_airstrikeRoutine);
        _airstrikeRoutine = null;
        foreach (var c in _shellRoutines) if (c != null) StopCoroutine(c);
        _shellRoutines.Clear();
        foreach (var go in _specialTemp) if (go != null) Destroy(go);
        _specialTemp.Clear();
    }

    // 던져 놓은 수류탄·탄피 폭탄 (노드 이동·재시작 때 터지지 않게 지운다)
    readonly List<Coroutine> _thrownRoutines = new();
    readonly List<GameObject> _thrownObjects = new();

    void ClearThrown()
    {
        foreach (var c in _thrownRoutines) if (c != null) StopCoroutine(c);
        _thrownRoutines.Clear();
        foreach (var go in _thrownObjects) if (go != null) Destroy(go);
        _thrownObjects.Clear();
    }

    // 노드 이동·재시작으로 특수기가 도중에 끊겼을 때 남는 것 정리 (빛, 감속, 포탑, 던진 폭탄)
    void CleanupSuper()
    {
        _rapidHeat = _overdriveHeat = 0f;
        StopOverdriveAura();
        ReturnFx(ref _overdriveFx);
        ReturnFx(ref _dumpGlow);
        Player.SetMoveSpeedRate(1f);
        if (_turret != null) _turret.Despawn();
        _turret = null;
        ClearThrown();
    }

    public override void OnResetState()
    {
        CancelCharge();
        CleanupSuper();
        CloseScope();
        CleanupSpecial();
        ResetGuns();
        FinishReload();
    }

    // 캐릭터를 바꾸면(연습방) 깔아 둔 포탑·폭탄·범위 표시도 함께 지운다
    void OnDestroy()
    {
        if (_turret != null) Destroy(_turret.gameObject);
        foreach (var go in _thrownObjects) if (go != null) Destroy(go);
        foreach (var go in _specialTemp) if (go != null) Destroy(go);
    }

    // 총이 커서 쪽을 향할 때 왼쪽을 보면 위아래가 뒤집히지 않게
    void LateUpdate()
    {
        if (Player == null || Player.Attack == null) return;
        bool left = Player.Attack.transform.right.x < 0f;
        if (_gun != null) _gun.flipY = left;
        if (_offhandGun != null) _offhandGun.flipY = left;
        EmberGunFx();
        QuickReadyFx();
    }
}
