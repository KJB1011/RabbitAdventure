using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 총잡이의 손맛 이펙트 (탄피·불티·연기·잔상·고리). 판정과 피해는 RabbitGunnerSkills가 맡고, 여기는 보이는 것만 맡는다.
/// 총은 아주 자주 쏘므로, 파티클 시스템을 종류마다 하나씩만 만들어 두고 필요한 만큼 뿌린다(Emit).
/// </summary>
public class GunnerFx : MonoBehaviour
{
    const int CasingOrder = 8, SmokeOrder = 8, GlowOrder = 9, SparkOrder = 10; // 몸(5)·총(6, 7)보다 위
    const int GroundOrder = 4; // 몸 뒤

    static readonly Color Brass = new Color(0.95f, 0.75f, 0.35f);
    static readonly Color Steel = new Color(0.3f, 0.3f, 0.38f);

    PlayerController _player;
    Material _material;
    Material _softMaterial;   // 둥글고 부드러운 입자용 (연기·빛)
    int _layer;
    ParticleSystem _sparks, _casings, _smoke, _glow;
    LineRenderer _timeRing, _aimLine;
    Coroutine _barrelSmoke;
    readonly List<GameObject> _worldTemp = new(); // 플레이어를 따라가지 않는 고리·잔상 (플레이어가 사라지면 함께 지운다)

    public void Init(PlayerController player, Material material)
    {
        _player = player;
        _material = material;
        _layer = player.CharSprite != null ? player.CharSprite.sortingLayerID : 0;
        _softMaterial = new Material(material) { mainTexture = SoftCircle() };

        _sparks = MakeSystem("Sparks", _material, SparkOrder, 0f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        var limit = _sparks.limitVelocityOverLifetime; // 빠르게 튀어 나갔다가 금방 느려진다
        limit.enabled = true;
        limit.limit = 1.5f;
        limit.dampen = 0.12f;
        var stretch = _sparks.GetComponent<ParticleSystemRenderer>();
        stretch.renderMode = ParticleSystemRenderMode.Stretch;
        stretch.lengthScale = 1.5f;
        stretch.velocityScale = 0.06f;

        _casings = MakeSystem("Casings", _material, CasingOrder, 2.4f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
        var main = _casings.main;
        main.startSize3D = true; // 길쭉한 탄피 모양

        _smoke = MakeSystem("Smoke", _softMaterial, SmokeOrder, -0.08f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.3f)); // 퍼지며 떠오른다
        FadeOut(_smoke);
        _glow = MakeSystem("Glow", _softMaterial, GlowOrder, 0f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.3f));
        FadeOut(_glow);
    }

    void OnDestroy()
    {
        if (_softMaterial != null) Destroy(_softMaterial);
        foreach (var go in _worldTemp) if (go != null) Destroy(go);
    }

    void RemoveTemp(GameObject go)
    {
        _worldTemp.Remove(go);
        if (go != null) Destroy(go);
    }

    // ── 뿌리기 ───────────────────────────────────────────────

    /// <summary>dir 쪽으로 좌우 spread도 안에서 불티가 튄다 (180이면 사방)</summary>
    public void Sparks(Vector2 pos, Vector2 dir, float spread, int count, float speed, Color color)
    {
        for (int i = 0; i < count; i++)
            Spark(pos, dir, spread, speed, Color.Lerp(color, Color.white, Random.value * 0.7f));
    }

    /// <summary>Sparks와 같지만 하나하나 다른 무지갯빛 조각 (다이아에 빛이 갈라지는 느낌)</summary>
    public void Prism(Vector2 pos, Vector2 dir, float spread, int count, float speed)
    {
        for (int i = 0; i < count; i++)
            Spark(pos, dir, spread, speed, Color.HSVToRGB(Random.value, Random.Range(0.1f, 0.45f), 1f));
    }

    void Spark(Vector2 pos, Vector2 dir, float spread, float speed, Color color)
    {
        Vector2 d = Quaternion.Euler(0f, 0f, Random.Range(-spread, spread)) * dir;
        _sparks.Emit(new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = d * (speed * Random.Range(0.4f, 1.2f)),
            startLifetime = Random.Range(0.12f, 0.35f),
            startSize = Random.Range(0.04f, 0.09f),
            startColor = color,
        }, 1);
    }

    /// <summary>총 옆으로 탄피가 튀어 오른다 (쏘는 반대쪽 위로)</summary>
    public void Casings(Vector2 pos, Vector2 aim, int count = 1)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 v = -aim * Random.Range(0.5f, 1.8f) + Vector2.up * Random.Range(2.4f, 3.8f) + Random.insideUnitCircle * 0.5f;
            Drop(pos, v, new Vector3(0.13f, 0.06f, 1f), Color.Lerp(Brass, Color.white, Random.value * 0.3f), 0.65f);
        }
    }

    /// <summary>빈 탄창이 아래로 떨어진다</summary>
    public void Magazine(Vector2 pos, bool extended = false) =>
        Drop(pos, new Vector2(Random.Range(-0.5f, 0.5f), 0.6f), new Vector3(0.12f, extended ? 0.38f : 0.22f, 1f), Steel, 0.6f);

    void Drop(Vector2 pos, Vector2 velocity, Vector3 size, Color color, float life)
    {
        _casings.Emit(new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = velocity,
            startLifetime = life * Random.Range(0.85f, 1.15f),
            startSize3D = size,
            rotation = Random.Range(0f, 360f),
            angularVelocity = Random.Range(-900f, 900f),
            startColor = color,
        }, 1);
    }

    /// <summary>dir 쪽으로 흘러가는 연기</summary>
    public void Smoke(Vector2 pos, Vector2 dir, int count, float size = 0.35f, float alpha = 0.3f)
    {
        for (int i = 0; i < count; i++)
            _smoke.Emit(new ParticleSystem.EmitParams
            {
                position = pos + Random.insideUnitCircle * 0.06f,
                velocity = dir * Random.Range(0.3f, 1.6f) + Random.insideUnitCircle * 0.3f,
                startLifetime = Random.Range(0.35f, 0.7f),
                startSize = size * Random.Range(0.7f, 1.3f),
                startColor = new Color(0.85f, 0.85f, 0.9f, alpha),
            }, 1);
    }

    /// <summary>한 번 번쩍하고 줄어드는 둥근 빛</summary>
    public void Glow(Vector2 pos, float size, float life, Color color)
    {
        _glow.Emit(new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = Vector3.zero,
            startLifetime = life,
            startSize = size,
            startColor = color,
        }, 1);
    }

    static readonly Color FlameYellow = new Color(1f, 0.8f, 0.35f, 0.75f);
    static readonly Color FlameRed = new Color(1f, 0.35f, 0.12f, 0.75f);

    /// <summary>radius 안에서 불꽃이 위로 일렁이며 피어오른다</summary>
    public void Flame(Vector2 pos, float radius, int count, float size)
    {
        for (int i = 0; i < count; i++)
            _glow.Emit(new ParticleSystem.EmitParams
            {
                position = pos + Random.insideUnitCircle * radius,
                velocity = new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.8f, 2f)),
                startLifetime = Random.Range(0.2f, 0.45f),
                startSize = size * Random.Range(0.6f, 1.3f),
                startColor = Color.Lerp(FlameRed, FlameYellow, Random.value),
            }, 1);
    }

    /// <summary>둘레에서 center로 빛 알갱이가 빨려 든다 (힘을 모으는 느낌)</summary>
    public void Gather(Vector2 center, float radius, int count, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 from = Random.insideUnitCircle.normalized * (radius * Random.Range(0.6f, 1.1f));
            float life = Random.Range(0.2f, 0.35f);
            _glow.Emit(new ParticleSystem.EmitParams
            {
                position = center + from,
                velocity = -from / life,
                startLifetime = life,
                startSize = Random.Range(0.1f, 0.2f),
                startColor = Color.Lerp(color, Color.white, Random.value * 0.6f),
            }, 1);
        }
    }

    /// <summary>radius 크기의 폭발: 번쩍임 + 충격파 + 불티 + 연기 + 사방으로 날아가는 탄피</summary>
    public void Blast(Vector2 center, float radius, Color color, int casings)
    {
        Glow(center, radius * 2.4f, 0.16f, new Color(1f, 0.95f, 0.8f, 0.9f));
        Ring(center, radius, 0.16f, 0.3f, color);
        Ring(center, radius * 0.6f, 0.1f, 0.22f, Color.white);
        Sparks(center, Vector2.up, 180f, Mathf.RoundToInt(radius * 18f), radius * 8f, color);
        for (int i = 0; i < 8; i++) Smoke(center, Random.insideUnitCircle.normalized * radius, 1, radius * 0.7f, 0.35f);
        for (int i = 0; i < casings; i++)
            Drop(center, Random.insideUnitCircle.normalized * Random.Range(2f, 5f) + Vector2.up * 2f, new Vector3(0.13f, 0.06f, 1f), Brass, 0.7f);
    }

    /// <summary>연달아 쏜 총구에서 연기가 가늘게 피어오른다</summary>
    public void BarrelSmoke(System.Func<Vector2> muzzle, float time)
    {
        if (_barrelSmoke != null) StopCoroutine(_barrelSmoke);
        _barrelSmoke = StartCoroutine(BarrelSmokeRoutine(muzzle, time));
    }

    IEnumerator BarrelSmokeRoutine(System.Func<Vector2> muzzle, float time)
    {
        const float Interval = 0.05f;
        for (float t = 0f; t < time; t += Interval)
        {
            Smoke(muzzle(), Vector2.up * 0.6f, 1, 0.2f, 0.35f * (1f - t / time));
            yield return new WaitForSeconds(Interval);
        }
        _barrelSmoke = null;
    }

    // ── 고리 · 잔상 ──────────────────────────────────────────

    /// <summary>center에서 퍼지는 충격파 고리</summary>
    public void Ring(Vector2 center, float radius, float width, float life, Color color) =>
        StartCoroutine(RingRoutine(center, radius, width, life, color));

    IEnumerator RingRoutine(Vector2 center, float radius, float width, float life, Color color)
    {
        var line = MakeLine("Ring", 36, GroundOrder);
        var go = line.gameObject;
        go.transform.SetParent(null); // 플레이어를 따라가지 않고 그 자리에 남는다
        _worldTemp.Add(go);
        line.loop = true;
        for (float t = 0f; t < life && line != null; t += Time.deltaTime)
        {
            float k = t / life;
            SetEllipse(line, center, Vector2.one * (radius * (1f - (1f - k) * (1f - k))), 1f);
            line.widthMultiplier = width * (1f - 0.6f * k);
            line.startColor = line.endColor = new Color(color.r, color.g, color.b, 0.8f * (1f - k));
            yield return null;
        }
        RemoveTemp(go);
    }

    /// <summary>a→b를 꿰뚫은 굵은 빛줄기가 남아 있다가 가늘어지며 사라진다</summary>
    public void Beam(Vector2 a, Vector2 b, float width, float life, Color color) =>
        StartCoroutine(BeamRoutine(a, b, width, life, color, false));

    /// <summary>십자 모양으로 반짝이는 별빛 (끝으로 갈수록 뾰족하다)</summary>
    public void Shine(Vector2 center, float size, float life, Color color)
    {
        Vector2 side = Vector2.right * (size * 0.6f), up = Vector2.up * size;
        StartCoroutine(BeamRoutine(center - side, center + side, size * 0.2f, life, color, true));
        StartCoroutine(BeamRoutine(center - up, center + up, size * 0.2f, life, color, true));
    }

    /// <summary>center에서 사방으로 뻗는 빛살</summary>
    public void Rays(Vector2 center, int count, float length, float width, float life, Color color)
    {
        float offset = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Quaternion.Euler(0f, 0f, offset + 360f / count * i + Random.Range(-10f, 10f)) * Vector2.right;
            Beam(center + dir * 0.2f, center + dir * (length * Random.Range(0.6f, 1.2f)), width, life * Random.Range(0.7f, 1f), color);
        }
    }

    // 양 끝이 뾰족하고 가운데가 굵은 모양
    static readonly AnimationCurve Pointed = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));

    IEnumerator BeamRoutine(Vector2 a, Vector2 b, float width, float life, Color color, bool pointed)
    {
        var glow = MakeLine("Beam", 3, SmokeOrder); // 가운데 점이 있어야 가운데만 굵게 그릴 수 있다
        var go = glow.gameObject;
        go.transform.SetParent(null);
        _worldTemp.Add(go);
        var core = MakeLine("Core", 3, GlowOrder);
        core.transform.SetParent(go.transform);
        foreach (var line in new[] { glow, core })
        {
            line.SetPosition(0, a);
            line.SetPosition(1, (a + b) * 0.5f);
            line.SetPosition(2, b);
            if (pointed) line.widthCurve = Pointed;
        }

        for (float t = 0f; t < life && go != null; t += Time.deltaTime)
        {
            float left = 1f - t / life;
            glow.widthMultiplier = width * left;
            core.widthMultiplier = width * 0.4f * left * left;
            glow.startColor = glow.endColor = new Color(color.r, color.g, color.b, 0.6f * left);
            core.startColor = core.endColor = new Color(1f, 1f, 1f, left);
            yield return null;
        }
        RemoveTemp(go);
    }

    /// <summary>조준선 (매 프레임 부른다). 끝으로 갈수록 옅어진다</summary>
    public void SetAimLine(Vector2 from, Vector2 to, float width, Color color, float endAlpha)
    {
        if (_aimLine == null) _aimLine = MakeLine("AimLine", 2, GroundOrder);
        _aimLine.enabled = true;
        _aimLine.widthMultiplier = width;
        _aimLine.SetPosition(0, from);
        _aimLine.SetPosition(1, to);
        _aimLine.startColor = color;
        _aimLine.endColor = new Color(color.r, color.g, color.b, endAlpha);
    }

    public void HideAimLine()
    {
        if (_aimLine != null) _aimLine.enabled = false;
    }

    /// <summary>from에서 나온 빛이 휘어지며 to로 빨려 든다. 닿으면 onArrive</summary>
    public void FlyTo(Vector2 from, System.Func<Vector2> to, float time, Color color, System.Action onArrive) =>
        StartCoroutine(FlyToRoutine(from, to, time, color, onArrive));

    IEnumerator FlyToRoutine(Vector2 from, System.Func<Vector2> to, float time, Color color, System.Action onArrive)
    {
        float bend = Random.value < 0.5f ? -1f : 1f; // 어느 쪽으로 휘어 갈지
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            Vector2 end = to(); // 받는 쪽이 움직여도 따라간다
            Vector2 side = Vector2.Perpendicular(end - from).normalized * (bend * Mathf.Sin(k * Mathf.PI));
            Glow(Vector2.Lerp(from, end, k * k) + side, 0.22f, 0.14f, color);
            yield return null;
        }
        onArrive?.Invoke();
    }

    // ── 조준 고정 표시 (유도탄이 노리는 적) ───────────────────

    const float LockTime = 0.6f;
    readonly LineRenderer[] _lockCorners = new LineRenderer[4];
    EnemyBase _lockTarget;
    float _lockUntil;
    Coroutine _lockRoutine;

    /// <summary>노리는 적을 네 귀퉁이 꺾쇠로 감싼다. 같은 적을 계속 쏘면 그대로 유지된다</summary>
    public void LockOn(EnemyBase target, Color color)
    {
        _lockUntil = Time.time + LockTime;
        if (_lockRoutine != null && _lockTarget == target) return;
        if (_lockRoutine != null) StopCoroutine(_lockRoutine);
        _lockTarget = target;
        _lockRoutine = StartCoroutine(LockOnRoutine(target, color));
    }

    IEnumerator LockOnRoutine(EnemyBase target, Color color)
    {
        const float CloseTime = 0.15f, FadeTime = 0.2f;
        for (int i = 0; i < 4; i++)
        {
            if (_lockCorners[i] == null) _lockCorners[i] = MakeLine("LockCorner", 3, GlowOrder);
            _lockCorners[i].enabled = true;
            _lockCorners[i].widthMultiplier = 0.06f;
        }

        for (float t = 0f; Time.time < _lockUntil && target != null && !target.IsDead && target.gameObject.activeInHierarchy; t += Time.deltaTime)
        {
            Vector2 center = target.transform.position;
            float half = 0.8f;
            if (target.CharSprite != null)
            {
                Bounds b = target.CharSprite.bounds;
                center = b.center;
                half = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.y) * 0.8f, 0.5f, 1.8f);
            }
            half *= Mathf.Lerp(2f, 1f, t / CloseTime); // 바깥에서 조여 든다
            Color c = new Color(color.r, color.g, color.b, 0.85f * Mathf.Clamp01((_lockUntil - Time.time) / FadeTime));

            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? 1f : -1f, y = i % 2 == 0 ? 1f : -1f;
                Vector2 corner = center + new Vector2(x, y) * half;
                float arm = half * 0.4f;
                _lockCorners[i].SetPosition(0, corner + Vector2.left * (x * arm));
                _lockCorners[i].SetPosition(1, corner);
                _lockCorners[i].SetPosition(2, corner + Vector2.down * (y * arm));
                _lockCorners[i].startColor = _lockCorners[i].endColor = c;
            }
            yield return null;
        }
        HideLockOn();
    }

    void HideLockOn()
    {
        foreach (var corner in _lockCorners) if (corner != null) corner.enabled = false;
        _lockRoutine = null;
        _lockTarget = null;
    }

    void OnDisable() => HideLockOn(); // 꺼지면 코루틴이 멈추므로 표시도 함께 지운다

    /// <summary>지금 모습 그대로 잔상을 남긴다</summary>
    public void Afterimage(Color color, float life = 0.28f)
    {
        var body = _player.CharSprite;
        if (body != null) StartCoroutine(GhostRoutine(body, body.sortingOrder - 1, color, life, Vector2.zero, 0f, 0f));
    }

    /// <summary>쌍권총이 끝나면 두 번째 총이 손에서 떨어져 나간다</summary>
    public void DropGun(SpriteRenderer gun)
    {
        float side = gun.flipY ? 1f : -1f; // 보는 쪽의 뒤로
        StartCoroutine(GhostRoutine(gun, gun.sortingOrder, Color.white, 0.7f, new Vector2(side * 1.6f, 4f), 14f, side * -720f));
    }

    // 스프라이트를 복사해 그 자리에 두고 흐려지게 한다 (속도·중력·회전을 주면 던져진 것처럼 떨어진다)
    IEnumerator GhostRoutine(SpriteRenderer source, int order, Color color, float life, Vector2 velocity, float gravity, float spin)
    {
        var go = new GameObject("Ghost");
        _worldTemp.Add(go);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        sr.transform.localScale = source.transform.lossyScale;
        sr.sprite = source.sprite;
        sr.flipX = source.flipX;
        sr.flipY = source.flipY;
        sr.sharedMaterial = _material;
        sr.sortingLayerID = _layer;
        sr.sortingOrder = order;

        for (float t = 0f; t < life && sr != null; t += Time.deltaTime)
        {
            float left = 1f - t / life;
            sr.color = new Color(color.r, color.g, color.b, color.a * left);
            sr.transform.position += (Vector3)(velocity * Time.deltaTime);
            sr.transform.Rotate(0f, 0f, spin * Time.deltaTime);
            velocity.y -= gravity * Time.deltaTime;
            yield return null;
        }
        RemoveTemp(go);
    }

    // ── 쌍권총 남은 시간 고리 ─────────────────────────────────

    /// <summary>발밑 고리로 남은 시간을 보여준다 (left: 1 = 가득, 0 = 숨김). 끝나갈 때는 blink로 깜빡인다</summary>
    public void SetTimeRing(float left, bool blink, Color color)
    {
        if (left <= 0f)
        {
            if (_timeRing != null) _timeRing.enabled = false;
            return;
        }
        if (_timeRing == null) _timeRing = MakeLine("TimeRing", 40, GroundOrder);
        _timeRing.enabled = true;
        _timeRing.widthMultiplier = 0.07f;
        float alpha = blink ? 0.45f + 0.45f * Mathf.Sin(Time.time * 18f) : 0.8f;
        _timeRing.startColor = _timeRing.endColor = new Color(color.r, color.g, color.b, alpha);

        Vector2 feet = transform.position;
        if (_player.CharSprite != null) feet.y = _player.CharSprite.bounds.min.y + 0.1f;
        SetEllipse(_timeRing, feet, new Vector2(0.75f, 0.25f), left);
    }

    // 위쪽 가운데에서 시작해 fill만큼만 그린 타원
    static void SetEllipse(LineRenderer line, Vector2 center, Vector2 radius, float fill)
    {
        int n = line.positionCount;
        float step = Mathf.PI * 2f * fill / (line.loop ? n : n - 1);
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.PI * 0.5f + i * step;
            line.SetPosition(i, center + new Vector2(Mathf.Cos(a) * radius.x, Mathf.Sin(a) * radius.y));
        }
    }

    // ── 만들기 도우미 ────────────────────────────────────────

    LineRenderer MakeLine(string name, int points, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = _material;
        line.sortingLayerID = _layer;
        line.sortingOrder = order;
        line.useWorldSpace = true;
        line.positionCount = points;
        return line;
    }

    // 스스로는 아무것도 내보내지 않고, Emit으로 뿌린 입자만 움직이는 파티클
    ParticleSystem MakeSystem(string name, Material material, int order, float gravity, AnimationCurve sizeCurve)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.SetActive(false); // 설정을 마친 뒤에 켠다
        var ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.maxParticles = 300;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = ps.emission;
        emission.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var render = go.GetComponent<ParticleSystemRenderer>();
        render.sharedMaterial = material;
        render.sortingLayerID = _layer;
        render.sortingOrder = order;

        go.SetActive(true);
        return ps;
    }

    static void FadeOut(ParticleSystem ps)
    {
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }

    static Texture2D _softCircle;

    // 가운데가 진하고 가장자리로 갈수록 흐려지는 원 (이미지 파일 없이 코드로)
    static Texture2D SoftCircle()
    {
        if (_softCircle != null) return _softCircle;
        const int Size = 32;
        _softCircle = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * (Size * 0.5f)) / (Size * 0.5f);
                _softCircle.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, d)));
            }
        _softCircle.Apply();
        return _softCircle;
    }
}
