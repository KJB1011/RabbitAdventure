using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 2스테이지 일반 적: 수정 전갈.
/// 수정 씨앗 (부수지 않으면 큰 수정 가시밭이 된다) → 씨앗이 터지면 추적 레이저 → 수정 분출 (바닥을 타고 맵 끝까지 가는 가시 줄기)
/// 해당 행동을 반복한다. 가시밭으로 좁아진 공간에서 천천히 따라오는 레이저를 피해야 한다.
/// </summary>
public class EnemyCrystalScorpion : EnemyController
{
    [Header("이동 범위")]
    [SerializeField] Vector2 _arenaMin = new Vector2(-8f, -4.3f);
    [SerializeField] Vector2 _arenaMax = new Vector2(8f, 4.3f);
    [SerializeField] Vector2 _homePosition = new Vector2(4f, 0f);

    [Header("그림")]
    [SerializeField] Sprite _seedSprite;
    [SerializeField] Sprite _spikeSprite;

    [Header("수정 씨앗")]
    [SerializeField] int _seedCount = 3;
    [SerializeField] int _seedHp = 60;
    [SerializeField] float _seedThrowTime = 0.6f;
    [SerializeField] float _seedBloomTime = 2.6f;   // 떨어진 뒤 가시밭이 될 때까지
    [SerializeField] float _fieldRadius = 2.6f;
    [SerializeField] float _fieldDuration = 6f;
    [SerializeField] int _maxFields = 3;
    [Tooltip("씨앗끼리 떨어뜨리는 최소 거리")]
    [SerializeField] float _seedMinGap = 4.5f;

    [Header("추적 레이저 (씨앗이 터진 뒤)")]
    [SerializeField] float _laserWarnTime = 0.8f;
    [SerializeField] float _laserDuration = 3f;
    [Tooltip("레이저가 표적 쪽으로 도는 속도 (초당 각도)")]
    [SerializeField] float _laserTurnSpeed = 22f;
    [SerializeField] float _laserLength = 25f;
    [SerializeField] float _laserWidth = 0.18f;
    [SerializeField] Vector2 _laserOrigin = new Vector2(0f, 0.5f); // 몸 중심에서 레이저가 나오는 곳

    [Header("수정 분출")]
    [SerializeField] int _eruptWaves = 2;
    [SerializeField] int _eruptLines = 3;
    [SerializeField] float _eruptSpread = 28f;        // 줄기 사이 각도
    [Tooltip("맵 끝에서 알아서 멈추므로 넉넉하게")]
    [SerializeField] float _eruptLength = 24f;
    [SerializeField] float _eruptSpacing = 0.75f;     // 가시 사이 간격
    [SerializeField] float _eruptWarnTime = 0.75f;
    [SerializeField] float _eruptStepTime = 0.035f;   // 가시가 하나씩 솟는 간격
    [SerializeField] float _spikeHitRadius = 0.45f;

    static readonly Color CrystalColor = new Color(0.45f, 0.9f, 1f);

    readonly List<GameObject> _spawned = new();         // 씨앗·가시밭·가시 (죽거나 사라질 때 정리)
    readonly List<CrystalField> _fields = new();
    int _patternIndex;

    int Layer => CharSprite != null ? CharSprite.sortingLayerID : 0;
    Material Mat => CharSprite != null ? CharSprite.sharedMaterial : null;

    protected override void Awake()
    {
        base.Awake();
        InitEnemy(_totalHp);
    }

    void Start() => StartCoroutine(Loop());

    IEnumerator Loop()
    {
        yield return StartCoroutine(EntranceFromRight(_homePosition));
        yield return new WaitForSeconds(0.5f);

        while (true)
        {
            ChooseTarget();
            if (_patternIndex % 2 == 0)
            {
                yield return StartCoroutine(PatternSeeds());
                ChooseTarget(); // 레이저는 살아 있는 플레이어 중 무작위 한 명
                yield return StartCoroutine(PatternLaser());
            }
            else yield return StartCoroutine(PatternErupt());
            _patternIndex++;
            yield return new WaitForSeconds(0.5f);
            yield return StartCoroutine(MoveToPosition(RandomSpot(0f)));
        }
    }

    Vector2 RandomSpot(float minX)
    {
        return new Vector2(Random.Range(Mathf.Max(_arenaMin.x, minX), _arenaMax.x - 1f),
                           Random.Range(_arenaMin.y + 0.5f, _arenaMax.y - 0.5f));
    }

    // 꼬리를 치켜드는 듯한 준비 동작
    IEnumerator Windup(float time)
    {
        if (CharSprite == null) { yield return new WaitForSeconds(time); yield break; }
        var tf = CharSprite.transform;
        tf.DOKill(true);
        tf.DOPunchScale(new Vector3(-0.12f, 0.15f, 0f), time, 2, 0.5f);
        IngameManager.Instance.Flash(CharSprite, 0.06f);
        yield return new WaitForSeconds(time);
    }

    // ── 수정 씨앗 ───────────────────────────────────────────────
    IEnumerator PatternSeeds()
    {
        FacePlayer();
        yield return Windup(0.35f);

        var targets = new List<Vector2>();
        if (PlayerTF != null) targets.Add(PlayerTF.position);
        int guard = 0;
        while (targets.Count < _seedCount && guard++ < 50)
        {
            Vector2 p = new Vector2(Random.Range(_arenaMin.x, _arenaMax.x), Random.Range(_arenaMin.y, _arenaMax.y));
            bool ok = true;
            foreach (var t in targets) if ((t - p).sqrMagnitude < _seedMinGap * _seedMinGap) { ok = false; break; }
            if (ok) targets.Add(p);
        }

        SoundManager.Instance.PlaySFXPitch("SFX/BulletFire", 0.7f, 0.8f);
        foreach (var t in targets)
        {
            ThrowSeed(t);
            yield return new WaitForSeconds(0.12f);
        }
        // 씨앗이 다 터질 때까지 (부쉈어도 같은 시간) 기다린다 → 바로 레이저
        yield return new WaitForSeconds(_seedThrowTime + _seedBloomTime + 0.2f);
    }

    void ThrowSeed(Vector2 target)
    {
        target.x = Mathf.Clamp(target.x, _arenaMin.x, _arenaMax.x);
        target.y = Mathf.Clamp(target.y, _arenaMin.y, _arenaMax.y);
        var seed = EnemyFx.SpawnHittable<CrystalSeed>("CrystalSeed", _seedSprite, Mat, Layer, 2, transform.position, 0.45f, 2.2f);
        seed.Init(this, _seedHp);
        _spawned.Add(seed.gameObject);
        seed.transform.DOJump(target, 2.2f, 1, _seedThrowTime).SetEase(Ease.Linear)
            .OnComplete(() => { if (seed != null && !seed.IsDead) seed.Land(_seedBloomTime, _fieldRadius); });
    }

    /// <summary>씨앗이 부서지지 않고 피어났을 때 (CrystalSeed가 부른다)</summary>
    public void Bloom(Vector2 pos)
    {
        if (IsDead) return;
        _fields.RemoveAll(f => f == null);
        if (_fields.Count >= _maxFields)
        {
            var oldest = _fields[0];
            _fields.RemoveAt(0);
            if (oldest != null) oldest.Shatter();
        }

        var go = new GameObject("CrystalField");
        go.transform.position = pos;
        var field = go.AddComponent<CrystalField>();
        field.Init(_spikeSprite, Mat, Layer, _fieldRadius, _fieldDuration, _seedSprite);
        _fields.Add(field);
        _spawned.Add(go);

        EnemyFx.HurtPlayers(pos, _fieldRadius);
        VFXManager.Instance.Play("ExplosionSmallVFX", pos);
        SoundManager.Instance.PlaySFX("SFX/AreaDamage");
        IngameManager.Instance.ShakeCamera(0.08f, 0.08f);
    }

    /// <summary>씨앗을 부쉈을 때 (CrystalSeed가 부른다)</summary>
    public void OnSeedBroken(Vector2 pos)
    {
        EnemyFx.Shatter(pos, _seedSprite, Mat, Layer, Color.white, 6, 0.9f);
        SoundManager.Instance.PlaySFXPitch("SFX/Player_SwordHit", 1.6f, 0.8f);
    }

    // ── 추적 레이저 ─────────────────────────────────────────────
    // 표적을 향해 얇은 레이저를 쏘고, 쏘는 동안 표적 쪽으로 천천히 돈다 (빨리 움직이면 따돌릴 수 있다)
    IEnumerator PatternLaser()
    {
        if (PlayerTF == null) yield break;
        var target = Target;
        FacePlayer();
        Vector2 Origin() => (Vector2)transform.position + new Vector2(CharSprite != null && CharSprite.flipX ? -_laserOrigin.x : _laserOrigin.x, _laserOrigin.y);

        // 경고: 처음 방향으로 얇은 선 (조준하는 동안 표적을 따라간다)
        Vector2 dir = ((Vector2)target.transform.position - Origin()).normalized;
        var warn = MakeBeam("LaserWarn", _laserWidth * 0.35f, new Color(CrystalColor.r, CrystalColor.g, CrystalColor.b, 0.5f));
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _laserWarnTime);
        yield return Windup(0.2f);
        float t = 0f;
        while (t < _laserWarnTime - 0.2f)
        {
            if (target != null && target.IsAlive)
                dir = ((Vector2)target.transform.position - Origin()).normalized;
            SetBeam(warn, Origin(), dir, _laserWidth * (0.15f + 0.25f * Mathf.PingPong(t * 6f, 1f)));
            t += Time.deltaTime;
            yield return null;
        }
        Destroy(warn.gameObject);

        // 발사
        var core = MakeBeam("LaserCore", _laserWidth, Color.white);
        var glow = MakeBeam("LaserGlow", _laserWidth * 3.2f, new Color(CrystalColor.r, CrystalColor.g, CrystalColor.b, 0.45f));
        glow.sortingOrder = core.sortingOrder - 1;
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserTick", 0.7f, 0.9f);
        IngameManager.Instance.ShakeCamera(0.12f, 0.08f);

        t = 0f;
        float sparkTimer = 0f;
        while (t < _laserDuration)
        {
            // 표적이 쓰러졌으면 남은 플레이어 중 다시 고른다
            if (target == null || !target.IsAlive) target = Target;
            if (target != null)
            {
                Vector2 want = ((Vector2)target.transform.position - Origin()).normalized;
                float cur = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                float goal = Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg;
                float a = Mathf.MoveTowardsAngle(cur, goal, _laserTurnSpeed * Time.deltaTime) * Mathf.Deg2Rad;
                dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                FaceTo((Vector2)transform.position + dir);
            }

            Vector2 o = Origin();
            float flicker = 0.85f + 0.3f * Mathf.PingPong(t * 20f, 1f);
            SetBeam(core, o, dir, _laserWidth * flicker);
            SetBeam(glow, o, dir, _laserWidth * 3.2f * flicker);
            HurtAlongBeam(o, dir);

            sparkTimer -= Time.deltaTime;
            if (sparkTimer <= 0f)
            {
                sparkTimer = 0.12f;
                VFXManager.Instance.Play("HitSpark", o + dir * 0.3f);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserTick", Random.Range(1.1f, 1.3f), 0.25f);
            }
            t += Time.deltaTime;
            yield return null;
        }

        // 가늘어지며 사라진다
        float fade = 0f;
        while (fade < 0.2f)
        {
            float k = 1f - fade / 0.2f;
            SetBeam(core, Origin(), dir, _laserWidth * k);
            SetBeam(glow, Origin(), dir, _laserWidth * 3.2f * k);
            fade += Time.deltaTime;
            yield return null;
        }
        Destroy(core.gameObject);
        Destroy(glow.gameObject);
    }

    LineRenderer MakeBeam(string name, float width, Color color)
    {
        var go = new GameObject(name);
        var line = go.AddComponent<LineRenderer>();
        if (EnemyFx.LineMaterial != null) line.sharedMaterial = EnemyFx.LineMaterial;
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.widthMultiplier = width;
        line.numCapVertices = 3;
        line.startColor = line.endColor = color;
        line.sortingLayerID = Layer;
        line.sortingOrder = 6;
        _spawned.Add(go);
        return line;
    }

    void SetBeam(LineRenderer line, Vector2 origin, Vector2 dir, float width)
    {
        if (line == null) return;
        line.widthMultiplier = width;
        line.SetPosition(0, origin);
        line.SetPosition(1, origin + dir * _laserLength);
    }

    // 레이저 선 위에 있는 플레이어에게 피해 (무적 시간이 있어서 매 프레임 불러도 한 번씩만 맞는다)
    void HurtAlongBeam(Vector2 origin, Vector2 dir)
    {
        foreach (var hit in Physics2D.CircleCastAll(origin, _laserWidth * 0.5f, dir, _laserLength))
        {
            if (!hit.collider.CompareTag("PlayerHitbox")) continue;
            var player = hit.collider.GetComponentInParent<PlayerController>();
            if (player != null && player.DamageTaken())
                VFXManager.Instance.Play("PlayerHit", player.transform.position);
        }
    }

    // ── 수정 분출 ───────────────────────────────────────────────
    IEnumerator PatternErupt()
    {
        for (int wave = 0; wave < _eruptWaves; wave++)
        {
            if (PlayerTF == null) yield break;
            FacePlayer();
            Vector2 origin = transform.position;
            Vector2 aim = ((Vector2)PlayerTF.position - origin).normalized;
            if (aim.sqrMagnitude < 0.01f) aim = Vector2.left;
            float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            // 두 번째 물결은 첫 번째 줄기 사이로 (같은 자리에 서 있으면 맞는다)
            float offset = wave % 2 == 0 ? 0f : _eruptSpread * 0.5f;

            var dirs = new List<Vector2>();
            var warns = new List<BulletTelegraph>();
            for (int i = 0; i < _eruptLines; i++)
            {
                float a = (baseAngle + offset + (i - (_eruptLines - 1) * 0.5f) * _eruptSpread) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                dirs.Add(d);
                var w = _attack.ShowLine(origin, d);
                if (w != null) warns.Add(w);
            }
            yield return Windup(0.15f);
            yield return new WaitForSeconds(_eruptWarnTime - 0.15f);
            foreach (var w in warns) _attack.HideLine(w);

            SoundManager.Instance.PlaySFXPitch("SFX/AreaDamage", 1.3f, 0.7f);
            IngameManager.Instance.ShakeCamera(0.15f, 0.07f);
            int steps = Mathf.CeilToInt(_eruptLength / _eruptSpacing);
            for (int s = 1; s <= steps; s++)
            {
                foreach (var d in dirs)
                {
                    Vector2 p = origin + d * (s * _eruptSpacing);
                    if (p.x < _arenaMin.x - 1.5f || p.x > _arenaMax.x + 1.5f || p.y < _arenaMin.y - 1.5f || p.y > _arenaMax.y + 1.5f) continue;
                    PopSpike(p);
                    EnemyFx.HurtPlayers(p, _spikeHitRadius);
                }
                yield return new WaitForSeconds(_eruptStepTime);
            }
            yield return new WaitForSeconds(0.45f);
        }
    }

    // 잠깐 솟았다가 들어가는 가시 하나
    void PopSpike(Vector2 pos)
    {
        var go = new GameObject("CrystalSpike");
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _spikeSprite;
        if (Mat != null) sr.sharedMaterial = Mat;
        sr.sortingLayerID = Layer;
        sr.sortingOrder = 3;
        sr.flipX = Random.value < 0.5f;
        _spawned.Add(go);

        float scale = Random.Range(1.6f, 2.1f);
        go.transform.localScale = new Vector3(scale, 0f, 1f);
        var seq = DOTween.Sequence().SetTarget(go);
        seq.Append(go.transform.DOScaleY(scale, 0.08f).SetEase(Ease.OutBack));
        seq.AppendInterval(0.35f);
        seq.Append(go.transform.DOScaleY(0f, 0.18f).SetEase(Ease.InQuad));
        seq.OnComplete(() => { _spawned.Remove(go); Destroy(go); });
    }

    // ── 정리 ───────────────────────────────────────────────────
    void Cleanup()
    {
        EnemyFx.DestroyAll(_spawned);
        _fields.Clear();
    }

    protected override void Die()
    {
        Cleanup(); // 씨앗이 남아 있으면 "다른 적이 남았다"로 보여서 마지막 처치 처리가 빠지므로 먼저 지운다
        if (CharSprite != null) CharSprite.transform.DOKill(true);
        base.Die();
    }

    void OnDestroy() => Cleanup();
}

/// <summary>수정 전갈이 던지는 씨앗: 맞혀서 부술 수 있고, 시간 안에 못 부수면 가시밭이 된다</summary>
public class CrystalSeed : EnemyController
{
    EnemyCrystalScorpion _owner;
    int _hp;
    GameObject _warn;
    bool _landed;

    public void Init(EnemyCrystalScorpion owner, int hp)
    {
        _owner = owner;
        _hp = hp;
        _totalHp = _nowHp = hp;
        SetCharSprite(GetComponentInChildren<SpriteRenderer>());
    }

    public void Land(float bloomTime, float radius)
    {
        _landed = true;
        int layer = CharSprite != null ? CharSprite.sortingLayerID : 0;
        _warn = EnemyFx.WarnCircle(transform.position, radius, new Color(0.45f, 0.9f, 1f), layer, bloomTime);
        if (CharSprite != null)
            CharSprite.transform.DOScale(CharSprite.transform.localScale * 1.25f, 0.35f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        VFXManager.Instance.Play("HitSpark", transform.position);
        StartCoroutine(BloomRoutine(bloomTime));
    }

    IEnumerator BloomRoutine(float time)
    {
        yield return new WaitForSeconds(time);
        if (IsDead) yield break;
        IsDead = true;
        if (_owner != null) _owner.Bloom(transform.position);
        Remove();
    }

    // 피해: HP바·전투 기록과 상관없이 자기 체력만 깎는다
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || damage <= 0) return;
        _hp -= damage;
        if (CharSprite != null) IngameManager.Instance.Flash(CharSprite, 0.05f);
        if (_hp <= 0) Die();
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (_owner != null) _owner.OnSeedBroken(transform.position);
        Remove();
    }

    void Remove()
    {
        StopAllCoroutines();
        if (_warn != null) { DOTween.Kill(_warn); Destroy(_warn); }
        transform.DOKill();
        if (CharSprite != null) CharSprite.transform.DOKill();
        if (TryGetComponent(out EnemyDebuffs debuffs)) debuffs.ClearAll();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (_warn != null) Destroy(_warn);
    }
}

/// <summary>피어난 수정 가시밭: 안에 서 있으면 계속 다친다, 시간이 지나면 깨져서 사라진다</summary>
public class CrystalField : MonoBehaviour
{
    float _radius, _until;
    Sprite _shard;
    Material _mat;
    int _layer;
    readonly List<SpriteRenderer> _spikes = new();
    GameObject _ring;
    bool _ending;

    public void Init(Sprite spike, Material mat, int layer, float radius, float duration, Sprite shard)
    {
        _radius = radius;
        _until = Time.time + duration;
        _shard = shard;
        _mat = mat;
        _layer = layer;

        // 가운데 큰 가시 + 둘레 작은 가시들 (아래쪽일수록 앞에 그려지게)
        // 가운데 1개 + 안쪽 고리 + 바깥 고리 (반경이 클수록 가시가 많아진다)
        var offsets = new List<Vector2> { Vector2.zero };
        int inner = Mathf.Max(3, Mathf.RoundToInt(radius * 2.5f));
        int outer = Mathf.Max(5, Mathf.RoundToInt(radius * 4.5f));
        for (int k = 0; k < inner; k++) offsets.Add(Polar((k + 0.5f) / inner, radius * Random.Range(0.35f, 0.5f)));
        for (int k = 0; k < outer; k++) offsets.Add(Polar(k / (float)outer, radius * Random.Range(0.7f, 0.85f)));

        for (int i = 0; i < offsets.Count; i++)
        {
            Vector2 offset = offsets[i];
            var go = new GameObject("Spike");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = offset;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spike;
            if (mat != null) sr.sharedMaterial = mat;
            sr.sortingLayerID = layer;
            sr.sortingOrder = 2 + Mathf.RoundToInt(-offset.y * 10f);
            sr.flipX = Random.value < 0.5f;
            float s = i == 0 ? 2.8f : Random.Range(1.4f, 2f);
            go.transform.localScale = new Vector3(s, 0f, 1f);
            go.transform.DOScaleY(s, 0.14f).SetDelay(i * 0.012f).SetEase(Ease.OutBack);
            _spikes.Add(sr);
        }
        _ring = EnemyFx.Ring(transform.position, radius, new Color(0.45f, 0.9f, 1f, 0.35f), layer).gameObject;
        _ring.transform.SetParent(transform, true);
    }

    static Vector2 Polar(float turn, float r)
    {
        float a = turn * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
    }

    void Update()
    {
        if (_ending) return;
        if (Time.time >= _until) { Shatter(); return; }
        EnemyFx.HurtPlayers(transform.position, _radius * 0.85f);
    }

    /// <summary>깨져서 사라진다</summary>
    public void Shatter()
    {
        if (_ending || this == null) return;
        _ending = true;
        EnemyFx.Shatter(transform.position, _shard, _mat, _layer, Color.white, 8, 0.8f);
        foreach (var sr in _spikes)
            if (sr != null) { sr.transform.DOKill(); sr.transform.DOScaleY(0f, 0.15f); }
        if (_ring != null) Destroy(_ring);
        Destroy(gameObject, 0.2f);
    }

    void OnDestroy()
    {
        foreach (var sr in _spikes) if (sr != null) sr.transform.DOKill();
    }
}
