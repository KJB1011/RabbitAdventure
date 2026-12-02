using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Defines;

/// <summary>
/// 토끼 마법사의 스킬. 기본기를 뺀 스킬은 마나(MP)를 쓴다.
///
/// 마나 : 최대 100, 초당 10 회복. 기본기를 뺀 스킬을 쓰면 1초 동안 회복이 멈춘다 (레이저 중에는 계속 멈춤).
///        머리 위 HP 숫자 아래 게이지(UIManaBar)로 보여준다. 노드를 옮기거나 다시 시작하면 가득 찬다.
///
///   기본기 : 커서 위치에 작은 원이 나타나고 0.25초 뒤 폭발 (150%, 쿨타임 1초, 거리 제한 없음)
///   회피기 : 커서 쪽으로 텔레포트 (마나 10, 쿨타임 1초). 이동 중 무적은 없고 도착한 뒤 0.2초 무적
///   특수기 : 플레이어 주위에 마력탄 3개를 만들고 0.1초 간격으로 발사 (마나 40, 쿨타임 0.3초)
///            쓴 순간의 커서 위치로 휘어 날아가 그 자리에서 폭발 (각 200%)
///   필살기 : 1초 차징 후 레이저 (마나 50 이상일 때만, 쿨타임 없음)
///            0.25초마다 1000%, 초당 마나 50 소모, 마나가 다 닳거나 회피기를 쓰면 끝
///            레이저는 커서를 느리게 따라 돌고, 차징·레이저 중에는 이동속도 50%
///
/// 쿨타임(기본기 1초, 회피기 1초, 특수기 0.3초, 필살기 0초)은 프리팹의 PlayerController에 있다.
/// 필살기는 쿨타임이 없는 대신 "게이지식 필살기" 훅(UsesSpecialGauge)으로 마나 50 미만이면 막는다.
/// 숙련도 강화는 아직 없다 (SkillMasteryManager에 트랙이 없으면 상점에서 "준비 중").
/// </summary>
public class RabbitMageSkills : CharacterSkills
{
    [Header("마나")]
    [SerializeField] float _maxMana = 100f;
    [SerializeField] float _manaRegen = 10f;          // 초당
    [SerializeField] float _regenDelay = 1f;          // 기본기를 뺀 스킬을 쓴 뒤 회복이 멈추는 시간

    [Header("기본기: 마력 폭발")]
    [SerializeField] float _basicRadius = 0.9f;
    [SerializeField] float _basicDelay = 0.25f;       // 원이 나타나고 터지기까지
    [SerializeField] float _basicDamageRate = 1.5f;   // 150%

    [Header("회피기: 텔레포트")]
    [SerializeField] float _teleportMana = 10f;
    [SerializeField] float _teleportInvincible = 0.2f; // 도착한 뒤 무적

    [Header("특수기: 마력탄")]
    [SerializeField] float _orbMana = 40f;
    [SerializeField] int _orbCount = 3;
    [SerializeField] float _orbAppearTime = 0.08f;    // 마력탄이 생기고 첫 발이 나가기까지
    [SerializeField] float _orbInterval = 0.1f;       // 발사 간격
    [SerializeField] float _orbSpawnRadius = 0.8f;    // 플레이어 주위 어디에 생기는지
    [SerializeField] float _orbSpeed = 12f;
    [SerializeField] float _orbBlastRadius = 1.4f;    // 중간 크기 원
    [SerializeField] float _orbDamageRate = 2f;       // 각 200%

    [Header("필살기: 마력 레이저")]
    [SerializeField] float _laserMinMana = 50f;
    [SerializeField] float _laserChargeTime = 1f;
    [SerializeField] float _laserManaPerSecond = 50f;
    [SerializeField] float _laserTickInterval = 0.25f;
    [SerializeField] float _laserDamageRate = 10f;    // 틱당 1000%
    [SerializeField, Range(0f, 1f)] float _laserMoveRate = 0.5f; // 차징·레이저 중 이동속도
    [SerializeField] float _laserTurnSpeed = 70f;     // 커서를 따라 도는 속도 (초당 각도, 작을수록 느리게)
    [SerializeField] float _laserLength = 24f;
    [SerializeField] float _laserWidth = 0.7f;
    [SerializeField] float _laserMuzzleOffset = 0.5f; // 조준점(AttackArea)에서 레이저가 시작되는 거리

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
        // 머리 위 HP 숫자 바로 아래에 마나 게이지
        if (_manaBar == null && Player.HpText != null)
            _manaBar = UIManaBar.Create((RectTransform)Player.HpText.transform, _laserMinMana / _maxMana);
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
    IEnumerator RingBurst(Vector2 pos, float radius, float time)
    {
        var ring = MakeSprite("MagicRing", _ringSprite, pos, 9, Magic(0.95f), radius * 0.6f);
        var flash = MakeSprite("MagicFlash", _orbSprite, pos, 8, Magic(0.9f), radius * 2.2f);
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
                ring.color = Magic(0.95f * (1f - k));
            }
            if (flash != null)
            {
                flash.transform.localScale = flashScale * Mathf.Lerp(0.6f, 1.1f, ease);
                flash.color = Magic(0.9f * (1f - k) * (1f - k));
            }
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
        if (flash != null) Destroy(flash.gameObject);
    }

    // center 반경 안의 적(과 상자)에게 한 번씩 피해. 맞힌 적 수를 돌려준다
    int HitCircle(Vector2 center, float radius, float rate, AttackType type)
    {
        int count = 0;
        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var col in Physics2D.OverlapCircleAll(center, radius))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !hitEnemies.Add(enemy)) continue;
                DamageEnemy(enemy, rate, type, 0.06f);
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
        int damage = Mathf.Max(1, Mathf.RoundToInt(Player.DamageReturn(out bool isCrit) * rate));
        enemy.DamageTaken(damage);
        IngameManager.Instance.Flash(enemy.CharSprite, flashTime);
        DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);
        Player.NotifyAttackHit(enemy, type);
    }

    // ── 기본기: 마력 폭발 ────────────────────────────────────
    public override bool CanUseBasic => !LaserBusy;

    public override void StartBasic(Action onDone)
    {
        Vector2 target = Player.ClampToMap(Utils.GetMousePos()); // 거리 제한 없음 (맵 안으로만)
        StartCoroutine(BasicBlastRoutine(target));
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicCast", 0.06f, 1.15f);
        onDone?.Invoke(); // 쓰는 순간 끝 (폭발은 따로 진행, 바로 다른 행동 가능)
    }

    IEnumerator BasicBlastRoutine(Vector2 pos)
    {
        float radius = _basicRadius * Player.RangeMultiplier; // 공격범위 증가(아티팩트)는 폭발 크기로

        // 터질 자리 표시: 고리 + 가운데서부터 차오르는 원
        var ring = MakeSprite("BlastRing", _ringSprite, pos, 3, Magic(0.85f), radius * 2f);
        var fill = MakeSprite("BlastFill", _circleSprite, pos, 2, Magic(0.25f), radius * 2f);
        Vector3 fillFull = fill != null ? fill.transform.localScale : Vector3.zero;

        float t = 0f;
        while (t < _basicDelay)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / _basicDelay);
            if (fill != null) fill.transform.localScale = fillFull * k;
            if (ring != null) ring.transform.Rotate(0f, 0f, -180f * Time.deltaTime);
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
        if (fill != null) Destroy(fill.gameObject);

        // 펑
        StartCoroutine(RingBurst(pos, radius, 0.3f));
        VFXManager.Instance.Play("LightHitVFX", pos);
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicBurst", 0.08f, 1.15f);
        HitCircle(pos, radius, _basicDamageRate, AttackType.Basic);
    }

    // ── 회피기: 텔레포트 ─────────────────────────────────────
    public override bool CanUseDash => HasMana(_teleportMana);
    public override bool OverridesDash => true;

    public override IEnumerator DashOverrideRoutine()
    {
        if (!TrySpend(_teleportMana)) yield break;
        CancelLaser(); // 레이저·차징 중이면 끊는다

        Player.RaiseDashStarted();
        Vector2 start = transform.position;
        Vector2 toMouse = Utils.GetMousePos() - start;
        float dist = Mathf.Min(Player.DashDistance, toMouse.magnitude);
        Vector2 dir = toMouse.sqrMagnitude > 0.0001f ? toMouse.normalized : Vector2.right;
        Vector2 target = Player.ClampToMap(start + dir * dist);

        SoundManager.Instance.PlaySFXVaried("SFX/Gen_Blink", 0.05f);
        VFXManager.Instance.Play("BlinkStartVFX", start);  // 펑 하고 사라지고
        StartCoroutine(RingBurst(start, 0.6f, 0.25f));
        Player.TeleportTo(target);
        VFXManager.Instance.Play("LightHitVFX", target);   // 반짝 하고 나타난다
        StartCoroutine(RingBurst(target, 0.8f, 0.3f));

        // 이동 중 무적은 없고, 도착한 뒤 잠깐 무적 (아티팩트의 "대쉬 후 무적"도 더한다)
        Player.StartInvincible(_teleportInvincible + Player.ExtraDashInvincibleTime);
        Player.RaiseDashEnded();

        Player.SetFlash(1f);
        yield return new WaitForSeconds(0.06f);
        Player.SetFlash(0f);
    }

    // ── 특수기: 마력탄 ───────────────────────────────────────
    public override bool CanUseSuper => !LaserBusy && HasMana(_orbMana);

    public override IEnumerator SuperRoutine()
    {
        if (!TrySpend(_orbMana)) yield break;
        Vector2 target = Player.ClampToMap(Utils.GetMousePos()); // 쓴 순간의 커서 위치로만 날아간다
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 0.85f);

        // 플레이어 주위에 마력탄을 만든다 (발사될 때까지 플레이어를 따라다닌다)
        var orbs = new GameObject[_orbCount];
        for (int i = 0; i < _orbCount; i++)
        {
            var sr = MakeSprite("ManaOrb", _orbSprite, (Vector2)transform.position + OrbOffset(i), 8, Magic(1f), 0.55f);
            if (sr == null) continue;
            orbs[i] = sr.gameObject;
            _pendingOrbs.Add(orbs[i]);
            VFXManager.Instance.Play("LightHitVFX", sr.transform.position);
        }

        float t = 0f, next = _orbAppearTime;
        int fired = 0;
        while (fired < _orbCount)
        {
            t += Time.deltaTime;
            for (int j = fired; j < _orbCount; j++)
                if (orbs[j] != null)
                    orbs[j].transform.position = (Vector2)transform.position + OrbOffset(j) + Vector2.up * (Mathf.Sin(t * 18f + j) * 0.05f);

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

    // i번째 마력탄의 자리 (위쪽부터 120도 간격)
    Vector2 OrbOffset(int i)
    {
        float angle = (90f + 360f / Mathf.Max(1, _orbCount) * i) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * _orbSpawnRadius;
    }

    // 플레이어 바깥쪽으로 튀어 나갔다가 목표 지점으로 휘어 날아가 폭발
    IEnumerator OrbFlight(GameObject orb, Vector2 target)
    {
        var trail = orb.AddComponent<TrailRenderer>();
        if (EffectMaterial != null) trail.sharedMaterial = EffectMaterial;
        trail.sortingLayerID = SortingLayer;
        trail.sortingOrder = 7;
        trail.time = 0.18f;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = AnimationCurve.Linear(0f, 0.22f, 1f, 0f);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(MagicColor, 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;

        Vector2 pos = orb.transform.position;
        Vector2 dir = pos - (Vector2)transform.position;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;

        // 처음에는 천천히 꺾다가 점점 세게 꺾어서 (빙글 도는 일 없이) 반드시 목표에 닿는다
        const float maxLife = 2f;
        float t = 0f;
        while (t < maxLife)
        {
            if (orb == null) yield break;
            t += Time.deltaTime;
            Vector2 to = target - pos;
            float dist = to.magnitude;
            float step = _orbSpeed * Mathf.Lerp(0.6f, 1.3f, Mathf.Clamp01(t / 0.3f)) * Time.deltaTime;
            if (dist <= step) { pos = target; break; }

            float turn = Mathf.Lerp(360f, 2400f, Mathf.Clamp01(t / 0.35f)) * Time.deltaTime;
            float angle = Vector2.SignedAngle(dir, to);
            dir = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -turn, turn)) * dir;
            pos += dir * step;
            orb.transform.position = pos;
            yield return null;
        }

        if (orb != null)
        {
            orb.transform.position = pos;
            var sr = orb.GetComponent<SpriteRenderer>();
            if (sr != null) sr.enabled = false;
            Destroy(orb, 0.25f); // 꼬리가 사라질 시간
        }

        // 펑 (중간 크기 원)
        float radius = _orbBlastRadius * Player.RangeMultiplier;
        StartCoroutine(RingBurst(pos, radius, 0.35f));
        VFXManager.Instance.Play("MissileHitVFX", pos);
        SoundManager.Instance.PlaySFXVaried("SFX/Gen_MagicBurst", 0.06f, 0.9f);
        IngameManager.Instance.ShakeCamera(0.06f, 0.05f);
        HitCircle(pos, radius, _orbDamageRate, AttackType.Super);
    }

    // ── 필살기: 마력 레이저 ──────────────────────────────────
    // 쿨타임 대신 "게이지식 필살기" 훅을 쓴다: 마나가 _laserMinMana 이상일 때만 사용 가능
    public override bool UsesSpecialGauge => true;
    public override float SpecialGaugeShadow => LaserBusy || _mana >= _laserMinMana ? 0f : 1f - _mana / _laserMinMana;
    public override float SpecialGaugeLeft => LaserBusy ? 0f : Mathf.Max(0f, Mathf.Ceil(_laserMinMana - _mana));
    public override bool TryUseSpecialGauge() => !LaserBusy && HasMana(_laserMinMana);

    public override IEnumerator SpecialRoutine()
    {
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

        float tick = 0f, life = 0f;
        while (!_laserCancel && !Player.IsGameOver && _mana > 0f)
        {
            float dt = Time.deltaTime;
            life += dt;
            _mana = Mathf.Max(0f, _mana - _laserManaPerSecond * dt);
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
        float width = _laserWidth * Player.RangeMultiplier;

        bool hitAny = false;
        var hitEnemies = new HashSet<EnemyBase>();
        var hitChests = new HashSet<ChestObject>();
        foreach (var col in Physics2D.OverlapBoxAll(center, new Vector2(_laserLength, width), angle))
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
        float width = _laserWidth * Player.RangeMultiplier;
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
        // 차징(1초)은 풀 이펙트 수명(3초)보다 짧으므로 아직 이 차징의 이펙트다 → 바로 풀로 돌려보낸다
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

    // ── 상태 정리 ────────────────────────────────────────────
    void ClearPendingOrbs()
    {
        foreach (var orb in _pendingOrbs)
            if (orb != null) Destroy(orb);
        _pendingOrbs.Clear();
    }

    public override void OnNodeMove()
    {
        CleanupLaser();
        ClearPendingOrbs();
        RefillMana(); // 다음 노드는 마나를 가득 채운 채로 시작
    }

    public override void OnResetState()
    {
        CleanupLaser();
        ClearPendingOrbs();
        RefillMana();
    }

    // 플레이어가 지워질 때 (연습방 캐릭터 교체 등): 세상에 남는 레이저·마력탄만 지운다
    // (플레이어 쪽 컴포넌트도 함께 지워지는 중일 수 있으므로 이동속도·깜빡임은 건드리지 않는다)
    void OnDisable()
    {
        CleanupLaser(restorePlayer: false);
        ClearPendingOrbs();
    }
}
