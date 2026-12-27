using UnityEngine;
using UnityEngine.UI;
using static Defines;

/// <summary>
/// 플레이어를 따라다니며 스킬의 쿨다운을 알려주는 스크립트
/// </summary>
public class UIPlayerSkill : MonoBehaviour
{
    [SerializeField] PlayerController _targetPlayer; // 코드에서 자동으로 받아오게 수정
    [SerializeField] Transform _mainSkill;
    [SerializeField] Transform _subSkill;
    [SerializeField] Transform _superSkill;
    [SerializeField] Transform _specialSkill;

    Image _mainShadow;
    Image _subShadow;
    Image _superShadow;
    Image _specialShadow;

    Image _mainOutline;
    Image _subOutline;
    Image _superOutline;
    Image _specialOutline;

    // Child(0) - Outline, Child(1) - Icon, Child(2) - CooldownShadow

    void Start()
    {
        _mainShadow = _mainSkill.GetChild(2).GetComponent<Image>();
        _subShadow = _subSkill.GetChild(2).GetComponent<Image>();
        _superShadow = _superSkill.GetChild(2).GetComponent<Image>();
        _specialShadow = _specialSkill.GetChild(2).GetComponent<Image>();

        _mainOutline = _mainSkill.GetChild(0).GetComponent<Image>();
        _subOutline = _subSkill.GetChild(0).GetComponent<Image>();
        _superOutline = _superSkill.GetChild(0).GetComponent<Image>();
        _specialOutline = _specialSkill.GetChild(0).GetComponent<Image>();
    }
    /// <summary>이 캐릭터 프리팹에 들어 있는 스킬 아이콘 (상태 패널이 캐릭터에 맞는 아이콘을 보여줄 때 쓴다)</summary>
    public Sprite GetIcon(SKILL type)
    {
        Transform slot = type switch
        {
            SKILL.MAIN => _mainSkill,
            SKILL.SUB => _subSkill,
            SKILL.SUPER => _superSkill,
            _ => _specialSkill,
        };
        if (slot == null || slot.childCount < 2) return null;
        var icon = slot.GetChild(1).GetComponent<Image>(); // Child(1) - Icon
        return icon != null ? icon.sprite : null;
    }

    // ── 회피기 충전 칸 ─────────────────────────────────────────
    // 회피기를 여러 번 충전할 수 있을 때(연속 도약), 아이콘 아래쪽에 충전 수만큼 작은 칸을 그린다.
    // 쓸 수 있는 칸은 밝게 가득 차 있고, 충전 중인 칸은 왼쪽부터 차오른다
    static readonly Color ChargeBack = new Color(0f, 0f, 0f, 0.8f);
    static readonly Color ChargeReady = new Color(0.55f, 0.95f, 1f);
    static readonly Color ChargeFilling = new Color(0.45f, 0.6f, 0.75f);
    const float ChargeBarHeight = 8f, ChargeBarGap = 2f, ChargeBarBorder = 1.5f;

    RectTransform _chargeRoot;
    Image[] _chargeFills = new Image[0];
    float _chargeFillWidth; // 가득 찬 칸의 가로 길이

    /// <param name="progress">다음 충전이 얼마나 찼는지 (0 ~ 1)</param>
    public void SetDashCharges(int charges, int max, float progress)
    {
        if (max <= 1) // 한 번만 쓸 수 있으면 아이콘의 쿨타임 표시로 충분하다
        {
            if (_chargeRoot != null) _chargeRoot.gameObject.SetActive(false);
            return;
        }
        if (_chargeFills.Length != max) BuildChargeBars(max);
        _chargeRoot.gameObject.SetActive(true);

        for (int i = 0; i < max; i++)
        {
            float fill = i < charges ? 1f : i == charges ? progress : 0f;
            _chargeFills[i].rectTransform.sizeDelta = new Vector2(_chargeFillWidth * fill, ChargeBarHeight - ChargeBarBorder * 2f);
            _chargeFills[i].color = i < charges ? ChargeReady : ChargeFilling;
        }
    }

    void BuildChargeBars(int max)
    {
        if (_chargeRoot != null) Destroy(_chargeRoot.gameObject);

        var icon = (RectTransform)_subSkill.GetChild(1);
        _chargeRoot = new GameObject("DashCharges", typeof(RectTransform)).GetComponent<RectTransform>();
        _chargeRoot.SetParent(_subSkill, false); // 마지막 자식 → 쿨타임 그림자보다 위에 그려진다
        _chargeRoot.anchoredPosition = icon.anchoredPosition;

        float iconWidth = icon.sizeDelta.x;
        float width = (iconWidth - ChargeBarGap * (max - 1)) / max;
        float y = -icon.sizeDelta.y * 0.5f + ChargeBarHeight * 0.5f;
        _chargeFillWidth = width - ChargeBarBorder * 2f;
        _chargeFills = new Image[max];
        for (int i = 0; i < max; i++)
        {
            float left = -iconWidth * 0.5f + (width + ChargeBarGap) * i;
            MakeBar("Back", left, y, width, ChargeBarHeight, ChargeBack);
            _chargeFills[i] = MakeBar("Fill", left + ChargeBarBorder, y, _chargeFillWidth, ChargeBarHeight - ChargeBarBorder * 2f, ChargeReady);
        }
    }

    // 왼쪽 끝이 기준인 사각형 (가로 길이만 바꾸면 왼쪽부터 차오른다)
    Image MakeBar(string name, float left, float y, float width, float height, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.SetParent(_chargeRoot, false);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(left, y);
        rt.sizeDelta = new Vector2(width, height);
        return img;
    }

    public void SetCoolDown(SKILL type, float amount)
    {
        switch ((int)type)
        {
            case 0:
                _mainShadow.fillAmount = amount;
                _mainOutline.enabled = amount <= 0f;
                break;
            case 1:
                _subShadow.fillAmount = amount;
                _subOutline.enabled = amount <= 0f;
                break;
            case 2:
                _superShadow.fillAmount = amount;
                _superOutline.enabled = amount <= 0f;
                break;
            case 3:
                _specialShadow.fillAmount = amount;
                _specialOutline.enabled = amount <= 0f;
                break;
        }

    }
}
