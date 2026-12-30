using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Defines;

/// <summary>
/// 보석함 창. 씬에 미리 두지 않고 열 때 코드로 만든다 (UIRunResult와 같은 방식).
/// 위: 보관함 칸 (보관한 보석을 골라서) / 아래: 스킬 4개 (고른 보석을 박는다).
/// - OpenStorage: Tab(하단 상태 패널) 또는 상점의 보석함 버튼. "닫기"나 Tab을 누를 때까지 여러 개 박을 수 있다.
///   고른 보석을 버릴 수도 있다 (확인창을 거친다).
/// - OpenFullStorage: 보상으로 보석을 얻었는데 보관함이 가득일 때. 새 보석이 위에 표시되고,
///   보관함 보석을 박아서 자리를 비우거나 (새 보석이 그 자리에 들어간다), 보관함 보석 하나와 바꾸거나, 넘긴다.
/// 스킬에 박힌 보석을 누르면 뺄 수 있다 (확인창을 거친다). 뺀 보석은 부서져 사라지고, 상점에서는 대신 판다.
/// 열려 있는 동안 이 화면의 플레이어는 움직이지 않는다.
/// </summary>
public class UIGemSocket : MonoBehaviour
{
    static readonly Color PanelColor = new Color(0.11f, 0.10f, 0.17f, 0.97f);
    static readonly Color RowColor = new Color(1f, 1f, 1f, 0.06f);
    static readonly Color RowBack = new Color(1f, 1f, 1f, 0.15f); // 스킬 줄 배경
    static readonly Color SubText = new Color(0.72f, 0.72f, 0.82f);
    static readonly Color Gold = new Color(1f, 0.85f, 0.35f);
    static readonly Color Warn = new Color(1f, 0.55f, 0.45f);
    static readonly Color EmptySlot = new Color(1f, 1f, 1f, 0.12f);
    static readonly Color GemSlot = new Color(0.45f, 0.43f, 0.55f);  // 보석이 박힌 칸 (누를 수 있다)
    static readonly Color SellColor = new Color(0.75f, 0.55f, 0.2f);

    const float PanelW = 1240f;
    const float RowH = 132f, RowGap = 14f;
    const float StorageTop = 110f, StorageH = 190f;

    static UIGemSocket _instance;
    public static bool IsOpen => _instance != null;

    TMP_FontAsset _font;
    GemType _gem;                     // 보관함에서 고른 보석 (박을 보석)
    int _storedIndex = -1;            // 고른 보관함 칸
    GemType _pending;                 // 보관함이 가득일 때 새로 얻은 보석 (없으면 None)
    Action<bool> _onDone;
    bool _finished;
    bool _socketing;                  // 박는 중 (보석 변경 알림을 스스로 처리하므로 무시)
    bool _lockedPlayer;               // 플레이어 조작을 막아 둔 상태
    PlayerController _player;

    RectTransform _panel;
    RectTransform _storageArea;
    float _rowsTop;
    readonly RectTransform[] _rows = new RectTransform[4];
    RectTransform _confirm;
    UnityEngine.UI.Button _swapButton;    // 가득일 때만
    UnityEngine.UI.Button _discardButton; // 보석함일 때만

    SkillGemManager Gems => SkillGemManager.Instance;

    /// <summary>보석함: 보관한 보석을 골라 스킬에 박는다. "닫기"를 누를 때까지 열려 있다</summary>
    public static void OpenStorage(PlayerController player, Action onClosed)
    {
        Create().Build(player, GemType.None, _ => onClosed?.Invoke());
    }

    /// <summary>
    /// 보관함이 가득일 때 새 보석을 얻으면: 보관함 보석을 박아 자리를 비우거나, 하나와 바꾸거나, 넘긴다.
    /// onDone(true) = 새 보석이 보관함에 들어감, false = 넘김 (새 보석은 사라진다)
    /// </summary>
    public static void OpenFullStorage(PlayerController player, GemType gem, Action<bool> onDone)
    {
        Create().Build(player, gem, onDone);
    }

    /// <summary>
    /// Tab으로 닫기: 확인창이 떠 있으면 확인창만 닫는다.
    /// 보관함이 가득 차서 뜬 창(새 보석을 어떻게 할지 골라야 함)은 닫지 않는다
    /// </summary>
    public static void CloseByKey()
    {
        if (_instance == null || _instance._finished) return;
        if (_instance._confirm != null) { _instance.CloseConfirm(); return; }
        if (_instance._pending != GemType.None) return;
        _instance.Finish(false);
    }

    static UIGemSocket Create()
    {
        // 이미 열린 창이 있으면 그냥 지우지 않고 제대로 닫는다 (조작 잠금 해제 + 기다리는 쪽에 알림)
        if (_instance != null) _instance.Finish(false);
        var go = new GameObject("UIGemSocket", typeof(RectTransform));
        _instance = go.AddComponent<UIGemSocket>();
        return _instance;
    }

    void OnDestroy()
    {
        DOTween.Kill(this);
        if (Gems != null) Gems.OnGemsChanged -= HandleGemsChanged;
        if (_instance == this) _instance = null;
    }

    // 창이 열려 있는 동안 밖에서 보석이 바뀌면 (디버그 버튼, 보상) 바로 다시 그린다
    void HandleGemsChanged(PlayerController player)
    {
        if (_finished || _socketing || player != _player || _panel == null) return;
        var stored = Gems.GetStored(_player);
        if (_storedIndex >= stored.Count || (_storedIndex >= 0 && stored[_storedIndex] != _gem))
        {
            // 고른 보석이 그 자리에 없으면 선택을 푼다
            _storedIndex = -1;
            _gem = GemType.None;
            CloseConfirm();
        }
        BuildStorage();
        RefreshRows();
    }

    // ── 화면 만들기 ──────────────────────────────────────────

    void Build(PlayerController player, GemType pending, Action<bool> onDone)
    {
        _pending = pending;
        _onDone = onDone;
        _font = IngameManager.Instance != null ? IngameManager.Instance.UIFont : null;
        if (_font == null) _font = TMP_Settings.defaultFontAsset;

        _player = player;
        if (_player != null)
        {
            _lockedPlayer = true;
            _player.PushUiLock();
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

        float panelH = StorageTop + StorageH + 4 * (RowH + RowGap) + 100f;
        _panel = NewRect("Panel", transform);
        _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
        _panel.sizeDelta = new Vector2(PanelW, panelH);
        _panel.gameObject.AddComponent<Image>().color = PanelColor;
        var outline = _panel.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.85f, 0.35f, 0.7f);
        outline.effectDistance = new Vector2(4f, -4f);

        string title = _pending != GemType.None
            ? $"보석 획득: <color=#{ColorUtility.ToHtmlStringRGB(SkillGemManager.GemColor(_pending))}>{SkillGemManager.GemName(_pending)}</color> (보관함이 가득 찼어요)"
            : "보석함";
        Text(_panel, 0, 26, PanelW, 60, title, 40, Gold, TextAlignmentOptions.Center, bold: true);

        BuildStorage();

        _rowsTop = StorageTop + StorageH;
        for (int i = 0; i < 4; i++) BuildRow(i);

        // 아래 버튼: 보석함 = [고른 보석 버리기] [닫기] / 가득일 때 = [고른 보석과 바꾸기] [넘기기]
        const float BtnW = 320f, BtnGap = 40f;
        float bx = (PanelW - (2 * BtnW + BtnGap)) / 2f;
        float by = panelH - 84f;
        if (_pending != GemType.None)
        {
            _swapButton = Button(_panel, bx, by, BtnW, 64f, "고른 보석과 바꾸기", new Color(0.8f, 0.45f, 0.3f), SwapSelected);
            Button(_panel, bx + BtnW + BtnGap, by, BtnW, 64f, "넘기기", new Color(0.35f, 0.35f, 0.42f), () => Finish(false));
        }
        else
        {
            _discardButton = Selling
                ? Button(_panel, bx, by, BtnW, 64f, $"고른 보석 팔기 ({Gems.SellPrice}G)", SellColor, OpenDiscardConfirm)
                : Button(_panel, bx, by, BtnW, 64f, "고른 보석 버리기", new Color(0.8f, 0.35f, 0.3f), OpenDiscardConfirm);
            _discardButton.interactable = false; // 보석을 고르면 켜진다 (BuildStorage)
            Button(_panel, bx + BtnW + BtnGap, by, BtnW, 64f, "닫기", new Color(0.35f, 0.35f, 0.42f), () => Finish(false));
        }

        RefreshRows();
        if (Gems != null) Gems.OnGemsChanged += HandleGemsChanged;

        _panel.localScale = Vector3.one * 0.9f;
        _panel.DOScale(1f, 0.2f).SetEase(Ease.OutBack).SetUpdate(true).SetTarget(this);
    }

    // 위쪽 보관함 칸들 (보석이 있는 칸을 누르면 그 보석을 고른다)
    void BuildStorage()
    {
        if (_storageArea == null) _storageArea = Place("Storage", _panel, 0, 0, PanelW, 0);
        for (int c = _storageArea.childCount - 1; c >= 0; c--) Destroy(_storageArea.GetChild(c).gameObject);

        var stored = Gems != null ? Gems.GetStored(_player) : null;
        int size = Gems != null ? Gems.StorageSize : 3;
        int count = stored != null ? stored.Count : 0;
        string guide = _pending != GemType.None ? "보관함 보석을 박아 자리를 비우거나, 버릴 보석을 골라 바꾸거나, 넘기세요"
                     : count > 0 ? (Selling ? "보관함에서 박거나 팔 보석을 고르세요" : "보관함에서 박거나 버릴 보석을 고르세요")
                     : "보관한 보석이 없어요";
        Text(_storageArea, 0, StorageTop - 6, PanelW, 34, $"{guide} ({count}/{size})", 26, SubText, TextAlignmentOptions.Center);

        float w = 220f, gap = 24f;
        float x0 = (PanelW - (size * w + (size - 1) * gap)) / 2f;
        for (int i = 0; i < size; i++)
        {
            var rt = Place("Stored", _storageArea, x0 + i * (w + gap), StorageTop + 34f, w, 136f);
            var img = rt.gameObject.AddComponent<Image>();
            if (i >= count)
            {
                img.color = EmptySlot;
                img.raycastTarget = false;
                Text(rt, 0, 50, w, 36, "빈 칸", 24, SubText, TextAlignmentOptions.Center);
                continue;
            }
            var gem = stored[i];
            bool on = i == _storedIndex;
            var gc = SkillGemManager.GemColor(gem);
            img.color = on ? new Color(gc.r, gc.g, gc.b, 0.3f) : RowColor;
            if (on) rt.localScale = Vector3.one * 1.05f;
            int index = i;
            var btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => SelectStored(index));
            Icon(rt, (w - 64f) / 2f, 10, 64, Gems.GemIcon(gem));
            Text(rt, 0, 78, w, 30, SkillGemManager.GemName(gem), 26, gc, TextAlignmentOptions.Center, bold: true);
            Text(rt, 0, 106, w, 26, SkillGemManager.GemSummary(gem), 19, SubText, TextAlignmentOptions.Center);
        }

        if (_swapButton != null) _swapButton.interactable = _storedIndex >= 0;
        if (_discardButton != null) _discardButton.interactable = _storedIndex >= 0;
    }

    void SelectStored(int index)
    {
        if (_finished || _confirm != null || Gems == null) return;
        var stored = Gems.GetStored(_player);
        if (index < 0 || index >= stored.Count) return;
        _storedIndex = index;
        _gem = stored[index];
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.2f, 0.5f);
        BuildStorage();
        RefreshRows();
    }

    // 가득일 때: 고른 보관함 보석을 버리고 새 보석을 그 자리에
    void SwapSelected()
    {
        if (_finished || _confirm != null || Gems == null || _pending == GemType.None) return;
        var stored = Gems.GetStored(_player);
        if (_storedIndex < 0 || _storedIndex >= stored.Count) return;
        var dropped = stored[_storedIndex];
        if (!Gems.ReplaceStored(_player, _storedIndex, _pending)) return;
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_Buff", 0.9f, 0.6f);
        ShowText($"{SkillGemManager.GemName(dropped)} → {SkillGemManager.GemName(_pending)} 보관", SkillGemManager.GemColor(_pending));
        Finish(true);
    }

    void ShowText(string text, Color color)
    {
        if (FloatingTextManager.Instance != null && _player != null)
            FloatingTextManager.Instance.ShowItemEffect(text, color, _player.transform.position);
    }

    void BuildRow(int i)
    {
        var skill = (SKILL)i;
        var row = Place("Row", _panel, 40, _rowsTop + i * (RowH + RowGap), PanelW - 80, RowH);
        var img = row.gameObject.AddComponent<Image>();
        // 줄 배경: 기본은 옅게, 마우스를 올리면 밝게 (버튼 색은 그림 색에 곱해진다)
        img.color = RowBack;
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

            // 박힌 보석 3칸 (보석이 있는 칸을 누르면 뺀다)
            int count = Gems != null ? Gems.GetCount(_player, skill) : 0;
            int max = Gems != null ? Gems.MaxGems : 3;
            for (int k = 0; k < max; k++)
            {
                float sx = 132f + k * 56f;
                var gem = Gems != null ? Gems.GetGem(_player, skill, k) : GemType.None;
                if (gem == GemType.None) { Box(row, sx, 64, 48, 48, EmptySlot); continue; }

                int slot = k;
                var gemButton = Button(row, sx, 64, 48, 48, "", GemSlot, () => OpenRemoveConfirm(skill, slot));
                Icon(gemButton.transform, 4, 4, 40, Gems.GemIcon(gem));
            }

            // 지금 상태
            string now;
            if (count == 0) now = "<color=#9A9AB0>보석 없음</color>";
            else
            {
                now = Gems.SocketText(_player, skill);
                var chosen = Gems.GetChosen(_player, skill);
                if (chosen != null) now += $"\n<color=#FFD966>강화: {chosen.upgradeName}</color>";
            }
            var nowText = Text(row, 312, 14, 408, RowH - 28, now, 20, SubText, TextAlignmentOptions.TopLeft);
            nowText.textWrappingMode = TextWrappingModes.Normal;

            // 이 보석을 박으면
            var btn = row.GetComponent<UnityEngine.UI.Button>();
            string after;
            if (_gem == GemType.None || Gems == null)
            {
                after = "<color=#9A9AB0>위에서 보석을 먼저 고르세요</color>";
                if (count > 0) after += $"\n<color=#9A9AB0>{RemoveGuide}</color>";
                btn.interactable = false;
            }
            else if (!Gems.CanSocket(_player, skill))
            {
                after = $"<color=#9A9AB0>빈 칸이 없어요\n{RemoveGuide}</color>";
                btn.interactable = false;
            }
            else
            {
                btn.interactable = true;
                int same = Gems.GetCount(_player, skill, _gem); // 이미 박힌 같은 보석
                int next = same + 1;
                var up = Gems.GetUpgradeFor(_player, skill, _gem);
                string upName = up != null ? up.upgradeName : "(준비 중)";
                after = $"→ {SkillGemManager.GemName(_gem)} {next}개  {Gems.StatText(_player, skill, _gem, next)}";
                if (next >= max) after += $"\n<color=#FFD966>강화 획득: {upName}</color>\n<size=18>{(up != null ? up.description : "")}</size>";
                else if (same == count) after += $"\n<color=#B8B8CC>같은 보석 {max}개: {upName}</color>";
                else after += "\n<color=#9A9AB0>다른 보석이 섞여 있어 강화는 붙지 않아요</color>";
            }
            var afterText = Text(row, 730, 10, w - 744, RowH - 20, after, 21, Color.white, TextAlignmentOptions.TopLeft);
            afterText.textWrappingMode = TextWrappingModes.Normal;
            afterText.overflowMode = TextOverflowModes.Ellipsis;
        }
    }

    Sprite SkillIcon(int i)
    {
        // 캐릭터 데이터의 스킬 아이콘 → 그 플레이어 캐릭터의 스킬칸 아이콘 (하단 상태 패널과 같은 순서)
        var character = IngameManager.Instance != null ? IngameManager.Instance.CurrentCharacter : null;
        Sprite icon = character != null ? character.GetSkillIcon(i) : null;
        var column = icon == null && _player != null ? _player.GetComponentInChildren<UIPlayerSkill>(true) : null;
        if (column != null) icon = column.GetIcon((SKILL)i);
        return icon;
    }

    // ── 박기 ─────────────────────────────────────────────────

    void OnClickSkill(SKILL skill)
    {
        if (_finished || _confirm != null || Gems == null || _gem == GemType.None) return;
        if (Gems.CanSocket(_player, skill)) Socket(skill);
    }

    // ── 빼기 · 버리기 (상점에서는 팔기) ───────────────────────

    bool Selling => Gems != null && Gems.SellPrice > 0;

    string RemoveGuide => Selling ? $"박힌 보석을 누르면 {Gems.SellPrice}G에 팔 수 있어요" : "박힌 보석을 누르면 부수고 뺄 수 있어요";

    // 스킬에 박힌 보석을 누르면
    void OpenRemoveConfirm(SKILL skill, int slot)
    {
        if (_finished || _confirm != null || Gems == null) return;
        var gem = Gems.GetGem(_player, skill, slot);
        if (gem == GemType.None) return;

        var chosen = Gems.GetChosen(_player, skill);
        string msg = $"{SkillGemManager.SkillName(skill)}에서 {ColoredName(gem, " 1개")}를 " +
                     (Selling ? $"빼서 {ColoredGold(Gems.SellPrice)}에 팔아요." : "빼요. 뺀 보석은 부서져서 사라져요.");
        if (chosen != null) msg += $"\n강화 '{chosen.upgradeName}'도 함께 풀려요.";
        OpenConfirm(Selling ? "정말 팔까요?" : "정말 뺄까요?", msg, () => RemoveSocketed(skill, slot));
    }

    void RemoveSocketed(SKILL skill, int slot)
    {
        if (!Gems.RemoveGem(_player, skill, slot)) return; // 화면은 HandleGemsChanged가 다시 그린다
        PlayRemoveSfx();
    }

    // 고른 보관함 보석을 버리려 할 때
    void OpenDiscardConfirm()
    {
        if (_finished || _confirm != null || Gems == null || _storedIndex < 0) return;
        if (Selling) OpenConfirm("정말 팔까요?", $"{ColoredName(_gem, " 1개")}를 {ColoredGold(Gems.SellPrice)}에 팔아요.", DiscardSelected);
        else OpenConfirm("정말 버릴까요?", $"{ColoredName(_gem, " 1개")}를 버려요.\n버린 보석은 되찾을 수 없어요.", DiscardSelected);
    }

    void PlayRemoveSfx()
    {
        if (Selling) SoundManager.Instance.PlaySFX("SFX/DropCoin");
        else SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 0.7f, 0.6f);
    }

    static string ColoredGold(int amount) => $"<color=#{ColorUtility.ToHtmlStringRGB(Gold)}>{amount}G</color>";

    void DiscardSelected()
    {
        int index = _storedIndex;
        // 선택부터 푼다 (꺼내는 순간 HandleGemsChanged가 보관함과 스킬 줄을 다시 그린다)
        _storedIndex = -1;
        _gem = GemType.None;
        Gems.DiscardStored(_player, index);
        PlayRemoveSfx();
    }

    static string ColoredName(GemType gem, string suffix = "") =>
        $"<color=#{ColorUtility.ToHtmlStringRGB(SkillGemManager.GemColor(gem))}>{SkillGemManager.GemName(gem)}{suffix}</color>";

    // "예"를 누르면 onYes를 실행하는 확인창
    void OpenConfirm(string title, string msg, Action onYes)
    {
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

        Text(box, 0, 26, 760, 44, title, 34, Warn, TextAlignmentOptions.Center, bold: true);

        var t = Text(box, 30, 86, 700, 120, msg, 25, Color.white, TextAlignmentOptions.Center);
        t.textWrappingMode = TextWrappingModes.Normal;

        Button(box, 110, 226, 250, 64, "예", new Color(0.8f, 0.35f, 0.3f), () => { CloseConfirm(); onYes(); });
        Button(box, 400, 226, 250, 64, "아니오", new Color(0.35f, 0.35f, 0.42f), CloseConfirm);
        box.localScale = Vector3.one * 0.9f;
        box.DOScale(1f, 0.15f).SetEase(Ease.OutBack).SetUpdate(true).SetTarget(this);
    }

    void CloseConfirm()
    {
        if (_confirm != null) Destroy(_confirm.gameObject);
        _confirm = null;
    }

    // 고른 보관함 보석을 꺼내서 박는다
    void Socket(SKILL skill)
    {
        var stored = Gems.GetStored(_player);
        if (_storedIndex < 0 || _storedIndex >= stored.Count || stored[_storedIndex] != _gem) return;
        var gem = _gem;
        _socketing = true;
        bool added = Gems.AddGem(_player, skill, gem);
        if (added) Gems.TakeStored(_player, _storedIndex);
        _socketing = false;
        if (!added) return;

        // 줄을 다시 그리기 전에 선택부터 푼다 (안 그러면 "하나 더 박으면" 설명이 잠깐 보인다)
        _gem = GemType.None;
        _storedIndex = -1;

        bool upgraded = Gems.GetChosen(_player, skill) != null;
        SoundManager.Instance.PlaySFXPitch(upgraded ? "SFX/Gen_GaugeReady" : "SFX/Gen_Buff", 1.1f, 0.8f);
        RefreshRows();

        var row = _rows[(int)skill];
        if (row != null)
        {
            row.DOKill();
            row.DOPunchScale(Vector3.one * 0.05f, 0.3f, 6, 0.5f).SetUpdate(true).SetTarget(this);
            var img = row.GetComponent<Image>();
            var c = SkillGemManager.GemColor(gem);
            img.color = new Color(c.r, c.g, c.b, 1f); // 보석 색으로 번쩍였다가 원래 배경으로
            DOTween.To(() => img.color, v => img.color = v, RowBack, 0.5f).SetDelay(0.15f).SetUpdate(true).SetTarget(this);
        }

        // 가득일 때 받은 새 보석: 자리가 났으니 보관함에 넣고 끝낸다
        if (_pending != GemType.None && Gems.StoreGem(_player, _pending))
        {
            _finished = true;
            ShowText($"보석 획득: {SkillGemManager.GemName(_pending)}", SkillGemManager.GemColor(_pending));
            BuildStorage();
            DOVirtual.DelayedCall(upgraded ? 1.1f : 0.7f, () => Finish(true), true).SetTarget(this);
            return;
        }

        // 창은 그대로 두고 보관함 칸을 다시 그린다
        BuildStorage();
    }

    void Finish(bool socketed)
    {
        if (this == null) return;
        _finished = true;
        if (_lockedPlayer && _player != null) _player.PopUiLock();
        _lockedPlayer = false; // 두 번 풀지 않게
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

    UnityEngine.UI.Button Button(Transform parent, float x, float y, float w, float h, string label, Color color, Action onClick)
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
        return btn;
    }
}
