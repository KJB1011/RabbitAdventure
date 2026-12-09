using UnityEngine;
using static Defines;

[CreateAssetMenu(menuName = "Artifact/Rainbow Candy", fileName = "RainbowCandy")]
public class RainbowCandySO : ArtifactSO
{
    [SerializeField] float _radius = 2.5f;
    [SerializeField] float _duration = 4f;
    [Tooltip("화상: 초당 피해 (기본 공격력 대비)")]
    [SerializeField] float _burnPerSecond = 0.3f;
    [Tooltip("젖음: 받는 피해 증가 비율")]
    [SerializeField] float _wetBonus = 0.3f;
    [Tooltip("마력 붕괴: 받는 피해 증가 비율")]
    [SerializeField] float _decayBonus = 0.2f;

    public override ArtifactEffect CreateEffect() => new Artifact_RainbowCandy(_radius, _duration, _burnPerSecond, _wetBonus, _decayBonus);
}

/// <summary>무지개 사탕: 특수기를 쓰면 주변 좁은 범위의 적마다 무작위 디버프 하나</summary>
public class Artifact_RainbowCandy : ArtifactEffect
{
    const float TickInterval = 0.25f; // EnemyDebuffs의 화상 틱 간격

    readonly float _radius, _duration, _burnPerSecond, _wetBonus, _decayBonus;

    public Artifact_RainbowCandy(float radius, float duration, float burnPerSecond, float wetBonus, float decayBonus)
    {
        _radius = radius;
        _duration = duration;
        _burnPerSecond = burnPerSecond;
        _wetBonus = wetBonus;
        _decayBonus = decayBonus;
    }

    protected override void OnActivate() => Player.OnSkillUsed += HandleSkillUsed;
    protected override void OnDeactivate() => Player.OnSkillUsed -= HandleSkillUsed;

    void HandleSkillUsed(SKILL skill)
    {
        if (skill != SKILL.SUPER || Player == null) return;

        Vector2 center = Player.transform.position;
        VFXManager.Instance.Play("SpringShockwave", center);

        var enemies = ArtifactFx.EnemiesNear(center, _radius * Player.RangeMultiplier);
        if (enemies.Count == 0) return;

        int tick = Mathf.Max(1, Mathf.RoundToInt(Player.GetBaseAtk() * _burnPerSecond * TickInterval));
        foreach (var e in enemies)
        {
            switch (Random.Range(0, 3))
            {
                case 0:
                    e.Debuffs.ApplyBurn(_duration, tick);
                    VFXManager.Instance.Play("BurnVFX", e.transform.position);
                    break;
                case 1: e.Debuffs.ApplyWet(_duration, _wetBonus); break;
                default: e.Debuffs.ApplyDecay(_duration, _decayBonus); break;
            }
        }
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 1.4f, 0.6f);
    }
}
