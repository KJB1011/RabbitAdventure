using System.Collections;
using UnityEngine;

/// <summary>
/// 연습방 (게임 시작 전 준비하는 곳, 노드 0).
/// - 가운데 위·아래: 허수아비 2개 (때리면 각각 DPS 측정)
/// - 왼쪽 위: 공격하는 허수아비 (받아치기·회피 연습용, 맞아도 체력은 줄지 않는다)
/// - 오른쪽 위 바닥: 조작법 안내판 (UIControlsGuide)
/// - 오른쪽 포털: 모든 플레이어가 머무르면 게임 시작 (= 이 노드 완료)
/// - 오른쪽 포털 아래 (테스트용): IngameManager 디버그 버튼을 누르면 나타나고, 모든 플레이어가 머무르면 고른 스테이지(2·3스테이지)부터 시작
/// - 왼쪽 포털: 이 화면의 플레이어가 머무르면 캐릭터 선택 창 (인게임에 처음 들어왔을 때는 플레이어가 등장하기 전에 바로 열린다)
/// 전투가 아니므로 골드는 쌓이지 않는다.
/// </summary>
public class PracticeNode : NodeBase
{
    [Tooltip("연습방 허수아비들 (위·아래 두 개)")]
    [SerializeField] EnemyTrainingDummy[] _dummies = new EnemyTrainingDummy[0];
    [Tooltip("공격하는 허수아비 (F키로 공격 켜기·끄기). 비우면 없음")]
    [SerializeField] EnemyAttackDummy _attackDummyPrefab;
    [SerializeField] Vector2 _attackDummyPos = new Vector2(-3f, 2.6f);
    [Tooltip("조작법 안내판의 가운데 위치 (월드 좌표)")]
    [SerializeField] Vector2 _guidePos = new Vector2(6.5f, 3.9f);
    [SerializeField] ExitPortal _startPortal;       // 오른쪽 (IngameManager의 출구 포털과 같은 것을 써도 된다)
    [SerializeField] ExitPortal _characterPortal;   // 왼쪽
    [SerializeField] UICharacterSelect _characterSelect;
    [SerializeField] string _startLabel = "머무르면 게임 시작";
    [Header("스테이지 바로가기 (테스트용)")]
    [Tooltip("모든 플레이어가 머무르면 지정한 스테이지의 첫 노드로 바로 간다 (비우면 없음)")]
    [SerializeField] ExitPortal _stageSkipPortal;
    [Tooltip("바로 갈 스테이지 (0 = 1스테이지, 1 = 2스테이지)")]
    [SerializeField] int _skipToStage = 1;
    [SerializeField] string _skipLabel = "머무르면 2스테이지로";
    [Tooltip("인게임에 처음 들어왔을 때 캐릭터 선택 창부터 띄울지")]
    [SerializeField] bool _openSelectOnFirstStart = true;

    bool _firstSelectShown;

    // 오른쪽 포털로 이미 나가기를 끝냈으므로 IngameManager가 포털을 또 열지 않게
    public override bool UsesOwnExitPortal => true;

    bool _isRunning;

    protected override void OnNodeStart()
    {
        _isRunning = true;
        _skipOpened = false;
        foreach (var dummy in _dummies)
        {
            if (dummy == null) continue;
            dummy.gameObject.SetActive(true);
            dummy.ResetRecord();
        }
        if (_attackDummy == null && _attackDummyPrefab != null)
            _attackDummy = Instantiate(_attackDummyPrefab, _attackDummyPos, Quaternion.identity, transform);
        if (_attackDummy != null) _attackDummy.gameObject.SetActive(true);
        if (_guide == null) _guide = UIControlsGuide.Create(transform, _guidePos);
        _guide.gameObject.SetActive(true);
        OpenStartPortal();
        OpenCharacterPortal();
    }

    EnemyAttackDummy _attackDummy;
    UIControlsGuide _guide;

    // ── 스테이지 바로가기 ─────────────────────────────────────
    bool _skipOpened; // 디버그 버튼으로 연 뒤인지 (캐릭터를 바꾸면 다시 열어 준다)

    /// <summary>
    /// 스테이지 바로가기 포털을 연다 (IngameManager 디버그 버튼). 연습방이 진행 중일 때만 열린다.
    /// stage: 바로 갈 스테이지 (0부터, 1 = 2스테이지). 음수면 인스펙터에 정해 둔 스테이지
    /// </summary>
    public bool DebugOpenSkipPortal(int stage = -1)
    {
        if (!_isRunning || _stageSkipPortal == null) return false;
        if (stage > 0)
        {
            _skipToStage = stage;
            _skipLabel = $"머무르면 {stage + 1}스테이지로";
        }
        _skipOpened = true;
        OpenSkipPortal();
        return true;
    }

    void OpenSkipPortal()
    {
        if (_stageSkipPortal == null || PlayerTF == null) return;
        _stageSkipPortal.SetLabel(_skipLabel);
        _stageSkipPortal.OpenForAll(OnSkipEntered);
    }

    void OnSkipEntered()
    {
        IngameManager.Instance.SkipToStage(_skipToStage); // 이 노드가 끝나면 1스테이지 대신 그 스테이지로
        if (_startPortal != null) _startPortal.Close();
        OnStartEntered();
    }

    /// <summary>
    /// 인게임에 처음 들어왔을 때 캐릭터 선택 창을 띄울지 (IngameManager 인트로에서 플레이어가 등장하기 전에 확인).
    /// 이 노드는 아직 꺼져 있을 때 불리므로 코루틴 없이 창만 연다.
    /// </summary>
    public bool TryOpenFirstSelect(System.Action onClosed)
    {
        if (!_openSelectOnFirstStart || _firstSelectShown || _characterSelect == null) return false;
        _firstSelectShown = true;
        _characterSelect.Open(onClosed, mustChoose: true); // 골라야만 닫힌다
        return true;
    }

    Transform PlayerTF => IngameManager.Instance.Player != null ? IngameManager.Instance.Player.transform : null;

    // ── 오른쪽: 게임 시작 ─────────────────────────────────────
    void OpenStartPortal()
    {
        if (_startPortal == null || PlayerTF == null) return;
        _startPortal.SetLabel(_startLabel);
        _startPortal.OpenForAll(OnStartEntered); // 모든 플레이어가 모이면 출발
    }

    void OnStartEntered()
    {
        _isRunning = false;
        _startPortal.SetLabel(null); // 이후 노드에서는 원래 문구("다음 구역으로")
        if (_characterPortal != null) _characterPortal.Close();
        if (_stageSkipPortal != null) _stageSkipPortal.Close();
        if (_guide != null) _guide.gameObject.SetActive(false);
        foreach (var dummy in _dummies)
            if (dummy != null) dummy.gameObject.SetActive(false);
        if (_attackDummy != null)
        {
            _attackDummy.StopAttack();
            _attackDummy.gameObject.SetActive(false);
        }
        Complete();
    }

    // ── 왼쪽: 캐릭터 선택 ─────────────────────────────────────
    void OpenCharacterPortal()
    {
        if (_characterPortal == null || PlayerTF == null) return;
        _characterPortal.Open(PlayerTF, () =>
        {
            if (_characterSelect != null) _characterSelect.Open(OnCharacterWindowClosed);
            else OnCharacterWindowClosed();
        });
    }

    void OnCharacterWindowClosed()
    {
        if (!_isRunning) return;
        // 캐릭터가 바뀌었으면 포털이 쫓던 플레이어도 바뀌었으므로 오른쪽 포털도 새 플레이어로 다시 연다
        OpenStartPortal();
        if (_skipOpened) OpenSkipPortal();
        StartCoroutine(ReopenCharacterPortalWhenAway());
    }

    // 왼쪽 포털 안에 서 있는 채로 다시 열면 곧바로 또 선택 창이 열리므로, 포털 밖으로 나간 뒤에 연다
    IEnumerator ReopenCharacterPortalWhenAway()
    {
        while (_isRunning && PlayerTF != null && _characterPortal != null &&
               Vector2.Distance(PlayerTF.position, _characterPortal.transform.position) < _characterPortal.Radius + 0.4f)
            yield return null;

        if (_isRunning) OpenCharacterPortal();
    }

    void OnDisable()
    {
        _isRunning = false;
    }
}
