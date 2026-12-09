using System.Collections;
using UnityEngine;
using static Defines;

[CreateAssetMenu(menuName = "Artifact/Shock Carrot", fileName = "ShockCarrot")]
public class ShockCarrotSO : ArtifactSO
{
    [SerializeField, Range(0f, 1f)] float _chance = 0.05f;
    [Tooltip("젖은 적을 때렸을 때의 확률")]
    [SerializeField, Range(0f, 1f)] float _wetChance = 0.1f;
    [SerializeField] float _radius = 4f;
    [SerializeField] int _maxTargets = 3;
    [Tooltip("번개 한 줄기 피해 (기본 공격력 대비)")]
    [SerializeField] float _damageRate = 0.5f;

    public override ArtifactEffect CreateEffect() => new Artifact_ShockCarrot(_chance, _wetChance, _radius, _maxTargets, _damageRate);
}

/// <summary>
/// 감전 당근: 적을 때리면 낮은 확률로 맞은 적 주변의 적에게 번개 (젖은 적이면 확률이 오른다).
/// 주변에 다른 적이 없으면 맞은 적에게 내리친다.
/// </summary>
public class Artifact_ShockCarrot : ArtifactEffect
{
    static readonly Color ShockColor = new Color(1f, 0.9f, 0.35f);

    readonly float _chance, _wetChance, _radius, _damageRate;
    readonly int _maxTargets;
    int _lastFrame = -1; // 한 번의 공격이 여러 적을 맞혀도 한 프레임에 한 번만

    public Artifact_ShockCarrot(float chance, float wetChance, float radius, int maxTargets, float damageRate)
    {
        _chance = chance;
        _wetChance = wetChance;
        _radius = radius;
        _maxTargets = maxTargets;
        _damageRate = damageRate;
    }

    protected override void OnActivate() => Player.OnAttackHit += HandleAttackHit;
    protected override void OnDeactivate() => Player.OnAttackHit -= HandleAttackHit;

    void HandleAttackHit(EnemyBase target, AttackType type)
    {
        if (target == null || Time.frameCount == _lastFrame) return;

        bool wet = target.Debuffs.Has(EnemyDebuffs.Kind.Wet);
        if (Random.value >= (wet ? _wetChance : _chance)) return;

        _lastFrame = Time.frameCount;
        StartRoutine(ShockRoutine(target));
    }

    IEnumerator ShockRoutine(EnemyBase origin)
    {
        int layer = origin.CharSprite != null ? origin.CharSprite.sortingLayerID : 0;
        Vector2 from = origin.transform.position;
        int damage = Mathf.Max(1, Mathf.RoundToInt(Player != null ? Player.GetBaseAtk() * _damageRate : 1f));
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_LaserTick", 1.6f, 0.6f);

        var targets = ArtifactFx.EnemiesNear(from, _radius, except: origin);
        if (targets.Count == 0)
        {
            // 주변에 아무도 없으면 하늘에서 맞은 적에게
            if (origin.IsDead) yield break;
            StartRoutine(ArtifactFx.LightningArc(from + new Vector2(0.4f, 3.5f), from, ShockColor, layer));
            ArtifactFx.Damage(origin, damage, ShockColor);
            VFXManager.Instance.Play("HitSpark", from);
            yield break;
        }

        // 맞은 적에서 가까운 적 순서로 이어지며 옮겨 간다
        for (int i = 0; i < targets.Count && i < _maxTargets; i++)
        {
            var next = targets[i];
            if (next == null || next.IsDead) continue;
            Vector2 to = next.transform.position;
            StartRoutine(ArtifactFx.LightningArc(from, to, ShockColor, layer));
            ArtifactFx.Damage(next, damage, ShockColor);
            VFXManager.Instance.Play("HitSpark", to);
            from = to;
            yield return new WaitForSeconds(0.06f);
        }
    }
}
