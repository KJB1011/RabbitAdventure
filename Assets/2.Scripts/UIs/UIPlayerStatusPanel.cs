using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 화면 왼쪽 아래 플레이어 상태 패널 (1P 기준, 화면 가로의 1/4 크기).
/// 이름 / 아티팩트 / 스킬 아이콘(쿨타임·보석 게이지). 아티팩트·스킬 아이콘에 마우스를 올리면 설명이 뜬다.
/// Tab을 누르면 보석함이 열리고, 한 번 더 누르면 닫힌다 (전투 중에는 열 수 없다).
///
/// 멀티플레이를 고려해 플레이어 한 명당 패널 하나. 2P~4P는 이 패널을 복제해서 위치(앵커)만 바꾸면 된다.
/// </summary>
public class UIPlayerStatusPanel : MonoBehaviour
{
    [Header("대상 플레이어")]
    [SerializeField] PlayerController _player; // 비워두면 "Player" 태그로 자동으로 찾는다 (1P용)

    [Header("항상 보이는 부분")]
    [SerializeField] TextMeshProUGUI _nameText;
    [SerializeField] Transform _artifactRow;                 // 아티팩트 아이콘들이 들어갈 곳 (Horizontal Layout Group)
    [SerializeField] UITooltipTrigger _artifactSlotPrefab;   // 아티팩트 아이콘 한 칸 (Image + UITooltipTrigger)
    [Tooltip("순서: 기본공격, 대쉬, Super, Special. 각 스킬 아이콘 위에 덮는 쿨타임 그림자 (Image Type: Filled)")]
    [SerializeField] Image[] _skillCooldowns = new Image[4];
    [Tooltip("순서 동일. 스킬 아이콘 가운데의 남은 쿨타임 숫자 (Raycast Target 끄기).\n" +
             "컴포넌트 ⋮ 메뉴 → '쿨타임 숫자 자동 연결'로 한 번에 채울 수 있다")]
    [SerializeField] TextMeshProUGUI[] _skillCooldownTexts = new TextMeshProUGUI[4];
    [Tooltip("순서 동일. 스킬 아이콘 아래의 보석 게이지 (박은 보석 수 / 3, Image Type: Filled, Horizontal). 없는 스킬은 비워 둔다")]
    [SerializeField] Image[] _skillMasteryFills = new Image[4];

    [Header("보석함")]
    [SerializeField] Key _toggleKey = Key.Tab;   // 보석함 열기 / 닫기
    [SerializeField] CanvasGroup _gemBoxHint;    // 패널 오른쪽 위 "보석함 [Tab]" 안내

    Image[][] _gemFills; // 스킬마다 보석 칸 수만큼의 게이지 (CreateGemFills)
    static readonly Color GemDoneColor = new Color(1f, 0.82f, 0.3f);   // 같은 보석 3개로 강화가 붙음 (금색)

    readonly List<UITooltipTrigger> _artifactSlots = new();
    readonly int[] _lastCooldownSec = { -1, -1, -1, -1 }; // 쿨타임 숫자는 바뀔 때만 갱신 (매 프레임 문자열을 만들면 메모리 쓰레기가 생김)

    // ── 캐릭터별 스킬 아이콘·설명 ─────────────────────────────
    // 스킬 아이콘(= 쿨타임 그림자의 부모)의 그림과 설명창을 지금 캐릭터에 맞게 바꾼다.
    // 씬에 적어 둔 그림·설명(토끼 검사)은 캐릭터 데이터에 없는 칸의 기본값으로 쓴다.
    Image[] _skillIcons;
    UITooltipTrigger[] _skillTooltips;
    Sprite[] _defaultIcons;
    string[] _defaultTitles, _defaultDescs;
    CharacterSO _appliedCharacter;
    PlayerController _appliedPlayer;
    bool _skillUiCached;

    void CacheSkillUI()
    {
        if (_skillUiCached) return;
        _skillUiCached = true;

        int n = _skillCooldowns.Length;
        _skillIcons = new Image[n];
        _skillTooltips = new UITooltipTrigger[n];
        _defaultIcons = new Sprite[n];
        _defaultTitles = new string[n];
        _defaultDescs = new string[n];
        for (int i = 0; i < n; i++)
        {
            if (_skillCooldowns[i] == null) continue;
            var slot = _skillCooldowns[i].transform.parent;
            _skillIcons[i] = slot.GetComponent<Image>();
            _skillTooltips[i] = slot.GetComponent<UITooltipTrigger>();
            if (_skillIcons[i] != null) _defaultIcons[i] = _skillIcons[i].sprite;
            if (_skillTooltips[i] != null)
            {
                _defaultTitles[i] = _skillTooltips[i].Title;
                _defaultDescs[i] = _skillTooltips[i].Description;
            }
        }
    }

    // 캐릭터가 바뀌었거나(연습방) 보석을 박았을 때 아이콘·설명을 다시 채운다
    void ApplyCharacter()
    {
        CacheSkillUI();
        var character = IngameManager.Instance != null ? IngameManager.Instance.CurrentCharacter : null;
        _appliedCharacter = character;
        _appliedPlayer = _player;

        var column = _player != null ? _player.GetComponentInChildren<UIPlayerSkill>(true) : null;
        var gems = SkillGemManager.Instance;

        for (int i = 0; i < _skillIcons.Length; i++)
        {
            var skill = (Defines.SKILL)i;

            // 아이콘: 캐릭터 데이터 → 그 캐릭터 프리팹의 스킬칸 아이콘 → 씬 기본값
            if (_skillIcons[i] != null)
            {
                Sprite icon = character != null ? character.GetSkillIcon(i) : null;
                if (icon == null && column != null) icon = column.GetIcon(skill);
                if (icon == null) icon = _defaultIcons[i];
                _skillIcons[i].sprite = icon;
            }

            // 설명: 스킬 이름 + 캐릭터 데이터의 설명 (+ 고른 강화)
            if (_skillTooltips[i] != null)
            {
                string desc = character != null && character.skillDescriptions != null && i < character.skillDescriptions.Length
                              && !string.IsNullOrEmpty(character.skillDescriptions[i])
                    ? character.skillDescriptions[i]
                    : _defaultDescs[i];

                if (gems != null && gems.GetCount(_player, skill) > 0)
                    desc += "\n\n" + gems.SocketText(_player, skill);
                var chosen = gems != null ? gems.GetChosen(_player, skill) : null;
                if (chosen != null && !string.IsNullOrEmpty(chosen.upgradeName))
                    desc += $"\n\n<color=#FFD966>강화: {chosen.upgradeName}</color>\n{chosen.description}";

                string title = SkillGemManager.SkillName(skill);
                _skillTooltips[i].Set(string.IsNullOrEmpty(title) ? _defaultTitles[i] : title, desc);
            }
        }
        RefreshGemGauges();
    }

    // 보석 게이지: 박은 보석마다 한 칸씩 그 보석 색으로, 강화가 붙으면 모두 금색
    void RefreshGemGauges()
    {
        var gems = SkillGemManager.Instance;
        if (gems == null) return;
        _gemFills ??= new Image[_skillMasteryFills.Length][];

        for (int i = 0; i < _skillMasteryFills.Length; i++)
        {
            if (_skillMasteryFills[i] == null) continue;
            var fills = _gemFills[i] ??= CreateGemFills(_skillMasteryFills[i], gems.MaxGems);
            var skill = (Defines.SKILL)i;
            bool upgraded = gems.GetChosen(_player, skill) != null;
            int filled = 0;
            for (int slot = 0; slot < fills.Length; slot++)
            {
                var gem = gems.GetGem(_player, skill, slot);
                if (gem == Defines.GemType.None) continue;
                var fill = fills[filled++];
                fill.enabled = true;
                fill.fillAmount = (float)filled / fills.Length;
                fill.color = upgraded ? GemDoneColor : SkillGemManager.GemColor(gem);
            }
            for (int k = filled; k < fills.Length; k++) fills[k].enabled = false;
        }
    }

    // 게이지를 칸 수만큼 겹쳐 둔다. 짧은 앞 칸이 위에 그려져서, 긴 뒤 칸은 끝부분만 보인다
    static Image[] CreateGemFills(Image original, int count)
    {
        var fills = new Image[count];
        fills[0] = original;
        for (int k = 1; k < count; k++)
        {
            fills[k] = Instantiate(original, original.transform.parent);
            fills[k].transform.SetSiblingIndex(fills[k - 1].transform.GetSiblingIndex());
        }
        return fills;
    }

    // 내 플레이어의 보석이 바뀌었을 때만 아이콘·설명·게이지를 다시 채운다
    void HandleGemsChanged(PlayerController player)
    {
        if (player == _player) ApplyCharacter();
    }

    void Start()
    {
        if (SkillGemManager.Instance != null)
            SkillGemManager.Instance.OnGemsChanged += HandleGemsChanged;
        // 에디터에서는 "3"처럼 미리보기 숫자를 넣어 디자인을 맞춰도 되고, 시작할 때 숨긴다
        foreach (var text in _skillCooldownTexts)
            if (text != null) text.enabled = false;

        if (ArtifactManager.Instance != null)
            ArtifactManager.Instance.OnArtifactsChanged += RefreshArtifacts;
        RefreshArtifacts();
    }

    void OnDestroy()
    {
        if (SkillGemManager.Instance != null)
            SkillGemManager.Instance.OnGemsChanged -= HandleGemsChanged;
        if (ArtifactManager.Instance != null)
            ArtifactManager.Instance.OnArtifactsChanged -= RefreshArtifacts;
    }

    void Update()
    {
        // 플레이어는 게임이 시작된 뒤에 생성되므로, 찾을 때까지 기다린다
        if (_player == null && !TryFindPlayer()) return;

        // 캐릭터를 바꿨으면 (연습방) 스킬 아이콘·설명도 그 캐릭터 것으로
        var current = IngameManager.Instance != null ? IngameManager.Instance.CurrentCharacter : null;
        if (current != _appliedCharacter || _player != _appliedPlayer) ApplyCharacter();

        // Tab: 보석함 열기 / 닫기
        bool inBattle = IngameManager.Instance != null && IngameManager.Instance._isBattle;
        if (Keyboard.current != null && Keyboard.current[_toggleKey].wasPressedThisFrame)
            ToggleGemBox(inBattle);
        if (_gemBoxHint != null) _gemBoxHint.alpha = inBattle ? 0.35f : 1f; // 전투 중에는 열 수 없다는 표시로 흐리게

        // 쿨타임 그림자 + 남은 시간 숫자
        SetCooldown(0, _player.MainSkillCooldownRatio, _player.MainSkillCooldownLeft);
        SetCooldown(1, _player.SubSkillCooldownRatio, _player.SubSkillCooldownLeft);
        SetCooldown(2, _player.SuperSkillCooldownRatio, _player.SuperSkillCooldownLeft);
        SetCooldown(3, _player.SpecialSkillCooldownRatio, _player.SpecialSkillCooldownLeft);


        if (!inBattle) RefreshName(); // 연습방에서 닉네임을 바꿀 수 있으므로 (전투 중에는 바뀔 일이 없다)
    }

    // 캐릭터를 바꾸면 예전 플레이어가 지워져 _player가 비므로, 그때마다 다시 찾는다
    bool TryFindPlayer()
    {
        if (IngameManager.Instance != null && IngameManager.Instance.Player != null)
            _player = IngameManager.Instance.Player;
        else
        {
            var go = GameObject.FindWithTag("Player");
            if (go == null) return false;
            _player = go.GetComponent<PlayerController>();
        }
        if (_player == null) return false;

        RefreshName();
        return true;
    }

    // 닉네임 표시 (연습방에서 닉네임을 바꾸면 다음 프레임에 반영)
    void RefreshName()
    {
        if (_nameText == null || IngameManager.Instance == null) return;
        string nick = IngameManager.Instance.Nickname;
        if (_nameText.text != nick) _nameText.text = nick;
    }

    void SetCooldown(int index, float ratio, float secondsLeft)
    {
        // 그림자: 숫자만 바꾸므로 매 프레임 해도 부담 없음
        if (index < _skillCooldowns.Length && _skillCooldowns[index] != null)
            _skillCooldowns[index].fillAmount = ratio; // 1 = 막 사용함(가득 가림), 0 = 사용 가능

        // 숫자: 소수점 없이 올림 (0.3초 남아도 "1" → 완전히 0이 되는 순간 사라짐)
        if (index >= _skillCooldownTexts.Length || _skillCooldownTexts[index] == null) return;

        int sec = Mathf.CeilToInt(secondsLeft);
        if (sec == _lastCooldownSec[index]) return; // 숫자가 바뀔 때만 갱신
        _lastCooldownSec[index] = sec;

        var text = _skillCooldownTexts[index];
        text.enabled = sec > 0;
        if (sec > 0)
            text.SetText("{0}", sec); // SetText에 숫자를 넘기면 새 문자열을 만들지 않는다 (메모리 쓰레기 없음)
    }

    // ── 에디터 도우미 ─────────────────────────────────────────
    // Inspector에서 컴포넌트 이름 옆 ⋮(또는 우클릭) 메뉴에 나타난다. 실행하지 않아도 에디터에서 바로 쓸 수 있다.
    // 각 쿨타임 그림자의 부모(= 스킬 아이콘) 아래에 있는 TMP를 찾아 순서대로 칸을 채운다.
    [ContextMenu("쿨타임 숫자 자동 연결")]
    void AutoAssignCooldownTexts()
    {
        if (_skillCooldownTexts == null || _skillCooldownTexts.Length != _skillCooldowns.Length)
            _skillCooldownTexts = new TextMeshProUGUI[_skillCooldowns.Length];

        for (int i = 0; i < _skillCooldowns.Length; i++)
        {
            if (_skillCooldowns[i] == null) continue;
            _skillCooldownTexts[i] = _skillCooldowns[i].transform.parent.GetComponentInChildren<TextMeshProUGUI>(true);
            if (_skillCooldownTexts[i] == null)
                Debug.LogWarning($"[StatusPanel] {_skillCooldowns[i].transform.parent.name} 아래에 TMP가 없습니다", this);
        }

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this); // 바뀐 값을 씬에 저장되게 표시 (안 하면 Ctrl+S 때 빠질 수 있음)
#endif
    }

    // ── 보석함 (Tab) ─────────────────────────────────────────

    void ToggleGemBox(bool inBattle)
    {
        // 열려 있으면 닫는다 (보관함이 가득 차서 뜬 창은 고르기 전에 닫히지 않는다)
        if (UIGemSocket.IsOpen)
        {
            UIGemSocket.CloseByKey();
            return;
        }
        // 전투 중이거나 다른 창 때문에 움직일 수 없을 때는 열지 않는다
        if (inBattle || SkillGemManager.Instance == null || _player == null || !_player.IsControllable) return;
        SkillGemManager.Instance.OpenStorage(_player);
    }

    // ── 아티팩트 ─────────────────────────────────────────────

    // 보유 아티팩트가 바뀔 때만 호출된다 (ArtifactManager의 알림)
    void RefreshArtifacts()
    {
        if (_artifactRow == null || _artifactSlotPrefab == null) return;

        IReadOnlyList<ArtifactSO> owned = ArtifactManager.Instance != null
            ? ArtifactManager.Instance.OwnedArtifacts
            : null;
        int count = owned != null ? Mathf.Min(owned.Count, ArtifactManager.Instance.MaxArtifacts) : 0; // 칸 수까지만 표시

        // 칸이 모자라면 새로 만든다 (만들어 둔 칸은 지우지 않고 재사용)
        while (_artifactSlots.Count < count)
            _artifactSlots.Add(Instantiate(_artifactSlotPrefab, _artifactRow));

        for (int i = 0; i < _artifactSlots.Count; i++)
        {
            var slot = _artifactSlots[i];
            bool used = i < count;
            slot.gameObject.SetActive(used);
            if (!used) continue;

            ArtifactSO data = owned[i];
            if (slot.TryGetComponent(out Image icon))
                icon.sprite = data.icon;
            slot.Set(data.artifactName, data.description);
        }
    }
}
