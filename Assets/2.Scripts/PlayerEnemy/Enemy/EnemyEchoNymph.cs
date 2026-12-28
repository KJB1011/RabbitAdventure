using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 2스테이지 보스: 메아리 님프.
/// 자신이 한 공격을 몇 초 뒤 같은 자리에서 "메아리"로 다시 일으킨다. 싸우는 동안 맵이 물빛으로 물든다.
/// 패턴: 메아리 → 반사 탄 → 레이저 감옥 → 비 (순서는 섞는다)
/// 체력이 절반 아래로 내려가면 2페이즈: 메아리가 더 빨리 겹치고, 탄이 빨라지고, 감옥이 촘촘해지고, 빗방울이 커진다.
/// 2페이즈에는 레이저 엄폐(조개 뒤에 숨기)와 비눗방울 패턴이 추가된다.
/// </summary>
public class EnemyEchoNymph : EnemyController
{
    [Header("이동 범위")]
    [SerializeField] Vector2 _arenaMin = new Vector2(-8f, -4.3f);
    [SerializeField] Vector2 _arenaMax = new Vector2(8f, 4.3f);
    [SerializeField] Vector2 _homePosition = new Vector2(5f, 0.5f);
    [Tooltip("탄이 튕기는 벽 (화면 가장자리)")]
    [SerializeField] Vector2 _wallMin = new Vector2(-9.6f, -5.4f);
    [SerializeField] Vector2 _wallMax = new Vector2(9.6f, 5.4f);

    [Header("그림")]
    [SerializeField] Sprite _shellSprite;   // 엄폐물 조개
    [SerializeField] Sprite _rippleSprite;  // 메아리 물결
    [SerializeField] Sprite _dropSprite;    // 튀는 물방울
    [SerializeField] string _rainBulletId = "VFX/RainBullet";
    [SerializeField] string _bubbleBulletId = "VFX/BubbleBullet";

    [Header("물빛 맵")]
    [SerializeField] Color _waterTint = new Color(0.3f, 0.6f, 1f, 0.12f);
    [SerializeField] Color _waterTintEnraged = new Color(0.2f, 0.45f, 1f, 0.2f);

    [Header("메아리")]
    [SerializeField] int _echoCasts = 3;
    [SerializeField] int _echoBullets = 16;
    [SerializeField] float _echoBulletSpeed = 4f;
    [SerializeField] float _echoWarnTime = 0.5f;
    [SerializeField] float _echoMoveTime = 0.8f;
    [Tooltip("탄막을 쓴 뒤 메아리가 터지는 시각들 (초)")]
    [SerializeField] float[] _echoTimes = { 2f, 4f };
    [SerializeField] float[] _echoTimesEnraged = { 2f, 3f };

    [Header("반사 탄")]
    [SerializeField] float _reflectDuration = 3f;
    [SerializeField] float _reflectInterval = 0.3f;
    [SerializeField] float _reflectSpeed = 6f;
    [SerializeField] float _reflectSpeedEnraged = 7.5f;
    [SerializeField] int _reflectBounces = 1;

    [Header("레이저 감옥")]
    [SerializeField] float _prisonWarnTime = 0.9f;
    [SerializeField] float _prisonFireTime = 0.6f;
    [SerializeField] float _prisonWidth = 0.14f;
    [Tooltip("레이저 사이 간격")]
    [SerializeField] float _prisonGap = 2.4f;
    [SerializeField] float _prisonGapEnraged = 1.8f;

    [Header("비")]
    [SerializeField] float _rainWarnTime = 1f;
    [SerializeField] float _rainDuration = 3.5f;
    [SerializeField] float _rainInterval = 0.07f;
    [SerializeField] float _rainStartSpeed = 2f;
    [SerializeField] float _rainAcceleration = 7f;
    [Tooltip("빗줄기 기울기 (아래로 1 갈 때 옆으로 가는 양)")]
    [SerializeField] float _rainSlant = 0.35f;
    [SerializeField] float _rainScale = 1f;
    [SerializeField] float _rainScaleEnraged = 1.5f;

    [Header("레이저 엄폐 (2페이즈)")]
    [SerializeField] int _coverCount = 5;
    [SerializeField] float _coverRadius = 0.8f;
    [SerializeField] float _coverScale = 1f;
    [SerializeField] float _coverMinGap = 2.6f;
    [Tooltip("엄폐물 하나가 레이저를 버티는 시간")]
    [SerializeField] float _coverHold = 2f;
    [SerializeField] float _coverWarnTime = 3f;
    [SerializeField] float _coverLaserTime = 3f;
    [SerializeField] float _coverLaserWidth = 1f;
    [Tooltip("레이저가 표적 쪽으로 도는 속도 (초당 각도)")]
    [SerializeField] float _coverTurnSpeed = 30f;

    [Header("비눗방울 (2페이즈)")]
    [SerializeField] float _bubbleDuration = 10f;
    [SerializeField] float _bubbleInterval = 0.35f;
    [SerializeField] float _bubbleSpeedMin = 1f;
    [SerializeField] float _bubbleSpeedMax = 1.8f;
    [SerializeField] float _bubbleScaleMin = 0.8f;
    [SerializeField] float _bubbleScaleMax = 1.4f;
    [SerializeField] float _bubbleShotInterval = 2f;
    [SerializeField] int _bubbleShotCount = 3;
    [SerializeField] float _bubbleShotSpread = 30f;
    [SerializeField] float _bubbleShotSpeed = 4.5f;
    [SerializeField] float _bubbleWanderTime = 2.5f;

    [Header("쉬는 시간")]
    [SerializeField] float _rest = 0.9f;
    [SerializeField] float _enragedRestScale = 0.7f;

    static readonly Color Aqua = new Color(0.45f, 0.85f, 1f);
    static readonly Color Deep = new Color(0.3f, 0.6f, 1f);

    readonly List<GameObject> _spawned = new();   // 경고·레이저·엄폐물 (죽으면 정리)
    protected override List<GameObject> SpawnedObjects => _spawned;
    readonly List<int> _bag = new();
    SpriteRenderer _water;
    Tween _waterBreath;
    Tween _punch;
    Vector3 _spriteBaseScale;
    bool _phaseTwo;
    int _lastPattern = -1;
    int _echoesRunning;

    int Layer => CharSprite != null ? CharSprite.sortingLayerID : 0;
    Material Mat => CharSprite != null ? CharSprite.sharedMaterial : null;
    bool Enraged => _phaseTwo;
    float Rest(float time) => Enraged ? time * _enragedRestScale : time;
    string BulletId => _attack != null ? _attack.BulletId : "VFX/WaterBullet";

    protected override void Awake()
    {
        base.Awake();
        InitEnemy(_totalHp);
        if (CharSprite != null) _spriteBaseScale = CharSprite.transform.localScale;
    }

    void Start() => StartCoroutine(Intro());

    IEnumerator Intro()
    {
        ShowWater(_waterTint);
        yield return StartCoroutine(EntranceFromRight(_homePosition));
        if (CharSprite != null) // 물속에 떠 있듯 둥실둥실
            CharSprite.transform.DOLocalMoveY(CharSprite.transform.localPosition.y + 0.15f, 1.3f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        yield return new WaitForSeconds(0.5f);
        yield return Loop();
    }

    IEnumerator Loop()
    {
        while (true)
        {
            if (!_phaseTwo && hpRate < 0.5f) yield return PhaseTwo();

            ChooseTarget();
            switch (NextPattern())
            {
                case 0: yield return PatternEcho(); break;
                case 1: yield return PatternReflect(); break;
                case 2: yield return PatternPrison(); break;
                case 3: yield return PatternRain(); break;
                case 4: yield return PatternCover(); break;
                default: yield return PatternBubbles(); break;
            }
            yield return new WaitForSeconds(Rest(_rest));
        }
    }

    // 패턴 순서: 주머니에서 하나씩 꺼낸다 (같은 패턴이 연달아 나오지 않게)
    int NextPattern()
    {
        if (_bag.Count == 0)
        {
            int count = _phaseTwo ? 6 : 4;
            for (int i = 0; i < count; i++) _bag.Add(i);
            for (int i = _bag.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (_bag[i], _bag[j]) = (_bag[j], _bag[i]); }
            if (_bag.Count > 1 && _bag[0] == _lastPattern) (_bag[0], _bag[1]) = (_bag[1], _bag[0]);
        }
        _lastPattern = _bag[0];
        _bag.RemoveAt(0);
        return _lastPattern;
    }

    void Punch(float amount, float time)
    {
        if (CharSprite == null) return;
        _punch?.Kill(true);
        CharSprite.transform.localScale = _spriteBaseScale;
        _punch = CharSprite.transform.DOPunchScale(new Vector3(-_spriteBaseScale.x * amount, _spriteBaseScale.y * amount, 0f), time, 2, 0.5f);
        IngameManager.Instance.Flash(CharSprite, 0.06f);
    }

    IEnumerator MoveTo(Vector2 target, float time)
    {
        Vector2 from = transform.position;
        FaceTo(target);
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / time), 3f);
            transform.position = Vector2.Lerp(from, target, k);
            yield return null;
        }
        transform.position = target;
    }

    // 지금 자리와 플레이어에게서 떨어진 새 자리
    Vector2 PickSpot(float minFromSelf, float minFromPlayer)
    {
        Vector2 self = transform.position;
        Vector2 best = self;
        for (int i = 0; i < 20; i++)
        {
            var p = new Vector2(Random.Range(_arenaMin.x, _arenaMax.x), Random.Range(_arenaMin.y, _arenaMax.y));
            if ((p - self).magnitude < minFromSelf) continue;
            if (PlayerTF != null && (p - (Vector2)PlayerTF.position).magnitude < minFromPlayer) continue;
            return p;
        }
        return best;
    }

    // ── 물빛 맵 ─────────────────────────────────────────────────
    // 화면을 덮는 옅은 물빛 막 (캐릭터·탄보다 뒤). 천천히 일렁인다
    void ShowWater(Color tint)
    {
        if (_water == null)
        {
            var tex = new Texture2D(2, 2) { filterMode = FilterMode.Point };
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            var go = new GameObject("NymphWater");
            go.transform.position = Vector3.zero;
            _water = go.AddComponent<SpriteRenderer>();
            _water.sprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
            _water.sortingLayerID = Layer;
            _water.sortingOrder = -20;
            go.transform.localScale = new Vector3((_wallMax.x - _wallMin.x) + 4f, (_wallMax.y - _wallMin.y) + 4f, 1f);
            _water.color = new Color(tint.r, tint.g, tint.b, 0f);
            _spawned.Add(go);
        }
        _waterBreath?.Kill();
        _water.DOKill();
        _water.DOColor(tint, 1.5f).SetEase(Ease.InOutSine).OnComplete(() =>
        {
            if (_water == null) return;
            _waterBreath = _water.DOFade(tint.a * 1.6f, 2.2f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        });
    }

    void HideWater()
    {
        if (_water == null) return;
        _waterBreath?.Kill();
        _water.DOKill();
        var go = _water.gameObject;
        _spawned.Remove(go);
        _water.DOFade(0f, 1.2f).OnComplete(() => Destroy(go));
        _water = null;
    }

    // 퍼지는 물결 (메아리 표시 등)
    void Ripple(Vector2 pos, float radius, float time, Color color, int order = 4)
    {
        if (_rippleSprite == null) return;
        var sr = MakeSprite("EchoRipple", _rippleSprite, pos, order);
        sr.color = color;
        Vector3 full = new Vector3(radius * 2f / _rippleSprite.bounds.size.x, radius * 2f / _rippleSprite.bounds.size.x, 1f);
        sr.transform.localScale = full * 0.2f;
        sr.transform.DOScale(full, time).SetEase(Ease.OutCubic);
        sr.DOFade(0f, time * 0.6f).SetDelay(time * 0.4f).OnComplete(() => { if (sr != null) Destroy(sr.gameObject); });
        _spawned.Add(sr.gameObject);
    }

    // ── 2페이즈 ─────────────────────────────────────────────────
    IEnumerator PhaseTwo()
    {
        _phaseTwo = true;
        _bag.Clear(); // 새 패턴이 바로 섞여 들어오게
        Punch(0.25f, 0.8f);
        SoundManager.Instance.PlaySFX("SFX/PhaseChange");
        IngameManager.Instance.ShakeCamera(0.25f, 0.2f);
        ShowWater(_waterTintEnraged);
        for (int i = 0; i < 3; i++)
        {
            Ripple(transform.position, 3f + i * 1.5f, 0.9f, new Color(Aqua.r, Aqua.g, Aqua.b, 0.9f));
            yield return new WaitForSeconds(0.25f);
        }
        yield return new WaitForSeconds(0.8f);
    }

    // ── 메아리 ──────────────────────────────────────────────────
    // 원형 탄막을 쓰고 자리를 옮긴다 → 정해진 시각마다 탄막을 쓴 자리에서 똑같은 탄막이 다시 터진다
    IEnumerator PatternEcho()
    {
        for (int c = 0; c < _echoCasts; c++)
        {
            FacePlayer();
            Vector2 pos = transform.position;
            float angle = Random.Range(0f, 360f / _echoBullets);

            Punch(0.12f, _echoWarnTime);
            Ripple(pos, 1.4f, _echoWarnTime, new Color(Aqua.r, Aqua.g, Aqua.b, 0.8f));
            SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _echoWarnTime);
            yield return new WaitForSeconds(_echoWarnTime);

            RingBullets(pos, _echoBullets, _echoBulletSpeed, angle);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicBurst", 1.3f, 0.6f);
            StartCoroutine(EchoRoutine(pos, angle, Enraged ? _echoTimesEnraged : _echoTimes));

            ChooseTarget();
            yield return MoveTo(PickSpot(4f, 3f), _echoMoveTime);
        }
        // 마지막 메아리까지 기다린다
        while (_echoesRunning > 0) yield return null;
    }

    IEnumerator EchoRoutine(Vector2 pos, float angle, float[] times)
    {
        _echoesRunning++;
        // 메아리가 남은 자리 표시 (옅은 물결 고리)
        var mark = EnemyFx.Ring(pos, 0.6f, new Color(Aqua.r, Aqua.g, Aqua.b, 0.35f), Layer, 0.05f);
        _spawned.Add(mark.gameObject);
        mark.transform.DOScale(1.25f, 0.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        float elapsed = 0f;
        for (int i = 0; i < times.Length; i++)
        {
            float wait = times[i] - _echoWarnTime - elapsed;
            if (wait > 0f) yield return new WaitForSeconds(wait);
            Ripple(pos, 1.4f, _echoWarnTime, new Color(Aqua.r, Aqua.g, Aqua.b, 0.6f));
            SoundManager.Instance.PlaySFXPitch("SFX/Telegraph", 1.3f, 0.4f);
            yield return new WaitForSeconds(_echoWarnTime);
            elapsed = times[i];
            if (IsDead) break;
            RingBullets(pos, _echoBullets, _echoBulletSpeed, angle);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicBurst", 1.5f + 0.1f * i, 0.4f);
        }

        if (mark != null)
        {
            mark.transform.DOKill();
            Destroy(mark.gameObject);
        }
        _echoesRunning--;
    }

    // ── 반사 탄 ─────────────────────────────────────────────────
    // 표적을 향해 짧은 간격으로 쏜다. 탄은 화면 벽에 한 번 튕긴다
    IEnumerator PatternReflect()
    {
        FacePlayer();
        Punch(0.15f, 0.5f);
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, 0.5f);
        yield return new WaitForSeconds(0.5f);

        float speed = Enraged ? _reflectSpeedEnraged : _reflectSpeed;
        float t = 0f;
        while (t < _reflectDuration)
        {
            if (PlayerTF != null)
            {
                FacePlayer();
                Vector2 from = transform.position;
                Vector2 dir = ((Vector2)PlayerTF.position - from).normalized;
                var bullet = VFXManager.Instance.FireBullet(BulletId, from, dir * speed, 6f);
                if (bullet != null) bullet.SetBounce(_wallMin, _wallMax, _reflectBounces);
                SoundManager.Instance.PlaySFXPitch("SFX/BulletFire", Random.Range(1.1f, 1.3f), 0.4f);
            }
            yield return new WaitForSeconds(_reflectInterval);
            t += _reflectInterval;
        }
    }

    // ── 레이저 감옥 ─────────────────────────────────────────────
    // 맵 전체에 세로 레이저 → 가로 레이저를 격자로 쏜다
    IEnumerator PatternPrison()
    {
        FacePlayer();
        Punch(0.12f, 0.4f);
        float gap = Enraged ? _prisonGapEnraged : _prisonGap;

        var vertical = new List<(Vector2, Vector2)>();
        for (float x = _wallMin.x + Random.Range(0.3f, gap); x < _wallMax.x; x += gap)
            vertical.Add((new Vector2(x, _wallMin.y - 1f), new Vector2(x, _wallMax.y + 1f)));
        yield return FireLasers(vertical);

        var horizontal = new List<(Vector2, Vector2)>();
        for (float y = _wallMin.y + Random.Range(0.3f, gap); y < _wallMax.y; y += gap)
            horizontal.Add((new Vector2(_wallMin.x - 1f, y), new Vector2(_wallMax.x + 1f, y)));
        yield return FireLasers(horizontal);
    }

    IEnumerator FireLasers(List<(Vector2 a, Vector2 b)> lines)
    {
        // 경고: 가는 선이 깜빡인다
        var warns = new List<LineRenderer>();
        foreach (var (a, b) in lines) warns.Add(NewBeam("PrisonWarn", a, b, _prisonWidth * 0.3f, new Color(Aqua.r, Aqua.g, Aqua.b, 0.5f)));
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _prisonWarnTime);
        float t = 0f;
        while (t < _prisonWarnTime)
        {
            float w = _prisonWidth * (0.15f + 0.3f * Mathf.PingPong(t * 6f, 1f));
            foreach (var l in warns) if (l != null) l.widthMultiplier = w;
            t += Time.deltaTime;
            yield return null;
        }
        DestroyBeams(warns);

        // 발사
        var core = new List<LineRenderer>();
        var glow = new List<LineRenderer>();
        foreach (var (a, b) in lines)
        {
            glow.Add(NewBeam("PrisonGlow", a, b, _prisonWidth * 3f, new Color(Aqua.r, Aqua.g, Aqua.b, 0.45f)));
            core.Add(NewBeam("PrisonCore", a, b, _prisonWidth, Color.white));
        }
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserFire", 1.1f, 0.7f);
        IngameManager.Instance.ShakeCamera(0.1f, 0.06f);
        t = 0f;
        while (t < _prisonFireTime)
        {
            float flicker = 0.85f + 0.3f * Mathf.PingPong(t * 20f, 1f);
            for (int i = 0; i < lines.Count; i++)
            {
                if (core[i] != null) core[i].widthMultiplier = _prisonWidth * flicker;
                if (glow[i] != null) glow[i].widthMultiplier = _prisonWidth * 3f * flicker;
                EnemyFx.HurtAlongLine(lines[i].a, lines[i].b, _prisonWidth);
            }
            t += Time.deltaTime;
            yield return null;
        }
        DestroyBeams(core);
        DestroyBeams(glow);
    }

    // ── 비 ─────────────────────────────────────────────────────
    // 위쪽에 경고를 띄운 뒤, 비처럼 사선으로 떨어지며 점점 빨라지는 탄
    IEnumerator PatternRain()
    {
        FacePlayer();
        Punch(0.15f, 0.5f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 1.2f, 0.7f);

        Vector2 dir = new Vector2(_rainSlant, -1f).normalized;
        float width = _wallMax.x - _wallMin.x;
        var warns = new List<BulletTelegraph>();
        if (_attack != null)
        {
            warns.Add(_attack.ShowRect(new Vector2((_wallMin.x + _wallMax.x) * 0.5f, _wallMax.y - 0.4f), new Vector2(width, 0.8f)));
            for (int i = 0; i < 6; i++)
            {
                float x = _wallMin.x + width * (i + 0.5f) / 6f - _rainSlant * 2f;
                warns.Add(_attack.ShowLine(new Vector2(x, _wallMax.y), dir));
            }
        }
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _rainWarnTime);
        yield return new WaitForSeconds(_rainWarnTime);
        foreach (var w in warns) if (_attack != null) _attack.HideLine(w);

        float scale = Enraged ? _rainScaleEnraged : _rainScale;
        float height = _wallMax.y - _wallMin.y;
        float t = 0f, soundTimer = 0f;
        while (t < _rainDuration)
        {
            // 사선으로 떨어지므로 왼쪽 바깥에서도 시작한다
            float x = Random.Range(_wallMin.x - _rainSlant * height, _wallMax.x);
            var bullet = VFXManager.Instance.FireBullet(_rainBulletId, new Vector2(x, _wallMax.y + 0.6f), dir * _rainStartSpeed, 5f);
            if (bullet != null) bullet.SetAcceleration(dir * _rainAcceleration).SetScale(scale);

            soundTimer -= _rainInterval;
            if (soundTimer <= 0f)
            {
                soundTimer = 0.25f;
                SoundManager.Instance.PlaySFXPitch("SFX/BulletFire", Random.Range(1.5f, 1.8f), 0.15f);
            }
            yield return new WaitForSeconds(_rainInterval);
            t += _rainInterval;
        }
        yield return new WaitForSeconds(0.6f);
    }

    // ── 레이저 엄폐 (2페이즈) ───────────────────────────────────
    // 맵 곳곳에 조개가 솟고, 커다란 레이저를 모은다 → 표적을 천천히 따라가며 쏜다.
    // 레이저는 처음 닿는 조개에서 막히고, 조개는 정해진 시간만 버티다 깨진다 (다른 조개로 옮겨 숨어야 한다)
    class Cover
    {
        public SpriteRenderer sr;
        public Vector2 pos;
        public float hold;
        public bool broken;
    }

    IEnumerator PatternCover()
    {
        // 보스는 오른쪽 가운데로
        yield return MoveTo(new Vector2(_arenaMax.x - 0.5f, Random.Range(-1f, 1f)), 0.7f);
        ChooseTarget();
        var target = Target;
        FacePlayer();

        var covers = SpawnCovers();
        Vector2 Origin() => transform.position;
        Vector2 dir = target != null ? ((Vector2)target.transform.position - Origin()).normalized : Vector2.left;

        // 모으기: 조준선이 표적을 따라가고, 몸에 빛이 모인다
        var aim = NewBeam("CoverAim", Origin(), Origin() + dir * 30f, 0.05f, new Color(Aqua.r, Aqua.g, Aqua.b, 0.5f));
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _coverWarnTime);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 0.7f, 0.8f);
        float t = 0f, rippleTimer = 0f;
        while (t < _coverWarnTime)
        {
            if (target == null || !target.IsAlive) target = Target;
            if (target != null) dir = Turn(dir, (Vector2)target.transform.position - Origin(), _coverTurnSpeed * 2f);
            Vector2 end = BlockPoint(covers, Origin(), dir, out _);
            if (aim != null)
            {
                aim.SetPosition(0, Origin());
                aim.SetPosition(1, end);
                aim.widthMultiplier = 0.04f + 0.12f * (t / _coverWarnTime) * Mathf.PingPong(t * 8f, 1f);
            }
            rippleTimer -= Time.deltaTime;
            if (rippleTimer <= 0f)
            {
                rippleTimer = 0.45f;
                Punch(0.08f, 0.3f);
                Ripple(Origin(), 1.6f - 1f * (t / _coverWarnTime), 0.4f, new Color(1f, 1f, 1f, 0.7f));
            }
            t += Time.deltaTime;
            yield return null;
        }
        if (aim != null) Destroy(aim.gameObject);

        // 발사
        var glow = NewBeam("CoverGlow", Origin(), Origin(), _coverLaserWidth * 1.8f, new Color(Aqua.r, Aqua.g, Aqua.b, 0.5f));
        var core = NewBeam("CoverCore", Origin(), Origin(), _coverLaserWidth * 0.7f, Color.white);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserFire", 0.6f, 1f);
        IngameManager.Instance.ShakeCamera(0.2f, 0.15f);
        t = 0f;
        float sparkTimer = 0f;
        while (t < _coverLaserTime)
        {
            if (target == null || !target.IsAlive) target = Target;
            if (target != null)
            {
                dir = Turn(dir, (Vector2)target.transform.position - Origin(), _coverTurnSpeed);
                FaceTo(Origin() + dir);
            }

            Vector2 o = Origin();
            Vector2 end = BlockPoint(covers, o, dir, out var blocker);
            if (blocker != null) WearCover(blocker, Time.deltaTime);

            float flicker = 0.9f + 0.2f * Mathf.PingPong(t * 18f, 1f);
            SetBeam(core, o, end, _coverLaserWidth * 0.7f * flicker);
            SetBeam(glow, o, end, _coverLaserWidth * 1.8f * flicker);
            EnemyFx.HurtAlongLine(o, end, _coverLaserWidth);

            sparkTimer -= Time.deltaTime;
            if (sparkTimer <= 0f)
            {
                sparkTimer = 0.1f;
                VFXManager.Instance.Play("HitSpark", end);
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserTick", Random.Range(0.8f, 1f), 0.3f);
            }
            t += Time.deltaTime;
            yield return null;
        }

        // 가늘어지며 사라진다
        t = 0f;
        while (t < 0.25f)
        {
            float k = 1f - t / 0.25f;
            Vector2 end = BlockPoint(covers, Origin(), dir, out _);
            SetBeam(core, Origin(), end, _coverLaserWidth * 0.7f * k);
            SetBeam(glow, Origin(), end, _coverLaserWidth * 1.8f * k);
            t += Time.deltaTime;
            yield return null;
        }
        if (core != null) Destroy(core.gameObject);
        if (glow != null) Destroy(glow.gameObject);

        // 남은 조개는 가라앉듯 사라진다
        foreach (var c in covers)
        {
            if (c.broken || c.sr == null) continue;
            var go = c.sr.gameObject;
            c.sr.transform.DOScaleY(0f, 0.3f).SetEase(Ease.InBack);
            c.sr.DOFade(0f, 0.3f).OnComplete(() => { if (go != null) Destroy(go); });
        }
        yield return new WaitForSeconds(0.3f);
    }

    static Vector2 Turn(Vector2 dir, Vector2 want, float degPerSec)
    {
        if (want.sqrMagnitude < 0.0001f) return dir;
        float cur = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float goal = Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg;
        float a = Mathf.MoveTowardsAngle(cur, goal, degPerSec * Time.deltaTime) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    List<Cover> SpawnCovers()
    {
        var covers = new List<Cover>();
        var spots = new List<Vector2>();
        for (int tries = 0; tries < 200 && spots.Count < _coverCount; tries++)
        {
            var p = new Vector2(Random.Range(_arenaMin.x + 0.5f, transform.position.x - 3f), Random.Range(_arenaMin.y + 0.4f, _arenaMax.y - 0.4f));
            bool ok = true;
            foreach (var s in spots) if ((s - p).magnitude < _coverMinGap) { ok = false; break; }
            if (ok) spots.Add(p);
        }

        foreach (var p in spots)
        {
            var sr = MakeSprite("EchoShell", _shellSprite, p, 2);
            _spawned.Add(sr.gameObject);
            sr.transform.localScale = new Vector3(_coverScale, 0f, 1f);
            sr.transform.DOScaleY(_coverScale, 0.35f).SetEase(Ease.OutBack);
            if (_dropSprite != null) EnemyFx.Splash(p, 0.8f, _dropSprite, _rippleSprite, Mat, Layer, 5);
            covers.Add(new Cover { sr = sr, pos = p, hold = _coverHold });
        }
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 1.4f, 0.6f);
        return covers;
    }

    // 레이저가 처음 닿는 조개 앞에서 멈춘다 (없으면 화면 끝까지)
    Vector2 BlockPoint(List<Cover> covers, Vector2 origin, Vector2 dir, out Cover blocker)
    {
        blocker = null;
        float best = 40f;
        foreach (var c in covers)
        {
            if (c.broken) continue;
            Vector2 to = c.pos - origin;
            float along = Vector2.Dot(to, dir);
            if (along <= 0f) continue;
            float side = Mathf.Abs(to.x * dir.y - to.y * dir.x);
            if (side > _coverRadius) continue;
            float hit = along - Mathf.Sqrt(_coverRadius * _coverRadius - side * side);
            if (hit < best) { best = hit; blocker = c; }
        }
        return origin + dir * Mathf.Max(0f, best);
    }

    void WearCover(Cover c, float dt)
    {
        c.hold -= dt;
        if (c.sr != null)
        {
            // 버틸 시간이 줄수록 어두워지고 흔들린다
            float k = Mathf.Clamp01(c.hold / _coverHold);
            c.sr.color = Color.Lerp(new Color(0.55f, 0.4f, 0.5f), Color.white, k);
            c.sr.transform.position = c.pos + Random.insideUnitCircle * 0.04f * (1f - k);
        }
        if (c.hold > 0f) return;

        c.broken = true;
        if (c.sr != null)
        {
            EnemyFx.Shatter(c.pos, _shellSprite, Mat, Layer, new Color(1f, 0.85f, 0.9f), 6, 0.35f);
            _spawned.Remove(c.sr.gameObject);
            Destroy(c.sr.gameObject);
        }
        SoundManager.Instance.PlaySFXPitch("SFX/Player_SwordHit", 0.8f, 0.9f);
        IngameManager.Instance.ShakeCamera(0.12f, 0.1f);
    }

    // ── 비눗방울 (2페이즈) ──────────────────────────────────────
    // 아래에서 비눗방울이 느릿느릿 떠오르고, 님프는 맵을 천천히 돌아다니며 느린 간격으로 탄을 쏜다
    IEnumerator PatternBubbles()
    {
        Punch(0.15f, 0.5f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_MagicCast", 1.5f, 0.6f);
        var wander = StartCoroutine(Wander(_bubbleDuration));

        float t = 0f, bubbleTimer = 0f, shotTimer = _bubbleShotInterval * 0.5f;
        while (t < _bubbleDuration)
        {
            bubbleTimer -= Time.deltaTime;
            if (bubbleTimer <= 0f)
            {
                bubbleTimer = _bubbleInterval;
                float x = Random.Range(_wallMin.x + 0.3f, _wallMax.x - 0.3f);
                var v = new Vector2(Random.Range(-0.25f, 0.25f), Random.Range(_bubbleSpeedMin, _bubbleSpeedMax));
                var bubble = VFXManager.Instance.FireBullet(_bubbleBulletId, new Vector2(x, _wallMin.y - 0.7f), v, 14f);
                if (bubble != null) bubble.SetScale(Random.Range(_bubbleScaleMin, _bubbleScaleMax));
            }

            shotTimer -= Time.deltaTime;
            if (shotTimer <= 0f && PlayerTF != null)
            {
                shotTimer = _bubbleShotInterval;
                ChooseTarget();
                FacePlayer();
                Punch(0.08f, 0.3f);
                FireFan(transform.position, PlayerTF.position, _bubbleShotCount, _bubbleShotSpread, _bubbleShotSpeed);
                SoundManager.Instance.PlaySFXPitch("SFX/BulletFire", 1.2f, 0.5f);
            }
            t += Time.deltaTime;
            yield return null;
        }
        if (wander != null) StopCoroutine(wander);
        yield return MoveTo(_homePosition, 1f);
    }

    IEnumerator Wander(float duration)
    {
        float end = Time.time + duration - _bubbleWanderTime * 0.5f;
        while (Time.time < end && !IsDead)
            yield return MoveTo(PickSpot(3f, 2.5f), _bubbleWanderTime);
    }

    // ── 탄 · 선 ────────────────────────────────────────────────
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

    LineRenderer NewBeam(string name, Vector2 a, Vector2 b, float width, Color color)
    {
        var line = EnemyFx.Beam(name, width, color, Layer);
        line.SetPosition(0, a);
        line.SetPosition(1, b);
        _spawned.Add(line.gameObject);
        return line;
    }

    static void SetBeam(LineRenderer line, Vector2 a, Vector2 b, float width)
    {
        if (line == null) return;
        line.widthMultiplier = width;
        line.SetPosition(0, a);
        line.SetPosition(1, b);
    }

    static void DestroyBeams(List<LineRenderer> beams)
    {
        foreach (var b in beams) if (b != null) Destroy(b.gameObject);
        beams.Clear();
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
        _waterBreath?.Kill();
        EnemyFx.DestroyAll(_spawned);
        _water = null;
    }

    protected override void Die()
    {
        if (IsDead) return;
        HideWater();     // 물빛은 천천히 걷힌다
        Cleanup();       // 엄폐물·레이저가 남지 않게
        transform.DOKill();
        if (CharSprite != null)
        {
            CharSprite.transform.DOKill();
            CharSprite.DOKill();
            CharSprite.color = Color.white;
            CharSprite.transform.localScale = _spriteBaseScale;
        }
        base.Die();
    }

    void OnDestroy() => Cleanup();
}
