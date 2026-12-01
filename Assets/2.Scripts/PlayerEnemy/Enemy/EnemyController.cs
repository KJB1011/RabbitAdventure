using UnityEngine;
using System.Collections;

/// <summary>
/// 모든 Enemy의 초기화, 이동, 표적(플레이어) 고르기를 담당합니다.
///
/// 표적: 여러 플레이어 중 쓰러지지 않은 플레이어를 무작위로 고른다.
///   - 각 적은 패턴을 시작할 때마다 ChooseTarget()으로 새로 고른다 (패턴 하나 동안은 같은 플레이어를 노린다)
///   - 노리던 플레이어가 쓰러지면 PlayerTF를 읽는 순간 남은 플레이어 중에서 다시 고른다
///   - 살아 있는 플레이어가 없으면 PlayerTF는 null (패턴들은 null이면 공격을 건너뛴다)
/// </summary>
public class EnemyController : EnemyBase
{
    [Header("이동")]
    public float moveDuration = 1.5f;

    PlayerController _target;
    protected EnemyAttack _attack;

    /// <summary>지금 노리는 플레이어 (쓰러졌으면 다시 고른다, 아무도 없으면 null)</summary>
    public PlayerController Target
    {
        get
        {
            if (_target == null || !_target.IsAlive) ChooseTarget();
            return _target;
        }
    }

    /// <summary>지금 노리는 플레이어의 Transform (없으면 null) — 패턴에서 위치를 읽을 때 사용</summary>
    protected Transform PlayerTF => Target != null ? Target.transform : null;

    /// <summary>쓰러지지 않은 플레이어 중 무작위로 표적을 새로 고른다 (패턴을 시작할 때 호출)</summary>
    public void ChooseTarget() => _target = PlayerController.GetRandomAlive();

    /// <summary>표적을 직접 정한다 (듀오처럼 두 적이 같은 플레이어를 협공할 때)</summary>
    public void SetTarget(PlayerController target) => _target = target;

    protected virtual void Awake()
    {
        _attack = GetComponent<EnemyAttack>();
    }

    /// <summary>표적 플레이어를 바라본다 (공격을 시작할 때 호출)</summary>
    public void FacePlayer()
    {
        if (PlayerTF != null) FaceTo(PlayerTF.position);
    }

    /// <summary>표적 플레이어 위치 (없으면 null) — 외부(노드 등)에서 패턴을 조립할 때 사용</summary>
    public Vector2? PlayerPos => PlayerTF != null ? (Vector2)PlayerTF.position : null;

    protected void InitEnemy(int hp)
    {
        _totalHp = hp;
        _nowHp = hp;
        IsDead = false;
    }

    // 특정 위치로 부드럽게 이동
    public IEnumerator MoveToPosition(Vector2 targetPosition)
    {
        Vector2 startPosition = transform.position;
        float elapsed = 0f;
        FaceTo(targetPosition); // 이동하는 쪽을 본다 (공격할 때는 다시 플레이어를 본다)

        while (elapsed < moveDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / moveDuration);
            float smoothT = 1f - Mathf.Pow(1f - t, 3f);
            transform.position = Vector2.Lerp(startPosition, targetPosition, smoothT);
            yield return null;
        }

        transform.position = targetPosition;
    }
}
