using DG.Tweening;
using UnityEngine;

/// <summary>
/// 광차 추격전의 갱도 지지대. 땅과 함께 오른쪽에서 왼쪽(보스 쪽)으로 흘러간다.
/// 플레이어가 부수면 자기 레일 위로 쓰러져 잔해가 된다 → 보스가 같은 레일에 있으면 광차가 걸려 크게 그로기가 찬다.
/// 움직임과 충돌 판정은 보스(EnemyMoleMiner)가 한다.
/// </summary>
public class MinerSupportBeam : EnemyController
{
    EnemyMoleMiner _owner;
    int _hp;
    Sprite _debris;

    /// <summary>서 있는 레일 번호</summary>
    public int Lane { get; private set; }
    /// <summary>부서져 레일 위에 쓰러졌는지</summary>
    public bool Broken { get; private set; }
    /// <summary>보스 광차가 이미 걸렸는지 (한 번만)</summary>
    public bool Used { get; set; }

    public void Init(EnemyMoleMiner owner, int hp, int lane, Sprite debris)
    {
        _owner = owner;
        _hp = hp;
        _totalHp = _nowHp = hp;
        Lane = lane;
        _debris = debris;
        SetCharSprite(GetComponentInChildren<SpriteRenderer>());
    }

    // 피해: HP바·전투 기록과 상관없이 자기 체력만 깎는다
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (Broken || damage <= 0) return;
        _hp -= damage;
        if (CharSprite != null)
        {
            IngameManager.Instance.Flash(CharSprite, 0.05f);
            CharSprite.transform.DOKill(true);
            CharSprite.transform.DOShakePosition(0.12f, 0.08f, 20);
        }
        if (_hp <= 0) Break();
    }

    protected override void Die() => Break();

    void Break()
    {
        if (Broken) return;
        Broken = true;
        IsDead = true; // 더 이상 "살아 있는 적"이 아니다
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;

        // 레일 위로 쓰러진다
        if (CharSprite != null)
        {
            CharSprite.transform.DOKill(true);
            var tf = CharSprite.transform;
            tf.DOLocalRotate(new Vector3(0f, 0f, 90f), 0.25f).SetEase(Ease.InQuad).OnComplete(() =>
            {
                if (CharSprite == null) return;
                CharSprite.sprite = _debris;
                tf.localRotation = Quaternion.identity;
                tf.localPosition = Vector3.down * 0.4f;
                tf.DOPunchScale(new Vector3(0.3f, -0.3f, 0f), 0.25f, 3, 0.5f);
            });
        }
        if (_owner != null) _owner.OnBeamBroken(this);
    }
}
