using UnityEngine;
using static Defines;

/// <summary>
/// 스킬 강화 하나의 데이터. 스킬에 같은 보석(gem)을 3개 박으면 붙는다 (이름·설명·아이콘).
/// 강화 종류(SkillUpgradeType)는 Defines에 있다.
/// 실제 동작은 캐릭터별로: 토끼 검사 = RabbitSwordSkills → RabbitSwordUpgrades, 토끼 총잡이 = RabbitGunnerSkills.ApplyUpgrade
/// </summary>
[CreateAssetMenu(menuName = "Skill/Skill Upgrade", fileName = "SkillUpgrade")]
public class SkillUpgradeSO : ScriptableObject
{
    public SKILL skill;                  // 어느 스킬의 강화인지
    public SkillUpgradeType type;        // 어떤 강화인지
    [Tooltip("이 보석을 이 스킬에 3개 박으면 붙는 강화")]
    public GemType gem;
    public string upgradeName;
    [TextArea] public string description;
    public Sprite icon;
}
