using UnityEngine;

[CreateAssetMenu(menuName = "Artifact/Carrot Juice", fileName = "CarrotJuice")]
public class CarrotJuiceSO : ArtifactSO
{
    [SerializeField] float _attackSpeedBonus = 0.2f;

    public override ArtifactEffect CreateEffect() => new Artifact_CarrotJuice(_attackSpeedBonus);
}

/// <summary>
/// 당근 주스: 공격속도 증가 (공격속도 빌드의 기본)
/// </summary>
public class Artifact_CarrotJuice : ArtifactEffect
{
    private readonly float _bonus;

    public Artifact_CarrotJuice(float bonus) => _bonus = bonus;

    protected override void OnActivate() => Player.AddAttackSpeed(_bonus);
    protected override void OnDeactivate() => Player.AddAttackSpeed(-_bonus);
}
