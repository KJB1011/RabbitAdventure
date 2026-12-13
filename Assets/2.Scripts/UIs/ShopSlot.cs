using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DG.Tweening;
using static Defines;

/// <summary>
/// 상점에 있는 아이템 슬롯(버튼)을 담당하는 스크립트
/// 고정 아이템(HP·공격력 등) / 스킬 보석 두 종류가 있고, 둘 다 여러 번 구매할 수 있다.
/// 보석은 사면 박을 스킬을 고르는 창(UIGemSocket)이 열리고, 박았을 때만 돈을 낸다.
/// </summary>
public class ShopSlot : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("UI 참조")]
    [SerializeField] Image _itemImage;
    [SerializeField] TextMeshProUGUI _priceText;
    [SerializeField] RectTransform _imageRect;
    [SerializeField] GameObject _descPanel;
    [SerializeField] TextMeshProUGUI _nameText;   // 설명창의 이름 (비워 둬도 된다)
    [SerializeField] TextMeshProUGUI _descText;

    [Header("슬롯 설정")]
    [SerializeField] bool _isFixedItem = false; // 고정 아이템이면 체크 (마우스를 올려도 설명창이 안 열림)

    [Header("호버 설정")]
    [SerializeField] float _hoverScale = 1.15f;
    [SerializeField] float _hoverDuration = 0.15f;

    [Header("구매 알림")]
    [SerializeField] ShopNotification _notification;

    public enum SlotType { FixedItem, Gem }

    SlotType _slotType;
    ITEM _fixedItem;
    GemType _gem;
    int _price;
    bool _sold = false;
    Vector3 _originalScale;
    Action _onPurchased;

    // ── 슬롯 초기화 ───────────────────────────────────────────

    public void SetupFixedItem(ITEM item, Sprite icon, string desc, int price,
                                Action onPurchased = null)
    {
        _slotType = SlotType.FixedItem;
        _fixedItem = item;
        _price = price;
        _onPurchased = onPurchased;

        _itemImage.sprite = icon;
        if (_descText != null) _descText.text = desc;
        if (_descPanel != null) _descPanel.SetActive(false);

        SetSoldLook(false, $"{price} G");
        gameObject.SetActive(true);
    }

    /// <summary>보석 구매 슬롯 (몇 번이고 살 수 있다)</summary>
    public void SetupGem(GemType gem, Sprite icon, string name, string desc, int price, Action onPurchased = null)
    {
        _slotType = SlotType.Gem;
        _gem = gem;
        _price = price;
        _onPurchased = onPurchased;

        _itemImage.sprite = icon;
        if (_nameText != null) _nameText.text = name;
        if (_descText != null) _descText.text = desc;
        if (_descPanel != null) _descPanel.SetActive(false);

        SetSoldLook(false, $"{price} G");
        gameObject.SetActive(true);
    }

    void SetSoldLook(bool sold, string priceText)
    {
        _sold = sold;
        _itemImage.color = sold ? new Color(1f, 1f, 1f, 0.3f) : Color.white;
        _priceText.text = priceText;
    }

    void Awake()
    {
        _originalScale = _imageRect != null ? _imageRect.localScale : Vector3.one;
        if (_descPanel != null) _descPanel.SetActive(false);
    }

    // ── 호버 ─────────────────────────────────────────────────

    public void OnPointerEnter(PointerEventData _)
    {
        if (_imageRect != null)
            _imageRect.DOScale(_originalScale * _hoverScale, _hoverDuration)
                      .SetEase(Ease.OutBack);

        // 고정 아이템은 설명창 안 열림
        if (!_isFixedItem && _descPanel != null)
            _descPanel.SetActive(true);
    }

    public void OnPointerExit(PointerEventData _)
    {
        if (_imageRect != null)
            _imageRect.DOScale(_originalScale, _hoverDuration)
                      .SetEase(Ease.InBack);

        if (_descPanel != null)
            _descPanel.SetActive(false);
    }

    // ── 클릭 (구매) ──────────────────────────────────────────

    public void OnPointerClick(PointerEventData _)
    {
        if (_sold) return;

        if (IngameManager.Instance.Gold < _price)
        {
            ShowFloatingText("자금 부족!", Color.red);
            return;
        }

        if (_slotType == SlotType.Gem)
        {
            // 이 화면 플레이어의 스킬에 박는 창. 박았을 때만 돈을 낸다 (취소하면 그대로)
            if (UIGemSocket.IsOpen || SkillGemManager.Instance == null) return;
            if (_descPanel != null) _descPanel.SetActive(false);
            SkillGemManager.Instance.OpenSocket(IngameManager.Instance.Player, _gem, socketed =>
            {
                if (!socketed) return;
                IngameManager.Instance.SpendGold(_price);
                if (this == null) return;
                ShowFloatingText("구매완료!", new Color(0.2f, 0.9f, 0.2f));
                _onPurchased?.Invoke();
            });
            return;
        }

        IngameManager.Instance.SpendGold(_price);
        ApplyFixedItem();

        ShowFloatingText("구매완료!", new Color(0.2f, 0.9f, 0.2f));
        _onPurchased?.Invoke();
    }

    private void ApplyFixedItem()
    {
        var player = IngameManager.Instance.Player; // 상점을 쓰는 이 화면의 플레이어
        if (player == null) return;

        switch (_fixedItem)
        {
            case ITEM.HP: player.RecoverHp(1); break;
            case ITEM.ATKUP: player.AddAtk(1f); break;
            case ITEM.CRITRATEUP: player.AddCritRate(1f); break;
        }
    }

    // ── 알림 텍스트 ──────────────────────────────────────────

    private void ShowFloatingText(string content, Color color)
    {
        if (_notification == null)
        {
            Debug.LogWarning("[ShopSlot] _notification이 연결되지 않았습니다.");
            return;
        }
        _notification.Show(content, color, transform.position);
    }
}
