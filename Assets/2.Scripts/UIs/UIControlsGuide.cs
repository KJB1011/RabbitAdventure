using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 연습방 바닥에 깔리는 조작법 안내판. 씬에 미리 두지 않고 PracticeNode가 코드로 만든다.
/// 실제로 키를 누르면 안내판의 그 키도 같이 밝아진다.
/// 배경과 캐릭터 사이에 그려지므로 위를 지나다녀도 캐릭터·탄환을 가리지 않는다.
/// </summary>
public class UIControlsGuide : MonoBehaviour
{
    static readonly Color PanelColor = new Color(0.08f, 0.07f, 0.14f, 0.55f);
    static readonly Color KeyColor = new Color(0.92f, 0.92f, 1f, 0.9f);
    static readonly Color KeyPressed = new Color(1f, 0.8f, 0.3f, 1f);
    static readonly Color KeyText = new Color(0.15f, 0.13f, 0.25f);
    static readonly Color TitleColor = new Color(1f, 0.85f, 0.35f);

    const float Width = 580f, Height = 230f;
    const float KeySize = 44f, KeyGap = 5f, WideKey = 74f;
    const int SortingOrder = -50; // 배경보다 위, 바닥 이펙트보다 아래

    // 안내판의 키 하나: 그림 + 지금 눌려 있는지 확인하는 방법
    struct KeyCap
    {
        public Image image;
        public Func<bool> isPressed;
    }

    readonly List<KeyCap> _keys = new();
    TMP_FontAsset _font;

    public static UIControlsGuide Create(Transform parent, Vector2 worldPos)
    {
        var go = new GameObject("UIControlsGuide", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        go.transform.localScale = Vector3.one * 0.01f; // 화면 100칸 = 월드 1칸
        var guide = go.AddComponent<UIControlsGuide>();
        guide.Build();
        return guide;
    }

    void Update()
    {
        foreach (var key in _keys)
            key.image.color = key.isPressed() ? KeyPressed : KeyColor;
    }

    void Build()
    {
        _font = IngameManager.Instance != null ? IngameManager.Instance.UIFont : null;
        if (_font == null) _font = TMP_Settings.defaultFontAsset;

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = SortingOrder;
        ((RectTransform)transform).sizeDelta = new Vector2(Width, Height);

        Box(0f, 0f, Width, Height, PanelColor);
        Text(0f, 8f, Width, 30f, "조작법", 24f, TitleColor, TextAlignmentOptions.Center);

        // 왼쪽: 이동 키를 키보드 모양대로
        const float moveX = 24f, moveY = 46f, step = KeySize + KeyGap;
        AddKey(moveX + step, moveY, KeySize, "W", Key.W);
        AddKey(moveX, moveY + step, KeySize, "A", Key.A);
        AddKey(moveX + step, moveY + step, KeySize, "S", Key.S);
        AddKey(moveX + step * 2f, moveY + step, KeySize, "D", Key.D);
        float moveW = step * 3f - KeyGap;
        Text(moveX, 144f, moveW, 30f, "이동", 24f, Color.white, TextAlignmentOptions.Center);
        Text(moveX, 178f, moveW, 28f, "마우스: 조준", 20f, Color.white, TextAlignmentOptions.Center);

        // 오른쪽: 스킬과 그 밖의 키
        const float colA = 195f, colB = 385f;
        const float row1 = 46f, row2 = 102f, row3 = 158f;
        AddAction(colA, row1, "좌클릭", SkillGemManager.SkillName(Defines.SKILL.MAIN), () => Mouse.current != null && Mouse.current.leftButton.isPressed);
        AddAction(colB, row1, "우클릭", SkillGemManager.SkillName(Defines.SKILL.SUB), () => Mouse.current != null && Mouse.current.rightButton.isPressed);
        AddAction(colA, row2, "Q", SkillGemManager.SkillName(Defines.SKILL.SUPER), () => IsPressed(Key.Q));
        AddAction(colB, row2, "Space", SkillGemManager.SkillName(Defines.SKILL.SPECIAL), () => IsPressed(Key.Space));
        AddAction(colA, row3, "Tab", "보석함", () => IsPressed(Key.Tab));
        AddAction(colB, row3, "Esc", "게임 종료", () => IsPressed(Key.Escape));
    }

    static bool IsPressed(Key key) => Keyboard.current != null && Keyboard.current[key].isPressed;

    // ── 그리기 도우미 (왼쪽 위가 (0,0), 아래로 갈수록 y가 커진다) ─────

    void AddAction(float x, float y, string keyLabel, string action, Func<bool> isPressed)
    {
        AddKey(x, y, WideKey, keyLabel, isPressed);
        Text(x + WideKey + 10f, y, 100f, KeySize, action, 22f, Color.white, TextAlignmentOptions.Left);
    }

    void AddKey(float x, float y, float width, string label, Key key) => AddKey(x, y, width, label, () => IsPressed(key));

    void AddKey(float x, float y, float width, string label, Func<bool> isPressed)
    {
        _keys.Add(new KeyCap { image = Box(x, y, width, KeySize, KeyColor), isPressed = isPressed });
        Text(x, y, width, KeySize, label, 22f, KeyText, TextAlignmentOptions.Center);
    }

    Image Box(float x, float y, float w, float h, Color color)
    {
        var img = Place("Box", x, y, w, h).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    void Text(float x, float y, float w, float h, string text, float size, Color color, TextAlignmentOptions align)
    {
        var tmp = Place("Text", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) tmp.font = _font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
    }

    RectTransform Place(string objName, float x, float y, float w, float h)
    {
        var rt = (RectTransform)new GameObject(objName, typeof(RectTransform)).transform;
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }
}
