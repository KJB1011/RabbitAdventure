using UnityEngine;
using static Defines;

[CreateAssetMenu(menuName = "Artifact/Ember Carrot", fileName = "EmberCarrot")]
public class EmberCarrotSO : ArtifactSO
{
    [SerializeField, Range(0f, 1f)] float _chance = 0.15f;
    [SerializeField] float _duration = 3f;
    [Tooltip("초당 화상 피해 (기본 공격력 대비)")]
    [SerializeField] float _burnPerSecond = 0.3f;

    public override ArtifactEffect CreateEffect() => new Artifact_EmberCarrot(_chance, _duration, _burnPerSecond);
}

/// <summary>불씨 당근: 기본기 적중 시 일정 확률로 화상</summary>
public class Artifact_EmberCarrot : ArtifactEffect
{
    const float TickInterval = 0.25f; // EnemyDebuffs의 화상 틱 간격

    readonly float _chance, _duration, _burnPerSecond;

    public Artifact_EmberCarrot(float chance, float duration, float burnPerSecond)
    {
        _chance = chance;
        _duration = duration;
        _burnPerSecond = burnPerSecond;
    }

    protected override void OnActivate() => Player.OnAttackHit += HandleAttackHit;
    protected override void OnDeactivate() => Player.OnAttackHit -= HandleAttackHit;

    void HandleAttackHit(EnemyBase target, AttackType type)
    {
        if (type != AttackType.Basic || target == null || target.IsDead) return;
        if (Random.value >= _chance) return;

        int tick = Mathf.Max(1, Mathf.RoundToInt(Player.GetBaseAtk() * _burnPerSecond * TickInterval));
        target.Debuffs.ApplyBurn(_duration, tick);
        VFXManager.Instance.Play("BurnVFX", target.transform.position);
    }
}
