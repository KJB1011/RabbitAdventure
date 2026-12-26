using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

/// <summary>
/// 범위 안에 무엇이 있는지 찾는 도우미. 찾는 대상은 둘뿐이다.
/// - Targets...: 플레이어의 공격에 맞는 것 (적의 몸 EnemyHitbox, 상자)
/// - Players...: 플레이어의 몸
/// Physics2D.OverlapCircleAll 대신 쓴다. 필요한 레이어만 찾고, 결과 목록을 새로 만들지 않고 빌려 쓴다.
/// 결과는 foreach로 한 번만 돌 것: foreach (var col in HitQuery.TargetsInCircle(center, radius)) { ... }
/// </summary>
public static class HitQuery
{
    static readonly ContactFilter2D TargetFilter = MakeFilter("AttackTarget");
    static readonly ContactFilter2D PlayerFilter = MakeFilter("PlayerHitbox");

    static ContactFilter2D MakeFilter(string layerName)
    {
        var filter = new ContactFilter2D { useTriggers = true }; // 이 게임의 콜라이더는 모두 트리거라서 꼭 켜야 한다
        filter.SetLayerMask(LayerMask.GetMask(layerName));
        return filter;
    }

    // ── 플레이어의 공격이 맞힐 대상 (적, 상자) ───────────────────

    public static Hits<Collider2D> TargetsInCircle(Vector2 center, float radius)
    {
        var list = ListPool<Collider2D>.Get();
        Physics2D.OverlapCircle(center, radius, TargetFilter, list);
        return new Hits<Collider2D>(list);
    }

    public static Hits<Collider2D> TargetsInBox(Vector2 center, Vector2 size, float angle)
    {
        var list = ListPool<Collider2D>.Get();
        Physics2D.OverlapBox(center, size, angle, TargetFilter, list);
        return new Hits<Collider2D>(list);
    }

    /// <summary>from에서 dir 쪽으로 쏜 선에 닿는 대상, 가까운 순서. radius가 0보다 크면 그만큼 굵은 선</summary>
    public static Hits<RaycastHit2D> TargetsAlongRay(Vector2 from, Vector2 dir, float distance, float radius)
    {
        var list = ListPool<RaycastHit2D>.Get();
        if (radius > 0f) Physics2D.CircleCast(from, radius, dir, TargetFilter, list, distance);
        else Physics2D.Raycast(from, dir, TargetFilter, list, distance);
        return new Hits<RaycastHit2D>(list);
    }

    // ── 적의 공격이 맞힐 대상 (플레이어의 몸) ────────────────────
    // 보이는 범위(경고선·이펙트)보다 실제 판정을 조금 작게 한다 → 가장자리에 살짝 걸친 정도는 맞지 않는다.
    // 적의 범위 공격은 모두 아래 두 함수를 거치므로 여기 한 곳에서 조절한다. (탄환 판정은 탄환 프리팹의 CircleCollider2D)
    const float PlayerHitScale = 0.88f;

    public static Hits<Collider2D> PlayersInCircle(Vector2 center, float radius)
    {
        var list = ListPool<Collider2D>.Get();
        Physics2D.OverlapCircle(center, radius * PlayerHitScale, PlayerFilter, list);
        return new Hits<Collider2D>(list);
    }

    public static Hits<RaycastHit2D> PlayersAlongRay(Vector2 from, Vector2 dir, float distance, float radius)
    {
        var list = ListPool<RaycastHit2D>.Get();
        Physics2D.CircleCast(from, radius * PlayerHitScale, dir, PlayerFilter, list, distance);
        return new Hits<RaycastHit2D>(list);
    }

    /// <summary>
    /// 빌려 온 결과 목록. foreach가 끝나면(break·return으로 나가도) Dispose가 자동으로 불려서 목록을 돌려준다.
    /// 목록을 하나만 두고 돌려쓰지 않는 이유: 맞은 적 때문에 다른 공격(아티팩트 등)이 이어서 판정하면 돌고 있던 목록이 바뀐다.
    /// </summary>
    public readonly struct Hits<T>
    {
        readonly List<T> _list;
        public Hits(List<T> list) => _list = list;
        public Enumerator GetEnumerator() => new Enumerator(_list);

        public struct Enumerator : IDisposable
        {
            readonly List<T> _list;
            int _index;

            public Enumerator(List<T> list) { _list = list; _index = -1; }
            public T Current => _list[_index];
            public bool MoveNext() => ++_index < _list.Count;
            public void Dispose() => ListPool<T>.Release(_list);
        }
    }
}
