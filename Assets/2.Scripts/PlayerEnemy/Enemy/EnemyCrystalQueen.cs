using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 2스테이지 중간보스: 수정 여왕 (자수정 나방).
/// 맵에 공명 수정이 하나라도 서 있으면 보호막 때문에 피해를 받지 않는다 (맞아도 숫자·아티팩트 발동 없음).
/// 수정을 모두 부수면 보호막이 깨지고 잠시 비틀거린다 (딜 타임) → 끝날 무렵 충격파 → 수정이 다시 자란다.
/// 보호막이 있을 때 패턴: 공명 그물 (수정끼리 잇는 레이저 + 부채꼴 탄) → 자수정 비 → 공명 파동 (수정마다 퍼지는 탄)
/// 체력이 절반 아래로 내려가면 쉬는 시간이 줄고 자수정 비가 늘어난다.
/// </summary>
public class EnemyCrystalQueen : EnemyController
{
    [Header("이동 범위")]
    [SerializeField] Vector2 _arenaMin = new Vector2(-8f, -4.3f);
    [SerializeField] Vector2 _arenaMax = new Vector2(8f, 4.3f);
    [SerializeField] Vector2 _homePosition = new Vector2(5f, 0.5f);

    [Header("그림")]
    [SerializeField] Sprite _crystalSprite;   // 공명 수정
    [SerializeField] Sprite _shardSprite;     // 깨질 때 파편
    [SerializeField] Sprite _spikeSprite;     // 자수정 비
    [SerializeField] Sprite _shieldSprite;    // 보호막 고리

    [Header("공명 수정 · 보호막")]
    [SerializeField] int _crystalCount = 3;
    [SerializeField] int _crystalHp = 150;
    [SerializeField] float _crystalHitRadius = 0.6f;
    [SerializeField] float _crystalScale = 1.8f;
    [Tooltip("공명 수정이 자랄 수 있는 자리 (이 중에서 서로 떨어진 곳을 고른다)")]
    [SerializeField] Vector2[] _crystalSpots =
    {
        new Vector2(-6.5f, 3f), new Vector2(-6.5f, -3f), new Vector2(-2.5f, 3.4f), new Vector2(-2.5f, -3.4f),
        new Vector2(-4.5f, 0f), new Vector2(0.5f, 2.4f), new Vector2(0.5f, -2.4f),
    };
    [SerializeField] float _crystalMinGap = 3.5f;
    [SerializeField] float _shieldRadius = 1.6f;
    [SerializeField] float _crystalGrowTime = 0.8f;

    [Header("딜 타임 (보호막이 깨진 뒤)")]
    [SerializeField] float _staggerTime = 6f;
    [Tooltip("딜 타임이 끝날 무렵 충격파 경고 시간 (딜 타임에 포함)")]
    [SerializeField] float _quakeWarnTime = 1.3f;
    [SerializeField] float _quakeRadius = 3.2f;
    [SerializeField] int _quakeBullets = 18;
    [SerializeField] float _quakeBulletSpeed = 4.5f;

    [Header("공명 그물")]
    [SerializeField] float _webWarnTime = 1f;
    [SerializeField] float _webDuration = 2.6f;
    [SerializeField] float _webWidth = 0.22f;
    [SerializeField] int _webVolleys = 3;
    [SerializeField] int _webFanCount = 5;
    [SerializeField] float _webFanSpread = 40f;
    [SerializeField] float _webFanSpeed = 5f;

    [Header("자수정 비")]
    [SerializeField] int _rainCount = 7;
    [SerializeField] int _rainCountEnraged = 11;
    [SerializeField] float _rainRadius = 0.85f;
    [SerializeField] float _rainWarnTime = 0.9f;
    [SerializeField] float _rainInterval = 0.16f;

    [Header("공명 파동")]
    [SerializeField] int _pulseWaves = 2;
    [SerializeField] int _pulseBullets = 10;
    [SerializeField] float _pulseBulletSpeed = 3.8f;
    [SerializeField] int _pulseFanCount = 7;
    [SerializeField] float _pulseFanSpread = 60f;
    [SerializeField] float _pulseFanSpeed = 5.5f;

    [Header("체력 절반 아래")]
    [Tooltip("패턴 사이 쉬는 시간 배율")]
    [SerializeField] float _enragedRestScale = 0.6f;

    static readonly Color Amethyst = new Color(0.82f, 0.5f, 1f);

    readonly List<ResonanceCrystal> _crystals = new();
    readonly List<GameObject> _spawned = new();   // 수정·경고·레이저 (죽거나 딜 타임에 정리)
    SpriteRenderer _shield;
    Tween _shieldBreath;
    Tween _punch;
    bool _shielded;
    bool _staggered;
    int _patternIndex;
    float _nextBlockFx;
    Vector3 _spriteBaseScale;

    int Layer => CharSprite != null ? CharSprite.sortingLayerID : 0;
    Material Mat => CharSprite != null ? CharSprite.sharedMaterial : null;
    bool Enraged => hpRate < 0.5f;
    float Rest(float time) => Enraged ? time * _enragedRestScale : time;

    /// <summary>보호막이 있는 동안은 분신처럼 취급 (맞아도 피해 숫자·적중 알림 없음)</summary>
    public override bool IsDecoy => _shielded;

    protected override void Awake()
    {
        base.Awake();
        InitEnemy(_totalHp);
        if (CharSprite != null) _spriteBaseScale = CharSprite.transform.localScale;
    }

    void Start() => StartCoroutine(Intro());

    IEnumerator Intro()
    {
        SetShield(true);
        yield return StartCoroutine(EntranceFromRight(_homePosition));
        if (CharSprite != null) // 날갯짓하듯 둥실둥실
            CharSprite.transform.DOLocalMoveY(CharSprite.transform.localPosition.y + 0.15f, 1.1f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        yield return GrowCrystals();
        yield return new WaitForSeconds(0.4f);
        yield return Loop();
    }

    IEnumerator Loop()
    {
        while (true)
        {
            ChooseTarget();
            switch (_patternIndex % 3)
            {
                case 0: yield return PatternWeb(); break;
                case 1: yield return PatternRain(); break;
                default: yield return PatternPulse(); break;
            }
            _patternIndex++;
            yield return new WaitForSeconds(Rest(0.9f));
            if (_patternIndex % 3 == 0)
                yield return MoveToPosition(new Vector2(Random.Range(3.5f, 6.5f), Random.Range(-2.5f, 2.5f)));
        }
    }

    void Update()
    {
        // 수정과 여왕을 잇는 공명 줄 (보호막이 수정에서 온다는 표시)
        float pulse = 0.25f + 0.2f * Mathf.PingPong(Time.time * 1.5f, 1f);
        foreach (var c in _crystals)
        {
            if (c == null || c.Tether == null) continue;
            c.Tether.SetPosition(0, c.transform.position);
            c.Tether.SetPosition(1, transform.position);
            c.Tether.startColor = new Color(Amethyst.r, Amethyst.g, Amethyst.b, pulse);
            c.Tether.endColor = new Color(Amethyst.r, Amethyst.g, Amethyst.b, pulse * 0.4f);
        }
    }

    void Punch(float amount, float time)
    {
        if (CharSprite == null) return;
        _punch?.Kill(true);
        CharSprite.transform.localScale = _spriteBaseScale;
        _punch = CharSprite.transform.DOPunchScale(new Vector3(-_spriteBaseScale.x * amount, _spriteBaseScale.y * amount, 0f), time, 2, 0.5f);
        IngameManager.Instance.Flash(CharSprite, 0.06f);
    }

    // ── 보호막 ─────────────────────────────────────────────────
    void SetShield(bool on)
    {
        _shielded = on;
        RegisterDecoy(on);

        if (_shield == null && _shieldSprite != null)
        {
            var go = new GameObject("QueenShield");
            go.transform.SetParent(transform, false);
            _shield = go.AddComponent<SpriteRenderer>();
            _shield.sprite = _shieldSprite;
            _shield.sortingLayerID = Layer;
            _shield.sortingOrder = (CharSprite != null ? CharSprite.sortingOrder : 0) + 2;
        }
        if (_shield == null) return;

        float full = _shieldRadius * 2f / _shieldSprite.bounds.size.x;
        _shieldBreath?.Kill();
        _shield.transform.DOKill();
        _shield.DOKill();
        if (on)
        {
            _shield.gameObject.SetActive(true);
            _shield.color = new Color(Amethyst.r, Amethyst.g, Amethyst.b, 0.6f);
            _shield.transform.localScale = Vector3.zero;
            _shield.transform.DOScale(full, 0.4f).SetEase(Ease.OutBack)
                .OnComplete(() => _shieldBreath = _shield.transform.DOScale(full * 1.06f, 0.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo));
        }
        else
        {
            // 깨지며 커지고 사라진다
            _shield.transform.DOScale(full * 1.5f, 0.35f).SetEase(Ease.OutCubic);
            _shield.DOFade(0f, 0.35f).OnComplete(() => { if (_shield != null) _shield.gameObject.SetActive(false); });
        }
    }

    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead) return;
        if (_shielded)
        {
            // 막힘: 보호막이 번쩍이고 튕겨내는 소리 (너무 자주 나지 않게)
            if (Time.time >= _nextBlockFx)
            {
                _nextBlockFx = Time.time + 0.12f;
                if (_shield != null && _shield.gameObject.activeSelf)
                {
                    _shield.DOKill();
                    _shield.color = new Color(1f, 0.9f, 1f, 1f);
                    _shield.DOColor(new Color(Amethyst.r, Amethyst.g, Amethyst.b, 0.6f), 0.2f);
                }
                VFXManager.Instance.Play("ShieldBlockVFX", (Vector2)transform.position + Random.insideUnitCircle * _shieldRadius * 0.6f);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_Parry", Random.Range(1.4f, 1.6f), 0.25f);
            }
            return;
        }
        base.DamageTaken(damage, source);
    }

    // ── 공명 수정 ───────────────────────────────────────────────
    IEnumerator GrowCrystals()
    {
        var spots = new List<Vector2>(_crystalSpots);
        for (int i = spots.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (spots[i], spots[j]) = (spots[j], spots[i]); }
        var chosen = new List<Vector2>();
        foreach (var s in spots)
        {
            if (chosen.Count >= _crystalCount) break;
            bool ok = true;
            foreach (var c in chosen) if ((c - s).sqrMagnitude < _crystalMinGap * _crystalMinGap) { ok = false; break; }
            if (ok) chosen.Add(s);
        }

        foreach (var pos in chosen)
        {
            var crystal = EnemyFx.SpawnHittable<ResonanceCrystal>("ResonanceCrystal", _crystalSprite, Mat, Layer,
                                                                  (CharSprite != null ? CharSprite.sortingOrder : 0) - 1, pos, _crystalHitRadius, _crystalScale);
            var tether = EnemyFx.Beam("ResonanceTether", 0.07f, Amethyst, Layer, -1);
            tether.transform.SetParent(crystal.transform, true);
            crystal.Init(this, _crystalHp, _crystalGrowTime, tether);
            _crystals.Add(crystal);
            _spawned.Add(crystal.gameObject);
            EnemyFx.Shatter(pos, _shardSprite, Mat, Layer, Color.white, 5, 0.7f);
        }
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 0.8f, 0.7f);
        yield return new WaitForSeconds(_crystalGrowTime);
        if (!_shielded) SetShield(true);
    }

    /// <summary>공명 수정이 부서졌을 때 (ResonanceCrystal이 부른다)</summary>
    public void OnCrystalBroken(ResonanceCrystal crystal)
    {
        _crystals.Remove(crystal);
        EnemyFx.Shatter(crystal.transform.position, _shardSprite, Mat, Layer, Color.white, 9, 1.1f);
        SoundManager.Instance.PlaySFXPitch("SFX/Player_SwordHit", 1.3f, 0.9f);
        IngameManager.Instance.ShakeCamera(0.1f, 0.1f);
        if (IsDead || _staggered) return;

        _crystals.RemoveAll(c => c == null || c.IsDead);
        if (_crystals.Count > 0) return;

        // 마지막 수정 → 지금 하던 패턴을 모두 멈추고 딜 타임
        StopAllCoroutines();
        if (_attack != null) _attack.ClearAll();
        ClearPatternObjects();
        StartCoroutine(StaggerRoutine());
    }

    // ── 딜 타임 ─────────────────────────────────────────────────
    IEnumerator StaggerRoutine()
    {
        _staggered = true;
        SetShield(false);
        EnemyFx.Shatter(transform.position, _shardSprite, Mat, Layer, Color.white, 14, 1.2f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicBurst", 0.7f, 1f);
        IngameManager.Instance.ShakeCamera(0.25f, 0.2f);

        // 비틀거림: 아래로 주저앉고 좌우로 흔들린다
        Vector3 home = transform.position;
        transform.DOKill();
        transform.DOMoveY(home.y - 0.6f, 0.45f).SetEase(Ease.OutBounce);
        Tween wobble = null;
        if (CharSprite != null)
        {
            CharSprite.DOColor(new Color(0.8f, 0.75f, 0.9f), 0.3f);
            wobble = CharSprite.transform.DOLocalRotate(new Vector3(0f, 0f, 7f), 0.35f).From(new Vector3(0f, 0f, -7f))
                                         .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, _staggerTime - _quakeWarnTime));

        // 일어나며 충격파
        wobble?.Kill();
        if (CharSprite != null)
        {
            CharSprite.transform.localRotation = Quaternion.identity;
            CharSprite.DOColor(Color.white, 0.2f);
        }
        transform.DOMove(home, 0.3f).SetEase(Ease.OutQuad);
        _spawned.Add(EnemyFx.WarnCircle(home, _quakeRadius, Amethyst, Layer, _quakeWarnTime));
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _quakeWarnTime);
        Punch(0.15f, _quakeWarnTime);
        yield return new WaitForSeconds(_quakeWarnTime);

        EnemyFx.HurtPlayers(home, _quakeRadius);
        QuakeBurst(home);
        RingBullets(home, _quakeBullets, _quakeBulletSpeed, Random.Range(0f, 360f));
        SoundManager.Instance.PlaySFX("SFX/AreaDamage");
        IngameManager.Instance.ShakeCamera(0.25f, 0.2f);
        yield return new WaitForSeconds(0.5f);

        _staggered = false;
        yield return GrowCrystals();
        yield return new WaitForSeconds(0.6f);
        yield return Loop();
    }

    // 충격파: 고리가 퍼지고 둘레에 수정이 솟았다 깨진다
    void QuakeBurst(Vector2 center)
    {
        if (_shieldSprite != null)
        {
            var go = new GameObject("QuakeRing");
            go.transform.position = center;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _shieldSprite;
            sr.sortingLayerID = Layer;
            sr.sortingOrder = 5;
            sr.color = new Color(1f, 0.85f, 1f, 0.9f);
            float full = _quakeRadius * 2f / _shieldSprite.bounds.size.x;
            go.transform.localScale = Vector3.one * full * 0.2f;
            go.transform.DOScale(full, 0.3f).SetEase(Ease.OutCubic);
            sr.DOFade(0f, 0.35f).SetDelay(0.1f).OnComplete(() => Destroy(go));
        }
        const int n = 12;
        for (int i = 0; i < n; i++)
        {
            float a = (i / (float)n) * Mathf.PI * 2f;
            Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * _quakeRadius * 0.85f;
            var spike = MakeSprite("QuakeSpike", _spikeSprite, p, 3);
            spike.transform.localScale = new Vector3(1.8f, 0f, 1f);
            spike.transform.DOScaleY(1.8f, 0.12f).SetEase(Ease.OutBack);
            Destroy(spike.gameObject, 0.45f);
            DOVirtual.DelayedCall(0.4f, () => EnemyFx.Shatter(p, _shardSprite, Mat, Layer, Color.white, 3, 0.6f), false).SetLink(gameObject);
        }
    }

    // ── 공명 그물 ───────────────────────────────────────────────
    // 살아 있는 수정끼리 (하나뿐이면 수정과 여왕을) 레이저로 잇는다. 쏘는 동안 여왕은 부채꼴 탄을 쏜다
    IEnumerator PatternWeb()
    {
        FacePlayer();
        Punch(0.12f, 0.4f);
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _webWarnTime);

        var warns = new List<LineRenderer>();
        float t = 0f;
        while (t < _webWarnTime)
        {
            float w = _webWidth * (0.2f + 0.25f * Mathf.PingPong(t * 6f, 1f));
            SyncBeams(warns, WebPairs(), w, new Color(Amethyst.r, Amethyst.g, Amethyst.b, 0.5f));
            t += Time.deltaTime;
            yield return null;
        }
        DestroyBeams(warns);

        var core = new List<LineRenderer>();
        var glow = new List<LineRenderer>();
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserFire", 0.8f, 0.8f);
        IngameManager.Instance.ShakeCamera(0.12f, 0.08f);
        t = 0f;
        float volleyTimer = 0.3f;
        while (t < _webDuration)
        {
            var pairs = WebPairs();
            float flicker = 0.85f + 0.3f * Mathf.PingPong(t * 20f, 1f);
            SyncBeams(core, pairs, _webWidth * flicker, Color.white);
            SyncBeams(glow, pairs, _webWidth * 3f * flicker, new Color(Amethyst.r, Amethyst.g, Amethyst.b, 0.45f));
            foreach (var (a, b) in pairs) EnemyFx.HurtAlongLine(a, b, _webWidth);

            volleyTimer -= Time.deltaTime;
            if (volleyTimer <= 0f && PlayerTF != null)
            {
                volleyTimer = _webDuration / _webVolleys;
                FacePlayer();
                FireFan(transform.position, PlayerTF.position, _webFanCount, _webFanSpread, _webFanSpeed);
                SoundManager.Instance.PlaySFXPitch("SFX/BulletFire", 1.2f, 0.5f);
            }
            t += Time.deltaTime;
            yield return null;
        }

        // 가늘어지며 사라진다
        t = 0f;
        while (t < 0.2f)
        {
            var pairs = WebPairs();
            float k = 1f - t / 0.2f;
            SyncBeams(core, pairs, _webWidth * k, Color.white);
            SyncBeams(glow, pairs, _webWidth * 3f * k, new Color(Amethyst.r, Amethyst.g, Amethyst.b, 0.45f));
            t += Time.deltaTime;
            yield return null;
        }
        DestroyBeams(core);
        DestroyBeams(glow);
    }

    List<(Vector2 a, Vector2 b)> WebPairs()
    {
        var points = new List<Vector2>();
        foreach (var c in _crystals) if (c != null && !c.IsDead) points.Add(c.transform.position);
        var pairs = new List<(Vector2, Vector2)>();
        if (points.Count == 1) pairs.Add((points[0], transform.position));
        else if (points.Count == 2) pairs.Add((points[0], points[1]));
        else
            for (int i = 0; i < points.Count; i++)
                pairs.Add((points[i], points[(i + 1) % points.Count]));
        return pairs;
    }

    // 선 개수를 쌍 개수에 맞추고 위치·두께·색을 정한다
    void SyncBeams(List<LineRenderer> beams, List<(Vector2 a, Vector2 b)> pairs, float width, Color color)
    {
        while (beams.Count < pairs.Count)
        {
            var line = EnemyFx.Beam("WebBeam", width, color, Layer);
            _spawned.Add(line.gameObject);
            beams.Add(line);
        }
        while (beams.Count > pairs.Count)
        {
            var last = beams[beams.Count - 1];
            beams.RemoveAt(beams.Count - 1);
            if (last != null) Destroy(last.gameObject);
        }
        for (int i = 0; i < pairs.Count; i++)
        {
            if (beams[i] == null) continue;
            beams[i].widthMultiplier = width;
            beams[i].startColor = beams[i].endColor = color;
            beams[i].SetPosition(0, pairs[i].a);
            beams[i].SetPosition(1, pairs[i].b);
        }
    }

    static void DestroyBeams(List<LineRenderer> beams)
    {
        foreach (var b in beams) if (b != null) Destroy(b.gameObject);
        beams.Clear();
    }

    // ── 자수정 비 ───────────────────────────────────────────────
    IEnumerator PatternRain()
    {
        FacePlayer();
        Punch(0.15f, 0.5f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 1.2f, 0.7f);
        yield return new WaitForSeconds(0.35f);

        int count = Enraged ? _rainCountEnraged : _rainCount;
        for (int i = 0; i < count; i++)
        {
            // 세 번에 한 번은 플레이어 자리 (멀티면 그때마다 다른 플레이어일 수 있다), 나머지는 그 주변
            if (i % 3 == 0) ChooseTarget();
            Vector2 center = PlayerTF != null ? (Vector2)PlayerTF.position : Vector2.zero;
            Vector2 p = i % 3 == 0 ? center : center + Random.insideUnitCircle * 3.5f;
            p.x = Mathf.Clamp(p.x, _arenaMin.x, _arenaMax.x);
            p.y = Mathf.Clamp(p.y, _arenaMin.y, _arenaMax.y);
            StartCoroutine(RainOne(p));
            yield return new WaitForSeconds(_rainInterval);
        }
        yield return new WaitForSeconds(_rainWarnTime + 0.3f);
    }

    IEnumerator RainOne(Vector2 p)
    {
        var warn = EnemyFx.WarnCircle(p, _rainRadius, Amethyst, Layer, _rainWarnTime);
        _spawned.Add(warn);

        // 위에서 거꾸로 떨어지는 수정 (끝이 아래)
        var sr = MakeSprite("FallingCrystal", _spikeSprite, p + Vector2.up * 8f, 6);
        sr.flipY = true;
        sr.transform.localScale = Vector3.one * 2f;
        _spawned.Add(sr.gameObject);
        sr.transform.DOMove(p + Vector2.up * 0.4f, 0.2f).SetDelay(Mathf.Max(0f, _rainWarnTime - 0.2f)).SetEase(Ease.InQuad);
        yield return new WaitForSeconds(_rainWarnTime);

        if (sr != null) Destroy(sr.gameObject);
        if (IsDead) yield break;
        EnemyFx.HurtPlayers(p, _rainRadius);
        EnemyFx.Shatter(p, _shardSprite, Mat, Layer, Color.white, 6, 0.8f);
        SoundManager.Instance.PlaySFXPitch("SFX/AreaDamage", Random.Range(1.4f, 1.6f), 0.4f);
    }

    // ── 공명 파동 ───────────────────────────────────────────────
    IEnumerator PatternPulse()
    {
        for (int w = 0; w < _pulseWaves; w++)
        {
            // 수정마다 빛이 모였다가 둥글게 터진다
            foreach (var c in _crystals)
                if (c != null && !c.IsDead)
                {
                    c.Charge(0.55f);
                    _spawned.Add(EnemyFx.WarnCircle(c.transform.position, 0.9f, Amethyst, Layer, 0.55f));
                }
            FacePlayer();
            Punch(0.1f, 0.4f);
            SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, 0.55f);
            yield return new WaitForSeconds(0.55f);

            foreach (var c in _crystals)
                if (c != null && !c.IsDead)
                    RingBullets(c.transform.position, _pulseBullets, _pulseBulletSpeed, w * (180f / _pulseBullets));
            if (PlayerTF != null)
                FireFan(transform.position, PlayerTF.position, _pulseFanCount, _pulseFanSpread, _pulseFanSpeed);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicBurst", 1.3f, 0.6f);
            yield return new WaitForSeconds(Rest(1f));
        }
    }

    // ── 탄 ─────────────────────────────────────────────────────
    string BulletId => _attack != null ? _attack.BulletId : "VFX/TestBullet";

    void RingBullets(Vector2 center, int count, float speed, float startAngle)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (startAngle + 360f / count * i) * Mathf.Deg2Rad;
            VFXManager.Instance.FireBullet(BulletId, center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed);
        }
    }

    void FireFan(Vector2 from, Vector2 target, int count, float spread, float speed)
    {
        Vector2 aim = (target - from).normalized;
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float a = (baseAngle + (count > 1 ? -spread * 0.5f + spread / (count - 1) * i : 0f)) * Mathf.Deg2Rad;
            VFXManager.Instance.FireBullet(BulletId, from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed);
        }
    }

    SpriteRenderer MakeSprite(string name, Sprite sprite, Vector2 pos, int order)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (Mat != null) sr.sharedMaterial = Mat;
        sr.sortingLayerID = Layer;
        sr.sortingOrder = order;
        return sr;
    }

    // ── 정리 ───────────────────────────────────────────────────
    // 패턴에서 만든 경고·레이저·떨어지는 수정만 지운다 (수정은 남긴다)
    void ClearPatternObjects()
    {
        for (int i = _spawned.Count - 1; i >= 0; i--)
        {
            var go = _spawned[i];
            if (go == null) { _spawned.RemoveAt(i); continue; }
            if (go.TryGetComponent(out ResonanceCrystal _)) continue;
            DOTween.Kill(go); DOTween.Kill(go.transform);
            Destroy(go);
            _spawned.RemoveAt(i);
        }
    }

    void Cleanup()
    {
        _crystals.Clear();
        EnemyFx.DestroyAll(_spawned);
    }

    protected override void Die()
    {
        if (IsDead) return;
        Cleanup(); // 수정이 남아 있으면 "다른 적이 남았다"로 보이므로 먼저 지운다
        SetShield(false);
        transform.DOKill();
        if (CharSprite != null)
        {
            CharSprite.transform.DOKill();
            CharSprite.DOKill();
            CharSprite.color = Color.white;
            CharSprite.transform.localScale = _spriteBaseScale;
            CharSprite.transform.localRotation = Quaternion.identity;
        }
        base.Die();
    }

    void OnDestroy()
    {
        RegisterDecoy(false);
        Cleanup();
    }
}

/// <summary>수정 여왕의 공명 수정: 하나라도 서 있으면 여왕에게 보호막이 생긴다. 자기 체력만 있고 HP바·골드와는 상관없다</summary>
public class ResonanceCrystal : EnemyController
{
    EnemyCrystalQueen _owner;
    int _hp;
    bool _ready; // 다 자라기 전에는 맞지 않는다
    Vector3 _baseScale;
    Tween _punch;

    /// <summary>여왕과 잇는 공명 줄 (여왕이 매 프레임 위치를 맞춘다)</summary>
    public LineRenderer Tether { get; private set; }

    public void Init(EnemyCrystalQueen owner, int hp, float growTime, LineRenderer tether)
    {
        _owner = owner;
        _hp = hp;
        _totalHp = _nowHp = hp;
        Tether = tether;
        SetCharSprite(GetComponentInChildren<SpriteRenderer>());
        var tf = CharSprite.transform;
        _baseScale = tf.localScale;
        tf.localScale = new Vector3(_baseScale.x * 0.5f, 0f, 1f);
        tf.DOScale(_baseScale, growTime).SetEase(Ease.OutBack).OnComplete(() => _ready = true);
    }

    /// <summary>공명 파동 전에 빛이 모이는 연출</summary>
    public void Charge(float time)
    {
        if (CharSprite == null || !_ready) return;
        _punch?.Kill(true);
        CharSprite.transform.localScale = _baseScale;
        _punch = CharSprite.transform.DOPunchScale(new Vector3(_baseScale.x * 0.15f, _baseScale.y * 0.1f, 0f), time, 3, 0.5f);
        IngameManager.Instance.Flash(CharSprite, time * 0.5f);
    }

    // 피해: 여왕 HP바·전투 기록과 상관없이 자기 체력만 깎는다
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || !_ready || damage <= 0) return;
        _hp -= damage;
        if (CharSprite != null)
        {
            IngameManager.Instance.Flash(CharSprite, 0.05f);
            _punch?.Kill(true);
            CharSprite.transform.localScale = _baseScale;
            _punch = CharSprite.transform.DOPunchScale(new Vector3(_baseScale.x * 0.1f, -_baseScale.y * 0.06f, 0f), 0.15f, 2, 0.5f);
        }
        if (_hp <= 0) Die();
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (_owner != null) _owner.OnCrystalBroken(this);
        if (TryGetComponent(out EnemyDebuffs debuffs)) debuffs.ClearAll();
        gameObject.SetActive(false); // 같은 프레임에 "남은 적"으로 세지 않게
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        _punch?.Kill();
        transform.DOKill();
        if (CharSprite != null) CharSprite.transform.DOKill();
        if (Tether != null) Destroy(Tether.gameObject);
    }
}
