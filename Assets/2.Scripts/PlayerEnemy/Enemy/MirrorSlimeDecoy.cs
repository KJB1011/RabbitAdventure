using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>거울 슬라임의 분신: 맞으면 깜빡이기만 하고 피해를 받지 않는다</summary>
public class MirrorSlimeDecoy : EnemyController
{
    Vector3 _baseScale;
    Tween _blink;

    public override bool IsDecoy => true;

    EnemyAttack _ownerAttack; // 경고선은 진짜의 것을 빌려 쓴다 (경고선 유무로 진짜가 드러나지 않게)

    public void Init(SpriteRenderer original, Vector3 baseScale, EnemyAttack ownerAttack)
    {
        var sr = GetComponentInChildren<SpriteRenderer>();
        SetCharSprite(sr);
        sr.flipX = original.flipX;
        _baseScale = baseScale;
        _ownerAttack = ownerAttack;
        sr.transform.localScale = baseScale;
        _totalHp = _nowHp = 1;
        RegisterDecoy(true);
    }

    // 진짜처럼 쏜다 (경고선 없이 탄만 — 진짜의 경고선과 같은 때에 나간다)
    public void FireFan(Vector2 target, int count, float spread, float speed)
    {
        StartCoroutine(FireFanRoutine(target, count, spread, speed));
    }

    IEnumerator FireFanRoutine(Vector2 target, int count, float spread, float speed)
    {
        FaceTo(target);
        Vector2 from = transform.position;
        Vector2 aim = (target - from).normalized;
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        var warns = new List<BulletTelegraph>();
        for (int i = 0; i < count; i++)
        {
            float a = (baseAngle + (count > 1 ? -spread * 0.5f + spread / (count - 1) * i : 0f)) * Mathf.Deg2Rad;
            var w = _ownerAttack != null ? _ownerAttack.ShowLine(from, new Vector2(Mathf.Cos(a), Mathf.Sin(a))) : null;
            if (w != null) warns.Add(w);
        }
        yield return new WaitForSeconds(0.8f);
        foreach (var w in warns) if (_ownerAttack != null) _ownerAttack.HideLine(w);
        for (int i = 0; i < count; i++)
        {
            float a = (baseAngle + (count > 1 ? -spread * 0.5f + spread / (count - 1) * i : 0f)) * Mathf.Deg2Rad;
            VFXManager.Instance.FireBullet(_ownerAttack != null ? _ownerAttack.BulletId : "VFX/TestBullet", from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed);
        }
    }

    /// <summary>진짜 쪽으로 흘러가 합쳐지며 사라진다</summary>
    public void MergeInto(Vector2 pos, float time)
    {
        StopAllCoroutines();
        RegisterDecoy(false);
        IsDead = true;
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        transform.DOMove(pos, time).SetEase(Ease.InQuad);
        if (CharSprite != null) CharSprite.transform.DOScale(Vector3.zero, time).SetEase(Ease.InQuad);
        Destroy(gameObject, time + 0.05f);
    }

    // 맞으면: 반투명하게 깜빡이고 살짝 출렁인다
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (IsDead || CharSprite == null) return;
        _blink?.Kill(true);
        var sr = CharSprite;
        _blink = DOTween.Sequence()
            .Append(sr.DOFade(0.25f, 0.06f))
            .Append(sr.DOFade(1f, 0.06f))
            .SetLoops(2)
            .OnKill(() => { if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, 1f); });
        sr.transform.DOKill(true);
        sr.transform.localScale = _baseScale;
        sr.transform.DOPunchScale(new Vector3(_baseScale.x * 0.12f, -_baseScale.y * 0.12f, 0f), 0.2f, 2, 0.5f);
    }

    protected override void Die() { }

    void OnDisable() => RegisterDecoy(false);

    void OnDestroy()
    {
        RegisterDecoy(false);
        _blink?.Kill();
        transform.DOKill();
        if (CharSprite != null) { CharSprite.DOKill(); CharSprite.transform.DOKill(); }
    }
}
