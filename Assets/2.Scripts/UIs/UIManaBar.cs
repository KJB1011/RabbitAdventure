using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 토끼 마법사의 마나(MP) 게이지.
/// 머리 위 HP 숫자 바로 아래에 가로 막대로 붙는다 (RabbitMageSkills가 UIManaBar.Create로 생성).
///   - 채워진 부분 : 하늘색 (필살기를 쓸 수 있는 양 이상이면 밝게)
///   - 눈금        : 필살기 최소 마나 위치에 세로 줄 하나
///   - 마나가 모자라 스킬을 못 쓰면 잠깐 빨갛게 깜빡인다 (Flash)
/// 오브젝트·이미지는 코드에서 만든다 (UIAmmoBar와 같은 방식).
/// </summary>
public class UIManaBar : MonoBehaviour
{
    static readonly Color BackColor = new Color(0.08f, 0.09f, 0.16f, 0.85f);
    static readonly Color FillColor = new Color(0.35f, 0.62f, 1f);          // 필살기 최소 마나 미만
    static readonly Color FillReadyColor = new Color(0.55f, 0.85f, 1f);     // 필살기를 쓸 수 있을 만큼
    static readonly Color MarkColor = new Color(1f, 1f, 1f, 0.75f);
    static readonly Color WarnColor = new Color(1f, 0.35f, 0.35f);

    const float Width = 80f;   // HP 숫자 칸과 같은 너비 (월드 캔버스 단위)
    const float Height = 9f;
    const float Gap = 24f;     // HP 숫자 가운데에서 게이지 가운데까지 (아래쪽)

    Image _fill;
    float _warnUntil;
    float _ratio, _readyRatio;

    /// <summary>hpText(머리 위 HP 숫자) 바로 아래에 마나 게이지를 만든다</summary>
    /// <param name="readyRatio">필살기를 쓸 수 있는 최소 마나 비율 (눈금 위치)</param>
    public static UIManaBar Create(RectTransform hpText, float readyRatio)
    {
        var go = new GameObject("ManaBar", typeof(RectTransform));
        go.layer = hpText.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(hpText.parent, false);
        rect.anchorMin = hpText.anchorMin;
        rect.anchorMax = hpText.anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(Width, Height);
        rect.anchoredPosition = hpText.anchoredPosition + new Vector2(0f, -Gap);

        var bar = go.AddComponent<UIManaBar>();
        bar._readyRatio = readyRatio;

        var white = MakeWhiteSprite();
        MakeImage("Back", rect, white, BackColor, new Vector2(0f, 0.5f), new Vector2(-Width * 0.5f, 0f), new Vector2(Width, Height));

        // 채움: 왼쪽 끝 기준, 가로 크기로 양을 보여준다
        bar._fill = MakeImage("Fill", rect, white, FillColor, new Vector2(0f, 0.5f), new Vector2(-Width * 0.5f + 1f, 0f), new Vector2(Width - 2f, Height - 2f));
        bar._fill.type = Image.Type.Filled;
        bar._fill.fillMethod = Image.FillMethod.Horizontal;
        bar._fill.fillOrigin = 0;

        // 필살기 최소 마나 눈금
        MakeImage("Mark", rect, white, MarkColor, new Vector2(0.5f, 0.5f), new Vector2(-Width * 0.5f + Width * readyRatio, 0f), new Vector2(1.5f, Height + 4f));
        return bar;
    }

    /// <summary>마나 비율(0~1) 갱신</summary>
    public void Set(float ratio)
    {
        _ratio = Mathf.Clamp01(ratio);
        if (_fill == null) return;
        _fill.fillAmount = _ratio;
        if (Time.time >= _warnUntil)
            _fill.color = _ratio >= _readyRatio ? FillReadyColor : FillColor;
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
            _fill.color = _ratio >= _readyRatio ? FillReadyColor : FillColor;
        }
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
