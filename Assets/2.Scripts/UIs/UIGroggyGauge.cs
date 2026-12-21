using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보스 HP바 바로 아래에 붙는 그로기 게이지 (코드로 만든다, 최종보스처럼 그로기가 있는 보스가 쓴다).
/// 기믹을 수행하면 차오르고, 가득 차면 그로기 동안 번쩍이며 줄어든다.
/// </summary>
public class UIGroggyGauge : MonoBehaviour
{
    static readonly Color FillColor = new Color(1f, 0.72f, 0.2f);
    static readonly Color GroggyColor = new Color(1f, 0.95f, 0.55f);

    RectTransform _fill;
    Image _fillImage;
    CanvasGroup _group;
    float _value;
    Tween _valueTween;
    Tween _flashTween;

    /// <summary>보스 HP바 아래에 게이지를 만든다 (HP바가 없으면 null)</summary>
    public static UIGroggyGauge Create(string label = "그로기")
    {
        var hpBar = IngameManager.Instance != null ? IngameManager.Instance.GetHPBar() : null;
        if (hpBar == null) return null;
        var barRect = hpBar.transform as RectTransform;
        if (barRect == null || barRect.parent == null) return null;

        var root = new GameObject("UIGroggyGauge", typeof(RectTransform), typeof(CanvasGroup));
        var rt = (RectTransform)root.transform;
        rt.SetParent(barRect.parent, false);
        rt.SetSiblingIndex(barRect.GetSiblingIndex() + 1);
        rt.anchorMin = barRect.anchorMin;
        rt.anchorMax = barRect.anchorMax;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(barRect.sizeDelta.x * 0.4f, 16f);
        rt.anchoredPosition = barRect.anchoredPosition + new Vector2(0f, -barRect.sizeDelta.y - 12f);

        var gauge = root.AddComponent<UIGroggyGauge>();
        gauge._group = root.GetComponent<CanvasGroup>();
        gauge._group.blocksRaycasts = false;

        // 테두리 · 바탕
        var border = MakeImage("Border", rt, new Color(0.1f, 0.07f, 0.05f, 0.9f));
        Stretch(border, -3f);
        var back = MakeImage("Back", rt, new Color(0.25f, 0.2f, 0.15f, 0.85f));
        Stretch(back, 0f);

        // 채워지는 부분 (왼쪽부터 오른쪽으로, 앵커로 길이를 바꾼다)
        var fill = MakeImage("Fill", rt, FillColor);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        gauge._fill = fill;
        gauge._fillImage = fill.GetComponent<Image>();

        // 이름
        var textGo = new GameObject("Label", typeof(RectTransform));
        var textRt = (RectTransform)textGo.transform;
        textRt.SetParent(rt, false);
        textRt.anchorMin = new Vector2(0f, 0.5f);
        textRt.anchorMax = new Vector2(0f, 0.5f);
        textRt.pivot = new Vector2(1f, 0.5f);
        textRt.anchoredPosition = new Vector2(-12f, 0f);
        textRt.sizeDelta = new Vector2(160f, 30f);
        var text = textGo.AddComponent<TextMeshProUGUI>();
        if (IngameManager.Instance.UIFont != null) text.font = IngameManager.Instance.UIFont;
        text.text = label;
        text.fontSize = 22;
        text.alignment = TextAlignmentOptions.MidlineRight;
        text.color = FillColor;
        text.raycastTarget = false;

        gauge.SetValue(0f, true);
        gauge._group.alpha = 0f;
        gauge._group.DOFade(1f, 0.4f);
        return gauge;
    }

    static RectTransform MakeImage(string name, RectTransform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    static void Stretch(RectTransform rt, float pad)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(pad, pad);
        rt.offsetMax = new Vector2(-pad, -pad);
    }

    /// <summary>게이지 값 (0~1)</summary>
    public void SetValue(float value, bool immediate = false)
    {
        value = Mathf.Clamp01(value);
        _valueTween?.Kill();
        if (immediate) Apply(value);
        else _valueTween = DOTween.To(() => _value, Apply, value, 0.25f).SetEase(Ease.OutQuad).SetTarget(this);
    }

    void Apply(float v)
    {
        _value = v;
        if (_fill != null) _fill.anchorMax = new Vector2(v, 1f);
    }

    /// <summary>그로기 시작: 가득 찬 게이지가 번쩍이며 duration초 동안 줄어든다</summary>
    public void PlayGroggy(float duration)
    {
        _valueTween?.Kill();
        _flashTween?.Kill();
        Apply(1f);
        if (_fillImage != null)
        {
            _fillImage.color = Color.white;
            _flashTween = _fillImage.DOColor(GroggyColor, 0.18f).SetLoops(-1, LoopType.Yoyo).SetTarget(this);
        }
        transform.DOKill();
        transform.localScale = Vector3.one;
        transform.DOPunchScale(new Vector3(0.08f, 0.5f, 0f), 0.35f, 4, 0.5f);
        _valueTween = DOTween.To(() => _value, Apply, 0f, duration).SetEase(Ease.Linear).SetTarget(this);
    }

    /// <summary>그로기가 끝났을 때 (0에서 다시 쌓는다)</summary>
    public void EndGroggy()
    {
        _flashTween?.Kill();
        if (_fillImage != null) _fillImage.color = FillColor;
        SetValue(0f, true);
    }

    /// <summary>사라지면서 지운다</summary>
    public void Remove()
    {
        DOTween.Kill(this);
        transform.DOKill();
        if (_group == null) { Destroy(gameObject); return; }
        _group.DOKill();
        _group.DOFade(0f, 0.4f).OnComplete(() => Destroy(gameObject));
    }

    void OnDestroy()
    {
        DOTween.Kill(this);
        transform.DOKill();
        if (_group != null) _group.DOKill();
    }
}
