using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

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
