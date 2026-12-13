using System;
using System.Collections;
using UnityEngine;
using static Defines;

/// <summary>
/// 토끼 검사의 스킬.
///   기본기 : 앞을 벤다 (모양은 PlayerAttack, 숙련도 강화로 찌르기·3연타 등으로 바뀐다)
///   특수기 : 잠시 힘을 모아 앞을 크게 벤다 (800%)
///   필살기 : 화면이 유리처럼 깨지는 연출과 함께 화면의 모든 적을 벤다 (3000%)
///
/// 숙련도 강화는 같은 오브젝트의 RabbitSwordUpgrades가 동작을 맡고,
/// 이 클래스는 PlayerController가 부르는 CharacterSkills 훅을 그쪽으로 이어 준다.
/// (총잡이는 RabbitGunnerSkills 한 클래스에 스킬과 강화가 함께 있다)
/// 특수기 애니메이션(준비 자세에서 붙잡았다가 휘두르기)도 검사만 쓰므로 여기에 있다.
/// </summary>
public class RabbitSwordSkills : CharacterSkills
{
    [Header("특수기")]
    [SerializeField] float _superChargeTime = 0.5f;
    [SerializeField] float _superDamageRate = 8f;
    [SerializeField, Range(0f, 1f)] float _superChargeSpeedRate = 0.5f; // 특수기 차징 중 이동속도 배율 (0.5 = 절반)

    [Header("필살기")]
    [SerializeField] float _specialDamageMultiplier = 30f;
    [SerializeField] float _specialInvincibleDelay = 1.5f;   // 차징 시간 (이후 연출 동안 무적)
    [SerializeField] float _afterEffectInvincibleTime = 0.5f; // 연출이 끝나고 화면이 걷힌 뒤 추가 무적

    RabbitSwordUpgrades _upgrades;
    SpecialSkillEffect _specialSkillEffect;

    /// <summary>필살기 한 번의 피해 배율 (필살기 피해 증가 포함, 영검 해방 검기가 일부를 보너스로 가져간다)</summary>
    public float SpecialRate => _specialDamageMultiplier * (1f + Player.SpecialDamageBonus);

    protected override void Awake()
    {
        base.Awake();
        _upgrades = GetComponent<RabbitSwordUpgrades>();
        if (_upgrades == null) _upgrades = gameObject.AddComponent<RabbitSwordUpgrades>(); // 프리팹에 없으면 기본값으로 추가
    }

    /// <summary>특수기 차징 중 이동속도 배율 (강화 특수기 "모아베기"도 같이 쓴다)</summary>
    public float SuperChargeSpeedRate => _superChargeSpeedRate;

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
    public override void StartBasic(Action onDone)
    {
        Player.Attack.AttackStart(onDone);
        if (_upgrades != null) _upgrades.OnBasicStarted(); // 영검 해방 중이면 검기
    }

    public override float ConsumeAttackEmpower() => _upgrades != null ? _upgrades.ConsumeAttackEmpower() : 1f;

    // ── 특수기 ───────────────────────────────────────────────
    public override IEnumerator SuperRoutine()
    {
        if (_upgrades != null) _upgrades.OnSuperStarted(); // 영검 해방 중이면 쿨타임 일부 돌려받기

        // 특수기 강화(모아베기 등)를 골랐으면 그 동작으로
        // (StartCoroutine 대신 그대로 이어서 실행 → PlayerController가 노드 이동 때 한꺼번에 멈출 수 있게)
        if (_upgrades != null && _upgrades.HasSuperUpgrade)
        {
            yield return _upgrades.SuperRoutine();
            yield break;
        }

        Player.IsAttacking = true;
        Player.BeginEmpoweredAttack();
        SuperWindup(); // 칼을 잡고 준비 자세 → 베는 순간까지 기다림

        // 누른 순간부터 이펙트가 나가기 전까지 이동속도 감소
        Player.SetMoveSpeedRate(_superChargeSpeedRate);

        // 차징 (하얗게 깜빡임)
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
        Player.SetMoveSpeedRate(1f);

        Player.SetDamageMultiplier(_superDamageRate);
        bool attackDone = false;
        SuperSwing(); // 베는 순간 휘두르기
        Player.Attack.SuperAttackStart(() => attackDone = true);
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
        // 강화(섬광 질주·하늘 가르기·영검 해방)가 필살기를 통째로 바꾸는 경우
        if (_upgrades != null && _upgrades.OverridesSpecial)
        {
            yield return _upgrades.SpecialOverrideRoutine();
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

    void DealSpecialDamage()
    {
        float rate = _specialDamageMultiplier;
        DealSpecialHit(rate);
        if (_upgrades != null) _upgrades.OnSpecialDamageDealt(); // 연속 일섬: 추가 섬격
    }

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
    public override float DashDistanceRate => _upgrades != null ? _upgrades.DashDistanceRate : 1f;
    public override float DashDurationRate => _upgrades != null ? _upgrades.DashDurationRate : 1f;
    public override bool OverridesDash => _upgrades != null && _upgrades.HasBlink;
    public override IEnumerator DashOverrideRoutine() => _upgrades.BlinkRoutine();
    public override void OnDashStarted(Vector2 startPos) { if (_upgrades != null) _upgrades.OnDashBegin(); }
    public override void OnDashAim(Vector2 dir) { if (_upgrades != null) _upgrades.OnDashAim(dir); }
    public override void OnDashMoving() { if (_upgrades != null) _upgrades.OnDashMoving(); }
    public override void OnDashFinished() { if (_upgrades != null) _upgrades.OnDashFinished(); }

    // ── 피격 · 적중 ──
    public override bool TryBlockHit() => _upgrades != null && _upgrades.TryParry();

    // ── 숙련도 강화 ──
    public override bool ApplyUpgrade(SkillUpgradeType type) => _upgrades != null && _upgrades.Apply(type);
    public override bool RemoveUpgrade(SkillUpgradeType type) => _upgrades != null && _upgrades.Remove(type);

    // ── 상태 정리 ──
    public override void OnNodeMove()
    {
        // 특수기 준비 자세에서 붙잡혀 있었다면 풀고 기본 자세로
        bool wasHolding = _superHolding;
        StopSuperHold();
        if (wasHolding) Player.Anim.Play("Idle", 0, 0f);
        if (_upgrades != null) _upgrades.OnNodeMove(); // 강화 쪽 코루틴·버프도 정리
    }

    public override void OnResetState()
    {
        StopSuperHold();
        if (_upgrades != null) _upgrades.ResetStates(); // 받아치기 자세, 투지 게이지, 다음 공격 강화 등
    }
}
