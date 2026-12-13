using DG.Tweening;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 화면 왼쪽 아래 플레이어 상태 패널 (1P 기준, 화면 가로의 1/4 크기).
///
/// 접혔을 때: 이름 / 아티팩트 / 스킬 아이콘(쿨타임)
/// 펼쳤을 때: 이름 / HP·공격력·공격범위·치명타 / 아티팩트 / 스킬 아이콘(쿨타임)
/// Tab을 누를 때마다 펼침 ↔ 접힘. 아티팩트·스킬 아이콘에 마우스를 올리면 설명이 뜬다.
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

    [Header("펼쳐지는 부분 (스탯)")]
    [SerializeField] LayoutElement _statsWrapper;    // 높이를 0 ↔ 내용 높이로 바꿔서 펼치고 접는다 (Rect Mask 2D로 넘치는 부분을 가림)
    [SerializeField] RectTransform _statsContent;    // 스탯 글씨들이 들어 있는 곳 (Vertical Layout Group)
    [SerializeField] TextMeshProUGUI _hpText;
    [SerializeField] TextMeshProUGUI _atkText;
    [SerializeField] TextMeshProUGUI _rangeText;
    [SerializeField] TextMeshProUGUI _critText;

    [Header("펼치기 설정")]
    [SerializeField] Key _toggleKey = Key.Tab;
    [SerializeField] float _toggleTime = 0.25f;

    static readonly Color GemDoneColor = new Color(1f, 0.82f, 0.3f);   // 같은 보석 3개로 강화가 붙음 (금색)

    bool _isExpanded;
    Tween _toggleTween;
    readonly List<UITooltipTrigger> _artifactSlots = new();

    // 스탯이 바뀌었을 때만 글씨를 다시 만든다 (매 프레임 문자열을 만들면 메모리 쓰레기가 생김)
    int _lastHp = -1, _lastMaxHp = -1;
    float _lastAtk = -1f, _lastRange = -1f, _lastCrit = -1f;
    readonly int[] _lastCooldownSec = { -1, -1, -1, -1 }; // 쿨타임 숫자도 바뀔 때만 갱신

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
                {
                    var gem = gems.GetGem(_player, skill);
                    desc += $"\n\n<color=#{ColorUtility.ToHtmlStringRGB(SkillGemManager.GemColor(gem))}>{SkillGemManager.GemName(gem)} {gems.GetCount(_player, skill)}/{gems.MaxGems}</color>: {gems.StatText(_player, skill, gem, gems.GetCount(_player, skill))}";
                }
                var chosen = gems != null ? gems.GetChosen(_player, skill) : null;
                if (chosen != null && !string.IsNullOrEmpty(chosen.upgradeName))
                    desc += $"\n\n<color=#FFD966>강화: {chosen.upgradeName}</color>\n{chosen.description}";

                string title = SkillGemManager.SkillName(skill);
                _skillTooltips[i].Set(string.IsNullOrEmpty(title) ? _defaultTitles[i] : title, desc);
            }
        }
    }

    // 내 플레이어의 보석이 바뀌었을 때만 아이콘·설명을 다시 채운다
    void HandleGemsChanged(PlayerController player)
    {
        if (player == _player) ApplyCharacter();
    }

    void Start()
    {
        SetExpanded(false, instant: true);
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

        // Tab: 펼침 ↔ 접힘 (전투 중에는 열 수 없고, 열려 있었다면 접는다)
        bool inBattle = IngameManager.Instance != null && IngameManager.Instance._isBattle;
        if (inBattle)
        {
            if (_isExpanded) SetExpanded(false);
        }
        else if (Keyboard.current != null && Keyboard.current[_toggleKey].wasPressedThisFrame)
        {
            SetExpanded(!_isExpanded);
        }

        // 쿨타임 그림자 + 남은 시간 숫자
        SetCooldown(0, _player.MainSkillCooldownRatio, _player.MainSkillCooldownLeft);
        SetCooldown(1, _player.SubSkillCooldownRatio, _player.SubSkillCooldownLeft);
        SetCooldown(2, _player.SuperSkillCooldownRatio, _player.SuperSkillCooldownLeft);
        SetCooldown(3, _player.SpecialSkillCooldownRatio, _player.SpecialSkillCooldownLeft);

        // 보석 게이지 (박은 수만큼 그 보석 색으로, 강화가 붙으면 금색)
        var gemManager = SkillGemManager.Instance;
        if (gemManager != null)
        {
            for (int i = 0; i < _skillMasteryFills.Length; i++)
            {
                var fill = _skillMasteryFills[i];
                if (fill == null) continue;
                var skill = (Defines.SKILL)i;
                fill.fillAmount = (float)gemManager.GetCount(_player, skill) / Mathf.Max(1, gemManager.MaxGems);
                fill.color = gemManager.GetChosen(_player, skill) != null ? GemDoneColor : SkillGemManager.GemColor(gemManager.GetGem(_player, skill));
            }
        }

        if (_isExpanded)
            RefreshStats(force: false);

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

    // ── 펼치기 / 접기 ─────────────────────────────────────────

    public void SetExpanded(bool expand, bool instant = false)
    {
        _isExpanded = expand;
        if (_statsWrapper == null || _statsContent == null) return;

        float targetHeight = 0f;
        if (expand)
        {
            RefreshStats(force: true);
            // 글씨를 채운 뒤 내용의 실제 높이를 바로 계산해서 목표 높이로 쓴다
            LayoutRebuilder.ForceRebuildLayoutImmediate(_statsContent);
            targetHeight = LayoutUtility.GetPreferredHeight(_statsContent);
        }

        _toggleTween?.Kill();
        if (instant)
        {
            _statsWrapper.preferredHeight = targetHeight;
            return;
        }

        // 높이를 부드럽게 바꾼다 → 패널 전체가 위로 "튀어나오듯" 늘어난다
        // (게임이 멈춘 상태에서도 열 수 있게 SetUpdate(true))
        _toggleTween = DOTween.To(() => _statsWrapper.preferredHeight,
                                  h => _statsWrapper.preferredHeight = h,
                                  targetHeight, _toggleTime)
                              .SetEase(expand ? Ease.OutBack : Ease.InCubic)
                              .SetUpdate(true);
    }

    // ── 스탯 ─────────────────────────────────────────────────

    void RefreshStats(bool force)
    {
        if (_player == null) return;

        if (force || _player.CurrentHp != _lastHp || _player.MaxHp != _lastMaxHp)
        {
            _lastHp = _player.CurrentHp;
            _lastMaxHp = _player.MaxHp;
            if (_hpText != null) _hpText.text = $"HP : {_lastHp} / {_lastMaxHp}";
        }
        if (force || !Mathf.Approximately(_player.Atk, _lastAtk))
        {
            _lastAtk = _player.Atk;
            if (_atkText != null) _atkText.text = $"공격력 : {_lastAtk:F0}";
        }
        if (force || !Mathf.Approximately(_player.RangeMultiplier, _lastRange))
        {
            _lastRange = _player.RangeMultiplier;
            if (_rangeText != null) _rangeText.text = $"공격범위 : {_lastRange:F1}";
        }
        if (force || !Mathf.Approximately(_player.CritRate, _lastCrit))
        {
            _lastCrit = _player.CritRate;
            if (_critText != null) _critText.text = $"크리티컬 확률 : {_lastCrit:F0}%";
        }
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
