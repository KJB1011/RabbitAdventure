using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 3스테이지 중간보스: 천산갑 굴착꾼.
/// 몸을 말고 있는 동안은 비늘에 막혀 피해를 받지 않는다 (맞아도 숫자·아티팩트 발동 없음). 땅속에 있을 때는 아예 맞지 않는다.
/// 굴러 돌진: 벽에 튕길 때마다 천장에서 돌이 떨어지고, 표적을 다시 노려 굴러간다. 다 구르면 잠깐 어지러워한다 (작은 딜 타임).
/// 맵의 금 간 기둥에 부딪히면 기둥이 무너지며 돌이 쏟아지고 오래 기절한다 (큰 딜 타임) → 기둥을 사이에 두고 유도하는 것이 공략.
/// 무너진 기둥은 시간이 지나면 다른 자리에 다시 솟는다.
/// 패턴: 굴러 돌진 → 비늘 부채 → 땅굴 습격 → 천장 붕괴
/// 체력이 절반 아래로 내려가면 쉬는 시간이 줄고, 튕기는 횟수·떨어지는 돌·땅굴 횟수가 늘어난다.
/// </summary>
public class EnemyPangolin : EnemyController
{
    [Header("이동 범위")]
    [SerializeField] Vector2 _arenaMin = new Vector2(-8f, -4.3f);
    [SerializeField] Vector2 _arenaMax = new Vector2(8f, 4.3f);
    [SerializeField] Vector2 _homePosition = new Vector2(5f, 0f);

    [Header("그림")]
    [SerializeField] Sprite _ballSprite;      // 몸을 만 모습
    [SerializeField] Sprite _pillarSprite;    // 금 간 기둥
    [SerializeField] Sprite _rockSprite;      // 떨어지는 돌
    [SerializeField] Sprite _pebbleSprite;    // 돌 파편
    [SerializeField] Sprite _moundSprite;     // 땅굴 흙더미
    [SerializeField] Sprite _starSprite;      // 어지러움 별

    [Header("금 간 기둥")]
    [SerializeField] int _pillarCount = 2;
    [Tooltip("기둥이 솟을 수 있는 자리 (이 중에서 서로 떨어진 곳을 고른다)")]
    [SerializeField] Vector2[] _pillarSpots =
    {
        new Vector2(-5f, 2.2f), new Vector2(-5f, -2.2f), new Vector2(-1.5f, 0f), new Vector2(1.5f, 2.6f),
        new Vector2(1.5f, -2.6f), new Vector2(-2.5f, 3f), new Vector2(-2.5f, -3f),
    };
    [SerializeField] float _pillarMinGap = 3.5f;
    [Tooltip("기둥 판정 반지름 (구르는 몸의 반지름과 더해서 부딪힘을 잰다)")]
    [SerializeField] float _pillarHitRadius = 0.6f;
    [SerializeField] float _pillarScale = 1.6f;
    [SerializeField] float _pillarRiseTime = 0.6f;
    [Tooltip("기둥이 무너진 뒤 다시 솟기까지")]
    [SerializeField] float _pillarRegrowDelay = 10f;
    [SerializeField] int _pillarRocks = 7;
    [SerializeField] float _pillarRockSpread = 2.8f;

    [Header("굴러 돌진")]
    [SerializeField] float _curlTime = 0.45f;
    [Tooltip("처음 굴러가기 전 경고 시간")]
    [SerializeField] float _aimTime = 0.75f;
    [Tooltip("벽에 튕긴 뒤 다시 노리는 시간")]
    [SerializeField] float _reaimTime = 0.4f;
    [SerializeField] float _rollSpeed = 13f;
    [SerializeField] float _rollRadius = 0.8f;
    [SerializeField] int _rollBounces = 3;
    [SerializeField] int _rollBouncesEnraged = 4;
    [Tooltip("벽에 부딪힐 때마다 떨어지는 돌")]
    [SerializeField] int _wallRocks = 2;
    [Tooltip("다 구른 뒤 어지러워하는 시간 (작은 딜 타임)")]
    [SerializeField] float _dizzyTime = 1.8f;

    [Header("기둥에 부딪힘 (큰 딜 타임)")]
    [SerializeField] float _stunTime = 5.5f;
    [Tooltip("일어나기 전 경고 시간 (기절 시간에 포함)")]
    [SerializeField] float _wakeWarnTime = 1.1f;
    [SerializeField] float _wakeRadius = 2.4f;
    [SerializeField] int _wakeBullets = 16;
    [SerializeField] float _wakeBulletSpeed = 4.5f;

    [Header("떨어지는 돌")]
    [SerializeField] float _rockRadius = 0.8f;
    [SerializeField] float _rockWarnTime = 0.95f;

    [Header("비늘 부채")]
    [SerializeField] int _fanVolleys = 3;
    [SerializeField] int _fanCount = 7;
    [SerializeField] float _fanSpread = 70f;
    [SerializeField] float _fanSpeed = 6f;
    [SerializeField] float _fanInterval = 0.45f;
    [SerializeField] int _fanRingCount = 14;
    [SerializeField] float _fanRingSpeed = 3.5f;

    [Header("땅굴 습격")]
    [SerializeField] int _burrowTimes = 2;
    [SerializeField] int _burrowTimesEnraged = 3;
    [Tooltip("땅속에서 표적을 쫓아가는 시간")]
    [SerializeField] float _burrowChaseTime = 1.2f;
    [SerializeField] float _burrowChaseSpeed = 7f;
    [SerializeField] float _emergeWarnTime = 0.7f;
    [SerializeField] float _emergeRadius = 1.6f;
    [SerializeField] int _emergeBullets = 12;
    [SerializeField] float _emergeBulletSpeed = 5f;

    [Header("천장 붕괴")]
    [SerializeField] int _caveInWaves = 3;
    [SerializeField] int _caveInRocks = 5;
    [SerializeField] int _caveInRocksEnraged = 7;
    [SerializeField] float _caveInInterval = 0.55f;

    [Header("체력 절반 아래")]
    [Tooltip("패턴 사이 쉬는 시간 배율")]
    [SerializeField] float _enragedRestScale = 0.6f;

    const string RockCrashSfx = "SFX/Gen_RockCrash";
    const string RollSfx = "SFX/Gen_RollRumble";
    const string WallSfx = "SFX/Gen_WallBonk";
    const string DigSfx = "SFX/Gen_Dig";
    const string DizzySfx = "SFX/Gen_Dizzy";

    static readonly Color Dirt = new Color(1f, 0.62f, 0.3f);

    readonly List<SpriteRenderer> _pillars = new();
    readonly List<GameObject> _spawned = new();   // 기둥·경고·돌 (죽으면 정리)
    protected override List<GameObject> SpawnedObjects => _spawned;
    readonly List<Transform> _stars = new();
    Collider2D[] _hitColliders;
    Sprite _standSprite;
    Vector3 _spriteBaseScale;
    Vector3 _spriteBasePos;
    Tween _punch;
    Tween _wobble;
    bool _curled;
    bool _burrowed;
    int _patternIndex;
    float _nextBlockFx;
    float _starAngle;

    int Layer => CharSprite != null ? CharSprite.sortingLayerID : 0;
    int Order => CharSprite != null ? CharSprite.sortingOrder : 0;
    Material Mat => CharSprite != null ? CharSprite.sharedMaterial : null;
    bool Enraged => hpRate < 0.5f;
    float Rest(float time) => Enraged ? time * _enragedRestScale : time;

    /// <summary>몸을 말았거나 땅속에 있으면 분신처럼 취급 (맞아도 피해 숫자·적중 알림 없음)</summary>
    public override bool IsDecoy => _curled || _burrowed;

    protected override void Awake()
    {
        base.Awake();
        InitEnemy(_totalHp);
        if (CharSprite != null)
        {
            _standSprite = CharSprite.sprite;
            _spriteBaseScale = CharSprite.transform.localScale;
            _spriteBasePos = CharSprite.transform.localPosition;
        }
        _hitColliders = GetComponentsInChildren<Collider2D>(true);
    }

    void Start() => StartCoroutine(Intro());

    IEnumerator Intro()
    {
        yield return StartCoroutine(EntranceFromRight(_homePosition));
        // 땅을 내려찍으면 금 간 기둥이 솟는다
        Punch(0.15f, 0.4f);
        SoundManager.Instance.PlaySFX("SFX/Gen_Quake");
        IngameManager.Instance.ShakeCamera(0.2f, 0.15f);
        yield return RaisePillars(_pillarCount);
        yield return new WaitForSeconds(0.4f);
        yield return Loop();
    }

    IEnumerator Loop()
    {
        while (true)
        {
            _spawned.RemoveAll(g => g == null);
            ChooseTarget();
            switch (_patternIndex % 4)
            {
                case 0: yield return PatternRoll(); break;
                case 1: yield return PatternFan(); break;
                case 2: yield return PatternBurrow(); break;
                default: yield return PatternCaveIn(); break;
            }
            _patternIndex++;
            yield return new WaitForSeconds(Rest(0.9f));
        }
    }

    void Update()
    {
        // 어지러움 별: 머리 위를 빙글빙글
        if (_stars.Count == 0) return;
        _starAngle += Time.deltaTime * 260f;
        for (int i = 0; i < _stars.Count; i++)
        {
            if (_stars[i] == null) continue;
            float a = (_starAngle + 360f / _stars.Count * i) * Mathf.Deg2Rad;
            _stars[i].localPosition = new Vector3(Mathf.Cos(a) * 0.55f, 1.05f + Mathf.Sin(a) * 0.15f, 0f);
            _stars[i].localScale = Vector3.one * (1.2f + 0.3f * Mathf.Sin(a)); // 앞으로 올 때 크게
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

    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || _burrowed) return;
        if (_curled)
        {
            // 비늘에 막힘: 번쩍이고 튕겨내는 소리 (너무 자주 나지 않게)
            if (Time.time >= _nextBlockFx)
            {
                _nextBlockFx = Time.time + 0.12f;
                if (CharSprite != null) IngameManager.Instance.Flash(CharSprite, 0.04f);
                VFXManager.Instance.Play("ShieldBlockVFX", (Vector2)transform.position + Random.insideUnitCircle * _rollRadius * 0.7f);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_Parry", Random.Range(1.1f, 1.3f), 0.25f);
            }
            return;
        }
        base.DamageTaken(damage, source);
    }

    // ── 몸 말기 ─────────────────────────────────────────────────
    void SetCurled(bool on)
    {
        _curled = on;
        RegisterDecoy(on || _burrowed);
        if (CharSprite == null) return;
        CharSprite.sprite = on && _ballSprite != null ? _ballSprite : _standSprite;
        CharSprite.transform.localRotation = Quaternion.identity;
        Punch(on ? 0.2f : 0.12f, 0.3f);
        SoundManager.Instance.PlaySFXPitch("SFX/Player_Dash", on ? 0.7f : 0.9f, 0.6f);
    }

    // ── 굴러 돌진 ───────────────────────────────────────────────
    // 표적을 향해 굴러가다 벽에 부딪히면 돌이 떨어지고, 다시 표적을 노려 굴러간다.
    // 도중에 기둥에 부딪히면 기둥이 무너지고 오래 기절한다.
    IEnumerator PatternRoll()
    {
        FacePlayer();
        SetCurled(true);
        yield return new WaitForSeconds(_curlTime);

        int segments = Enraged ? _rollBouncesEnraged : _rollBounces;
        for (int s = 0; s < segments; s++)
        {
            if (s > 0) ChooseTarget(); // 멀티면 튕길 때마다 다른 플레이어를 노릴 수 있다
            Vector2 dir = AimDirection();

            // 굴러갈 길 경고 (몸 너비만큼의 띠)
            yield return AimWarn(dir, s == 0 ? _aimTime : _reaimTime);

            SoundManager.Instance.PlaySFXPitch(RollSfx, Random.Range(0.95f, 1.05f), 0.9f);
            SpriteRenderer hitPillar = null;
            bool hitWall = false;
            float dustTimer = 0f;
            while (!hitWall && hitPillar == null)
            {
                Vector2 pos = (Vector2)transform.position + dir * _rollSpeed * Time.deltaTime;
                Vector2 min = _arenaMin + Vector2.one * _rollRadius;
                Vector2 max = _arenaMax - Vector2.one * _rollRadius;
                if (pos.x < min.x || pos.x > max.x || pos.y < min.y || pos.y > max.y)
                {
                    pos = new Vector2(Mathf.Clamp(pos.x, min.x, max.x), Mathf.Clamp(pos.y, min.y, max.y));
                    hitWall = true;
                }
                transform.position = pos;

                // 굴러가는 방향으로 회전
                if (CharSprite != null)
                    CharSprite.transform.Rotate(0f, 0f, -Mathf.Sign(dir.x == 0f ? 1f : dir.x) * _rollSpeed / _rollRadius * Mathf.Rad2Deg * Time.deltaTime);
                EnemyFx.HurtPlayers(pos, _rollRadius * 0.9f);

                dustTimer -= Time.deltaTime;
                if (dustTimer <= 0f)
                {
                    dustTimer = 0.07f;
                    VFXManager.Instance.Play("DashDustVFX", pos - dir * _rollRadius * 0.8f + Vector2.down * _rollRadius * 0.5f);
                }

                hitPillar = PillarAt(pos);
                yield return null;
            }

            if (hitPillar != null)
            {
                yield return PillarCrash(hitPillar, dir);
                yield break;
            }

            WallBonk(dir);
            yield return null;
        }

        // 다 굴렀다 → 몸을 펴고 잠깐 어지러워한다
        SetCurled(false);
        yield return Dizzy(_dizzyTime, false);
        yield return StepAwayFromWall();
    }

    Vector2 AimDirection()
    {
        Vector2 from = transform.position;
        Vector2 to = PlayerTF != null ? (Vector2)PlayerTF.position : (_arenaMin + _arenaMax) * 0.5f;
        Vector2 dir = to - from;
        if (dir.sqrMagnitude < 0.25f) dir = (_arenaMin + _arenaMax) * 0.5f - from; // 바로 옆이면 가운데로
        if (dir.sqrMagnitude < 0.01f) dir = Random.insideUnitCircle;
        return dir.normalized;
    }

    // 구를 길을 띠로 보여 주며 몸을 떨다가 출발한다
    IEnumerator AimWarn(Vector2 dir, float time)
    {
        Vector2 from = transform.position;
        Vector2 to = from + dir * DistanceToWall(from, dir);
        var band = EnemyFx.Beam("RollWarn", _rollRadius * 2f, new Color(Dirt.r, Dirt.g, Dirt.b, 0.12f), Layer, -1);
        var center = EnemyFx.Beam("RollWarnLine", 0.06f, new Color(Dirt.r, Dirt.g, Dirt.b, 0.5f), Layer, -1);
        _spawned.Add(band.gameObject);
        _spawned.Add(center.gameObject);
        band.SetPosition(0, from); band.SetPosition(1, to);
        center.SetPosition(0, from); center.SetPosition(1, to);
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, time);

        float t = 0f;
        while (t < time)
        {
            float k = t / time;
            float a = 0.1f + 0.2f * k + 0.08f * Mathf.PingPong(t * 10f, 1f);
            band.startColor = band.endColor = new Color(Dirt.r, Dirt.g, Dirt.b, a);
            if (CharSprite != null) // 제자리에서 헛돌며 힘을 모은다
            {
                CharSprite.transform.Rotate(0f, 0f, -Mathf.Sign(dir.x == 0f ? 1f : dir.x) * (200f + 900f * k) * Time.deltaTime);
                CharSprite.transform.localPosition = _spriteBasePos + (Vector3)(Random.insideUnitCircle * 0.04f);
            }
            t += Time.deltaTime;
            yield return null;
        }
        if (CharSprite != null) CharSprite.transform.localPosition = _spriteBasePos;
        Destroy(band.gameObject);
        Destroy(center.gameObject);
    }

    float DistanceToWall(Vector2 from, Vector2 dir)
    {
        Vector2 min = _arenaMin + Vector2.one * _rollRadius;
        Vector2 max = _arenaMax - Vector2.one * _rollRadius;
        float tx = dir.x > 0.0001f ? (max.x - from.x) / dir.x : dir.x < -0.0001f ? (min.x - from.x) / dir.x : float.MaxValue;
        float ty = dir.y > 0.0001f ? (max.y - from.y) / dir.y : dir.y < -0.0001f ? (min.y - from.y) / dir.y : float.MaxValue;
        return Mathf.Max(0f, Mathf.Min(tx, ty));
    }

    // 벽에 쾅: 흙먼지, 화면 흔들림, 천장에서 돌이 떨어진다
    void WallBonk(Vector2 dir)
    {
        Vector2 pos = transform.position;
        Vector2 contact = pos + dir * _rollRadius;
        VFXManager.Instance.Play("GroundHitVFX", contact);
        EnemyFx.Shatter(contact, _pebbleSprite, Mat, Layer, Color.white, 5, 1.2f);
        SoundManager.Instance.PlaySFXPitch(WallSfx, Random.Range(0.9f, 1.05f), 1f);
        IngameManager.Instance.ShakeCamera(0.15f, 0.18f);
        Punch(0.25f, 0.25f);

        int rocks = _wallRocks + (Enraged ? 1 : 0);
        for (int i = 0; i < rocks; i++)
        {
            // 하나는 표적 근처, 나머지는 아무 데나
            Vector2 p = i == 0 && PlayerTF != null
                ? (Vector2)PlayerTF.position + Random.insideUnitCircle * 1.2f
                : new Vector2(Random.Range(_arenaMin.x, _arenaMax.x), Random.Range(_arenaMin.y, _arenaMax.y));
            StartCoroutine(RockFall(p, _rockWarnTime));
        }
    }

    // 다 구른 뒤 벽에 붙어 있으면 조금 안쪽으로 걸어 나온다
    IEnumerator StepAwayFromWall()
    {
        Vector2 pos = transform.position;
        Vector2 inner = new Vector2(Mathf.Clamp(pos.x, _arenaMin.x + 1.6f, _arenaMax.x - 1.6f),
                                    Mathf.Clamp(pos.y, _arenaMin.y + 1.2f, _arenaMax.y - 1.2f));
        if ((inner - pos).sqrMagnitude > 0.04f)
        {
            float keep = moveDuration;
            moveDuration = 0.5f;
            yield return MoveToPosition(inner);
            moveDuration = keep;
        }
    }

    // ── 기둥 ───────────────────────────────────────────────────
    SpriteRenderer PillarAt(Vector2 pos)
    {
        float r = _rollRadius + _pillarHitRadius;
        foreach (var p in _pillars)
            if (p != null && ((Vector2)p.transform.position - pos).sqrMagnitude < r * r) return p;
        return null;
    }

    IEnumerator RaisePillars(int count)
    {
        var spots = new List<Vector2>(_pillarSpots);
        for (int i = spots.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (spots[i], spots[j]) = (spots[j], spots[i]); }

        int made = 0;
        foreach (var s in spots)
        {
            if (made >= count) break;
            if (!PillarSpotFree(s)) continue;

            var sr = MakeSprite("CrackedPillar", _pillarSprite, s, Order - 1);
            sr.transform.localScale = new Vector3(_pillarScale, 0f, 1f);
            sr.transform.DOScaleY(_pillarScale, _pillarRiseTime).SetEase(Ease.OutBack);
            _pillars.Add(sr);
            _spawned.Add(sr.gameObject);
            VFXManager.Instance.Play("GroundHitVFX", s + Vector2.down * 0.6f);
            EnemyFx.Shatter(s + Vector2.down * 0.6f, _pebbleSprite, Mat, Layer, Color.white, 4, 1f);
            made++;
        }
        if (made > 0)
        {
            SoundManager.Instance.PlaySFXPitch(RockCrashSfx, 0.7f, 0.7f);
            IngameManager.Instance.ShakeCamera(0.2f, 0.1f);
            yield return new WaitForSeconds(_pillarRiseTime);
        }
    }

    bool PillarSpotFree(Vector2 s)
    {
        foreach (var p in _pillars)
            if (p != null && ((Vector2)p.transform.position - s).sqrMagnitude < _pillarMinGap * _pillarMinGap) return false;
        if (((Vector2)transform.position - s).sqrMagnitude < 2.5f * 2.5f) return false;
        foreach (var player in PlayerController.All)
            if (player != null && ((Vector2)player.transform.position - s).sqrMagnitude < 1.5f * 1.5f) return false;
        return true;
    }

    // 기둥에 부딪힘: 기둥이 무너지며 주변에 돌이 쏟아지고, 튕겨 나가 오래 기절한다
    IEnumerator PillarCrash(SpriteRenderer pillar, Vector2 dir)
    {
        Vector2 at = pillar.transform.position;
        _pillars.Remove(pillar);
        pillar.transform.DOKill();
        pillar.transform.DOScaleY(0f, 0.3f).SetEase(Ease.InBack).OnComplete(() => { if (pillar != null) Destroy(pillar.gameObject); });
        EnemyFx.Shatter(at, _pebbleSprite, Mat, Layer, Color.white, 14, 1.4f);
        VFXManager.Instance.Play("GroundHitVFX", at);
        SoundManager.Instance.PlaySFXPitch(RockCrashSfx, 0.75f, 1f);
        SoundManager.Instance.PlaySFXPitch(WallSfx, 0.8f, 1f);
        IngameManager.Instance.ShakeCamera(0.35f, 0.3f);

        for (int i = 0; i < _pillarRocks; i++)
        {
            float a = (i / (float)_pillarRocks + Random.Range(-0.05f, 0.05f)) * Mathf.PI * 2f;
            Vector2 p = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(1.3f, _pillarRockSpread);
            StartCoroutine(RockFall(p, _rockWarnTime + 0.1f * i));
        }
        StartCoroutine(RegrowPillarLater());

        // 튕겨 나가며 몸이 풀린다
        SetCurled(false);
        Vector2 back = (Vector2)transform.position - dir * 1.2f;
        back = new Vector2(Mathf.Clamp(back.x, _arenaMin.x + 1f, _arenaMax.x - 1f), Mathf.Clamp(back.y, _arenaMin.y + 1f, _arenaMax.y - 1f));
        transform.DOKill();
        transform.DOJump(back, 0.9f, 1, 0.45f).SetEase(Ease.OutQuad);
        yield return new WaitForSeconds(0.45f);
        yield return Dizzy(_stunTime, true);
    }

    IEnumerator RegrowPillarLater()
    {
        yield return new WaitForSeconds(_pillarRegrowDelay);
        while (_curled) yield return null; // 구르는 중에 바로 앞에 솟으면 피할 수 없으므로 멈출 때까지 기다린다
        if (IsDead) yield break;
        yield return RaisePillars(1);
    }

    // ── 어지러움 (딜 타임) ──────────────────────────────────────
    // big: 기둥에 부딪혔을 때. 끝날 무렵 몸을 털며 비늘을 둥글게 날린다
    IEnumerator Dizzy(float time, bool big)
    {
        ShowStars(big ? 3 : 2);
        SoundManager.Instance.PlaySFXPitch(DizzySfx, big ? 0.95f : 1.1f, 0.8f);
        if (CharSprite != null)
        {
            CharSprite.DOColor(new Color(0.85f, 0.8f, 0.75f), 0.3f);
            _wobble = CharSprite.transform.DOLocalRotate(new Vector3(0f, 0f, 8f), 0.35f).From(new Vector3(0f, 0f, -8f))
                                          .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }

        float warn = big ? _wakeWarnTime : 0f;
        yield return new WaitForSeconds(Mathf.Max(0f, time - warn));

        _wobble?.Kill();
        HideStars();
        if (CharSprite != null)
        {
            CharSprite.transform.localRotation = Quaternion.identity;
            CharSprite.DOColor(Color.white, 0.2f);
        }

        if (big)
        {
            // 정신을 차리며 몸을 턴다 → 비늘이 사방으로
            Vector2 at = transform.position;
            _spawned.Add(EnemyFx.WarnCircle(at, _wakeRadius, Dirt, Layer, warn));
            SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, warn);
            Punch(0.15f, warn);
            yield return new WaitForSeconds(warn);

            EnemyFx.HurtPlayers(at, _wakeRadius);
            RingBullets(at, _wakeBullets, _wakeBulletSpeed, Random.Range(0f, 360f));
            EnemyFx.Shatter(at, _pebbleSprite, Mat, Layer, Color.white, 10, 1.1f);
            VFXManager.Instance.Play("GroundHitVFX", at);
            SoundManager.Instance.PlaySFX("SFX/AreaDamage");
            IngameManager.Instance.ShakeCamera(0.2f, 0.18f);
            yield return new WaitForSeconds(0.4f);
        }
    }

    void ShowStars(int count)
    {
        HideStars();
        if (_starSprite == null) return;
        for (int i = 0; i < count; i++)
        {
            var sr = MakeSprite("DizzyStar", _starSprite, transform.position, Order + 3);
            sr.transform.SetParent(transform, true);
            _stars.Add(sr.transform);
        }
    }

    void HideStars()
    {
        foreach (var s in _stars) if (s != null) Destroy(s.gameObject);
        _stars.Clear();
    }

    // ── 떨어지는 돌 ─────────────────────────────────────────────
    IEnumerator RockFall(Vector2 p, float warnTime)
    {
        p.x = Mathf.Clamp(p.x, _arenaMin.x - 1f, _arenaMax.x + 1f); // 플레이어는 보스 이동 범위보다 바깥까지 갈 수 있다
        p.y = Mathf.Clamp(p.y, _arenaMin.y - 0.7f, _arenaMax.y + 0.7f);
        _spawned.Add(EnemyFx.WarnCircle(p, _rockRadius, Dirt, Layer, warnTime));

        var rock = MakeSprite("FallingRock", _rockSprite, p + Vector2.up * 9f, Order + 4);
        rock.transform.localScale = Vector3.one * Random.Range(1.8f, 2.3f);
        rock.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        _spawned.Add(rock.gameObject);
        float fall = Mathf.Min(0.3f, warnTime);
        rock.transform.DOMove(p + Vector2.up * 0.2f, fall).SetDelay(warnTime - fall).SetEase(Ease.InQuad);
        rock.transform.DORotate(new Vector3(0f, 0f, Random.Range(-200f, 200f)), fall, RotateMode.FastBeyond360).SetDelay(warnTime - fall);
        yield return new WaitForSeconds(warnTime);

        if (rock != null) Destroy(rock.gameObject);
        if (IsDead) yield break;
        EnemyFx.HurtPlayers(p, _rockRadius);
        EnemyFx.Shatter(p, _pebbleSprite, Mat, Layer, Color.white, 7, 1.1f);
        VFXManager.Instance.Play("DashDustVFX", p);
        SoundManager.Instance.PlaySFXPitch(RockCrashSfx, Random.Range(0.95f, 1.2f), 0.55f);
        IngameManager.Instance.ShakeCamera(0.06f, 0.06f);
    }

    // ── 비늘 부채 ───────────────────────────────────────────────
    IEnumerator PatternFan()
    {
        for (int v = 0; v < _fanVolleys; v++)
        {
            ChooseTarget();
            FacePlayer();
            Punch(0.12f, 0.3f);
            if (PlayerTF != null)
            {
                // 짝수 번째는 반 칸 엇갈리게 (같은 자리에 서 있으면 맞는다)
                float offset = v % 2 == 1 ? _fanSpread / (_fanCount - 1) * 0.5f : 0f;
                FireFan(transform.position, PlayerTF.position, _fanCount, _fanSpread, _fanSpeed, offset);
            }
            SoundManager.Instance.PlaySFXPitch("SFX/BulletFire", 0.85f, 0.7f);
            SoundManager.Instance.PlaySFXPitch("SFX/Scratch", 1.3f, 0.4f);
            yield return new WaitForSeconds(Rest(_fanInterval));
        }

        // 마지막으로 몸을 부르르 → 둥글게
        Punch(0.2f, 0.4f);
        RingBullets(transform.position, _fanRingCount, _fanRingSpeed, Random.Range(0f, 360f));
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicBurst", 0.8f, 0.5f);
        yield return new WaitForSeconds(0.5f);
    }

    // ── 땅굴 습격 ───────────────────────────────────────────────
    // 땅속으로 파고들어 흙더미로 표적을 쫓아가다가 멈춘 자리에서 솟구친다
    IEnumerator PatternBurrow()
    {
        int times = Enraged ? _burrowTimesEnraged : _burrowTimes;
        for (int i = 0; i < times; i++)
        {
            yield return Sink();
            ChooseTarget();

            var mound = MakeSprite("DirtMound", _moundSprite, transform.position, Order);
            mound.transform.localScale = Vector3.one * 1.6f;
            _spawned.Add(mound.gameObject);

            float t = 0f, dustTimer = 0f, digTimer = 0f;
            while (t < _burrowChaseTime)
            {
                Vector2 pos = transform.position;
                if (PlayerTF != null)
                    pos = Vector2.MoveTowards(pos, PlayerTF.position, _burrowChaseSpeed * Time.deltaTime);
                pos = new Vector2(Mathf.Clamp(pos.x, _arenaMin.x + 0.5f, _arenaMax.x - 0.5f), Mathf.Clamp(pos.y, _arenaMin.y + 0.5f, _arenaMax.y - 0.5f));
                transform.position = pos;
                mound.transform.position = pos;
                mound.transform.localScale = new Vector3(1.6f + 0.15f * Mathf.Sin(t * 30f), 1.6f, 1f);

                dustTimer -= Time.deltaTime;
                if (dustTimer <= 0f) { dustTimer = 0.1f; VFXManager.Instance.Play("DashDustVFX", pos); }
                digTimer -= Time.deltaTime;
                if (digTimer <= 0f) { digTimer = 0.3f; SoundManager.Instance.PlaySFXPitch(DigSfx, Random.Range(0.9f, 1.1f), 0.5f); }

                t += Time.deltaTime;
                yield return null;
            }

            // 멈추고 경고 → 솟구친다
            Vector2 at = transform.position;
            _spawned.Add(EnemyFx.WarnCircle(at, _emergeRadius, Dirt, Layer, _emergeWarnTime));
            SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _emergeWarnTime);
            mound.transform.DOShakePosition(_emergeWarnTime, 0.12f, 30);
            yield return new WaitForSeconds(_emergeWarnTime);

            if (mound != null) Destroy(mound.gameObject);
            EnemyFx.HurtPlayers(at, _emergeRadius);
            RingBullets(at, _emergeBullets, _emergeBulletSpeed, Random.Range(0f, 360f));
            EnemyFx.Shatter(at, _pebbleSprite, Mat, Layer, Color.white, 9, 1.2f);
            VFXManager.Instance.Play("GroundHitVFX", at);
            SoundManager.Instance.PlaySFXPitch(RockCrashSfx, 0.9f, 0.9f);
            SoundManager.Instance.PlaySFX("SFX/AreaDamage");
            IngameManager.Instance.ShakeCamera(0.2f, 0.2f);
            yield return Emerge();
            yield return new WaitForSeconds(Rest(0.6f)); // 솟은 뒤 잠깐은 때릴 수 있다
        }
    }

    // 땅속으로 파고든다 (끝나면 맞지 않는다)
    IEnumerator Sink()
    {
        FacePlayer();
        SoundManager.Instance.PlaySFXPitch(DigSfx, 0.8f, 0.8f);
        VFXManager.Instance.Play("GroundHitVFX", transform.position);
        EnemyFx.Shatter(transform.position, _pebbleSprite, Mat, Layer, Color.white, 6, 1f);
        if (CharSprite != null)
        {
            _punch?.Kill(true);
            CharSprite.transform.DOKill();
            CharSprite.transform.DOScale(new Vector3(_spriteBaseScale.x * 1.2f, 0f, 1f), 0.35f).SetEase(Ease.InBack);
        }
        yield return new WaitForSeconds(0.35f);
        SetBurrowed(true);
    }

    IEnumerator Emerge()
    {
        SetBurrowed(false);
        if (CharSprite != null)
        {
            CharSprite.transform.DOKill();
            CharSprite.transform.localScale = new Vector3(_spriteBaseScale.x, 0f, 1f);
            CharSprite.transform.DOScale(_spriteBaseScale, 0.3f).SetEase(Ease.OutBack);
        }
        transform.DOKill();
        transform.DOJump(transform.position, 0.8f, 1, 0.4f);
        yield return new WaitForSeconds(0.4f);
    }

    void SetBurrowed(bool on)
    {
        _burrowed = on;
        RegisterDecoy(on || _curled);
        if (CharSprite != null) CharSprite.enabled = !on;
        foreach (var col in _hitColliders) if (col != null) col.enabled = !on;
    }

    // ── 천장 붕괴 ───────────────────────────────────────────────
    IEnumerator PatternCaveIn()
    {
        // 땅을 쿵쿵 구른다
        FacePlayer();
        transform.DOKill();
        transform.DOJump(transform.position, 0.7f, 1, 0.4f);
        yield return new WaitForSeconds(0.4f);
        Punch(0.25f, 0.4f);
        VFXManager.Instance.Play("GroundHitVFX", transform.position);
        SoundManager.Instance.PlaySFX("SFX/Gen_Quake");
        IngameManager.Instance.ShakeCamera(0.4f, 0.22f);

        int count = Enraged ? _caveInRocksEnraged : _caveInRocks;
        for (int w = 0; w < _caveInWaves; w++)
        {
            ChooseTarget();
            for (int k = 0; k < count; k++)
            {
                // 한 개는 표적 자리, 나머지는 맵 전체에 흩어진다
                Vector2 p = k == 0 && PlayerTF != null
                    ? (Vector2)PlayerTF.position
                    : new Vector2(Random.Range(_arenaMin.x, _arenaMax.x), Random.Range(_arenaMin.y, _arenaMax.y));
                StartCoroutine(RockFall(p, _rockWarnTime));
            }
            yield return new WaitForSeconds(_caveInInterval);
        }
        yield return new WaitForSeconds(_rockWarnTime);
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

    void FireFan(Vector2 from, Vector2 target, int count, float spread, float speed, float offset = 0f)
    {
        Vector2 aim = (target - from).normalized;
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg + offset;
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
    void Cleanup()
    {
        HideStars();
        _pillars.Clear();
        EnemyFx.DestroyAll(_spawned);
    }

    protected override void Die()
    {
        if (IsDead) return;
        Cleanup();
        _wobble?.Kill();
        _curled = false;
        _burrowed = false;
        RegisterDecoy(false);
        transform.DOKill();
        if (CharSprite != null)
        {
            CharSprite.transform.DOKill();
            CharSprite.DOKill();
            CharSprite.enabled = true;
            CharSprite.sprite = _standSprite;
            CharSprite.color = Color.white;
            CharSprite.transform.localScale = _spriteBaseScale;
            CharSprite.transform.localPosition = _spriteBasePos;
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
