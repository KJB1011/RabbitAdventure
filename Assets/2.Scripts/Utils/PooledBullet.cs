using UnityEngine;

/// <summary>
/// 풀에서 꺼내져 사용되는 탄환 하나를 담당하는 스크립트
/// 이동, 수명 관리를 처리합니다. (피격 판정은 PlayerHitbox 에서)
/// 발사한 뒤 필요하면 가속(SetAcceleration), 벽 반사(SetBounce), 크기(SetScale)를 덧붙인다.
/// 풀에서 다시 꺼낼 때(Launch) 모두 기본값으로 돌아간다.
/// </summary>
public class PooledBullet : MonoBehaviour
{
    private Vector2 _velocity;
    private System.Action<PooledBullet> _releaseCallback;
    private float _remainingLife;   // 코루틴 대신 타이머 — 발사마다 할당 없음
    private bool _released;

    // 덧붙는 움직임 (기본은 없음)
    private Vector2 _acceleration;
    private int _bouncesLeft;
    private Vector2 _bounceMin, _bounceMax;
    private Vector3 _baseScale;
    private bool _hasBaseScale;

    public void Launch(Vector2 velocity, float lifetime,
                       System.Action<PooledBullet> releaseCallback)
    {
        if (!_hasBaseScale) { _baseScale = transform.localScale; _hasBaseScale = true; }
        transform.localScale = _baseScale;
        _acceleration = Vector2.zero;
        _bouncesLeft = 0;

        _velocity = velocity;
        _releaseCallback = releaseCallback;
        _remainingLife = lifetime;
        _released = false;

        FaceVelocity();
    }

    /// <summary>매 초 velocity에 더해지는 가속 (비처럼 점점 빨라지는 탄)</summary>
    public PooledBullet SetAcceleration(Vector2 acceleration)
    {
        _acceleration = acceleration;
        return this;
    }

    /// <summary>min~max 사각형(화면 벽)에 닿으면 count번까지 튕긴다</summary>
    public PooledBullet SetBounce(Vector2 min, Vector2 max, int count = 1)
    {
        _bounceMin = min;
        _bounceMax = max;
        _bouncesLeft = count;
        return this;
    }

    /// <summary>프리팹 크기의 몇 배로 그릴지 (판정도 같이 커진다)</summary>
    public PooledBullet SetScale(float scale)
    {
        transform.localScale = _baseScale * scale;
        return this;
    }

    void FaceVelocity()
    {
        // 이동 방향으로 오브젝트 회전
        float angle = Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    void Update()
    {
        if (_acceleration != Vector2.zero)
        {
            _velocity += _acceleration * Time.deltaTime;
            FaceVelocity();
        }

        transform.Translate(_velocity * Time.deltaTime, Space.World);

        if (_bouncesLeft > 0) Bounce();

        _remainingLife -= Time.deltaTime;
        if (_remainingLife <= 0f)
            ReleaseSelf();
    }

    // 벽 밖으로 나가려 하면 그 축의 속도를 뒤집는다
    void Bounce()
    {
        Vector2 p = transform.position;
        bool hit = false;
        if ((p.x < _bounceMin.x && _velocity.x < 0f) || (p.x > _bounceMax.x && _velocity.x > 0f)) { _velocity.x = -_velocity.x; hit = true; }
        if ((p.y < _bounceMin.y && _velocity.y < 0f) || (p.y > _bounceMax.y && _velocity.y > 0f)) { _velocity.y = -_velocity.y; hit = true; }
        if (!hit) return;
        _bouncesLeft--;
        FaceVelocity();
    }

    // 수명이 다하거나 맞았을 때 풀로 반납
    public void ReleaseSelf()
    {
        if (_released) return;
        _released = true;
        _releaseCallback?.Invoke(this);
    }
}
