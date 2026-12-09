using UnityEngine;

[CreateAssetMenu(menuName = "Artifact/Hunter Eye", fileName = "HunterEye")]
public class HunterEyeSO : ArtifactSO
{
    [Tooltip("적에게 걸린 디버프 하나당 받는 피해 증가 비율")]
    [SerializeField] float _bonusPerDebuff = 0.08f;

    public override ArtifactEffect CreateEffect() => new Artifact_HunterEye(_bonusPerDebuff);
}

/// <summary>
/// 사냥꾼의 눈: 디버프가 많이 걸린 적일수록 더 아프게.
/// 피해 배율은 적 쪽(EnemyDebuffs.DamageTakenMultiplier)에서 계산되므로, 늘어난 만큼은 파란 숫자로 따로 보인다.
/// </summary>
public class Artifact_HunterEye : ArtifactEffect
{
    readonly float _bonusPerDebuff;

    public Artifact_HunterEye(float bonusPerDebuff) => _bonusPerDebuff = bonusPerDebuff;

    protected override void OnActivate() => EnemyDebuffs.BonusPerDebuff += _bonusPerDebuff;
    protected override void OnDeactivate() => EnemyDebuffs.BonusPerDebuff = Mathf.Max(0f, EnemyDebuffs.BonusPerDebuff - _bonusPerDebuff);
}
