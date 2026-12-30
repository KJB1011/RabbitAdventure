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
        {
            Vector2 d = Quaternion.Euler(0f, 0f, Random.Range(-spread, spread)) * dir;
            _sparks.Emit(new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = d * (speed * Random.Range(0.4f, 1.2f)),
                startLifetime = Random.Range(0.12f, 0.35f),
                startSize = Random.Range(0.04f, 0.09f),
                startColor = Color.Lerp(color, Color.white, Random.value * 0.7f),
            }, 1);
        }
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
    public void Magazine(Vector2 pos) =>
        Drop(pos, new Vector2(Random.Range(-0.5f, 0.5f), 0.6f), new Vector3(0.12f, 0.22f, 1f), Steel, 0.6f);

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
        StartCoroutine(BeamRoutine(a, b, width, life, color));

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

    IEnumerator BeamRoutine(Vector2 a, Vector2 b, float width, float life, Color color)
    {
        var glow = MakeLine("Beam", 2, SmokeOrder);
        var go = glow.gameObject;
        go.transform.SetParent(null);
        _worldTemp.Add(go);
        var core = MakeLine("Core", 2, GlowOrder);
        core.transform.SetParent(go.transform);
        glow.SetPosition(0, a); glow.SetPosition(1, b);
        core.SetPosition(0, a); core.SetPosition(1, b);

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
