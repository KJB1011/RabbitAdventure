using System.Collections;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 두더지 광부가 던지는 다이너마이트.
/// 땅에 떨어진 뒤 도화선이 다 타면 터진다 (주변 플레이어 피해).
/// 날아가는 동안은 맞지 않고, 땅에 떨어진 뒤 터지기 전에 플레이어가 한 대라도 때리면 보스 쪽으로 날아가 보스 앞에서 터진다 → 보스의 그로기 게이지가 찬다.
/// 맞아도 피해 숫자·아티팩트 발동은 없다 (분신처럼 취급).
/// </summary>
public class MinerDynamite : EnemyController
{
    static readonly Color Warn = new Color(1f, 0.35f, 0.2f);

    EnemyMoleMiner _owner;
    GameObject _warn;
    float _radius;
    float _returnSpeed;
    bool _landed;   // 땅에 떨어졌는지 (그 전에는 맞지 않는다)
    bool _kicked;
    bool _done;
    float _sparkTimer;
    Tween _blink;

    public override bool IsDecoy => true;

    public void Init(EnemyMoleMiner owner, float radius, float returnSpeed)
    {
        _owner = owner;
        _radius = radius;
        _returnSpeed = returnSpeed;
        _totalHp = _nowHp = 1;
        SetCharSprite(GetComponentInChildren<SpriteRenderer>());
    }

    /// <summary>to까지 포물선으로 날아가 떨어진 뒤 fuse초 뒤에 터진다</summary>
    public void Throw(Vector2 to, float flightTime, float fuse)
    {
        SetHittable(false); // 떨어질 때까지 공격이 그냥 지나간다
        StartCoroutine(ThrowRoutine(to, flightTime, fuse));
    }

    void SetHittable(bool on)
    {
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = on;
    }

    IEnumerator ThrowRoutine(Vector2 to, float flight, float fuse)
    {
        transform.DOJump(to, 2.2f, 1, flight).SetEase(Ease.Linear);
        if (CharSprite != null)
            CharSprite.transform.DORotate(new Vector3(0f, 0f, Random.Range(-720f, -540f)), flight, RotateMode.FastBeyond360);
        yield return new WaitForSeconds(flight);

        _landed = true;
        SetHittable(true);

        int layer = CharSprite != null ? CharSprite.sortingLayerID : 0;
        _warn = EnemyFx.WarnCircle(transform.position, _radius, Warn, layer, fuse);
        _warn.transform.SetParent(transform, true);
        if (CharSprite != null)
        {
            CharSprite.transform.DOKill();
            CharSprite.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-30f, 30f));
            // 도화선이 탈수록 빨갛게 깜빡인다
            _blink = CharSprite.DOColor(new Color(1f, 0.45f, 0.45f), 0.25f).SetLoops(-1, LoopType.Yoyo);
        }
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Fuse", Random.Range(0.95f, 1.1f), 0.5f);

        float t = 0f;
        while (t < fuse)
        {
            if (_blink != null && t > fuse * 0.6f) _blink.timeScale = 2.5f;
            t += Time.deltaTime;
            yield return null;
        }
        Explode();
    }

    void Update()
    {
        if (_done) return;

        // 도화선 불꽃
        _sparkTimer -= Time.deltaTime;
        if (_sparkTimer <= 0f && !_kicked)
        {
            _sparkTimer = 0.18f;
            VFXManager.Instance.Play("HitSpark", transform.position + Vector3.up * 0.25f);
        }

        if (!_kicked) return;

        // 보스에게 날아간다 (보스가 움직여도 따라간다)
        if (_owner == null || _owner.IsDead) { Explode(); return; }
        Vector2 target = _owner.DynamiteTarget;
        Vector2 pos = Vector2.MoveTowards(transform.position, target, _returnSpeed * Time.deltaTime);
        transform.position = pos;
        if (CharSprite != null) CharSprite.transform.Rotate(0f, 0f, -1080f * Time.deltaTime);
        if ((target - pos).sqrMagnitude < 0.6f * 0.6f)
        {
            _done = true;
            _owner.OnDynamiteReturned(this);
            Remove();
        }
    }

    // 한 대라도 맞으면 보스에게 되받아친다
    public override void DamageTaken(int damage, Defines.AttackType? source = null)
    {
        if (!_landed || _done || _kicked) return; // 화면 전체 공격(필살기)은 콜라이더를 보지 않으므로 여기서도 막는다
        _kicked = true;
        StopAllCoroutines();
        transform.DOKill();
        _blink?.Kill();
        if (CharSprite != null) { CharSprite.DOKill(); CharSprite.color = Color.white; }
        if (_warn != null) { DOTween.Kill(_warn); Destroy(_warn); }
        SetHittable(false); // 또 맞지 않게
        VFXManager.Instance.Play("ParryVFX", transform.position);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reflect", 1.1f, 0.9f);
    }

    // 도화선이 다 탔다 → 그 자리에서 터진다
    void Explode()
    {
        if (_done) return;
        _done = true;
        Vector2 at = transform.position;
        EnemyFx.HurtPlayers(at, _radius);
        VFXManager.Instance.Play("ExplosionVFX", at);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Dynamite", Random.Range(0.95f, 1.1f), 0.8f);
        IngameManager.Instance.ShakeCamera(0.15f, 0.15f);
        Remove();
    }

    protected override void Die() => Explode();

    /// <summary>폭발 없이 사라진다 (보스가 그로기·페이즈 전환·사망할 때)</summary>
    public void Defuse()
    {
        if (_done) return;
        _done = true;
        VFXManager.Instance.Play("DashDustVFX", transform.position);
        Remove();
    }

    void Remove()
    {
        StopAllCoroutines();
        _blink?.Kill();
        transform.DOKill();
        if (CharSprite != null) { CharSprite.DOKill(); CharSprite.transform.DOKill(); }
        if (_warn != null) { DOTween.Kill(_warn); Destroy(_warn); }
        IsDead = true;
        gameObject.SetActive(false); // Destroy는 프레임 끝이므로 "살아 있는 적"으로 세지 않게 먼저 끈다
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        _blink?.Kill();
        if (_warn != null) Destroy(_warn);
    }
}
