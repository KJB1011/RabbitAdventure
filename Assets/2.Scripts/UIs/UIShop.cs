using UnityEngine;
using UnityEngine.Serialization;
using static Defines;

/// <summary>
/// 상점을 관리하는 UI 스크립트
/// 위: 보석 4개 (루비·사파이어·에메랄드·다이아, 몇 번이고 구매) / 아래: 고정 아이템 3개
/// </summary>
public class UIShop : MonoBehaviour
{
    [Header("보석 슬롯 (위 4개, 순서: 루비·사파이어·에메랄드·다이아)")]
    [FormerlySerializedAs("_skillSlots")]
    [SerializeField] ShopSlot[] _gemSlots = new ShopSlot[4];
    [FormerlySerializedAs("_masteryPrice")]
    [SerializeField] int _gemPrice = 30;

    [Header("고정 아이템 슬롯 (아래 3개)")]
    [SerializeField] ShopSlot[] _fixedSlots;

    [Header("고정 아이템 설정")]
    [SerializeField] Sprite _hpIcon;
    [SerializeField] Sprite _atkIcon;
    [SerializeField] Sprite _critIcon;
    [SerializeField] int _hpPrice = 5;
    [SerializeField] int _atkPrice = 5;
    [SerializeField] int _critPrice = 5;

    // 구매 후 스탯 패널 갱신용
    private UIShopPlayerStats _statsUI;

    void Awake()
    {
        _statsUI = GetComponentInChildren<UIShopPlayerStats>();
    }

    void OnEnable()
    {
        RefreshShop();
    }

    public void RefreshShop()
    {
        SetupGemSlots();
        SetupFixedSlots();
        _statsUI?.Refresh();
    }

    // ── 보석 슬롯 ─────────────────────────────────────────────
    private void SetupGemSlots()
    {
        var gems = SkillGemManager.Instance;
        for (int i = 0; i < _gemSlots.Length; i++)
        {
            if (_gemSlots[i] == null) continue;
            var gem = (GemType)(i + 1);
            _gemSlots[i].SetupGem(
                gem, gems != null ? gems.GemIcon(gem) : null, SkillGemManager.GemName(gem),
                $"{SkillGemManager.GemSummary(gem)}\n사면 보관함에 들어갑니다 (보석함에서 스킬에 박기).\n같은 보석 3개를 박으면 강화가 붙습니다.",
                _gemPrice, OnPurchased);
        }
    }

    // ── 고정 아이템 슬롯 ──────────────────────────────────────
    private void SetupFixedSlots()
    {
        if (_fixedSlots.Length < 3) return;

        _fixedSlots[0].SetupFixedItem(
            ITEM.HP, _hpIcon,
            "HP를 1 회복합니다.",
            _hpPrice, OnPurchased);

        _fixedSlots[1].SetupFixedItem(
            ITEM.ATKUP, _atkIcon,
            "공격력을 1 증가시킵니다.",
            _atkPrice, OnPurchased);

        _fixedSlots[2].SetupFixedItem(
            ITEM.CRITRATEUP, _critIcon,
            "치명타 확률을 1% 증가시킵니다.",
            _critPrice, OnPurchased);
    }

    // ── 구매 완료 콜백 ────────────────────────────────────────
    private void OnPurchased()
    {
        SoundManager.Instance.PlaySFX("SFX/DropCoin");
        // 구매 후 스탯 패널 즉시 갱신
        _statsUI?.Refresh();
    }
}
