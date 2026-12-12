using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 2스테이지 적들이 같이 쓰는 도우미: 플레이어 범위 피해, 원형 경고, 맞힐 수 있는 소환물(씨앗·분신) 만들기, 파편 연출, 물 연출.
/// </summary>
public static class EnemyFx
{
    static Material _lineMaterial;

    // 빛나는 선용 머티리얼 (총알 궤적과 같은 것)
    public static Material LineMaterial
    {
        get
        {
            if (_lineMaterial == null)
            {
                var tracer = Resources.Load<GameObject>("VFX/BulletTracerVFX");
                var sr = tracer != null ? tracer.GetComponentInChildren<SpriteRenderer>(true) : null;
                if (sr != null) _lineMaterial = sr.sharedMaterial;
            }
            return _lineMaterial;
        }
    }

    /// <summary>원 안에 있는 플레이어에게 피해 (무적이면 알아서 무시된다). 맞은 플레이어가 있으면 true</summary>
    public static bool HurtPlayers(Vector2 center, float radius)
    {
        bool any = false;
        var hurt = new HashSet<PlayerController>();
        foreach (var hit in Physics2D.OverlapCircleAll(center, radius))
        {
            if (!hit.CompareTag("PlayerHitbox")) continue;
            var player = hit.GetComponentInParent<PlayerController>();
            if (player == null || !hurt.Add(player)) continue;
            if (player.DamageTaken())
            {
                VFXManager.Instance.Play("PlayerHit", player.transform.position);
                any = true;
            }
        }
        return any;
    }

    /// <summary>바닥에 그려지는 원형 경고선 (Destroy로 지운다)</summary>
    public static LineRenderer Ring(Vector2 center, float radius, Color color, int sortingLayer, float width = 0.06f)
    {
        var go = new GameObject("EnemyRing");
        go.transform.position = center;
        var line = go.AddComponent<LineRenderer>();
        if (LineMaterial != null) line.sharedMaterial = LineMaterial;
        line.useWorldSpace = false;
        line.loop = true;
        line.sortingLayerID = sortingLayer;
        line.sortingOrder = -1;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        const int n = 40;
        line.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float a = i / (float)n * Mathf.PI * 2f;
            line.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
        return line;
    }

    /// <summary>원형 경고: 점점 진해지며 깜빡인다 (time초 뒤 스스로 사라짐)</summary>
    public static GameObject WarnCircle(Vector2 center, float radius, Color color, int sortingLayer, float time)
    {
        var line = Ring(center, radius, new Color(color.r, color.g, color.b, 0.25f), sortingLayer);
        var inner = Ring(center, radius * 0.15f, new Color(color.r, color.g, color.b, 0.25f), sortingLayer);
        inner.transform.SetParent(line.transform, true);
        var seq = DOTween.Sequence().SetTarget(line.gameObject);
        seq.Append(inner.transform.DOScale(radius / (radius * 0.15f), time).SetEase(Ease.InQuad));
        seq.Join(DOTween.To(() => 0.25f, a =>
        {
            if (line == null) return;
            var c = new Color(color.r, color.g, color.b, a);
            line.startColor = line.endColor = c;
            inner.startColor = inner.endColor = c;
        }, 0.9f, time));
        seq.OnComplete(() => { if (line != null) Object.Destroy(line.gameObject); });
        return line.gameObject;
    }

    /// <summary>
    /// 플레이어가 때릴 수 있는 소환물(T)을 만든다: 그림 + 맞는 판정(EnemyHitbox) + 움직임 없는 물리.
    /// T의 Awake 이후에 Init으로 그림을 넘겨받게 한다.
    /// </summary>
    public static T SpawnHittable<T>(string name, Sprite sprite, Material material, int sortingLayer, int sortingOrder,
                                    Vector2 position, float hitRadius, float spriteScale = 1f) where T : EnemyController
    {
        var root = new GameObject(name);
        root.tag = "Enemy";
        root.transform.position = position;
        var rb = root.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        var spriteGo = new GameObject("Sprite");
        spriteGo.transform.SetParent(root.transform, false);
        spriteGo.transform.localScale = Vector3.one * spriteScale;
        var sr = spriteGo.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null) sr.sharedMaterial = material;
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = sortingOrder;

        var hitGo = new GameObject("HitCircle");
        hitGo.transform.SetParent(root.transform, false);
        var col = hitGo.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = hitRadius;

        var comp = root.AddComponent<T>();
        var hitbox = hitGo.AddComponent<EnemyHitbox>();
        hitbox.Setup(comp, sr);
        return comp;
    }

    /// <summary>수정이 깨지는 파편: 작은 조각들이 튀었다가 사라진다</summary>
    public static void Shatter(Vector2 center, Sprite shard, Material material, int sortingLayer, Color tint, int count = 7, float scale = 0.45f)
    {
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Shard");
            go.transform.position = center;
            go.transform.localScale = Vector3.one * scale * Random.Range(0.6f, 1.1f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = shard;
            if (material != null) sr.sharedMaterial = material;
            sr.sortingLayerID = sortingLayer;
            sr.sortingOrder = 5;
            sr.color = tint;
            float a = (i / (float)count + Random.Range(-0.05f, 0.05f)) * Mathf.PI * 2f;
            Vector2 to = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.6f, 1.2f);
            float t = Random.Range(0.35f, 0.5f);
            go.transform.DOJump(to, Random.Range(0.3f, 0.7f), 1, t).SetEase(Ease.OutQuad);
            go.transform.DORotate(new Vector3(0f, 0f, Random.Range(-540f, 540f)), t, RotateMode.FastBeyond360);
            sr.DOFade(0f, t * 0.6f).SetDelay(t * 0.5f).OnComplete(() => Object.Destroy(go));
        }
    }

    // ── 레이저 선 ───────────────────────────────────────────────

    /// <summary>빛나는 직선 하나 (SetPositions로 양 끝을 정한다, Destroy로 지운다)</summary>
    public static LineRenderer Beam(string name, float width, Color color, int sortingLayer, int order = 6)
    {
        var go = new GameObject(name);
        var line = go.AddComponent<LineRenderer>();
        if (LineMaterial != null) line.sharedMaterial = LineMaterial;
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.widthMultiplier = width;
        line.numCapVertices = 3;
        line.startColor = line.endColor = color;
        line.sortingLayerID = sortingLayer;
        line.sortingOrder = order;
        return line;
    }

    /// <summary>a에서 b까지 두께 width인 선 위의 플레이어에게 피해 (무적 시간이 있어 매 프레임 불러도 된다)</summary>
    public static void HurtAlongLine(Vector2 a, Vector2 b, float width)
    {
        Vector2 d = b - a;
        float dist = d.magnitude;
        if (dist < 0.01f) return;
        foreach (var hit in Physics2D.CircleCastAll(a, width * 0.5f, d / dist, dist))
        {
            if (!hit.collider.CompareTag("PlayerHitbox")) continue;
            var player = hit.collider.GetComponentInParent<PlayerController>();
            if (player != null && player.DamageTaken())
                VFXManager.Instance.Play("PlayerHit", player.transform.position);
        }
    }

    // ── 물 (거울 슬라임) ─────────────────────────────────────────

    static SpriteRenderer MakeSprite(string name, Sprite sprite, Material material, int sortingLayer, int order, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null) sr.sharedMaterial = material;
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = order;
        return sr;
    }

    // 스프라이트를 반지름 radius인 원 크기로 맞추는 배율 (가로로 넓은 웅덩이 그림도 원 판정과 같게)
    static Vector3 CircleScale(Sprite sprite, float radius)
    {
        if (sprite == null) return Vector3.one;
        var size = sprite.bounds.size;
        return new Vector3(radius * 2f / size.x, radius * 2f / size.y, 1f);
    }

    /// <summary>
    /// 물웅덩이 경고: 바닥에 물이 고이듯 진해지고, 가운데에서 물이 차오른다 (time초 뒤 스스로 사라짐).
    /// 판정 범위(원)와 같은 크기로 그린다.
    /// </summary>
    public static GameObject WarnPuddle(Vector2 center, float radius, Sprite puddle, Sprite ripple, Material material, int sortingLayer, float time)
    {
        var root = MakeSprite("WaterWarn", puddle, material, sortingLayer, -2, center);
        root.transform.localScale = CircleScale(puddle, radius);
        root.color = new Color(1f, 1f, 1f, 0.15f);

        var fill = MakeSprite("Fill", puddle, material, sortingLayer, -1, center);
        fill.transform.SetParent(root.transform, false);
        fill.transform.localPosition = Vector3.zero;
        fill.transform.localScale = Vector3.zero;
        fill.color = new Color(1f, 1f, 1f, 0.35f);

        if (ripple != null)
        {
            var rim = MakeSprite("Rim", ripple, material, sortingLayer, -1, center);
            rim.transform.SetParent(root.transform, false);
            rim.transform.localPosition = Vector3.zero;
            rim.transform.localScale = new Vector3(puddle.bounds.size.x / ripple.bounds.size.x, puddle.bounds.size.y / ripple.bounds.size.y, 1f);
            rim.color = new Color(1f, 1f, 1f, 0.55f);
            rim.DOFade(0.95f, time).SetEase(Ease.InQuad);
        }

        var seq = DOTween.Sequence().SetTarget(root.gameObject);
        seq.Append(fill.transform.DOScale(1f, time).SetEase(Ease.InQuad));
        seq.Join(root.DOFade(0.4f, time));
        seq.OnComplete(() => { if (root != null) Object.Destroy(root.gameObject); });
        return root.gameObject;
    }

    /// <summary>물이 터지는 연출: 퍼지는 물결 + 튀어 오르는 물방울</summary>
    public static void Splash(Vector2 center, float radius, Sprite drop, Sprite ripple, Material material, int sortingLayer, int drops = 8)
    {
        if (ripple != null)
        {
            for (int k = 0; k < 2; k++)
            {
                var ring = MakeSprite("Ripple", ripple, material, sortingLayer, 4, center);
                Vector3 full = CircleScale(ripple, radius * (1.15f + 0.35f * k));
                ring.transform.localScale = full * 0.3f;
                float t = 0.35f + 0.15f * k;
                ring.transform.DOScale(full, t).SetDelay(0.06f * k).SetEase(Ease.OutCubic);
                ring.DOFade(0f, t).SetDelay(0.06f * k + t * 0.3f).OnComplete(() => Object.Destroy(ring.gameObject));
            }
        }
        if (drop == null) return;
        for (int i = 0; i < drops; i++)
        {
            var sr = MakeSprite("Drop", drop, material, sortingLayer, 5, center);
            float s = Random.Range(1.3f, 2.1f);
            sr.transform.localScale = Vector3.one * s;
            float a = (i / (float)drops + Random.Range(-0.04f, 0.04f)) * Mathf.PI * 2f;
            Vector2 to = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * radius * Random.Range(0.7f, 1.2f);
            float t = Random.Range(0.4f, 0.55f);
            sr.transform.DOJump(to, Random.Range(0.5f, 1.1f), 1, t).SetEase(Ease.Linear);
            sr.transform.DOScale(s * 0.4f, t).SetEase(Ease.InQuad);
            sr.DOFade(0f, t * 0.4f).SetDelay(t * 0.6f).OnComplete(() => Object.Destroy(sr.gameObject));
        }
    }

    /// <summary>오브젝트 목록에서 사라진 것을 빼고 전부 지운다 (적이 죽거나 노드를 다시 시작할 때)</summary>
    public static void DestroyAll(List<GameObject> list)
    {
        foreach (var go in list)
            if (go != null)
            {
                DOTween.Kill(go); DOTween.Kill(go.transform);
                go.SetActive(false); // Destroy는 프레임 끝에 일어나므로 먼저 꺼서 "아직 살아 있는 적"으로 세지 않게
                Object.Destroy(go);
            }
        list.Clear();
    }
}
