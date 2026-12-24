using UnityEngine;

/// <summary>
/// 풀에서 꺼내 쓰는 이펙트. 재생이 끝나면 스스로 풀로 돌아간다.
/// - 파티클 이펙트: 모든 파티클이 사라지면 여기서 알아서 돌려보낸다.
/// - 그림(스프라이트) 이펙트: 끝나는 때를 여기서 알 수 없으므로, 각 스크립트가 다 사라진 뒤 ReturnNow()를 부른다.
/// - 반복 재생 이펙트처럼 끝나지 않는 것은 최대 시간이 지나면 돌려보낸다.
/// </summary>
public class PooledVFX : MonoBehaviour
{
    // 막 재생한 파티클을 "이미 끝났다"고 잘못 보지 않도록, 이 시간이 지난 뒤부터 확인한다
    const float MinPlayTime = 0.05f;

    private ParticleSystem[] _systems;
    private Vector3 _baseScale;         // 프리팹의 원래 크기
    private System.Action _onComplete;  // 풀로 돌려보내는 동작 (비어 있으면 재생 중이 아님)
    private float _elapsed;
    private float _maxLifetime;

    void Awake()
    {
        _systems = GetComponentsInChildren<ParticleSystem>(true);
        _baseScale = transform.localScale;
    }

    public void PlayAndScheduleReturn(float maxLifetime, System.Action onComplete)
    {
        foreach (var ps in _systems) ps.Play();
        _onComplete = onComplete;
        _maxLifetime = maxLifetime;
        _elapsed = 0f;
    }

    void Update()
    {
        if (_onComplete == null) return;

        _elapsed += Time.deltaTime;
        if (_elapsed >= _maxLifetime || (_elapsed >= MinPlayTime && ParticlesFinished()))
            ReturnNow();
    }

    // 파티클이 없는 이펙트는 여기서 판단하지 않는다 (false)
    bool ParticlesFinished()
    {
        if (_systems.Length == 0) return false;

        foreach (var ps in _systems)
            if (ps.IsAlive(false)) return false;
        return true;
    }

    /// <summary>지금 바로 풀로 돌려보낸다 (다 보인 그림 이펙트, 도중에 끄는 이펙트, 로딩 중 미리 그려 본 이펙트)</summary>
    public void ReturnNow()
    {
        var callback = _onComplete; // 두 번 돌려보내지 않게 비워 두고 부른다
        _onComplete = null;
        callback?.Invoke();

        transform.localScale = _baseScale; // 쓰는 쪽에서 키운 크기가 다음 재생에 남지 않게
        gameObject.SetActive(false);
    }
}
