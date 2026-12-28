using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 3스테이지 최종보스: 두더지 광부 대장.
///
/// 그로기: 기믹을 수행하면 그로기 게이지(보스 HP바 아래)가 찬다. 가득 차면 일정 시간 쓰러져 공격하지 않고, 받는 피해가 늘어난다 (딜 타임).
///   - 다이너마이트 되받아치기: 떨어진 다이너마이트를 한 대 때리면 보스에게 날아가 터진다 (피해 없이 그로기만)
///   - 지지대 무너뜨리기 (2페이즈): 흘러오는 지지대를 부수면 레일 위로 쓰러지고, 보스 광차가 그 레일에 있으면 걸려 넘어진다
///
/// 1페이즈 (갱도 결투): 다이너마이트 투척 → 곡괭이 내려찍기 → 헤드램프 섬광
/// 2페이즈 (광차 추격, 체력 절반부터): 보스가 광차를 타고 왼쪽에서 쫓아온다. 배경이 흐르고 레일 3줄이 깔린다.
///   다이너마이트 투척 / 빈 광차 발사 / 헤드램프 섬광 / 낙석, 패턴 사이에 레일을 갈아탄다.
///   지지대는 따로 일정 시간마다 오른쪽에서 흘러온다.
/// </summary>
public class EnemyMoleMiner : EnemyController
{
    [Header("이동 범위")]
    [SerializeField] Vector2 _arenaMin = new Vector2(-8f, -4.3f);
    [SerializeField] Vector2 _arenaMax = new Vector2(8f, 4.3f);
    [SerializeField] Vector2 _homePosition = new Vector2(5f, 0f);

    [Header("그림")]
    [SerializeField] Sprite _cartSprite;      // 광차 (보스가 타는 것, 빈 광차도 같은 그림)
    [SerializeField] Sprite _dynamiteSprite;
    [SerializeField] Sprite _beamSprite;      // 갱도 지지대
    [SerializeField] Sprite _debrisSprite;    // 쓰러진 지지대
    [SerializeField] Sprite _railSprite;      // 레일 한 칸 (가로로 이어 붙인다)
    [SerializeField] Sprite _rockSprite;
    [SerializeField] Sprite _pebbleSprite;
    [SerializeField] Sprite _starSprite;

    [Header("그로기")]
    [SerializeField] float _groggyMax = 100f;
    [SerializeField] float _groggyTime = 6f;
    [Tooltip("그로기 동안 추가로 받는 피해 비율 (늘어난 만큼은 따로 숫자로 보여 준다)")]
    [SerializeField] float _groggyDamageBonus = 0.5f;
    [SerializeField] float _dynamiteGroggy = 11.2f;
    [SerializeField] float _dynamiteGroggyPhase2 = 11.2f;
    [SerializeField] float _beamCrashGroggy = 45f;

    [Header("다이너마이트")]
    [SerializeField] int _dynamiteCount = 3;
    [SerializeField] float _dynamiteFlight = 0.7f;
    [SerializeField] float _dynamiteFuse = 2.4f;
    [SerializeField] float _dynamiteRadius = 1.4f;
    [SerializeField] float _dynamiteHitRadius = 0.45f;
    [SerializeField] float _dynamiteReturnSpeed = 16f;
    [SerializeField] float _dynamiteScatter = 3f;

    [Header("1페이즈: 곡괭이 내려찍기")]
    [SerializeField] int _slamCount = 2;
    [SerializeField] float _slamDashTime = 0.45f;
    [SerializeField] float _slamReach = 1.6f;
    [SerializeField] float _slamWarnTime = 0.7f;
    [SerializeField] float _slamRadius = 1.8f;
    [SerializeField] int _slamBullets = 7;
    [SerializeField] float _slamSpread = 80f;
    [SerializeField] float _slamBulletSpeed = 7f;

    [Header("헤드램프 섬광")]
    [SerializeField] float _lampWarnTime = 0.8f;
    [SerializeField] float _lampDuration = 1.6f;
    [SerializeField] float _lampHalfAngle = 22f;
    [SerializeField] float _lampHalfAnglePhase2 = 34f;
    [SerializeField] float _lampFireInterval = 0.05f;
    [SerializeField] float _lampBulletSpeed = 7f;

    [Header("2페이즈: 광차 추격")]
    [SerializeField] float[] _lanes = { 2.6f, 0f, -2.6f };
    [Tooltip("보스 광차가 머무는 가로 위치 (왼쪽)")]
    [SerializeField] float _cartX = -6.5f;
    [Tooltip("땅(레일·지지대)이 흘러가는 속도")]
    [SerializeField] float _groundSpeed = 4f;
    [Tooltip("배경이 흐르는 정도 (0 = 평소, 1 = 노드 이동 때 최고 속도)")]
    [SerializeField] float _scrollBoost = 0.3f;
    [SerializeField] float _laneWarnTime = 0.5f;
    [SerializeField] float _laneSwitchTime = 0.45f;
    [Range(0f, 1f)] [SerializeField] float _laneSwitchChance = 0.6f;
    [SerializeField] float _cartContactRadius = 1.1f;
    [SerializeField] float _cartScale = 1.5f;

    [Header("2페이즈: 빈 광차")]
    [SerializeField] float _emptyCartWarnTime = 0.9f;
    [SerializeField] float _emptyCartSpeed = 15f;
    [SerializeField] float _emptyCartRadius = 0.9f;

    [Header("2페이즈: 지지대")]
    [SerializeField] float _beamInterval = 6f;
    [SerializeField] int _beamHp = 600;
    [SerializeField] float _beamScale = 1.6f;
    [SerializeField] float _beamHitRadius = 0.6f;
    [Range(0f, 1f)] [SerializeField] float _beamBossLaneChance = 0.6f;

    [Header("2페이즈: 낙석")]
    [SerializeField] int _rockWaves = 2;
    [SerializeField] int _rockCount = 6;
    [SerializeField] float _rockRadius = 0.8f;
    [SerializeField] float _rockWarnTime = 0.95f;

    const string PickSfx = "SFX/Gen_PickSlam";
    const string BoomSfx = "SFX/Gen_Dynamite";
    const string CartSfx = "SFX/Gen_CartRoll";
    const string GroggySfx = "SFX/Gen_GroggyBreak";

    static readonly Color Lamp = new Color(1f, 0.9f, 0.45f);
    static readonly Color Danger = new Color(1f, 0.45f, 0.25f);

    readonly List<GameObject> _spawned = new();          // 경고·빈 광차·돌 등 (그로기·페이즈 전환·사망 때 정리)
    protected override List<GameObject> SpawnedObjects => _spawned;
    readonly List<MinerDynamite> _dynamites = new();
    readonly List<MinerSupportBeam> _beams = new();
    readonly List<SpriteRenderer> _rails = new();
    readonly List<Transform> _stars = new();

    UIGroggyGauge _gauge;
    BackgroundScroller _scroller;
    SpriteRenderer _cart;
    Vector3 _spriteBaseScale;
    Tween _punch;
    Tween _wobble;
    float _groggyValue;
    bool _groggy;
    bool _phase2;
    bool _transitioning;
    bool _cartActive;     // 2페이즈 광차가 자리를 잡았는지 (닿으면 피해)
    int _lane = 1;
    int _patternIndex;
    float _beamTimer;
    float _railOffset;
    float _starAngle;

    // 배경보다 위, 플레이어보다 아래
    const int RailOrder = 0;
    const int WarnOrder = 1;

    // 화면 가로 절반 (경고를 화면 끝까지 그릴 때)
    static float ScreenHalfWidth => Camera.main != null && Camera.main.orthographic
        ? Camera.main.orthographicSize * Camera.main.aspect + 0.5f : 10.5f;

    int Layer => CharSprite != null ? CharSprite.sortingLayerID : 0;
    int Order => CharSprite != null ? CharSprite.sortingOrder : 0;
    Material Mat => CharSprite != null ? CharSprite.sharedMaterial : null;
    float GroundSpeedNow => _groggy ? _groundSpeed * 0.15f : _groundSpeed;

    /// <summary>페이즈 전환 중에는 맞아도 피해·숫자 없음</summary>
    public override bool IsDecoy => _transitioning;

    /// <summary>되받아친 다이너마이트가 날아갈 곳 (몸 가운데)</summary>
    public Vector2 DynamiteTarget => (Vector2)transform.position + Vector2.up * 0.3f;

    protected override void Awake()
    {
        base.Awake();
        InitEnemy(_totalHp);
        if (CharSprite != null) _spriteBaseScale = CharSprite.transform.localScale;
        _scroller = FindFirstObjectByType<BackgroundScroller>();
    }

    void Start() => StartCoroutine(Intro());

    IEnumerator Intro()
    {
        yield return StartCoroutine(EntranceFromRight(_homePosition));
        _gauge = UIGroggyGauge.Create();
        // 곡괭이를 바닥에 쾅
        Punch(0.18f, 0.5f);
        SoundManager.Instance.PlaySFXPitch(PickSfx, 0.8f, 1f);
        VFXManager.Instance.Play("GroundHitVFX", transform.position + Vector3.down * 0.8f);
        IngameManager.Instance.ShakeCamera(0.25f, 0.18f);
        yield return new WaitForSeconds(0.6f);
        yield return Phase1Loop();
    }

    // ── 1페이즈 ─────────────────────────────────────────────────
    IEnumerator Phase1Loop()
    {
        while (true)
        {
            _spawned.RemoveAll(g => g == null);
            ChooseTarget();
            switch (_patternIndex % 3)
            {
                case 0: yield return PatternDynamite(); break;
                case 1: yield return PatternSlam(); break;
                default: yield return PatternLamp(); break;
            }
            _patternIndex++;
            yield return new WaitForSeconds(0.8f);
            if (_patternIndex % 3 == 0)
                yield return MoveToPosition(new Vector2(Random.Range(3f, 6.5f), Random.Range(-2.5f, 2.5f)));
        }
    }

    // ── 2페이즈 ─────────────────────────────────────────────────
    IEnumerator Phase2Loop()
    {
        while (true)
        {
            _spawned.RemoveAll(g => g == null);
            ChooseTarget();
            switch (_patternIndex % 4)
            {
                case 0: yield return PatternDynamite(); break;
                case 1: yield return PatternEmptyCarts(); break;
                case 2: yield return PatternLamp(); break;
                default: yield return PatternRocks(); break;
            }
            _patternIndex++;
            yield return new WaitForSeconds(0.6f);
            if (Random.value < _laneSwitchChance)
            {
                int to = (_lane + Random.Range(1, _lanes.Length)) % _lanes.Length;
                yield return SwitchLane(to);
            }
        }
    }

    void Update()
    {
        if (IsFrozen) return;
        UpdateStars();
        if (!_phase2) return;

        // 레일이 흘러간다
        _railOffset -= GroundSpeedNow * Time.deltaTime;
        float tile = _railSprite != null ? _railSprite.bounds.size.x : 1f;
        _railOffset = Mathf.Repeat(_railOffset, tile);
        foreach (var r in _rails) if (r != null) r.transform.position = new Vector3(_railOffset - tile, r.transform.position.y, 0f);

        // 보스 광차에 닿으면 피해
        if (_cartActive && !_transitioning && !_groggy && !IsDead)
            EnemyFx.HurtPlayers((Vector2)transform.position + Vector2.down * 0.3f, _cartContactRadius);

        // 지지대가 흘러온다
        if (!_groggy && !_transitioning && !IsDead)
        {
            _beamTimer -= Time.deltaTime;
            if (_beamTimer <= 0f)
            {
                _beamTimer = _beamInterval;
                SpawnBeam();
            }
        }
        MoveBeams();
    }

    void Punch(float amount, float time)
    {
        if (CharSprite == null) return;
        _punch?.Kill(true);
        CharSprite.transform.localScale = _spriteBaseScale;
        _punch = CharSprite.transform.DOPunchScale(new Vector3(-_spriteBaseScale.x * amount, _spriteBaseScale.y * amount, 0f), time, 2, 0.5f);
        IngameManager.Instance.Flash(CharSprite, 0.06f);
    }

    // ── 피해 · 페이즈 ───────────────────────────────────────────
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || _transitioning) return;

        // 그로기 중에는 더 아프다 (늘어난 만큼을 주황 숫자로 따로)
        if (_groggy && damage > 0 && _groggyDamageBonus > 0f)
        {
            int bonus = Mathf.RoundToInt(damage * _groggyDamageBonus);
            if (bonus > 0)
            {
                damage += bonus;
                if (DamageTextManager.Instance != null)
                    DamageTextManager.Instance.ShowColored(bonus, new Color(1f, 0.75f, 0.25f), 0.8f, transform.position + Vector3.up * 0.4f, prefix: "+");
            }
        }
        base.DamageTaken(damage, source);

        if (!_phase2 && !IsDead && _nowHp <= Phase2Hp)
            BeginPhase2();
    }

    int Phase2Hp => Mathf.CeilToInt(_totalHp * 0.5f);

    // 1페이즈에서는 체력 절반 아래로 내려가지 않는다 (남는 피해는 버린다)
    protected override int ClampHp(int hp) => _phase2 ? Mathf.Max(hp, 0) : Mathf.Max(hp, Phase2Hp);

    // ── 그로기 ─────────────────────────────────────────────────
    void AddGroggy(float amount)
    {
        if (_groggy || _transitioning || IsDead) return;
        _groggyValue = Mathf.Min(_groggyMax, _groggyValue + amount);
        if (_gauge != null) _gauge.SetValue(_groggyValue / _groggyMax);
        if (_groggyValue >= _groggyMax)
        {
            // 하던 패턴을 모두 멈추고 쓰러진다
            StopAllCoroutines();
            if (_attack != null) _attack.ClearAll();
            ClearPatternObjects();
            StartCoroutine(GroggyRoutine());
        }
    }

    IEnumerator GroggyRoutine()
    {
        _groggy = true;
        if (_gauge != null) _gauge.PlayGroggy(_groggyTime);
        SoundManager.Instance.PlaySFX(GroggySfx);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Dizzy", 0.9f, 0.8f);
        IngameManager.Instance.ShakeCamera(0.3f, 0.25f);
        VFXManager.Instance.Play("PowerBurstVFX", transform.position);
        EnemyFx.Shatter(transform.position, _pebbleSprite, Mat, Layer, Color.white, 10, 1.2f);
        if (_phase2 && _scroller != null) _scroller.BoostTo(_scrollBoost * 0.15f, 0.6f); // 광차가 멈춰 선다

        // 털썩 주저앉아 별이 돈다
        transform.DOKill();
        Vector3 home = transform.position;
        transform.DOMoveY(home.y - 0.4f, 0.4f).SetEase(Ease.OutBounce);
        ShowStars(3);
        if (CharSprite != null)
        {
            CharSprite.DOColor(new Color(0.85f, 0.8f, 0.75f), 0.3f);
            _wobble = CharSprite.transform.DOLocalRotate(new Vector3(0f, 0f, 8f), 0.4f).From(new Vector3(0f, 0f, -8f))
                                          .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }

        yield return new WaitForSeconds(_groggyTime);

        EndGroggyVisuals();
        transform.DOMoveY(home.y, 0.3f).SetEase(Ease.OutQuad);
        Punch(0.2f, 0.4f);
        SoundManager.Instance.PlaySFXPitch(PickSfx, 1.1f, 0.6f);
        if (_phase2 && _scroller != null) _scroller.BoostTo(_scrollBoost, 0.8f);
        yield return new WaitForSeconds(0.6f);

        if (_phase2) yield return Phase2Loop();
        else yield return Phase1Loop();
    }

    void EndGroggyVisuals()
    {
        _groggy = false;
        _groggyValue = 0f;
        if (_gauge != null) _gauge.EndGroggy();
        HideStars();
        _wobble?.Kill();
        if (CharSprite != null)
        {
            CharSprite.transform.localRotation = Quaternion.identity;
            CharSprite.DOColor(Color.white, 0.2f);
        }
    }

    /// <summary>되받아친 다이너마이트가 보스에게 닿았을 때 (MinerDynamite가 부른다)</summary>
    public void OnDynamiteReturned(MinerDynamite dynamite)
    {
        _dynamites.Remove(dynamite);
        Vector2 at = DynamiteTarget;
        VFXManager.Instance.Play("ExplosionVFX", at);
        SoundManager.Instance.PlaySFXPitch(BoomSfx, 0.9f, 1f);
        IngameManager.Instance.ShakeCamera(0.2f, 0.2f);
        if (IsDead || _transitioning) return;
        Punch(0.3f, 0.35f);
        AddGroggy(_phase2 ? _dynamiteGroggyPhase2 : _dynamiteGroggy);
    }

    // ── 다이너마이트 투척 ───────────────────────────────────────
    IEnumerator PatternDynamite()
    {
        FacePlayer();
        Punch(0.15f, 0.4f);
        yield return new WaitForSeconds(0.3f);

        for (int i = 0; i < _dynamiteCount; i++)
        {
            if (i > 0) ChooseTarget();
            Vector2 center = PlayerTF != null ? (Vector2)PlayerTF.position : Vector2.zero;
            Vector2 p = i == 0 ? center : center + Random.insideUnitCircle * _dynamiteScatter;
            float minX = _phase2 ? _cartX + 2.5f : _arenaMin.x + 0.5f;
            p.x = Mathf.Clamp(p.x, minX, _arenaMax.x - 0.5f);
            p.y = Mathf.Clamp(p.y, _arenaMin.y + 0.5f, _arenaMax.y - 0.5f);
            ThrowDynamite(p);
            SoundManager.Instance.PlaySFXPitch("SFX/Player_Dash", 1.3f, 0.5f);
            yield return new WaitForSeconds(0.18f);
        }
        yield return new WaitForSeconds(0.6f);
    }

    void ThrowDynamite(Vector2 to)
    {
        var d = EnemyFx.SpawnHittable<MinerDynamite>("Dynamite", _dynamiteSprite, Mat, Layer, Order + 2,
                                                       (Vector2)transform.position + Vector2.up * 0.6f, _dynamiteHitRadius, 2f);
        d.Init(this, _dynamiteRadius, _dynamiteReturnSpeed);
        d.Throw(to, _dynamiteFlight, _dynamiteFuse);
        _dynamites.Add(d);
    }

    // ── 곡괭이 내려찍기 (1페이즈) ───────────────────────────────
    IEnumerator PatternSlam()
    {
        for (int n = 0; n < _slamCount; n++)
        {
            ChooseTarget();
            if (PlayerTF == null) yield break;
            FacePlayer();
            Vector2 from = transform.position;
            Vector2 target = PlayerTF.position;
            Vector2 dir = (target - from).sqrMagnitude > 0.01f ? (target - from).normalized : Vector2.left;

            // 성큼 다가간다
            Vector2 to = target - dir * _slamReach;
            to.x = Mathf.Clamp(to.x, _arenaMin.x + 1f, _arenaMax.x - 1f);
            to.y = Mathf.Clamp(to.y, _arenaMin.y + 1f, _arenaMax.y - 1f);
            transform.DOKill();
            transform.DOMove(to, _slamDashTime).SetEase(Ease.OutQuad);
            yield return new WaitForSeconds(_slamDashTime);

            // 곡괭이를 치켜든다
            Vector2 at = (Vector2)transform.position + dir * _slamReach;
            _spawned.Add(EnemyFx.WarnCircle(at, _slamRadius, Danger, Layer, _slamWarnTime));
            SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _slamWarnTime);
            if (CharSprite != null)
                CharSprite.transform.DOLocalRotate(new Vector3(0f, 0f, CharSprite.flipX ? -14f : 14f), _slamWarnTime * 0.8f).SetEase(Ease.OutQuad);
            yield return new WaitForSeconds(_slamWarnTime);

            // 쾅! 바닥이 갈라지며 돌 조각이 튄다
            if (CharSprite != null)
            {
                CharSprite.transform.DOKill();
                CharSprite.transform.localRotation = Quaternion.identity;
            }
            Punch(0.25f, 0.3f);
            EnemyFx.HurtPlayers(at, _slamRadius);
            FireFan(at, at + dir, _slamBullets, _slamSpread, _slamBulletSpeed);
            FireFan(at, at + dir, _slamBullets - 1, _slamSpread * 0.8f, _slamBulletSpeed * 0.6f);
            VFXManager.Instance.Play("GroundHitVFX", at);
            EnemyFx.Shatter(at, _pebbleSprite, Mat, Layer, Color.white, 9, 1.2f);
            SoundManager.Instance.PlaySFX(PickSfx);
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_RockCrash", 0.9f, 0.6f);
            IngameManager.Instance.ShakeCamera(0.2f, 0.2f);
            yield return new WaitForSeconds(0.55f);
        }
    }

    // ── 헤드램프 섬광 ───────────────────────────────────────────
    // 표적 쪽으로 부채꼴 빛을 비춘 뒤 그 안으로 광석 탄을 쏟아낸다
    IEnumerator PatternLamp()
    {
        FacePlayer();
        Vector2 from = (Vector2)transform.position + Vector2.up * 0.6f;
        Vector2 aim = PlayerTF != null ? ((Vector2)PlayerTF.position - from).normalized : (_phase2 ? Vector2.right : Vector2.left);
        if (aim.sqrMagnitude < 0.01f) aim = Vector2.left;
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        float halfAngle = _phase2 ? _lampHalfAnglePhase2 : _lampHalfAngle;

        var edges = new List<LineRenderer>();
        for (int s = -1; s <= 1; s += 2)
        {
            float a = (baseAngle + s * halfAngle) * Mathf.Deg2Rad;
            var line = EnemyFx.Beam("LampEdge", 0.07f, new Color(Lamp.r, Lamp.g, Lamp.b, 0.4f), Layer, WarnOrder);
            line.SetPosition(0, from);
            line.SetPosition(1, from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 16f);
            _spawned.Add(line.gameObject);
            edges.Add(line);
        }
        VFXManager.Instance.PlayAttached("ChargeGlow", transform, Vector3.up * 0.6f);
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _lampWarnTime);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserCharge", 1.2f, 0.6f);

        float t = 0f;
        while (t < _lampWarnTime)
        {
            float alpha = 0.3f + 0.4f * Mathf.PingPong(t * 8f, 1f);
            foreach (var e in edges) if (e != null) e.startColor = e.endColor = new Color(Lamp.r, Lamp.g, Lamp.b, alpha);
            t += Time.deltaTime;
            yield return null;
        }

        Punch(0.12f, 0.3f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserFire", 1.3f, 0.6f);
        t = 0f;
        float fireTimer = 0f, sfxTimer = 0f;
        while (t < _lampDuration)
        {
            from = (Vector2)transform.position + Vector2.up * 0.6f;
            fireTimer -= Time.deltaTime;
            while (fireTimer <= 0f)
            {
                fireTimer += _lampFireInterval;
                float a = (baseAngle + Random.Range(-halfAngle, halfAngle)) * Mathf.Deg2Rad;
                VFXManager.Instance.FireBullet(BulletId, from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * _lampBulletSpeed * Random.Range(0.8f, 1.15f));
            }
            sfxTimer -= Time.deltaTime;
            if (sfxTimer <= 0f) { sfxTimer = 0.15f; SoundManager.Instance.PlaySFXPitch("SFX/BulletFire", 1.4f, 0.35f); }
            t += Time.deltaTime;
            yield return null;
        }
        foreach (var e in edges) if (e != null) Destroy(e.gameObject);
        yield return new WaitForSeconds(0.3f);
    }

    // ── 1페이즈 → 2페이즈 ───────────────────────────────────────
    void BeginPhase2()
    {
        if (_transitioning || _phase2) return;
        _transitioning = true;
        RegisterDecoy(true);
        StopAllCoroutines();
        if (_attack != null) _attack.ClearAll();
        ClearPatternObjects();
        if (_groggy) EndGroggyVisuals();
        else { _groggyValue = 0f; if (_gauge != null) _gauge.SetValue(0f); }
        StartCoroutine(Phase2Transition());
    }

    IEnumerator Phase2Transition()
    {
        // 화가 나서 곡괭이로 천장을 내려치고 오른쪽으로 달아난다
        transform.DOKill();
        if (CharSprite != null) { CharSprite.transform.DOKill(); CharSprite.transform.localRotation = Quaternion.identity; }
        Punch(0.3f, 0.6f);
        SoundManager.Instance.PlaySFX("SFX/PhaseChange");
        IngameManager.Instance.ShakeCamera(0.6f, 0.3f);
        for (int i = 0; i < 6; i++)
        {
            var p = new Vector2(Random.Range(_arenaMin.x, _arenaMax.x), Random.Range(_arenaMin.y, _arenaMax.y));
            StartCoroutine(RockFall(p, _rockWarnTime + 0.15f * i));
        }
        yield return new WaitForSeconds(0.7f);

        FaceTo((Vector2)transform.position + Vector2.right);
        transform.DOJump(new Vector2(_arenaMax.x + 5f, transform.position.y), 1.5f, 1, 0.8f).SetEase(Ease.InQuad);
        SoundManager.Instance.PlaySFXPitch("SFX/Player_Dash", 0.8f, 0.8f);
        yield return new WaitForSeconds(0.8f);

        // 배경이 흐르기 시작하고 레일이 깔린다
        if (_scroller != null) _scroller.BoostTo(_scrollBoost, 1.2f);
        CreateRails();
        _phase2 = true; // 레일이 흐르기 시작 (광차는 아직)
        yield return new WaitForSeconds(1f);

        // 광차를 타고 왼쪽에서 쫓아온다
        _lane = 1;
        float y = _lanes[_lane];
        ShowCart(true);
        transform.position = new Vector2(_arenaMin.x - 6f, y);
        FaceTo(transform.position + Vector3.right);
        var warn = LaneWarn(_lane, -ScreenHalfWidth, _cartX + 2.5f, 1f);
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, 1f);
        yield return new WaitForSeconds(1f);
        if (warn != null) Destroy(warn);

        SoundManager.Instance.PlaySFX(CartSfx);
        transform.DOMove(new Vector2(_cartX, y), 0.8f).SetEase(Ease.OutCubic);
        yield return new WaitForSeconds(0.8f);
        Punch(0.2f, 0.4f);
        IngameManager.Instance.ShakeCamera(0.2f, 0.15f);

        _cartActive = true;
        _transitioning = false;
        RegisterDecoy(false);
        _beamTimer = 2.5f;
        _patternIndex = 0;
        yield return new WaitForSeconds(0.5f);
        yield return Phase2Loop();
    }

    void CreateRails()
    {
        if (_railSprite == null) return;
        float tile = _railSprite.bounds.size.x;
        float width = (_arenaMax.x - _arenaMin.x) + 8f + tile * 2f;
        foreach (float y in _lanes)
        {
            var sr = MakeSprite("Rail", _railSprite, new Vector2(0f, y - 0.5f), RailOrder);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(width, _railSprite.bounds.size.y);
            sr.color = new Color(1f, 1f, 1f, 0f);
            sr.DOFade(1f, 0.6f);
            _rails.Add(sr);
        }
    }

    void ShowCart(bool on)
    {
        if (_cart == null && _cartSprite != null && on)
        {
            _cart = MakeSprite("MineCart", _cartSprite, transform.position, Order + 1);
            _cart.transform.SetParent(transform, false);
            _cart.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            _cart.transform.localScale = Vector3.one * _cartScale;
        }
        if (_cart != null) _cart.gameObject.SetActive(on);
    }

    // 레일 한 줄을 붉게 칠해 경고한다 (x 범위만)
    GameObject LaneWarn(int lane, float fromX, float toX, float time)
    {
        float y = _lanes[lane];
        var band = EnemyFx.Beam("LaneWarn", 1.6f, new Color(Danger.r, Danger.g, Danger.b, 0.15f), Layer, WarnOrder);
        band.SetPosition(0, new Vector2(fromX, y));
        band.SetPosition(1, new Vector2(toX, y));
        _spawned.Add(band.gameObject);
        DOTween.To(() => 0.15f, a => { if (band != null) band.startColor = band.endColor = new Color(Danger.r, Danger.g, Danger.b, a); }, 0.4f, time / 4f)
               .SetLoops(4, LoopType.Yoyo).SetTarget(band.gameObject);
        return band.gameObject;
    }

    IEnumerator SwitchLane(int to)
    {
        if (to == _lane) yield break;
        var warn = LaneWarn(to, _cartX - 1.5f, _cartX + 1.5f, _laneWarnTime);
        VFXManager.Instance.Play("HitSpark", transform.position + Vector3.down * 0.6f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_ChargeStep", 0.8f, 0.6f);
        yield return new WaitForSeconds(_laneWarnTime);
        if (warn != null) Destroy(warn);

        _lane = to;
        transform.DOKill();
        transform.DOJump(new Vector2(_cartX, _lanes[to]), 0.6f, 1, _laneSwitchTime).SetEase(Ease.Linear);
        SoundManager.Instance.PlaySFXPitch(CartSfx, 1.2f, 0.6f);
        yield return new WaitForSeconds(_laneSwitchTime);
        VFXManager.Instance.Play("DashDustVFX", transform.position + Vector3.down * 0.8f);
    }

    // ── 빈 광차 발사 (2페이즈) ──────────────────────────────────
    // 레일 두 줄로 빈 광차를 밀어 보낸다 (한 줄은 비워 둔다)
    IEnumerator PatternEmptyCarts()
    {
        int safe = Random.Range(0, _lanes.Length);
        var lanes = new List<int>();
        for (int i = 0; i < _lanes.Length; i++) if (i != safe) lanes.Add(i);

        var warns = new List<GameObject>();
        foreach (int l in lanes) warns.Add(LaneWarn(l, -ScreenHalfWidth, ScreenHalfWidth, _emptyCartWarnTime));
        SoundManager.Instance.PlaySFX("SFX/Telegraph", SoundManager.Instance.SFXVolume, _emptyCartWarnTime);
        Punch(0.15f, _emptyCartWarnTime);
        yield return new WaitForSeconds(_emptyCartWarnTime);
        foreach (var w in warns) if (w != null) Destroy(w);

        SoundManager.Instance.PlaySFX(CartSfx);
        foreach (int l in lanes) StartCoroutine(EmptyCartRun(l));
        yield return new WaitForSeconds((_arenaMax.x - _arenaMin.x + 8f) / _emptyCartSpeed);
    }

    IEnumerator EmptyCartRun(int lane)
    {
        float y = _lanes[lane];
        var cart = MakeSprite("EmptyCart", _cartSprite, new Vector2(_arenaMin.x - 3f, y - 0.4f), Order + 2);
        cart.transform.localScale = Vector3.one * _cartScale;
        cart.color = new Color(0.8f, 0.75f, 0.7f);
        _spawned.Add(cart.gameObject);
        float dustTimer = 0f;
        while (cart != null && cart.transform.position.x < _arenaMax.x + 3f)
        {
            Vector2 p = (Vector2)cart.transform.position + Vector2.right * _emptyCartSpeed * Time.deltaTime;
            cart.transform.position = p;
            cart.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 40f) * 3f); // 덜컹덜컹
            EnemyFx.HurtPlayers(p + Vector2.up * 0.3f, _emptyCartRadius);
            dustTimer -= Time.deltaTime;
            if (dustTimer <= 0f) { dustTimer = 0.08f; VFXManager.Instance.Play("HitSpark", p + new Vector2(-0.6f, -0.4f)); }
            yield return null;
        }
        if (cart != null) Destroy(cart.gameObject);
    }

    // ── 낙석 (2페이즈) ──────────────────────────────────────────
    IEnumerator PatternRocks()
    {
        Punch(0.2f, 0.4f);
        SoundManager.Instance.PlaySFX("SFX/Gen_Quake");
        IngameManager.Instance.ShakeCamera(0.35f, 0.2f);
        for (int w = 0; w < _rockWaves; w++)
        {
            ChooseTarget();
            for (int k = 0; k < _rockCount; k++)
            {
                Vector2 p = k == 0 && PlayerTF != null
                    ? (Vector2)PlayerTF.position
                    : new Vector2(Random.Range(_cartX + 2.5f, _arenaMax.x), Random.Range(_arenaMin.y, _arenaMax.y));
                StartCoroutine(RockFall(p, _rockWarnTime));
            }
            yield return new WaitForSeconds(0.6f);
        }
        yield return new WaitForSeconds(_rockWarnTime);
    }

    IEnumerator RockFall(Vector2 p, float warnTime)
    {
        p.x = Mathf.Clamp(p.x, _arenaMin.x - 1f, _arenaMax.x + 1f); // 플레이어는 보스 이동 범위보다 바깥까지 갈 수 있다
        p.y = Mathf.Clamp(p.y, _arenaMin.y - 0.7f, _arenaMax.y + 0.7f);
        _spawned.Add(EnemyFx.WarnCircle(p, _rockRadius, Danger, Layer, warnTime));

        var rock = MakeSprite("FallingRock", _rockSprite, p + Vector2.up * 9f, Order + 4);
        rock.transform.localScale = Vector3.one * Random.Range(1.8f, 2.3f);
        _spawned.Add(rock.gameObject);
        float fall = Mathf.Min(0.3f, warnTime);
        rock.transform.DOMove(p + Vector2.up * 0.2f, fall).SetDelay(warnTime - fall).SetEase(Ease.InQuad);
        yield return new WaitForSeconds(warnTime);

        if (rock != null) Destroy(rock.gameObject);
        if (IsDead) yield break;
        EnemyFx.HurtPlayers(p, _rockRadius);
        EnemyFx.Shatter(p, _pebbleSprite, Mat, Layer, Color.white, 7, 1.1f);
        VFXManager.Instance.Play("DashDustVFX", p);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_RockCrash", Random.Range(0.95f, 1.2f), 0.55f);
    }

    // ── 지지대 (2페이즈) ────────────────────────────────────────
    void SpawnBeam()
    {
        if (_beamSprite == null) return;
        int lane = Random.value < _beamBossLaneChance ? _lane : Random.Range(0, _lanes.Length);
        var beam = EnemyFx.SpawnHittable<MinerSupportBeam>("SupportBeam", _beamSprite, Mat, Layer, Order - 1,
                                                             new Vector2(_arenaMax.x + 1.5f, _lanes[lane] + 0.4f), _beamHitRadius, _beamScale);
        beam.Init(this, _beamHp, lane, _debrisSprite);
        _beams.Add(beam);
        _spawned.Add(beam.gameObject);
    }

    // 지지대·잔해를 땅과 함께 흘려보내고, 보스 광차가 잔해에 걸렸는지 본다
    void MoveBeams()
    {
        for (int i = _beams.Count - 1; i >= 0; i--)
        {
            var b = _beams[i];
            if (b == null) { _beams.RemoveAt(i); continue; }
            b.transform.position += Vector3.left * GroundSpeedNow * Time.deltaTime;

            if (b.Broken && !b.Used && b.Lane == _lane && _cartActive && !_transitioning
                && b.transform.position.x <= transform.position.x + 1.2f && b.transform.position.x >= transform.position.x - 1f)
            {
                b.Used = true;
                BeamCrash(b);
            }

            if (b.transform.position.x < _arenaMin.x - 4f)
            {
                _beams.RemoveAt(i);
                Destroy(b.gameObject);
            }
        }
    }

    /// <summary>지지대가 부서져 레일 위로 쓰러졌을 때 (MinerSupportBeam이 부른다)</summary>
    public void OnBeamBroken(MinerSupportBeam beam)
    {
        VFXManager.Instance.Play("GroundHitVFX", beam.transform.position);
        EnemyFx.Shatter(beam.transform.position, _pebbleSprite, Mat, Layer, new Color(0.9f, 0.75f, 0.55f), 8, 1.1f);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_WallBonk", 1.2f, 0.7f);
        IngameManager.Instance.ShakeCamera(0.1f, 0.1f);
    }

    // 광차가 쓰러진 지지대에 걸렸다
    void BeamCrash(MinerSupportBeam beam)
    {
        Vector2 at = beam.transform.position;
        EnemyFx.Shatter(at, _pebbleSprite, Mat, Layer, new Color(0.9f, 0.75f, 0.55f), 12, 1.3f);
        VFXManager.Instance.Play("GroundHitVFX", at);
        SoundManager.Instance.PlaySFX("SFX/Gen_WallBonk");
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_RockCrash", 0.85f, 0.8f);
        IngameManager.Instance.ShakeCamera(0.3f, 0.25f);
        Punch(0.3f, 0.4f);
        if (!_groggy)
        {
            transform.DOKill();
            transform.DOJump(transform.position, 0.8f, 1, 0.35f);
        }
        beam.transform.DOKill();
        beam.gameObject.SetActive(false);
        AddGroggy(_beamCrashGroggy);
    }

    // ── 어지러움 별 ─────────────────────────────────────────────
    void ShowStars(int count)
    {
        HideStars();
        if (_starSprite == null) return;
        for (int i = 0; i < count; i++)
        {
            var sr = MakeSprite("GroggyStar", _starSprite, transform.position, Order + 3);
            sr.transform.SetParent(transform, true);
            _stars.Add(sr.transform);
        }
    }

    void HideStars()
    {
        foreach (var s in _stars) if (s != null) Destroy(s.gameObject);
        _stars.Clear();
    }

    void UpdateStars()
    {
        if (_stars.Count == 0) return;
        _starAngle += Time.deltaTime * 260f;
        for (int i = 0; i < _stars.Count; i++)
        {
            if (_stars[i] == null) continue;
            float a = (_starAngle + 360f / _stars.Count * i) * Mathf.Deg2Rad;
            _stars[i].localPosition = new Vector3(Mathf.Cos(a) * 0.65f, 1.25f + Mathf.Sin(a) * 0.15f, 0f);
            _stars[i].localScale = Vector3.one * (1.3f + 0.3f * Mathf.Sin(a));
        }
    }

    // ── 탄 ─────────────────────────────────────────────────────
    string BulletId => _attack != null ? _attack.BulletId : "VFX/TestBullet";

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
    // 패턴에서 만든 것과 다이너마이트를 지운다 (레일·지지대는 남긴다)
    void ClearPatternObjects()
    {
        foreach (var d in _dynamites) if (d != null) d.Defuse();
        _dynamites.Clear();
        for (int i = _spawned.Count - 1; i >= 0; i--)
        {
            var go = _spawned[i];
            if (go == null) { _spawned.RemoveAt(i); continue; }
            if (go.TryGetComponent(out MinerSupportBeam _)) continue;
            DOTween.Kill(go); DOTween.Kill(go.transform);
            go.SetActive(false);
            Destroy(go);
            _spawned.RemoveAt(i);
        }
    }

    void Cleanup()
    {
        HideStars();
        foreach (var d in _dynamites) if (d != null) d.Defuse();
        _dynamites.Clear();
        _beams.Clear();
        EnemyFx.DestroyAll(_spawned);
        foreach (var r in _rails) if (r != null) { r.DOKill(); Destroy(r.gameObject); }
        _rails.Clear();
        if (_gauge != null) { _gauge.Remove(); _gauge = null; }
        if (_scroller != null && _phase2) _scroller.BoostTo(0f, 1f);
    }

    protected override void Die()
    {
        if (IsDead) return;
        Cleanup(); // 다이너마이트·지지대가 남아 있으면 "다른 적이 남았다"로 보이므로 먼저 지운다
        _wobble?.Kill();
        _groggy = false;
        _cartActive = false;
        RegisterDecoy(false);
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
