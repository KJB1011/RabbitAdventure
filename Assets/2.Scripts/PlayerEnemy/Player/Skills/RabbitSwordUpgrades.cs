using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Defines;

/// <summary>
/// 토끼 검사 전용 "스킬 강화(숙련도)" 컴포넌트. 토끼 검사 프리팹(Resources/Player)에 RabbitSwordSkills와 함께 붙는다.
/// (총잡이의 강화는 RabbitGunnerSkills 안에 있다. 다른 캐릭터는 이 컴포넌트를 쓰지 않는다)
///
/// - 어떤 강화를 골랐는지 기억하고(Apply), 강화별 수치를 인스펙터에서 조정할 수 있게 모아 둔다.
/// - PlayerController는 이 컴포넌트를 모른다. PlayerController → RabbitSwordSkills(CharacterSkills 훅) → 여기 순서로 불린다.
///   (예: 대쉬 거리 배율, 특수기 동작, 필살기 피해 배율, 받아치기 판정 …)
/// - 기본기의 모양(찌르기·3연타 등)은 PlayerAttack이 담당하고, 여기서는 쿨타임만 바꾼다.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class RabbitSwordUpgrades : MonoBehaviour
{
    enum SuperStyle { Normal, Charge, Spin, Parry, SwordPlant }
    enum SpecialStyle { Normal, MultiSlash, FlashDash, SkySplit, SpiritBlade }

    // ── 기본기 ──
    [Header("기본기 강화 (모양·데미지는 PlayerAttack)")]
    [SerializeField] float _thrustAttackSpeedRate = 1.5f;   // 찌르기: 공격 속도 배율 (쿨타임 ÷ 1.5)
    [SerializeField] float _tripleCooldownAdd = 0.5f;       // 3연타: 쿨타임 증가 (초)
    [SerializeField] float _crescentCooldownAdd = 0.5f;     // 초승달 베기: 쿨타임 증가 (초)

    // ── 회피기 ──
    [Header("회피기 강화: 질풍베기")]
    [SerializeField] float _galeDurationRate = 0.45f;   // 대쉬 시간 배율 (작을수록 빠름)
    [SerializeField] float _galeDistanceRate = 1.3f;    // 대쉬 거리 배율
    [SerializeField] float _galeHitRadius = 0.8f;       // 지나가며 베는 판정 반경
    [SerializeField] float _galeDamageRate = 1f;        // 기본 공격력의 몇 배 (1 = 100%)

    [Header("회피기 강화: 연속 도약")]
    [SerializeField] int _upgradedDashCharges = 2;

    [Header("회피기 강화: 도약의 일격")]
    [SerializeField] float _dashEmpowerBonus = 0.3f;    // 다음 공격 데미지 +30%
    [SerializeField] Color _dashEmpowerTint = new Color(1f, 0.8f, 0.55f); // 강화가 준비된 동안 캐릭터 색

    [Header("회피기 강화: 순간이동 (지금은 검사 목록에서 빠짐 — 나중에 마법사 토끼용으로 남겨 둠)")]
    [SerializeField] float _blinkClearRadius = 1.3f;     // 도착 지점 주변 적 탄환을 지우는 반경

    [Header("회피기 강화: 방패 돌진")]
    [SerializeField] float _shieldDurationRate = 0.55f;  // 대쉬 시간 배율 (작을수록 빠름)
    [SerializeField] float _shieldDistanceRate = 0.7f;   // 대쉬 거리 배율 (짧게)
    [SerializeField] float _shieldRadius = 1.3f;         // 반사 판정 반경
    [SerializeField] float _shieldAngle = 110f;          // 앞쪽 부채꼴 전체 각도
    [SerializeField] int _shieldReflectMax = 5;          // 한 번 돌진에 반사하는 최대 탄 수
    [SerializeField] float _shieldReflectRate = 0.2f;    // 반사된 탄 하나당 20%
    [SerializeField] Sprite _shieldSprite;

    // ── 특수기 ──
    [Header("특수기 강화: 모아베기")]
    [SerializeField] float _chargeStageTime = 0.5f;      // 한 단계 모으는 시간
    [SerializeField] float _chargeMaxHold = 1.6f;        // 이 시간이 지나면 떼지 않아도 자동으로 벤다
    [SerializeField] float[] _chargeDamage = { 5f, 9f, 15f };     // 단계별 데미지 배율 (500% / 900% / 1500%)
    [SerializeField] float[] _chargeRange = { 1f, 1.3f, 1.6f };   // 단계별 범위 배율

    [Header("특수기 강화: 회전베기")]
    [SerializeField] int _spinCount = 3;
    [SerializeField] float _spinInterval = 0.13f;
    [SerializeField] float _spinRadius = 2.5f;
    [SerializeField] float _spinDamageRate = 2.5f;        // 한 바퀴당 250%
    [SerializeField] float _spinBulletClearRadius = 1.6f; // 탄환을 지우는 반경 (공격 범위보다 작게)

    [Header("특수기 강화: 받아치기")]
    [SerializeField] float _parryWindow = 0.4f;          // 받아치기 자세 시간
    [SerializeField] float _parryMoveRate = 0.3f;        // 자세 중 이동속도 배율
    [SerializeField] float _parryCounterRate = 15f;      // 반격 1500%
    [SerializeField] float _parryInvincibleTime = 0.6f;  // 반격 후 무적
    // 성공하면 쿨타임이 줄어든다 (실패 벌칙은 0으로 두면 쿨타임 그대로)
    [SerializeField, Range(0f, 1f)] float _parrySuccessRefund = 0.5f;  // 성공: 쿨타임의 50%를 돌려받음 (8초 → 약 4초)
    [SerializeField, Range(0f, 2f)] float _parryFailPenalty = 0f;      // 실패: 쿨타임 증가 비율 (0 = 그대로 8초)

    [Header("특수기 강화: 검 꽂기")]
    [SerializeField] float _plantRadius = 2f;
    [SerializeField] float _plantDuration = 4f;
    [SerializeField] float _plantTickInterval = 0.5f;
    [SerializeField] float _plantDamageRate = 1.2f;      // 한 번에 120%

    // ── 필살기 ──
    [Header("필살기 강화: 연속 일섬")]
    [SerializeField] int _multiSlashCount = 4;           // 첫 일섬 뒤 추가 섬격 수
    [SerializeField] float _multiSlashExtraRate = 3f;
    [SerializeField] float _multiSlashInterval = 0.12f;

    [Header("필살기 강화: 섬광 질주")]
    [SerializeField] float _flashStanceTime = 0.2f;
    [SerializeField] int _flashMaxTargets = 6;
    [SerializeField] int _flashSlashCount = 3;           // 적마다 베는 횟수
    [SerializeField] float _flashSlashInterval = 0.07f;
    [SerializeField] float _flashSlashRate = 6f;
    [SerializeField] float _flashFinishRate = 12f;       // 마지막 X자 베기 (화면의 모든 적)

    [Header("필살기 강화: 하늘 가르기")]
    [SerializeField] float _skyRiseTime = 0.25f;
    [SerializeField] float _skyAimTime = 0.6f;           // 떨어질 자리를 커서로 고르는 시간
    [SerializeField] float _skyFallTime = 0.12f;
    [SerializeField] float _skyImpactRadius = 2.5f;
    [SerializeField] float _skyImpactRate = 25f;
    [SerializeField] int _skyCrackCount = 5;
    [SerializeField] float _skyCrackLength = 4.5f;
    [SerializeField] float _skyCrackWidth = 0.6f;
    [SerializeField] float _skyCrackDelay = 0.4f;
    [SerializeField] float _skyCrackRate = 5f;

    [Header("필살기 강화: 영검 해방")]
    [SerializeField] float _bladeChargeTime = 0.5f;
    [SerializeField] float _bladeDuration = 8f;
    [SerializeField] float _bladeWaveRate = 1f;          // 기본기마다 나가는 검기
    [Tooltip("검기에 보너스로 붙는 필살기 피해의 비율")]
    [SerializeField] float _bladeSpecialShare = 0.03f;
    [SerializeField] float _bladeWaveSpeed = 14f;
    [SerializeField] float _bladeWaveRange = 8f;
    [SerializeField] float _bladeSuperRefund = 0.5f;     // 특수기 쿨타임 중 돌려받는 비율
    [SerializeField] float _bladeFinishRate = 15f;       // 끝날 때 화면의 모든 적

    PlayerController _player;
    RabbitSwordSkills _sword; // 특수기 애니메이션(준비 자세·휘두르기)과 필살기 피해를 맡는 검사 스킬

    RabbitSwordSkills Sword
    {
        get
        {
            if (_sword == null) _sword = GetComponent<RabbitSwordSkills>();
            return _sword;
        }
    }

    // 고른 강화
    bool _hasGale, _hasDashEmpower, _hasBlink, _hasShield;
    SuperStyle _superStyle = SuperStyle.Normal;
    SpecialStyle _specialStyle = SpecialStyle.Normal;

    // 진행 상태
    bool _isDashEmpowerReady;
    bool _isParrying, _parrySucceeded;
    GameObject _chargeGlow; // 모아베기 중 몸에 붙는 빛

    readonly HashSet<EnemyBase> _galeHitEnemies = new();
    readonly HashSet<ChestObject> _galeHitChests = new();
    readonly List<PooledBullet> _bulletBuffer = new();
    static int _lastAreaHitSoundFrame = -1;

    void Awake() => _player = GetComponent<PlayerController>();

    // ══ RabbitSwordSkills가 물어보는 값들 ══════════════════════

    public bool HasBlink => _hasBlink;
    public float DashDistanceRate => _hasGale ? _galeDistanceRate : _hasShield ? _shieldDistanceRate : 1f;
    public float DashDurationRate => _hasGale ? _galeDurationRate : _hasShield ? _shieldDurationRate : 1f;
    public bool HasSuperUpgrade => _superStyle != SuperStyle.Normal;

    // ══ 강화 적용 ═══════════════════════════════════════════════

    /// <summary>
    /// SkillGemManager에서 붙은 강화를 켠다 (같은 보석 3개) (PlayerController → RabbitSwordSkills.ApplyUpgrade가 넘겨준다).
    /// 검사 강화가 아니면 false
    /// </summary>
    public bool Apply(SkillUpgradeType type)
    {
        switch (type)
        {
            // 기본기: 모양은 PlayerAttack, 쿨타임은 PlayerController
            case SkillUpgradeType.MainThrust:
                _player.Attack.SetBasicStyle(BasicStyle.Thrust);
                _player.ModifyMainCooldown(1f / _thrustAttackSpeedRate, 0f);
                break;
            case SkillUpgradeType.MainTripleSlash:
                _player.Attack.SetBasicStyle(BasicStyle.TripleSlash);
                _player.ModifyMainCooldown(1f, _tripleCooldownAdd);
                break;
            case SkillUpgradeType.MainCrescent:
                _player.Attack.SetBasicStyle(BasicStyle.Crescent);
                _player.ModifyMainCooldown(1f, _crescentCooldownAdd);
                break;
            case SkillUpgradeType.MainSwordWave:
                _player.Attack.SetBasicStyle(BasicStyle.SwordWave);
                break;

            // 회피기
            case SkillUpgradeType.DashGale: _hasGale = true; break;
            case SkillUpgradeType.DashDoubleCharge: _player.SetMaxDashCharges(_upgradedDashCharges); break;
            case SkillUpgradeType.DashEmpower: _hasDashEmpower = true; break;
            case SkillUpgradeType.DashBlink: _hasBlink = true; break;
            case SkillUpgradeType.DashShield: _hasShield = true; break;

            // 특수기
            case SkillUpgradeType.SuperCharge: _superStyle = SuperStyle.Charge; break;
            case SkillUpgradeType.SuperSpin: _superStyle = SuperStyle.Spin; break;
            case SkillUpgradeType.SuperParry: _superStyle = SuperStyle.Parry; break;
            case SkillUpgradeType.SuperSwordPlant: _superStyle = SuperStyle.SwordPlant; break;

            // 필살기
            case SkillUpgradeType.SpecialMultiSlash: _specialStyle = SpecialStyle.MultiSlash; break;
            case SkillUpgradeType.SpecialFlashDash: _specialStyle = SpecialStyle.FlashDash; break;
            case SkillUpgradeType.SpecialSkySplit: _specialStyle = SpecialStyle.SkySplit; break;
            case SkillUpgradeType.SpecialSpiritBlade: _specialStyle = SpecialStyle.SpiritBlade; break;

            default:
                return false;
        }
        return true;
    }

    /// <summary>켰던 강화를 끈다 (숙련도에서 다른 강화로 바꿀 때). 검사 강화가 아니면 false</summary>
    public bool Remove(SkillUpgradeType type)
    {
        switch (type)
        {
            case SkillUpgradeType.MainThrust:
                _player.Attack.SetBasicStyle(BasicStyle.Normal);
                _player.ModifyMainCooldown(_thrustAttackSpeedRate, 0f);
                break;
            case SkillUpgradeType.MainTripleSlash:
                _player.Attack.SetBasicStyle(BasicStyle.Normal);
                _player.ModifyMainCooldown(1f, -_tripleCooldownAdd);
                break;
            case SkillUpgradeType.MainCrescent:
                _player.Attack.SetBasicStyle(BasicStyle.Normal);
                _player.ModifyMainCooldown(1f, -_crescentCooldownAdd);
                break;
            case SkillUpgradeType.MainSwordWave:
                _player.Attack.SetBasicStyle(BasicStyle.Normal);
                break;

            case SkillUpgradeType.DashGale: _hasGale = false; break;
            case SkillUpgradeType.DashDoubleCharge: _player.ResetMaxDashCharges(1); break;
            case SkillUpgradeType.DashEmpower: _hasDashEmpower = false; SetDashEmpowerReady(false); break;
            case SkillUpgradeType.DashBlink: _hasBlink = false; break;
            case SkillUpgradeType.DashShield: _hasShield = false; break;

            case SkillUpgradeType.SuperCharge:
            case SkillUpgradeType.SuperSpin:
            case SkillUpgradeType.SuperParry:
            case SkillUpgradeType.SuperSwordPlant:
                _isParrying = false;
                _superStyle = SuperStyle.Normal;
                break;

            case SkillUpgradeType.SpecialMultiSlash:
            case SkillUpgradeType.SpecialFlashDash:
            case SkillUpgradeType.SpecialSkySplit:
            case SkillUpgradeType.SpecialSpiritBlade:
                EndSpiritBlade(finish: false);
                _specialStyle = SpecialStyle.Normal;
                break;

            default:
                return false;
        }
        return true;
    }

    // ══ 노드 이동·재시작 ═══════════════════════════════════════

    /// <summary>노드 이동 시작: 진행 중인 강화 코루틴을 멈추고 상태를 정리한다</summary>
    public void OnNodeMove()
    {
        StopAllCoroutines();
        _isParrying = false;
        EndSpiritBlade(finish: false);
        ClearSpecialTemp();
        ClearAttached(ref _chargeGlow);
        if (_shieldVisual != null) { _shieldVisual.DOKill(); _shieldVisual.gameObject.SetActive(false); }
    }

    // ══ 몸에 붙는 지속 이펙트 (오라 등) ════════════════════════
    // VFXManager 풀은 3초 뒤 자동으로 거둬 가므로, 오래 유지할 이펙트는 직접 만들고 지운다

    GameObject SpawnAttached(string id, float scale = 1f)
    {
        var prefab = Resources.Load<GameObject>($"VFX/{id}");
        if (prefab == null) return null;
        var go = Instantiate(prefab, transform);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    static void ClearAttached(ref GameObject go)
    {
        if (go != null) Destroy(go);
        go = null;
    }

    /// <summary>노드 재시작 시 (PlayerController.ResetState → RabbitSwordSkills.OnResetState)</summary>
    public void ResetStates()
    {
        OnNodeMove();
        _parrySucceeded = false;
        SetDashEmpowerReady(false);
        _player.RefreshSkillUI(SKILL.SPECIAL);
    }

    // ══ 공용: 원 안의 적에게 피해 ═══════════════════════════════

    /// <summary>
    /// center 반경 안의 적(과 상자)에게 한 번씩 피해를 준다. 맞힌 적 수를 돌려준다.
    /// </summary>
    /// <param name="damageRate">기본 공격력의 몇 배인지</param>
    /// <param name="notifyType">아티팩트에 "적중" 알림을 보낼 공격 종류 (null이면 알리지 않음 → 연쇄 발동 방지)</param>
    /// <param name="extraRate">추가 배율 (설치형처럼 나중에 맞히는 공격이 쓴 순간의 강화 배율을 유지할 때)</param>
    /// <param name="source">어느 스킬의 피해로 기록할지 (null이면 notifyType)</param>
    public int HitArea(Vector2 center, float radius, float damageRate, AttackType? notifyType, float extraRate = 1f, AttackType? source = null)
    {
        source ??= notifyType;
        int count = 0;
        var hitEnemies = new HashSet<EnemyBase>();
        bool hitChest = false;

        foreach (var hit in Physics2D.OverlapCircleAll(center, radius))
        {
            if (hit.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                HitEnemy(enemy, center, damageRate * extraRate, source);

                if (notifyType.HasValue) _player.NotifyAttackHit(enemy, notifyType.Value);
                count++;
                continue;
            }

            if (!hitChest)
            {
                var chest = hit.GetComponentInParent<ChestObject>();
                if (chest != null && chest.gameObject.activeSelf)
                {
                    chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(_player.DamageReturn() * damageRate * extraRate)));
                    hitChest = true;
                }
            }
        }

        if (count > 0 || hitChest) PlayHitSound();
        return count;
    }

    // 적 하나에게 피해 + 맞는 연출
    void HitEnemy(EnemyBase enemy, Vector2 from, float rate, AttackType? source)
    {
        int damage = Mathf.Max(1, Mathf.RoundToInt((source.HasValue ? _player.DamageReturn(source.Value, out bool isCrit) : _player.DamageReturn(out isCrit)) * rate));
        enemy.DamageTaken(damage, source);
        IngameManager.Instance.Flash(enemy.CharSprite, 0.05f);
        DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);

        Vector2 dir = (Vector2)enemy.transform.position - from;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        VFXManager.Instance.Play("HitSpark", enemy.transform.position, Quaternion.LookRotation(dir, Vector3.back));
    }

    static void PlayHitSound()
    {
        if (_lastAreaHitSoundFrame == Time.frameCount) return; // 같은 프레임에 여러 번 울리지 않게
        _lastAreaHitSoundFrame = Time.frameCount;
        SoundManager.Instance.PlaySFX("SFX/Player_SwordHit");
    }

    // ══ 회피기 ═════════════════════════════════════════════════

    /// <summary>대쉬 시작 (질풍: 이번 대쉬에서 맞은 적 목록 초기화)</summary>
    public void OnDashBegin()
    {
        _galeHitEnemies.Clear();
        _galeHitChests.Clear();

        // 질풍베기: 바람 소리 + 굵고 밝은 꼬리(잔상)
        if (_hasGale)
        {
            SoundManager.Instance.PlaySFXVaried("SFX/Gen_Wind", 0.05f);
            _player.SetTrailBoost(true);
        }
    }

    /// <summary>대쉬로 움직이는 매 프레임 (질풍: 지나가는 자리의 적을 벤다 / 방패 돌진: 앞쪽 탄환 반사)</summary>
    public void OnDashMoving()
    {
        if (_hasShield) ShieldReflect();
        if (!_hasGale) return;

        Vector2 pos = transform.position;
        bool hitAny = false;
        foreach (var hit in Physics2D.OverlapCircleAll(pos, _galeHitRadius * _player.GemRangeRate(SKILL.SUB)))
        {
            if (hit.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !_galeHitEnemies.Add(enemy)) continue;
                HitEnemy(enemy, pos, _galeDamageRate, AttackType.Dash);
                hitAny = true;
                continue;
            }

            var chest = hit.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeSelf && _galeHitChests.Add(chest))
            {
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(_player.DamageReturn() * _galeDamageRate)));
                hitAny = true;
            }
        }
        if (hitAny) PlayHitSound();
    }

    /// <summary>대쉬가 끝난 순간 (도약의 일격: 다음 공격 강화 준비 / 방패 돌진: 방패 내리기)</summary>
    public void OnDashFinished()
    {
        _player.SetTrailBoost(false);
        if (_hasDashEmpower) SetDashEmpowerReady(true);
        if (_hasShield) HideShield();
    }

    // ── 회피기 강화: 방패 돌진 ──────────────────────────────
    Vector2 _dashDir = Vector2.right;
    int _shieldReflected;              // 이번 돌진에서 반사한 탄 수
    SpriteRenderer _shieldVisual;      // 돌진하는 동안 앞에 드는 방패
    Material _effectMaterial;

    /// <summary>대쉬 방향이 정해진 순간 (PlayerController.DashRoutine) — 방패를 그 방향 앞에 든다</summary>
    public void OnDashAim(Vector2 dir)
    {
        if (!_hasShield) return;
        _dashDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        _shieldReflected = 0;
        ShowShield();
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.6f, 0.7f); // 방패 드는 "쿵"
    }

    void ShowShield()
    {
        if (_shieldSprite == null) return;
        if (_shieldVisual == null)
        {
            var go = new GameObject("ShieldVisual");
            go.transform.SetParent(transform, false);
            _shieldVisual = go.AddComponent<SpriteRenderer>();
            _shieldVisual.sprite = _shieldSprite;
            var body = _player.CharSprite;
            if (body != null)
            {
                _shieldVisual.sharedMaterial = body.sharedMaterial;
                _shieldVisual.sortingLayerID = body.sortingLayerID;
                _shieldVisual.sortingOrder = body.sortingOrder + 2;
            }
        }
        var t = _shieldVisual.transform;
        t.DOKill();
        _shieldVisual.DOKill();
        _shieldVisual.gameObject.SetActive(true);
        _shieldVisual.color = Color.white;
        t.localPosition = _dashDir * 0.55f;
        t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_dashDir.y, _dashDir.x) * Mathf.Rad2Deg);
        _shieldVisual.flipY = _dashDir.x < 0f; // 왼쪽으로 돌진할 때 방패가 뒤집혀 보이지 않게
        t.localScale = Vector3.one * 0.6f;
        t.DOScale(1.3f, 0.08f).SetEase(Ease.OutBack);
    }

    void HideShield()
    {
        if (_shieldVisual == null || !_shieldVisual.gameObject.activeSelf) return;
        _shieldVisual.DOKill();
        _shieldVisual.DOFade(0f, 0.12f).OnComplete(() => { if (_shieldVisual != null) _shieldVisual.gameObject.SetActive(false); });
    }

    // 앞쪽 부채꼴에 들어온 적 탄환을 막아 반사한다 (한 번 돌진에 최대 5개)
    void ShieldReflect()
    {
        if (_shieldReflected >= _shieldReflectMax) return;

        Vector2 pos = transform.position;
        VFXManager.Instance.GetActiveBullets(_bulletBuffer);
        bool reflectedThisFrame = false;
        foreach (var bullet in _bulletBuffer)
        {
            if (_shieldReflected >= _shieldReflectMax) break;
            Vector2 from = bullet.transform.position;
            Vector2 to = from - pos;
            if (to.sqrMagnitude > _shieldRadius * _shieldRadius) continue;
            if (Vector2.Angle(_dashDir, to) > _shieldAngle * 0.5f) continue; // 방패 앞쪽만

            // 탄 모양 그대로 금빛으로 되돌려 보낸다
            var sr = bullet.GetComponentInChildren<SpriteRenderer>();
            Sprite sprite = sr != null ? sr.sprite : null;
            bullet.ReleaseSelf();
            _shieldReflected++;
            reflectedThisFrame = true;

            var target = HomingMissile.FindNearestEnemy(from);
            Vector2 outDir = to.sqrMagnitude > 0.0001f ? to.normalized : _dashDir; // 방패에서 튕겨 나가는 방향
            var style = new HomingMissile.Style
            {
                speed = 14f, turnRate = 720f, lifeTime = 2f, trailTime = 0.2f, trailWidth = 0.1f,
                bodyColor = new Color(1f, 0.9f, 0.5f),
                trailHead = new Color(1f, 0.9f, 0.5f), trailTail = new Color(1f, 0.6f, 0.2f),
            };
            float rate = _shieldReflectRate;
            HomingMissile.Launch(from, outDir, target, _player, rate, sprite != null ? sprite : Resources.Load<Sprite>("UI/AmmoBullet"),
                                 EffectMaterial, _player.CharSprite != null ? _player.CharSprite.sortingLayerID : 0, style,
                                 (enemy, col, point, dir) =>
                                 {
                                     HitEnemy(enemy, point, rate, AttackType.Dash);
                                     _player.NotifyAttackHit(enemy, AttackType.Dash);
                                     PlayHitSound();
                                 });
            VFXManager.Instance.Play("ShieldBlockVFX", from); // 방패에 막힌 자리에서 하얀 섬광
        }
        _bulletBuffer.Clear();

        if (reflectedThisFrame)
        {
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_Parry", 1.35f, 0.55f); // 방패에 "챙"
            if (_shieldVisual != null) _shieldVisual.transform.DOPunchScale(Vector3.one * 0.2f, 0.1f, 1);
        }
    }

    // 빛나는 이펙트용 그리기 설정 (총알 궤적과 같은 것, 조명 영향 없음)
    Material EffectMaterial
    {
        get
        {
            if (_effectMaterial == null)
            {
                var tracer = Resources.Load<GameObject>("VFX/BulletTracerVFX");
                var sr = tracer != null ? tracer.GetComponentInChildren<SpriteRenderer>(true) : null;
                _effectMaterial = sr != null ? sr.sharedMaterial : null;
            }
            return _effectMaterial;
        }
    }

    /// <summary>공격을 시작할 때 호출. 다음 공격 강화가 준비돼 있으면 소모하고 배율을 돌려준다 (없으면 1)</summary>
    public float ConsumeAttackEmpower()
    {
        if (!_isDashEmpowerReady) return 1f;
        SetDashEmpowerReady(false);
        return 1f + _dashEmpowerBonus;
    }

    // 준비된 동안은 캐릭터 색을 살짝 바꿔서 알려준다
    void SetDashEmpowerReady(bool ready)
    {
        _isDashEmpowerReady = ready;
        if (_player != null && _player.CharSprite != null)
            _player.CharSprite.color = ready ? _dashEmpowerTint : Color.white;
    }

    /// <summary>순간이동: 미끄러지지 않고 바로 이동 + 도착 지점 주변 탄환 제거 (이동 중 무적 없음)</summary>
    public IEnumerator BlinkRoutine()
    {
        _player.RaiseDashStarted();

        Vector2 start = transform.position;
        Vector2 toMouse = Utils.GetMousePos() - start;
        float dist = Mathf.Min(_player.DashDistance, toMouse.magnitude);
        Vector2 target = _player.ClampToMap(start + (toMouse.sqrMagnitude > 0.0001f ? toMouse.normalized : Vector2.right) * dist);

        SoundManager.Instance.PlaySFXVaried("SFX/Gen_Blink", 0.05f);
        VFXManager.Instance.Play("BlinkStartVFX", start);   // 펑 하고 사라지고
        _player.TeleportTo(target);

        VFXManager.Instance.ClearBulletsInRadius(target, _blinkClearRadius);
        VFXManager.Instance.Play("LightHitVFX", target);    // 반짝 하고 나타난다
        _player.RaiseDashEnded(); // 대쉬 끝 처리(OnDashFinished)는 이 코루틴이 끝난 뒤 PlayerController가 부른다

        // 도착 순간 하얗게 번쩍
        _player.SetFlash(1f);
        yield return new WaitForSeconds(0.06f);
        _player.SetFlash(0f);

        // 이동 중 무적은 없지만, 아티팩트로 받은 "대쉬 후 무적"은 그대로 준다
        if (_player.ExtraDashInvincibleTime > 0)
            _player.StartInvincible(_player.ExtraDashInvincibleTime);
    }

    // ══ 특수기 ═════════════════════════════════════════════════

    /// <summary>고른 특수기 강화의 동작 (RabbitSwordSkills.SuperRoutine이 이어서 실행한다)</summary>
    public IEnumerator SuperRoutine()
    {
        switch (_superStyle)
        {
            case SuperStyle.Charge: return SuperChargeRoutine();
            case SuperStyle.Spin: return SuperSpinRoutine();
            case SuperStyle.Parry: return SuperParryRoutine();
            case SuperStyle.SwordPlant: return SuperPlantRoutine();
            default: return null;
        }
    }

    // 모아베기: 누르고 있는 동안 단계가 오르고, 떼면 벤다
    IEnumerator SuperChargeRoutine()
    {
        _player.IsAttacking = true;
        _player.BeginEmpoweredAttack();
        Sword.SuperWindup(); // 모으는 동안 준비 자세로 칼을 잡고 있다가
        _player.SetMoveSpeedRate(Sword.SuperChargeSpeedRate);

        // 모으기 시작: "띵" + 몸에 작은 빛 (단계가 오를수록 소리는 높게, 빛은 크게)
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.9f, 0.7f);
        ClearAttached(ref _chargeGlow);
        _chargeGlow = SpawnAttached("ChargeGlow", 0.6f);

        float held = 0f, blinkTimer = 0f;
        int stage = 1;
        bool white = false;
        while (held < _chargeMaxHold && !_player.IsGameOver && _player.IsSuperKeyHeld)
        {
            held += Time.deltaTime;
            int next = 1 + Mathf.Min(_chargeDamage.Length - 1, (int)(held / _chargeStageTime));
            if (next != stage)
            {
                stage = next;
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.9f + 0.3f * (stage - 1));
                if (_chargeGlow != null) _chargeGlow.transform.localScale = Vector3.one * (0.6f + 0.35f * (stage - 1));
                FloatingTextManager.Instance.ShowItemEffect($"{stage}단계", new Color(1f, 0.85f, 0.3f), transform.position);
            }

            // 단계가 오를수록 빠르게 깜빡임
            blinkTimer += Time.deltaTime;
            if (blinkTimer >= 0.14f / stage)
            {
                blinkTimer = 0f;
                white = !white;
                _player.SetFlash(white ? 0.8f : 0f);
            }
            yield return null;
        }

        _player.SetFlash(0f);
        _player.SetMoveSpeedRate(1f);
        ClearAttached(ref _chargeGlow);
        if (_player.IsGameOver)
        {
            Sword.SuperAnimEnd();
            _player.EndAttack();
            yield break;
        }

        int i = Mathf.Clamp(stage - 1, 0, _chargeDamage.Length - 1);
        _player.SetDamageMultiplier(_chargeDamage[i]);
        bool done = false;
        Sword.SuperSwing(); // 떼는 순간 휘두르기
        _player.Attack.SuperAttackStart(() => done = true, _chargeRange[Mathf.Min(i, _chargeRange.Length - 1)]);
        yield return new WaitUntil(() => done);
        _player.SetDamageMultiplier(1f);

        yield return new WaitForSeconds(0.3f);
        _player.EndAttack();
    }

    // 회전베기: 주변을 여러 번 베고, 닿은 탄환을 지운다 (움직이면서 가능)
    IEnumerator SuperSpinRoutine()
    {
        _player.IsAttacking = true;
        _player.BeginEmpoweredAttack();

        float m = _player.RangeFor(SKILL.SUPER);
        for (int i = 0; i < _spinCount; i++)
        {
            Vector2 c = transform.position;
            Sword.SuperSwing(); // 한 바퀴마다 휘두르기 모션
            var vfx = VFXManager.Instance.Play("SpinVFX", c, Quaternion.Euler(0f, 0f, i * 120f));
            if (vfx != null) vfx.transform.localScale = Vector3.one * m;
            // 바퀴마다 조금씩 높아지는 칼 소리 (슝-슝-슝↑)
            SoundManager.Instance.PlaySFXPitch(i == 0 ? "SFX/Player_StrongSword" : "SFX/Player_Sword", 1.1f + 0.12f * i);

            VFXManager.Instance.ClearBulletsInRadius(c, _spinBulletClearRadius * m);
            HitArea(c, _spinRadius * m, _spinDamageRate, AttackType.Super);
            yield return new WaitForSeconds(_spinInterval);
        }

        _player.EndAttack();
    }

    // 받아치기: 자세 중에 맞으면 피해 대신 반격
    IEnumerator SuperParryRoutine()
    {
        _player.IsAttacking = true;
        _isParrying = true;
        _parrySucceeded = false;
        Sword.SuperWindup(); // 자세를 잡는 동안 칼을 잡고 기다린다
        _player.SetMoveSpeedRate(_parryMoveRate);
        _player.SetFlash(0.6f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.75f, 0.7f); // 낮은 "띵" = 자세를 잡았다

        float t = 0f;
        while (t < _parryWindow && !_parrySucceeded && !_player.IsGameOver)
        {
            t += Time.deltaTime;
            yield return null;
        }

        _isParrying = false;
        _player.SetFlash(0f);
        _player.SetMoveSpeedRate(1f);

        if (_parrySucceeded && !_player.IsGameOver)
        {
            // 반격: 잠깐 무적 + 주변 탄환 정리 + 앞쪽 크게 베기
            _player.StartInvincible(_parryInvincibleTime);
            VFXManager.Instance.ClearBulletsInRadius(transform.position, 2f);
            SoundManager.Instance.PlaySFX("SFX/Gen_Parry");                 // "챙!"
            VFXManager.Instance.Play("ParryVFX", transform.position);       // 칼끼리 부딪히는 X자 섬광
            VFXManager.Instance.Play("FlashVFX", transform.position);
            FloatingTextManager.Instance.ShowItemEffect("받아치기!", new Color(1f, 0.85f, 0.3f), transform.position);
            IngameManager.Instance.ShakeCamera(0.12f, 0.15f);

            _player.BeginEmpoweredAttack();
            _player.SetDamageMultiplier(_parryCounterRate);
            bool done = false;
            Sword.SuperSwing(); // 받아친 순간 휘두르기
            _player.Attack.SuperAttackStart(() => done = true, 1.2f);
            yield return new WaitUntil(() => done);
            _player.SetDamageMultiplier(1f);

            // 성공 보상: 쿨타임 크게 감소
            _player.RefundSuperCooldown(_parrySuccessRefund);
        }
        else
        {
            // 실패: 벌칙이 있으면 쿨타임이 길어진다 (지금은 0 = 그대로). 헛손질 "툭" + "빗나감…"
            Sword.SuperAnimEnd(); // 휘두르지 않고 자세를 푼다
            if (_parryFailPenalty > 0f) _player.ExtendSuperCooldown(_parryFailPenalty);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.5f, 0.5f);
            FloatingTextManager.Instance.ShowItemEffect("빗나감…", new Color(0.65f, 0.65f, 0.7f), transform.position);
        }

        yield return new WaitForSeconds(0.15f);
        _player.EndAttack();
    }

    /// <summary>PlayerController.DamageTaken → RabbitSwordSkills.TryBlockHit에서 호출: 받아치기 자세 중이면 성공 처리하고 true</summary>
    public bool TryParry()
    {
        if (!_isParrying || _player.IsGameOver) return false;
        _isParrying = false;
        _parrySucceeded = true;
        return true;
    }

    // 검 꽂기: 발밑에 검을 꽂아 일정 시간 주변 적에게 반복 피해
    IEnumerator SuperPlantRoutine()
    {
        _player.IsAttacking = true;
        _player.BeginEmpoweredAttack();
        Sword.SuperSwing(); // 꽂는 순간 내려치기 (휘두르기 프레임부터)
        SoundManager.Instance.PlaySFX("SFX/Gen_SwordPlant");               // "쿵-징"
        VFXManager.Instance.Play("GroundHitVFX", transform.position);       // 땅이 갈라지는 먼지
        IngameManager.Instance.ShakeCamera(0.1f, 0.1f);

        var prefab = Resources.Load<GameObject>("VFX/PlantedSword");
        if (prefab != null)
        {
            // 쓴 순간의 "다음 공격 강화"를 검에 실어 보낸다 (검은 4초 동안 나중에 때리므로)
            var go = Instantiate(prefab, transform.position, Quaternion.identity);
            if (go.TryGetComponent(out PlayerSwordZone zone))
                zone.Begin(this, _plantRadius * _player.RangeFor(SKILL.SUPER), _plantDuration, _plantTickInterval,
                           _plantDamageRate, _player.AttackEmpowerRate);
        }

        yield return new WaitForSeconds(0.25f);
        _player.EndAttack();
    }

    // ══ 필살기 ═════════════════════════════════════════════════
    // 연속 일섬: 기본 일섬(유리 깨기) 뒤에 추가 섬격 (RabbitSwordSkills가 기본 피해를 준 뒤 OnSpecialDamageDealt를 부른다)
    // 섬광 질주 · 하늘 가르기 · 영검 해방: 기본 필살기를 통째로 대신한다 (SpecialOverrideRoutine)

    public bool OverridesSpecial => _specialStyle == SpecialStyle.FlashDash || _specialStyle == SpecialStyle.SkySplit || _specialStyle == SpecialStyle.SpiritBlade;

    public IEnumerator SpecialOverrideRoutine() => _specialStyle switch
    {
        SpecialStyle.FlashDash => FlashDashRoutine(),
        SpecialStyle.SkySplit => SkySplitRoutine(),
        _ => SpiritBladeStartRoutine(),
    };

    float SpecialMul => 1f + _player.SpecialDamageBonus;

    /// <summary>기본 일섬 피해가 들어간 순간 (유리 깨기 연출 중)</summary>
    public void OnSpecialDamageDealt()
    {
        if (_specialStyle == SpecialStyle.MultiSlash)
            StartCoroutine(MultiSlashRoutine());
    }

    // 연속 일섬: 첫 일섬 뒤에 추가 섬격 (연출이 화면을 덮고 있어도 진행되게 Realtime)
    IEnumerator MultiSlashRoutine()
    {
        for (int i = 0; i < _multiSlashCount; i++)
        {
            yield return new WaitForSecondsRealtime(_multiSlashInterval);
            SoundManager.Instance.PlaySFXPitch("SFX/Player_SwordOneSlash", 1.1f + 0.08f * i); // 벨 때마다 조금씩 높게
            if (Sword != null) Sword.DealSpecialHit(_multiSlashExtraRate);
            IngameManager.Instance.ShakeCamera(0.06f, 0.1f);
        }
    }

    // ── 필살기 공용 연출 ─────────────────────────────────────
    readonly List<GameObject> _specialTemp = new(); // 연출용 임시 오브젝트 (노드 이동으로 끊기면 지운다)

    GameObject Temp(GameObject go) { _specialTemp.Add(go); return go; }

    void ClearSpecialTemp()
    {
        foreach (var go in _specialTemp) if (go != null) Destroy(go);
        _specialTemp.Clear();
    }

    LineRenderer MakeLine(Transform parent, float width, Color color, int order)
    {
        var go = new GameObject("Line");
        if (parent != null) go.transform.SetParent(parent, false);
        var line = go.AddComponent<LineRenderer>();
        if (EffectMaterial != null) line.sharedMaterial = EffectMaterial;
        var body = _player.CharSprite;
        if (body != null) line.sortingLayerID = body.sortingLayerID;
        line.sortingOrder = order;
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.numCapVertices = 4;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        return line;
    }

    // a→b 빛줄기가 번쩍였다가 가늘어지며 사라진다 (돌진 궤적, 큰 베기)
    IEnumerator SlashLine(Vector2 a, Vector2 b, float width, float life, Color color)
    {
        var root = Temp(new GameObject("SlashLine"));
        var glow = MakeLine(root.transform, width * 2.2f, color, 20);
        var core = MakeLine(root.transform, width * 0.6f, Color.white, 21);
        glow.SetPosition(0, a); glow.SetPosition(1, b);
        core.SetPosition(0, a); core.SetPosition(1, b);
        float t = 0f;
        while (t < life && root != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            float w = Mathf.Clamp01(t / 0.04f) * (1f - k * k);
            glow.widthMultiplier = width * 2.2f * w;
            core.widthMultiplier = width * 0.6f * w;
            glow.startColor = glow.endColor = new Color(color.r, color.g, color.b, 0.6f * (1f - k));
            core.startColor = core.endColor = new Color(1f, 1f, 1f, 1f - k);
            yield return null;
        }
        if (root != null) Destroy(root);
    }

    // 지금 모습 그대로 잔상을 남기고 흐려지게
    IEnumerator Afterimage(Vector2 pos, float life = 0.3f)
    {
        var body = _player.CharSprite;
        if (body == null) yield break;
        var go = Temp(new GameObject("Afterimage"));
        go.transform.position = new Vector3(pos.x, pos.y, 0f) + (body.transform.position - transform.position);
        go.transform.localScale = body.transform.lossyScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = body.sprite;
        sr.flipX = body.flipX;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder - 1;
        Color c = new Color(0.7f, 0.9f, 1f, 0.6f);
        float t = 0f;
        while (t < life && go != null)
        {
            t += Time.deltaTime;
            sr.color = new Color(c.r, c.g, c.b, c.a * (1f - t / life));
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // 화면(카메라에 보이는 범위) 안의 살아 있는 적
    static List<EnemyBase> EnemiesOnScreen()
    {
        var list = new List<EnemyBase>();
        var cam = Camera.main;
        foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
        {
            if (e.IsDead || !e.gameObject.activeInHierarchy) continue;
            if (cam != null)
            {
                Vector3 v = cam.WorldToViewportPoint(e.transform.position);
                if (v.x < -0.05f || v.x > 1.05f || v.y < -0.05f || v.y > 1.05f) continue;
            }
            list.Add(e);
        }
        return list;
    }

    // 화면을 가로지르는 큰 X자 베기 + 화면 안의 모든 적에게 피해
    void ScreenXSlash(float rate)
    {
        var cam = Camera.main;
        Vector2 c = cam != null ? (Vector2)cam.transform.position : (Vector2)transform.position;
        float h = cam != null ? cam.orthographicSize : 5f;
        float w = cam != null ? h * cam.aspect : 9f;
        Color color = new Color(0.75f, 0.9f, 1f);
        StartCoroutine(SlashLine(c + new Vector2(-w, h), c + new Vector2(w, -h), 0.35f, 0.45f, color));
        StartCoroutine(SlashLine(c + new Vector2(-w, -h), c + new Vector2(w, h), 0.35f, 0.45f, color));

        foreach (var e in EnemiesOnScreen())
        {
            int damage = Mathf.Max(1, Mathf.RoundToInt(_player.DamageReturn(AttackType.Special) * rate * SpecialMul));
            e.DamageTaken(damage, AttackType.Special);
            IngameManager.Instance.Flash(e.CharSprite, 0.3f);
            DamageTextManager.Instance.ShowSpecial(damage, e.transform.position);
            VFXManager.Instance.Play("SlashBurstVFX", e.transform.position);
            _player.NotifyAttackHit(e, AttackType.Special);
        }
        SoundManager.Instance.PlaySFX("SFX/Player_SwordOneSlash");
        SoundManager.Instance.PlaySFX("SFX/HeavyHit", 0.7f);
        DOTween.Complete(IngameManager.CamShakeId);
        IngameManager.Instance.ShakeCamera(0.3f, 0.3f);
    }

    void HitEnemySpecial(EnemyBase enemy, Vector2 from, float rate)
    {
        if (enemy == null || enemy.IsDead) return;
        HitEnemy(enemy, from, rate * SpecialMul, AttackType.Special);
        _player.NotifyAttackHit(enemy, AttackType.Special);
    }

    // ── 필살기 강화: 섬광 질주 ───────────────────────────────
    // 화면의 적들 사이를 잔상을 남기며 순간이동하듯 오가며 적마다 여러 번 베고, 제자리로 돌아와 큰 X자 베기로 마무리 (내내 무적)
    IEnumerator FlashDashRoutine()
    {
        _player.IsAttacking = true;
        _player.PushInvincible();
        _player.SetControllable(false);
        Vector2 home = transform.position;

        // 자세: 하얗게 번쩍
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 1.2f, 0.8f);
        _player.SetFlash(1f);
        yield return new WaitForSeconds(_flashStanceTime);
        _player.SetFlash(0f);

        // 가까운 적부터 이어 가며 (최대 _flashMaxTargets명)
        var remaining = EnemiesOnScreen();
        Vector2 cur = home;
        int visited = 0;
        while (remaining.Count > 0 && visited < _flashMaxTargets)
        {
            EnemyBase target = remaining[0];
            float best = float.MaxValue;
            foreach (var e in remaining)
            {
                float d = ((Vector2)e.transform.position - cur).sqrMagnitude;
                if (d < best) { best = d; target = e; }
            }
            remaining.Remove(target);
            if (target == null || target.IsDead) continue;
            visited++;

            // 적 옆(들어온 쪽)으로 순간이동
            Vector2 tp = target.transform.position;
            Vector2 side = cur - tp;
            side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector2.left;
            Vector2 dest = _player.ClampToMap(tp + side * 0.9f);
            StartCoroutine(Afterimage(cur));
            StartCoroutine(SlashLine(cur, dest, 0.12f, 0.2f, new Color(0.75f, 0.9f, 1f)));
            _player.TeleportTo(dest);
            SoundManager.Instance.PlaySFXPitch("SFX/Player_Dash", 1.4f, 0.6f);
            cur = dest;

            for (int k = 0; k < _flashSlashCount; k++)
            {
                yield return new WaitForSeconds(_flashSlashInterval);
                if (target == null || target.IsDead) break;
                HitEnemySpecial(target, cur, _flashSlashRate);
                Vector2 ep = target.transform.position;
                Vector2 off = Random.insideUnitCircle * 0.6f;
                StartCoroutine(SlashLine(ep + off, ep - off, 0.08f, 0.15f, Color.white));
                SoundManager.Instance.PlaySFXPitch("SFX/Player_Sword", 1.2f + 0.1f * k, 0.8f);
            }
            yield return new WaitForSeconds(_flashSlashInterval);
        }

        // 제자리로 돌아와 큰 X자 베기
        StartCoroutine(Afterimage(cur));
        StartCoroutine(SlashLine(cur, home, 0.12f, 0.2f, new Color(0.75f, 0.9f, 1f)));
        _player.TeleportTo(home);
        yield return new WaitForSeconds(0.12f);
        ScreenXSlash(_flashFinishRate);

        _player.StartInvincible(0.5f);
        _player.PopInvincible();
        if (!_player.IsGameOver) _player.SetControllable(true);
        _player.EndAttack();
    }

    // ── 필살기 강화: 하늘 가르기 ─────────────────────────────
    // 하늘로 뛰어올라 사라졌다가 커서 위치로 내려찍는다. 떨어진 자리에 충격파, 사방으로 갈라진 균열이 잠시 뒤 터진다
    IEnumerator SkySplitRoutine()
    {
        _player.IsAttacking = true;
        _player.PushInvincible();
        _player.SetControllable(false);
        var body = _player.CharSprite;

        // 1) 뛰어오르기: 몸을 숨기고 잔상이 위로 솟는다
        Vector2 start = transform.position;
        VFXManager.Instance.Play("DashDustVFX", start);
        SoundManager.Instance.PlaySFXPitch("SFX/Player_Dash", 0.8f);
        if (body != null) body.enabled = false;
        var rise = Temp(new GameObject("SkyRise"));
        var riseSr = rise.AddComponent<SpriteRenderer>();
        if (body != null)
        {
            riseSr.sprite = body.sprite; riseSr.flipX = body.flipX;
            riseSr.sortingLayerID = body.sortingLayerID; riseSr.sortingOrder = body.sortingOrder;
            rise.transform.localScale = body.transform.lossyScale;
        }
        Vector3 bodyOffset = body != null ? body.transform.position - transform.position : Vector3.zero;
        float t = 0f;
        while (t < _skyRiseTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / _skyRiseTime);
            rise.transform.position = (Vector3)start + bodyOffset + Vector3.up * (9f * k * k);
            yield return null;
        }
        Destroy(rise);

        // 2) 조준: 커서 위치에 떨어질 자리 표시 (커서를 따라간다)
        var ringSprite = Resources.Load<Sprite>("UI/GrenadeRing");
        var mark = Temp(new GameObject("SkyMark")).AddComponent<SpriteRenderer>();
        mark.sprite = ringSprite;
        if (EffectMaterial != null) mark.sharedMaterial = EffectMaterial;
        if (body != null) mark.sortingLayerID = body.sortingLayerID;
        mark.sortingOrder = 2;
        mark.color = new Color(0.75f, 0.9f, 1f, 0.9f);
        float radius = _skyImpactRadius * _player.RangeFor(SKILL.SPECIAL);
        float ringSize = ringSprite != null ? Mathf.Max(0.01f, ringSprite.bounds.size.x) : 1f;
        mark.transform.localScale = Vector3.one * (radius * 2f / ringSize);
        Vector2 target = _player.ClampToMap(Utils.GetMousePos());
        t = 0f;
        while (t < _skyAimTime)
        {
            t += Time.deltaTime;
            target = _player.ClampToMap(Utils.GetMousePos());
            mark.transform.position = target;
            mark.transform.Rotate(0f, 0f, -120f * Time.deltaTime);
            yield return null;
        }

        // 3) 내려찍기
        SoundManager.Instance.PlaySFXPitch("SFX/Player_StrongSword", 0.8f);
        var fall = Temp(new GameObject("SkyFall"));
        var fallSr = fall.AddComponent<SpriteRenderer>();
        if (body != null)
        {
            fallSr.sprite = body.sprite; fallSr.flipX = body.flipX;
            fallSr.sortingLayerID = body.sortingLayerID; fallSr.sortingOrder = body.sortingOrder;
            fall.transform.localScale = body.transform.lossyScale;
        }
        t = 0f;
        while (t < _skyFallTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / _skyFallTime);
            fall.transform.position = (Vector3)target + bodyOffset + Vector3.up * (9f * (1f - k));
            yield return null;
        }
        Destroy(fall);
        Destroy(mark.gameObject);
        _player.TeleportTo(target);
        if (body != null) body.enabled = true;

        // 4) 충격: 범위 피해 + 충격파 + 큰 흔들림
        HitArea(target, radius, _skyImpactRate * SpecialMul, AttackType.Special);
        VFXManager.Instance.Play("GroundHitVFX", target);
        VFXManager.Instance.Play("ExplosionVFX", target);
        var wave = VFXManager.Instance.Play("SpringShockwave", target);
        if (wave != null) wave.transform.localScale = Vector3.one * (radius / 1.5f);
        SoundManager.Instance.PlaySFX("SFX/HeavyHit");
        SoundManager.Instance.PlaySFX("SFX/Gen_SwordPlant");
        DOTween.Complete(IngameManager.CamShakeId);
        IngameManager.Instance.ShakeCamera(0.35f, 0.35f);

        // 5) 균열: 사방으로 갈라졌다가 잠시 뒤 균열을 따라 터진다
        StartCoroutine(CracksRoutine(target));

        _player.StartInvincible(0.5f);
        _player.PopInvincible();
        if (!_player.IsGameOver) _player.SetControllable(true);
        _player.EndAttack();
    }

    IEnumerator CracksRoutine(Vector2 center)
    {
        var root = Temp(new GameObject("SkyCracks"));
        var lines = new List<(LineRenderer line, Vector2 end)>();
        float baseAngle = Random.Range(0f, 360f);
        for (int i = 0; i < _skyCrackCount; i++)
        {
            float a = (baseAngle + 360f / _skyCrackCount * i + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            Vector2 end = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * _skyCrackLength * Random.Range(0.8f, 1.1f);
            var line = MakeLine(root.transform, 0.12f, new Color(0.1f, 0.12f, 0.2f, 0.9f), 1);
            line.SetPosition(0, center);
            line.SetPosition(1, center);
            lines.Add((line, end));
        }

        // 갈라지며 뻗어 나감
        float t = 0f;
        while (t < 0.12f && root != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.12f);
            foreach (var (line, end) in lines) line.SetPosition(1, Vector2.Lerp(center, end, k));
            yield return null;
        }

        // 빛이 새어 나오며 깜빡이다가
        t = 0f;
        while (t < _skyCrackDelay && root != null)
        {
            t += Time.deltaTime;
            Color c = Color.Lerp(new Color(0.1f, 0.12f, 0.2f, 0.9f), new Color(0.75f, 0.9f, 1f, 1f), Mathf.PingPong(t * 10f, 1f));
            foreach (var (line, _) in lines) line.startColor = line.endColor = c;
            yield return null;
        }
        if (root == null) yield break;

        // 균열을 따라 터짐: 균열 위의 적에게 추가 피해 (한 적은 한 번만)
        var hit = new HashSet<EnemyBase>();
        float width = _skyCrackWidth * _player.RangeFor(SKILL.SPECIAL);
        foreach (var (line, end) in lines)
        {
            Vector2 dir = end - center;
            float len = dir.magnitude;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            foreach (var col in Physics2D.OverlapBoxAll(center + dir * 0.5f, new Vector2(len, width), angle))
            {
                if (!col.TryGetComponent(out EnemyHitbox _)) continue;
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hit.Add(enemy)) continue;
                HitEnemySpecial(enemy, center, _skyCrackRate);
            }
            StartCoroutine(SlashLine(center, end, 0.35f, 0.3f, new Color(0.75f, 0.9f, 1f)));
        }
        SoundManager.Instance.PlaySFX("SFX/AreaDamage", 0.8f);
        IngameManager.Instance.ShakeCamera(0.15f, 0.15f);
        Destroy(root);
    }

    // ── 필살기 강화: 영검 해방 ───────────────────────────────
    // 일정 시간 검이 빛의 검으로: 기본기마다 검기가 날아가고, 특수기 쿨타임이 절반. 끝날 때 남은 힘으로 화면을 한 번 더 벤다
    float _bladeUntil;
    bool _bladeOn;
    GameObject _bladeAura;
    static readonly Color BladeTint = new Color(0.8f, 0.95f, 1f);

    public bool SpiritBladeActive => _bladeOn && Time.time < _bladeUntil;

    IEnumerator SpiritBladeStartRoutine()
    {
        _player.IsAttacking = true;
        SoundManager.Instance.PlaySFX("SFX/Player_SpecialCharge");
        float t = 0f;
        bool white = false;
        while (t < _bladeChargeTime)
        {
            t += 0.06f;
            white = !white;
            _player.SetFlash(white ? 1f : 0f);
            yield return new WaitForSeconds(0.06f);
        }
        _player.SetFlash(0f);
        _player.EndAttack();
        if (_player.IsGameOver) yield break;

        _bladeOn = true;
        _bladeUntil = Time.time + _bladeDuration;
        VFXManager.Instance.Play("PowerBurstVFX", transform.position);
        SoundManager.Instance.PlaySFX("SFX/Gen_Buff");
        SoundManager.Instance.PlaySFX("SFX/Player_StrongSword");
        IngameManager.Instance.ShakeCamera(0.2f, 0.18f);
        ClearAttached(ref _bladeAura);
        _bladeAura = SpawnAttached("MoonAura");
        if (_player.CharSprite != null) _player.CharSprite.color = BladeTint;
    }

    void Update()
    {
        if (_bladeOn && Time.time >= _bladeUntil) EndSpiritBlade(finish: true);
    }

    /// <summary>
    /// 기본기를 쓸 때 (RabbitSwordSkills): 영검 해방 중이면 커서 쪽으로 검기.
    /// 피해 = 기본기 피해 + 필살기 피해의 일부, 필살기 적중으로 알린다 (젖은 리본 등)
    /// </summary>
    public void OnBasicStarted()
    {
        if (!SpiritBladeActive) return;
        Vector2 from = _player.Attack != null ? (Vector2)_player.Attack.transform.position : (Vector2)transform.position;
        Vector2 dir = Utils.GetMousePos() - from;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        float rate = _bladeWaveRate + (Sword != null ? Sword.SpecialRate * _bladeSpecialShare : 0f);
        var wave = VFXManager.Instance.Play("SwordWaveVFX", from, Quaternion.Euler(0f, 0f, angle));
        if (wave != null && wave.TryGetComponent(out PlayerProjectile proj))
        {
            wave.transform.localScale = Vector3.one * 1.7f;
            proj.Launch(_player, dir, _bladeWaveSpeed, _bladeWaveRange, 1f, rate, AttackType.Special, BladeWaveHit);
        }

        // 쏠 때: 빛 번쩍 + 묵직한 소리 + 살짝 흔들림
        VFXManager.Instance.Play("FlashVFX", from + dir * 0.6f);
        StartCoroutine(SlashLine(from, from + dir * 2.2f, 0.12f, 0.25f, BladeTint));
        SoundManager.Instance.PlaySFXPitch("SFX/Player_StrongSword", Random.Range(1.15f, 1.3f), 0.55f);
        IngameManager.Instance.ShakeCamera(0.05f, 0.06f);
    }

    int _bladeHitFrame = -1;

    // 검기에 맞았을 때: 빛 폭발 + 적을 밀어내듯 번쩍, 한 프레임에 한 번만 흔들기
    void BladeWaveHit(EnemyBase enemy, Vector2 dir)
    {
        Vector2 pos = enemy.transform.position;
        VFXManager.Instance.Play("SlashBurstVFX", pos);
        VFXManager.Instance.Play("SpecialHit", pos);
        IngameManager.Instance.Flash(enemy.CharSprite, 0.15f);
        float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + Random.Range(-25f, 25f);
        Vector2 cross = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * 1.1f;
        StartCoroutine(SlashLine(pos - cross, pos + cross, 0.1f, 0.2f, BladeTint));

        if (_bladeHitFrame == Time.frameCount) return;
        _bladeHitFrame = Time.frameCount;
        IngameManager.Instance.ShakeCamera(0.1f, 0.12f);
        SoundManager.Instance.PlaySFXPitch("SFX/Player_SwordHit", 0.8f, 0.7f);
    }

    /// <summary>특수기를 쓸 때 (RabbitSwordSkills): 영검 해방 중이면 쿨타임 일부를 돌려받는다</summary>
    public void OnSuperStarted()
    {
        if (SpiritBladeActive) _player.RefundSuperCooldown(_bladeSuperRefund);
    }

    void EndSpiritBlade(bool finish)
    {
        if (!_bladeOn) return;
        _bladeOn = false;
        ClearAttached(ref _bladeAura);
        if (_player.CharSprite != null && _player.CharSprite.color == BladeTint) _player.CharSprite.color = Color.white;
        if (finish && !_player.IsGameOver) ScreenXSlash(_bladeFinishRate); // 남은 힘으로 마지막 한 번
    }
}
