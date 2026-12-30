using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 토끼 총잡이 필살기 강화 "저격"의 화면.
/// 화면 전체를 살짝 어둡게 하고, 커서 위치에 조준경과 남은 시간을 보여준다.
/// (멀티플레이를 고려해 시간은 멈추거나 느리게 하지 않는다)
/// 코드에서 만들고(Create) 다 쓰면 Close로 지운다.
/// </summary>
public class SniperScopeUI : MonoBehaviour
{
    const float DarkAlpha = 0.45f;

    CanvasGroup _group;
    RectTransform _scope;
    TextMeshProUGUI _timeText;
    Canvas _canvas;

    public static SniperScopeUI Create()
    {
        var go = new GameObject("SniperScopeUI", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 3; // 인게임 UI(0) 위, 캐릭터 선택 창(5)·로딩 화면(10) 아래
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var ui = go.AddComponent<SniperScopeUI>();
        ui._canvas = canvas;
        ui._group = go.AddComponent<CanvasGroup>();
        ui._group.blocksRaycasts = false;
        ui._group.interactable = false;

        // 어두운 막
        var dark = NewImage("Dark", go.transform, null, new Color(0f, 0f, 0f, DarkAlpha));
        var dr = dark.rectTransform;
        dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one;
        dr.offsetMin = dr.offsetMax = Vector2.zero;

        // 조준경 (커서를 따라다님)
        var scope = NewImage("Scope", go.transform, Resources.Load<Sprite>("UI/SniperScope"), new Color(1f, 0.35f, 0.3f, 0.95f));
        ui._scope = scope.rectTransform;
        ui._scope.sizeDelta = new Vector2(140f, 140f);

        // 남은 시간 (조준경 위)
        var textGo = new GameObject("Time", typeof(RectTransform));
        textGo.transform.SetParent(ui._scope, false);
        ui._timeText = textGo.AddComponent<TextMeshProUGUI>();
        var anyText = FindAnyObjectByType<TextMeshProUGUI>(); // 게임에서 쓰는 글꼴과 같게
        if (anyText != null && anyText != ui._timeText) ui._timeText.font = anyText.font;
        ui._timeText.fontSize = 40f;
        ui._timeText.alignment = TextAlignmentOptions.Center;
        ui._timeText.color = new Color(1f, 0.9f, 0.85f);
        ui._timeText.raycastTarget = false;
        var tr = ui._timeText.rectTransform;
        tr.anchoredPosition = new Vector2(0f, 105f);
        tr.sizeDelta = new Vector2(200f, 60f);

        ui._group.alpha = 0f;
        ui._group.DOFade(1f, 0.2f);
        ui._scope.localScale = Vector3.one * 1.6f;
        ui._scope.DOScale(1f, 0.25f).SetEase(Ease.OutQuad);
        ui.FollowMouse();
        return ui;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>남은 시간 표시 (초)</summary>
    public void SetTime(float seconds)
    {
        if (_timeText == null) return;
        _timeText.text = seconds.ToString("0.0");
        // 1초 아래로 내려가면 빨갛게
        _timeText.color = seconds < 1f ? new Color(1f, 0.4f, 0.35f) : new Color(1f, 0.9f, 0.85f);
    }

    /// <summary>심장 박동처럼 조준경이 한 번 움찔한다</summary>
    public void Beat()
    {
        if (_scope == null) return;
        _scope.DOKill();
        _scope.localScale = Vector3.one * 1.18f;
        _scope.DOScale(1f, 0.22f).SetEase(Ease.OutQuad);
    }

    void Update() => FollowMouse();

    void FollowMouse()
    {
        if (_scope == null || Mouse.current == null) return;
        _scope.position = Mouse.current.position.ReadValue(); // Screen Space - Overlay: 화면 좌표 = 위치
    }

    /// <summary>쏘는 순간 조준경이 확 커지며 사라진다</summary>
    public void Close()
    {
        if (this == null) return;
        _scope.DOKill();
        _group.DOKill();
        _scope.DOScale(1.8f, 0.2f);
        _group.DOFade(0f, 0.25f).OnComplete(() => { if (this != null) Destroy(gameObject); });
    }

    void OnDestroy()
    {
        if (_scope != null) _scope.DOKill();
        if (_group != null) _group.DOKill();
    }
}
