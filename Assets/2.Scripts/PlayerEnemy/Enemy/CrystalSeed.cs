using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>수정 전갈이 던지는 씨앗: 맞혀서 부술 수 있고, 시간 안에 못 부수면 가시밭이 된다</summary>
public class CrystalSeed : EnemyController
{
    EnemyCrystalScorpion _owner;
    int _hp;
    GameObject _warn;
    bool _landed;

    protected override System.Collections.Generic.List<GameObject> SpawnedObjects
        => _warn != null ? new System.Collections.Generic.List<GameObject> { _warn } : null;

    public void Init(EnemyCrystalScorpion owner, int hp)
    {
        _owner = owner;
        _hp = hp;
        _totalHp = _nowHp = hp;
        SetCharSprite(GetComponentInChildren<SpriteRenderer>());
    }

    public void Land(float bloomTime, float radius)
    {
        _landed = true;
        int layer = CharSprite != null ? CharSprite.sortingLayerID : 0;
        _warn = EnemyFx.WarnCircle(transform.position, radius, new Color(0.45f, 0.9f, 1f), layer, bloomTime);
        if (CharSprite != null)
            CharSprite.transform.DOScale(CharSprite.transform.localScale * 1.25f, 0.35f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        VFXManager.Instance.Play("HitSpark", transform.position);
        StartCoroutine(BloomRoutine(bloomTime));
    }

    IEnumerator BloomRoutine(float time)
    {
        yield return new WaitForSeconds(time);
        if (IsDead) yield break;
        IsDead = true;
        if (_owner != null) _owner.Bloom(transform.position);
        Remove();
    }

    // 피해: HP바·전투 기록과 상관없이 자기 체력만 깎는다
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || damage <= 0) return;
        _hp -= damage;
        if (CharSprite != null) IngameManager.Instance.Flash(CharSprite, 0.05f);
        if (_hp <= 0) Die();
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (_owner != null) _owner.OnSeedBroken(transform.position);
        Remove();
    }

    void Remove()
    {
        StopAllCoroutines();
        if (_warn != null) { DOTween.Kill(_warn); Destroy(_warn); }
        transform.DOKill();
        if (CharSprite != null) CharSprite.transform.DOKill();
        if (TryGetComponent(out EnemyDebuffs debuffs)) debuffs.ClearAll();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (_warn != null) Destroy(_warn);
    }
}
