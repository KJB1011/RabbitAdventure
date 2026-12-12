using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 2스테이지 일반 적: 거울 슬라임.
/// 거울 분열 (분신 2마리와 섞여 함께 쏜다, 진짜만 피해를 받고 가짜는 깜빡이기만) → 점액 방울 (떨어진 곳 범위 피해 + 탄)
/// → 통통 뛰기 (착지마다 둥근 탄)
/// 해당 행동을 반복한다. 공격은 모두 물 (물방울 탄, 물웅덩이 경고, 물 튀김)로 보여 수정 적들과 구분된다.
/// </summary>
public class EnemyMirrorSlime : EnemyController
{
    [Header("이동 범위")]
    [SerializeField] Vector2 _arenaMin = new Vector2(-8f, -4.3f);
    [SerializeField] Vector2 _arenaMax = new Vector2(8f, 4.3f);
    [SerializeField] Vector2 _homePosition = new Vector2(4f, 0f);

    [Header("거울 분열")]
    [SerializeField] int _decoyCount = 2;
    [SerializeField] float _splitVanishTime = 0.25f;
    [SerializeField] int _splitVolleys = 3;
    [SerializeField] float _volleyInterval = 0.9f;
    [SerializeField] int _fanCount = 5;
    [SerializeField] float _fanSpread = 50f;
    [SerializeField] float _fanSpeed = 6f;

    [Header("점액 방울")]
    [SerializeField] int _blobCount = 3;
    [SerializeField] float _blobFlightTime = 0.9f;
    [SerializeField] float _blobRadius = 1f;
    [SerializeField] int _blobBullets = 8;
    [SerializeField] float _blobBulletSpeed = 4f;

    [Header("통통 뛰기")]
    [SerializeField] int _hopCount = 3;
    [SerializeField] float _hopDistance = 3f;
    [SerializeField] float _hopTime = 0.55f;
    [SerializeField] float _hopHitRadius = 0.9f;
    [SerializeField] int _hopBullets = 10;
    [SerializeField] float _hopBulletSpeed = 4.5f;

    [Header("물 연출")]
    [SerializeField] Sprite _waterBall;    // 점액 방울로 던지는 물덩이
    [SerializeField] Sprite _waterDrop;    // 튀는 물방울
    [SerializeField] Sprite _waterRipple;  // 퍼지는 물결
    [SerializeField] Sprite _waterPuddle;  // 경고 물웅덩이

    readonly List<MirrorSlimeDecoy> _decoys = new();
    readonly List<GameObject> _spawned = new();
    Vector3 _spriteBaseScale;
    int _patternIndex;

    int Layer => CharSprite != null ? CharSprite.sortingLayerID : 0;
    Material Mat => CharSprite != null ? CharSprite.sharedMaterial : null;

    GameObject WarnWater(Vector2 center, float radius, float time) => EnemyFx.WarnPuddle(center, radius, _waterPuddle, _waterRipple, Mat, Layer, time);
    void SplashAt(Vector2 center, float radius, int drops = 8) => EnemyFx.Splash(center, radius, _waterDrop, _waterRipple, Mat, Layer, drops);

    protected override void Awake()
    {
        base.Awake();
        InitEnemy(_totalHp);
        if (CharSprite != null) _spriteBaseScale = CharSprite.transform.localScale;
    }

    void Start() => StartCoroutine(Loop());

    IEnumerator Loop()
    {
        yield return StartCoroutine(EntranceFromRight(_homePosition));
        yield return new WaitForSeconds(0.5f);

        while (true)
        {
            ChooseTarget();
            switch (_patternIndex % 3)
            {
                case 0: yield return StartCoroutine(PatternSplit()); break;
                case 1: yield return StartCoroutine(PatternBlobs()); break;
                default: yield return StartCoroutine(PatternHops()); break;
            }
            _patternIndex++;
            yield return new WaitForSeconds(0.6f);
        }
    }

    Vector2 RandomSpot()
    {
        return new Vector2(Random.Range(_arenaMin.x + 3f, _arenaMax.x - 0.8f), Random.Range(_arenaMin.y + 0.6f, _arenaMax.y - 0.6f));
    }

    // 말랑하게 찌그러졌다 펴지기
    Tween Squash(Transform tf, Vector3 baseScale, float amount = 0.25f, float time = 0.3f)
    {
        tf.DOKill(true);
        tf.localScale = baseScale;
        return tf.DOPunchScale(new Vector3(baseScale.x * amount, -baseScale.y * amount, 0f), time, 3, 0.6f);
    }

    // ── 거울 분열 ───────────────────────────────────────────────
    IEnumerator PatternSplit()
    {
        var spriteTf = CharSprite.transform;
        Squash(spriteTf, _spriteBaseScale, 0.35f, 0.45f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 0.8f, 0.7f);
        yield return new WaitForSeconds(0.45f);

        // 분신 만들기 (처음엔 진짜와 같은 자리에)
        for (int i = 0; i < _decoyCount; i++)
        {
            var d = EnemyFx.SpawnHittable<MirrorSlimeDecoy>("MirrorSlimeDecoy", CharSprite.sprite, CharSprite.sharedMaterial,
                                                            Layer, CharSprite.sortingOrder, transform.position, HitRadius(), 1f);
            d.Init(CharSprite, _spriteBaseScale, _attack);
            _decoys.Add(d);
            _spawned.Add(d.gameObject);
        }

        // 모두 녹아 사라졌다가 서로 다른 자리에서 다시 솟는다
        var all = new List<Transform> { transform };
        var sprites = new List<SpriteRenderer> { CharSprite };
        foreach (var d in _decoys) sprites.Add(d.CharSprite);
        foreach (var d in _decoys) all.Add(d.transform);
        foreach (var s in sprites) s.transform.DOScale(new Vector3(_spriteBaseScale.x * 1.4f, 0f, 1f), _splitVanishTime).SetEase(Ease.InBack);
        foreach (var t in all) SplashAt(t.position, 0.9f, 6);
        SoundManager.Instance.PlaySFXPitch("SFX/AreaDamage", 1.8f, 0.35f);
        yield return new WaitForSeconds(_splitVanishTime + 0.15f);

        var spots = new List<Vector2>();
        int guard = 0;
        while (spots.Count < all.Count && guard++ < 60)
        {
            var p = RandomSpot();
            bool ok = true;
            foreach (var s in spots) if ((s - p).sqrMagnitude < 6.25f) { ok = false; break; }
            if (ok) spots.Add(p);
        }
        while (spots.Count < all.Count) spots.Add(RandomSpot());
        for (int i = 0; i < all.Count; i++)
        {
            all[i].position = spots[i];
            var sr = sprites[i];
            sr.transform.DOScale(_spriteBaseScale, _splitVanishTime).SetEase(Ease.OutBack);
            SplashAt(spots[i], 0.9f, 6);
        }
        yield return new WaitForSeconds(_splitVanishTime + 0.2f);

        // 셋이 똑같이 부채꼴로 쏜다
        for (int v = 0; v < _splitVolleys; v++)
        {
            if (PlayerTF == null) break;
            int done = 0;
            FacePlayer();
            _attack.FireFanWithTelegraph(PlayerTF.position, _fanCount, _fanSpread, _fanSpeed, () => done++);
            foreach (var d in _decoys)
                if (d != null) d.FireFan(PlayerTF.position, _fanCount, _fanSpread, _fanSpeed);
            yield return new WaitUntil(() => done > 0);
            yield return new WaitForSeconds(_volleyInterval);
        }

        // 분신이 진짜에게 흘러 들어가 합쳐진다
        foreach (var d in _decoys)
            if (d != null) d.MergeInto(transform.position, 0.4f);
        yield return new WaitForSeconds(0.45f);
        _decoys.Clear();
        Squash(spriteTf, _spriteBaseScale, 0.3f, 0.35f);
    }

    float HitRadius()
    {
        var col = GetComponentInChildren<CircleCollider2D>();
        return col != null ? col.radius * Mathf.Abs(col.transform.lossyScale.x) : 1f;
    }

    // ── 점액 방울 ───────────────────────────────────────────────
    IEnumerator PatternBlobs()
    {
        FacePlayer();
        Squash(CharSprite.transform, _spriteBaseScale, 0.3f, 0.4f);
        yield return new WaitForSeconds(0.3f);

        var targets = new List<Vector2>();
        if (PlayerTF != null) targets.Add(PlayerTF.position);
        int guard = 0;
        while (targets.Count < _blobCount && guard++ < 50)
        {
            Vector2 p = (PlayerTF != null ? (Vector2)PlayerTF.position : Vector2.zero) + Random.insideUnitCircle * 4f;
            p.x = Mathf.Clamp(p.x, _arenaMin.x, _arenaMax.x);
            p.y = Mathf.Clamp(p.y, _arenaMin.y, _arenaMax.y);
            bool ok = true;
            foreach (var t in targets) if ((t - p).sqrMagnitude < 4f) { ok = false; break; }
            if (ok) targets.Add(p);
        }

        SoundManager.Instance.PlaySFXPitch("SFX/BulletFire", 0.6f, 0.7f);
        foreach (var t in targets) StartCoroutine(BlobRoutine(t));
        yield return new WaitForSeconds(_blobFlightTime + 0.6f);
    }

    IEnumerator BlobRoutine(Vector2 target)
    {
        var warn = WarnWater(target, _blobRadius, _blobFlightTime);
        _spawned.Add(warn);

        // 물덩이가 포물선으로 날아간다
        var go = new GameObject("WaterBlob");
        go.transform.position = transform.position;
        go.transform.localScale = Vector3.one * 2f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _waterBall;
        sr.sharedMaterial = Mat;
        sr.sortingLayerID = Layer;
        sr.sortingOrder = CharSprite.sortingOrder + 1;
        _spawned.Add(go);
        go.transform.DORotate(new Vector3(0f, 0f, 360f * (Random.value < 0.5f ? 1 : -1)), _blobFlightTime, RotateMode.FastBeyond360);
        yield return go.transform.DOJump(target, 3f, 1, _blobFlightTime).SetEase(Ease.Linear).WaitForCompletion();

        if (go != null) Destroy(go);
        if (IsDead) yield break;
        EnemyFx.HurtPlayers(target, _blobRadius);
        SplashAt(target, _blobRadius);
        SoundManager.Instance.PlaySFXPitch("SFX/AreaDamage", 1.4f, 0.6f);
        RingBullets(target, _blobBullets, _blobBulletSpeed, Random.Range(0f, 360f));
    }

    void RingBullets(Vector2 center, int count, float speed, float startAngle)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (startAngle + 360f / count * i) * Mathf.Deg2Rad;
            VFXManager.Instance.FireBullet(_attack.BulletId, center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed);
        }
    }

    // ── 통통 뛰기 ───────────────────────────────────────────────
    IEnumerator PatternHops()
    {
        for (int i = 0; i < _hopCount; i++)
        {
            if (PlayerTF == null) yield break;
            Vector2 from = transform.position;
            Vector2 dir = ((Vector2)PlayerTF.position - from);
            float dist = Mathf.Min(_hopDistance, dir.magnitude);
            Vector2 to = from + (dir.sqrMagnitude > 0.01f ? dir.normalized : Vector2.left) * dist;
            to.x = Mathf.Clamp(to.x, _arenaMin.x, _arenaMax.x);
            to.y = Mathf.Clamp(to.y, _arenaMin.y, _arenaMax.y);
            FaceTo(to);

            _spawned.Add(WarnWater(to, _hopHitRadius, _hopTime + 0.15f));
            Squash(CharSprite.transform, _spriteBaseScale, 0.3f, 0.15f);
            yield return new WaitForSeconds(0.15f);
            yield return transform.DOJump(to, 2f, 1, _hopTime).SetEase(Ease.Linear).WaitForCompletion();

            Squash(CharSprite.transform, _spriteBaseScale, 0.4f, 0.3f);
            EnemyFx.HurtPlayers(to, _hopHitRadius);
            SplashAt(to, _hopHitRadius, 10);
            SoundManager.Instance.PlaySFXPitch("SFX/AreaDamage", 1.2f, 0.6f);
            IngameManager.Instance.ShakeCamera(0.08f, 0.06f);
            RingBullets(to, _hopBullets, _hopBulletSpeed, i * 18f);
            yield return new WaitForSeconds(0.35f);
        }
        yield return StartCoroutine(MoveToPosition(RandomSpot()));
    }

    // ── 정리 ───────────────────────────────────────────────────
    void Cleanup()
    {
        _decoys.Clear();
        EnemyFx.DestroyAll(_spawned);
    }

    protected override void Die()
    {
        Cleanup(); // 분신이 남아 있으면 "다른 적이 남았다"로 보이므로 먼저 지운다
        transform.DOKill();
        if (CharSprite != null)
        {
            CharSprite.transform.DOKill();
            CharSprite.transform.localScale = _spriteBaseScale;
        }
        base.Die();
    }

    void OnDestroy() => Cleanup();
}

/// <summary>거울 슬라임의 분신: 맞으면 깜빡이기만 하고 피해를 받지 않는다</summary>
public class MirrorSlimeDecoy : EnemyController
{
    Vector3 _baseScale;
    Tween _blink;

    public override bool IsDecoy => true;

    EnemyAttack _ownerAttack; // 경고선은 진짜의 것을 빌려 쓴다 (경고선 유무로 진짜가 드러나지 않게)

    public void Init(SpriteRenderer original, Vector3 baseScale, EnemyAttack ownerAttack)
    {
        var sr = GetComponentInChildren<SpriteRenderer>();
        SetCharSprite(sr);
        sr.flipX = original.flipX;
        _baseScale = baseScale;
        _ownerAttack = ownerAttack;
        sr.transform.localScale = baseScale;
        _totalHp = _nowHp = 1;
        RegisterDecoy(true);
    }

    // 진짜처럼 쏜다 (경고선 없이 탄만 — 진짜의 경고선과 같은 때에 나간다)
    public void FireFan(Vector2 target, int count, float spread, float speed)
    {
        StartCoroutine(FireFanRoutine(target, count, spread, speed));
    }

    IEnumerator FireFanRoutine(Vector2 target, int count, float spread, float speed)
    {
        FaceTo(target);
        Vector2 from = transform.position;
        Vector2 aim = (target - from).normalized;
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        var warns = new List<BulletTelegraph>();
        for (int i = 0; i < count; i++)
        {
            float a = (baseAngle + (count > 1 ? -spread * 0.5f + spread / (count - 1) * i : 0f)) * Mathf.Deg2Rad;
            var w = _ownerAttack != null ? _ownerAttack.ShowLine(from, new Vector2(Mathf.Cos(a), Mathf.Sin(a))) : null;
            if (w != null) warns.Add(w);
        }
        yield return new WaitForSeconds(0.8f);
        foreach (var w in warns) if (_ownerAttack != null) _ownerAttack.HideLine(w);
        for (int i = 0; i < count; i++)
        {
            float a = (baseAngle + (count > 1 ? -spread * 0.5f + spread / (count - 1) * i : 0f)) * Mathf.Deg2Rad;
            VFXManager.Instance.FireBullet(_ownerAttack != null ? _ownerAttack.BulletId : "VFX/TestBullet", from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed);
        }
    }

    /// <summary>진짜 쪽으로 흘러가 합쳐지며 사라진다</summary>
    public void MergeInto(Vector2 pos, float time)
    {
        StopAllCoroutines();
        RegisterDecoy(false);
        IsDead = true;
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        transform.DOMove(pos, time).SetEase(Ease.InQuad);
        if (CharSprite != null) CharSprite.transform.DOScale(Vector3.zero, time).SetEase(Ease.InQuad);
        Destroy(gameObject, time + 0.05f);
    }

    // 맞으면: 반투명하게 깜빡이고 살짝 출렁인다
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || CharSprite == null) return;
        _blink?.Kill(true);
        var sr = CharSprite;
        _blink = DOTween.Sequence()
            .Append(sr.DOFade(0.25f, 0.06f))
            .Append(sr.DOFade(1f, 0.06f))
            .SetLoops(2)
            .OnKill(() => { if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, 1f); });
        sr.transform.DOKill(true);
        sr.transform.localScale = _baseScale;
        sr.transform.DOPunchScale(new Vector3(_baseScale.x * 0.12f, -_baseScale.y * 0.12f, 0f), 0.2f, 2, 0.5f);
    }

    protected override void Die() { }

    void OnDisable() => RegisterDecoy(false);

    void OnDestroy()
    {
        RegisterDecoy(false);
        _blink?.Kill();
        transform.DOKill();
        if (CharSprite != null) { CharSprite.DOKill(); CharSprite.transform.DOKill(); }
    }
}
