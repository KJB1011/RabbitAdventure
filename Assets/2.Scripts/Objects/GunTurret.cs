using DG.Tweening;
using UnityEngine;
using static Defines;

/// <summary>
/// 토끼 총잡이 특수기 강화 "포탑".
/// 정해진 시간 동안 그 자리에 서서, 가장 가까운 적에게 일정 간격으로 유도탄(HomingMissile)을 쏜다.
/// 한 번에 하나만 (새로 설치하면 예전 것은 사라진다). RabbitGunnerSkills가 Spawn으로 만든다.
/// </summary>
public class GunTurret : MonoBehaviour
{
    PlayerController _owner;
    SpriteRenderer _sprite;
    Sprite _missileSprite;
    Material _material;
    float _life, _interval, _damageRate, _fireTimer;

    public static GunTurret Spawn(Vector2 pos, PlayerController owner, Sprite turretSprite, Sprite missileSprite,
                                  Material material, int sortingLayerId, float duration, float interval, float damageRate)
    {
        var go = new GameObject("GunTurret");
        go.transform.position = pos;
        var t = go.AddComponent<GunTurret>();
        t._owner = owner;
        t._missileSprite = missileSprite;
        t._material = material;
        t._life = duration;
        t._interval = interval;
        t._damageRate = damageRate;
        t._fireTimer = 0.3f; // 설치하고 잠깐 뒤 첫 발

        t._sprite = go.AddComponent<SpriteRenderer>();
        t._sprite.sprite = turretSprite;
        if (material != null) t._sprite.sharedMaterial = material;
        t._sprite.sortingLayerID = sortingLayerId;
        t._sprite.sortingOrder = 3;

        // 뿅 하고 나타남
        go.transform.localScale = Vector3.zero;
        go.transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack);
        VFXManager.Instance.Play("BlinkStartVFX", pos);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Reload", 0.8f);
        return t;
    }

    void Update()
    {
        _life -= Time.deltaTime;
        if (_life <= 0f) { Despawn(); return; }

        // 끝나기 직전엔 깜빡임
        if (_life < 1f) _sprite.enabled = Mathf.Sin(_life * 30f) > -0.3f;

        _fireTimer -= Time.deltaTime;
        if (_fireTimer > 0f) return;

        var target = HomingMissile.FindNearestEnemy(transform.position);
        if (target == null) { _fireTimer = 0.1f; return; } // 적이 없으면 기다린다
        _fireTimer = _interval;

        // 적 쪽을 바라보고, 옆으로 살짝 튀어나가듯 발사 → 휘어서 날아간다
        Vector2 toTarget = (Vector2)target.transform.position - (Vector2)transform.position;
        _sprite.flipX = toTarget.x < 0f;
        float side = Random.value < 0.5f ? 1f : -1f;
        Vector2 launchDir = Quaternion.Euler(0f, 0f, side * Random.Range(40f, 70f)) * toTarget.normalized;
        Vector2 muzzle = (Vector2)transform.position + new Vector2(_sprite.flipX ? -0.25f : 0.25f, 0.12f);
        HomingMissile.Launch(muzzle, launchDir, target, _owner, _damageRate, _missileSprite, _material, _sprite.sortingLayerID);

        transform.DOKill(true);
        transform.DOPunchScale(new Vector3(0.2f, -0.15f, 0f), 0.15f, 1);
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Gunshot", 1.5f, 0.35f);
    }

    /// <summary>시간이 다 됐거나 새 포탑으로 바꿀 때</summary>
    public void Despawn()
    {
        if (this == null) return;
        VFXManager.Instance.Play("BlinkStartVFX", transform.position);
        Destroy(gameObject);
    }

    void OnDestroy() => transform.DOKill();
}

/// <summary>
/// 유도탄 (포탑 특수기, 총잡이 기본기 강화). 꼬리(TrailRenderer)를 남기며 목표 쪽으로 휘어 날아가고, 닿은 적에게 피해를 준다.
/// 목표가 먼저 죽으면 가장 가까운 다른 적을 다시 노린다.
/// </summary>
public class HomingMissile : MonoBehaviour
{
    /// <summary>유도탄의 속도·색 (포탑용 기본값 / 총잡이 기본기 유도탄은 더 빠르고 하늘색)</summary>
    public struct Style
    {
        public float speed;          // 초당 이동 거리
        public float turnRate;       // 초당 꺾을 수 있는 각도
        public float lifeTime;       // 아무것도 못 맞히면 사라지는 시간
        public float trailTime;
        public float trailWidth;
        public Color bodyColor;
        public Color trailHead;      // 꼬리 앞쪽 색
        public Color trailTail;      // 꼬리 끝 색

        public static Style Turret => new Style
        {
            speed = 9f, turnRate = 540f, lifeTime = 3f, trailTime = 0.25f, trailWidth = 0.12f,
            bodyColor = new Color(1f, 0.7f, 0.35f),
            trailHead = new Color(1f, 0.85f, 0.4f), trailTail = new Color(1f, 0.4f, 0.15f),
        };
    }

    /// <summary>
    /// 적에게 맞았을 때 직접 처리하고 싶을 때 (총잡이 기본기: 소이탄·퀵 드로우·칼끝 일격 등을 그대로 적용)
    /// (맞은 적, 맞은 콜라이더, 맞은 위치, 날아가던 방향)
    /// </summary>
    public delegate void HitHandler(EnemyBase enemy, Collider2D col, Vector2 point, Vector2 dir);

    const float HitRadius = 0.2f;

    EnemyBase _target;
    PlayerController _owner;
    float _damageRate, _life;
    Vector2 _dir;
    bool _done;
    Style _style;
    HitHandler _onHit;
    SpriteRenderer _sprite;
    TrailRenderer _trail;

    public static void Launch(Vector2 pos, Vector2 dir, EnemyBase target, PlayerController owner, float damageRate,
                              Sprite sprite, Material material, int sortingLayerId)
        => Launch(pos, dir, target, owner, damageRate, sprite, material, sortingLayerId, Style.Turret, null);

    /// <param name="target">처음 노릴 적 (null이면 쏜 방향으로 곧게 날아가다가 근처 적을 찾는다)</param>
    /// <param name="onHit">null이면 기본 처리 (damageRate만큼 피해, 특수기 적중으로 알림)</param>
    public static void Launch(Vector2 pos, Vector2 dir, EnemyBase target, PlayerController owner, float damageRate,
                              Sprite sprite, Material material, int sortingLayerId, Style style, HitHandler onHit)
    {
        var go = new GameObject("HomingMissile");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        var m = go.AddComponent<HomingMissile>();
        m._target = target;
        m._owner = owner;
        m._damageRate = damageRate;
        m._dir = dir.normalized;
        m._style = style;
        m._life = style.lifeTime;
        m._onHit = onHit;

        m._sprite = go.AddComponent<SpriteRenderer>();
        m._sprite.sprite = sprite;
        if (material != null) m._sprite.sharedMaterial = material;
        m._sprite.sortingLayerID = sortingLayerId;
        m._sprite.sortingOrder = 7;
        m._sprite.color = style.bodyColor;

        // 꼬리: 앞쪽 색 → 끝 색으로 옅어지며 가늘어진다
        m._trail = go.AddComponent<TrailRenderer>();
        if (material != null) m._trail.sharedMaterial = material;
        m._trail.sortingLayerID = sortingLayerId;
        m._trail.sortingOrder = 6;
        m._trail.time = style.trailTime;
        m._trail.minVertexDistance = 0.05f;
        m._trail.widthCurve = AnimationCurve.Linear(0f, style.trailWidth, 1f, 0f);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(style.trailHead, 0f), new GradientColorKey(style.trailTail, 1f) },
                  new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        m._trail.colorGradient = g;
    }

    /// <summary>pos에서 가장 가까운 살아 있는 적</summary>
    public static EnemyBase FindNearestEnemy(Vector2 pos)
    {
        EnemyBase best = null;
        float bestDist = float.MaxValue;
        foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
        {
            if (e.IsDead || !e.gameObject.activeInHierarchy) continue;
            float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = e; }
        }
        return best;
    }

    /// <summary>날아가는 유도탄을 모두 바로 지운다 (노드 재시작)</summary>
    public static void ClearAll()
    {
        foreach (var m in FindObjectsByType<HomingMissile>(FindObjectsSortMode.None)) Destroy(m.gameObject);
    }

    void Update()
    {
        if (_done) return;

        _life -= Time.deltaTime;
        if (_life <= 0f) { Finish(); return; }

        // 목표가 죽었으면 다른 적으로
        if (_target != null && (_target.IsDead || !_target.gameObject.activeInHierarchy))
            _target = FindNearestEnemy(transform.position);

        // 목표 쪽으로 조금씩 꺾는다 (목표가 없으면 곧게)
        if (_target != null)
        {
            Vector2 want = ((Vector2)_target.transform.position - (Vector2)transform.position).normalized;
            float angle = Vector2.SignedAngle(_dir, want);
            float maxStep = _style.turnRate * Time.deltaTime;
            _dir = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -maxStep, maxStep)) * _dir;
        }

        // 빠른 탄이 얇은 적을 건너뛰지 않게, 이번 프레임 이동 거리를 짧게 나눠 판정한다
        float move = _style.speed * Time.deltaTime;
        int steps = Mathf.Max(1, Mathf.CeilToInt(move / HitRadius));
        for (int i = 0; i < steps; i++)
        {
            transform.position += (Vector3)(_dir * (move / steps));
            if (CheckHit()) return;
        }
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_dir.y, _dir.x) * Mathf.Rad2Deg);
    }

    // 적의 몸(EnemyHitbox)이나 상자에 닿으면 터진다 (목표가 아니어도 맞은 대상에게)
    bool CheckHit()
    {
        foreach (var col in HitQuery.TargetsInCircle(transform.position, HitRadius))
        {
            if (col.TryGetComponent(out EnemyHitbox _))
            {
                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead) continue;
                Hit(enemy, col);
                return true;
            }
            var chest = col.GetComponentInParent<ChestObject>();
            if (chest != null && chest.gameObject.activeInHierarchy)
            {
                if (_owner != null) chest.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(_owner.DamageReturn() * _damageRate)));
                VFXManager.Instance.Play("MissileHitVFX", transform.position); // 유도탄 착탄 (작은 폭발)
                Finish();
                return true;
            }
        }
        return false;
    }

    void Hit(EnemyBase enemy, Collider2D col)
    {
        VFXManager.Instance.Play("MissileHitVFX", transform.position); // 유도탄 착탄 (작은 폭발)
        if (_onHit != null)
            _onHit(enemy, col, transform.position, _dir); // 피해·이펙트는 쏜 쪽에서
        else
        {
            if (_owner != null)
            {
                int damage = Mathf.Max(1, Mathf.RoundToInt(_owner.DamageReturn(AttackType.Super, out bool isCrit) * _damageRate));
                enemy.DamageTaken(damage, AttackType.Super);
                IngameManager.Instance.Flash(enemy.CharSprite, 0.05f);
                DamageTextManager.Instance.Show(damage, isCrit, enemy.transform.position);
                _owner.NotifyAttackHit(enemy, AttackType.Super);
            }
            VFXManager.Instance.Play("HitSpark", transform.position, Quaternion.LookRotation(_dir, Vector3.back));
        }
        Finish();
    }

    // 몸은 바로 숨기고, 꼬리가 사라질 때까지 기다렸다가 지운다
    void Finish()
    {
        _done = true;
        if (_sprite != null) _sprite.enabled = false;
        if (_trail != null) _trail.emitting = false;
        Destroy(gameObject, _trail != null ? _trail.time : 0f);
    }
}
