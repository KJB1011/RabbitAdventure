using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 토끼 마법사의 마나(MP) 게이지.
/// 총잡이 탄환 줄(UIAmmoBar)처럼 플레이어를 따라다니는 스킬칸 바로 바깥쪽에 세로로 길게 붙는다
/// (RabbitMageSkills가 UIManaBar.Create로 생성).
///   - 채워진 부분 : 아래에서부터 하늘색 (필살기를 쓸 수 있는 양 이상이면 밝게)
///   - 눈금        : 필살기 최소 마나 높이에 가로 줄 하나
///   - 마나가 모자라 스킬을 못 쓰면 잠깐 빨갛게 깜빡인다 (Flash)
/// 오브젝트·이미지는 코드에서 만든다.
/// </summary>
public class UIManaBar : MonoBehaviour
{
    static readonly Color BackColor = new Color(0.08f, 0.09f, 0.16f, 0.85f);
    static readonly Color FillColor = new Color(0.35f, 0.62f, 1f);          // 필살기 최소 마나 미만
    static readonly Color FillReadyColor = new Color(0.55f, 0.85f, 1f);     // 필살기를 쓸 수 있을 만큼
    static readonly Color MarkColor = new Color(1f, 1f, 1f, 0.8f);
    static readonly Color WarnColor = new Color(1f, 0.35f, 0.35f);

    const float ColumnHeight = 190f; // 스킬칸 4개 높이와 비슷하게 (UIAmmoBar와 같게, 월드 캔버스 단위)
    const float Width = 14f;
    const float SideOffset = 44f;    // 스킬칸 가운데에서 게이지 가운데까지 (UIAmmoBar와 같게)

    RectTransform _rect;
    Transform _player;
    Image _fill;
    float _warnUntil;
    float _ratio, _readyRatio;

    /// <summary>스킬칸(UIPlayerSkill) 바깥쪽에 세로 마나 게이지를 만든다</summary>
    /// <param name="readyRatio">필살기를 쓸 수 있는 최소 마나 비율 (눈금 높이)</param>
    public static UIManaBar Create(Transform skillColumn, Transform player, float readyRatio)
    {
        var go = new GameObject("ManaBar", typeof(RectTransform));
        go.layer = skillColumn.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(skillColumn, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(Width, ColumnHeight);
        rect.anchoredPosition = new Vector2(-SideOffset, 0f);

        var bar = go.AddComponent<UIManaBar>();
        bar._rect = rect;
        bar._player = player;
        bar._readyRatio = readyRatio;

        var white = MakeWhiteSprite();
        MakeImage("Back", rect, white, BackColor, new Vector2(0.5f, 0f), new Vector2(0f, -ColumnHeight * 0.5f), new Vector2(Width, ColumnHeight));

        // 채움: 아래쪽 끝 기준, 세로로 양을 보여준다
        bar._fill = MakeImage("Fill", rect, white, FillColor, new Vector2(0.5f, 0f), new Vector2(0f, -ColumnHeight * 0.5f + 2f), new Vector2(Width - 4f, ColumnHeight - 4f));
        bar._fill.type = Image.Type.Filled;
        bar._fill.fillMethod = Image.FillMethod.Vertical;
        bar._fill.fillOrigin = (int)Image.OriginVertical.Bottom;

        // 필살기 최소 마나 눈금
        MakeImage("Mark", rect, white, MarkColor, new Vector2(0.5f, 0.5f), new Vector2(0f, -ColumnHeight * 0.5f + ColumnHeight * readyRatio), new Vector2(Width + 6f, 2f));
        return bar;
    }

    /// <summary>마나 비율(0~1) 갱신</summary>
    public void Set(float ratio)
    {
        _ratio = Mathf.Clamp01(ratio);
        if (_fill == null) return;
        _fill.fillAmount = _ratio;
        if (Time.time >= _warnUntil)
            _fill.color = _boost ? BoostColor : (_ratio >= _readyRatio ? FillReadyColor : FillColor);
    }

    static readonly Color BoostColor = new Color(1f, 0.85f, 0.4f); // 마나 소모 절반 (마법사 비전 가속)
    bool _boost;

    /// <summary>마나 소모가 줄어든 동안 게이지를 금색으로</summary>
    public void SetBoost(bool on)
    {
        if (_boost == on) return;
        _boost = on;
        Set(_ratio);
    }

    /// <summary>마나가 모자라 스킬을 못 썼을 때 잠깐 빨갛게</summary>
    public void Flash()
    {
        _warnUntil = Time.time + 0.2f;
        if (_fill != null) _fill.color = WarnColor;
    }

    void Update()
    {
        // 깜빡임이 끝나면 원래 색으로 (Set이 다시 불리지 않아도)
        if (_fill != null && _warnUntil > 0f && Time.time >= _warnUntil)
        {
            _warnUntil = 0f;
            _fill.color = _boost ? BoostColor : (_ratio >= _readyRatio ? FillReadyColor : FillColor);
        }
    }

    // 스킬칸은 플레이어가 바라보는 반대쪽에 붙는다 → 마나 게이지는 스킬칸의 더 바깥쪽에 (UIAmmoBar와 같은 방식)
    void LateUpdate()
    {
        if (_player == null || _rect == null || _rect.parent == null) return;
        float side = _rect.parent.position.x < _player.position.x ? -1f : 1f; // -1: 스킬칸이 왼쪽 (오른쪽을 보는 중)
        _rect.anchoredPosition = new Vector2(SideOffset * side, 0f);
    }

    static Image MakeImage(string name, RectTransform parent, Sprite sprite, Color color, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // Image.Type.Filled는 스프라이트가 있어야 동작하므로 흰색 사각형 스프라이트를 코드로 만든다
    static Sprite _white;
    static Sprite MakeWhiteSprite()
    {
        if (_white == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            _white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        }
        return _white;
    }
}
