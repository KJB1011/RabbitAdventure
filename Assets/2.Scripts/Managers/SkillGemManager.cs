using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Defines;

/// <summary>
/// 스킬 보석을 관리한다 (숙련도 시스템을 대신한다). 보석은 플레이어마다 따로 가진다.
/// - 스킬(기본기·회피기·특수기·필살기)마다 보석 칸이 3개 있다. 칸마다 아무 보석이나 섞어 박을 수 있다.
/// - 박은 보석 수만큼 그 스킬의 스탯이 오른다 (합연산).
///     루비 = 피해 / 사파이어 = 쿨타임·마나 감소 (기본기는 공격 속도) / 에메랄드 = 범위 (총잡이 기본기는 탄 크기) / 다이아 = 치명타 확률·피해
/// - 세 칸이 모두 같은 보석이면 그 보석에 정해진 강화가 붙는다 (강화 데이터 SkillUpgradeSO.gem).
/// - 박은 보석은 다시 쓸 수 없다. 칸을 골라 빼면 부서져 사라지고, 상점에서는 대신 골드를 받고 판다.
/// - 전투·스테이지가 끝나거나 상자에서 나온 보석을 주우면 플레이어마다 무작위 보석 하나가 보관함(칸 수 제한)에 들어온다. 상점에서 골라 살 수도 있다.
///   보관함의 보석은 상점의 보석함 버튼으로 박는다. 보관함이 가득이면 보관함 보석과 바꾸거나 넘긴다.
/// </summary>
public class SkillGemManager : MonoBehaviour
{
    public static SkillGemManager Instance { get; private set; }

    [Serializable]
    public class Track
    {
        [Tooltip("이 트랙을 쓰는 캐릭터 (CharacterSO.characterId). 비워 두면 토끼 검사(rabbit_sword)")]
        public string characterId;
        public SKILL skill;
        [Tooltip("이 스킬의 강화들 (보석마다 하나, 강화 데이터의 gem으로 구분)")]
        public SkillUpgradeSO[] upgrades;
    }

    // 스킬 하나의 보석 칸들
    class Socket
    {
        public readonly GemType[] slots; // 칸마다 박힌 보석 (빈 칸은 None)
        public SkillUpgradeSO upgrade;   // 모든 칸이 같은 보석이라 붙은 강화 (없으면 null)

        public Socket(int size) => slots = new GemType[size];

        /// <summary>이 보석이 박힌 칸 수 (None을 넣으면 빈 칸 수)</summary>
        public int Count(GemType gem)
        {
            int n = 0;
            foreach (var g in slots) if (g == gem) n++;
            return n;
        }

        /// <summary>모든 칸이 같은 보석이면 그 보석, 아니면 None</summary>
        public GemType FullSet => slots.Length > 0 && Count(slots[0]) == slots.Length ? slots[0] : GemType.None;
    }

    [Tooltip("캐릭터·스킬별 강화 목록")]
    [SerializeField] Track[] _tracks;

    [Header("보석")]
    [SerializeField] int _maxGems = 3;
    [Tooltip("보관함 칸 수 (바로 박지 않은 보석을 들고 있을 수 있는 수)")]
    [SerializeField] int _storageSize = 3;
    [Tooltip("상점에서 보석을 팔 때 받는 골드")]
    [SerializeField] int _sellPrice = 10;
    [Tooltip("순서: 루비, 사파이어, 에메랄드, 다이아")]
    [SerializeField] Sprite[] _gemIcons = new Sprite[4];

    [Header("보석 하나당 스탯 (합연산)")]
    [Tooltip("루비: 피해 증가 (비율)")]
    [SerializeField] float _rubyDamage = 0.08f;
    [Tooltip("사파이어: 쿨타임·마나 감소 / 기본기 공격 속도 증가 (비율)")]
    [SerializeField] float _sapphireSpeed = 0.08f;
    [Tooltip("에메랄드: 범위 증가 (비율)")]
    [SerializeField] float _emeraldRange = 0.1f;
    [Tooltip("다이아: 치명타 확률 증가 (%p)")]
    [SerializeField] float _diamondCritRate = 5f;
    [Tooltip("다이아: 치명타 피해 배율 증가")]
    [SerializeField] float _diamondCritDamage = 0.1f;

    /// <summary>누군가의 보석이 바뀌었을 때 (UI 갱신용, 바뀐 플레이어)</summary>
    public event Action<PlayerController> OnGemsChanged;

    // 플레이어마다 스킬 4개의 보석
    readonly Dictionary<PlayerController, Socket[]> _byPlayer = new();
    // 플레이어마다 보관함 (아직 박지 않은 보석)
    readonly Dictionary<PlayerController, List<GemType>> _stored = new();
    PlayerController _localPlayer; // 이 화면의 플레이어 (캐릭터를 바꾸면 새 오브젝트로 보석을 옮긴다)

    public int MaxGems => _maxGems;
    public int StorageSize => _storageSize;
    /// <summary>지금 보석을 없애면 받는 골드 (상점이 아니면 0 = 그냥 부서진다)</summary>
    public int SellPrice => ShopNode.IsActive ? _sellPrice : 0;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 이 플레이어의 보석 (없으면 만든다). player가 null이면 빈 칸 (읽기 전용으로만 쓴다)
    Socket[] Sockets(PlayerController player)
    {
        if (player == null) return NewSockets();
        if (!_byPlayer.TryGetValue(player, out var sockets))
        {
            sockets = NewSockets();
            _byPlayer[player] = sockets;
        }
        return sockets;
    }

    Socket[] NewSockets() => new[] { new Socket(_maxGems), new Socket(_maxGems), new Socket(_maxGems), new Socket(_maxGems) };

    /// <summary>
    /// 이 화면의 플레이어가 바뀌었을 때 (게임 시작, 연습방에서 캐릭터 교체).
    /// 예전 플레이어의 보석을 새 플레이어로 옮기고, 붙어 있던 강화는 새 캐릭터 것으로 다시 붙인다
    /// (그 캐릭터에 없는 강화면 보석만 남는다).
    /// </summary>
    public void SetPlayer(PlayerController player)
    {
        if (_localPlayer != null && _localPlayer != player && _byPlayer.TryGetValue(_localPlayer, out var old))
        {
            _byPlayer.Remove(_localPlayer);
            if (player != null) _byPlayer[player] = old;
        }
        if (_localPlayer != null && _localPlayer != player && _stored.TryGetValue(_localPlayer, out var oldStored))
        {
            _stored.Remove(_localPlayer);
            if (player != null) _stored[player] = oldStored;
        }
        _localPlayer = player;
        CleanupDestroyed();

        if (player != null)
        {
            var sockets = Sockets(player);
            for (int i = 0; i < sockets.Length; i++)
            {
                var s = sockets[i];
                s.upgrade = null;
                if (s.FullSet != GemType.None) ApplyUpgrade(player, (SKILL)i, s);
            }
        }
        OnGemsChanged?.Invoke(player);
    }

    // 사라진 플레이어의 보석은 지운다
    void CleanupDestroyed()
    {
        List<PlayerController> dead = null;
        foreach (var key in _byPlayer.Keys)
            if (key == null) (dead ??= new List<PlayerController>()).Add(key);
        if (dead != null) foreach (var key in dead) _byPlayer.Remove(key);

        dead = null;
        foreach (var key in _stored.Keys)
            if (key == null) (dead ??= new List<PlayerController>()).Add(key);
        if (dead != null) foreach (var key in dead) _stored.Remove(key);
    }

    // ── 보관함 ───────────────────────────────────────────────

    List<GemType> Stored(PlayerController player)
    {
        if (player == null) return new List<GemType>();
        if (!_stored.TryGetValue(player, out var list))
        {
            list = new List<GemType>();
            _stored[player] = list;
        }
        return list;
    }

    /// <summary>이 플레이어의 보관함 (넣은 순서)</summary>
    public IReadOnlyList<GemType> GetStored(PlayerController player) => Stored(player);

    /// <summary>보관함에 빈 칸이 있는지</summary>
    public bool CanStore(PlayerController player) => player != null && Stored(player).Count < _storageSize;

    /// <summary>보석을 보관함에 넣는다. 가득 찼으면 false</summary>
    public bool StoreGem(PlayerController player, GemType gem)
    {
        if (gem == GemType.None || !CanStore(player)) return false;
        Stored(player).Add(gem);
        OnGemsChanged?.Invoke(player);
        return true;
    }

    /// <summary>보관함의 index번째 보석을 새 보석으로 바꾼다 (기존 보석은 버려진다). 바꿨으면 true</summary>
    public bool ReplaceStored(PlayerController player, int index, GemType gem)
    {
        var list = Stored(player);
        if (gem == GemType.None || index < 0 || index >= list.Count) return false;
        list[index] = gem;
        OnGemsChanged?.Invoke(player);
        return true;
    }

    /// <summary>보관함의 index번째 보석을 꺼낸다 (없으면 None)</summary>
    public GemType TakeStored(PlayerController player, int index)
    {
        var list = Stored(player);
        if (index < 0 || index >= list.Count) return GemType.None;
        var gem = list[index];
        list.RemoveAt(index);
        OnGemsChanged?.Invoke(player);
        return gem;
    }

    /// <summary>보관함의 index번째 보석을 버린다 (상점이면 판다). 없앴으면 true</summary>
    public bool DiscardStored(PlayerController player, int index)
    {
        if (TakeStored(player, index) == GemType.None) return false;
        PaySellPrice();
        return true;
    }

    // 상점에서 없앤 보석은 판 것으로 친다
    void PaySellPrice()
    {
        if (SellPrice > 0 && IngameManager.Instance != null) IngameManager.Instance.AddGold(SellPrice);
    }

    // ── 조회 ─────────────────────────────────────────────────

    /// <summary>이 스킬의 slot번째 칸에 박힌 보석 (빈 칸이면 None)</summary>
    public GemType GetGem(PlayerController player, SKILL skill, int slot) => Sockets(player)[(int)skill].slots[slot];
    /// <summary>이 스킬에 박힌 보석 수 (종류 상관없이)</summary>
    public int GetCount(PlayerController player, SKILL skill) => _maxGems - Sockets(player)[(int)skill].Count(GemType.None);
    /// <summary>이 스킬에 박힌 이 보석의 수</summary>
    public int GetCount(PlayerController player, SKILL skill, GemType gem) => Sockets(player)[(int)skill].Count(gem);

    /// <summary>이 스킬에 붙은 강화 (없으면 null)</summary>
    public SkillUpgradeSO GetChosen(PlayerController player, SKILL skill) => Sockets(player)[(int)skill].upgrade;

    /// <summary>이 플레이어가 이 스킬에 이 보석을 3개 박으면 붙는 강화 (그 플레이어의 캐릭터 기준, 없으면 null)</summary>
    public SkillUpgradeSO GetUpgradeFor(PlayerController player, SKILL skill, GemType gem)
    {
        var track = GetTrack(player, skill);
        if (track?.upgrades == null) return null;
        foreach (var up in track.upgrades)
            if (up != null && up.gem == gem) return up;
        return null;
    }

    /// <summary>이 스킬에 보석을 더 박을 빈 칸이 있는지</summary>
    public bool CanSocket(PlayerController player, SKILL skill) => GetCount(player, skill) < _maxGems;

    // ── 박기 · 빼기 ──────────────────────────────────────────

    /// <summary>보석을 앞쪽 빈 칸에 박는다. 세 칸이 같은 보석이 되면 강화가 붙는다. 박았으면 true</summary>
    public bool AddGem(PlayerController player, SKILL skill, GemType gem)
    {
        if (player == null || gem == GemType.None || !CanSocket(player, skill)) return false;
        var s = Sockets(player)[(int)skill];
        s.slots[Array.IndexOf(s.slots, GemType.None)] = gem;

        if (s.FullSet != GemType.None)
        {
            ApplyUpgrade(player, skill, s);
            if (s.upgrade != null && FloatingTextManager.Instance != null)
                FloatingTextManager.Instance.ShowItemEffect($"{SkillName(skill)} 강화: {s.upgrade.upgradeName}!", GemColor(gem), player.transform.position);
        }

        Debug.Log($"[SkillGem] {player.name} {SkillName(skill)} ← {GemName(gem)} ({GetCount(player, skill)}/{_maxGems})");
        OnGemsChanged?.Invoke(player);
        return true;
    }

    /// <summary>slot번째 칸의 보석을 뺀다. 뺀 보석은 사라진다 (상점이면 판다). 강화가 붙어 있었으면 함께 풀린다. 뺐으면 true</summary>
    public bool RemoveGem(PlayerController player, SKILL skill, int slot)
    {
        if (player == null) return false;
        var s = Sockets(player)[(int)skill];
        if (slot < 0 || slot >= s.slots.Length || s.slots[slot] == GemType.None) return false;

        s.slots[slot] = GemType.None;
        RemoveUpgrade(player, s);
        PaySellPrice();
        OnGemsChanged?.Invoke(player);
        return true;
    }

    void ApplyUpgrade(PlayerController player, SKILL skill, Socket s)
    {
        var up = GetUpgradeFor(player, skill, s.FullSet);
        if (up == null)
        {
            Debug.LogWarning($"[SkillGem] {SkillName(skill)}에 {GemName(s.FullSet)} 강화가 연결되지 않았습니다.");
            return;
        }
        s.upgrade = up;
        player.ApplySkillUpgrade(up.type);
    }

    void RemoveUpgrade(PlayerController player, Socket s)
    {
        if (s.upgrade != null && player != null) player.RemoveSkillUpgrade(s.upgrade.type);
        s.upgrade = null;
    }

    // ── 스탯 (PlayerController·스킬이 물어본다) ───────────────

    float Count(PlayerController player, SKILL skill, GemType gem)
    {
        if (player == null || !_byPlayer.TryGetValue(player, out var sockets)) return 0; // 매 타격마다 불리므로 새로 만들지 않는다
        return sockets[(int)skill].Count(gem);
    }

    /// <summary>피해 보너스 (비율)</summary>
    public float DamageBonus(PlayerController player, SKILL skill) => Count(player, skill, GemType.Ruby) * _rubyDamage;
    /// <summary>쿨타임·마나 감소 / 기본기 공격 속도 보너스 (비율)</summary>
    public float SpeedBonus(PlayerController player, SKILL skill) => Count(player, skill, GemType.Sapphire) * _sapphireSpeed;
    /// <summary>범위 보너스 (비율)</summary>
    public float RangeBonus(PlayerController player, SKILL skill) => Count(player, skill, GemType.Emerald) * _emeraldRange;
    /// <summary>치명타 확률 보너스 (%p)</summary>
    public float CritRateBonus(PlayerController player, SKILL skill) => Count(player, skill, GemType.Diamond) * _diamondCritRate;
    /// <summary>치명타 피해 배율 보너스</summary>
    public float CritDamageBonus(PlayerController player, SKILL skill) => Count(player, skill, GemType.Diamond) * _diamondCritDamage;

    /// <summary>보석 count개의 스탯 설명 (예: "피해 +16%"). 총잡이 기본기의 에메랄드는 탄 크기</summary>
    public string StatText(PlayerController player, SKILL skill, GemType gem, int count)
    {
        switch (gem)
        {
            case GemType.Ruby: return $"피해 +{Pct(_rubyDamage * count)}%";
            case GemType.Sapphire:
                return skill == SKILL.MAIN ? $"공격 속도 +{Pct(_sapphireSpeed * count)}%" : $"쿨타임·마나 -{Pct(_sapphireSpeed * count)}%";
            case GemType.Emerald:
                return skill == SKILL.MAIN && CharacterIdOf(player) == GunnerId
                    ? $"탄 크기 +{Pct(_emeraldRange * count)}%" : $"범위 +{Pct(_emeraldRange * count)}%";
            case GemType.Diamond: return $"치명타 확률 +{_diamondCritRate * count:0.#}%, 치명타 피해 +{Pct(_diamondCritDamage * count)}%";
            default: return "";
        }
    }

    /// <summary>이 스킬에 박힌 보석들의 설명 (보석 종류마다 한 줄, 예: "루비 2개  피해 +16%"). 없으면 빈 글자</summary>
    public string SocketText(PlayerController player, SKILL skill)
    {
        string text = "";
        for (var gem = GemType.Ruby; gem <= GemType.Diamond; gem++)
        {
            int count = GetCount(player, skill, gem);
            if (count == 0) continue;
            if (text != "") text += "\n";
            text += $"<color=#{ColorUtility.ToHtmlStringRGB(GemColor(gem))}>{GemName(gem)} {count}개</color>  {StatText(player, skill, gem, count)}";
        }
        return text;
    }

    static string Pct(float v) => Mathf.RoundToInt(v * 100f).ToString();

    // ── 보석 얻기 ─────────────────────────────────────────────

    public static GemType RandomGem() => (GemType)UnityEngine.Random.Range((int)GemType.Ruby, (int)GemType.Diamond + 1);

    /// <summary>상자에서 나온 보석을 주웠을 때: 주운 플레이어는 그 보석을, 다른 플레이어도 무작위로 하나씩 받는다</summary>
    public void GiveGem(PlayerController picker, GemType gem) => StartCoroutine(RewardRoutine(picker, gem));

    /// <summary>스테이지 보상: 플레이어마다 무작위 보석 하나를 보관함에 넣는다</summary>
    public IEnumerator StageRewardRoutine() => RewardRoutine();

    /// <summary>전투 보상 (지금은 스테이지 보상과 같다)</summary>
    public IEnumerator CombatRewardRoutine() => RewardRoutine();

    /// <summary>
    /// 플레이어마다 무작위 보석 하나를 보관함에 넣는다 (박는 것은 상점의 보석함에서).
    /// 보관함이 가득이면 보관함의 보석 하나와 바꾸거나 넘기는 창을 띄운다 (한 명씩 차례로)
    /// </summary>
    /// <param name="picker">상자에서 나온 보석을 주운 플레이어 (picked를 그대로 받는다. 나머지 플레이어는 무작위)</param>
    IEnumerator RewardRoutine(PlayerController picker = null, GemType picked = GemType.None)
    {
        var players = new List<PlayerController>(PlayerController.All);
        foreach (var player in players)
        {
            if (player == null) continue;
            var gem = picked != GemType.None && player == picker ? picked : RandomGem();

            // 보관함이 가득인데 보석함을 열어 둔 상태면, 닫거나 자리를 비울 때까지 기다린다 (창이 겹치지 않게)
            if (!CanStore(player)) yield return new WaitUntil(() => !UIGemSocket.IsOpen || CanStore(player));
            if (player == null) continue;

            if (StoreGem(player, gem))
            {
                SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 1.1f, 0.7f);
                if (FloatingTextManager.Instance != null)
                    FloatingTextManager.Instance.ShowItemEffect($"보석 획득: {GemName(gem)} ({GetStored(player).Count}/{_storageSize})", GemColor(gem), player.transform.position);
                continue;
            }

            bool done = false;
            UIGemSocket.OpenFullStorage(player, gem, _ => done = true);
            yield return new WaitUntil(() => done);
        }
    }

    /// <summary>보관함 창을 연다: 보관한 보석을 골라 원하는 스킬에 박는다 (닫을 때까지 여러 번)</summary>
    public void OpenStorage(PlayerController player, Action onClosed = null)
    {
        UIGemSocket.OpenStorage(player, onClosed);
    }

    // ── 이름·색·아이콘 ───────────────────────────────────────

    public Sprite GemIcon(GemType gem)
    {
        int i = (int)gem - 1;
        return _gemIcons != null && i >= 0 && i < _gemIcons.Length ? _gemIcons[i] : null;
    }

    public static string GemName(GemType gem) => gem switch
    {
        GemType.Ruby => "루비",
        GemType.Sapphire => "사파이어",
        GemType.Emerald => "에메랄드",
        GemType.Diamond => "다이아",
        _ => "",
    };

    public static Color GemColor(GemType gem) => gem switch
    {
        GemType.Ruby => new Color(1f, 0.35f, 0.4f),
        GemType.Sapphire => new Color(0.35f, 0.6f, 1f),
        GemType.Emerald => new Color(0.35f, 0.9f, 0.5f),
        GemType.Diamond => new Color(0.85f, 0.95f, 1f),
        _ => Color.white,
    };

    /// <summary>보석의 한 줄 설명 (보상·상점용)</summary>
    public static string GemSummary(GemType gem) => gem switch
    {
        GemType.Ruby => "피해 증가",
        GemType.Sapphire => "공격 속도 / 쿨타임·마나 감소",
        GemType.Emerald => "범위 증가",
        GemType.Diamond => "치명타 확률·치명타 피해 증가",
        _ => "",
    };

    public static string SkillName(SKILL skill) => skill switch
    {
        SKILL.MAIN => "기본기",
        SKILL.SUB => "회피기",
        SKILL.SUPER => "특수기",
        SKILL.SPECIAL => "필살기",
        _ => skill.ToString()
    };

    const string DefaultCharacterId = "rabbit_sword";
    const string GunnerId = "rabbit_gunner";

    // 그 플레이어 캐릭터의 그 스킬 트랙
    Track GetTrack(PlayerController player, SKILL skill)
    {
        if (_tracks == null) return null;
        string current = CharacterIdOf(player);
        foreach (var track in _tracks)
        {
            string id = string.IsNullOrEmpty(track.characterId) ? DefaultCharacterId : track.characterId;
            if (track.skill == skill && id == current) return track;
        }
        return null;
    }

    // 플레이어의 캐릭터 (모르면 이 화면에서 고른 캐릭터)
    static string CharacterIdOf(PlayerController player)
    {
        if (player != null && !string.IsNullOrEmpty(player.CharacterId)) return player.CharacterId;
        var c = IngameManager.Instance != null ? IngameManager.Instance.CurrentCharacter : null;
        return c != null && !string.IsNullOrEmpty(c.characterId) ? c.characterId : DefaultCharacterId;
    }
}
