using DG.Tweening;
using System.Collections.Generic;
using UnityEngine;
using static Defines;

/// <summary>
/// 플레이어가 날리는 투사체 (기본기 강화: 검기 베기).
/// 정해진 거리만큼 날아가며 닿은 적을 관통해서 한 번씩 벤다.
/// VFXManager의 풀에서 꺼내 쓰고(Play), 꺼낸 직후 Launch로 출발시킨다.
/// (적의 EnemyHitbox는 플레이어 몸에 붙은 공격 판정만 알아보므로, 판정은 여기서 직접 한다)
/// </summary>
public class PlayerProjectile : MonoBehaviour
{
    [SerializeField] SpriteRenderer _sprite;
    [SerializeField] float _fadeTime = 0.1f;   // 다 날아간 뒤 사라지는 시간
    [SerializeField] float _easeTimeRate = 1.5f; // easeOut일 때 비행 시간 배율 (끝에서 느려지는 구간이 보이게)

    PlayerController _owner;
    Vector2 _dir;
    float _speed, _range, _radius, _damageRate, _launchEmpower;
    float _traveled;
    bool _isFlying;
    bool _easeOut;
    float _elapsed, _duration;
    AttackType? _notifyType;
    System.Action<EnemyBase, Vector2> _onHit; // 적을 맞혔을 때 추가 연출 (영검 해방 검기)

    readonly HashSet<EnemyBase> _hitEnemies = new();
    readonly HashSet<ChestObject> _hitChests = new();
    static int _lastHitSoundFrame = -1; // 같은 프레임에 여러 적을 맞혀도 소리는 한 번

    static readonly List<PlayerProjectile> _active = new(); // 지금 켜져 있는 투사체 (한꺼번에 지울 때 사용)

    /// <param name="damageRate">기본 공격력의 몇 배인지 (0.7 = 70%)</param>
    /// <param name="notifyType">적중 알림을 보낼 공격 종류 (null이면 알리지 않음 — 탄막 반사처럼 한꺼번에 많이 날릴 때)</param>
    /// <param name="easeOut">true면 빠르게 출발해서 끝으로 갈수록 느려진다 (날아가는 거리는 같다)</param>
    public void Launch(PlayerController owner, Vector2 dir, float speed, float range, float radius, float damageRate,
                       AttackType? notifyType = AttackType.Basic, System.Action<EnemyBase, Vector2> onHit = null,
                       bool easeOut = false)
    {
        _notifyType = notifyType;
        _onHit = onHit;
        _owner = owner;
        _dir = dir.normalized;
        _speed = speed;
        _range = range;
        _radius = radius;
        _damageRate = damageRate;
        _launchEmpower = owner != null ? owner.AttackEmpowerRate : 1f; // 쏜 순간의 "다음 공격 강화"를 기억
        _traveled = 0f;
        _easeOut = easeOut;
        _elapsed = 0f;
        _duration = Mathf.Max(0.01f, range / Mathf.Max(0.01f, speed) * _easeTimeRate);
        _isFlying = true;
        _hitEnemies.Clear();
        _hitChests.Clear();

        if (_sprite != null)
        {
            _sprite.DOKill();
            var c = _sprite.color; c.a = 1f; _sprite.color = c;
        }
    }

    void Update()
    {
        if (!_isFlying) return;

        float step = _speed * Time.deltaTime;
        if (_easeOut)
        {
            _elapsed += Time.deltaTime;
            float left = 1f - Mathf.Clamp01(_elapsed / _duration);
            step = _range * (1f - left * left * left) - _traveled; // Ease Out Cubic
        }
        transform.position += (Vector3)(_dir * step);
        _traveled += step;
        HitAround();

        if (_easeOut ? _elapsed >= _duration : _traveled >= _range) FadeOut();
    }

    // 판정을 끝내고 서서히 사라진다
    void FadeOut()
    {
        _isFlying = false;
        if (_sprite != null) _sprite.DOFade(0f, _fadeTime).OnComplete(Finish);
    }

    /// <summary>owner가 기본기로 날린 투사체를 거둔다 (필살기를 쓰는 순간. 차징 중에 앞서 쏜 기본기가 맞지 않게)</summary>
    public static void FadeOutBasics(PlayerController owner)
    {
        foreach (var p in _active)
            if (p._isFlying && p._owner == owner && p._notifyType == AttackType.Basic) p.FadeOut();
    }

    /// <summary>날아가는 투사체를 모두 바로 지운다 (노드 재시작)</summary>
    public static void ClearAll()
    {
        for (int i = _active.Count - 1; i >= 0; i--) _active[i].Finish(); // 꺼지면서 목록에서 빠지므로 뒤에서부터
    }

    void OnEnable() => _active.Add(this);

    void HitAround()
    {
        if (_owner == null) return;

        foreach (var hit in HitQuery.TargetsInCircle(transform.position, _radius))
        {
            // 적의 몸(EnemyHitbox)에 닿았을 때만 — 적의 공격 콜라이더나 총알은 무시
            if (hit.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead || !_hitEnemies.Add(enemy)) continue;

                int damage = CalcDamage(out bool isCrit);
                enemy.DamageTaken(damage, _notifyType);
                IngameManager.Instance.Flash(enemy.CharSprite, 0.05f);
                if (_notifyType == AttackType.Special) DamageTextManager.Instance.ShowSpecial(damage, enemy.transform.position);
                else DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);
                VFXManager.Instance.Play("HitSpark", enemy.transform.position, Quaternion.LookRotation(_dir, Vector3.back));
                _onHit?.Invoke(enemy, _dir);
                if (_notifyType.HasValue)
                    _owner.NotifyAttackHit(enemy, _notifyType.Value); // 적중 종류에 맞는 아티팩트 발동

                if (_lastHitSoundFrame != Time.frameCount)
                {
                    _lastHitSoundFrame = Time.frameCount;
                    SoundManager.Instance.PlaySFX("SFX/Player_SwordHit");
                }
                continue;
            }

            var chest = hit.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeSelf && _hitChests.Add(chest))
                chest.TakeDamage(CalcDamage(out _));
        }
    }

    // 날아가는 동안 기본기가 끝나서 "다음 공격 강화"가 사라져도, 쏜 순간의 배율로 계산한다
    int CalcDamage(out bool isCrit)
    {
        float empowerFix = _launchEmpower / Mathf.Max(0.01f, _owner.AttackEmpowerRate);
        return Mathf.Max(1, Mathf.RoundToInt((_notifyType.HasValue ? _owner.DamageReturn(_notifyType.Value, out isCrit) : _owner.DamageReturn(out isCrit)) * _damageRate * empowerFix));
    }

    // 다 사라지면 바로 풀로 (남은 시간 동안 켜져 있지 않게)
    void Finish()
    {
        if (TryGetComponent(out PooledVFX vfx)) vfx.ReturnNow();
    }

    void OnDisable()
    {
        _active.Remove(this);
        _isFlying = false;
        if (_sprite != null) _sprite.DOKill();
    }
}
