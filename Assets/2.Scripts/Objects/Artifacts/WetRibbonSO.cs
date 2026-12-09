using UnityEngine;
using static Defines;

[CreateAssetMenu(menuName = "Artifact/Wet Ribbon", fileName = "WetRibbon")]
public class WetRibbonSO : ArtifactSO
{
    [SerializeField] float _duration = 5f;
    [Tooltip("젖음: 받는 피해 증가 비율")]
    [SerializeField] float _wetBonus = 0.3f;

    public override ArtifactEffect CreateEffect() => new Artifact_WetRibbon(_duration, _wetBonus);
}

/// <summary>젖은 리본: 필살기에 맞은 적을 젖음 상태로</summary>
public class Artifact_WetRibbon : ArtifactEffect
{
    readonly float _duration, _wetBonus;

    public Artifact_WetRibbon(float duration, float wetBonus)
    {
        _duration = duration;
        _wetBonus = wetBonus;
    }

    protected override void OnActivate() => Player.OnAttackHit += HandleAttackHit;
    protected override void OnDeactivate() => Player.OnAttackHit -= HandleAttackHit;

    void HandleAttackHit(EnemyBase target, AttackType type)
    {
        if (type != AttackType.Special || target == null || target.IsDead) return;
        target.Debuffs.ApplyWet(_duration, _wetBonus);
    }
}
