using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>수정 여왕의 공명 수정: 하나라도 서 있으면 여왕에게 보호막이 생긴다. 자기 체력만 있고 HP바·골드와는 상관없다</summary>
public class ResonanceCrystal : EnemyController
{
    EnemyCrystalQueen _owner;
    int _hp;
    bool _ready; // 다 자라기 전에는 맞지 않는다
    Vector3 _baseScale;
    Tween _punch;

    /// <summary>여왕과 잇는 공명 줄 (여왕이 매 프레임 위치를 맞춘다)</summary>
    public LineRenderer Tether { get; private set; }

    public void Init(EnemyCrystalQueen owner, int hp, float growTime, LineRenderer tether)
    {
        _owner = owner;
        _hp = hp;
        _totalHp = _nowHp = hp;
        Tether = tether;
        SetCharSprite(GetComponentInChildren<SpriteRenderer>());
        var tf = CharSprite.transform;
        _baseScale = tf.localScale;
        tf.localScale = new Vector3(_baseScale.x * 0.5f, 0f, 1f);
        tf.DOScale(_baseScale, growTime).SetEase(Ease.OutBack).OnComplete(() => _ready = true);
    }

    /// <summary>공명 파동 전에 빛이 모이는 연출</summary>
    public void Charge(float time)
    {
        if (CharSprite == null || !_ready) return;
        _punch?.Kill(true);
        CharSprite.transform.localScale = _baseScale;
        _punch = CharSprite.transform.DOPunchScale(new Vector3(_baseScale.x * 0.15f, _baseScale.y * 0.1f, 0f), time, 3, 0.5f);
        IngameManager.Instance.Flash(CharSprite, time * 0.5f);
    }

    // 피해: 여왕 HP바·전투 기록과 상관없이 자기 체력만 깎는다
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || !_ready || damage <= 0) return;
        _hp -= damage;
        if (CharSprite != null)
        {
            IngameManager.Instance.Flash(CharSprite, 0.05f);
            _punch?.Kill(true);
            CharSprite.transform.localScale = _baseScale;
            _punch = CharSprite.transform.DOPunchScale(new Vector3(_baseScale.x * 0.1f, -_baseScale.y * 0.06f, 0f), 0.15f, 2, 0.5f);
        }
        if (_hp <= 0) Die();
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (_owner != null) _owner.OnCrystalBroken(this);
        if (TryGetComponent(out EnemyDebuffs debuffs)) debuffs.ClearAll();
        gameObject.SetActive(false); // 같은 프레임에 "남은 적"으로 세지 않게
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        _punch?.Kill();
        transform.DOKill();
        if (CharSprite != null) CharSprite.transform.DOKill();
        if (Tether != null) Destroy(Tether.gameObject);
    }
}
