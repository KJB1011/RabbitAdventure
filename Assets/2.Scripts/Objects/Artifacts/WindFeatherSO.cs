using System.Collections;
using UnityEngine;

[CreateAssetMenu(menuName = "Artifact/Wind Feather", fileName = "WindFeather")]
public class WindFeatherSO : ArtifactSO
{
    [SerializeField] float _attackSpeedBonus = 0.5f;
    [SerializeField] float _duration = 3f;

    public override ArtifactEffect CreateEffect() => new Artifact_WindFeather(_attackSpeedBonus, _duration);
}

/// <summary>
/// 바람 깃털: 대쉬가 끝나면 잠깐 동안 공격속도가 크게 오른다. 효과 중에 다시 대쉬하면 시간이 처음부터 다시 흐른다
/// </summary>
public class Artifact_WindFeather : ArtifactEffect
{
    private readonly float _bonus;
    private readonly float _duration;

    private Coroutine _routine;
    private float _endTime;
    private bool _active;

    public Artifact_WindFeather(float bonus, float duration)
    {
        _bonus = bonus;
        _duration = duration;
    }

    protected override void OnActivate() => Player.OnDashEnded += HandleDashEnded;

    protected override void OnDeactivate()
    {
        Player.OnDashEnded -= HandleDashEnded;
        StopRoutine(_routine);
        _routine = null;
        EndBuff();
    }

    private void HandleDashEnded()
    {
        _endTime = Time.time + _duration;
        if (_active) return; // 이미 켜져 있으면 시간만 늘린다

        _active = true;
        Player.AddAttackSpeed(_bonus);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 1.6f, 0.4f);
        FloatingTextManager.Instance.ShowItemEffect($"공격속도 +{_bonus * 100f:0}%", new Color(0.6f, 0.95f, 0.85f), Player.transform.position);
        _routine = StartRoutine(BuffRoutine());
    }

    private IEnumerator BuffRoutine()
    {
        while (Time.time < _endTime) yield return null;
        _routine = null;
        EndBuff();
    }

    private void EndBuff()
    {
        if (!_active) return;
        _active = false;
        if (Player != null) Player.AddAttackSpeed(-_bonus);
    }
}
