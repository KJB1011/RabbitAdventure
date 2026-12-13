using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Defines;

/// <summary>
/// 보석 박기 창. 씬에 미리 두지 않고 열 때 코드로 만든다 (UIRunResult와 같은 방식).
/// - 보석이 정해져 있으면 (상점) 스킬만 고른다. 취소하면 onDone(false).
/// - 보석이 None이면 (스테이지 보상) 위에서 보석 4개 중 하나를 고른 뒤 스킬을 고른다. 취소할 수 없다.
/// 다른 보석이 박힌 스킬을 고르면 "기존 보석이 사라진다" 확인창을 띄운다.
/// 열려 있는 동안 이 화면의 플레이어는 움직이지 않는다.
/// </summary>
public class UIGemSocket : MonoBehaviour
{
    static readonly Color PanelColor = new Color(0.11f, 0.10f, 0.17f, 0.97f);
    static readonly Color RowColor = new Color(1f, 1f, 1f, 0.06f);
    static readonly Color SubText = new Color(0.72f, 0.72f, 0.82f);
    static readonly Color Gold = new Color(1f, 0.85f, 0.35f);
    static readonly Color Warn = new Color(1f, 0.55f, 0.45f);
    static readonly Color EmptySlot = new Color(1f, 1f, 1f, 0.12f);

    const float PanelW = 1240f;
    const float RowH = 132f, RowGap = 14f;

    static UIGemSocket _instance;
    public static bool IsOpen => _instance != null;

    TMP_FontAsset _font;
    GemType _gem;
    bool _fixedGem;
    bool _cancellable;
    Action<bool> _onDone;
    bool _finished;
    bool _wasControllable;
    PlayerController _player;

    RectTransform _panel;
    float _rowsTop;
    readonly RectTransform[] _rows = new RectTransform[4];
    readonly Image[] _gemButtons = new Image[4];
    RectTransform _confirm;

    SkillGemManager Gems => SkillGemManager.Instance;

    /// <param name="player">보석을 박을 플레이어 (보석은 플레이어마다 따로)</param>
    /// <param name="gem">박을 보석 (None이면 창에서 고른다)</param>
    public static void Open(PlayerController player, GemType gem, string title, bool cancellable, Action<bool> onDone)
    {
        if (_instance != null) Destroy(_instance.gameObject);
        var go = new GameObject("UIGemSocket", typeof(RectTransform));
        _instance = go.AddComponent<UIGemSocket>();
        _instance.Build(player, gem, title, cancellable, onDone);
    }

    void OnDestroy()
    {
        DOTween.Kill(this);
        if (_instance == this) _instance = null;
    }

    // ── 화면 만들기 ──────────────────────────────────────────

    void Build(PlayerController player, GemType gem, string title, bool cancellable, Action<bool> onDone)
    {
        _gem = gem;
        _fixedGem = gem != GemType.None;
        _cancellable = cancellable;
        _onDone = onDone;
        _font = IngameManager.Instance != null ? IngameManager.Instance.UIFont : null;
        if (_font == null) _font = TMP_Settings.defaultFontAsset;

        _player = player;
        if (_player != null)
        {
            _wasControllable = _player.IsControllable;
            _player.SetControllable(false);
        }

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150; // 상점 등 다른 UI보다 위
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        var dim = NewRect("Dim", transform);
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one;
        dim.offsetMin = dim.offsetMax = Vector2.zero;
        dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);

        float gemArea = _fixedGem ? 120f : 190f;
        float panelH = 110f + gemArea + 4 * (RowH + RowGap) + (_cancellable ? 100f : 40f);
        _panel = NewRect("Panel", transform);
        _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
        _panel.sizeDelta = new Vector2(PanelW, panelH);
        _panel.gameObject.AddComponent<Image>().color = PanelColor;
        var outline = _panel.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.85f, 0.35f, 0.7f);
        outline.effectDistance = new Vector2(4f, -4f);

        Text(_panel, 0, 26, PanelW, 60, title, 40, Gold, TextAlignmentOptions.Center, bold: true);

        if (_fixedGem) BuildFixedGem(110f);
        else BuildGemChoice(110f);

        _rowsTop = 110f + gemArea;
        for (int i = 0; i < 4; i++) BuildRow(i);

        if (_cancellable)
            Button(_panel, (PanelW - 260f) / 2f, panelH - 84f, 260f, 64f, "취소", new Color(0.35f, 0.35f, 0.42f), () => Finish(false));

        RefreshRows();

        _panel.localScale = Vector3.one * 0.9f;
        _panel.DOScale(1f, 0.2f).SetEase(Ease.OutBack).SetUpdate(true).SetTarget(this);
    }

    void BuildFixedGem(float y)
    {
        var box = Box(_panel, 40, y, PanelW - 80, 100, RowColor);
        Icon(box, 20, 10, 80, Gems != null ? Gems.GemIcon(_gem) : null);
        Text(box, 120, 14, 600, 40, SkillGemManager.GemName(_gem), 34, SkillGemManager.GemColor(_gem), TextAlignmentOptions.Left, bold: true);
        Text(box, 120, 56, 900, 34, $"{SkillGemManager.GemSummary(_gem)} · 같은 보석 3개를 박으면 그 스킬이 강화됩니다", 24, SubText, TextAlignmentOptions.Left);
    }

    void BuildGemChoice(float y)
    {
        Text(_panel, 0, y - 6, PanelW, 34, "받을 보석을 고르세요", 26, SubText, TextAlignmentOptions.Center);
        float w = (PanelW - 80f - 3 * 16f) / 4f;
        for (int i = 0; i < 4; i++)
        {
            var gem = (GemType)(i + 1);
            float x = 40f + i * (w + 16f);
            var rt = Place("Gem", _panel, x, y + 34f, w, 136f);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = RowColor;
            _gemButtons[i] = img;
            var btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => SelectGem(gem));
            Icon(rt, (w - 64f) / 2f, 10, 64, Gems != null ? Gems.GemIcon(gem) : null);
            Text(rt, 0, 78, w, 30, SkillGemManager.GemName(gem), 26, SkillGemManager.GemColor(gem), TextAlignmentOptions.Center, bold: true);
            Text(rt, 0, 106, w, 26, SkillGemManager.GemSummary(gem), 19, SubText, TextAlignmentOptions.Center);
        }
    }

    void SelectGem(GemType gem)
    {
        if (_finished || _confirm != null) return;
        _gem = gem;
        for (int i = 0; i < 4; i++)
        {
            if (_gemButtons[i] == null) continue;
            bool on = (GemType)(i + 1) == gem;
            var c = SkillGemManager.GemColor((GemType)(i + 1));
            _gemButtons[i].color = on ? new Color(c.r, c.g, c.b, 0.3f) : RowColor;
            _gemButtons[i].transform.DOKill();
            _gemButtons[i].transform.DOScale(on ? 1.05f : 1f, 0.12f).SetUpdate(true);
        }
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.2f, 0.5f);
        RefreshRows();
    }

    void BuildRow(int i)
    {
        var skill = (SKILL)i;
        var row = Place("Row", _panel, 40, _rowsTop + i * (RowH + RowGap), PanelW - 80, RowH);
        var img = row.gameObject.AddComponent<Image>();
        // 줄 배경: 기본은 옅게, 마우스를 올리면 밝게 (버튼 색은 그림 색에 곱해진다)
        img.color = new Color(1f, 1f, 1f, 0.15f);
        var btn = row.gameObject.AddComponent<UnityEngine.UI.Button>();
        var colors = btn.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0.4f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = new Color(1f, 1f, 1f, 0.4f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.8f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.25f);
        btn.colors = colors;
        btn.onClick.AddListener(() => OnClickSkill(skill));
        _rows[i] = row;
    }

    // 스킬 줄 내용을 지금 상태로 다시 그린다 (보석을 고르거나 박을 때마다)
    void RefreshRows()
    {
        for (int i = 0; i < 4; i++)
        {
            var row = _rows[i];
            if (row == null) continue;
            for (int c = row.childCount - 1; c >= 0; c--) Destroy(row.GetChild(c).gameObject);

            var skill = (SKILL)i;
            float w = PanelW - 80f;
            Icon(row, 16, 16, 100, SkillIcon(i));
            Text(row, 132, 14, 220, 40, SkillGemManager.SkillName(skill), 32, Color.white, TextAlignmentOptions.Left, bold: true);

            // 박힌 보석 3칸
            var cur = Gems != null ? Gems.GetGem(_player, skill) : GemType.None;
            int count = Gems != null ? Gems.GetCount(_player, skill) : 0;
            int max = Gems != null ? Gems.MaxGems : 3;
            for (int k = 0; k < max; k++)
            {
                float sx = 132f + k * 56f;
                var bg = Box(row, sx, 64, 48, 48, EmptySlot);
                if (k < count && Gems != null) Icon(bg, 4, 4, 40, Gems.GemIcon(cur));
            }

            // 지금 상태
            string now;
            if (count == 0) now = "<color=#9A9AB0>보석 없음</color>";
            else
            {
                now = $"<color=#{ColorUtility.ToHtmlStringRGB(SkillGemManager.GemColor(cur))}>{SkillGemManager.GemName(cur)} {count}/{max}</color>  {Gems.StatText(_player, skill, cur, count)}";
                var chosen = Gems.GetChosen(_player, skill);
                if (chosen != null) now += $"\n<color=#FFD966>강화: {chosen.upgradeName}</color>";
            }
            var nowText = Text(row, 320, 14, 400, RowH - 28, now, 22, SubText, TextAlignmentOptions.TopLeft);
            nowText.textWrappingMode = TextWrappingModes.Normal;

            // 이 보석을 박으면
            var btn = row.GetComponent<UnityEngine.UI.Button>();
            string after;
            if (_gem == GemType.None || Gems == null)
            {
                after = "<color=#9A9AB0>위에서 보석을 먼저 고르세요</color>";
                btn.interactable = false;
            }
            else if (!Gems.CanSocket(_player, skill, _gem))
            {
                after = "<color=#9A9AB0>이미 가득 찼어요</color>";
                btn.interactable = false;
            }
            else
            {
                btn.interactable = true;
                int next = Gems.WillReplace(_player, skill, _gem) || cur != _gem ? 1 : count + 1;
                var up = Gems.GetUpgradeFor(_player, skill, _gem);
                string upName = up != null ? up.upgradeName : "(준비 중)";
                after = $"→ {SkillGemManager.GemName(_gem)} {next}/{max}  {Gems.StatText(_player, skill, _gem, next)}";
                if (next >= max) after += $"\n<color=#FFD966>강화 획득: {upName}</color>\n<size=18>{(up != null ? up.description : "")}</size>";
                else after += $"\n<color=#B8B8CC>{max}개: {upName}</color>";
                if (Gems.WillReplace(_player, skill, _gem))
                    after = $"<color=#FF8C73>교체: 기존 {SkillGemManager.GemName(cur)} {count}개{(Gems.GetChosen(_player, skill) != null ? "와 강화" : "")}가 사라져요</color>\n" + after;
            }
            var afterText = Text(row, 730, 10, w - 744, RowH - 20, after, 21, Color.white, TextAlignmentOptions.TopLeft);
            afterText.textWrappingMode = TextWrappingModes.Normal;
            afterText.overflowMode = TextOverflowModes.Ellipsis;
        }
    }

    Sprite SkillIcon(int i)
    {
        // 그 플레이어 캐릭터의 스킬칸 아이콘 → 이 화면에서 고른 캐릭터 데이터
        Sprite icon = null;
        var column = _player != null ? _player.GetComponentInChildren<UIPlayerSkill>(true) : null;
        if (column != null) icon = column.GetIcon((SKILL)i);
        var character = IngameManager.Instance != null ? IngameManager.Instance.CurrentCharacter : null;
        if (icon == null && character != null) icon = character.GetSkillIcon(i);
        return icon;
    }

    // ── 박기 ─────────────────────────────────────────────────

    void OnClickSkill(SKILL skill)
    {
        if (_finished || _confirm != null || Gems == null || _gem == GemType.None) return;
        if (!Gems.CanSocket(_player, skill, _gem)) return;

        if (Gems.WillReplace(_player, skill, _gem)) OpenConfirm(skill);
        else Socket(skill);
    }

    void OpenConfirm(SKILL skill)
    {
        var cur = Gems.GetGem(_player, skill);
        int count = Gems.GetCount(_player, skill);
        var chosen = Gems.GetChosen(_player, skill);

        _confirm = NewRect("Confirm", transform);
        _confirm.anchorMin = Vector2.zero; _confirm.anchorMax = Vector2.one;
        _confirm.offsetMin = _confirm.offsetMax = Vector2.zero;
        _confirm.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        var box = NewRect("Box", _confirm);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
        box.sizeDelta = new Vector2(760f, 320f);
        box.gameObject.AddComponent<Image>().color = PanelColor;
        var ol = box.gameObject.AddComponent<Outline>();
        ol.effectColor = new Color(Warn.r, Warn.g, Warn.b, 0.8f);
        ol.effectDistance = new Vector2(3f, -3f);

        Text(box, 0, 26, 760, 44, "보석 교체", 34, Warn, TextAlignmentOptions.Center, bold: true);
        string msg = $"{SkillGemManager.SkillName(skill)}에 박힌 {SkillGemManager.GemName(cur)} {count}개" +
                     (chosen != null ? $"와 강화 '{chosen.upgradeName}'" : "") +
                     $"가 사라지고\n{SkillGemManager.GemName(_gem)}(으)로 바뀝니다. 교체할까요?";
        var t = Text(box, 30, 86, 700, 120, msg, 25, Color.white, TextAlignmentOptions.Center);
        t.textWrappingMode = TextWrappingModes.Normal;

        Button(box, 110, 226, 250, 64, "교체", new Color(0.8f, 0.35f, 0.3f), () => { CloseConfirm(); Socket(skill); });
        Button(box, 400, 226, 250, 64, "취소", new Color(0.35f, 0.35f, 0.42f), CloseConfirm);
        box.localScale = Vector3.one * 0.9f;
        box.DOScale(1f, 0.15f).SetEase(Ease.OutBack).SetUpdate(true).SetTarget(this);
    }

    void CloseConfirm()
    {
        if (_confirm != null) Destroy(_confirm.gameObject);
        _confirm = null;
    }

    void Socket(SKILL skill)
    {
        if (!Gems.AddGem(_player, skill, _gem)) return;
        _finished = true;
        bool upgraded = Gems.GetCount(_player, skill) >= Gems.MaxGems;
        SoundManager.Instance.PlaySFXPitch(upgraded ? "SFX/Gen_GaugeReady" : "SFX/Gen_Buff", 1.1f, 0.8f);
        RefreshRows();

        var row = _rows[(int)skill];
        if (row != null)
        {
            row.DOKill();
            row.DOPunchScale(Vector3.one * 0.05f, 0.3f, 6, 0.5f).SetUpdate(true).SetTarget(this);
            var img = row.GetComponent<Image>();
            var c = SkillGemManager.GemColor(_gem);
            img.color = new Color(c.r, c.g, c.b, 0.6f);
        }
        DOVirtual.DelayedCall(upgraded ? 1.1f : 0.6f, () => Finish(true), true).SetTarget(this);
    }

    void Finish(bool socketed)
    {
        if (this == null) return;
        _finished = true;
        if (_player != null) _player.SetControllable(_wasControllable);
        var cb = _onDone;
        _onDone = null;
        Destroy(gameObject);
        cb?.Invoke(socketed);
    }

    // ── UI 도우미 (왼쪽 위가 (0,0), 아래로 갈수록 y가 커진다) ─────

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static RectTransform Place(string name, Transform parent, float x, float y, float w, float h)
    {
        var rt = NewRect(name, parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static RectTransform Box(Transform parent, float x, float y, float w, float h, Color color)
    {
        var rt = Place("Box", parent, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    static Image Icon(Transform parent, float x, float y, float size, Sprite sprite)
    {
        var img = Place("Icon", parent, x, y, size, size).gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        if (sprite == null) img.color = new Color(1f, 1f, 1f, 0f);
        return img;
    }

    TextMeshProUGUI Text(Transform parent, float x, float y, float w, float h, string text, float fontSize,
                         Color color, TextAlignmentOptions align, bool bold = false)
    {
        var tmp = Place("Text", parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) tmp.font = _font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    void Button(Transform parent, float x, float y, float w, float h, string label, Color color, Action onClick)
    {
        var rt = Place("Button", parent, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        var btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        btn.colors = colors;
        btn.onClick.AddListener(() => onClick?.Invoke());
        Text(rt, 0, 0, w, h, label, 28, Color.white, TextAlignmentOptions.Center, bold: true);
    }
}
