using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아티팩트가 같이 쓰는 피해·연출 도우미 (번개 줄기, 주변 적 찾기).
/// 코루틴은 ArtifactEffect.StartRoutine으로 돌린다 (노드 이동에 끊기지 않게).
/// </summary>
public static class ArtifactFx
{
    static Material _effectMaterial;

    // 빛나는 이펙트용 그리기 설정 (총알 궤적과 같은 것, 조명 영향 없음)
    static Material EffectMaterial
    {
        get
        {
            if (_effectMaterial == null)
            {
                var tracer = Resources.Load<GameObject>("VFX/BulletTracerVFX");
                var sr = tracer != null ? tracer.GetComponentInChildren<SpriteRenderer>(true) : null;
                if (sr != null) _effectMaterial = sr.sharedMaterial;
            }
            return _effectMaterial;
        }
    }

    /// <summary>아티팩트 추가 피해: 피해 + 번쩍임 + 색 있는 숫자. 아티팩트 연쇄를 막으려고 적중 알림은 보내지 않는다</summary>
    public static void Damage(EnemyBase enemy, int damage, Color textColor)
    {
        if (enemy == null || enemy.IsDead || damage <= 0) return;
        enemy.DamageTaken(damage);
        IngameManager.Instance.Flash(enemy.CharSprite, 0.05f);
        if (DamageTextManager.Instance != null)
            DamageTextManager.Instance.ShowColored(damage, textColor, 0.85f, enemy.transform.position);
    }

    /// <summary>center 반경 안의 살아 있는 적 (except는 뺀다), 가까운 순서</summary>
    public static List<EnemyBase> EnemiesNear(Vector2 center, float radius, EnemyBase except = null)
    {
        var list = new List<EnemyBase>();
        foreach (var col in Physics2D.OverlapCircleAll(center, radius))
        {
            if (!col.TryGetComponent(out EnemyHitbox _)) continue;
            var e = col.GetComponentInParent<EnemyBase>();
            if (e == null || e == except || e.IsDead || !e.gameObject.activeInHierarchy || list.Contains(e)) continue;
            list.Add(e);
        }
        list.Sort((a, b) => ((Vector2)a.transform.position - center).sqrMagnitude
                            .CompareTo(((Vector2)b.transform.position - center).sqrMagnitude));
        return list;
    }

    /// <summary>from → to로 지지직거리는 번개 줄기</summary>
    public static IEnumerator LightningArc(Vector2 from, Vector2 to, Color color, int sortingLayer, float life = 0.3f)
    {
        var go = new GameObject("ArtifactLightning");
        var core = go.AddComponent<LineRenderer>();
        var glowGo = new GameObject("Glow");
        glowGo.transform.SetParent(go.transform, false);
        var glow = glowGo.AddComponent<LineRenderer>();

        const int points = 9;
        foreach (var (line, width, order) in new[] { (glow, 0.28f, 11), (core, 0.09f, 12) })
        {
            if (EffectMaterial != null) line.sharedMaterial = EffectMaterial;
            line.sortingLayerID = sortingLayer;
            line.sortingOrder = order;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
        }

        Vector2 dir = to - from;
        Vector2 normal = dir.sqrMagnitude > 0.0001f ? new Vector2(-dir.y, dir.x).normalized : Vector2.up;
        float jitter = Mathf.Clamp(dir.magnitude * 0.18f, 0.12f, 0.45f);
        var pts = new Vector3[points];

        float t = 0f, reshape = 0f;
        while (t < life && go != null)
        {
            if (reshape <= 0f)
            {
                reshape = 0.04f;
                for (int i = 0; i < points; i++)
                {
                    float k = i / (float)(points - 1);
                    float off = (i == 0 || i == points - 1) ? 0f : Random.Range(-jitter, jitter);
                    pts[i] = Vector2.Lerp(from, to, k) + normal * off;
                }
                core.SetPositions(pts);
                glow.SetPositions(pts);
            }
            t += Time.deltaTime;
            reshape -= Time.deltaTime;
            float fade = 1f - Mathf.Clamp01(t / life);
            core.startColor = core.endColor = new Color(1f, 1f, 1f, fade);
            glow.startColor = glow.endColor = new Color(color.r, color.g, color.b, 0.5f * fade);
            yield return null;
        }
        if (go != null) Object.Destroy(go);
    }
}
