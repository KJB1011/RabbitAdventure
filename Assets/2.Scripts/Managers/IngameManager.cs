using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 인게임내에서 게임의 전체적인 진행을 담당합니다.
/// 스테이지마다 정해진 순서의 노드가 있고, 스테이지를 차례로 이어서 진행합니다.
///   1스테이지: 연습방 → 전투 → 상자 → 전투 → 상자 → 중간보스(듀오) → 상점 → 보스
///   2스테이지: 상점 → 전투 → 전투 → 상자 → 중간보스 → 상자 → 보스
///   3스테이지 (마지막): 상점 → 중간보스 → 상자 → 최종보스
/// 마지막 스테이지의 보스까지 끝내면 결과창(클리어)을 띄운다.
/// 내부에서는 모든 스테이지의 노드를 한 줄(_nodes)로 펼쳐서 쓰고, 스테이지가 바뀌는 노드 앞에서 타이틀을 띄운다.
///
/// 여러 플레이어:
///   - Player는 "이 화면의 주인" 플레이어 (UI·상점·아티팩트·보석이 붙는 쪽)
///   - 노드 이동·재시작·부활·게임오버 판정은 PlayerController.All(모든 플레이어)을 대상으로 한다
///   - 한 명이 쓰러져도 남은 플레이어가 있으면 계속 진행하고, 노드를 클리어하면 쓰러진 플레이어를 일으킨다
///   - 모두 쓰러지면 마지막으로 쓰러진 플레이어를 클로즈업 → 시간을 멈추고 결과창 (UIRunResult)
/// </summary>
public class IngameManager : MonoBehaviour
{
    public static IngameManager Instance { get; private set; }

    [System.Serializable]
    public class StageData
    {
        public string name = "1스테이지";
        [Tooltip("타이틀 아래 작은 글씨 (비워도 됨)")]
        public string subtitle = "";
        [Tooltip("이 스테이지의 뒷배경(_stageBackground) 색")]
        public Color backgroundTint = Color.white;
        [Tooltip("뒷배경 그림 (비우면 그대로)")]
        public Sprite backgroundSprite;
        [Tooltip("흐르는 배경 레이어 그림 (BackgroundScroller의 레이어 순서, 비우면 그대로)")]
        public Texture2D[] layerTextures = new Texture2D[0];
        public NodeBase[] nodes = new NodeBase[0];
    }

    [SerializeField] StageData[] _stages = new StageData[0];
    [Tooltip("스테이지마다 색이 바뀌는 뒷배경 (보스 노드가 붉게 물들이는 것과 같은 배경)")]
    [SerializeField] SpriteRenderer _stageBackground;
    [SerializeField] float _stageTitleTime = 2.2f;

    NodeBase[] _nodes;   // 모든 스테이지의 노드를 순서대로 펼친 것
    int[] _nodeStage;    // _nodes[i]가 몇 번째 스테이지인지

    int _skipToStage = -1; // 0 이상이면 지금 노드가 끝난 뒤 그 스테이지의 첫 노드로 (연습방 바로가기 포털)

    /// <summary>지금 노드가 끝나면 다음 노드 대신 stage번째 스테이지(0부터)의 첫 노드로 간다 (테스트용)</summary>
    public void SkipToStage(int stage)
    {
        if (stage > 0 && stage < _stages.Length) _skipToStage = stage;
        else Debug.LogWarning($"[IngameManager] {stage}번 스테이지로 건너뛸 수 없습니다 (스테이지 {_stages.Length}개)");
    }

    public int CurrentStage => _nodeStage != null && _nodeStage.Length > 0 ? _nodeStage[Mathf.Clamp(_currentIndex, 0, _nodeStage.Length - 1)] : 0;

    [Tooltip("고를 수 있는 캐릭터 (첫 번째가 기본 캐릭터)")]
    [SerializeField] CharacterSO[] _characters = new CharacterSO[0];

    [Header("노드 전환")]
    [SerializeField] ExitPortal _exitPortal;            // 클리어 후 오른쪽에 나타나는 출구 포털
    [SerializeField] BackgroundScroller _bgScroller;    // 이동하는 동안 배경을 빠르게 흘려보냄
    [SerializeField] GameObject _countdownUI;
    [SerializeField] TextMeshProUGUI _countdownText;
    [SerializeField] TextMeshProUGUI _maxDamageText;
    [SerializeField] TextMeshProUGUI _avgDPSText;
    [SerializeField] UISlidePanel _countdownPanel;

    [Header("HP Bar")]
    [SerializeField] UIHPBar _uiHpBar;
    [SerializeField] UIHPBar _uiHpBar2; // 적이 두 마리 나올 때 두 번째 적용 (첫 번째 바 바로 아래)

    [Header("골드")]
    [SerializeField] TextMeshProUGUI _goldText;
    /// <summary>코드로 만드는 창(보석 박기 등)에 쓰는 한글 폰트</summary>
    public TMP_FontAsset UIFont => _goldText != null ? _goldText.font : null;
    public int Gold { get; private set; } = 0; // 바꿀 때는 AddGold / SpendGold만 사용 (알림이 빠지지 않게)

    /// <summary>골드가 바뀔 때 알림 (바뀐 뒤의 골드). 아티팩트 등에서 사용</summary>
    public event System.Action<int> OnGoldChanged;

    [Header("인트로 연출")]
    [SerializeField] CanvasGroup _gameUICanvas;    // 인게임 전체 UI의 CanvasGroup
    [SerializeField] float _uiFadeDuration = 2f;   // UI 페이드 인 시간
    [SerializeField] float _playerEnterTime = 1.2f; // 플레이어 등장 시간
    [SerializeField] Vector2 _playerStartPos = new Vector2(-5f, 0f); // 최종 위치
    [SerializeField] Vector2 _playerOffscreen = new Vector2(-20f, 0f); // 시작 위치 (화면 밖)
    [Tooltip("플레이어가 여러 명일 때 서로 겹치지 않게 세로로 벌리는 간격")]
    [SerializeField] float _playerSpacing = 1.5f;
    PlayerController _player;

    [Header("쓰러짐 · 부활")]
    [Tooltip("노드를 클리어했을 때 쓰러진 플레이어가 일어나는 체력 (최대 체력 대비, 최소 1)")]
    [SerializeField, Range(0f, 1f)] float _reviveHpRate = 0.5f;
    bool _isGameOverRunning; // 게임오버 연출이 진행 중이거나 끝났는지 (노드 재시작 전까지)

    int _currentIndex = 0;
    bool _isTransitioning = false;
    float _totalBattleTime = 0f;

    /// <summary>노드가 끝나고 다음 노드로 넘어가는 중인지 (결과창·이동 연출 중)</summary>
    public bool IsTransitioning => _isTransitioning;

    [Tooltip("게임 시작 시 골드")]
    [SerializeField] int _startGold = 30;

    int _goldAtNodeStart; // 지금 노드를 시작할 때의 골드

    [Tooltip("전투 노드를 한 번도 맞지 않고 클리어하면 추가로 주는 골드")]
    [SerializeField] int _noHitBonusGold = 2;
    bool _playerHitInNode; // 이번 노드에서 플레이어가 한 번이라도 맞았는지 (받아치기로 막은 것은 제외)

    /// <summary>플레이어가 실제로 피해를 입었을 때 (PlayerController.DamageTaken이 부른다)</summary>
    public void NotifyPlayerHit(PlayerController player) => _playerHitInNode = true;

    [Tooltip("전투를 끝낸 뒤 보석 보상을 받기까지 기다리는 시간")]
    [SerializeField] float _masteryChoiceDelay = 0.8f;
    [SerializeField] bool _combatGemReward = true; // 일반 전투·중간 보스를 끝낼 때도 보석 고르기 창 (넘기기 가능)

    public bool _isBattle = false;
    public int _maxDamageInNode = 0;
    public int _totalDamage = 0;

    Vector3 _initCamPos;
    float _initOrthoSize;

    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
    MaterialPropertyBlock _flashBlock;
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildNodeList();
    }

    void BuildNodeList()
    {
        var nodes = new List<NodeBase>();
        var stageOf = new List<int>();
        for (int s = 0; s < _stages.Length; s++)
        {
            if (_stages[s] == null || _stages[s].nodes == null) continue;
            foreach (var node in _stages[s].nodes)
            {
                if (node == null) continue;
                nodes.Add(node);
                stageOf.Add(s);
            }
        }
        _nodes = nodes.ToArray();
        _nodeStage = stageOf.ToArray();
    }

    void Update()
    {
        if (_isBattle)
        {
            _totalBattleTime += Time.deltaTime;
            _runBattleTime += Time.deltaTime;
        }
    }

    // ── 런 기록 (결과창용) ──
    // 노드를 재시작해도 되돌리지 않는다 (재도전까지 포함한 이번 런 전체의 기록)
    readonly int[] _runDamageBySource = new int[UIRunResult.SourceCount];
    int _runTotalDamage;
    int _runMaxHit;
    int _runDowns;
    float _runBattleTime;
    float _runStartTime = -1f; // 연습방을 지나 첫 노드를 시작한 실제 시각

    public UIHPBar GetHPBar() => _uiHpBar;
    public UIHPBar GetHPBar2() => _uiHpBar2;

    void Start()
    {
        _flashBlock = new MaterialPropertyBlock();

        var cam = Camera.main;
        if (cam != null)
        {
            _initCamPos = cam.transform.position;
            _initOrthoSize = cam.orthographicSize;
        }

        foreach (var node in _nodes)
            node.gameObject.SetActive(false);

        if (_countdownUI != null) _countdownUI.SetActive(false);
        if (_stages.Length > 0)
        {
            ApplyStageArt(_stages[0]);
            if (_stageBackground != null) _stageBackground.color = _stages[0].backgroundTint;
        }

        SoundManager.Instance?.CrossFadeBGM("BGM/BattleBGM", 1.5f);

        SpawnPlayer();
        AddGold(_startGold);

        StartCoroutine(StartupRoutine());
    }

    // 로딩 화면 뒤에서 준비 → 준비가 끝나면 로딩 화면을 걷고 → 인트로 연출
    private IEnumerator StartupRoutine()
    {
        // 인트로 전 상태로 먼저 숨겨 둔다 (UI 투명, 플레이어 화면 밖)
        if (_gameUICanvas != null) _gameUICanvas.alpha = 0f;
        HideAllPlayersOffscreen();

        yield return StartCoroutine(PrewarmRoutine());

        // 로비에서 넘어왔다면 검은 로딩 화면을 걷는다 (에디터에서 인게임 씬을 바로 실행했다면 없음)
        if (RememberManager.Instance != null)
            yield return StartCoroutine(RememberManager.Instance.HideLoadingRoutine());

        yield return StartCoroutine(IntroRoutine());
    }

    // ── 미리 준비 (Prewarm) ─────────────────────────────────
    // 전투 중 처음 나오는 이펙트·효과음에서 렉이 걸리지 않도록, 로딩 화면 뒤에서 미리 불러와 둔다.
    private IEnumerator PrewarmRoutine()
    {
        // 로딩 화면이 화면을 덮고 있을 때만, 준비한 이펙트를 화면 가운데에서 한 번씩 실제로 그려 본다
        // (덮여 있지 않으면 플레이어 눈에 이펙트가 번쩍 보이므로 만들어 두기만 한다)
        bool hidden = RememberManager.Instance != null && RememberManager.Instance.IsLoadingScreenVisible;
        Vector3? renderAt = null;
        if (hidden && Camera.main != null)
        {
            Vector3 c = Camera.main.transform.position;
            renderAt = new Vector3(c.x, c.y, 0f);
        }

        if (VFXManager.Instance != null)
            yield return VFXManager.Instance.PrewarmRoutine(renderAt);

        if (SoundManager.Instance != null)
            yield return SoundManager.Instance.PreloadRoutine();

        // 실제로 그려 본 이펙트의 카메라 흔들림 등이 끝날 시간을 조금 준다
        if (hidden) yield return new WaitForSecondsRealtime(0.3f);
    }
    // ── 플레이어 · 캐릭터 ─────────────────────────────────────

    /// <summary>이 화면에서 조종 중인 플레이어 (캐릭터를 바꾸면 새 오브젝트로 바뀐다)</summary>
    public PlayerController Player => _player;

    /// <summary>씬의 모든 플레이어 (이 화면의 플레이어 포함, 쓰러진 플레이어 포함)</summary>
    public IReadOnlyList<PlayerController> Players => PlayerController.All;

    // 여러 플레이어가 같은 자리에 겹치지 않게 i번째 플레이어를 세로로 벌린다 (0, -1, +1, -2, +2 … 칸)
    Vector2 SlotOffset(int i)
    {
        int step = (i + 1) / 2;
        float sign = i % 2 == 1 ? -1f : 1f;
        return new Vector2(0f, step * sign * _playerSpacing);
    }

    // 모든 플레이어에게 같은 동작을 동시에 시키고, 모두 끝날 때까지 기다린다
    IEnumerator RunForAllPlayers(System.Func<PlayerController, int, IEnumerator> routine)
    {
        var players = new List<PlayerController>(PlayerController.All); // 도중에 목록이 바뀌어도 안전하게 복사
        var running = new List<Coroutine>();
        for (int i = 0; i < players.Count; i++)
            if (players[i] != null) running.Add(StartCoroutine(routine(players[i], i)));
        foreach (var c in running) yield return c;
    }

    // 인트로 전: 모든 플레이어를 화면 밖에 세워 두고 조작·경계를 끈다
    void HideAllPlayersOffscreen()
    {
        var players = PlayerController.All;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p == null) continue;
            p.SetControllable(false);
            p.SetBoundary(false);
            p.transform.position = _playerOffscreen + SlotOffset(i);
        }
    }

    // 모든 플레이어가 왼쪽 화면 밖에서 각자 자리로 걸어 들어온 뒤, 경계·조작을 켠다
    IEnumerator AllPlayersEnterRoutine()
    {
        yield return RunForAllPlayers((p, i) =>
            PlayerEnterFromLeft(p, _playerOffscreen + SlotOffset(i), _playerStartPos + SlotOffset(i), _playerEnterTime));

        foreach (var p in PlayerController.All)
        {
            if (p == null) continue;
            p.SetBoundary(true);
            p.SetControllable(!p.IsGameOver);
        }
    }

    /// <summary>고를 수 있는 캐릭터 목록 (연습방 캐릭터 선택 창에 나온다)</summary>
    public IReadOnlyList<CharacterSO> Characters => _characters;
    public CharacterSO CurrentCharacter { get; private set; }

    /// <summary>캐릭터를 바꿔서 플레이어 오브젝트가 새로 만들어졌을 때</summary>
    public event System.Action<PlayerController> OnPlayerChanged;

    /// <summary>지금 닉네임 (로비에서 정한 것, 없으면 저장된 값)</summary>
    public string Nickname => RememberManager.Instance != null ? RememberManager.Instance.Nickname : "토끼";

    private void SpawnPlayer()
    {
        // 로비(또는 전에 고른) 캐릭터 → 없으면 목록의 첫 캐릭터
        string savedId = RememberManager.Instance != null ? RememberManager.Instance.SelectedCharacterId : null;
        CharacterSO character = null;
        foreach (var c in _characters)
            if (c != null && c.characterId == savedId) { character = c; break; }
        if (character == null && _characters.Length > 0) character = _characters[0];

        var prefab = character != null ? character.playerPrefab : null;
        if (prefab == null)
        {
            Debug.LogError("[IngameManager] 플레이어 프리팹을 찾을 수 없습니다.");
            return;
        }

        CurrentCharacter = character;
        _player = CreatePlayer(prefab, _playerOffscreen);
    }

    /// <summary>
    /// 캐릭터 교체 (연습방에서 사용). 지금 자리에 새 캐릭터를 만들고 예전 플레이어는 지운다.
    /// 플레이어를 붙잡고 있는 매니저들(아티팩트·보석)은 새 플레이어로 다시 연결한다.
    /// </summary>
    public void ChangeCharacter(CharacterSO character)
    {
        if (character == null || character.playerPrefab == null || character == CurrentCharacter) return;

        Vector3 pos = _player != null ? _player.transform.position : (Vector3)_playerStartPos;
        var old = _player;

        CurrentCharacter = character;
        if (RememberManager.Instance != null) RememberManager.Instance.SelectedCharacterId = character.characterId;

        // 새 플레이어를 먼저 만들고 연결한 뒤 예전 것을 지운다 (아티팩트 해제가 예전 플레이어에게 제대로 되도록)
        _player = CreatePlayer(character.playerPrefab, pos);
        if (old != null) Destroy(old.gameObject);

        // 인트로 전(첫 캐릭터 선택)이라면 새 플레이어도 화면 밖에 그대로 대기 (경계에 끌려 들어오지 않게)
        if (!_introFinished && _player != null)
        {
            _player.SetBoundary(false);
            _player.SetControllable(false);
        }

        VFXManager.Instance.Play("BlinkStartVFX", pos); // 펑 하고 바뀐다
        OnPlayerChanged?.Invoke(_player);
    }

    /// <summary>닉네임 변경 (연습방 캐릭터 선택 창에서). 저장해 두고 머리 위 이름도 바꾼다</summary>
    public void SetNickname(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname)) return;
        if (RememberManager.Instance != null) RememberManager.Instance.SaveNickname(nickname.Trim());
        if (_player != null) _player.SetNameText(Nickname);
    }

    // 플레이어 프리팹을 만들고 매니저들에 연결
    PlayerController CreatePlayer(GameObject prefab, Vector3 pos)
    {
        var go = Instantiate(prefab, pos, Quaternion.identity);
        var player = go.GetComponent<PlayerController>();
        if (player == null)
        {
            Debug.LogError("[IngameManager] Player 프리팹에 PlayerController가 없습니다.");
            return null;
        }

        // ArtifactManager에도 플레이어 연결
        if (ArtifactManager.Instance != null)
            ArtifactManager.Instance.SetPlayer(player);

        // 스킬 보석: 이 화면 플레이어의 보석을 새 플레이어로 옮기고 강화를 다시 붙인다
        player.CharacterId = CurrentCharacter != null ? CurrentCharacter.characterId : null;
        if (SkillGemManager.Instance != null)
            SkillGemManager.Instance.SetPlayer(player);

        player.SetInitChar(Nickname);
        return player;
    }

    // ── 인트로 연출 ───────────────────────────────────────────
    bool _introFinished; // 플레이어가 걸어 들어와 조작을 받은 뒤부터 true

    private IEnumerator IntroRoutine()
    {
        HideAllPlayersOffscreen(); // 경계를 꺼야 화면 밖에 둘 수 있다
        if (_gameUICanvas != null) _gameUICanvas.alpha = 0f;

        // 첫 노드가 연습방이면 (UI가 나오기 전에) 캐릭터부터 고른다 → 그다음 UI가 나오고 고른 캐릭터가 걸어 들어온다
        if (_nodes.Length > 0 && _nodes[0] is PracticeNode practice)
        {
            bool closed = false;
            if (practice.TryOpenFirstSelect(() => closed = true))
            {
                yield return new WaitUntil(() => closed);

                // 캐릭터를 바꿨다면 새 플레이어이므로, 창이 닫히며 풀린 조작·경계를 다시 막고 화면 밖에 둔다
                HideAllPlayersOffscreen();
            }
        }

        // UI 페이드 인
        if (_gameUICanvas != null)
        {
            yield return _gameUICanvas.DOFade(1f, _uiFadeDuration)
                                      .SetUpdate(true)
                                      .WaitForCompletion();
        }
        else
            yield return new WaitForSeconds(_uiFadeDuration);

        // 플레이어 등장 (끝나면 경계·조작을 다시 켠다)
        yield return AllPlayersEnterRoutine();

        _introFinished = true;
        ActivateNode(0);
    }

    private IEnumerator PlayerEnterFromLeft(PlayerController player, Vector2 from, Vector2 to, float duration)
    {
        player.transform.position = from;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / duration), 3f); // EaseOut
            if (player == null) yield break; // 도중에 사라졌을 수 있다 (캐릭터 교체 등)
            player.transform.position = Vector2.Lerp(from, to, t);
            yield return null;
        }

        if (player != null) player.transform.position = to;
    }

    // ── 노드 전환 ─────────────────────────────────────────────
    private void OnNodeComplete()
    {
        bool isBattle = _isBattle;
        _isBattle = false;
        if (_isTransitioning) return;
        StartCoroutine(TransitionRoutine(isBattle));
    }

    private IEnumerator TransitionRoutine(bool isBattle)
    {
        _isTransitioning = true;

        // 전투 노드를 한 번도 맞지 않고 클리어하면 보너스 골드
        if (isBattle && !_playerHitInNode && _noHitBonusGold > 0)
        {
            AddGold(_noHitBonusGold);
            SoundManager.Instance.PlaySFX("SFX/DropCoin");
            if (_player != null && FloatingTextManager.Instance != null)
                FloatingTextManager.Instance.ShowItemEffect($"노 히트! +{_noHitBonusGold}G", new Color(1f, 0.85f, 0.3f), _player.transform.position);
        }

        // 스테이지의 마지막 전투(보스)를 끝냈으면 보석을 하나 받는다 (마지막 스테이지는 게임이 끝나므로 제외)
        bool stageEnd = _currentIndex + 1 < _nodes.Length && _nodeStage[_currentIndex + 1] != _nodeStage[_currentIndex];
        if (isBattle && stageEnd && SkillGemManager.Instance != null)
        {
            yield return new WaitForSeconds(_masteryChoiceDelay); // 마지막 적이 쓰러지는 모습을 잠깐 보여준다
            yield return StartCoroutine(SkillGemManager.Instance.StageRewardRoutine());
        }
        // 그 밖의 전투(일반 전투·중간 보스)를 끝내도 무작위 보석을 하나 받는다
        else if (isBattle && _combatGemReward && _currentIndex + 1 < _nodes.Length && SkillGemManager.Instance != null)
        {
            yield return new WaitForSeconds(_masteryChoiceDelay);
            yield return StartCoroutine(SkillGemManager.Instance.CombatRewardRoutine());
        }

        // 쓰러진 플레이어는 노드를 클리어하면 일어나서 함께 출구 포털로 간다
        ReviveDownedPlayers();

        // 중간 결과창 표시 (전투 노드만. 상자·상점 같은 비전투 노드는 보여줄 기록이 없으므로 생략)
        if (isBattle)
            _countdownPanel.Show();

        if (_maxDamageText != null && isBattle)
        {
            _maxDamageText.enabled = true;
            _maxDamageText.text = $"최고 데미지 : {_maxDamageInNode}";
        }
        if (_avgDPSText != null && isBattle && _totalBattleTime > 0)
        {
            _avgDPSText.enabled = true;
            _avgDPSText.text = $"평균 DPS : {(_totalDamage / _totalBattleTime):F1}";
        }

        // 카운트다운 대신 출구 포털을 열고, 플레이어가 포털을 다 채울 때까지 기다린다
        // (안내 문구와 진행 게이지는 포털 위에 직접 표시된다 → 결과창 문구 자리는 비워 둔다)
        if (_countdownText != null)
            _countdownText.text = string.Empty;

        // 마지막 노드의 포털은 다음 구역이 아니라 결과 화면으로 간다 (흰색 포털)
        bool isLastNode = _currentIndex == _nodes.Length - 1;
        if (_exitPortal != null && !_nodes[_currentIndex].UsesOwnExitPortal)
        {
            _exitPortal.SetLabel(isLastNode ? "결과 화면으로 이동" : null); // null = 원래 문구·색
            _exitPortal.SetTint(isLastNode ? Color.white : null);
        }

        if (_nodes[_currentIndex].UsesOwnExitPortal)
        {
            // 연습방처럼 노드 안에서 이미 포털로 나왔다면 바로 이동
        }
        else if (_exitPortal != null && PlayerController.All.Count > 0)
        {
            // 쓰러지지 않은 플레이어가 모두 포털에 들어와야 출발
            bool entered = false;
            _exitPortal.OpenForAll(() => entered = true);
            yield return new WaitUntil(() => entered);
        }
        else
        {
            // 포털이 연결되지 않았을 때를 대비한 기존 방식 (3초 후 자동 이동)
            yield return new WaitForSeconds(3f);
        }

        // 보관함이 가득 차 보석 창이 떠 있으면 다 고를 때까지 기다렸다가 출발한다
        yield return new WaitUntil(() => !UIGemSocket.IsOpen);

        // 중간 결과창은 플레이어가 이동하는 동안 함께 닫는다
        bool hideDone = !isBattle; // 띄우지 않았으면 닫을 것도 없다
        if (isBattle)
            _countdownPanel.Hide(() => hideDone = true);

        if (isLastNode)
        {
            // 다음 구역이 없으므로 달려 나가지 않고 그 자리에서 바로 결과 화면을 기다린다
            foreach (var p in PlayerController.All)
                if (p != null) p.SetControllable(false);
        }
        // 모든 플레이어: 오른쪽 화면 밖으로 퇴장 → 왼쪽 화면 밖에서 다음 구역으로 등장
        else if (PlayerController.All.Count > 0)
        {
            foreach (var p in PlayerController.All)
            {
                if (p == null) continue;
                p.SetBoundary(false);             // 맵 경계 밖으로 나갈 수 있게
                p.LockFacing(faceRight: true);    // 이동하는 동안은 마우스와 상관없이 오른쪽을 본다
            }

            // 배경이 빠르게 흘러가기 시작 → "앞으로 달려 나가는" 느낌
            if (_bgScroller != null) _bgScroller.StartBoost();

            // 퇴장 (진행 중인 스킬 정리·무적 초기화도 MoveToPositionRoutine 안에서 처리됨)
            yield return RunForAllPlayers((p, i) =>
                p.MoveToPositionRoutine(new Vector2(-_playerOffscreen.x, p.transform.position.y)));

            // 등장 (게임 시작 인트로와 같은 방식)
            foreach (var p in PlayerController.All)
                if (p != null) p.SetControllable(false);

            // 플레이어가 자리에 도착하는 시간에 맞춰 배경도 서서히 원래 속도로
            if (_bgScroller != null) _bgScroller.StopBoost(_playerEnterTime);
            yield return AllPlayersEnterRoutine();

            foreach (var p in PlayerController.All)
                if (p != null) p.UnlockFacing();
        }

        yield return new WaitUntil(() => hideDone);

        _nodes[_currentIndex].gameObject.SetActive(false);
        _currentIndex++;

        // 연습방의 스테이지 바로가기 포털로 나왔으면 그 스테이지의 첫 노드로 건너뛴다
        if (_skipToStage >= 0)
        {
            int first = System.Array.IndexOf(_nodeStage, _skipToStage);
            if (first > _currentIndex) _currentIndex = first;
            _skipToStage = -1;
        }

        // 다음 스테이지로 넘어가면 타이틀을 띄우고 뒷배경 색을 바꾼다
        if (_currentIndex < _nodes.Length && _nodeStage[_currentIndex] != _nodeStage[_currentIndex - 1])
            yield return StageIntroRoutine(_stages[_nodeStage[_currentIndex]]);

        _isTransitioning = false;

        _maxDamageInNode = 0;
        _totalDamage = 0;
        _totalBattleTime = 0f;
        if (_maxDamageText != null) _maxDamageText.enabled = false;
        if (_avgDPSText != null) _avgDPSText.enabled = false;

        if (_currentIndex < _nodes.Length)
            ActivateNode(_currentIndex);
        else
        {
            // 마지막 스테이지의 마지막 노드까지 끝냈다 → 결과창
            foreach (var p in PlayerController.All)
                if (p != null) p.GameOver();
            ShowResult();
        }
    }

    // 쓰러진 플레이어를 최대 체력의 _reviveHpRate만큼으로 일으킨다
    void ReviveDownedPlayers()
    {
        foreach (var p in PlayerController.All)
        {
            if (p == null || !p.IsDead) continue;
            p.Revive(Mathf.Max(1, Mathf.CeilToInt(p.MaxHp * _reviveHpRate)));
        }
    }

    // 다른 노드(스테이지)로 전환
    private void ActivateNode(int index)
    {
        _playerHitInNode = false;
        // 재시작하면 이 값들로 되돌린다 (같은 적을 다시 잡거나 일부러 죽으면서 골드를 버는 것 방지)
        _goldAtNodeStart = Gold;
        if (_runStartTime < 0f && !(_nodes[index] is PracticeNode)) _runStartTime = Time.realtimeSinceStartup;
        _nodes[index].gameObject.SetActive(true);
        _nodes[index].StartNode(OnNodeComplete);
        Debug.Log($"[IngameManager] Node {index} 시작: {_nodes[index].GetType().Name}");
    }

    // 현재 노드 재시작
    public void RestartCurrentNode()
    {
        UIRunResult.Hide();

        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.DOKill();
            cam.DOKill();

            cam.transform.position = _initCamPos;
            if (cam.orthographic)
                cam.orthographicSize = _initOrthoSize;
        }

        _nodes[_currentIndex].gameObject.SetActive(false);

        var enemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
        foreach (var enemy in enemies)
            Destroy(enemy.gameObject);
        VFXManager.Instance.ClearAllBullets();
        // 플레이어가 쏘아 둔 것도 지운다 (게임오버 때 시간이 멈춰 그대로 남아 있다. 설치기는 아래 ResetState에서 캐릭터별로 정리)
        PlayerProjectile.ClearAll();
        HomingMissile.ClearAll();

        // 모든 플레이어를 일으켜 (HP 가득) 각자 시작 자리로
        var players = PlayerController.All;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p == null) continue;
            p.ResetState();
            p.transform.position = _playerStartPos + SlotOffset(i);
        }
        _isGameOverRunning = false;

        _maxDamageInNode = 0;
        _totalDamage = 0;
        _totalBattleTime = 0f;
        _isBattle = false;

        // 이번 노드에서 번 골드는 없던 일로 (노드를 시작할 때의 값으로)
        Gold = _goldAtNodeStart;
        if (_goldText != null) _goldText.text = Gold.ToString();
        OnGoldChanged?.Invoke(Gold);

        GetHPBar()?.Hide();
        GetHPBar2()?.Hide();
        _countdownPanel?.Hide();
        if (_exitPortal != null) _exitPortal.Close(immediate: true);
        if (_bgScroller != null) _bgScroller.StopBoost(0f);
        foreach (var p in PlayerController.All)
            if (p != null) p.UnlockFacing();

        ActivateNode(_currentIndex);
    }

    // ── 쓰러짐 · 게임오버 ─────────────────────────────────────
    /// <summary>
    /// 플레이어가 쓰러졌을 때 PlayerController가 부른다.
    /// 다른 플레이어가 살아 있으면 게임은 그대로 이어지고(쓰러진 플레이어는 노드를 클리어하면 일어난다),
    /// 모두 쓰러졌을 때만 게임오버.
    /// </summary>
    public void OnPlayerDowned(PlayerController player)
    {
        _runDowns++;
        if (PlayerController.AnyAlive)
        {
            if (FloatingTextManager.Instance != null && player != null)
                FloatingTextManager.Instance.ShowItemEffect("쓰러짐!", new Color(1f, 0.45f, 0.45f), player.transform.position);
            return;
        }

        if (_isGameOverRunning) return;
        _isGameOverRunning = true;
        StartCoroutine(GameOverRoutine(player));
    }

    // 마지막으로 쓰러진 플레이어에게 카메라를 당긴 뒤 게임오버 창
    IEnumerator GameOverRoutine(PlayerController lastDown)
    {
        yield return new WaitForSecondsRealtime(0.5f);

        var cam = Camera.main;
        if (cam != null && lastDown != null)
        {
            // 흔들리는 중이었다면 즉시 끝내서 원래 위치로 되돌린 뒤 줌인 (두 연출이 위치를 다투지 않게)
            DOTween.Complete(CamShakeId);

            float zoomDuration = 1.5f;
            Vector3 targetPos = new Vector3(lastDown.transform.position.x, lastDown.transform.position.y, cam.transform.position.z);

            cam.transform.DOMove(targetPos, zoomDuration).SetEase(Ease.InOutQuad).SetUpdate(true); // timeScale 0이어도 동작
            cam.DOOrthoSize(cam.orthographicSize * 0.4f, zoomDuration).SetEase(Ease.InOutQuad).SetUpdate(true);

            yield return new WaitForSecondsRealtime(zoomDuration);
        }

        // 모두 쓰러져서 게임이 끝났으므로 시간을 멈춘다 (멀티여도 멈춰서 손해 볼 사람이 없다)
        Time.timeScale = 0f;

        ShowGameover();
    }
    // ── 골드 ─────────────────────────────────────────────────
    public void AddGold(int amount)
    {
        Gold += amount;
        if (_goldText != null) _goldText.text = Gold.ToString();
        OnGoldChanged?.Invoke(Gold);
    }

    public bool SpendGold(int amount)
    {
        if (Gold < amount) return false;
        Gold -= amount;
        if (_goldText != null) _goldText.text = Gold.ToString();
        OnGoldChanged?.Invoke(Gold);
        return true;
    }

    // ── 디버그 (Inspector 버튼에서 호출: Editor/IngameManagerEditor.cs) ──────
#if UNITY_EDITOR
    public void DebugDoubleAtk()
    {
        if (_player == null) { Debug.LogWarning("[Debug] 플레이어가 아직 없습니다"); return; }
        _player.AddAtk(_player.Atk); // 지금 공격력만큼 더하기 = 2배
        Debug.Log($"[Debug] 공격력 2배 → {_player.Atk}");
    }

    public void DebugAddGold(int amount)
    {
        AddGold(amount);
        Debug.Log($"[Debug] 골드 +{amount} → {Gold}");
    }

    // 후보 중 아직 없는 아티팩트를 하나 골라 얻는다 (후보 목록은 에디터 스크립트가 프로젝트에서 찾아서 넘겨준다)
    public void DebugGiveRandomArtifact(System.Collections.Generic.IList<ArtifactSO> pool)
    {
        var manager = ArtifactManager.Instance;
        if (manager == null) { Debug.LogWarning("[Debug] ArtifactManager가 없습니다"); return; }
        if (manager.IsFull) { Debug.LogWarning($"[Debug] 아티팩트가 가득 찼습니다 (최대 {manager.MaxArtifacts}개)"); return; }

        var candidates = new System.Collections.Generic.List<ArtifactSO>();
        foreach (var artifact in pool)
            if (artifact != null && !manager.HasArtifact(artifact)) candidates.Add(artifact);

        if (candidates.Count == 0) { Debug.LogWarning("[Debug] 얻을 수 있는 아티팩트가 없습니다 (전부 보유 중)"); return; }
        manager.Acquire(candidates[Random.Range(0, candidates.Count)]);
    }

    // 번호(1부터, ArtifactManager의 전체 아티팩트 목록 순서)로 아티팩트를 얻는다
    // 연습방에서 stage번째 스테이지(0부터)로 바로 가는 포털을 연다 (출구 포털 아래쪽)
    public void DebugOpenStageSkipPortal(int stage)
    {
        if (stage <= 0 || stage >= _stages.Length)
        {
            Debug.LogWarning($"[Debug] {stage + 1}스테이지가 없습니다 (스테이지 {_stages.Length}개)");
            return;
        }
        var practice = _nodes != null && _currentIndex < _nodes.Length ? _nodes[_currentIndex] as PracticeNode : null;
        if (practice == null || !practice.DebugOpenSkipPortal(stage))
            Debug.LogWarning($"[Debug] 연습방에 있을 때만 {stage + 1}스테이지 포털을 열 수 있습니다");
    }

    public void DebugGiveArtifact(int number)
    {
        var manager = ArtifactManager.Instance;
        if (manager == null) { Debug.LogWarning("[Debug] ArtifactManager가 없습니다"); return; }

        var all = manager.AllArtifacts;
        if (number < 1 || number > all.Count || all[number - 1] == null)
        {
            Debug.LogWarning($"[Debug] {number}번 아티팩트가 없습니다 (1 ~ {all.Count})");
            return;
        }

        var artifact = all[number - 1];
        if (manager.HasArtifact(artifact)) { Debug.LogWarning($"[Debug] 이미 가지고 있습니다: {artifact.artifactName}"); return; }
        if (manager.IsFull) { Debug.LogWarning($"[Debug] 아티팩트가 가득 찼습니다 (최대 {manager.MaxArtifacts}개)"); return; }
        manager.Acquire(artifact);
    }

    // 보석 하나를 보관함에 넣는다 (상점에서 산 것처럼)
    public void DebugGiveGem(Defines.GemType gem)
    {
        if (SkillGemManager.Instance == null) { Debug.LogWarning("[Debug] SkillGemManager가 씬에 없습니다"); return; }
        if (!SkillGemManager.Instance.StoreGem(_player, gem)) Debug.LogWarning("[Debug] 보관함이 가득 찼습니다");
    }

    // 스테이지 보상 (무작위 보석 하나를 보관함에)
    public void DebugStageGemReward()
    {
        if (SkillGemManager.Instance == null) { Debug.LogWarning("[Debug] SkillGemManager가 씬에 없습니다"); return; }
        StartCoroutine(SkillGemManager.Instance.StageRewardRoutine());
    }
#endif

    // ── 전투 통계 ─────────────────────────────────────────────
    /// <param name="source">어느 스킬의 피해인지 (null = 기타: 아티팩트·디버프 등)</param>
    public void AddDamage(int damage, Defines.AttackType? source = null)
    {
        if (damage <= 0) return;
        _totalDamage += damage;
        if (_maxDamageInNode < damage)
            _maxDamageInNode = damage;

        _runTotalDamage += damage;
        _runDamageBySource[UIRunResult.SourceIndex(source)] += damage;
        if (_runMaxHit < damage) _runMaxHit = damage;
    }

    // ── 적 타격 효과 ─────────────────────────────────────────────
    /// <param name="duration">빛나는 시간 (초)</param>
    /// <param name="delay">빛나기 시작할 때까지 기다리는 시간 (초)</param>
    public void Flash(SpriteRenderer sr, float duration, float delay = 0f)
    {
        StartCoroutine(CoFlash(sr, duration, delay));
    }
    IEnumerator CoFlash(SpriteRenderer sr, float duration, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);
        if (sr == null) yield break; // 기다리는 사이 적이 사라졌을 수 있다

        sr.GetPropertyBlock(_flashBlock);
        _flashBlock.SetFloat(FlashAmountId, 1f);
        sr.SetPropertyBlock(_flashBlock);

        yield return new WaitForSecondsRealtime(duration);
        if (sr == null) yield break;

        sr.GetPropertyBlock(_flashBlock);
        _flashBlock.SetFloat(FlashAmountId, 0f);
        sr.SetPropertyBlock(_flashBlock);
    }

    // ── 히트스톱 ─────────────────────────────────────────────
    // 멀티플레이를 고려해 게임 전체의 시간(Time.timeScale)은 멈추지 않는다.
    // 대신 "맞은 적"과 "때린 플레이어"의 애니메이션만 잠깐 멈춰서 손맛을 낸다 (이동·탄막·피해는 계속 진행).

    int _hitStopFxCount; // 지금 진행 중인 히트스톱 수 (소리·흔들림은 처음 하나만)

    // 애니메이터별로 몇 개의 히트스톱이 걸려 있는지 + 멈추기 전 속도 (여러 번 겹쳐도 마지막이 끝날 때 원래대로)
    readonly Dictionary<Animator, (int count, float speed)> _frozenAnimators = new();

    /// <param name="duration">멈추는 시간 (초)</param>
    /// <param name="delay">멈추기 시작할 때까지 기다리는 시간 (초). 칼 이펙트가 적을 지나가는 순간에 맞추기 위함</param>
    /// <param name="sfxPath">멈추는 순간 재생할 타격음 (없으면 null)</param>
    /// <param name="freeze">잠깐 멈출 애니메이터들 (맞은 적, 때린 플레이어)</param>
    public void HitStop(float duration, float delay = 0f, string sfxPath = null, params Animator[] freeze)
    {
        StartCoroutine(CoHitStop(duration, delay, sfxPath, freeze));
    }

    IEnumerator CoHitStop(float duration, float delay, string sfxPath, Animator[] freeze)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        _hitStopFxCount++;
        if (_hitStopFxCount == 1)
        {
            // 소리와 화면 흔들림은 멈춤이 처음 시작될 때 한 번만 (여러 적이 맞아도 겹치지 않게)
            if (!string.IsNullOrEmpty(sfxPath))
                SoundManager.Instance.PlaySFX(sfxPath);
            ShakeCamera();
        }

        if (freeze != null)
            foreach (var anim in freeze) FreezeAnimator(anim);

        yield return new WaitForSeconds(duration);

        if (freeze != null)
            foreach (var anim in freeze) UnfreezeAnimator(anim);
        _hitStopFxCount--;
    }

    /// <summary>애니메이션을 멈춘다. 반드시 UnfreezeAnimator와 짝으로 (겹쳐서 불러도 된다)</summary>
    public void FreezeAnimator(Animator anim)
    {
        if (anim == null) return;
        if (_frozenAnimators.TryGetValue(anim, out var entry))
            _frozenAnimators[anim] = (entry.count + 1, entry.speed);
        else
        {
            _frozenAnimators[anim] = (1, anim.speed);
            anim.speed = 0f;
        }
    }

    public void UnfreezeAnimator(Animator anim)
    {
        if (anim == null || !_frozenAnimators.TryGetValue(anim, out var entry)) return;
        if (entry.count > 1)
        {
            _frozenAnimators[anim] = (entry.count - 1, entry.speed);
            return;
        }
        _frozenAnimators.Remove(anim);
        anim.speed = entry.speed;
    }
    // ── 화면 흔들림 ───────────────────────────────────────────
    public const string CamShakeId = "CamShake"; // 흔들림 트윈만 골라서 찾고 정리하기 위한 이름표

    /// <param name="duration">흔들리는 시간 (초)</param>
    /// <param name="strength">흔들림 세기 (월드 단위 거리)</param>
    public void ShakeCamera(float duration = 0.15f, float strength = 0.15f)
    {
        var cam = Camera.main;
        if (cam == null) return;

        // 여러 적이 동시에 맞아도 흔들림은 한 번만 (겹치면 너무 세지고 위치가 어긋남)
        if (DOTween.IsTweening(CamShakeId)) return;

        // 끝나면 원래 위치로 자동 복귀한다
        cam.transform.DOShakePosition(duration, strength, vibrato: 25, randomness: 90f, snapping: false, fadeOut: true)
                     .SetId(CamShakeId).SetUpdate(true);
    }

    // ── 기타 ─────────────────────────────────────────────────
    public void ShowResult() => ShowRunResult(cleared: true);
    public void ShowGameover() => ShowRunResult(cleared: false);

    // 결과창 (게임오버·클리어 공용)
    void ShowRunResult(bool cleared)
    {
        var gems = SkillGemManager.Instance;
        var column = _player != null ? _player.GetComponentInChildren<UIPlayerSkill>(true) : null;
        var icons = new Sprite[4];
        var upgrades = new SkillUpgradeSO[4];
        for (int i = 0; i < 4; i++)
        {
            var skill = (Defines.SKILL)i;
            icons[i] = CurrentCharacter != null ? CurrentCharacter.GetSkillIcon(i) : null;
            if (icons[i] == null && column != null) icons[i] = column.GetIcon(skill);
            upgrades[i] = gems != null ? gems.GetChosen(_player, skill) : null;
        }

        var data = new UIRunResult.Data
        {
            cleared = cleared,
            progress = ProgressText(cleared),
            playTime = _runStartTime < 0f ? 0f : Time.realtimeSinceStartup - _runStartTime,
            character = CurrentCharacter,
            nickname = Nickname,
            totalDamage = _runTotalDamage,
            damageBySource = (int[])_runDamageBySource.Clone(),
            skillIcons = icons,
            maxHit = _runMaxHit,
            avgDps = _runBattleTime > 0f ? _runTotalDamage / _runBattleTime : 0f,
            downs = _runDowns,
            upgrades = upgrades,
            artifacts = ArtifactManager.Instance != null ? new List<ArtifactSO>(ArtifactManager.Instance.OwnedArtifacts) : null,
        };
        UIRunResult.Show(data, _goldText != null ? _goldText.font : null, OnClickRestart, OnClickTitle);
    }

    // 예: "2스테이지 · 보스 (7/7)" (연습방은 세지 않는다, 지금 스테이지 안에서 센다)
    string ProgressText(bool cleared)
    {
        if (_nodes == null || _nodes.Length == 0) return "1스테이지";
        int stage = CurrentStage;
        string stageName = _stages[stage].name;
        int total = 0, reached = 0;
        for (int i = 0; i < _nodes.Length; i++)
        {
            if (_nodeStage[i] != stage || _nodes[i] is PracticeNode) continue;
            total++;
            if (i <= _currentIndex) reached++;
        }
        if (cleared) return $"{stageName} 클리어 ({total}/{total})";
        var node = _nodes[Mathf.Clamp(_currentIndex, 0, _nodes.Length - 1)];
        return $"{stageName} · {NodeName(node)} ({reached}/{total})";
    }

    // 스테이지의 배경 그림(고정된 하늘 + 흐르는 레이어)을 적용한다. 비어 있는 칸은 지금 그림을 그대로 둔다
    void ApplyStageArt(StageData stage)
    {
        if (_stageBackground != null && stage.backgroundSprite != null) _stageBackground.sprite = stage.backgroundSprite;
        if (_bgScroller != null) _bgScroller.SetLayerTextures(stage.layerTextures);
    }

    // ── 스테이지 타이틀 ───────────────────────────────────────
    // 화면 가운데에 띠가 펼쳐지고 스테이지 이름이 떴다가 사라진다. 그동안 뒷배경 색이 바뀐다.
    IEnumerator StageIntroRoutine(StageData stage)
    {
        // 배경 그림이 바뀌는 스테이지면 화면을 잠깐 어둡게 했다가 바꾼다 (새 장소로 들어가는 느낌)
        bool swapsArt = stage.backgroundSprite != null || (stage.layerTextures != null && stage.layerTextures.Length > 0);
        if (swapsArt)
        {
            var fadeRoot = new GameObject("StageFade");
            var fadeCanvas = fadeRoot.AddComponent<Canvas>();
            fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            fadeCanvas.sortingOrder = 49;
            var black = new GameObject("Black", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            black.transform.SetParent(fadeRoot.transform, false);
            var blackRt = (RectTransform)black.transform;
            blackRt.anchorMin = Vector2.zero;
            blackRt.anchorMax = Vector2.one;
            blackRt.sizeDelta = Vector2.zero;
            var img = black.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = false;
            img.color = new Color(0f, 0f, 0f, 0f);

            yield return img.DOFade(1f, 0.35f).WaitForCompletion();
            ApplyStageArt(stage);
            yield return new WaitForSeconds(0.15f);
            img.DOFade(0f, 0.5f).OnComplete(() => Destroy(fadeRoot));
        }

        if (_stageBackground != null)
        {
            _stageBackground.DOKill(); // 이전 보스 노드가 원래 색으로 되돌리던 것은 멈춘다
            _stageBackground.DOColor(stage.backgroundTint, _stageTitleTime * 0.6f).SetEase(Ease.InOutSine);
        }
        SoundManager.Instance?.PlaySFX("SFX/Gen_Buff");

        var root = new GameObject("StageTitle");
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = root.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var group = root.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        // 가로 띠
        var band = new GameObject("Band", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        band.transform.SetParent(root.transform, false);
        var bandRt = (RectTransform)band.transform;
        bandRt.anchorMin = new Vector2(0f, 0.5f);
        bandRt.anchorMax = new Vector2(1f, 0.5f);
        bandRt.sizeDelta = new Vector2(0f, 190f);
        bandRt.anchoredPosition = new Vector2(0f, 120f);
        band.GetComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, 0.55f);
        bandRt.localScale = new Vector3(1f, 0f, 1f);

        TextMeshProUGUI MakeText(string text, float size, float y)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(band.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = new Vector2(0f, y);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (_goldText != null) tmp.font = _goldText.font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            return tmp;
        }

        bool hasSub = !string.IsNullOrEmpty(stage.subtitle);
        var title = MakeText(stage.name, 84f, hasSub ? 22f : 0f);
        title.characterSpacing = 8f;
        if (hasSub) MakeText(stage.subtitle, 34f, -48f).color = new Color(1f, 1f, 1f, 0.8f);

        float open = 0.35f, close = 0.45f;
        float hold = Mathf.Max(0.3f, _stageTitleTime - open - close);
        var seq = DOTween.Sequence();
        seq.Append(bandRt.DOScaleY(1f, open).SetEase(Ease.OutBack));
        seq.Join(title.transform.DOLocalMoveX(-60f, open + hold).From(true).SetEase(Ease.OutCubic)); // 띠가 펼쳐진 뒤에도 천천히 미끄러진다
        seq.Append(group.DOFade(0f, close));
        yield return seq.WaitForCompletion();
        Destroy(root);
    }

    static string NodeName(NodeBase node) => node switch
    {
        PracticeNode => "연습방",
        BossNode => "보스",
        DuoCombatNode => "중간 보스",
        CombatNode => "전투",
        ChestNode => "상자",
        ShopNode => "상점",
        _ => node != null ? node.GetType().Name : "",
    };
    public void SetHPBar(float value)
    {
        _uiHpBar?.SetBarValue(value);
    }

    /// <summary>이 화면의 플레이어 조작을 켜고 끈다 (UI 창이 열렸을 때 등)</summary>
    public void SetPlayerControl(bool isOn)
    {
        if (_player != null) _player.SetControllable(isOn && !_player.IsGameOver);
    }
    public void OnClickTitle()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("LobbyScene");
    }
    public void OnClickRestart()
    {
        Time.timeScale = 1f;
        RestartCurrentNode();
    }
}