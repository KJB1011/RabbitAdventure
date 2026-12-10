using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 이 화면의 플레이어(IngameManager.Player)가 보유한 아티팩트를 관리합니다.
/// 아티팩트 획득/제거와 효과 활성화/비활성화를 담당하며,
/// 효과의 코루틴 실행 주체 역할도 합니다.
/// (멀티플레이에서는 플레이어마다 자기 화면의 ArtifactManager가 자기 아티팩트를 관리하는 것을 전제로 한다)
/// </summary>
public class ArtifactManager : MonoBehaviour
{
    public static ArtifactManager Instance { get; private set; }

    [Tooltip("최대 보유 개수 (상태 패널의 아티팩트 칸 수)")]
    [SerializeField] private int _maxArtifacts = 8;

    [Tooltip("게임에 등장하는 모든 아티팩트 (상자 보상에서 이 중 아직 없는 것을 뽑는다)")]
    [SerializeField] private ArtifactSO[] _allArtifacts = new ArtifactSO[0];

    private readonly Dictionary<ArtifactSO, ArtifactEffect> _activeEffects = new();
    private readonly List<ArtifactSO> _ownedOrder = new(); // 획득한 순서 (Dictionary는 순서를 보장하지 않으므로 따로 기록)
    private PlayerController _player;

    /// <summary>보유 중인 아티팩트 (획득한 순서대로)</summary>
    public IReadOnlyList<ArtifactSO> OwnedArtifacts => _ownedOrder;

    public int MaxArtifacts => _maxArtifacts;

    /// <summary>게임에 등장하는 모든 아티팩트 (순서 = 디버그 번호. 새 아티팩트는 끝에 추가해서 번호가 밀리지 않게)</summary>
    public IReadOnlyList<ArtifactSO> AllArtifacts => _allArtifacts;

    /// <summary>칸이 가득 찼으면 더 얻을 수 없다</summary>
    public bool IsFull => _ownedOrder.Count >= _maxArtifacts;

    /// <summary>아티팩트를 얻거나 잃었을 때 알림 (UI 갱신용)</summary>
    public event System.Action OnArtifactsChanged;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnemyDebuffs.BonusPerDebuff = 0f; // 전 판에서 남은 아티팩트 효과(사냥꾼의 눈) 초기화
    }

    public void SetPlayer(PlayerController player)
    {
        _player = player;

        foreach (var effect in _activeEffects.Values)
        {
            effect.Deactivate();
            effect.Activate(_player, this);
        }
    }

    /// <summary>
    /// 아티팩트를 획득합니다. (상자 보상 선택 창 UIArtifactChoice, 디버그 버튼)
    /// </summary>
    public bool Acquire(ArtifactSO data)
    {
        if (data == null || _activeEffects.ContainsKey(data))
        {
            Debug.Log($"[Artifact] 획득 불가 (없음 또는 보유 중): {data?.artifactName}");
            return false;
        }
        if (IsFull)
        {
            Debug.Log($"[Artifact] 획득 불가 (최대 {_maxArtifacts}개): {data.artifactName}");
            return false;
        }

        var effect = data.CreateEffect();
        effect.Activate(_player, this);
        _activeEffects[data] = effect;
        _ownedOrder.Add(data);

        Debug.Log($"[Artifact] 획득: {data.artifactName}");
        OnArtifactsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 아티팩트를 제거합니다.
    /// </summary>
    public void Remove(ArtifactSO data)
    {
        if (!_activeEffects.TryGetValue(data, out var effect)) return;

        effect.Deactivate();
        _activeEffects.Remove(data);
        _ownedOrder.Remove(data);
        Debug.Log($"[Artifact] 제거: {data.artifactName}");
        OnArtifactsChanged?.Invoke();
    }

    public bool HasArtifact(ArtifactSO data) => _activeEffects.ContainsKey(data);

    /// <summary>
    /// 아직 갖고 있지 않은 아티팩트 중에서 최대 count개를 겹치지 않게 랜덤으로 뽑는다. (상자 보상 선택용)
    /// </summary>
    public List<ArtifactSO> GetRandomUnowned(int count)
    {
        var pool = new List<ArtifactSO>();
        foreach (var a in _allArtifacts)
            if (a != null && !HasArtifact(a) && !pool.Contains(a))
                pool.Add(a);

        // 앞에서부터 하나씩 남은 것 중 랜덤과 자리를 바꾼다 (피셔-예이츠 섞기) → 앞의 count개만 사용
        int take = Mathf.Min(count, pool.Count);
        for (int i = 0; i < take; i++)
        {
            int j = Random.Range(i, pool.Count);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        pool.RemoveRange(take, pool.Count - take);
        return pool;
    }
}