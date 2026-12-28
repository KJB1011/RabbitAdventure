using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Defines;

/// <summary>
/// 토끼 검사의 스킬과 강화 (총잡이·마법사와 같은 구조: 한 클래스에 스킬과 강화가 함께 있다).
///   기본기 : 앞을 벤다 (모양은 PlayerAttack, 강화로 찌르기·3연타 등으로 바뀐다)
///   특수기 : 잠시 힘을 모아 앞을 크게 벤다
///   필살기 : 화면이 유리처럼 깨지는 연출과 함께 화면의 모든 적을 벤다
///
/// 강화는 같은 보석 3개를 박으면 SkillGemManager → PlayerController → ApplyUpgrade 순서로 켜진다.
/// 특수기 애니메이션(준비 자세에서 붙잡았다가 휘두르기)도 검사만 쓰므로 여기에 있다.
/// </summary>
public class RabbitSwordSkills : CharacterSkills
{
    enum SuperStyle { Normal, Charge, Spin, Parry, SwordPlant }
    enum SpecialStyle { Normal, MultiSlash, FlashDash, SkySplit, SpiritBlade }

    [Header("특수기")]
    [SerializeField] float _superChargeTime = 0.5f;
    [SerializeField] float _superDamageRate = 8f;
    [SerializeField, Range(0f, 1f)] float _superChargeSpeedRate = 0.5f; // 특수기 차징 중 이동속도 배율 (0.5 = 절반)

    [Header("필살기")]
    [SerializeField] float _specialDamageMultiplier = 30f;
    [SerializeField] float _specialInvincibleDelay = 1.5f;   // 차징 시간 (이후 연출 동안 무적)
    [SerializeField] float _afterEffectInvincibleTime = 0.5f; // 연출이 끝나고 화면이 걷힌 뒤 추가 무적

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
    [SerializeField] float _dashHasteBonus = 0.3f;      // 회피 후 공격 속도 증가 (비율)
    [SerializeField] float _dashHasteTime = 2f;         // 지속 시간 (다시 회피하면 처음부터)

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
    [SerializeField] float _chargeStageTime = 0.75f;     // 한 단계 모으는 시간
    [SerializeField] float _chargeMaxHold = 2.1f;        // 이 시간이 지나면 떼지 않아도 자동으로 벤다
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
    [SerializeField] float _multiStanceTime = 0.3f;      // 자세를 잡는 시간 (누른 순간부터 무적, 적은 멈춘다)
    [SerializeField] float _multiFirstRate = 22f;        // 화면을 가르는 큰 참격
    [SerializeField] float _multiFollowDelay = 1f;       // 큰 참격 뒤 추가타가 터질 때까지
    [SerializeField] int _multiSlashCount = 5;           // 추가타 횟수
    [SerializeField] float _multiSlashRate = 4f;         // 추가타 한 번마다
    [SerializeField] float _multiSlashInterval = 0.08f;

    [Header("필살기 강화: 섬광 질주")]
    [SerializeField] float _flashStanceTime = 0.2f;
    [SerializeField] int _flashMaxTargets = 6;
    [SerializeField] int _flashSlashCount = 3;           // 적마다 베는 횟수
    [SerializeField] float _flashMoveTime = 0.05f;       // 적을 가로질러 지나가는 시간
    [SerializeField] float _flashSlashInterval = 0.07f;  // 지나간 뒤 다음 베기까지
    [SerializeField] float _flashPassDistance = 1.7f;    // 적을 지나쳐서 멈추는 거리
    [SerializeField] float _flashSlashRate = 6f;
    [SerializeField] float _flashFinishRate = 12f;       // 마지막 X자 베기 (화면의 모든 적)

    [Header("필살기 강화: 하늘 가르기")]
    [SerializeField] float _skyRiseTime = 0.3f;
    [SerializeField] float _skyAimTime = 1.05f;          // 떨어질 자리를 커서로 고르는 시간
    [SerializeField] float _skyFallTime = 0.15f;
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
    [SerializeField] float _bladeWaveRate = 1f;          // 기본기를 쓸 때 나가는 검기
    [SerializeField] float _bladeWaveCooldown = 1f;      // 검기 내부 쿨타임
    [Tooltip("검기에 보너스로 붙는 필살기 피해의 비율")]
    [SerializeField] float _bladeSpecialShare = 0.03f;
    [SerializeField] float _bladeWaveSpeed = 14f;
    [SerializeField] float _bladeWaveRange = 8f;
    [SerializeField] float _bladeSuperRefund = 0.5f;     // 특수기 쿨타임 중 돌려받는 비율
    [SerializeField] float _bladeFinishRate = 15f;       // 끝날 때 화면의 모든 적


    [Header("연출")]
    [SerializeField] float _dashGhostGap = 1.1f;         // 회피기 잔상 사이 거리
    [SerializeField] int _dashGhostMax = 3;
    static readonly Color SlashBlue = new Color(0.75f, 0.9f, 1f);
    static readonly Color SlashGold = new Color(1f, 0.82f, 0.35f);
    const string ImpactSfx = "SFX/Gen_SlashImpact"; // HeavyHit은 플레이어 피격음과 같은 소리라 쓰지 않는다
    const int GroundOrder = 0;        // 탄환과 같은 높이 (고리·잔광이 캐릭터를 덮지 않게)

    SpecialSkillEffect _specialSkillEffect;

    /// <summary>필살기 한 번의 피해 배율 (필살기 피해 증가 포함, 영검 해방 검기가 일부를 보너스로 가져간다)</summary>
    public float SpecialRate => _specialDamageMultiplier * (1f + Player.SpecialDamageBonus);

    /// <summary>특수기 차징 중 이동속도 배율 (강화 특수기 "모아베기"도 같이 쓴다)</summary>
    public float SuperChargeSpeedRate => _superChargeSpeedRate;

    protected override void Awake()
    {
        base.Awake();
        Player.OnAttackHit += OnBasicHitFx;
        Player.Attack.OnSwing += OnSwingFx;
    }

    void OnDestroy()
    {
        if (Player != null) Player.OnAttackHit -= OnBasicHitFx;
        if (Player != null && Player.Attack != null) Player.Attack.OnSwing -= OnSwingFx;
        ClearSpecialTemp();
        UnfreezeEnemies();
    }

    // 필살기 연출 캔버스는 씬에 있으므로 생성된 뒤에 찾는다
    // (캔버스는 시작할 때 스스로 꺼지므로, 꺼진 오브젝트도 찾을 수 있는 방법으로 찾는다)
    public override void OnInit()
    {
        _specialSkillEffect = SpecialSkillEffect.Instance;
        if (_specialSkillEffect == null)
            _specialSkillEffect = FindAnyObjectByType<SpecialSkillEffect>(FindObjectsInactive.Include);
        if (_specialSkillEffect != null) _specialSkillEffect.Close();
    }

    // ── 기본기 ───────────────────────────────────────────────
    public override void StartBasic(System.Action onDone)
    {
        Player.Attack.AttackStart(onDone);
        OnBasicStarted(); // 영검 해방 중이면 검기
    }

    // 기본기 적중: 벤 방향으로 얇은 섬광 (탄막을 가리지 않게 아주 짧게)
    void OnBasicHitFx(EnemyBase enemy, AttackType type)
    {
        if (type != AttackType.Basic || enemy == null || Player.Attack == null || !isActiveAndEnabled) return;
        float power = Player.Attack.SwingPower;
        Vector2 half = Player.Attack.SlashDirection * (0.7f + 0.35f * power);
        Vector2 pos = enemy.transform.position;
        StartCoroutine(SlashLine(pos - half, pos + half, 0.05f * power, 0.15f, SlashBlue));
    }

    // 기본기를 휘두른 순간의 추가 연출 (찌르기·초승달. 3연타 막타도 찌르기 모양으로 온다)
    void OnSwingFx(BasicStyle shape, Vector2 size, float power)
    {
        if (!isActiveAndEnabled) return;
        Vector2 origin = Player.Attack.transform.position;
        Vector2 dir = Player.Attack.transform.right;
        Vector2 side = new Vector2(-dir.y, dir.x);
        float reach = Player.Attack.LastReach;

        if (shape == BasicStyle.Thrust)
        {
            // 가운데 굵은 빛줄기 + 칼끝으로 모이는 양옆 바람선 + 칼끝에서 튀는 입자
            Vector2 tail = origin + dir * Mathf.Max(0.3f, reach - size.x);
            Vector2 tip = origin + dir * (reach + 0.3f);
            StartCoroutine(SlashLine(tail, tip, 0.1f * power, 0.18f, SlashBlue));
            for (int s = -1; s <= 1; s += 2)
                StartCoroutine(SlashLine(tail + side * (size.y * 0.55f * s), tip + side * (size.y * 0.12f * s) - dir * 0.4f,
                                         0.03f * power, 0.16f, SlashBlue));
            PlaySpark(tip, dir);
            if (power > 1.5f) // 3연타 막타
            {
                StartCoroutine(RingFx(null, 0.2f, 0.9f, 0.1f, 0.22f, SlashBlue, tip));
                StartCoroutine(SwingShake(0.06f));
            }
        }
        else if (shape == BasicStyle.Crescent)
        {
            // 겹겹이 남는 초승달 잔광 + 앞으로 튀는 입자
            StartCoroutine(ArcFx(origin, dir, reach * 0.97f, 125f, 0.26f, 0.32f, SlashBlue));
            StartCoroutine(ArcFx(origin, dir, reach * 0.86f, 105f, 0.12f, 0.24f, Color.white));
            StartCoroutine(ArcFx(origin, dir, reach * 0.68f, 85f, 0.07f, 0.2f, SlashBlue));
            PlaySpark(origin + dir * (reach * 0.85f), dir);
            StartCoroutine(SwingShake(0.05f));
        }
    }

    // 흰 입자를 dir 쪽으로 튀긴다 (파티클 원뿔은 +Z로 뿜으므로 +Z를 dir로 돌린다)
    static void PlaySpark(Vector2 pos, Vector2 dir)
        => VFXManager.Instance.Play("DashSparkVFX", pos, Quaternion.LookRotation(dir, Vector3.back));

    // ── 특수기 ───────────────────────────────────────────────
    public override IEnumerator SuperRoutine()
    {
        OnSuperStarted(); // 영검 해방 중이면 쿨타임 일부 돌려받기

        // 특수기 강화(모아베기 등)를 골랐으면 그 동작으로
        // (StartCoroutine 대신 그대로 이어서 실행 → PlayerController가 노드 이동 때 한꺼번에 멈출 수 있게)
        if (HasSuperUpgrade)
        {
            yield return UpgradedSuperRoutine();
            yield break;
        }

        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();
        SuperWindup(); // 칼을 잡고 준비 자세 → 베는 순간까지 기다림

        // 누른 순간부터 이펙트가 나가기 전까지 이동속도 감소
        Player.SetMoveSpeedRate(_superChargeSpeedRate);

        // 차징 (하얗게 깜빡임 + 몸으로 빛이 모인다)
        ClearAttached(ref _chargeGlow);
        _chargeGlow = SpawnAttached("ChargeGlow", 0.6f);
        StartCoroutine(RingFx(transform, 1.6f, 0.3f, 0.07f, _superChargeTime, SlashBlue));
        float elapsed = 0f;
        bool white = false;
        while (elapsed < _superChargeTime)
        {
            white = !white;
            Player.SetFlash(white ? 1f : 0f);
            yield return new WaitForSeconds(0.08f);
            elapsed += 0.08f;
        }
        Player.SetFlash(0f);
        ClearAttached(ref _chargeGlow);
        Player.SetMoveSpeedRate(1f);

        Player.SetDamageMultiplier(_superDamageRate);
        bool attackDone = false;
        SuperSwing(); // 베는 순간 휘두르기
        Player.Attack.SuperAttackStart(() => attackDone = true);
        SuperSwingFx(SlashBlue, 1f, arcs: false);
        yield return new WaitUntil(() => attackDone);
        Player.SetDamageMultiplier(1f);

        yield return new WaitForSeconds(0.5f);
        Player.EndAttack();
    }

    // ── 특수기 애니메이션: 준비 자세(칼을 잡고 뒤로) → 휘두르기 ─────────────
    // 특수기 클립(Super)은 0 ~ 약 0.42초가 준비 자세, 그 뒤가 휘두르기(흰 궤적이 나오는 프레임).
    // 특수기마다 실제로 베는 순간이 다르므로, 준비 자세의 마지막 프레임에서 붙잡아 두었다가
    // 베는 순간 SuperSwing으로 휘두르기 프레임부터 재생해서 모션과 판정을 맞춘다.
    // (붙잡을 때 Animator.speed를 바꾸지 않고 같은 프레임을 다시 지정한다 → 히트스톱의 speed 조절과 부딪히지 않게)

    const string SuperStateName = "Super";
    [Header("특수기 애니메이션 타이밍 (Super 클립 기준)")]
    [SerializeField] float _superClipLength = 0.75f;   // 클립 길이 (12fps × 9프레임)
    [SerializeField] float _superSwingTime = 0.4167f;  // 휘두르기가 시작되는 시간 (5번째 키 = 흰 궤적 프레임)
    [SerializeField] float _superHoldTime = 0.4f;      // 준비 자세를 붙잡아 둘 시간 (휘두르기 직전 프레임)

    Coroutine _superHoldRoutine;
    bool _superHolding;

    /// <summary>특수기 준비 자세: 칼을 잡고 들어 올린 뒤, SuperSwing이 불릴 때까지 마지막 준비 프레임에서 기다린다</summary>
    public void SuperWindup()
    {
        StopSuperHold();
        Player.Anim.Play(SuperStateName, 0, 0f);
        _superHolding = true;
        _superHoldRoutine = StartCoroutine(SuperHoldRoutine());
    }

    /// <summary>특수기 휘두르기: 휘두르기 프레임부터 재생 (끝나면 애니메이터가 알아서 Idle로)</summary>
    public void SuperSwing()
    {
        StopSuperHold();
        Player.Anim.Play(SuperStateName, 0, Mathf.Clamp01(_superSwingTime / _superClipLength));
    }

    /// <summary>휘두르지 않고 끝낼 때 (받아치기 실패, 쓰러짐 등): 기본 자세로</summary>
    public void SuperAnimEnd()
    {
        StopSuperHold();
        Player.Anim.Play("Idle", 0, 0f);
    }

    IEnumerator SuperHoldRoutine()
    {
        float hold = Mathf.Clamp01(_superHoldTime / _superClipLength);
        while (_superHolding)
        {
            var state = Player.Anim.GetCurrentAnimatorStateInfo(0);
            // 준비 자세 끝에 닿으면 그 프레임에 고정 (애니메이션 계산 전에 매 프레임 다시 지정)
            if (state.IsName(SuperStateName) && state.normalizedTime >= hold)
                Player.Anim.Play(SuperStateName, 0, hold);
            yield return null;
        }
    }

    void StopSuperHold()
    {
        _superHolding = false;
        if (_superHoldRoutine != null) StopCoroutine(_superHoldRoutine);
        _superHoldRoutine = null;
    }

    // ── 필살기 ───────────────────────────────────────────────
    public override IEnumerator SpecialRoutine()
    {
        PlayerProjectile.FadeOutBasics(Player); // 직전에 날린 기본기 검기가 차징 이펙트에 가려진 채 맞지 않게

        // 강화를 골랐으면 필살기가 통째로 바뀐다
        if (OverridesSpecial)
        {
            yield return SpecialOverrideRoutine();
            yield break;
        }

        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();

        Player.PlayAnim("isSpecial");
        SoundManager.Instance.PlaySFX("SFX/Player_SpecialCharge");
        VFXManager.Instance.PlayAttached("SpecialCharge", transform);
        yield return new WaitForSecondsRealtime(_specialInvincibleDelay);

        // 차징 중에 맞아서 쓰러졌다면 연출을 발동하지 않음
        if (Player.IsGameOver)
        {
            Player.EndAttack();
            yield break;
        }

        // 차징이 끝나고 연출이 발동되는 순간부터 무적
        Player.PushInvincible();

        // 화면을 찍어서 유리처럼 깨뜨리는 연출
        yield return new WaitForEndOfFrame();
        Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();

        if (_specialSkillEffect != null)
            yield return _specialSkillEffect.PlayRoutine(screenshot, DealSpecialDamage);
        else
        {
            Destroy(screenshot);
            DealSpecialDamage();
        }

        // 게임 시간을 멈추지 않으므로 연출 뒤에서 적 탄환이 다가와 있을 수 있다 → 화면이 걷힌 뒤 잠깐 더 무적
        Player.StartInvincible(_afterEffectInvincibleTime);
        Player.PopInvincible();
        Player.EndAttack();
    }

    void DealSpecialDamage() => DealSpecialHit(_specialDamageMultiplier);

    /// <summary>화면의 모든 적·상자에 한 번 피해 (필살기 강화 "연속 일섬"이 여러 번 부른다)</summary>
    public void DealSpecialHit(float rate)
    {
        float totalMultiplier = rate * (1f + Player.SpecialDamageBonus);
        int damage = Mathf.RoundToInt(Player.DamageReturn(AttackType.Special) * totalMultiplier);
        bool hitAny = false; // 하나라도 맞았는지 (적중 사운드용)

        foreach (var enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
        {
            if (!enemy.gameObject.activeSelf || enemy.IsDead) continue;
            enemy.DamageTaken(damage, AttackType.Special);
            IngameManager.Instance.Flash(enemy.CharSprite, 0.5f);
            DamageTextManager.Instance.ShowSpecial(damage, enemy.transform.position);
            VFXManager.Instance.Play("SpecialHit", enemy.transform.position);
            VFXManager.Instance.Play("SlashBurstVFX", enemy.transform.position); // 보랏빛 베기 섬광
            Player.NotifyAttackHit(enemy, AttackType.Special); // 필살기 적중 아티팩트 (젖은 리본 등)
            hitAny = true;
        }

        // 상자 데미지 (ChestObject는 EnemyBase 미상속)
        foreach (var chest in FindObjectsByType<ChestObject>(FindObjectsSortMode.None))
        {
            if (!chest.gameObject.activeSelf) continue;
            chest.TakeDamage(damage);
            hitAny = true;
        }

        // 적중 사운드는 맞은 대상 수와 상관없이 한 번만 (여러 번 겹쳐 재생되면 소리가 뭉개짐)
        if (hitAny)
            SoundManager.Instance.PlaySFX("SFX/Player_SwordHit");
    }


    // ── 회피기 (강화: 질풍베기·연속 도약·도약의 일격·방패 돌진) ──
    public override bool OverridesDash => _hasBlink;
    public override IEnumerator DashOverrideRoutine() => BlinkRoutine();
    public override string DashStartVfx => null; // 먼지 대신 흰 입자 (방향이 정해지는 OnDashAim에서)
    public override void OnDashStarted(Vector2 startPos) => OnDashBegin();
    // 거리·시간 배율과 OnDashAim·OnDashMoving·OnDashFinished는 아래 "회피기 강화"에

    // ── 피격 · 적중 ──
    public override bool TryBlockHit() => TryParry();

    // ── 상태 정리 ──
    public override void OnNodeMove()
    {
        // 특수기 준비 자세에서 붙잡혀 있었다면 풀고 기본 자세로
        bool wasHolding = _superHolding;
        StopSuperHold();
        if (wasHolding) Player.Anim.Play("Idle", 0, 0f);
        StopUpgrades(); // 강화 쪽 코루틴·버프도 정리
    }

    public override void OnResetState()
    {
        StopSuperHold();
        ResetStates(); // 받아치기 자세, 투지 게이지, 다음 공격 강화 등
    }

    // ══ 강화 (같은 보석 3개로 켜진다) ══════════════════════════════

    // 고른 강화
    bool _hasGale, _hasDashEmpower, _hasBlink, _hasShield, _hasDoubleDash;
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


    // ── 강화 상태로 정해지는 값 ──────────────────────────────

    public bool HasBlink => _hasBlink;
    public override float DashDistanceRate => _hasGale ? _galeDistanceRate : _hasShield ? _shieldDistanceRate : 1f;
    public override float DashDurationRate => _hasGale ? _galeDurationRate : _hasShield ? _shieldDurationRate : 1f;
    public bool HasSuperUpgrade => _superStyle != SuperStyle.Normal;

    // ── 강화 켜기·끄기 ───────────────────────────────────────

    /// <summary>
    /// SkillGemManager에서 붙은 강화를 켠다 (같은 보석 3개) (PlayerController → RabbitSwordSkills.ApplyUpgrade가 넘겨준다).
    /// 검사 강화가 아니면 false
    /// </summary>
    public override bool ApplyUpgrade(SkillUpgradeType type)
    {
        switch (type)
        {
            // 기본기: 모양은 PlayerAttack, 쿨타임은 PlayerController
            case SkillUpgradeType.MainThrust:
                Player.Attack.SetBasicStyle(BasicStyle.Thrust);
                Player.ModifyMainCooldown(1f / _thrustAttackSpeedRate, 0f);
                break;
            case SkillUpgradeType.MainTripleSlash:
                Player.Attack.SetBasicStyle(BasicStyle.TripleSlash);
                Player.ModifyMainCooldown(1f, _tripleCooldownAdd);
                break;
            case SkillUpgradeType.MainCrescent:
                Player.Attack.SetBasicStyle(BasicStyle.Crescent);
                Player.ModifyMainCooldown(1f, _crescentCooldownAdd);
                break;
            case SkillUpgradeType.MainSwordWave:
                Player.Attack.SetBasicStyle(BasicStyle.SwordWave);
                break;

            // 회피기
            case SkillUpgradeType.DashGale: _hasGale = true; break;
            case SkillUpgradeType.DashDoubleCharge: _hasDoubleDash = true; Player.SetMaxDashCharges(_upgradedDashCharges); break;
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
    public override bool RemoveUpgrade(SkillUpgradeType type)
    {
        switch (type)
        {
            case SkillUpgradeType.MainThrust:
                Player.Attack.SetBasicStyle(BasicStyle.Normal);
                Player.ModifyMainCooldown(_thrustAttackSpeedRate, 0f);
                break;
            case SkillUpgradeType.MainTripleSlash:
                Player.Attack.SetBasicStyle(BasicStyle.Normal);
                Player.ModifyMainCooldown(1f, -_tripleCooldownAdd);
                break;
            case SkillUpgradeType.MainCrescent:
                Player.Attack.SetBasicStyle(BasicStyle.Normal);
                Player.ModifyMainCooldown(1f, -_crescentCooldownAdd);
                break;
            case SkillUpgradeType.MainSwordWave:
                Player.Attack.SetBasicStyle(BasicStyle.Normal);
                break;

            case SkillUpgradeType.DashGale: _hasGale = false; break;
            case SkillUpgradeType.DashDoubleCharge: _hasDoubleDash = false; EndDashHaste(); Player.ResetMaxDashCharges(1); break;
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

    // ── 강화: 노드 이동·재시작 ──────────────────────────────

    /// <summary>노드 이동 시작: 진행 중인 강화 코루틴을 멈추고 상태를 정리한다</summary>
    void StopUpgrades()
    {
        StopAllCoroutines();
        _isParrying = false;
        _dashFxOn = false;
        EndDashHaste();
        UnlockFlashFacing();
        UnfreezeEnemies();
        _dimOn = false;
        EndSpiritBlade(finish: false);
        ClearSpecialTemp();
        ClearPlantedSwords();
        ClearAttached(ref _chargeGlow);
        if (_shieldVisual != null) { _shieldVisual.DOKill(); _shieldVisual.gameObject.SetActive(false); }
    }

    // ── 강화: 몸에 붙는 지속 이펙트 (오라 등) ──────────────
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
        StopUpgrades();
        _parrySucceeded = false;
        SetDashEmpowerReady(false);
        Player.RefreshSkillUI(SKILL.SPECIAL);
    }

    // ── 강화 공용: 원 안의 적에게 피해 ───────────────────────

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

        foreach (var hit in HitQuery.TargetsInCircle(center, radius))
        {
            if (hit.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                HitEnemy(enemy, center, damageRate * extraRate, source);

                if (notifyType.HasValue) Player.NotifyAttackHit(enemy, notifyType.Value);
                count++;
                continue;
            }

            if (!hitChest)
            {
                var chest = hit.GetComponentInParent<ChestObject>();
                if (chest != null && chest.gameObject.activeSelf)
                {
                    chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * damageRate * extraRate)));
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
        int damage = Mathf.Max(1, Mathf.RoundToInt((source.HasValue ? Player.DamageReturn(source.Value, out bool isCrit) : Player.DamageReturn(out isCrit)) * rate));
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

    // ── 회피기 강화: 질풍베기 · 도약의 일격 · 순간이동 ───────

    /// <summary>대쉬 시작 (질풍: 이번 대쉬에서 맞은 적 목록 초기화)</summary>
    public void OnDashBegin()
    {
        _galeHitEnemies.Clear();
        _galeHitChests.Clear();
        _dashFxOn = true;
        _lastGhostPos = transform.position;
        _dashGhosts = 0;

        // 질풍베기: 바람 소리 (바람 줄기는 방향이 정해지는 OnDashAim에서)
        if (_hasGale) SoundManager.Instance.PlaySFXVaried("SFX/Gen_Wind", 0.05f);
    }

    /// <summary>대쉬로 움직이는 매 프레임 (질풍: 지나가는 자리의 적을 벤다 / 방패 돌진: 앞쪽 탄환 반사)</summary>
    public override void OnDashMoving()
    {
        DashGhostFx();
        if (_hasShield) ShieldReflect();
        if (!_hasGale) return;

        Vector2 pos = transform.position;
        bool hitAny = false;
        foreach (var hit in HitQuery.TargetsInCircle(pos, _galeHitRadius * Player.GemRangeRate(SKILL.SUB)))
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
                chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn() * _galeDamageRate)));
                hitAny = true;
            }
        }
        if (hitAny) PlayHitSound();
    }

    /// <summary>대쉬가 끝난 순간 (도약의 일격: 다음 공격 강화 준비 / 방패 돌진: 방패 내리기)</summary>
    public override void OnDashFinished()
    {
        _dashFxOn = false; // 질풍베기의 바람 줄기는 이때부터 잦아든다
        _galeEnd = transform.position;
        if (_hasDashEmpower) SetDashEmpowerReady(true);
        if (_hasDoubleDash) StartDashHaste();
        if (_hasShield) HideShield();
    }

    // ── 회피기 강화: 연속 도약 (회피 후 잠시 공격 속도 증가) ──
    bool _hasteOn;          // 켜져 있는 동안만 공격 속도를 올려 둔다 (겹쳐서 쌓이지 않게)
    float _hasteUntil, _hasteAmount;
    Vector2 _hasteGhostPos;

    void StartDashHaste()
    {
        _hasteUntil = Time.time + _dashHasteTime;
        _hasteGhostPos = transform.position;
        StartCoroutine(RingFx(transform, 0.3f, 1f, 0.07f, 0.25f, SlashBlue));
        if (_hasteOn) return;
        _hasteOn = true;
        _hasteAmount = _dashHasteBonus;
        Player.AddAttackSpeed(_hasteAmount);
    }

    void EndDashHaste()
    {
        if (!_hasteOn) return;
        _hasteOn = false;
        Player.AddAttackSpeed(-_hasteAmount);
    }

    // 빨라진 동안 움직이면 옅은 잔상이 따라온다
    void UpdateDashHaste()
    {
        if (!_hasteOn) return;
        if (Time.time >= _hasteUntil) { EndDashHaste(); return; }
        Vector2 pos = transform.position;
        if (Vector2.Distance(_hasteGhostPos, pos) < 0.7f) return;
        StartCoroutine(Afterimage(_hasteGhostPos, 0.2f, 0.25f));
        _hasteGhostPos = pos;
    }

    // ── 회피기 강화: 방패 돌진 ──────────────────────────────
    Vector2 _dashDir = Vector2.right;
    int _shieldReflected;              // 이번 돌진에서 반사한 탄 수
    SpriteRenderer _shieldVisual;      // 돌진하는 동안 앞에 드는 방패
    Material _effectMaterial;

    /// <summary>대쉬 방향이 정해진 순간 (PlayerController.DashRoutine) — 방패를 그 방향 앞에 든다</summary>
    public override void OnDashAim(Vector2 dir)
    {
        _dashDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        PlaySpark(transform.position, -_dashDir); // 박차고 나가는 반대쪽으로 흰 입자
        if (_hasGale) StartCoroutine(GaleFx(_dashDir));
        if (!_hasShield) return;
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
            var body = Player.CharSprite;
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
            HomingMissile.Launch(from, outDir, target, Player, rate, sprite != null ? sprite : Resources.Load<Sprite>("UI/AmmoBullet"),
                                 EffectMaterial, Player.CharSprite != null ? Player.CharSprite.sortingLayerID : 0, style,
                                 (enemy, col, point, dir) =>
                                 {
                                     HitEnemy(enemy, point, rate, AttackType.Dash);
                                     Player.NotifyAttackHit(enemy, AttackType.Dash);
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
    public override float ConsumeAttackEmpower()
    {
        if (!_isDashEmpowerReady) return 1f;
        SetDashEmpowerReady(false);
        return 1f + _dashEmpowerBonus;
    }

    // 준비된 동안은 캐릭터 색을 살짝 바꿔서 알려준다
    void SetDashEmpowerReady(bool ready)
    {
        _isDashEmpowerReady = ready;
        if (Player != null && Player.CharSprite != null)
            Player.CharSprite.color = ready ? _dashEmpowerTint : Color.white;
    }

    // 회피기 연출 상태 (순간이동은 OnDashBegin을 거치지 않으므로 꺼진 채로 남는다)
    bool _dashFxOn;
    Vector2 _lastGhostPos;
    int _dashGhosts;

    // 일정 거리를 갈 때마다 푸른 잔상 (시간 기준이면 빠른 구간에서 듬성해진다)
    void DashGhostFx()
    {
        Vector2 pos = transform.position;
        float gap = Mathf.Max(0.1f, _dashGhostGap);
        while (_dashGhosts < _dashGhostMax && Vector2.Distance(_lastGhostPos, pos) >= gap)
        {
            StartCoroutine(Afterimage(_lastGhostPos, 0.2f, 0.45f));
            _lastGhostPos = Vector2.MoveTowards(_lastGhostPos, pos, gap);
            _dashGhosts++;
        }
    }

    // 질풍베기: 돌진하는 "동안" 몸을 따라 자라나는 바람.
    // - 줄기: 출발점에서 몸까지 이어지는 세 가닥이 서로 꼬이며 흐른다
    // - 앞바람: 몸 앞에서 바람을 가르는 초승달
    // 돌진이 끝나면 줄기의 꼬리가 몸 쪽으로 따라붙으며 옅어지고, 앞바람은 앞으로 퍼지며 사라진다
    IEnumerator GaleFx(Vector2 dir)
    {
        const int Strands = 3, Points = 20, BowPoints = 16;
        const float FadeTime = 0.22f;
        Vector2 side = new Vector2(-dir.y, dir.x);
        Vector2 start = transform.position;
        int order = Player.CharSprite != null ? Player.CharSprite.sortingOrder : GroundOrder;

        var root = Temp(new GameObject("GaleFx"));
        var strands = new LineRenderer[Strands];
        for (int i = 0; i < Strands; i++)
        {
            strands[i] = MakeLine(root.transform, 1f, SlashBlue, order - 1);
            strands[i].positionCount = Points;
            // 꼬리는 가늘고, 몸 가까이에서 굵어졌다가 끝이 뾰족하게 모인다
            strands[i].widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0.15f));
        }
        var bow = MakeLine(root.transform, 1f, Color.white, order + 1);
        bow.positionCount = BowPoints;
        bow.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));

        float time = 0f, fade = 0f;
        while (fade < 1f && root != null)
        {
            time += Time.deltaTime;
            if (!_dashFxOn) fade = Mathf.Min(1f, fade + Time.deltaTime / FadeTime);

            Vector2 head = _dashFxOn ? (Vector2)transform.position : _galeEnd;
            Vector2 tail = Vector2.Lerp(start, head, fade * fade * (3f - 2f * fade)); // 끝나면 꼬리가 따라붙는다
            float full = Vector2.Distance(start, head);
            float power = Mathf.Clamp01(full / 1.5f); // 막 출발했거나 아주 짧은 돌진이면 약하게
            float alpha = power * (1f - fade);

            for (int i = 0; i < Strands; i++)
            {
                bool center = i == 0;
                float phase = i * Mathf.PI; // 양옆 두 가닥은 서로 반대로 굽이친다
                for (int p = 0; p < Points; p++)
                {
                    float s = p / (float)(Points - 1);
                    float sway = center ? 0f : Mathf.Sin(s * 7f - time * 22f + phase) * Mathf.Sin(s * Mathf.PI) * _galeHitRadius * 0.6f * power;
                    strands[i].SetPosition(p, Vector2.Lerp(tail, head, s) + side * sway);
                }
                strands[i].widthMultiplier = (center ? 0.34f : 0.13f) * power * (1f - 0.5f * fade);
                Color c = center ? SlashBlue : Color.white;
                strands[i].startColor = new Color(c.r, c.g, c.b, 0f);
                strands[i].endColor = new Color(c.r, c.g, c.b, (center ? 0.6f : 0.85f) * alpha);
            }

            Vector2 bowCenter = head + dir * (0.7f * fade);
            float bowRadius = _galeHitRadius * (0.85f + 0.5f * fade);
            for (int p = 0; p < BowPoints; p++)
            {
                float a = Mathf.Lerp(-75f, 75f, p / (float)(BowPoints - 1)) * Mathf.Deg2Rad;
                bow.SetPosition(p, bowCenter + (dir * Mathf.Cos(a) + side * Mathf.Sin(a)) * bowRadius);
            }
            bow.widthMultiplier = 0.2f * power * (1f - fade);
            bow.startColor = bow.endColor = new Color(0.9f, 0.97f, 1f, 0.9f * alpha);
            yield return null;
        }
        if (root != null) Destroy(root);
    }

    Vector2 _galeEnd; // 돌진이 끝난 자리 (그 뒤에 움직여도 바람은 여기서 사라진다)

    /// <summary>순간이동: 미끄러지지 않고 바로 이동 + 도착 지점 주변 탄환 제거 (이동 중 무적 없음)</summary>
    public IEnumerator BlinkRoutine()
    {
        Player.RaiseDashStarted();

        Vector2 start = transform.position;
        Vector2 toMouse = Utils.GetMousePos() - start;
        float dist = Mathf.Min(Player.DashDistance, toMouse.magnitude);
        Vector2 target = Player.ClampToMap(start + (toMouse.sqrMagnitude > 0.0001f ? toMouse.normalized : Vector2.right) * dist);

        SoundManager.Instance.PlaySFXVaried("SFX/Gen_Blink", 0.05f);
        VFXManager.Instance.Play("BlinkStartVFX", start);   // 펑 하고 사라지고
        StartCoroutine(Afterimage(start, 0.2f, 0.45f));
        StartCoroutine(SlashLine(start, target, 0.07f, 0.18f, SlashBlue)); // 출발점과 도착점을 잇는 빛줄기
        Player.TeleportTo(target);

        VFXManager.Instance.ClearBulletsInRadius(target, _blinkClearRadius);
        VFXManager.Instance.Play("LightHitVFX", target);    // 반짝 하고 나타난다
        Player.RaiseDashEnded(); // 대쉬 끝 처리(OnDashFinished)는 이 코루틴이 끝난 뒤 PlayerController가 부른다

        // 도착 순간 하얗게 번쩍
        Player.SetFlash(1f);
        yield return new WaitForSeconds(0.06f);
        Player.SetFlash(0f);

        // 이동 중 무적은 없지만, 아티팩트로 받은 "대쉬 후 무적"은 그대로 준다
        if (Player.ExtraDashInvincibleTime > 0)
            Player.StartInvincible(Player.ExtraDashInvincibleTime);
    }

    // ── 특수기 강화: 모아베기 · 회전베기 · 받아치기 · 검 꽂기 ─

    /// <summary>고른 특수기 강화의 동작 (RabbitSwordSkills.SuperRoutine이 이어서 실행한다)</summary>
    IEnumerator UpgradedSuperRoutine()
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
        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();
        SuperWindup(); // 모으는 동안 준비 자세로 칼을 잡고 있다가
        Player.SetMoveSpeedRate(SuperChargeSpeedRate);

        // 모으기 시작: "띵" + 몸에 작은 빛 (단계가 오를수록 소리는 높게, 빛은 크게)
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.9f, 0.7f);
        ClearAttached(ref _chargeGlow);
        _chargeGlow = SpawnAttached("ChargeGlow", 0.6f);

        float held = 0f, blinkTimer = 0f;
        int stage = 1;
        bool white = false;
        while (held < _chargeMaxHold && !Player.IsGameOver && Player.IsSuperKeyHeld)
        {
            held += Time.deltaTime;
            int next = 1 + Mathf.Min(_chargeDamage.Length - 1, (int)(held / _chargeStageTime));
            if (next != stage)
            {
                stage = next;
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.9f + 0.3f * (stage - 1));
                if (_chargeGlow != null) _chargeGlow.transform.localScale = Vector3.one * (0.6f + 0.35f * (stage - 1));
                bool full = stage >= _chargeDamage.Length;
                StartCoroutine(RingFx(transform, 0.4f, 1f + 0.4f * stage, 0.08f, 0.25f, full ? SlashGold : SlashBlue));
                if (full) TintGlow(_chargeGlow, SlashGold); // 마지막 단계: 금빛
            }

            // 단계가 오를수록 빠르게 깜빡임
            blinkTimer += Time.deltaTime;
            if (blinkTimer >= 0.14f / stage)
            {
                blinkTimer = 0f;
                white = !white;
                Player.SetFlash(white ? 0.8f : 0f);
            }
            yield return null;
        }

        Player.SetFlash(0f);
        Player.SetMoveSpeedRate(1f);
        ClearAttached(ref _chargeGlow);
        if (Player.IsGameOver)
        {
            SuperAnimEnd();
            Player.EndAttack();
            yield break;
        }

        int i = Mathf.Clamp(stage - 1, 0, _chargeDamage.Length - 1);
        Player.SetDamageMultiplier(_chargeDamage[i]);
        bool done = false;
        SuperSwing(); // 떼는 순간 휘두르기
        Player.Attack.SuperAttackStart(() => done = true, _chargeRange[Mathf.Min(i, _chargeRange.Length - 1)]);
        bool fullCharge = i > 0 && i == _chargeDamage.Length - 1;
        SuperSwingFx(fullCharge ? SlashGold : SlashBlue, 1f + 0.4f * i);
        if (fullCharge) BigCutFx(SlashGold);
        yield return new WaitUntil(() => done);
        Player.SetDamageMultiplier(1f);

        yield return new WaitForSeconds(0.3f);
        Player.EndAttack();
    }

    // 회전베기: 주변을 여러 번 베고, 닿은 탄환을 지운다 (움직이면서 가능)
    IEnumerator SuperSpinRoutine()
    {
        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();

        float m = Player.RangeFor(SKILL.SUPER);
        for (int i = 0; i < _spinCount; i++)
        {
            Vector2 c = transform.position;
            SuperSwing(); // 한 바퀴마다 휘두르기 모션
            var vfx = VFXManager.Instance.Play("SpinVFX", c, Quaternion.Euler(0f, 0f, i * 120f));
            bool last = i == _spinCount - 1;
            float grow = _spinCount > 1 ? Mathf.Lerp(0.85f, 1.05f, i / (float)(_spinCount - 1)) : 1f; // 바퀴마다 조금씩 크게
            if (vfx != null) vfx.transform.localScale = Vector3.one * (m * grow);
            if (last)
            {
                StartCoroutine(RingFx(null, 0.6f, _spinRadius * m, 0.14f, 0.28f, SlashBlue, c));
                IngameManager.Instance.ShakeCamera(0.08f, 0.08f);
            }
            // 바퀴마다 조금씩 높아지는 칼 소리 (슝-슝-슝↑)
            SoundManager.Instance.PlaySFXPitch(i == 0 ? "SFX/Player_StrongSword" : "SFX/Player_Sword", 1.1f + 0.12f * i);

            VFXManager.Instance.ClearBulletsInRadius(c, _spinBulletClearRadius * m);
            HitArea(c, _spinRadius * m, _spinDamageRate, AttackType.Super);
            yield return new WaitForSeconds(_spinInterval);
        }

        Player.EndAttack();
    }

    // 받아치기: 자세 중에 맞으면 피해 대신 반격
    IEnumerator SuperParryRoutine()
    {
        Player.IsAttacking = true;
        _isParrying = true;
        _parrySucceeded = false;
        SuperWindup(); // 자세를 잡는 동안 칼을 잡고 기다린다
        Player.SetMoveSpeedRate(_parryMoveRate);
        Player.SetFlash(0.6f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.75f, 0.7f); // 낮은 "띵" = 자세를 잡았다

        float t = 0f;
        while (t < _parryWindow && !_parrySucceeded && !Player.IsGameOver)
        {
            t += Time.deltaTime;
            yield return null;
        }

        _isParrying = false;
        Player.SetFlash(0f);
        Player.SetMoveSpeedRate(1f);

        if (_parrySucceeded && !Player.IsGameOver)
        {
            // 반격: 잠깐 무적 + 주변 탄환 정리 + 앞쪽 크게 베기
            Player.StartInvincible(_parryInvincibleTime);
            VFXManager.Instance.ClearBulletsInRadius(transform.position, 2f);
            SoundManager.Instance.PlaySFX("SFX/Gen_Parry");                 // "챙!"
            VFXManager.Instance.Play("ParryVFX", transform.position);       // 칼끼리 부딪히는 X자 섬광
            VFXManager.Instance.Play("FlashVFX", transform.position);
            StartCoroutine(RingFx(null, 0.3f, 2f, 0.12f, 0.25f, SlashGold, transform.position)); // 탄환이 지워지는 범위만큼
            FloatingTextManager.Instance.ShowItemEffect("받아치기!", new Color(1f, 0.85f, 0.3f), transform.position);
            IngameManager.Instance.ShakeCamera(0.12f, 0.15f);

            Player.BeginEmpoweredAttack();
            Player.SetDamageMultiplier(_parryCounterRate);
            bool done = false;
            SuperSwing(); // 받아친 순간 휘두르기
            Player.Attack.SuperAttackStart(() => done = true, 1.2f);
            SuperSwingFx(SlashGold, 1.4f);
            yield return new WaitUntil(() => done);
            Player.SetDamageMultiplier(1f);

            // 성공 보상: 쿨타임 크게 감소
            Player.RefundSuperCooldown(_parrySuccessRefund);
        }
        else
        {
            // 실패: 벌칙이 있으면 쿨타임이 길어진다 (지금은 0 = 그대로). 헛손질 "툭" + "빗나감…"
            SuperAnimEnd(); // 휘두르지 않고 자세를 푼다
            if (_parryFailPenalty > 0f) Player.ExtendSuperCooldown(_parryFailPenalty);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.5f, 0.5f);
            FloatingTextManager.Instance.ShowItemEffect("빗나감…", new Color(0.65f, 0.65f, 0.7f), transform.position);
        }

        yield return new WaitForSeconds(0.15f);
        Player.EndAttack();
    }

    /// <summary>PlayerController.DamageTaken → RabbitSwordSkills.TryBlockHit에서 호출: 받아치기 자세 중이면 성공 처리하고 true</summary>
    public bool TryParry()
    {
        if (!_isParrying || Player.IsGameOver) return false;
        _isParrying = false;
        _parrySucceeded = true;
        return true;
    }

    readonly List<GameObject> _plantedSwords = new(); // 꽂아 둔 검 (노드 이동·재시작 때 지운다)

    void ClearPlantedSwords()
    {
        foreach (var s in _plantedSwords) if (s != null) Destroy(s);
        _plantedSwords.Clear();
    }

    // 검 꽂기: 발밑에 검을 꽂아 일정 시간 주변 적에게 반복 피해
    IEnumerator SuperPlantRoutine()
    {
        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();
        SuperSwing(); // 꽂는 순간 내려치기 (휘두르기 프레임부터)
        SoundManager.Instance.PlaySFX("SFX/Gen_SwordPlant");               // "쿵-징"
        VFXManager.Instance.Play("GroundHitVFX", transform.position);       // 땅이 갈라지는 먼지
        IngameManager.Instance.ShakeCamera(0.1f, 0.1f);
        StartCoroutine(GroundCracksFx(transform.position, 6, _plantRadius * Player.RangeFor(SKILL.SUPER) * 0.75f, 0.6f, SlashGold));

        var prefab = Resources.Load<GameObject>("VFX/PlantedSword");
        if (prefab != null)
        {
            // 쓴 순간의 "다음 공격 강화"를 검에 실어 보낸다 (검은 4초 동안 나중에 때리므로)
            var go = Instantiate(prefab, transform.position, Quaternion.identity);
            _plantedSwords.RemoveAll(s => s == null);
            _plantedSwords.Add(go);
            if (go.TryGetComponent(out PlayerSwordZone zone))
                zone.Begin(this, _plantRadius * Player.RangeFor(SKILL.SUPER), _plantDuration, _plantTickInterval,
                           _plantDamageRate, Player.AttackEmpowerRate);
        }

        yield return new WaitForSeconds(0.25f);
        Player.EndAttack();
    }

    // ── 필살기 강화: 연속 일섬 ───────────────────────────────
    // 필살기 강화는 모두 기본 필살기(유리 깨기)를 통째로 대신한다

    public bool OverridesSpecial => _specialStyle != SpecialStyle.Normal;

    public IEnumerator SpecialOverrideRoutine() => _specialStyle switch
    {
        SpecialStyle.MultiSlash => MultiSlashRoutine(),
        SpecialStyle.FlashDash => FlashDashRoutine(),
        SpecialStyle.SkySplit => SkySplitRoutine(),
        _ => SpiritBladeStartRoutine(),
    };

    float SpecialMul => 1f + Player.SpecialDamageBonus;

    // 누른 순간 적이 멈추고 짧게 자세를 잡는다 → 큰 참격이 화면 밖에서 밖까지 가르며 한 번 벤다
    // → 정적 속에 칼자국만 남아 있다가 → 베인 자리가 연달아 터진다 (내내 무적)
    IEnumerator MultiSlashRoutine()
    {
        const float GlintTime = 0.15f; // 자세 끝에 칼날이 번쩍이는 시간
        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();
        Player.PushInvincible();
        Player.SetControllable(false);
        FreezeEnemies();

        // 1) 자세: 주위가 어두워지고 힘이 모인다
        bool toRight = Utils.GetMousePos().x >= transform.position.x;
        Player.LockFacing(faceRight: toRight);
        _flashFacing = true;
        StartCoroutine(ScreenDimFx(0.6f));
        SuperWindup();
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.8f, 0.9f);
        ClearAttached(ref _chargeGlow);
        _chargeGlow = SpawnAttached("ChargeGlow", 0.6f);
        StartCoroutine(RingFx(transform, 3f, 0.3f, 0.08f, _multiStanceTime, SlashBlue));
        yield return new WaitForSeconds(Mathf.Max(0f, _multiStanceTime - GlintTime));

        // 베기 직전 칼날이 십자로 번쩍
        Vector2 glint = (Vector2)transform.position + new Vector2(toRight ? 0.35f : -0.35f, 0.3f);
        StartCoroutine(SlashLine(glint + Vector2.left * 0.7f, glint + Vector2.right * 0.7f, 0.05f, GlintTime, SlashBlue));
        StartCoroutine(SlashLine(glint + Vector2.down * 0.45f, glint + Vector2.up * 0.45f, 0.05f, GlintTime, SlashBlue));
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.4f, 0.8f);
        yield return new WaitForSeconds(GlintTime);
        ClearAttached(ref _chargeGlow);

        // 2) 바라보는 쪽 위로 화면을 가르는 큰 참격 (양 끝은 화면 밖)
        SuperSwing();
        SoundManager.Instance.PlaySFX("SFX/Player_StrongSword");
        SoundManager.Instance.PlaySFX("SFX/Player_SwordOneSlash");
        ScreenRect(out Vector2 center, out float halfW, out float halfH);
        Vector2 half = new Vector2(toRight ? halfW : -halfW, halfH) * 1.6f;
        yield return GiantSlashFx(center - half, center + half, _multiFollowDelay);

        Vector2 slashDir = half.normalized;
        foreach (var e in EnemiesOnScreen())
        {
            Vector2 pos = e.transform.position;
            StartCoroutine(SlashLine(pos - slashDir * 2.4f, pos + slashDir * 2.4f, 0.22f, 0.35f, SlashBlue));
            SparkBurst(pos, 20, 13f, SlashBlue);
        }
        DealSpecialHit(_multiFirstRate);
        SoundManager.Instance.PlaySFX(ImpactSfx);
        DOTween.Complete(IngameManager.CamShakeId);
        IngameManager.Instance.ShakeCamera(0.3f, 0.35f);
        yield return new WaitForSeconds(_multiFollowDelay);

        // 3) 추가타, 촤자자작: 벨 때마다 각도를 바꿔 가며, 갈수록 높고 세게
        for (int i = 0; i < _multiSlashCount; i++)
        {
            bool last = i == _multiSlashCount - 1;
            float angle = (i % 2 == 0 ? 1f : -1f) * (25f + 12f * i);
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
            foreach (var e in EnemiesOnScreen())
            {
                Vector2 pos = (Vector2)e.transform.position + Random.insideUnitCircle * (last ? 0f : 0.25f);
                Vector2 cut = dir * (last ? 2.8f : 1.7f);
                StartCoroutine(SlashLine(pos - cut, pos + cut, last ? 0.2f : 0.11f, last ? 0.4f : 0.25f, SlashBlue));
                SparkBurst(pos, last ? 24 : 8, last ? 13f : 9f, SlashBlue);
                if (last) StartCoroutine(RingFx(null, 0.3f, 2.2f, 0.14f, 0.3f, SlashBlue, pos));
            }
            DealSpecialHit(_multiSlashRate);
            SoundManager.Instance.PlaySFXPitch("SFX/Player_Sword", 1.1f + 0.1f * i, 0.8f);
            if (last) SoundManager.Instance.PlaySFX(ImpactSfx);
            DOTween.Complete(IngameManager.CamShakeId);
            IngameManager.Instance.ShakeCamera(last ? 0.3f : 0.06f, last ? 0.3f : 0.08f + 0.02f * i);
            yield return new WaitForSeconds(last ? 0.2f : _multiSlashInterval);
        }

        _dimOn = false;
        UnfreezeEnemies();
        UnlockFlashFacing();
        Player.StartInvincible(_afterEffectInvincibleTime);
        Player.PopInvincible();
        if (!Player.IsGameOver) Player.SetControllable(true);
        Player.EndAttack();
    }

    readonly List<EnemyBase> _frozenEnemies = new(); // 내가 멈춘 적 (끝나거나 도중에 끊기면 반드시 풀어 준다)

    void FreezeEnemies()
    {
        UnfreezeEnemies();
        foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
        {
            if (e.IsDead) continue;
            e.Freeze();
            _frozenEnemies.Add(e);
        }
    }

    void UnfreezeEnemies()
    {
        foreach (var e in _frozenEnemies) if (e != null) e.Unfreeze();
        _frozenEnemies.Clear();
    }

    // 화면을 가르는 큰 참격: 칼끝이 a에서 b로 빠르게 지나가고, 남은 궤적은 얇은 칼자국이 되어 scarTime 동안 남는다.
    // 칼끝이 다 지나가면 끝난다 (칼자국 연출은 따로 이어진다)
    IEnumerator GiantSlashFx(Vector2 a, Vector2 b, float scarTime)
    {
        const int Points = 32;
        const float PassTime = 0.12f;
        var root = Temp(new GameObject("GiantSlash"));
        var glow = MakeLine(root.transform, 3f, new Color(SlashBlue.r, SlashBlue.g, SlashBlue.b, 0.6f), 20);
        var core = MakeLine(root.transform, 1.5f, Color.white, 21);
        foreach (var line in new[] { glow, core })
        {
            line.positionCount = Points;
            // 양 끝만 뾰족하게 (다 지나가면 뾰족한 부분은 화면 밖이라, 화면 안에서는 끝까지 굵다)
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f, 0f, 0f), new Keyframe(0.8f, 1f, 0f, 0f), new Keyframe(1f, 0f));
        }

        Vector2 bow = Vector2.Perpendicular(b - a).normalized * 1.2f; // 살짝 휜 궤적
        float t = 0f;
        while (t < PassTime && root != null)
        {
            t += Time.deltaTime;
            float head = Mathf.Clamp01(t / PassTime);
            for (int i = 0; i < Points; i++)
            {
                float s = head * i / (Points - 1);
                Vector2 pos = Vector2.Lerp(a, b, s) + bow * Mathf.Sin(s * Mathf.PI);
                glow.SetPosition(i, pos);
                core.SetPosition(i, pos);
            }
            yield return null;
        }
        if (root == null) yield break;

        for (int i = 2; i < 11; i++)
            SparkBurst(Vector2.Lerp(a, b, i / 12f) + bow * Mathf.Sin(i / 12f * Mathf.PI), 7, 9f, SlashBlue);
        StartCoroutine(GiantSlashScar(root, glow, core, scarTime));
    }

    // 굵은 궤적이 금세 얇은 칼자국으로 줄어들어 남아 있다가, scarTime이 다 되면 사라진다
    IEnumerator GiantSlashScar(GameObject root, LineRenderer glow, LineRenderer core, float scarTime)
    {
        const float ShrinkTime = 0.35f, ScarRate = 0.05f;
        float glowWidth = glow.widthMultiplier, coreWidth = core.widthMultiplier;
        float t = 0f;
        while (t < scarTime && root != null)
        {
            t += Time.deltaTime;
            float left = 1f - Mathf.Clamp01(t / ShrinkTime);
            float rate = Mathf.Max(ScarRate, left * left);
            glow.widthMultiplier = glowWidth * rate;
            core.widthMultiplier = coreWidth * rate;
            yield return null;
        }
        if (root != null) Destroy(root);
    }

    bool _dimOn; // 켜져 있는 동안 배경이 어둡다

    // 캐릭터·적·탄환은 그대로 두고 배경만 어둡게 (_dimOn을 끄면 걷힌다)
    IEnumerator ScreenDimFx(float alpha)
    {
        const int DimOrder = -30; // 배경보다 위, 바닥 경고보다 아래
        const float FadeSpeed = 6f;
        _dimOn = true;
        if (_dimSprite == null) _dimSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.one * 0.5f, 4f);
        var sr = Temp(new GameObject("ScreenDim")).AddComponent<SpriteRenderer>();
        sr.sprite = _dimSprite;
        if (EffectMaterial != null) sr.sharedMaterial = EffectMaterial;
        if (Player.CharSprite != null) sr.sortingLayerID = Player.CharSprite.sortingLayerID;
        sr.sortingOrder = DimOrder;

        float k = 0f;
        while (sr != null && (_dimOn || k > 0f))
        {
            k = Mathf.MoveTowards(k, _dimOn ? 1f : 0f, FadeSpeed * Time.deltaTime);
            ScreenRect(out Vector2 center, out float halfW, out float halfH);
            sr.transform.position = center;
            sr.transform.localScale = new Vector3(halfW * 2.4f, halfH * 2.4f, 1f); // 화면이 흔들려도 가장자리가 비지 않게
            sr.color = new Color(0.02f, 0.03f, 0.1f, alpha * k);
            yield return null;
        }
        if (sr != null) Destroy(sr.gameObject);
    }
    static Sprite _dimSprite;

    // ── 필살기 공용 연출 ─────────────────────────────────────
    readonly List<GameObject> _specialTemp = new(); // 연출용 임시 오브젝트 (노드 이동으로 끊기면 지운다)

    GameObject Temp(GameObject go)
    {
        // 자주 쓰는 기본기 연출도 여기에 담기므로, 이미 사라진 것은 가끔 비운다
        if (_specialTemp.Count >= 64) _specialTemp.RemoveAll(g => g == null);
        _specialTemp.Add(go);
        return go;
    }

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
        var body = Player.CharSprite;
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
        const int order = 20;
        var root = Temp(new GameObject("SlashLine"));
        var glow = MakeLine(root.transform, width * 2.2f, color, order);
        var core = MakeLine(root.transform, width * 0.6f, Color.white, order + 1);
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
    IEnumerator Afterimage(Vector2 pos, float life = 0.3f, float alpha = 0.6f)
    {
        var body = Player.CharSprite;
        if (body == null) yield break;
        var go = Temp(new GameObject("Afterimage"));
        go.transform.position = new Vector3(pos.x, pos.y, 0f) + (body.transform.position - transform.position);
        go.transform.localScale = body.transform.lossyScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = body.sprite;
        sr.flipX = body.flipX;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder - 1;
        Color c = new Color(0.7f, 0.9f, 1f, alpha);
        float t = 0f;
        while (t < life && go != null)
        {
            t += Time.deltaTime;
            sr.color = new Color(c.r, c.g, c.b, c.a * (1f - t / life));
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // 고리가 from → to 크기로 변하며 사라진다 (커지면 충격파, 작아지면 힘이 모이는 느낌).
    // follow가 있으면 따라다니고, 없으면 center에 남는다
    IEnumerator RingFx(Transform follow, float from, float to, float width, float life, Color color, Vector2 center = default)
    {
        const int Points = 40;
        var root = Temp(new GameObject("RingFx"));
        var line = MakeLine(root.transform, width, color, GroundOrder);
        line.loop = true;
        line.positionCount = Points;
        bool gather = to < from;
        float t = 0f;
        while (t < life && root != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            float radius = Mathf.Lerp(from, to, gather ? k * k : 1f - (1f - k) * (1f - k));
            if (follow != null) center = follow.position;
            for (int i = 0; i < Points; i++)
            {
                float a = i / (float)Points * Mathf.PI * 2f;
                line.SetPosition(i, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            float alpha = gather ? 0.7f * k : 0.8f * (1f - k);
            line.startColor = line.endColor = new Color(color.r, color.g, color.b, alpha);
            line.widthMultiplier = gather ? width : width * (1f - 0.6f * k);
            yield return null;
        }
        if (root != null) Destroy(root);
    }

    // 휘두른 자리에 남는 호 모양 잔광 (가운데가 굵고 양 끝이 가늘다)
    IEnumerator ArcFx(Vector2 center, Vector2 dir, float radius, float sweep, float width, float life, Color color)
    {
        const int Points = 24;
        var root = Temp(new GameObject("ArcFx"));
        var line = MakeLine(root.transform, width, color, GroundOrder);
        line.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));
        line.positionCount = Points;
        float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < Points; i++)
        {
            float a = (baseAngle + Mathf.Lerp(-sweep, sweep, i / (float)(Points - 1)) * 0.5f) * Mathf.Deg2Rad;
            line.SetPosition(i, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
        float t = 0f;
        while (t < life && root != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            line.widthMultiplier = width * (1f - k);
            line.startColor = line.endColor = new Color(color.r, color.g, color.b, 0.75f * (1f - k));
            yield return null;
        }
        if (root != null) Destroy(root);
    }

    // 바닥이 짧게 갈라졌다가 사라진다 (보여주기만, 피해 없음)
    IEnumerator GroundCracksFx(Vector2 center, int count, float length, float life, Color color)
    {
        var root = Temp(new GameObject("GroundCracks"));
        var lines = new List<LineRenderer>();
        float baseAngle = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            float a = (baseAngle + 360f / count * i + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 side = new Vector2(-dir.y, dir.x);
            float len = length * Random.Range(0.7f, 1f);
            var line = MakeLine(root.transform, 0.1f, color, GroundOrder);
            line.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f); // 끝으로 갈수록 가늘게
            line.positionCount = 3; // 한 번 꺾어서 금처럼
            line.SetPosition(0, center + dir * 0.15f);
            line.SetPosition(1, center + dir * (len * 0.5f) + side * Random.Range(-0.15f, 0.15f));
            line.SetPosition(2, center + dir * len);
            lines.Add(line);
        }
        float t = 0f;
        while (t < life && root != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            var c = new Color(color.r, color.g, color.b, 0.9f * (1f - k));
            foreach (var line in lines) line.startColor = line.endColor = c;
            yield return null;
        }
        if (root != null) Destroy(root);
    }

    // ── 튀는 입자 (프리팹 없이 코드로 만든다) ──

    // center에서 사방으로 튀는 빛줄기
    void SparkBurst(Vector2 center, int count, float speed, Color color)
    {
        var ps = MakeBurst("SparkBurst", stretch: true, gravity: 0f, order: 21);
        for (int i = 0; i < count; i++)
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = center,
                velocity = Random.insideUnitCircle.normalized * (speed * Random.Range(0.4f, 1.2f)),
                startLifetime = Random.Range(0.25f, 0.55f),
                startSize = Random.Range(0.05f, 0.11f),
                startColor = Color.Lerp(color, Color.white, Random.value),
            }, 1);
    }

    // center에서 위로 솟구쳤다가 떨어지는 파편
    void ChipBurst(Vector2 center, int count, float speed)
    {
        var ps = MakeBurst("ChipBurst", stretch: false, gravity: 2.2f, order: 19);
        for (int i = 0; i < count; i++)
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = center + Random.insideUnitCircle * 0.3f,
                velocity = new Vector2(Random.Range(-1f, 1f), Random.Range(0.3f, 1.3f)) * speed,
                startLifetime = Random.Range(0.5f, 0.9f),
                startSize = Random.Range(0.1f, 0.28f),
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-540f, 540f),
                startColor = Color.Lerp(new Color(0.2f, 0.24f, 0.38f), SlashBlue, Random.value * 0.7f),
            }, 1);
    }

    // 입자를 직접 뿌릴(Emit) 빈 파티클. 입자가 모두 사라지면 스스로 지워진다
    ParticleSystem MakeBurst(string name, bool stretch, float gravity, int order)
    {
        var go = Temp(new GameObject(name));
        go.SetActive(false); // 설정을 마친 뒤에 켠다 (재생 중에는 duration을 바꿀 수 없다)
        var ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = ps.emission;
        emission.enabled = false;

        // 갈수록 작아지며 사라진다
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        if (stretch) // 빛줄기: 빠르게 튀어 나갔다가 금방 느려진다
        {
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1.5f;
            limit.dampen = 0.12f;
        }

        var render = go.GetComponent<ParticleSystemRenderer>();
        if (EffectMaterial != null) render.sharedMaterial = EffectMaterial;
        if (Player.CharSprite != null) render.sortingLayerID = Player.CharSprite.sortingLayerID;
        render.sortingOrder = order;
        if (stretch)
        {
            render.renderMode = ParticleSystemRenderMode.Stretch;
            render.lengthScale = 1.5f;
            render.velocityScale = 0.08f;
        }

        go.SetActive(true);
        ps.Play();
        return ps;
    }

    // 특수기를 휘두른 순간: 발밑 먼지 + 짧은 흔들림 + (강화만) 호 잔광 (SuperAttackStart 바로 뒤에 부른다)
    void SuperSwingFx(Color color, float power, bool arcs = true)
    {
        Vector2 origin = Player.Attack.transform.position;
        Vector2 dir = Player.Attack.transform.right;
        float reach = Player.Attack.LastReach;
        VFXManager.Instance.Play("DashDustVFX", transform.position);
        if (arcs)
        {
            StartCoroutine(ArcFx(origin, dir, reach * 0.9f, 110f, 0.22f * power, 0.3f, color));
            StartCoroutine(ArcFx(origin, dir, reach * 0.75f, 80f, 0.1f * power, 0.22f, Color.white));
        }
        StartCoroutine(SwingShake(0.06f * power));
    }

    // 적중 때의 묵직한 흔들림(HitStop)이 먼저 시작되게 조금 늦춘다. 이미 흔들리는 중이면 ShakeCamera가 알아서 무시한다
    IEnumerator SwingShake(float strength)
    {
        yield return new WaitForSeconds(0.1f);
        IngameManager.Instance.ShakeCamera(0.1f, strength);
    }

    // 끝까지 모은 모아베기: 벤 자리를 가로지르는 큰 섬광 두 줄
    void BigCutFx(Color color)
    {
        Vector2 dir = Player.Attack.transform.right;
        float reach = Player.Attack.LastReach;
        Vector2 center = (Vector2)Player.Attack.transform.position + dir * (reach * 0.55f);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 half = (Vector2)(Quaternion.Euler(0f, 0f, 60f * s) * dir) * (reach * 0.55f);
            StartCoroutine(SlashLine(center - half, center + half, 0.16f, 0.3f, color));
        }
    }

    // 몸에 붙은 빛의 색을 바꾼다 (이미 나온 입자는 두고 새로 나오는 입자부터)
    static void TintGlow(GameObject glow, Color color)
    {
        if (glow == null) return;
        foreach (var ps in glow.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startColor = color;
        }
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

    // 지금 화면의 가운데와 가로·세로 절반 길이 (월드 단위)
    void ScreenRect(out Vector2 center, out float halfW, out float halfH)
    {
        var cam = Camera.main;
        center = cam != null ? (Vector2)cam.transform.position : (Vector2)transform.position;
        halfH = cam != null ? cam.orthographicSize : 5f;
        halfW = cam != null ? halfH * cam.aspect : 9f;
    }

    // 화면을 가로지르는 큰 X자 베기 + 화면 안의 모든 적에게 피해
    void ScreenXSlash(float rate)
    {
        ScreenRect(out Vector2 c, out float w, out float h);
        Color color = new Color(0.75f, 0.9f, 1f);
        StartCoroutine(SlashLine(c + new Vector2(-w, h), c + new Vector2(w, -h), 0.35f, 0.45f, color));
        StartCoroutine(SlashLine(c + new Vector2(-w, -h), c + new Vector2(w, h), 0.35f, 0.45f, color));

        foreach (var e in EnemiesOnScreen())
        {
            int damage = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(AttackType.Special) * rate * SpecialMul));
            e.DamageTaken(damage, AttackType.Special);
            IngameManager.Instance.Flash(e.CharSprite, 0.3f);
            DamageTextManager.Instance.ShowSpecial(damage, e.transform.position);
            VFXManager.Instance.Play("SlashBurstVFX", e.transform.position);
            Player.NotifyAttackHit(e, AttackType.Special);
        }
        SoundManager.Instance.PlaySFX("SFX/Player_SwordOneSlash");
        SoundManager.Instance.PlaySFX(ImpactSfx, 0.8f);
        DOTween.Complete(IngameManager.CamShakeId);
        IngameManager.Instance.ShakeCamera(0.3f, 0.3f);
    }

    void HitEnemySpecial(EnemyBase enemy, Vector2 from, float rate)
    {
        if (enemy == null || enemy.IsDead) return;
        HitEnemy(enemy, from, rate * SpecialMul, AttackType.Special);
        Player.NotifyAttackHit(enemy, AttackType.Special);
    }

    // ── 필살기 강화: 섬광 질주 ───────────────────────────────
    // 화면의 적들 사이를 잔상을 남기며 적마다 여러 번 가로질러 베고, 제자리로 돌아와 큰 X자 베기로 마무리 (내내 무적)
    IEnumerator FlashDashRoutine()
    {
        Player.IsAttacking = true;
        Player.PushInvincible();
        Player.SetControllable(false);
        Vector2 home = transform.position;

        // 자세: 하얗게 번쩍
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 1.2f, 0.8f);
        Player.SetFlash(1f);
        yield return new WaitForSeconds(_flashStanceTime);
        Player.SetFlash(0f);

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

            // 적을 가로질러 지나갔다가 되돌아오며 벤다 (지나간 자리에 궤적이 남아 별 모양으로 겹친다)
            for (int k = 0; k < _flashSlashCount; k++)
            {
                if (target == null || target.IsDead) break;
                Vector2 ep = target.transform.position;
                Vector2 dir = ep - cur;
                dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
                if (k > 0) dir = Quaternion.Euler(0f, 0f, k % 2 == 1 ? 32f : -32f) * dir; // 같은 길을 되짚지 않게 조금 튼다
                Vector2 dest = Player.ClampToMap(ep + dir * _flashPassDistance);

                StartCoroutine(Afterimage(cur, 0.35f));
                Player.LockFacing(faceRight: dest.x >= cur.x);
                _flashFacing = true;
                SuperSwing(); // 지나가며 휘두르는 모션
                SoundManager.Instance.PlaySFXPitch("SFX/Player_Dash", 1.4f + 0.1f * k, 0.5f);
                float t = 0f;
                while (t < _flashMoveTime)
                {
                    t += Time.deltaTime;
                    Player.TeleportTo(Vector2.Lerp(cur, dest, t / _flashMoveTime));
                    yield return null;
                }
                Player.TeleportTo(dest);

                HitEnemySpecial(target, cur, _flashSlashRate);
                StartCoroutine(SlashLine(cur, dest, 0.15f, 0.35f, SlashBlue));
                VFXManager.Instance.Play("SlashBurstVFX", ep);
                SoundManager.Instance.PlaySFXPitch("SFX/Player_Sword", 1.2f + 0.1f * k, 0.8f);
                IngameManager.Instance.ShakeCamera(0.05f, 0.06f + 0.02f * k);
                if (k == _flashSlashCount - 1) StartCoroutine(RingFx(null, 0.3f, 1.6f, 0.12f, 0.3f, SlashBlue, ep));

                cur = dest;
                yield return new WaitForSeconds(_flashSlashInterval);
            }
        }

        // 제자리로 돌아와 숨을 고르고 큰 X자 베기
        StartCoroutine(Afterimage(cur));
        StartCoroutine(SlashLine(cur, home, 0.15f, 0.25f, SlashBlue));
        Player.TeleportTo(home);
        UnlockFlashFacing();
        StartCoroutine(RingFx(transform, 1.8f, 0.3f, 0.08f, 0.18f, SlashBlue));
        yield return new WaitForSeconds(0.2f);
        SuperSwing();
        ScreenXSlash(_flashFinishRate);

        Player.StartInvincible(0.5f);
        Player.PopInvincible();
        if (!Player.IsGameOver) Player.SetControllable(true);
        Player.EndAttack();
    }

    bool _flashFacing; // 질주하는 방향을 보도록 고정했는지

    void UnlockFlashFacing()
    {
        if (!_flashFacing) return;
        _flashFacing = false;
        Player.UnlockFacing();
    }

    // ── 필살기 강화: 하늘 가르기 ─────────────────────────────
    // 하늘로 뛰어올라 사라졌다가 커서 위치로 내려찍는다. 떨어진 자리에 충격파, 사방으로 갈라진 균열이 잠시 뒤 터진다
    IEnumerator SkySplitRoutine()
    {
        Player.IsAttacking = true;
        Player.PushInvincible();
        Player.SetControllable(false);
        var body = Player.CharSprite;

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
        float radius = _skyImpactRadius * Player.RangeFor(SKILL.SPECIAL);
        float ringSize = ringSprite != null ? Mathf.Max(0.01f, ringSprite.bounds.size.x) : 1f;
        mark.transform.localScale = Vector3.one * (radius * 2f / ringSize);
        Vector2 target = Player.ClampToMap(Utils.GetMousePos());
        mark.transform.position = target;
        StartCoroutine(RingFx(mark.transform, radius * 2f, radius, 0.1f, _skyAimTime, SlashBlue)); // 바깥 고리가 표시까지 좁혀지면 떨어진다
        t = 0f;
        while (t < _skyAimTime)
        {
            t += Time.deltaTime;
            target = Player.ClampToMap(Utils.GetMousePos());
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
        Player.TeleportTo(target);
        if (body != null) body.enabled = true;

        // 4) 충격: 범위 피해 + 충격파 + 큰 흔들림
        HitArea(target, radius, _skyImpactRate * SpecialMul, AttackType.Special);
        VFXManager.Instance.Play("GroundHitVFX", target);
        VFXManager.Instance.Play("ExplosionVFX", target);
        var wave = VFXManager.Instance.Play("SpringShockwave", target);
        if (wave != null) wave.transform.localScale = Vector3.one * (radius / 1.5f);
        SparkBurst(target, 50, 17f, SlashBlue);
        ChipBurst(target, 26, 7f);
        StartCoroutine(RingFx(null, 0.4f, radius * 1.5f, 0.35f, 0.35f, Color.white, target));
        StartCoroutine(ChainBlastFx(target, radius * 0.7f));
        SoundManager.Instance.PlaySFXPitch(ImpactSfx, 0.8f);
        SoundManager.Instance.PlaySFX("SFX/Gen_SwordPlant");
        DOTween.Complete(IngameManager.CamShakeId);
        IngameManager.Instance.ShakeCamera(0.35f, 0.35f);

        // 5) 균열: 사방으로 갈라졌다가 잠시 뒤 균열을 따라 터진다
        StartCoroutine(CracksRoutine(target));

        Player.StartInvincible(0.5f);
        Player.PopInvincible();
        if (!Player.IsGameOver) Player.SetControllable(true);
        Player.EndAttack();
    }

    // 떨어진 자리를 빙 돌아가며 작은 폭발이 잇따라 터진다 (보여주기만, 피해 없음)
    IEnumerator ChainBlastFx(Vector2 center, float radius)
    {
        const int Count = 6;
        float baseAngle = Random.Range(0f, 360f);
        for (int i = 0; i < Count; i++)
        {
            yield return new WaitForSeconds(0.03f);
            Vector2 dir = Quaternion.Euler(0f, 0f, baseAngle + 360f / Count * i) * Vector2.right;
            Vector2 pos = center + dir * radius;
            VFXManager.Instance.Play("ExplosionSmallVFX", pos);
            ChipBurst(pos, 4, 4.5f);
        }
    }

    // 균열을 따라 안쪽부터 바깥쪽으로 터져 나간다 (보여주기만, 피해는 CracksRoutine이 준다)
    IEnumerator CrackBlastFx(Vector2 center, Vector2 end)
    {
        const int Count = 3;
        for (int i = 1; i <= Count; i++)
        {
            Vector2 pos = Vector2.Lerp(center, end, i / (float)Count);
            VFXManager.Instance.Play("ExplosionSmallVFX", pos);
            SparkBurst(pos, 9, 9f, SlashBlue);
            ChipBurst(pos, 4, 5f);
            yield return new WaitForSeconds(0.04f);
        }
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
        float width = _skyCrackWidth * Player.RangeFor(SKILL.SPECIAL);
        foreach (var (line, end) in lines)
        {
            Vector2 dir = end - center;
            float len = dir.magnitude;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            foreach (var col in HitQuery.TargetsInBox(center + dir * 0.5f, new Vector2(len, width), angle))
            {
                if (!col.TryGetComponent(out EnemyHitbox _)) continue;
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hit.Add(enemy)) continue;
                HitEnemySpecial(enemy, center, _skyCrackRate);
            }
            StartCoroutine(SlashLine(center, end, 0.35f, 0.3f, new Color(0.75f, 0.9f, 1f)));
            StartCoroutine(CrackBlastFx(center, end));
        }
        SoundManager.Instance.PlaySFX("SFX/AreaDamage", 0.8f);
        IngameManager.Instance.ShakeCamera(0.15f, 0.15f);
        Destroy(root);
    }

    // ── 필살기 강화: 영검 해방 ───────────────────────────────
    // 일정 시간 검이 빛의 검으로: 기본기를 쓰면 검기가(내부 쿨타임 있음) 날아가고, 특수기 쿨타임이 절반. 끝날 때 남은 힘으로 화면을 한 번 더 벤다
    float _bladeUntil, _nextBladeWave;
    bool _bladeOn;
    GameObject _bladeAura;
    static readonly Color BladeTint = new Color(0.8f, 0.95f, 1f);

    public bool SpiritBladeActive => _bladeOn && Time.time < _bladeUntil;

    IEnumerator SpiritBladeStartRoutine()
    {
        Player.IsAttacking = true;
        SoundManager.Instance.PlaySFX("SFX/Player_SpecialCharge");
        float t = 0f;
        bool white = false;
        while (t < _bladeChargeTime)
        {
            t += 0.06f;
            white = !white;
            Player.SetFlash(white ? 1f : 0f);
            yield return new WaitForSeconds(0.06f);
        }
        Player.SetFlash(0f);
        Player.EndAttack();
        if (Player.IsGameOver) yield break;

        _bladeOn = true;
        _bladeUntil = Time.time + _bladeDuration;
        _nextBladeWave = 0f;
        VFXManager.Instance.Play("PowerBurstVFX", transform.position);
        SoundManager.Instance.PlaySFX("SFX/Gen_Buff");
        SoundManager.Instance.PlaySFX("SFX/Player_StrongSword");
        IngameManager.Instance.ShakeCamera(0.2f, 0.18f);
        ClearAttached(ref _bladeAura);
        _bladeAura = SpawnAttached("MoonAura");
        if (Player.CharSprite != null) Player.CharSprite.color = BladeTint;
    }

    void Update()
    {
        if (_bladeOn && Time.time >= _bladeUntil) EndSpiritBlade(finish: true);
        UpdateDashHaste();
    }

    /// <summary>
    /// 기본기를 쓸 때 (RabbitSwordSkills): 영검 해방 중이면 커서 쪽으로 검기.
    /// 피해 = 기본기 피해 + 필살기 피해의 일부, 필살기 적중으로 알린다 (젖은 리본 등)
    /// </summary>
    public void OnBasicStarted()
    {
        if (!SpiritBladeActive || Time.time < _nextBladeWave) return; // 공격 속도가 빨라도 검기는 일정 간격으로
        _nextBladeWave = Time.time + _bladeWaveCooldown;
        Vector2 from = Player.Attack != null ? (Vector2)Player.Attack.transform.position : (Vector2)transform.position;
        Vector2 dir = Utils.GetMousePos() - from;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        float rate = _bladeWaveRate + SpecialRate * _bladeSpecialShare;
        var wave = VFXManager.Instance.Play("SwordWaveVFX", from, Quaternion.Euler(0f, 0f, angle));
        if (wave != null && wave.TryGetComponent(out PlayerProjectile proj))
        {
            wave.transform.localScale = Vector3.one * 1.7f;
            proj.Launch(Player, dir, _bladeWaveSpeed, _bladeWaveRange, 1f, rate, AttackType.Special, BladeWaveHit, easeOut: true);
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
        if (SpiritBladeActive) Player.RefundSuperCooldown(_bladeSuperRefund);
    }

    void EndSpiritBlade(bool finish)
    {
        if (!_bladeOn) return;
        _bladeOn = false;
        ClearAttached(ref _bladeAura);
        if (Player.CharSprite != null && Player.CharSprite.color == BladeTint) Player.CharSprite.color = Color.white;
        if (finish && !Player.IsGameOver) ScreenXSlash(_bladeFinishRate); // 남은 힘으로 마지막 한 번
    }
}
