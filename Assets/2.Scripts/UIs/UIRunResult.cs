using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Defines;

/// <summary>
/// 런이 끝났을 때(게임오버·클리어) 뜨는 결과창. 씬에 미리 두지 않고 열 때 코드로 만든다.
/// 런 요약 / 총 피해량(스킬별 그래프) / 최대 한 방·평균 DPS / 쓰러진 횟수 / 숙련도 강화 / 아티팩트.
/// 게임오버면 시간이 멈춰 있으므로 연출은 모두 실제 시간(SetUpdate(true))으로 돌린다.
/// </summary>
public class UIRunResult : MonoBehaviour
{
    public class Data
    {
        public bool cleared;
        public string progress;          // 예: "1스테이지 · 보스 (7/7)"
        public float playTime;           // 초
        public CharacterSO character;
        public string nickname;
        public int totalDamage;
        public int[] damageBySource;     // 기본기·회피기·특수기·필살기·기타
        public Sprite[] skillIcons;      // 기본기·회피기·특수기·필살기
        public int maxHit;
        public float avgDps;
        public int downs;
        public SkillUpgradeSO[] upgrades; // 스킬별 고른 강화 (null = 아직 안 고름)
        public IReadOnlyList<ArtifactSO> artifacts;
    }

    public const int SourceCount = 5; // 기본기·회피기·특수기·필살기·기타

    /// <summary>공격 종류 → 그래프 칸 번호 (null = 기타)</summary>
    public static int SourceIndex(AttackType? type) => type switch
    {
        AttackType.Basic => 0,
        AttackType.Dash => 1,
        AttackType.Super => 2,
        AttackType.Special => 3,
        _ => 4,
    };

    static readonly string[] SourceNames = { "기본기", "회피기", "특수기", "필살기", "기타" };
    static readonly Color[] SourceColors =
    {
        new Color(0.55f, 0.80f, 1.00f),
        new Color(0.50f, 0.95f, 0.60f),
        new Color(1.00f, 0.70f, 0.35f),
        new Color(1.00f, 0.45f, 0.60f),
        new Color(0.70f, 0.70f, 0.78f),
    };

    static readonly Color PanelColor = new Color(0.11f, 0.10f, 0.17f, 0.97f);
    static readonly Color BoxColor = new Color(1f, 1f, 1f, 0.06f);
    static readonly Color SubText = new Color(0.72f, 0.72f, 0.82f);
    static readonly Color Gold = new Color(1f, 0.85f, 0.35f);

    const float PanelW = 1200f, PanelH = 900f;
    const float BarMaxW = 400f;

    static UIRunResult _instance;
    TMP_FontAsset _font;

    public static bool IsOpen => _instance != null;

    public static void Show(Data data, TMP_FontAsset font, Action onRetry, Action onTitle)
    {
        Hide();
        var go = new GameObject("UIRunResult", typeof(RectTransform));
        _instance = go.AddComponent<UIRunResult>();
        _instance._font = font != null ? font : TMP_Settings.defaultFontAsset;
        _instance.Build(data, onRetry, onTitle);
    }

    public static void Hide()
    {
        if (_instance == null) return;
        DOTween.Kill(_instance);
        Destroy(_instance.gameObject);
        _instance = null;
    }

    void OnDestroy()
    {
        DOTween.Kill(this);
        if (_instance == this) _instance = null;
    }

    // ── 화면 만들기 ──────────────────────────────────────────

    void Build(Data d, Action onRetry, Action onTitle)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var group = gameObject.AddComponent<CanvasGroup>();
        KeepTooltipOnTop();

        // 뒤를 어둡게 + 클릭 막기
        var dim = NewRect("Dim", transform);
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one;
        dim.offsetMin = dim.offsetMax = Vector2.zero;
        dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

        // 가운데 패널 (안쪽 좌표: 왼쪽 위가 (0,0), 아래로 갈수록 y가 커진다)
        var panel = NewRect("Panel", transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(PanelW, PanelH);
        var panelImg = panel.gameObject.AddComponent<Image>();
        panelImg.color = PanelColor;
        var outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = d.cleared ? new Color(1f, 0.85f, 0.35f, 0.8f) : new Color(1f, 0.4f, 0.4f, 0.8f);
        outline.effectDistance = new Vector2(4f, -4f);

        // 제목
        Text(panel, 0, 28, PanelW, 76, d.cleared ? "스테이지 클리어!" : "게임 오버", 62,
             d.cleared ? Gold : new Color(1f, 0.42f, 0.42f), TextAlignmentOptions.Center, bold: true);
        Text(panel, 0, 106, PanelW, 36, d.progress, 28, SubText, TextAlignmentOptions.Center);

        BuildSummary(panel, d);
        BuildDamage(panel, d);
        BuildStatCards(panel, d);
        BuildUpgrades(panel, d);
        BuildArtifacts(panel, d);
        BuildButtons(panel, d, onRetry, onTitle);

        // 등장 연출
        group.alpha = 0f;
        group.DOFade(1f, 0.3f).SetUpdate(true).SetTarget(this);
        panel.localScale = Vector3.one * 0.9f;
        panel.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetUpdate(true).SetTarget(this);
    }

    // 런 요약: 캐릭터 초상화·이름·닉네임 + 플레이 시간·쓰러진 횟수
    void BuildSummary(RectTransform panel, Data d)
    {
        Box(panel, 40, 160, 1120, 150, BoxColor);

        float nameX = 60;
        if (d.character != null && d.character.portrait != null)
        {
            Icon(panel, 60, 175, 120, d.character.portrait);
            nameX = 200;
        }
        Text(panel, nameX, 190, 450, 46, d.character != null ? d.character.displayName : "토끼", 38, Color.white, TextAlignmentOptions.Left, bold: true);
        Text(panel, nameX, 242, 450, 36, d.nickname, 26, SubText, TextAlignmentOptions.Left);

        StatCard(panel, 700, 178, 215, 114, "플레이 시간", FormatTime(d.playTime), Color.white);
        StatCard(panel, 930, 178, 215, 114, "쓰러진 횟수", $"{d.downs}회",
                 d.downs > 0 ? new Color(1f, 0.55f, 0.55f) : new Color(0.6f, 1f, 0.7f));
    }

    // 총 피해량 + 스킬별 막대그래프
    void BuildDamage(RectTransform panel, Data d)
    {
        Box(panel, 40, 330, 740, 330, BoxColor);
        Text(panel, 60, 342, 200, 40, "총 피해량", 28, SubText, TextAlignmentOptions.Left);
        var total = Text(panel, 230, 336, 530, 50, "0", 44, Gold, TextAlignmentOptions.Right, bold: true);
        CountUp(total, d.totalDamage, 1.2f, 0.3f, v => v.ToString("N0"));

        int max = 1;
        for (int i = 0; i < SourceCount; i++) max = Mathf.Max(max, Get(d.damageBySource, i));

        for (int i = 0; i < SourceCount; i++)
        {
            float y = 400 + i * 50;
            int value = Get(d.damageBySource, i);
            Sprite icon = i < 4 && d.skillIcons != null && i < d.skillIcons.Length ? d.skillIcons[i] : null;
            if (icon != null) Icon(panel, 60, y, 38, icon);
            Text(panel, 106, y, 100, 38, SourceNames[i], 24, Color.white, TextAlignmentOptions.Left);

            Box(panel, 210, y + 8, BarMaxW, 24, new Color(1f, 1f, 1f, 0.08f));
            var bar = Box(panel, 210, y + 8, 0, 24, SourceColors[i]);
            float width = value <= 0 ? 0f : Mathf.Max(4f, BarMaxW * value / max);
            bar.DOSizeDelta(new Vector2(width, 24f), 0.8f).SetEase(Ease.OutCubic)
               .SetDelay(0.4f + i * 0.08f).SetUpdate(true).SetTarget(this);

            int percent = d.totalDamage > 0 ? Mathf.RoundToInt(100f * value / d.totalDamage) : 0;
            Text(panel, 615, y, 155, 38, $"{value:N0} <size=18><color=#B8B8D0>({percent}%)</color></size>",
                 22, Color.white, TextAlignmentOptions.Right);
        }
    }

    // 최대 한 방 피해·평균 DPS
    void BuildStatCards(RectTransform panel, Data d)
    {
        var maxHit = StatCard(panel, 800, 330, 360, 158, "최대 한 방 피해", "0", new Color(1f, 0.6f, 0.4f));
        CountUp(maxHit, d.maxHit, 1f, 0.5f, v => v.ToString("N0"));
        var dps = StatCard(panel, 800, 502, 360, 158, "평균 DPS", "0", new Color(0.6f, 0.85f, 1f));
        CountUp(dps, Mathf.RoundToInt(d.avgDps), 1f, 0.6f, v => v.ToString("N0"));
    }

    // 고른 숙련도 강화 4칸 (마우스를 올리면 설명)
    void BuildUpgrades(RectTransform panel, Data d)
    {
        Text(panel, 40, 676, 400, 34, "숙련도 강화", 26, SubText, TextAlignmentOptions.Left);
        for (int i = 0; i < 4; i++)
        {
            float x = 40 + i * 96;
            var skill = (SKILL)i;
            var up = d.upgrades != null && i < d.upgrades.Length ? d.upgrades[i] : null;
            var slot = Box(panel, x, 716, 84, 84, new Color(0f, 0f, 0f, 0.35f));

            if (up != null && up.icon != null)
            {
                var img = Icon(slot, 4, 4, 76, up.icon);
                Tooltip(img.gameObject, $"[{SkillMasteryManager.SkillName(skill)}] {up.upgradeName}", up.description);
            }
            else
            {
                Sprite skillIcon = d.skillIcons != null && i < d.skillIcons.Length ? d.skillIcons[i] : null;
                var img = skillIcon != null ? Icon(slot, 4, 4, 76, skillIcon) : null;
                if (img != null) img.color = new Color(1f, 1f, 1f, 0.2f);
                Text(slot, 0, 22, 84, 40, "?", 34, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center, bold: true);
                var hover = img != null ? img.gameObject : slot.gameObject;
                Tooltip(hover, $"{SkillMasteryManager.SkillName(skill)} 강화", "아직 고르지 않았어요");
            }
        }
    }

    // 얻은 아티팩트 (마우스를 올리면 설명)
    void BuildArtifacts(RectTransform panel, Data d)
    {
        int count = d.artifacts != null ? d.artifacts.Count : 0;
        Text(panel, 450, 676, 700, 34, $"아티팩트  <size=22><color=#B8B8D0>{count}개</color></size>", 26, SubText, TextAlignmentOptions.Left);
        if (count == 0)
        {
            Text(panel, 450, 735, 700, 40, "얻은 아티팩트가 없어요", 24, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.Left);
            return;
        }

        // 한 줄에 다 들어가면 크게, 많으면 작게 두 줄
        bool twoRows = count > 10;
        float size = twoRows ? 40f : 64f, step = twoRows ? 46f : 70f;
        int perRow = twoRows ? 15 : 10;
        for (int i = 0; i < count && i < perRow * 2; i++)
        {
            var a = d.artifacts[i];
            if (a == null) continue;
            float x = 450 + (i % perRow) * step;
            float y = 718 + (i / perRow) * (size + 6);
            var img = Icon(panel, x, y, size, a.icon);
            Tooltip(img.gameObject, a.artifactName, a.description);
            img.transform.localScale = Vector3.zero;
            img.transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetDelay(0.6f + i * 0.05f).SetUpdate(true).SetTarget(this);
        }
    }

    void BuildButtons(RectTransform panel, Data d, Action onRetry, Action onTitle)
    {
        if (!d.cleared && onRetry != null)
        {
            Button(panel, 330, 820, 260, 60, "다시 도전", new Color(0.3f, 0.55f, 0.95f), onRetry);
            Button(panel, 610, 820, 260, 60, "타이틀로", new Color(0.35f, 0.33f, 0.45f), onTitle);
        }
        else
            Button(panel, 470, 820, 260, 60, "타이틀로", new Color(0.35f, 0.33f, 0.45f), onTitle);
    }

    // ── 공용 조각 ────────────────────────────────────────────

    static RectTransform NewRect(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    // 부모의 왼쪽 위를 (0,0)으로 x는 오른쪽, y는 아래로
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
        img.raycastTarget = true; // 설명창용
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

    // 제목 + 큰 숫자 카드. 숫자 글자를 돌려준다 (차오르는 연출용)
    TextMeshProUGUI StatCard(Transform parent, float x, float y, float w, float h, string title, string value, Color valueColor)
    {
        var card = Box(parent, x, y, w, h, BoxColor);
        Text(card, 0, 12, w, 30, title, 22, SubText, TextAlignmentOptions.Center);
        return Text(card, 0, h * 0.42f, w, h * 0.5f, value, h > 130 ? 46 : 38, valueColor, TextAlignmentOptions.Center, bold: true);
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

    static void Tooltip(GameObject go, string title, string desc)
    {
        var trigger = go.AddComponent<UITooltipTrigger>();
        trigger.Set(title, desc);
    }

    void CountUp(TextMeshProUGUI text, int target, float duration, float delay, Func<int, string> format)
    {
        text.text = format(0);
        int shown = 0;
        DOTween.To(() => shown, v => { shown = v; text.text = format(v); }, target, duration)
               .SetEase(Ease.OutCubic).SetDelay(delay).SetUpdate(true).SetTarget(this);
    }

    static int Get(int[] arr, int i) => arr != null && i < arr.Length ? arr[i] : 0;

    static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}";
    }

    // 설명창(UITooltip)이 이 결과창보다 앞에 그려지도록 자기 Canvas로 순서를 올려 둔다
    static void KeepTooltipOnTop()
    {
        var tip = FindFirstObjectByType<UITooltip>(FindObjectsInactive.Include);
        if (tip == null) return;
        if (!tip.TryGetComponent(out Canvas c)) c = tip.gameObject.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = 500;
    }
}
