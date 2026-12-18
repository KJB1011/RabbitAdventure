using UnityEngine;
using static Defines;

[CreateAssetMenu(menuName = "Artifact/Little Drum", fileName = "LittleDrum")]
public class LittleDrumSO : ArtifactSO
{
    [SerializeField] float _speedPerStack = 0.02f;
    [SerializeField] int _maxStacks = 15;

    public override ArtifactEffect CreateEffect() => new Artifact_LittleDrum(_speedPerStack, _maxStacks);
}

/// <summary>
/// 꼬마 북: 기본기를 맞힐 때마다 공격속도가 쌓인다 (최대치 있음). 피해를 입으면 모두 사라진다
/// </summary>
public class Artifact_LittleDrum : ArtifactEffect
{
    private readonly float _speedPerStack;
    private readonly int _maxStacks;
    private int _stacks;

    static readonly Color TextColor = new Color(1f, 0.75f, 0.35f);

    public Artifact_LittleDrum(float speedPerStack, int maxStacks)
    {
        _speedPerStack = speedPerStack;
        _maxStacks = maxStacks;
    }

    protected override void OnActivate()
    {
        Player.OnAttackHit += HandleHit;
        Player.OnDamaged += HandleDamaged;
        Player.AddAttackSpeed(_speedPerStack * _stacks); // 플레이어가 바뀌어 다시 연결될 때도 쌓인 만큼 유지
    }

    protected override void OnDeactivate()
    {
        Player.OnAttackHit -= HandleHit;
        Player.OnDamaged -= HandleDamaged;
        Player.AddAttackSpeed(-_speedPerStack * _stacks);
    }

    private void HandleHit(EnemyBase enemy, AttackType type)
    {
        if (type != AttackType.Basic || _stacks >= _maxStacks) return;

        _stacks++;
        Player.AddAttackSpeed(_speedPerStack);
        if (_stacks == _maxStacks)
        {
            SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 1.4f, 0.6f);
            FloatingTextManager.Instance.ShowItemEffect($"공격속도 +{_speedPerStack * _maxStacks * 100f:0}%!",
                                                        TextColor, Player.transform.position);
        }
    }

    private void HandleDamaged()
    {
        if (_stacks == 0) return;
        Player.AddAttackSpeed(-_speedPerStack * _stacks);
        _stacks = 0;
        FloatingTextManager.Instance.ShowItemEffect("북소리가 멈췄다", new Color(0.7f, 0.7f, 0.75f), Player.transform.position);
    }
}
