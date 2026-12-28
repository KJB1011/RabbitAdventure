using UnityEngine;
using System;
using System.Collections;
using DG.Tweening;

/// <summary>
/// Enemy들의 기초Base를 담당하는 스크립트
/// 기본 스탯, 생성, 연출, 피해, 죽음 등의 기능이 들어있습니다.
/// </summary>
public abstract class EnemyBase : MonoBehaviour
{
    public int _totalHp = 1000;
    public int _nowHp;
    public float hpRate => (float)_nowHp / _totalHp;

    public event Action OnDied;

    [Header("처치 보상")]
    [SerializeField] int _goldRewardMin = 4;   // 처치 시 골드 (최소~최대, 최대값 포함)
    [SerializeField] int _goldRewardMax = 6;

    [Header("등장 연출")]
    [SerializeField] protected float _entranceDuration = 1.2f;
    [SerializeField] protected float _entranceOffsetX = 20f;

    [Header("사망 연출")]
    [SerializeField] float _bounceHeight = 3f;
    [SerializeField] float _bounceUpTime = 0.3f;
    [SerializeField] float _fallSpeed = 15f;
    [SerializeField] float _fallDistance = 10f;
    [SerializeField] float _spinSpeed = 720f;

    [Header("전투 연출")]
    [SerializeField] SpriteRenderer _enemySprite;
    [Tooltip("스프라이트 원본이 오른쪽을 보고 있으면 체크 (플레이어 쪽으로 뒤집을 때 기준)")]
    [SerializeField] bool _spriteFacesRight = true;

    UIHPBar _hpBar; // 노드가 지정해 준 HP바 (없으면 기본 HP바 사용)

    public bool IsDead { get; protected set; }
    public SpriteRenderer CharSprite { get => _enemySprite; }

    /// <summary>코드로 만드는 적(수정 씨앗, 슬라임 분신 등)이 자기 그림을 지정할 때</summary>
    protected void SetCharSprite(SpriteRenderer sr) => _enemySprite = sr;

    // ── 가짜 (거울 슬라임 분신) ──
    // 가짜는 맞아도 피해를 받지 않고 깜빡이기만 한다. 피해 숫자도 띄우지 않는다.
    static readonly System.Collections.Generic.List<EnemyBase> _decoys = new();

    /// <summary>true면 가짜 (적중 알림·피해 숫자 없음)</summary>
    public virtual bool IsDecoy => false;

    protected void RegisterDecoy(bool on)
    {
        if (on) { if (!_decoys.Contains(this)) _decoys.Add(this); }
        else _decoys.Remove(this);
    }

    /// <summary>이 위치에 가짜 적이 있는지 (피해 숫자를 띄울지 판단, 숫자는 보통 적의 위치에 뜬다)</summary>
    public static bool IsDecoyAt(Vector3 worldPos)
    {
        foreach (var d in _decoys)
            if (d != null && ((Vector2)(d.transform.position - worldPos)).sqrMagnitude < 0.0025f) return true;
        return false;
    }
    /// <summary>적 그림의 애니메이터 (히트스톱 때 이 적의 동작만 잠깐 멈추는 데 사용, 없으면 null)</summary>
    public Animator Anim
    {
        get
        {
            if (!_animSearched) { _anim = GetComponentInChildren<Animator>(true); _animSearched = true; }
            return _anim;
        }
    }
    Animator _anim;
    bool _animSearched;

    // ── 이 적의 시간만 멈추기 (검사 필살기 "연속 일섬") ─────────────────
    // 멀티플레이를 고려해 게임 전체 시간(Time.timeScale)은 건드리지 않는다. 대신 이 적의
    //   ① 패턴 코루틴 (RunPausable로 감싸서 실행) ② 움직임 트윈 ③ 애니메이션 을 멈췄다가 그대로 이어 간다.
    // 이미 쏜 탄환은 계속 날아가고, 멈춘 동안에도 피해는 받는다.

    int _freezeCount;       // 여러 명이 동시에 멈출 수 있으므로 횟수로 센다
    float _frozenSince;     // 이번에 멈추기 시작한 때
    float _frozenTotal;     // 지금까지 멈춰 있던 시간의 합
    int _stopAllCount;      // StopAllCoroutines를 부른 횟수
    readonly System.Collections.Generic.List<Tween> _pausedTweens = new();

    public bool IsFrozen => _freezeCount > 0 && !IsDead;
    float FrozenSeconds => _frozenTotal + (_freezeCount > 0 ? Time.time - _frozenSince : 0f);

    /// <summary>이 적이 만든 경고·낙하물 등. 멈출 때 이것들의 움직임도 같이 멈춘다 (안 그러면 경고만 먼저 끝난다)</summary>
    protected virtual System.Collections.Generic.List<GameObject> SpawnedObjects => null;

    /// <summary>이 적을 멈춘다. 반드시 Unfreeze와 짝으로</summary>
    public void Freeze()
    {
        _freezeCount++;
        if (_freezeCount > 1) return;

        _frozenSince = Time.time;
        IngameManager.Instance.FreezeAnimator(Anim);

        var playing = DOTween.PlayingTweens();
        if (playing == null) return;
        foreach (var tween in playing)
        {
            if (!OwnsTween(tween.target)) continue;
            tween.Pause();
            _pausedTweens.Add(tween);
        }
    }

    public void Unfreeze()
    {
        if (_freezeCount == 0) return;
        _freezeCount--;
        if (_freezeCount > 0) return;

        _frozenTotal += Time.time - _frozenSince;
        if (IngameManager.Instance != null) IngameManager.Instance.UnfreezeAnimator(Anim);
        foreach (var tween in _pausedTweens)
            if (tween.IsActive()) tween.Play(); // 멈춘 사이 정리된 트윈은 건너뛴다
        _pausedTweens.Clear();
    }

    // 내 몸이나 내가 만든 물체를 움직이는 트윈인지
    bool OwnsTween(object target)
    {
        GameObject go = target as GameObject;
        if (target is Component component && component != null) go = component.gameObject;
        if (go == null) return false;
        if (go.transform.IsChildOf(transform)) return true;
        var spawned = SpawnedObjects;
        return spawned != null && spawned.Contains(go.transform.root.gameObject);
    }

    // 적의 코루틴은 모두 멈출 수 있게 감싸서 실행한다 (패턴 코드는 평소처럼 StartCoroutine을 쓰면 된다)
    public new Coroutine StartCoroutine(IEnumerator routine) => base.StartCoroutine(RunPausable(routine));

    public new void StopAllCoroutines()
    {
        _stopAllCount++;
        base.StopAllCoroutines();
    }

    /// <summary>routine을 대신 한 걸음씩 실행하면서, 이 적이 멈춰 있는 동안에는 다음 걸음으로 넘어가지 않는다</summary>
    public IEnumerator RunPausable(IEnumerator routine)
    {
        // yield return으로 부른 안쪽 코루틴은 위에 쌓아 두고, 끝나면 바깥쪽으로 돌아온다
        var stack = new System.Collections.Generic.Stack<IEnumerator>();
        stack.Push(routine);
        int stopAllCount = _stopAllCount;

        while (stack.Count > 0)
        {
            if (!stack.Peek().MoveNext())
            {
                stack.Pop();
                // 안쪽에서 전부 멈추기로 했거나 적이 사라졌으면 바깥쪽도 이어 가지 않는다
                if (this == null || !gameObject.activeInHierarchy || stopAllCount != _stopAllCount) yield break;
                continue;
            }

            object step = stack.Peek().Current;
            if (step is IEnumerator inner) { stack.Push(inner); continue; }

            float frozenBefore = FrozenSeconds;
            yield return step;

            // WaitForSeconds는 멈춘 동안에도 시간이 흐르므로, 멈춰 있던 만큼 더 기다린다
            float owed = step is WaitForSeconds ? FrozenSeconds - frozenBefore : 0f;
            while (IsFrozen || owed > 0f)
            {
                yield return null;
                if (!IsFrozen) owed -= Time.deltaTime;
            }
        }
    }

    /// <summary>이 적 전용 HP바 지정 (적이 여러 마리 나올 때 각자 다른 바를 쓰게)</summary>
    public void BindHPBar(UIHPBar bar) => _hpBar = bar;

    /// <summary>지정한 위치를 바라보도록 스프라이트를 좌우로 뒤집는다</summary>
    public void FaceTo(Vector2 targetPos)
    {
        if (_enemySprite == null) return;
        float dx = targetPos.x - transform.position.x;
        if (Mathf.Abs(dx) < 0.01f) return; // 바로 위·아래에 있으면 그대로
        bool targetIsRight = dx > 0f;
        _enemySprite.flipX = targetIsRight != _spriteFacesRight;
    }

    // virtual: 허수아비(EnemyTrainingDummy)처럼 체력 대신 다른 처리를 하는 적이 재정의한다
    /// <summary>이 적의 디버프 (처음 쓸 때 컴포넌트를 붙인다)</summary>
    public EnemyDebuffs Debuffs
    {
        get
        {
            if (_debuffs == null && !TryGetComponent(out _debuffs))
                _debuffs = gameObject.AddComponent<EnemyDebuffs>();
            return _debuffs;
        }
    }
    EnemyDebuffs _debuffs;

    /// <param name="source">어느 스킬의 피해인지 (결과창 스킬별 피해량용). null이면 기타 (아티팩트·디버프 등)</param>
    public virtual void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || damage <= 0) return;

        // 젖음 등 "받는 피해 증가" 디버프: 늘어난 만큼을 파란 숫자로 따로 보여준다
        float takenMul = _debuffs != null ? _debuffs.DamageTakenMultiplier : 1f;
        if (takenMul > 1f)
        {
            int bonus = Mathf.RoundToInt(damage * (takenMul - 1f));
            if (bonus > 0)
            {
                damage += bonus;
                if (DamageTextManager.Instance != null)
                    DamageTextManager.Instance.ShowColored(bonus, new Color(0.45f, 0.75f, 1f), 0.75f, transform.position, prefix: "+");
            }
        }

        int before = _nowHp;
        _nowHp = ClampHp(_nowHp - damage);

        // 전투 통계 — 실제로 깎인 HP만 집계
        if (IngameManager.Instance._isBattle)
            IngameManager.Instance.AddDamage(before - _nowHp, source);

        if (_hpBar != null) _hpBar.SetBarValue(hpRate);
        else IngameManager.Instance.SetHPBar(hpRate);

        if (_nowHp <= 0)
            Die();
    }

    // 데미지 적용 후 HP 보정. 보스 페이즈처럼 HP 하한이 다른 적은 이것만 재정의
    protected virtual int ClampHp(int hp) => Mathf.Max(hp, 0);

    protected virtual void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (_debuffs != null) _debuffs.ClearAll(); // 머리 위 디버프 아이콘 정리

        // 패턴 즉시 중단
        StopAllCoroutines();
        var attack = GetComponent<EnemyAttack>();
        if (attack != null)
            attack.ClearAll();

        // 마지막 적일 때만: 탄환 전체 제거 + 살아 있는 플레이어 모두 무적
        // (듀오처럼 동료가 남아 있으면 동료의 탄과 전투는 그대로 이어진다)
        if (!AnyOtherEnemyAlive())
        {
            VFXManager.Instance.ClearAllBullets();

            foreach (var player in PlayerController.All)
                if (player != null && player.IsAlive)
                    player.StartInvincible(5f);
        }

        int reward = UnityEngine.Random.Range(_goldRewardMin, _goldRewardMax + 1);
        IngameManager.Instance.AddGold(reward);

        VFXManager.Instance.Play("FinishHit", transform.position); // (해골이 피어오르던 EnemyDeathVFX는 2026.12.03 제거)
        SoundManager.Instance.PlaySFX("SFX/Slain");

        OnDied?.Invoke();

        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        StartCoroutine(DeathRoutine());
    }

    bool AnyOtherEnemyAlive()
    {
        foreach (var enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (enemy != this && !enemy.IsDead && enemy.gameObject.activeInHierarchy)
                return true;
        return false;
    }

    protected IEnumerator EntranceFromRight(Vector2 targetPos)
    {
        Vector2 startPos = targetPos + Vector2.right * _entranceOffsetX;
        transform.position = startPos;
        FaceTo(targetPos); // 들어오는 방향(왼쪽)을 보면서 등장
        transform.position = startPos;

        float elapsed = 0f;
        while (elapsed < _entranceDuration)
        {
            elapsed += Time.deltaTime;
            float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / _entranceDuration), 3f);
            transform.position = Vector2.Lerp(startPos, targetPos, t);
            yield return null;
        }
        transform.position = targetPos;
    }

    IEnumerator DeathRoutine()
    {
        foreach (var col in GetComponentsInChildren<Collider2D>())
            col.enabled = false;

        Vector3 startPos = transform.position;
        Vector3 peakPos = startPos + Vector3.up * _bounceHeight;

        float elapsed = 0f;
        while (elapsed < _bounceUpTime)
        {
            elapsed += Time.deltaTime;
            float eased = 1f - Mathf.Pow(1f - elapsed / _bounceUpTime, 2f);
            transform.position = Vector3.Lerp(startPos, peakPos, eased);
            transform.Rotate(0f, 0f, _spinSpeed * Time.deltaTime);
            yield return null;
        }

        Vector3 fallTarget = peakPos + Vector3.down * _fallDistance;
        elapsed = 0f;
        float fallDuration = _fallDistance / _fallSpeed;

        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;
            float eased = Mathf.Pow(elapsed / fallDuration, 2f);
            transform.position = Vector3.Lerp(peakPos, fallTarget, eased);
            transform.Rotate(0f, 0f, _spinSpeed * Time.deltaTime);
            yield return null;
        }

        gameObject.SetActive(false);
    }
}